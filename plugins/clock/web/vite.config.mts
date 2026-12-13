import { federation } from "@module-federation/vite";
import { shared } from "@spydersoft/homelens-sdk/federation";
import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

export default defineConfig(({ command }) => ({
  // Relative in builds: the host decides where a plugin's files are served from.
  base: command === "build" ? "./" : "/",
  plugins: [
    federation({
      name: "clock",
      filename: "remoteEntry.js",
      manifest: true,
      exposes: { "./widget": "./src/Widget.tsx" },
      shared,
      dts: false,
    }),
    react(),
    tailwindcss(),
  ],
  server: { port: 5381 },
  build: { target: "es2023" },
}));
