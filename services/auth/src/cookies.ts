import type { Env } from './env';
import type { Tokens } from './github';
import { open, seal } from './seal';
import { now } from './time';

/** A sign-in under way, from the start until GitHub's callback. */
export interface Flow {
  /** The state GitHub gives back. */
  state: string;
  /** The PKCE verifier. */
  verifier: string;
  /** The state the app expects back. */
  appState: string;
  keep: boolean;
  /** The sign-in this one replaces. */
  previous: Session | null;
  until: number;
}

/** A finished sign-in. */
export interface Session extends Tokens {
  /** Whether it outlives the browser session. */
  keep: boolean;
}

// The __Host- prefix makes the browser refuse these cookies from any other subdomain.
const flowName = '__Host-gh-flow';
const sessionName = '__Host-gh';

/** How long a user has to finish on GitHub's pages. */
export const flowSeconds = 600;

export async function readFlow(request: Request, env: Env): Promise<Flow | null> {
  const flow = await open<Flow>(read(request, flowName), flowName, env.COOKIE_KEYS);
  return flow && flow.until > now() ? flow : null;
}

// Lax, because GitHub's redirect to the callback is a navigation from another site, which Strict would leave out.
export async function writeFlow(flow: Flow, env: Env): Promise<string> {
  return write(flowName, await seal(flow, flowName, env.COOKIE_KEYS), 'Lax', flowSeconds);
}

export const dropFlow = write(flowName, '', 'Lax', 0);

export async function readSession(request: Request, env: Env): Promise<Session | null> {
  const session = await open<Session>(read(request, sessionName), sessionName, env.COOKIE_KEYS);
  return session && session.refreshUntil > now() ? session : null;
}

export async function writeSession(session: Session, env: Env): Promise<string> {
  return write(
    sessionName, await seal(session, sessionName, env.COOKIE_KEYS), 'Strict', session.keep ? session.refreshUntil - now() : null);
}

export const dropSession = write(sessionName, '', 'Strict', 0);

function write(name: string, value: string, sameSite: 'Lax' | 'Strict', maxAge: number | null): string {
  return `${name}=${value}; Path=/; Secure; HttpOnly; SameSite=${sameSite}${maxAge === null ? '' : `; Max-Age=${maxAge}`}`;
}

function read(request: Request, name: string): string | undefined {
  return request.headers.get('Cookie')?.split('; ').find(pair => pair.startsWith(`${name}=`))?.slice(name.length + 1);
}
