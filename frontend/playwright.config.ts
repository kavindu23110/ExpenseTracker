import { defineConfig, devices } from "@playwright/test";
import { OWNER_SESSION } from "./e2e/helpers";

/**
 * End-to-end tests against a throwaway copy of the app: the API on 5300 with the ExpenseTracker_E2E
 * database (reset every run) and the web app on 3300. Tests share one server, so they run in order.
 * Two runs can go side by side when each has its own E2E_GROUP, E2E_API_PORT and E2E_WEB_PORT.
 */
const group = process.env.E2E_GROUP ?? "";
const apiPort = process.env.E2E_API_PORT ?? "5300";
const webPort = process.env.E2E_WEB_PORT ?? "3300";

export default defineConfig({
  testDir: "./e2e",
  outputDir: `test-results${group && `/${group}`}`,
  fullyParallel: false,
  workers: 1,
  retries: 0,
  timeout: 120_000,
  expect: { timeout: 10_000 },
  reporter: [["list"], ["html", { open: "never", outputFolder: `playwright-report${group && `/${group}`}` }]],
  use: {
    baseURL: `http://localhost:${webPort}`,
    trace: "retain-on-failure",
    screenshot: "only-on-failure",
  },
  projects: [
    { name: "setup", testMatch: /auth\.setup\.ts/ },
    { name: "desktop", use: { ...devices["Desktop Chrome"], storageState: OWNER_SESSION }, dependencies: ["setup"], testIgnore: /auth\.setup\.ts/ },
  ],
  webServer: [
    { command: "node e2e/start-api.mjs", url: `http://localhost:${apiPort}/health`, timeout: 240_000, reuseExistingServer: false, stdout: "pipe" },
    {
      command: `npx next dev -p ${webPort}`,
      url: `http://localhost:${webPort}`,
      timeout: 180_000,
      reuseExistingServer: false,
      env: { API_URL: `http://localhost:${apiPort}`, NEXT_DIST_DIR: `.next-e2e${group}` },
    },
  ],
});
