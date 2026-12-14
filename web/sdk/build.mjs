import { execSync } from "node:child_process";
import { copyFileSync, readdirSync, rmSync } from "node:fs";

rmSync("dist", { recursive: true, force: true });
execSync("tsc -p tsconfig.build.json", { stdio: "inherit" });
for (const file of readdirSync("src").filter((name) => name.endsWith(".css"))) {
  copyFileSync(`src/${file}`, `dist/${file}`);
}
