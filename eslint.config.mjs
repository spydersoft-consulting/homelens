// @ts-check
import reactHooks from "eslint-plugin-react-hooks";
import reactRefresh from "eslint-plugin-react-refresh";
import tseslint from "typescript-eslint";
import { sharedTypeScriptConfig } from "./eslint.shared.mjs";

export default tseslint.config(
  {
    ignores: [
      "**/artifacts/**",
      "**/dist/**",
      "**/output/**",
      "**/wwwroot/**",
      "**/bin/**",
      "**/obj/**",
      "**/.__mf__temp/**",
    ],
  },
  ...sharedTypeScriptConfig({ tsconfigRootDir: import.meta.dirname, files: ["**/*.ts", "**/*.tsx"] }),
  {
    files: ["**/*.tsx"],
    plugins: { "react-hooks": reactHooks, "react-refresh": reactRefresh },
    rules: {
      "react-hooks/rules-of-hooks": "error",
      "react-hooks/exhaustive-deps": "warn",
      "react-refresh/only-export-components": ["warn", { allowConstantExport: true }],
    },
  },
);
