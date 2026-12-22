import { cloudflareTest } from '@cloudflare/vitest-plugin';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [cloudflareTest({
    wrangler: { configPath: './wrangler.jsonc' },
    miniflare: { bindings: { GITHUB_CLIENT_SECRET: 'test-secret', COOKIE_KEYS: `1:${'A'.repeat(43)}` } },
  })],
});
