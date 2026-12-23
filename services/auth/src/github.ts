import type { Env } from './env';
import { now } from './time';

export interface Tokens {
  access: string;
  accessUntil: number;
  refresh: string;
  refreshUntil: number;
}

/** GitHub answered with an error code instead of tokens, or gave no usable answer (`unreachable`). */
export class GitHubError extends Error {
  constructor(readonly code: string) {
    super(code);
  }
}

const agent = 'polhem-md-auth';

export function authorizeAddress(env: Env, state: string, challenge: string): URL {
  const address = new URL('https://github.com/login/oauth/authorize');
  address.search = new URLSearchParams({
    client_id: env.GITHUB_CLIENT_ID,
    redirect_uri: callbackAddress(env),
    state,
    code_challenge: challenge,
    code_challenge_method: 'S256',
  }).toString();
  return address;
}

export function exchange(env: Env, code: string, verifier: string): Promise<Tokens> {
  return askForTokens(env, { code, code_verifier: verifier, redirect_uri: callbackAddress(env) });
}

/** Trades the refresh token, which works once, for a new pair. The old access token stops working too. */
export function refresh(env: Env, refreshToken: string): Promise<Tokens> {
  return askForTokens(env, { grant_type: 'refresh_token', refresh_token: refreshToken });
}

/**
 * Ends one sign-in, and returns whether GitHub did. GitHub ends the refresh token with its access token, which its
 * documentation does not say; it was tried on 2026-12-22 (polhem-dev/polhem-md#376).
 */
export async function revoke(env: Env, accessToken: string): Promise<boolean> {
  try {
    // `/token`, not `/grant`, which would sign the user out of the desktop and mobile apps as well.
    const answer = await fetch(`https://api.github.com/applications/${env.GITHUB_CLIENT_ID}/token`, {
      method: 'DELETE',
      headers: {
        Authorization: `Basic ${btoa(`${env.GITHUB_CLIENT_ID}:${env.GITHUB_CLIENT_SECRET}`)}`,
        'Content-Type': 'application/json',
        'User-Agent': agent,
      },
      body: JSON.stringify({ access_token: accessToken }),
      redirect: 'manual',
      signal: AbortSignal.timeout(10_000),
    });
    return answer.status === 204;
  } catch {
    return false;
  }
}

function callbackAddress(env: Env): string {
  return `${env.SERVICE_ORIGIN}/github/callback`;
}

async function askForTokens(env: Env, parameters: Record<string, string>): Promise<Tokens> {
  let answer: Record<string, unknown> | null;
  try {
    const response = await fetch('https://github.com/login/oauth/access_token', {
      method: 'POST',
      headers: { Accept: 'application/json', 'User-Agent': agent },
      body: new URLSearchParams({ client_id: env.GITHUB_CLIENT_ID, client_secret: env.GITHUB_CLIENT_SECRET, ...parameters }),
      redirect: 'manual',
      signal: AbortSignal.timeout(20_000),
    });
    answer = await response.json();
  } catch {
    throw new GitHubError('unreachable');
  }
  if (typeof answer?.error === 'string') {
    // The code is logged, so it must look like one.
    throw new GitHubError(/^[a-z_]{1,64}$/.test(answer.error) ? answer.error : 'unknown_error');
  }
  const { access_token, expires_in, refresh_token, refresh_token_expires_in } = answer ?? {};
  if (typeof access_token !== 'string' || typeof refresh_token !== 'string'
    || typeof expires_in !== 'number' || typeof refresh_token_expires_in !== 'number') {
    throw new GitHubError('no_tokens');
  }
  return {
    access: access_token,
    accessUntil: now() + expires_in,
    refresh: refresh_token,
    refreshUntil: now() + refresh_token_expires_in,
  };
}
