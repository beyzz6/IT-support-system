import { defineConfig, devices } from "@playwright/test";
import process from "node:process";

if (process.env.IT_SUPPORT_TEST_RUN !== "1" ||
    !process.env.IT_SUPPORT_TEST_SQL || !process.env.IT_SUPPORT_TEST_JWT) {
  throw new Error("E2E requires explicitly configured isolated SQL and JWT settings. Run scripts/test-isolated.ps1.");
}

const frontend = "http://localhost:5193";
const backend = "http://localhost:5194";

export default defineConfig({
  testDir: "./tests/e2e",
  outputDir: "./test-results",
  workers: 1,
  retries: 0,
  use: { baseURL: frontend, trace: "off", screenshot: "off", video: "off" },
  projects: [{ name: "chrome", use: { ...devices["Desktop Chrome"], channel: "chrome" } }],
  webServer: [
    {
      command: "dotnet run --project ../backend/ITSupportAPI/ITSupportAPI.csproj --configuration Release --no-build --no-launch-profile -- --environment Testing",
      url: backend + "/api/Incident/dashboard",
      env: {
        ASPNETCORE_ENVIRONMENT: "Testing",
        DOTNET_ENVIRONMENT: "Testing",
        ASPNETCORE_URLS: backend,
        Cors__AllowedOrigins__0: frontend,
        Logging__EventLog__LogLevel__Default: "None",
      },
      reuseExistingServer: false,
      timeout: 60_000,
    },
    {
      command: "npm run dev -- --configLoader native --host localhost --port 5193 --strictPort",
      url: frontend,
      env: { VITE_API_BASE_URL: backend + "/api" },
      reuseExistingServer: false,
      timeout: 30_000,
    },
  ],
});
