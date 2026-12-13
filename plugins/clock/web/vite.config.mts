import { defineConfig } from "vite";
import { remoteConfig } from "../../vite.remote.mjs";

export default defineConfig(remoteConfig("clock", 5381));
