import { afterEach, beforeEach, describe, expect, test, vi } from 'vitest';
import { app, appCallback, appState, Browser, service } from './browser';
import { sha256 } from '../src/seal';
import { FakeGitHub } from './github';

const session = '__Host-gh';
const flow = '__Host-gh-flow';
let github: FakeGitHub;
let browser: Browser;
let logged: string[];

beforeEach(() => {
  github = new FakeGitHub();
  browser = new Browser(github);
  vi.stubGlobal('fetch', github.fetch);
  logged = [];
  for (const level of ['log', 'warn', 'error'] as const) {
    vi.spyOn(console, level).mockImplementation((...values) => { logged.push(JSON.stringify(values)); });
  }
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

function later(seconds: number): void {
  vi.useFakeTimers({ toFake: ['Date'], now: Date.now() + seconds * 1000 });
}

describe('Signing in', () => {
  test('The PKCE challenge is the one in RFC 7636, appendix B', async () => {
    expect(await sha256('dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk')).toBe('E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM');
  });

  test('GitHub is asked with PKCE and a state of the service\'s own', async () => {
    const authorize = await browser.start();
    expect(authorize.origin + authorize.pathname).toBe('https://github.com/login/oauth/authorize');
    expect(authorize.searchParams.get('redirect_uri')).toBe(`${service}/github/callback`);
    expect(authorize.searchParams.get('code_challenge_method')).toBe('S256');
    expect(authorize.searchParams.get('state')).not.toBe(appState);
    expect(browser.lines.get(flow)).toMatch(/; Path=\/; Secure; HttpOnly; SameSite=Lax; Max-Age=600$/);
  });

  test('The popup ends at the app with its state and no token', async () => {
    expect(await browser.signIn()).toBe(`${appCallback}?state=${appState}`);
    expect([...browser.jar.keys()]).toEqual([session]);
  });

  test('The cookie is out of reach of scripts, lasts as long as the refresh token and fits in 4 KB', async () => {
    await browser.signIn();
    const line = browser.lines.get(session)!;
    expect(line).toMatch(/; Path=\/; Secure; HttpOnly; SameSite=Strict; Max-Age=(158975\d\d|15897600)$/);
    expect(line.length).toBeLessThan(4096);
    for (const token of github.issued) {
      expect(line).not.toContain(token);
    }
  });

  test('Without keeping sign-ins the cookie ends with the browser session', async () => {
    await browser.signIn('0');
    expect(browser.lines.get(session)).not.toContain('Max-Age');
  });

  test('Declining comes back as access_denied', async () => {
    const authorize = await browser.start();
    const response = await browser.callback({ error: 'access_denied', state: authorize.searchParams.get('state')! });
    expect(response.headers.get('Location')).toBe(`${appCallback}?state=${appState}&error=access_denied`);
    expect(browser.jar.size).toBe(0);
  });

  test.each(['refused', 'down'])('A code GitHub does not take comes back as server_error (%s)', async kind => {
    const authorize = await browser.start();
    github.down = kind === 'down';
    const response = await browser.callback({ code: 'made-up', state: authorize.searchParams.get('state')! });
    expect(response.headers.get('Location')).toBe(`${appCallback}?state=${appState}&error=server_error`);
    expect(browser.jar.size).toBe(0);
  });

  test('A callback this browser did not begin is refused', async () => {
    const other = new Browser(github);
    const authorize = await other.start();
    const theirs = { code: github.allow(authorize), state: authorize.searchParams.get('state')! };
    expect((await browser.callback(theirs)).status).toBe(400);
    await browser.start();
    expect((await browser.callback(theirs)).status).toBe(400);
    expect(github.issued).toEqual([]);
  });

  test('A sign-in left open for more than ten minutes is refused', async () => {
    const authorize = await browser.start();
    later(601);
    const response = await browser.callback({ code: github.allow(authorize), state: authorize.searchParams.get('state')! });
    expect(response.status).toBe(400);
  });

  test('A link on another site does not begin a sign-in', async () => {
    const path = `/github/start?state=${appState}`;
    expect((await browser.send(path, { headers: { 'Sec-Fetch-Site': 'cross-site' } })).status).toBe(403);
    expect((await browser.send(path, { headers: { 'Sec-Fetch-Site': 'same-site' } })).status).toBe(302);
  });

  test('Requests another site causes leave the app its share of the limit', async () => {
    for (let i = 0; i < 61; i++) {
      await browser.send('/github/start', { headers: { 'Sec-Fetch-Site': 'cross-site' } });
      await browser.callback({});
    }
    expect((await browser.callback({})).status).toBe(429);
    expect((await browser.send(`/github/start?state=${appState}`)).status).toBe(302);
    expect((await browser.post('/github/token')).status).toBe(401);
  });

  test.each([0, 40_000])('Signing in again ends the sign-in it replaces (after %i s)', async seconds => {
    await browser.signIn();
    later(seconds);
    await browser.signIn();
    expect(github.liveRefreshTokens).toBe(1);
    expect((await browser.post('/github/token')).status).toBe(200);
    expect(await (await browser.post('/github/signout')).json()).toEqual({ revoked: true });
    expect(github.liveRefreshTokens).toBe(0);
  });

  test('Giving up on signing in again keeps the sign-in there was', async () => {
    await browser.signIn();
    const authorize = await browser.start();
    expect(browser.lines.get(flow)!.length).toBeLessThan(4096);
    await browser.callback({ error: 'access_denied', state: authorize.searchParams.get('state')! });
    expect(github.revoked).toEqual([]);
    expect((await browser.post('/github/token')).status).toBe(200);
  });

  test.each(['', 'short', 'x'.repeat(129), '0123456789abcde&'])('A malformed state is refused (%s)', async state => {
    expect((await browser.send(`/github/start?state=${encodeURIComponent(state)}`)).status).toBe(400);
  });
});

describe('Getting the token', () => {
  test('A token that still works is given without asking GitHub', async () => {
    await browser.signIn();
    const response = await browser.post('/github/token');
    expect(await response.json()).toEqual({ access_token: github.issued[0], expires_at: expect.any(Number) });
    expect(response.headers.getSetCookie()).toEqual([]);
    expect(response.headers.get('Cache-Control')).toBe('no-store');
    expect(github.refreshes).toBe(0);
  });

  test('A token about to run out is refreshed once', async () => {
    await browser.signIn();
    later(28_800 - 299);
    const renewed = await browser.accessToken();
    expect(renewed).not.toBe(github.issued[0]);
    expect(await browser.accessToken()).toBe(renewed);
    expect(github.refreshes).toBe(1);
  });

  test('A tab that lost the race to refresh keeps the cookie and gets the token when it asks again', async () => {
    await browser.signIn();
    later(28_800);
    const late = new Browser(github);
    late.jar = new Map(browser.jar);
    await browser.post('/github/token');
    const refused = await late.post('/github/token');
    expect(refused.status).toBe(401);
    expect(await refused.json()).toEqual({ error: 'sign_in_needed' });
    expect(refused.headers.getSetCookie()).toEqual([]);
    late.jar = browser.jar;
    expect((await late.post('/github/token')).status).toBe(200);
  });

  test.each([['down', null], ['answering an error', 'incorrect_client_credentials']])(
    'GitHub %s is not a sign-out', async (_, error) => {
      await browser.signIn();
      later(28_800);
      github.down = error === null;
      github.error = error;
      const response = await browser.post('/github/token');
      expect(response.status).toBe(502);
      expect(await response.json()).toEqual({ error: 'server_error' });
      expect(response.headers.getSetCookie()).toEqual([]);
      github.down = false;
      github.error = null;
      expect((await browser.post('/github/token')).status).toBe(200);
    });

  test('No cookie, or one whose refresh token ran out, needs a new sign-in', async () => {
    expect((await browser.post('/github/token')).status).toBe(401);
    await browser.signIn();
    later(15_897_601);
    expect((await browser.post('/github/token')).status).toBe(401);
    expect(github.refreshes).toBe(0);
  });

  test('Keeping sign-ins can be turned off and on for a sign-in that exists', async () => {
    await browser.signIn();
    await browser.post('/github/token', { keep: false });
    expect(browser.lines.get(session)).not.toContain('Max-Age');
    expect((await browser.post('/github/token')).headers.getSetCookie()).toEqual([]);
    await browser.post('/github/token', { keep: true });
    expect(browser.lines.get(session)).toContain('Max-Age');
  });

  test.each([[{ keep: 'no' }], ['text'], [1]])('A body of another shape is refused (%j)', async body => {
    await browser.signIn();
    expect((await browser.post('/github/token', body)).status).toBe(400);
  });
});

describe('Signing out', () => {
  test('This sign-in alone ends at GitHub', async () => {
    const other = new Browser(github);
    await other.signIn();
    await browser.signIn();
    const access = await browser.accessToken();
    expect(await (await browser.post('/github/signout')).json()).toEqual({ revoked: true });
    expect(github.revoked).toEqual([access]);
    expect(github.liveRefreshTokens).toBe(1);
    expect(browser.jar.size).toBe(0);
    expect((await other.post('/github/token')).status).toBe(200);
  });

  test('A sign-in whose access token ran out leaves no refresh token behind', async () => {
    await browser.signIn();
    later(40_000);
    expect(await (await browser.post('/github/signout')).json()).toEqual({ revoked: true });
    expect(github.liveRefreshTokens).toBe(0);
  });

  test.each([0, 40_000])('The cookie goes and the answer says so when GitHub is down (after %i s)', async seconds => {
    await browser.signIn();
    later(seconds);
    github.down = true;
    const response = await browser.post('/github/signout');
    expect(response.status).toBe(200);
    expect(await response.json()).toEqual({ revoked: false });
    expect(browser.jar.size).toBe(0);
  });

  test('Without a sign-in it does nothing', async () => {
    expect(await (await browser.post('/github/signout')).json()).toEqual({ revoked: false });
  });
});

describe('Who may call', () => {
  test('The app gets the headers that let its page read the answer', async () => {
    const preflight = await browser.send('/github/token', { method: 'OPTIONS', headers: { Origin: app } });
    expect(preflight.status).toBe(204);
    expect(preflight.headers.get('Access-Control-Allow-Headers')).toBe('Content-Type');
    for (const response of [preflight, await browser.post('/github/token')]) {
      expect(response.headers.get('Access-Control-Allow-Origin')).toBe(app);
      expect(response.headers.get('Access-Control-Allow-Credentials')).toBe('true');
    }
  });

  test.each(['https://evil.example', 'https://md.polhem.dev.evil.example', 'https://auth.polhem.dev', 'http://md.polhem.dev', 'null'])(
    'Another origin is refused (%s)', async origin => {
      await browser.signIn();
      for (const path of ['/github/token', '/github/signout']) {
        const response = await browser.post(path, {}, { Origin: origin });
        expect(response.status).toBe(403);
        expect(response.headers.get('Access-Control-Allow-Origin')).toBeNull();
        expect((await browser.send(path, { method: 'OPTIONS', headers: { Origin: origin } })).status).toBe(403);
      }
      expect(browser.jar.size).toBe(1);
    });

  test.each(['text/plain', 'application/x-www-form-urlencoded', 'text/plain; application/json'])(
    'A content type a plain form can send is refused (%s)', async type => {
      expect((await browser.post('/github/token', {}, { 'Content-Type': type })).status).toBe(403);
    });

  test.each(['GET /', 'GET /github/token', 'POST /github/start', 'POST /github/callback', 'GET /github/start/', 'PUT /github/token'])(
    'Nothing else answers (%s)', async endpoint => {
      const [method, path] = endpoint.split(' ');
      expect((await browser.send(path!, { method: method! })).status).toBe(404);
    });

  test('Too many requests from one address are refused, in a form the app can read', async () => {
    browser.env = { ...browser.env, RATE_LIMIT: { limit: async () => ({ success: false }) } };
    const response = await browser.post('/github/token');
    expect(response.status).toBe(429);
    expect(response.headers.get('Access-Control-Allow-Origin')).toBe(app);
    expect((await browser.send(`/github/start?state=${appState}`)).status).toBe(429);
  });

  test('The limit in wrangler.jsonc counts each address apart', async () => {
    const statuses = [];
    for (let i = 0; i < 61; i++) {
      statuses.push((await browser.post('/github/token')).status);
    }
    expect(statuses.filter(status => status === 401)).toHaveLength(60);
    expect(statuses.at(-1)).toBe(429);
    expect((await new Browser(github).post('/github/token')).status).toBe(401);
  });
});

describe('The sealed cookies', () => {
  test('A changed cookie counts as none', async () => {
    await browser.signIn();
    const [id, iv, sealed] = browser.jar.get(session)!.split('.');
    const flipped = (sealed![0] === 'A' ? 'B' : 'A') + sealed!.slice(1);
    for (const value of [`${id}.${iv}.${flipped}`, `2.${iv}.${sealed}`, `${id}.${iv}`, `${id}.%%.${sealed}`, 'x', '']) {
      browser.jar.set(session, value);
      expect((await browser.post('/github/token')).status).toBe(401);
    }
  });

  test('The cookie of a sign-in under way is not taken for a finished one', async () => {
    await browser.start();
    browser.jar.set(session, browser.jar.get(flow)!);
    expect((await browser.post('/github/token')).status).toBe(401);
  });

  test('After a rotation the old key still opens, and the new one seals', async () => {
    await browser.signIn();
    const old = browser.env.COOKIE_KEYS;
    browser.env = { ...browser.env, COOKIE_KEYS: `2:${'B'.repeat(42)}A, ${old}` };
    expect((await browser.post('/github/token')).status).toBe(200);
    later(28_800);
    expect((await browser.post('/github/token')).status).toBe(200);
    expect(browser.jar.get(session)).toMatch(/^2\./);
    browser.env = { ...browser.env, COOKIE_KEYS: `2:${'B'.repeat(42)}A` };
    expect((await browser.post('/github/token')).status).toBe(200);
  });
});

describe('Failures and logs', () => {
  test.each(['', 'nonsense', '1:tooshort', `1:${'A'.repeat(43)},`])('Broken keys answer 500 and are not logged (%s)', async keys => {
    browser.env = { ...browser.env, COOKIE_KEYS: keys };
    const response = await browser.post('/github/token');
    expect(response.status).toBe(500);
    expect(await response.json()).toEqual({ error: 'server_error' });
    expect(response.headers.get('Access-Control-Allow-Origin')).toBe(app);
    expect((await browser.send(`/github/start?state=${appState}`)).status).toBe(500);
    expect(logged.join()).not.toContain('AAAA');
  });

  test('The logs name endpoints, statuses and GitHub\'s error codes, and hold nothing secret', async () => {
    const authorize = await browser.start();
    const code = github.allow(authorize);
    const state = authorize.searchParams.get('state')!;
    await browser.callback({ code, state });
    const cookies = [...browser.jar.values()];
    await browser.post('/github/token');
    later(28_800);
    github.error = 'bad_refresh_token';
    await browser.post('/github/token');
    github.error = '<script>';
    await browser.post('/github/token');
    github.error = null;
    await browser.post('/github/signout');
    const text = logged.join('\n');
    expect(text).toContain('{"endpoint":"GET /github/callback","status":302}');
    expect(text).toContain('{"endpoint":"POST /github/token","github":"bad_refresh_token"}');
    expect(text).toContain('unknown_error');
    for (const secret of [...github.issued, ...cookies, code, state, appState, 'test-secret', '<script>', '?']) {
      expect(text).not.toContain(secret);
    }
  });
});
