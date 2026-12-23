import type { Env } from './env';
import { askForTokens, callbackAddress, ProviderError, type Access, type Provider, type Tokens } from './provider';
import { now } from './time';

/** The files the user picked or the app created, and nothing else on the user's Drive. */
const scope = 'https://www.googleapis.com/auth/drive.file';

/** Google drops a refresh token that is not used for six months, so the cookie lasts about as long from its last use. */
const keptSeconds = 180 * 86_400;

/**
 * How old the cookie may get before a use writes it again. Written on every use, a slow answer could put an old sign-in
 * back over one the user has just made in another tab.
 */
const rewriteSeconds = 86_400;

/**
 * Google's refresh token stays the same when it is used, so the cookie holds that one alone, and each request for a token
 * asks Google. The answer then also tells at once when the user took back the app's access.
 */
export const google: Provider<Tokens> = {
  id: 'google',
  cookie: '__Host-gd',
  refused: 'invalid_grant',

  authorizeAddress(env, state, challenge) {
    const address = new URL('https://accounts.google.com/o/oauth2/v2/auth');
    address.search = new URLSearchParams({
      client_id: env.GOOGLE_CLIENT_ID,
      redirect_uri: callbackAddress(env, google),
      response_type: 'code',
      scope,
      state,
      code_challenge: challenge,
      code_challenge_method: 'S256',
      // Google gives a refresh token only with the first, and to a user who allowed the app before only with the second.
      access_type: 'offline',
      prompt: 'consent',
    }).toString();
    return address;
  },

  async exchange(env, code, verifier) {
    const answer = await ask(
      env, { grant_type: 'authorization_code', code, code_verifier: verifier, redirect_uri: callbackAddress(env, google) });
    if (typeof answer.refresh_token !== 'string') {
      throw new ProviderError('no_tokens');
    }
    if (typeof answer.scope !== 'string' || !answer.scope.split(' ').includes(scope)) {
      throw new ProviderError('no_scope');
    }
    return keep(answer.refresh_token);
  },

  async access(env, tokens) {
    const answer = await ask(env, { grant_type: 'refresh_token', refresh_token: tokens.refresh });
    const refresh = typeof answer.refresh_token === 'string' ? answer.refresh_token : tokens.refresh;
    const isRecent = tokens.refreshUntil > now() + keptSeconds - rewriteSeconds;
    return { access: readAccess(answer), tokens: refresh === tokens.refresh && isRecent ? tokens : keep(refresh) };
  },

  // Google would take back the access of the whole project, which disconnects the desktop and mobile apps of the account
  // as well (polhem-dev/polhem-md#157). Without the cookie nobody has the refresh token any more.
  end: () => Promise.resolve(false),
};

function keep(refresh: string): Tokens {
  return { refresh, refreshUntil: now() + keptSeconds };
}

function readAccess({ access_token, expires_in }: Record<string, unknown>): Access {
  if (typeof access_token !== 'string' || typeof expires_in !== 'number') {
    throw new ProviderError('no_tokens');
  }
  return { token: access_token, until: now() + expires_in };
}

function ask(env: Env, parameters: Record<string, string>): Promise<Record<string, unknown>> {
  return askForTokens(
    'https://oauth2.googleapis.com/token',
    { client_id: env.GOOGLE_CLIENT_ID, client_secret: env.GOOGLE_CLIENT_SECRET, ...parameters });
}
