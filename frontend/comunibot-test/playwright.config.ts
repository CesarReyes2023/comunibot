import { defineConfig } from '@playwright/test';

export default defineConfig({
  testDir: './tests', fullyParallel: false, workers: 1,
  testMatch: process.env.COMUNIBOT_ISOLATED_LIVE_TESTS === '1' ? 'isolated.spec.ts' : process.env.COMUNIBOT_LIVE_TESTS === '1' ? 'live.spec.ts' : 'panel.spec.ts',
  reporter: 'list', timeout: 30000,
  // Real API calls have a 20-second client deadline; mocks retain fast expectations.
  expect: { timeout: process.env.COMUNIBOT_LIVE_TESTS === '1' ? 20000 : 5000 },
  use: {
    baseURL: 'http://127.0.0.1:5184',
    channel: process.env.PLAYWRIGHT_CHANNEL || 'chrome',
    headless: true, viewport: { width: 1440, height: 1000 },
    // Do not record traces or screenshots containing access tokens.
    trace: 'off', screenshot: 'off', video: 'off'
  },
  webServer: { command: 'npm run dev -- --port 5184 --configLoader native', url: 'http://127.0.0.1:5184', reuseExistingServer: false }
});
