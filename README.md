# 香港夜間巴士 · HK Night Bus

A quiet 3D ride on the top deck of a fictional Hong Kong night bus, around 2005: rain, fog, sodium light and neon.
This is the **stage 1 look demo**: one seeded street of about 800 m with four stops: a harbour-front terminus, an old shopping street with a signalled crossroads and a T-junction, then a dense walled block. The bus calls at each stop, opens its doors and waits at red lights; a full ride takes about three minutes. Rain falls, runs down the glass and pools on the road, and a few shops along the way (a convenience store, a ramen bar, an izakaya) have modelled interiors. All shop names, the bus company and the route are fictional.

![Heavy rain from the upper deck](docs/images/rain.jpg)
![Convenience store](docs/images/shop-convenience.jpg)
![Ramen bar](docs/images/shop-ramen.jpg)
![Izakaya](docs/images/shop-izakaya.jpg)
![Harbour terminus](docs/images/terminus.jpg)
![Waiting at the crossroads](docs/images/junction.jpg)
![Bus stop](docs/images/stop.jpg)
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
| R | weather: automatic, clear, light, moderate, heavy, storm |
| Tab | tuning panel: every look parameter as a slider, saved to `assets/presets/*.json` |
| F11 / F12 | fullscreen / screenshot into `out/` |
| H / Esc | hide text / quit |

On a weak GPU add `-- --scale 0.75`. `-- --help` lists everything.

## Without a window

```bash
G="dotnet run --project src/NightBus.Game -c Release --"
$G --seed 1234 --km 0.60 --seat U01A --preset walled --screenshot out/a.png --exit
$G --record out/clip.mp4 --seconds 30        # needs ffmpeg
$G --km 0.194 --signal 28 --screenshot out/b.png --exit     # pick a moment of the traffic lights
$G --eye 207,-3.4,1.6 --yaw 80 --screenshot out/c.png --exit  # stand anywhere in the street
$G --km 0.15 --weather storm --screenshot out/d.png --exit   # or --rain 0.4
$G --bench 300
dotnet run --project src/NightBus.Tools -c Release -- shops 1234   # where the shops with interiors are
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
| `docs/architecture.md` | diagrams of the modules, a rendered frame and the ride |
| `docs/references.md` | real-world dimensions behind the junctions, stops and terminus |
| `assets/` | generated modules, textures, compiled shaders, presets; sources and licences in `LICENSES.csv` |

Generated assets are committed, so Blender is only needed to change them. Shaders compile on Linux without Wine, using [ShadowDusk](https://kaltinril.github.io/ShadowDusk/).

## Not in the demo yet

Sound, story, getting off at a stop and walking into the shops, passengers boarding, turning at junctions, and the other districts. 

## Licences

Code is under the [MIT licence](LICENSE). The project's own models and textures are under [CC BY 4.0](LICENSE-ASSETS.txt): use them freely, with credit. Third-party assets and libraries keep their own terms, listed in [THIRD_PARTY.md](THIRD_PARTY.md).
