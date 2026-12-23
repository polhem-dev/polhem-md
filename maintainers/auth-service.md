# Sign-in service of the web version

`services/auth` is a Cloudflare Worker, in TypeScript, that signs the web version in to GitHub
([#375](https://github.com/polhem-dev/polhem-md/issues/375)). GitHub's sign-in endpoints refuse a web page's requests and
want a client secret, which a page cannot keep, so the service makes those requests. Everything else, such as reading a
repository, goes straight from the browser to GitHub. The desktop and mobile apps do not use the service.

The web version calls it from `GitHubWebSession` and `BrowserGitHub` ([browser.md](browser.md)).

## How a sign-in goes

1. The app opens `/github/start` in a popup. The service puts its own `state` and the PKCE verifier in a cookie and sends
   the popup to GitHub.
2. GitHub sends the popup back to `/github/callback`. The service trades the code for tokens, seals them in a second
   cookie and sends the popup to the callback page of `Polhem.OAuth2.Wasm` in the app.
3. The app asks `/github/token` for the access token, which it keeps in memory only.

The service stores nothing. The cookie holds the tokens, encrypted with AES-GCM, and scripts cannot read it. A script that
runs in the app's page can still ask for the access token, which lasts eight hours at most, but never gets the refresh
token.

## Endpoints

| Endpoint | Request | Answer |
| --- | --- | --- |
| `GET /github/start` | `state`: 16 to 128 letters, digits, `-` or `_`. `keep=0`: the sign-in ends with the browser session | A redirect to GitHub |
| `GET /github/callback` | From GitHub | A redirect to the app with its `state`, and `error` (`access_denied` or `server_error`) when it failed |
| `POST /github/token` | JSON; `keep` (boolean, optional) changes whether the sign-in outlives the browser session | `access_token` and `expires_at`, in seconds since 1970 |
| `POST /github/signout` | JSON | `revoked`: whether GitHub ended the sign-in |

- The `POST` endpoints answer only the app's origin and need `Content-Type: application/json` and the cookies
  (`credentials: 'include'`).
- `401` with `sign_in_needed` from `/github/token` means signing in again. The cookie stays, because another tab may just
  have refreshed the token; the app asks once more before it believes it. Every other failure (`429`, `500`, `502`, or a
  request that fails altogether, as when the free plan's requests are used up) is not a sign-out, and the app tries later.
- A refresh token works once. The app holds one lock across its tabs (Web Locks) for `/github/token` and
  `/github/signout` together: two refreshes at once would refuse one of them, and a refresh that ends after a sign-out
  would sign the user in again.
- The app sends both with `keepalive`. A page that closes during a refresh would otherwise cancel it after GitHub has used
  up the old refresh token, and the user would have to sign in again. The same happens, rarely, when GitHub refreshes the
  token but its answer does not arrive.
- The service does not know when a token was revoked elsewhere, and goes on giving it until it runs out. When GitHub
  answers `401` to a token, the app asks once more, and treats getting the same token as `sign_in_needed`.
- Signing in again does not end the sign-in there was, whose tokens stay valid at GitHub. An app that still has one signs
  out first. The web app cannot when the earlier sign-out never reached the service: the browser opens a popup only at
  once after a click, with no time to wait for a request.
- Installing the web app on iOS copies Safari's cookies, so both hold the same refresh token until one of them uses it.
  The other one then gets `sign_in_needed`.
- `/github/signout` drops the cookie even when it answers `revoked: false`. The user can then end the sign-in in GitHub's
  settings.

**The answers must stay compatible.** The service is deployed from `main`, while the web app is built from the latest
release, and an installed one can be older still.

## Run and test

Node.js 22.19 or later, in `services/auth`:

```bash
npm ci
```

```bash
npm run check
```

```bash
npm test
```

The tests run in the Workers runtime with a stand-in for GitHub, and need no secret. To run the service itself, copy
`.dev.vars.example` to `.dev.vars`, fill it in and start it with `npm run dev`. The GitHub App then needs the redirect URI
`http://localhost:8787/github/callback`; remove it afterwards. WebKit does not keep these cookies on an `http` address.

## Deployment

`.github/workflows/auth-service.yml` deploys the service when a change to it reaches `main`. Without the
`CLOUDFLARE_API_TOKEN` secret it does nothing.

| Secret | Kept in | What it is |
| --- | --- | --- |
| `GITHUB_CLIENT_SECRET` | The Worker | A client secret of the Polhem MD GitHub App |
| `COOKIE_KEYS` | The Worker | The keys that seal the cookies, as below |
| `CLOUDFLARE_ACCOUNT_ID` | GitHub Actions | The account the Worker runs in |
| `CLOUDFLARE_API_TOKEN` | GitHub Actions | A token that can deploy the Worker |

A deployment fails while the Worker lacks one of its two secrets, so set those with `npx wrangler secret put` before adding
the token to GitHub Actions.

### Rotating the cookie keys

`COOKIE_KEYS` is a list of `id:key` pairs separated by commas. The first pair seals new cookies, and all of them open old
ones. A key is 32 random bytes in base64url:

```bash
openssl rand -base64 32 | tr '+/' '-_' | tr -d '='
```

Put a new pair, with an id not used before, in front of the old one. A cookie moves to the new key at its next refresh.
Removing the old pair signs out everyone whose cookie still uses it, so wait six months, the life of a refresh token, unless
the old key leaked.

### Limits and logs

- The free plan allows 100,000 requests a day and 10 ms of processor time each. Above that the service stops answering until
  midnight UTC; it costs nothing.
- `RATE_LIMIT` allows an IP address 60 requests a minute to each endpoint. Cloudflare counts at each of its locations
  apart, and approximately. It spares GitHub, not the daily 100,000: a refused request counts as well, so only a rate
  limiting rule of the `polhem.dev` zone, which comes before the Worker, can protect those.
- There is no such rule yet. Running out costs nothing and stops only the web version's GitHub connection for the rest of
  the day, while a limit strict enough to help could refuse people who share an address. Add one if the daily requests
  run out. The free plan has one rule, which counts for 10 seconds, blocks for 10 seconds and matches a path, not a host:
  10 requests per 10 seconds from an IP address, for every path, keeps one address below 100,000 a day. It applies to
  every host of the zone that Cloudflare proxies, so check first that `auth.polhem.dev` is still the only one.
- Safari may keep the cookie for seven days only, renewed at each refresh, because the page (GitHub Pages) and the service
  (Cloudflare) are at different IP addresses. This has not been measured.
- The logs hold the endpoint, the status and GitHub's error code. Cloudflare's own log of each request is off and query
  strings are redacted, because the address of the callback carries GitHub's code. Do not log an address, a header or an
  error's message.
