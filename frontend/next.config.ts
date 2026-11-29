import type { NextConfig } from "next";

const config: NextConfig = {
  distDir: process.env.WORKFLOW_E2E === "1" ? ".next-workflow" : ".next",
};

export default config;
