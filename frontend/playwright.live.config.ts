import { defineConfig } from "@playwright/test";
import workflow from "./playwright.workflow.config";

export default defineConfig({
  ...workflow,
  testMatch: "live-ai.spec.ts",
  timeout: 420000,
});
