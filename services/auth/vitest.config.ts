import { cloudflareTest } from '@cloudflare/vitest-plugin';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [cloudflareTest({
    wrangler: { configPath: './wrangler.jsonc' },
    miniflare: {
      bindings: {
        // Named here as well, because a developer's .dev.vars would otherwise replace the ones in wrangler.jsonc.
        SERVICE_ORIGIN: 'https://auth.polhem.dev',
        APP_ORIGIN: 'https://md.polhem.dev',
        APP_CALLBACK: 'https://md.polhem.dev/app/_content/Polhem.OAuth2.Wasm/callback.html',
        GITHUB_CLIENT_SECRET: 'test-secret',
        GOOGLE_CLIENT_SECRET: 'google-secret',
        COOKIE_KEYS: `1:${'A'.repeat(43)}`,
      },
    },
  })],
});
