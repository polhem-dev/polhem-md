import { afterEach, beforeEach, describe, expect, test, vi } from 'vitest';
import { appCallback, appState, Browser, service } from './browser';
import { FakeGitHub } from './github';
import { driveFile, FakeGoogle } from './google';

const session = '__Host-gd';
const day = 86_400;
let google: FakeGoogle;
let browser: Browser;
let logged: string[];

beforeEach(() => {
  google = new FakeGoogle();
  browser = new Browser(google);
  vi.stubGlobal('fetch', google.fetch);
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

describe('Signing in to Google', () => {
  test('Google is asked for a refresh token and for the files the user picks alone', async () => {
    const authorize = await browser.start();
    expect(authorize.origin + authorize.pathname).toBe('https://accounts.google.com/o/oauth2/v2/auth');
    const parameters = Object.fromEntries(authorize.searchParams);
    expect(parameters).toMatchObject({
      redirect_uri: `${service}/google/callback`,
      response_type: 'code',
      scope: driveFile,
      access_type: 'offline',
      prompt: 'consent',
      code_challenge_method: 'S256',
    });
    expect(parameters.state).not.toBe(appState);
    expect(browser.lines.get('__Host-gd-flow')).toMatch(/; Path=\/; Secure; HttpOnly; SameSite=Lax; Max-Age=600$/);
  });

  test('The popup ends at the app, and the cookie out of reach of scripts lasts 180 days', async () => {
    expect(await browser.signIn()).toBe(`${appCallback}?state=${appState}`);
    expect([...browser.jar.keys()]).toEqual([session]);
    const line = browser.lines.get(session)!;
    expect(line).toMatch(/; Path=\/; Secure; HttpOnly; SameSite=Strict; Max-Age=155(52000|51999)$/);
    for (const token of google.issued) {
      expect(line).not.toContain(token);
    }
  });

  test('Without keeping sign-ins the cookie ends with the browser session, also after it is written again', async () => {
    await browser.signIn('0');
    expect(browser.lines.get(session)).not.toContain('Max-Age');
    later(2 * day);
    const response = await browser.post('/google/token');
    expect(response.headers.getSetCookie()).toHaveLength(1);
    expect(browser.lines.get(session)).not.toContain('Max-Age');
  });

  test('Declining comes back as access_denied', async () => {
    const authorize = await browser.start();
    const response = await browser.callback({ error: 'access_denied', state: authorize.searchParams.get('state')! });
    expect(response.headers.get('Location')).toBe(`${appCallback}?state=${appState}&error=access_denied`);
    expect(browser.jar.size).toBe(0);
  });

  test.each([
    ['without a refresh token', () => { google.givesRefreshToken = false; }, 'no_tokens'],
    ['without the files', () => { google.scope = 'openid'; }, 'no_scope'],
    ['that is refused', () => { google.error = 'invalid_grant'; }, 'invalid_grant'],
    ['that does not come', () => { google.down = true; }, 'unreachable'],
  ])('An answer %s is no sign-in', async (_, arrange, code) => {
    arrange();
    expect(await browser.signIn()).toBe(`${appCallback}?state=${appState}&error=server_error`);
    expect(browser.jar.size).toBe(0);
    expect(logged.join()).toContain(`{"endpoint":"GET /google/callback","google":"${code}"}`);
  });

  test.each([
    ['files', { allow_multiple: 'true', mimetypes: 'text/markdown' }],
    ['folder', { allow_folder_selection: 'true', mimetypes: 'application/vnd.google-apps.folder' }],
    ['filesAndFolders', {
      allow_multiple: 'true', allow_folder_selection: 'true', mimetypes: 'text/markdown,application/vnd.google-apps.folder',
    }],
  ])('Picking %s shows Google\'s picker in the popup, and the app gets the IDs with a new sign-in', async (pick, expected) => {
    await browser.signIn();
    const before = browser.jar.get(session);
    const authorize = await browser.start('1', pick);
    const { trigger_onepick, allow_multiple, allow_folder_selection, mimetypes, prompt } = Object.fromEntries(authorize.searchParams);
    expect({ allow_multiple, allow_folder_selection, mimetypes }).toEqual({ allow_multiple: undefined, allow_folder_selection: undefined, ...expected });
    expect({ trigger_onepick, prompt }).toEqual({ trigger_onepick: 'true', prompt: 'consent' });
    const response = await browser.callback(
      { code: google.allow(authorize), state: authorize.searchParams.get('state')!, picked_file_ids: '1a_B-c,2d' });
    const back = new URL(response.headers.get('Location')!);
    expect(Object.fromEntries(back.searchParams)).toEqual({ state: appState, picked_file_ids: '1a_B-c,2d' });
    expect(browser.jar.get(session)).not.toBe(before);
    expect(logged.join()).not.toContain('1a_B-c');
  });

  test('Closing the picker leaves the sign-in there was', async () => {
    await browser.signIn();
    const before = browser.jar.get(session);
    const authorize = await browser.start('1', 'files');
    const response = await browser.callback({ error: 'access_denied', state: authorize.searchParams.get('state')! });
    expect(response.headers.get('Location')).toBe(`${appCallback}?state=${appState}&error=access_denied`);
    expect(browser.jar.get(session)).toBe(before);
  });

  test('IDs that were not asked for, or do not look like IDs, are not passed on', async () => {
    for (const [pick, ids] of [[undefined, '1a'], ['files', '1a&error=x'], ['files', '']] as const) {
      const authorize = await browser.start('1', pick);
      const response = await browser.callback(
        { code: google.allow(authorize), state: authorize.searchParams.get('state')!, picked_file_ids: ids });
      expect(response.headers.get('Location')).toBe(`${appCallback}?state=${appState}`);
    }
  });

  test('Only what a provider knows can be picked', async () => {
    expect((await browser.send(`/google/start?state=${appState}&pick=constructor`)).status).toBe(400);
    expect((await browser.send(`/github/start?state=${appState}&pick=files`)).status).toBe(400);
  });

  test('A callback this browser did not begin is refused', async () => {
    const authorize = await new Browser(google).start();
    const theirs = { code: google.allow(authorize), state: authorize.searchParams.get('state')! };
    expect((await browser.callback(theirs)).status).toBe(400);
    expect(google.issued).toEqual([]);
  });

  test('A link on another site does not begin a sign-in', async () => {
    const response = await browser.send(`/google/start?state=${appState}`, { headers: { 'Sec-Fetch-Site': 'cross-site' } });
    expect(response.status).toBe(403);
  });
});

describe('Getting Google\'s token', () => {
  test('Each request gets a new token, and the cookie stays as it is for a day', async () => {
    await browser.signIn();
    const response = await browser.post('/google/token');
    const { access_token, expires_at } = await response.json<{ access_token: string; expires_at: number }>();
    expect(access_token).toBe(google.issued.at(-1));
    expect(expires_at - Date.now() / 1000).toBeCloseTo(3599, -1);
    expect(response.headers.getSetCookie()).toEqual([]);
    expect(await browser.accessToken()).not.toBe(access_token);
  });

  test('The sign-in lasts 180 days from its last use', async () => {
    await browser.signIn();
    for (let i = 0; i < 3; i++) {
      later(179 * day);
      expect((await browser.post('/google/token')).status).toBe(200);
      expect(browser.lines.get(session)).toContain('Max-Age=155');
    }
    later(181 * day);
    expect((await browser.post('/google/token')).status).toBe(401);
  });

  test('A new refresh token replaces the old one', async () => {
    google.rotates = true;
    await browser.signIn();
    const [first] = google.live;
    await browser.post('/google/token');
    google.live.delete(first!);
    expect((await browser.post('/google/token')).status).toBe(200);
  });

  test('Access the user took back needs a new sign-in', async () => {
    await browser.signIn();
    google.live.clear();
    const response = await browser.post('/google/token');
    expect(response.status).toBe(401);
    expect(await response.json()).toEqual({ error: 'sign_in_needed' });
    expect(response.headers.getSetCookie()).toEqual([]);
  });

  test.each([null, 'invalid_client', 'temporarily_unavailable'])('Another failure is not a sign-out (%s)', async error => {
    await browser.signIn();
    google.down = error === null;
    google.error = error;
    const response = await browser.post('/google/token');
    expect(response.status).toBe(502);
    expect(await response.json()).toEqual({ error: 'server_error' });
    google.down = false;
    google.error = null;
    expect((await browser.post('/google/token')).status).toBe(200);
  });

  test('Keeping sign-ins can be turned off for a sign-in that exists', async () => {
    await browser.signIn();
    await browser.post('/google/token', { keep: false });
    expect(browser.lines.get(session)).not.toContain('Max-Age');
  });
});

describe('Signing out of Google', () => {
  test('The cookie goes, and the access of the other apps stays', async () => {
    await browser.signIn();
    expect(await (await browser.post('/google/signout')).json()).toEqual({ revoked: false });
    expect(browser.jar.size).toBe(0);
    expect(google.live.size).toBe(1);
  });
});

describe('Google and GitHub', () => {
  test('Sign-ins to both, under way at once, stay apart', async () => {
    const github = new FakeGitHub();
    const other = new Browser(github);
    vi.stubGlobal('fetch', (address: RequestInfo | URL, init?: RequestInit) =>
      new URL(new Request(address).url).host === 'oauth2.googleapis.com' ? google.fetch(address, init) : github.fetch(address, init));
    other.jar = browser.jar;
    const atGoogle = await browser.start();
    const atGitHub = await other.start();
    await browser.callback({ code: google.allow(atGoogle), state: atGoogle.searchParams.get('state')! });
    await other.callback({ code: github.allow(atGitHub), state: atGitHub.searchParams.get('state')! });
    expect([...browser.jar.keys()].sort()).toEqual([session, '__Host-gh']);
    expect(await other.accessToken()).toBe(github.issued[0]);
    await other.post('/github/signout');
    expect((await browser.post('/google/token')).status).toBe(200);
  });

  test('The cookie of one is not taken for the other\'s', async () => {
    await browser.signIn();
    browser.jar.set('__Host-gh', browser.jar.get(session)!);
    expect((await browser.post('/github/token')).status).toBe(401);
  });

  test('The logs hold nothing secret', async () => {
    const authorize = await browser.start();
    const code = google.allow(authorize);
    await browser.callback({ code, state: authorize.searchParams.get('state')! });
    const cookies = [...browser.jar.values()];
    await browser.post('/google/token');
    google.error = 'invalid_grant';
    await browser.post('/google/token');
    await browser.post('/google/signout');
    const text = logged.join('\n');
    expect(text).toContain('{"endpoint":"POST /google/token","google":"invalid_grant"}');
    for (const secret of [...google.issued, ...cookies, code, appState, 'google-secret', '?']) {
      expect(text).not.toContain(secret);
    }
  });
});
