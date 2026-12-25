import type { Env } from './env';

/** What the cookie holds of a sign-in, whichever provider it is with. */
export interface Tokens {
  refresh: string;
  refreshUntil: number;
}

/** A token for the app. */
export interface Access {
  token: string;
  until: number;
}

/** A service the user signs in to. */
export interface Provider<T extends Tokens> {
  /** The first part of the endpoints' paths, and the name of its error codes in the logs. */
  readonly id: string;
  /** The name of the cookie that holds a finished sign-in; the one of a sign-in under way adds `-flow`. */
  readonly cookie: string;
  /** The error code that means signing in again. Any other may pass. */
  readonly refused: string;
  /** What the user can be asked to pick on the provider's pages: the parameters that ask for it, by the name the app uses. */
  readonly picks?: ReadonlyMap<string, Readonly<Record<string, string>>>;
  authorizeAddress(env: Env, state: string, challenge: string): URL;
  /** Trades the code of a finished authorization for tokens. */
  exchange(env: Env, code: string, verifier: string): Promise<T>;
  /** A token for the app, and the tokens to keep from now on: the same object when the cookie can stay as it is. */
  access(env: Env, tokens: T): Promise<{ access: Access; tokens: T }>;
  /** Ends the sign-in at the provider, and returns whether it did. */
  end(env: Env, tokens: T): Promise<boolean>;
}

/** The provider answered with an error code instead of tokens, or gave no usable answer (`unreachable`). */
export class ProviderError extends Error {
  constructor(readonly code: string) {
    super(code);
  }
}

export const agent = 'polhem-md-auth';

export function callbackAddress(env: Env, provider: { id: string }): string {
  return `${env.SERVICE_ORIGIN}/${provider.id}/callback`;
}

/** Posts a form to a token endpoint and returns the fields of the answer. */
export async function askForTokens(address: string, form: Record<string, string>): Promise<Record<string, unknown>> {
  let answer: Record<string, unknown> | null;
  try {
    const response = await fetch(address, {
      method: 'POST',
      headers: { Accept: 'application/json', 'User-Agent': agent },
      body: new URLSearchParams(form),
      redirect: 'manual',
      signal: AbortSignal.timeout(20_000),
    });
    answer = await response.json();
  } catch {
    throw new ProviderError('unreachable');
  }
  if (typeof answer?.error === 'string') {
    // The code is logged, so it must look like one.
    throw new ProviderError(/^[a-z_]{1,64}$/.test(answer.error) ? answer.error : 'unknown_error');
  }
  return answer ?? {};
}
