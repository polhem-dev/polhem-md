import { dropSession, readSession, writeSession, type Session } from './cookies';
import type { Env } from './env';
import { ProviderError, type Provider, type Tokens } from './provider';

/**
 * `POST /…/token`: an access token that still has time to be used. The body may hold `keep`, which changes whether the
 * sign-in outlives the browser session.
 */
export async function token<T extends Tokens>(provider: Provider<T>, request: Request, env: Env): Promise<Response> {
  const body = await request.json<{ keep?: unknown } | null>().catch(() => undefined);
  if (typeof body !== 'object' || (body?.keep !== undefined && typeof body.keep !== 'boolean')) {
    return Response.json({ error: 'bad_request' }, { status: 400 });
  }
  const session = await readSession(provider, request, env);
  if (!session) {
    return signInNeeded();
  }
  const keep = body?.keep ?? session.keep;
  let given: Awaited<ReturnType<typeof provider.access>>;
  try {
    given = await provider.access(env, session.tokens);
  } catch (error) {
    if (!(error instanceof ProviderError)) {
      throw error;
    }
    console.warn({ endpoint: `POST /${provider.id}/token`, [provider.id]: error.code });
    // The cookie stays in both cases: another tab may have refreshed or signed in a moment ago and stored a newer one.
    // Only a refused token means signing in again; anything else may pass.
    return error.code === provider.refused ? signInNeeded() : Response.json({ error: 'server_error' }, { status: 502 });
  }
  const answer = Response.json({ access_token: given.access.token, expires_at: given.access.until });
  if (given.tokens !== session.tokens || keep !== session.keep) {
    answer.headers.append('Set-Cookie', await writeSession(provider, { tokens: given.tokens, keep }, env));
  }
  return answer;
}

/** `POST /…/signout`: ends this sign-in and drops the cookie, which goes even when the provider was not told. */
export async function signOut<T extends Tokens>(provider: Provider<T>, request: Request, env: Env): Promise<Response> {
  const session = await readSession(provider, request, env);
  const revoked = session !== null && await end(provider, session, env);
  return Response.json({ revoked }, { headers: { 'Set-Cookie': dropSession(provider) } });
}

async function end<T extends Tokens>(provider: Provider<T>, session: Session<T>, env: Env): Promise<boolean> {
  try {
    return await provider.end(env, session.tokens);
  } catch (error) {
    if (!(error instanceof ProviderError)) {
      throw error;
    }
    console.warn({ endpoint: `POST /${provider.id}/signout`, [provider.id]: error.code });
    return false;
  }
}

function signInNeeded(): Response {
  return Response.json({ error: 'sign_in_needed' }, { status: 401 });
}
