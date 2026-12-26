import { appendFileSync, existsSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { defineConfig, type Plugin } from "vite";
import type { Asset, ReleaseInfo } from "./scripts/release-info.ts";

// Puts the newest release (src/generated/release.json) into index.html:
// {{release.*}} placeholders become the version, the date and the links.
function releaseInfo(): Plugin {
  return {
    name: "release-info",
    transformIndexHtml(html) {
      const info = JSON.parse(readFileSync(new URL("./src/generated/release.json", import.meta.url), "utf8")) as ReleaseInfo;
      const values: Record<string, string> = {
        version: info.version ?? "",
        date: info.publishedAt?.slice(0, 10) ?? "",
        page: info.pageUrl,
        state: info.version ? "out" : "none",
      };
      for (const key of ["linux", "windows", "macArm", "macIntel", "checksums"] as const) {
        const asset: Asset | null = info[key];
        values[key] = asset?.url ?? info.pageUrl;
        values[`${key}.name`] = asset?.name ?? "";
        values[`${key}.size`] = asset ? `${(asset.size / 1024 / 1024).toFixed(0)}\u00a0MB` : "";
      }
      return html.replace(/\{\{release\.([A-Za-z.]+)\}\}/g, (match, key: string) => {
        if (!(key in values)) {
          throw new Error(`index.html: unknown placeholder ${match}`);
        }
        return values[key].replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/"/g, "&quot;");
      });
    },
  };
}

// Minifying drops the copyright comments of what the site bundles, so their
// licenses ship as a file of their own, linked from the footer. Vite lists
// the scripts and the font; Sass and .NET it doesn't see.
const licenses = "licenses.txt";
function moreLicenses(): Plugin {
  return {
    name: "more-licenses",
    apply: "build",
    buildStart() {
      if (!existsSync(new URL("./public/street/_framework/dotnet.js", import.meta.url))) {
        this.error("public/street is missing: run npm run street first");
      }
    },
    writeBundle({ dir }) {
      const read = (path: string) => readFileSync(new URL(path, import.meta.url), "utf8");
      appendFileSync(
        join(dir!, licenses),
        `\n## @carbon/styles and the @carbon packages it uses (Apache-2.0)\n\nCopyright IBM Corp.\n\n${read("./node_modules/@carbon/styles/LICENSE")}` +
          `\n## .NET runtime, compiled to WebAssembly (MIT)\n\n${read("../licenses/dotnet-MIT.txt")}` +
          `\n## HK Night Bus: code (MIT)\n\n${read("../LICENSE")}\n## HK Night Bus: pictures (CC BY 4.0)\n\n${read("../LICENSE-ASSETS.txt")}`,
      );
    },
  };
}

export default defineConfig({
  // Relative paths: the site lives at /hk-night-bus/ on GitHub Pages, and
  // works from any other path too.
  base: "./",
  plugins: [releaseInfo(), moreLicenses()],
  server: { fs: { allow: [".."] } },     // the colours of the signs are the game's own file
  build: { target: "es2022", license: { fileName: licenses } },
});
