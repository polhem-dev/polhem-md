import { sha256 } from '../src/seal';

const clientId = '342233969311-lcfks2v67lkvockbsap2qm02qnah0mnm.apps.googleusercontent.com';
export const driveFile = 'https://www.googleapis.com/auth/drive.file';

/**
 * A stand-in for Google, given to the Worker as `fetch`. It checks the client secret and PKCE, and its refresh tokens
 * keep working when they are used. It knows no address but the token endpoint, so a request to revoke fails the test.
 */
export class FakeGoogle {
  readonly id = 'google';
  /** Answers every request with a page instead of JSON. */
  down = false;
  /** Answers the requests for tokens with this error code. */
  error: string | null = null;
  /** What the user allowed. */
  scope = driveFile;
  /** Whether a finished authorization gives a refresh token, which Google leaves out for some. */
  givesRefreshToken = true;
  /** Gives another refresh token when one is used, which Google does not do today. */
  rotates = false;
  readonly issued: string[] = [];
  readonly live = new Set<string>();
  readonly #codes = new Map<string, string>();

  allow(authorize: URL): string {
    const code = `4/${crypto.randomUUID()}`;
    this.#codes.set(code, authorize.searchParams.get('code_challenge')!);
    return code;
  }

  readonly fetch = async (address: RequestInfo | URL, init?: RequestInit): Promise<Response> => {
    const request = new Request(address, init);
    if (`${request.method} ${request.url}` !== 'POST https://oauth2.googleapis.com/token') {
      throw new Error(`Unexpected request: ${request.method} ${request.url}`);
    }
    if (this.down) {
      return new Response('<html>Error 502</html>', { status: 502 });
    }
    const answer = await this.#tokens(new URLSearchParams(await request.text()));
    return Response.json(answer, { status: 'error' in answer ? 400 : 200 });
  };

  async #tokens(form: URLSearchParams): Promise<object> {
    if (this.error) {
      return { error: this.error, error_description: 'Something about it.' };
    }
    if (form.get('client_id') !== clientId || form.get('client_secret') !== 'google-secret') {
      return { error: 'invalid_client' };
    }
    const access = { access_token: this.#issue('ya29'), expires_in: 3599, scope: this.scope, token_type: 'Bearer' };
    if (form.get('grant_type') === 'refresh_token') {
      if (!this.live.has(form.get('refresh_token')!)) {
        return { error: 'invalid_grant' };
      }
      return this.rotates ? { ...access, refresh_token: this.#refreshToken() } : access;
    }
    const challenge = this.#codes.get(form.get('code')!);
    this.#codes.delete(form.get('code')!);
    if (form.get('grant_type') !== 'authorization_code' || challenge !== await sha256(form.get('code_verifier') ?? '')
      || form.get('redirect_uri') !== 'https://auth.polhem.dev/google/callback') {
      return { error: 'invalid_grant' };
    }
    return this.givesRefreshToken ? { ...access, refresh_token: this.#refreshToken() } : access;
  }

  #refreshToken(): string {
    const token = this.#issue('1//');
    this.live.add(token);
    return token;
  }

  #issue(prefix: string): string {
    const token = `${prefix}${crypto.randomUUID()}`;
    this.issued.push(token);
    return token;
  }
}
