# The web page

<https://bill092738.github.io/hk-night-bus/>: what the game is, a street to try in the browser, and the downloads. A static page on GitHub Pages with no server of its own.

It is built like [MinePractice's page](https://github.com/Bill092738/MinePractice/tree/main/site): TypeScript, [Vite](https://vite.dev) and IBM's [Carbon Design System](https://github.com/carbon-design-system/carbon), here in the dark Gray 100 theme with orange (`#ff6a1a`) in place of Carbon's blue. What is written on the orange is dark, because white would be too faint on it.

## Developing

Needs Node.js 24 and the .NET 10 SDK, without any workload.

```sh
export IBM_TELEMETRY_DISABLED=true   # Carbon's packages report their installation to IBM otherwise
npm ci
npm run street     # compiles the street generator to WebAssembly, into public/street/
npm run dev        # http://localhost:5173
npm run build      # dist/, as deployed
```

`?seed=1234` opens a certain street, `&s=300` begins 300 m along it, `&view=plan` shows the whole route, `?lang=zh` or `?lang=en` sets the language.

## How it works

| File | What it is |
| --- | --- |
| `index.html` | The page in English. `{{release.*}}` is filled in when building |
| `src/main.ts` | Carbon's components, languages, the download for the visitor's system, "Try a street" |
| `src/strings.ts` | The Chinese text, by the `data-i18n` keys in `index.html` |
| `street/Street.cs` | Runs `NightBus.Core` and hands every surface, light and fact of a street to the page |
| `src/street/view.ts`, `shaders.ts` | Draw it with plain WebGL 2 |
| `scripts/build-street.sh` | Compiles it, into a folder of its own for every build, so that caches cannot mix two |
| `scripts/release-info.ts` | Asks GitHub for the newest release |
| `public/ride.mp4` | Recorded from the game: `--n28 --km 0.115 --seat U01A --yaw 8 --level 3 --record F.mp4` |

- **Try a street.** The browser runs the game's own generator, the same C# code compiled to WebAssembly, so a number gives the same route, houses, signs and lit windows as `NightBus --seed` does. The picture is a simpler one than the game's: light from a map painted from above, one mirror image for the wet ground. About 2 MB are fetched when the section comes into view, not before.
- **Download links** are looked up while building, because the names of the packages contain the version. `release.yml` rebuilds the page after each release.
- **Deployment.** `.github/workflows/pages.yml` runs on every push to `main`. Under Settings, Pages, the source has to be "GitHub Actions".
