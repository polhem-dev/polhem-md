import { dropFlow, flowSeconds, readFlow, readSession, writeFlow, writeSession, type Flow, type Session } from './cookies';
import type { Env } from './env';
import { authorizeAddress, exchange, GitHubError } from './github';
import { randomText, sha256 } from './seal';
import { end } from './session';
import { now } from './time';

/** `GET /github/start?state=…&keep=0|1`: sends the app's popup to GitHub. */
export async function start(request: Request, env: Env): Promise<Response> {
  const { searchParams } = new URL(request.url);
  const appState = searchParams.get('state') ?? '';
  if (!/^[\w-]{16,128}$/.test(appState)) {
    return page('The state is missing or malformed.', 400);
  }
  const flow: Flow = {
    state: randomText(),
    verifier: randomText(),
    appState,
    keep: searchParams.get('keep') !== '0',
    // Read here, because the browser leaves the Strict cookie out when GitHub sends it to the callback.
    previous: await readSession(request, env),
    until: now() + flowSeconds,
  };
  return redirect(authorizeAddress(env, flow.state, await sha256(flow.verifier)), [await writeFlow(flow, env)]);
}

/** `GET /github/callback`: takes GitHub's answer, keeps the tokens in the cookie and sends the popup back to the app. */
export async function callback(request: Request, env: Env, context: ExecutionContext): Promise<Response> {
  const { searchParams } = new URL(request.url);
  const flow = await readFlow(request, env);
  if (!flow || searchParams.get('state') !== flow.state) {
    // Not a sign-in this browser began, so there is no state of the app to answer with.
    return page('This sign-in is no longer valid. Close this window and connect again.', 400);
  }
  const code = searchParams.get('code');
  if (!code) {
    return backToApp(env, flow, searchParams.get('error') === 'access_denied' ? 'access_denied' : 'server_error');
  }
  let session: Session;
  try {
    session = { ...await exchange(env, code, flow.verifier), keep: flow.keep };
  } catch (error) {
    if (!(error instanceof GitHubError)) {
      throw error;
    }
    console.warn({ endpoint: 'GET /github/callback', github: error.code });
    return backToApp(env, flow, 'server_error');
  }
  const cookie = await writeSession(session, env);
  if (flow.previous) {
    // The new cookie replaces this sign-in, which would stay valid at GitHub for months with nobody holding it.
    context.waitUntil(end(flow.previous, env));
  }
  return backToApp(env, flow, null, cookie);
}

// The address carries the app's state or an error, never a token.
function backToApp(env: Env, flow: Flow, error: string | null, ...cookies: string[]): Response {
  const target = new URL(env.APP_CALLBACK);
  target.searchParams.set('state', flow.appState);
  if (error) {
    target.searchParams.set('error', error);
  }
  return redirect(target, [dropFlow, ...cookies]);
}

function redirect(target: URL, cookies: string[]): Response {
  const headers = new Headers({ Location: target.href, 'Cache-Control': 'no-store', 'Referrer-Policy': 'no-referrer' });
  for (const cookie of cookies) {
    headers.append('Set-Cookie', cookie);
  }
  return new Response(null, { status: 302, headers });
}

/** A line of text for the popup. */
export function page(text: string, status: number): Response {
  return new Response(text, {
    status,
    headers: {
      'Content-Type': 'text/plain; charset=utf-8',
      'Cache-Control': 'no-store',
      'Referrer-Policy': 'no-referrer',
      'X-Content-Type-Options': 'nosniff',
    },
  });
}
