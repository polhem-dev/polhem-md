/** The settings in wrangler.jsonc and the Worker's secrets. */
export interface Env {
  /** Where this service runs. */
  SERVICE_ORIGIN: string;
  /** The only origin whose scripts may call this service. */
  APP_ORIGIN: string;
  /** The app's page that takes the end of a sign-in from the popup. */
  APP_CALLBACK: string;
  GITHUB_CLIENT_ID: string;
  GITHUB_CLIENT_SECRET: string;
  GOOGLE_CLIENT_ID: string;
  GOOGLE_CLIENT_SECRET: string;
  /** `id:key` pairs separated by commas. The first key seals; the others only open what was sealed before a rotation. */
  COOKIE_KEYS: string;
  RATE_LIMIT: RateLimit;
}
