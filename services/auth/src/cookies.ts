import type { Env } from './env';
import type { Provider, Tokens } from './provider';
import { open, seal } from './seal';
import { now } from './time';

/** A sign-in under way, from the start until the provider's callback. */
export interface Flow {
  /** The state the provider gives back. */
  state: string;
  /** The PKCE verifier. */
  verifier: string;
  /** The state the app expects back. */
  appState: string;
  keep: boolean;
  /** Whether the user was asked to pick files too. */
  picks?: boolean;
  until: number;
}

/** A finished sign-in. */
export interface Session<T extends Tokens> {
  tokens: T;
  /** Whether it outlives the browser session. */
  keep: boolean;
}

// The __Host- prefix of the names makes the browser refuse these cookies from any other subdomain.
type Named = Pick<Provider<never>, 'cookie'>;
const flowName = (provider: Named) => `${provider.cookie}-flow`;

/** How long a user has to finish on the provider's pages. */
export const flowSeconds = 600;

export async function readFlow(provider: Named, request: Request, env: Env): Promise<Flow | null> {
  const name = flowName(provider);
  const flow = await open<Flow>(read(request, name), name, env.COOKIE_KEYS);
  return flow && flow.until > now() ? flow : null;
}

// Lax, because the provider's redirect to the callback is a navigation from another site, which Strict would leave out.
export async function writeFlow(provider: Named, flow: Flow, env: Env): Promise<string> {
  const name = flowName(provider);
  return write(name, await seal(flow, name, env.COOKIE_KEYS), 'Lax', flowSeconds);
}

export const dropFlow = (provider: Named) => write(flowName(provider), '', 'Lax', 0);

export async function readSession<T extends Tokens>(
  provider: Provider<T>, request: Request, env: Env): Promise<Session<T> | null> {
  const sealed = await open<T & { keep: boolean }>(read(request, provider.cookie), provider.cookie, env.COOKIE_KEYS);
  return sealed && sealed.refreshUntil > now() ? { tokens: sealed, keep: sealed.keep } : null;
}

export async function writeSession<T extends Tokens>(provider: Provider<T>, { tokens, keep }: Session<T>, env: Env): Promise<string> {
  // One flat object, which is what the cookies of the first version hold.
  const sealed = await seal({ ...tokens, keep }, provider.cookie, env.COOKIE_KEYS);
  return write(provider.cookie, sealed, 'Strict', keep ? tokens.refreshUntil - now() : null);
}

export const dropSession = (provider: Named) => write(provider.cookie, '', 'Strict', 0);

function write(name: string, value: string, sameSite: 'Lax' | 'Strict', maxAge: number | null): string {
  return `${name}=${value}; Path=/; Secure; HttpOnly; SameSite=${sameSite}${maxAge === null ? '' : `; Max-Age=${maxAge}`}`;
}

function read(request: Request, name: string): string | undefined {
  return request.headers.get('Cookie')?.split('; ').find(pair => pair.startsWith(`${name}=`))?.slice(name.length + 1);
}
