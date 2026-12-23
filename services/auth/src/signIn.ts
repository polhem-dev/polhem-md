import { dropFlow, flowSeconds, readFlow, writeFlow, writeSession, type Flow } from './cookies';
import type { Env } from './env';
import { ProviderError, type Provider, type Tokens } from './provider';
import { randomText, sha256 } from './seal';
import { now } from './time';

/** `GET /…/start?state=…&keep=0|1`: sends the app's popup to the provider. */
export async function start<T extends Tokens>(provider: Provider<T>, request: Request, env: Env): Promise<Response> {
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
    until: now() + flowSeconds,
  };
  return redirect(
    provider.authorizeAddress(env, flow.state, await sha256(flow.verifier)), [await writeFlow(provider, flow, env)]);
}

/** `GET /…/callback`: takes the provider's answer, keeps the tokens in the cookie and sends the popup back to the app. */
export async function callback<T extends Tokens>(provider: Provider<T>, request: Request, env: Env): Promise<Response> {
  const { searchParams } = new URL(request.url);
  const flow = await readFlow(provider, request, env);
  if (!flow || searchParams.get('state') !== flow.state) {
    // Not a sign-in this browser began, so there is no state of the app to answer with.
    return page('This sign-in is no longer valid. Close this window and connect again.', 400);
  }
  const code = searchParams.get('code');
  if (!code) {
    return backToApp(provider, env, flow, searchParams.get('error') === 'access_denied' ? 'access_denied' : 'server_error');
  }
  let tokens: T;
  try {
    tokens = await provider.exchange(env, code, flow.verifier);
  } catch (error) {
    if (!(error instanceof ProviderError)) {
      throw error;
    }
    console.warn({ endpoint: `GET /${provider.id}/callback`, [provider.id]: error.code });
    return backToApp(provider, env, flow, 'server_error');
  }
  return backToApp(provider, env, flow, null, await writeSession(provider, { tokens, keep: flow.keep }, env));
}

// The address carries the app's state or an error, never a token.
function backToApp<T extends Tokens>(
  provider: Provider<T>, env: Env, flow: Flow, error: string | null, ...cookies: string[]): Response {
  const target = new URL(env.APP_CALLBACK);
  target.searchParams.set('state', flow.appState);
  if (error) {
    target.searchParams.set('error', error);
  }
  return redirect(target, [dropFlow(provider), ...cookies]);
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
