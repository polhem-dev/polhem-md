import { env as settings } from 'cloudflare:workers';
import type { Env } from '../src/env';
import worker from '../src/index';

export const app = 'https://md.polhem.dev';
export const service = 'https://auth.polhem.dev';
export const appCallback = `${app}/app/_content/Polhem.OAuth2.Wasm/callback.html`;
export const appState = '0123456789abcdef';

/** A stand-in for a provider. */
interface Fake {
  /** The first part of the endpoints' paths. */
  readonly id: string;
  /** The user allowing the app: gives the code for an authorization address. */
  allow(authorize: URL): string;
}

/** A browser as far as the service sees it: it keeps the cookies. Each has an IP address of its own. */
export class Browser {
  jar = new Map<string, string>();
  /** The last Set-Cookie line of each cookie. */
  readonly lines = new Map<string, string>();
  env = settings as unknown as Env;
  readonly #address = crypto.randomUUID();

  constructor(readonly provider: Fake) {}

  async send(path: string, init: RequestInit = {}): Promise<Response> {
    const headers = new Headers(init.headers);
    headers.set('CF-Connecting-IP', this.#address);
    if (this.jar.size > 0) {
      headers.set('Cookie', [...this.jar].map(([name, value]) => `${name}=${value}`).join('; '));
    }
    const request = new Request(new URL(path, service), { ...init, headers }) as Parameters<typeof worker.fetch>[0];
    const response = await worker.fetch(request, this.env);
    for (const line of response.headers.getSetCookie()) {
      const [, name, value] = /^([^=]+)=([^;]*)/.exec(line)!;
      this.lines.set(name!, line);
      if (line.includes('Max-Age=0')) {
        this.jar.delete(name!);
      } else {
        this.jar.set(name!, value!);
      }
    }
    return response;
  }

  /** Opens the popup and returns the address at the provider it is sent to. */
  async start(keep = '1', pick?: string): Promise<URL> {
    const response = await this.send(`/${this.provider.id}/start?state=${appState}&keep=${keep}${pick ? `&pick=${pick}` : ''}`);
    return new URL(response.headers.get('Location')!);
  }

  /** A whole sign-in. Returns the address the popup ends at. */
  async signIn(keep = '1'): Promise<string> {
    const authorize = await this.start(keep);
    const response = await this.callback({ code: this.provider.allow(authorize), state: authorize.searchParams.get('state')! });
    return response.headers.get('Location')!;
  }

  callback(parameters: Record<string, string>): Promise<Response> {
    return this.send(`/${this.provider.id}/callback?${new URLSearchParams(parameters)}`);
  }

  post(path: string, body: unknown = {}, headers: Record<string, string> = {}): Promise<Response> {
    // .NET's HttpClient adds the charset.
    return this.send(path, {
      method: 'POST',
      headers: { Origin: app, 'Content-Type': 'application/json; charset=utf-8', ...headers },
      body: JSON.stringify(body),
    });
  }

  async accessToken(): Promise<string> {
    return (await (await this.post(`/${this.provider.id}/token`)).json<{ access_token: string }>()).access_token;
  }
}
