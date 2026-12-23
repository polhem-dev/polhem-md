import type { Env } from './env';
import { agent, askForTokens, callbackAddress, ProviderError, type Provider, type Tokens } from './provider';
import { now } from './time';

/** The cookie holds the access token as well, because each refresh uses up the refresh token. */
export interface GitHubTokens extends Tokens {
  access: string;
  accessUntil: number;
}

/** A token with less than this left is refreshed, so the app gets one with time to use it. */
const marginSeconds = 300;

export const github: Provider<GitHubTokens> = {
  id: 'github',
  cookie: '__Host-gh',
  refused: 'bad_refresh_token',

  authorizeAddress(env, state, challenge) {
    const address = new URL('https://github.com/login/oauth/authorize');
    address.search = new URLSearchParams({
      client_id: env.GITHUB_CLIENT_ID,
      redirect_uri: callbackAddress(env, github),
      state,
      code_challenge: challenge,
      code_challenge_method: 'S256',
    }).toString();
    return address;
  },

  exchange(env, code, verifier) {
    return ask(env, { code, code_verifier: verifier, redirect_uri: callbackAddress(env, github) });
  },

  async access(env, tokens) {
    const current = isDue(tokens) ? await refresh(env, tokens) : tokens;
    return { access: { token: current.access, until: current.accessUntil }, tokens: current };
  },

  async end(env, tokens) {
    // GitHub revokes only an access token that still works. One that ran out has to be renewed first, or its refresh
    // token would stay valid for months.
    const { access } = isDue(tokens) ? await refresh(env, tokens) : tokens;
    return revoke(env, access);
  },
};

function isDue(tokens: GitHubTokens): boolean {
  return tokens.accessUntil - marginSeconds <= now();
}

/** Trades the refresh token, which works once, for a new pair. The old access token stops working too. */
function refresh(env: Env, tokens: GitHubTokens): Promise<GitHubTokens> {
  return ask(env, { grant_type: 'refresh_token', refresh_token: tokens.refresh });
}

/**
 * Ends one sign-in, and returns whether GitHub did. GitHub ends the refresh token with its access token, which its
 * documentation does not say; it was tried on 2026-12-22 (polhem-dev/polhem-md#376).
 */
async function revoke(env: Env, accessToken: string): Promise<boolean> {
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

async function ask(env: Env, parameters: Record<string, string>): Promise<GitHubTokens> {
  const { access_token, expires_in, refresh_token, refresh_token_expires_in } = await askForTokens(
    'https://github.com/login/oauth/access_token',
    { client_id: env.GITHUB_CLIENT_ID, client_secret: env.GITHUB_CLIENT_SECRET, ...parameters });
  if (typeof access_token !== 'string' || typeof refresh_token !== 'string'
    || typeof expires_in !== 'number' || typeof refresh_token_expires_in !== 'number') {
    throw new ProviderError('no_tokens');
  }
  return {
    access: access_token,
    accessUntil: now() + expires_in,
    refresh: refresh_token,
    refreshUntil: now() + refresh_token_expires_in,
  };
}
