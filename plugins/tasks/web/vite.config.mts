import { defineConfig } from "vite";
import { remoteConfig } from "../../vite.remote.mjs";

export default defineConfig(remoteConfig("tasks", 5387));
