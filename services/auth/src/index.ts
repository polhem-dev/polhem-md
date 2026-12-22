import type { Env } from './env';
import { signOut, token } from './session';
import { callback, page, start } from './signIn';

type Endpoint = (request: Request, env: Env, context: ExecutionContext) => Promise<Response>;

const pages = new Map<string, Endpoint>([['/github/start', start], ['/github/callback', callback]]);
const calls = new Map<string, Endpoint>([['/github/token', token], ['/github/signout', signOut]]);

export default {
  async fetch(request, env, context): Promise<Response> {
    const { pathname } = new URL(request.url);
    const openPage = request.method === 'GET' ? pages.get(pathname) : undefined;
    const call = calls.get(pathname);
    let response: Response;
    if (openPage === start && request.headers.get('Sec-Fetch-Site') === 'cross-site') {
      // Only the app begins a sign-in. This comes before the limit, or another site could use up its visitors' share.
      return page('Connect from Polhem MD.', 403);
    }
    if (openPage) {
      response = await answer(request, env, context, openPage, message => page(message, 500), () => page('Too many requests.', 429));
    } else if (call && request.method === 'OPTIONS') {
      return preflight(request, env);
    } else if (call && request.method === 'POST') {
      response = await answerApp(request, env, context, call);
    } else {
      return page('Not found.', 404);
    }
    // Only the endpoint and the status: never the address, whose query can hold GitHub's code.
    console.log({ endpoint: `${request.method} ${pathname}`, status: response.status });
    return response;
  },
} satisfies ExportedHandler<Env>;

async function answer(
  request: Request, env: Env, context: ExecutionContext, endpoint: Endpoint,
  failed: (message: string) => Response, limited: () => Response,
): Promise<Response> {
  const { pathname } = new URL(request.url);
  try {
    // Each endpoint has a count of its own, so requests another site causes to the callback do not hold up the app's.
    const { success } = await env.RATE_LIMIT.limit({ key: `${pathname} ${request.headers.get('CF-Connecting-IP')}` });
    return success ? await endpoint(request, env, context) : limited();
  } catch (error) {
    // The message can come from anywhere, so only the kind of error is logged.
    console.error({ endpoint: `${request.method} ${pathname}`, error: error instanceof Error ? error.name : 'unknown' });
    return failed('Something went wrong. Close this window and try again.');
  }
}

async function answerApp(request: Request, env: Env, context: ExecutionContext, endpoint: Endpoint): Promise<Response> {
  // A JSON body makes the browser ask first (a preflight), so no other site can send this with a plain form.
  const type = request.headers.get('Content-Type')?.split(';')[0]?.trim().toLowerCase();
  if (request.headers.get('Origin') !== env.APP_ORIGIN || type !== 'application/json') {
    return page('Forbidden.', 403);
  }
  const response = await answer(
    request, env, context, endpoint,
    () => Response.json({ error: 'server_error' }, { status: 500 }),
    () => Response.json({ error: 'too_many_requests' }, { status: 429 }));
  allowApp(response.headers, env);
  response.headers.set('Cache-Control', 'no-store');
  return response;
}

function preflight(request: Request, env: Env): Response {
  if (request.headers.get('Origin') !== env.APP_ORIGIN) {
    return page('Forbidden.', 403);
  }
  const headers = new Headers({
    'Access-Control-Allow-Methods': 'POST',
    'Access-Control-Allow-Headers': 'Content-Type',
    'Access-Control-Max-Age': '86400',
  });
  allowApp(headers, env);
  return new Response(null, { status: 204, headers });
}

function allowApp(headers: Headers, env: Env): void {
  headers.set('Access-Control-Allow-Origin', env.APP_ORIGIN);
  headers.set('Access-Control-Allow-Credentials', 'true');
  headers.set('Vary', 'Origin');
}
