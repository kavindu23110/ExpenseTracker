import { defineConfig, devices } from "@playwright/test";

/**
 * End-to-end tests against a throwaway copy of the app: the API on 5300 with the ExpenseTracker_E2E
 * database (reset every run) and the web app on 3300. Tests share one household, so they run in order.
 */
export default defineConfig({
  testDir: "./e2e",
  fullyParallel: false,
  workers: 1,
  retries: 0,
  timeout: 120_000,
  expect: { timeout: 10_000 },
  reporter: [["list"], ["html", { open: "never" }]],
  use: {
    baseURL: "http://localhost:3300",
    trace: "retain-on-failure",
    screenshot: "only-on-failure",
  },
  projects: [
    { name: "setup", testMatch: /auth\.setup\.ts/ },
    { name: "desktop", use: { ...devices["Desktop Chrome"], storageState: "e2e/.auth/owner.json" }, dependencies: ["setup"], testIgnore: /auth\.setup\.ts/ },
  ],
  webServer: [
    { command: "node e2e/start-api.mjs", url: "http://localhost:5300/health", timeout: 240_000, reuseExistingServer: false, stdout: "pipe" },
    {
      command: "npx next dev -p 3300",
      url: "http://localhost:3300",
      timeout: 180_000,
      reuseExistingServer: false,
      env: { API_URL: "http://localhost:5300", NEXT_DIST_DIR: ".next-e2e" },
    },
  ],
});
