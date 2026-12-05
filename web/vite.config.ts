import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
export default defineConfig({
    plugins: [react()],
    build: { outDir: "../src/SkyartGuard.Service/wwwroot", emptyOutDir: true },
    server: {
        proxy: {
            "/api": { target: "https://localhost:7443", secure: false },
            "/auth": { target: "https://localhost:7443", secure: false },
        },
    },
});
