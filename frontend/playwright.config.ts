import { defineConfig } from "@playwright/test";
export default defineConfig({
  expect: { timeout: 15000 },
  testDir: "./e2e",
  testIgnore: ["**/workflow.spec.ts", "**/live-ai.spec.ts"],
  workers: 1,
  use: { baseURL: "http://localhost:3000", browserName: "chromium", channel: "chrome", headless: true },
  webServer: { command: "npm run dev", url: "http://localhost:3000/login", reuseExistingServer: true, timeout: 60000 }
});
