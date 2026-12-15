import { defineConfig } from "@playwright/test";

if (!process.env.WORKFLOW_API_URL || !process.env.WORKFLOW_DEMO_PASSWORD)
  throw new Error("Run the BrowserWorkflowTests backend harness to start the isolated API first.");

export default defineConfig({
  testDir: "./e2e",
  testMatch: "workflow.spec.ts",
  timeout: 120000,
  expect: { timeout: 15000 },
  workers: 1,
  use: { baseURL: "http://localhost:3100", browserName: "chromium", channel: "chrome", headless: true },
  webServer: {
    command: "npm run dev -- --port 3100",
    url: "http://localhost:3100/login",
    reuseExistingServer: false,
    timeout: 60000,
    env: { WORKFLOW_E2E: "1", NEXT_PUBLIC_API_BASE_URL: process.env.WORKFLOW_API_URL },
  },
});
