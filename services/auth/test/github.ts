import { sha256 } from '../src/seal';

/**
 * A stand-in for GitHub, given to the Worker as `fetch`. It checks the client secret and PKCE, and its refresh tokens
 * work once, as GitHub's do.
 */
export class FakeGitHub {
  readonly id = 'github';
  accessSeconds = 28_800;
  /** Answers every request with a page instead of JSON, as GitHub does while it is down. */
  down = false;
  /** Answers the requests for tokens with this error code. */
  error: string | null = null;
  refreshes = 0;
  readonly issued: string[] = [];
  /** The access tokens revoked at GitHub. */
  readonly revoked: string[] = [];
  readonly #codes = new Map<string, string>();
  readonly #live = new Map<string, string>();

  /** The user allowing the app: gives the code for an authorization address. */
  allow(authorize: URL): string {
    const code = `code-${crypto.randomUUID()}`;
    this.#codes.set(code, authorize.searchParams.get('code_challenge')!);
    return code;
  }

  /** The refresh tokens that still work. */
  get liveRefreshTokens(): number {
    return this.#live.size;
  }

  readonly fetch = async (address: RequestInfo | URL, init?: RequestInit): Promise<Response> => {
    const request = new Request(address, init);
    if (this.down) {
      return new Response('<html>Unicorn!</html>', { status: 503 });
    }
    switch (`${request.method} ${request.url}`) {
      case 'POST https://github.com/login/oauth/access_token':
        return Response.json(await this.#tokens(new URLSearchParams(await request.text())));
      case 'DELETE https://api.github.com/applications/Iv23li6TtlbZ2Jm7S41e/token':
        return this.#revoke(request);
      default:
        throw new Error(`Unexpected request: ${request.method} ${request.url}`);
    }
  };

  async #tokens(form: URLSearchParams): Promise<object> {
    if (this.error) {
      return { error: this.error };
    }
    if (form.get('client_id') !== 'Iv23li6TtlbZ2Jm7S41e' || form.get('client_secret') !== 'test-secret') {
      return { error: 'incorrect_client_credentials' };
    }
    if (form.get('grant_type') === 'refresh_token') {
      if (!this.#live.delete(form.get('refresh_token')!)) {
        return { error: 'bad_refresh_token' };
      }
      this.refreshes++;
    } else {
      const challenge = this.#codes.get(form.get('code')!);
      this.#codes.delete(form.get('code')!);
      if (challenge !== await sha256(form.get('code_verifier') ?? '') || form.get('redirect_uri') !== 'https://auth.polhem.dev/github/callback') {
        return { error: 'bad_verification_code' };
      }
    }
    const access = `ghu_${crypto.randomUUID()}`;
    const refresh = `ghr_${crypto.randomUUID()}`;
    this.issued.push(access, refresh);
    this.#live.set(refresh, access);
    return { access_token: access, expires_in: this.accessSeconds, refresh_token: refresh, refresh_token_expires_in: 15_897_600 };
  }

  async #revoke(request: Request): Promise<Response> {
    if (request.headers.get('Authorization') !== `Basic ${btoa('Iv23li6TtlbZ2Jm7S41e:test-secret')}`) {
      return new Response(null, { status: 401 });
    }
    const { access_token } = await request.json<{ access_token: string }>();
    const refresh = [...this.#live].find(([, access]) => access === access_token)?.[0];
    if (!refresh) {
      return new Response(null, { status: 404 });
    }
    this.#live.delete(refresh);
    this.revoked.push(access_token);
    return new Response(null, { status: 204 });
  }
}
