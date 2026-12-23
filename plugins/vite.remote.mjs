import { federation } from "@module-federation/vite";
import { shared } from "@spydersoft/homelens-sdk/federation";
import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";

/** Vite settings for a remote that exposes src/Widget.tsx. */
export const remoteConfig =
  (name, port) =>
  ({ command }) => ({
    // Relative in builds: the host decides where a plugin's files are served from.
    base: command === "build" ? "./" : "/",
    plugins: [
      federation({
        name,
        filename: "remoteEntry.js",
        manifest: true,
        exposes: { "./widget": "./src/Widget.tsx" },
        shared,
        dts: false,
      }),
      react(),
      tailwindcss(),
    ],
    server: { port },
    build: { target: "es2023", cssTarget: "safari15" },
  });
