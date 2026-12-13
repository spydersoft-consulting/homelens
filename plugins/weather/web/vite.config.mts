import { defineConfig } from "vite";
import { remoteConfig } from "../../vite.remote.mjs";

export default defineConfig(remoteConfig("weather", 5382));
