// Fetches the newest GitHub release and writes src/generated/release.json,
// which vite.config.ts puts into the page: the version, its date and direct
// links to the packages. release.yml rebuilds the page after each release.
//
// Runs with Node's built-in TypeScript support (no build step). GITHUB_TOKEN,
// if set, avoids the API's rate limit. Until there is a first release, and
// when GitHub can't be reached from a local build, the buttons lead to the
// releases page. On CI anything else that goes wrong stops the build.
import { mkdirSync, writeFileSync } from "node:fs";

const repo = "Bill092738/hk-night-bus";
const out = new URL("../src/generated/release.json", import.meta.url);

export interface Asset {
  name: string;
  url: string;
  size: number;
}
const packages = {
  linux: /-linux-x86_64\.tar\.gz$/,
  windows: /-windows-x64\.zip$/,
  macArm: /-macos-arm64\.zip$/,
  macIntel: /-macos-x86_64\.zip$/,
  checksums: /^SHA256SUMS$/,
};
export interface ReleaseInfo extends Record<keyof typeof packages, Asset | null> {
  version: string | null;
  publishedAt: string | null;
  pageUrl: string;
}

const nothing: ReleaseInfo = {
  version: null,
  publishedAt: null,
  pageUrl: `https://github.com/${repo}/releases`,
  linux: null,
  windows: null,
  macArm: null,
  macIntel: null,
  checksums: null,
};

async function newest(): Promise<ReleaseInfo> {
  const headers: Record<string, string> = { Accept: "application/vnd.github+json" };
  if (process.env.GITHUB_TOKEN) {
    headers.Authorization = `Bearer ${process.env.GITHUB_TOKEN}`;
  }
  // Not /releases/latest: that one passes over pre-releases.
  const response = await fetch(`https://api.github.com/repos/${repo}/releases?per_page=20`, { headers });
  if (!response.ok) {
    throw new Error(`GitHub answered ${response.status} ${response.statusText}`);
  }
  const releases = (await response.json()) as {
    draft: boolean;
    tag_name: string;
    published_at: string;
    html_url: string;
    assets: { name: string; browser_download_url: string; size: number }[];
  }[];
  const release = releases.find((r) => !r.draft);
  if (!release) {
    console.log("release-info: no release yet; the page links to the releases page");
    return nothing;
  }
  const info: ReleaseInfo = {
    ...nothing,
    version: release.tag_name,
    publishedAt: release.published_at,
    pageUrl: release.html_url,
  };
  for (const [key, pattern] of Object.entries(packages) as [keyof typeof packages, RegExp][]) {
    const asset = release.assets.find((a) => pattern.test(a.name));
    if (!asset) {
      throw new Error(`release ${release.tag_name} has no ${key} package`);
    }
    info[key] = { name: asset.name, url: asset.browser_download_url, size: asset.size };
  }
  console.log(`release-info: ${info.version}`);
  return info;
}

let info = nothing;
try {
  info = await newest();
} catch (error) {
  if (process.env.CI) {
    console.error(`release-info: ${(error as Error).message}`);
    process.exit(1);
  }
  console.warn(`release-info: ${(error as Error).message}; the page links to the releases page instead`);
}
mkdirSync(new URL(".", out), { recursive: true });
writeFileSync(out, JSON.stringify(info, null, 2) + "\n");
