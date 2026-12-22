import { dropSession, readSession, writeSession, type Session } from './cookies';
import type { Env } from './env';
import { GitHubError, refresh, revoke } from './github';
import { now } from './time';

/** A token with less than this left is refreshed, so the app gets one with time to use it. */
const marginSeconds = 300;

/**
 * `POST /github/token`: the access token, refreshed when it is about to run out. The body may hold `keep`, which changes
 * whether the sign-in outlives the browser session.
 */
export async function token(request: Request, env: Env): Promise<Response> {
  const body = await request.json<{ keep?: unknown } | null>().catch(() => undefined);
  if (typeof body !== 'object' || (body?.keep !== undefined && typeof body.keep !== 'boolean')) {
    return Response.json({ error: 'bad_request' }, { status: 400 });
  }
  const kept = await readSession(request, env);
  if (!kept) {
    return signInNeeded();
  }
  let session: Session = { ...kept, keep: body?.keep ?? kept.keep };
  const due = isDue(session);
  if (due) {
    try {
      session = { ...session, ...await refresh(env, session.refresh) };
    } catch (error) {
      if (!(error instanceof GitHubError)) {
        throw error;
      }
      console.warn({ endpoint: 'POST /github/token', github: error.code });
      // The cookie stays in both cases: another tab may have refreshed a moment ago and stored a newer one. Only a
      // refused token means signing in again; anything else may pass.
      return error.code === 'bad_refresh_token' ? signInNeeded() : Response.json({ error: 'server_error' }, { status: 502 });
    }
  }
  const answer = Response.json({ access_token: session.access, expires_at: session.accessUntil });
  if (due || session.keep !== kept.keep) {
    answer.headers.append('Set-Cookie', await writeSession(session, env));
  }
  return answer;
}

/** `POST /github/signout`: ends this sign-in at GitHub and drops the cookie, which goes even when GitHub was not told. */
export async function signOut(request: Request, env: Env): Promise<Response> {
  const session = await readSession(request, env);
  const revoked = session !== null && await end(session, env);
  return Response.json({ revoked }, { headers: { 'Set-Cookie': dropSession } });
}

/** Ends a sign-in at GitHub, and returns whether GitHub did. */
export async function end(session: Session, env: Env): Promise<boolean> {
  let access = session.access;
  if (isDue(session)) {
    // GitHub revokes only an access token that still works. One that ran out has to be renewed first, or its refresh
    // token would stay valid for months.
    try {
      access = (await refresh(env, session.refresh)).access;
    } catch (error) {
      if (!(error instanceof GitHubError)) {
        throw error;
      }
      console.warn({ ending: 'refresh', github: error.code });
      return false;
    }
  }
  return revoke(env, access);
}

function isDue(session: Session): boolean {
  return session.accessUntil - marginSeconds <= now();
}

function signInNeeded(): Response {
  return Response.json({ error: 'sign_in_needed' }, { status: 401 });
}
