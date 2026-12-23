import { federation } from "@module-federation/vite";
import { shared } from "@spydersoft/homelens-sdk/federation";
import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

// The AppHost sets HOST_URL; 8580 is the host's fixed local port.
const host = process.env.HOST_URL ?? "http://localhost:8580";

export default defineConfig(({ mode }) => ({
  plugins: [
    // Remotes are registered at runtime, so none are named here. Tests render the shell without federation.
    mode !== "test" &&
      federation({
        name: "shell",
        remotes: {},
        shared,
        dts: false,
      }),
    react(),
    tailwindcss(),
  ],
  server: {
    port: Number(process.env.PORT ?? 5380),
    proxy: Object.fromEntries(["^/api/", "^/plugins/", "^/livez", "^/readyz"].map((path) => [path, { target: host }])),
  },
  build: { target: "es2023", cssTarget: "safari15" },
  test: {
    environment: "jsdom",
    outputFile: { junit: "./output/test/junit.xml" },
    coverage: {
      reporter: ["cobertura", "lcov", "text-summary"],
      reportsDirectory: "./output/coverage",
      include: ["src/**/*.{ts,tsx}"],
      exclude: ["src/main.tsx", "src/**/*.test.tsx"],
    },
  },
}));
