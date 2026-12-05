import { defineConfig } from "@playwright/test";
export default defineConfig({
    testDir: "e2e",
    workers: 1,
    use: {
        baseURL: process.env.SKYART_TEST_URL ?? "https://localhost:7443",
        ignoreHTTPSErrors: true,
        launchOptions: {
            executablePath: process.env.CHROMIUM_PATH ?? "/usr/bin/chromium",
            args: ["--no-sandbox"],
        },
    },
    reporter: "list",
});
