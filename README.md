# 香港夜間巴士 · HK Night Bus

A quiet 3D ride on the top deck of a fictional Hong Kong night bus, around 2005: rain, fog, sodium light and neon.
This is the **stage 1 look demo**: one seeded street of about 500 m, an old shopping street that squeezes into a dense walled block. All shop names, the bus company and the route are fictional.

![Upper deck, old town](docs/images/oldtown.jpg)
![Walled block](docs/images/walled.jpg)
![From the pavement](docs/images/outside.jpg)

## Run

Needs the .NET 10 SDK.

```bash
dotnet run --project src/NightBus.Game -c Release
```

| Key | |
|---|---|
| Mouse | look around |
| 1–5 | jump to a preset seat (three upstairs, two downstairs) |
| E | move to the empty seat you are looking at |
| C | watch from the street |
| Space | stop / start the bus |
| N | new street |
| Tab | tuning panel: every look parameter as a slider, saved to `assets/presets/*.json` |
| F11 / F12 | fullscreen / screenshot into `out/` |
| H / Esc | hide text / quit |

On a weak GPU add `-- --scale 0.75`. `-- --help` lists everything.

## Without a window

```bash
G="dotnet run --project src/NightBus.Game -c Release --"
$G --seed 1234 --km 0.29 --seat U01A --preset walled --screenshot out/a.png --exit
$G --record out/clip.mp4 --seconds 30        # needs ffmpeg
$G --bench 300
dotnet run --project src/NightBus.Tools -c Release -- check 1000   # layout checks, no graphics
dotnet test -c Release
```

## Layout

| | |
|---|---|
| `src/NightBus.Core` | seeded generator, checks, ride, seats, presets; no graphics dependency |
| `src/NightBus.Game` | MonoGame DesktopGL renderer, input, tuning panel |
| `src/NightBus.Tools` | shader compiler front end, batch seed checks |
| `blender/` | Python scripts that build every module and the bus |
| `scripts/` | `build_assets.sh` rebuilds generated assets, `publish.sh` packages Linux and Windows |
| `docs/design.xml` | design document (Chinese) |
| `assets/` | generated modules, textures, compiled shaders, presets; sources and licences in `LICENSES.csv` |

Generated assets are committed, so Blender is only needed to change them. Shaders compile on Linux without Wine, using [ShadowDusk](https://kaltinril.github.io/ShadowDusk/).

## Not in the demo yet

Sound, story, stops, junctions, and the other six districts. No code licence has been chosen yet.
