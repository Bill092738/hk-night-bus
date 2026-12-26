<div align="center">

# HK Night Bus · 香港夜間巴士

**A quiet ride through a rainy Hong Kong night, around 2005.**

![Status](https://img.shields.io/badge/status-agile%20development-brightgreen)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![Assets: CC BY 4.0](https://img.shields.io/badge/assets-CC%20BY%204.0-lightgrey.svg)](LICENSE-ASSETS.txt)
![C#](https://img.shields.io/badge/game-C%23%20%C2%B7%20MonoGame%203.8-512bd4)
![Blender](https://img.shields.io/badge/models-Python%20%C2%B7%20Blender%205-e87d0d)
![Platforms](https://img.shields.io/badge/platforms-Linux%20%C2%B7%20Windows%20%C2%B7%20macOS-2e7d32)

</div>

HK Night Bus is a small 3D game about sitting on the top deck of a night bus
and looking out of the window: rain on the glass, sodium lamps, neon, wet
tarmac, people with umbrellas. There is nothing to win. You pick a seat and
the bus drives.

Every street is generated from a seed. It starts at a harbour terminus, runs
through an old shopping street with a crossroads and ends in a dense walled
block. The city, the bus company, the route and all shop names are fictional.

**[Web page and downloads](https://bill092738.github.io/hk-night-bus/)** · [All releases](https://github.com/Bill092738/hk-night-bus/releases)

> **Status: agile development.** The game grows in small steps, each of them
> playable, and what comes next is decided along the way. The
> [changelog](docs/CHANGELOG.md) has what is new and what is planned,
> [Limitations](#limitations) what is still missing.

## Contents

- [Features](#features)
- [Quick start](#quick-start)
- [Controls](#controls)
- [Command line](#command-line)
- [Architecture](#architecture)
- [Rebuilding the assets](#rebuilding-the-assets)
- [Project structure](#project-structure)
- [Limitations](#limitations)
- [Documentation](#documentation)
- [License](#license)

## Features

Checked ones work today.

- [x] **A bus ride.** Double-decker with free seats on both decks, modelled inside and out after Hong Kong buses of the time, with an invented operator. You walk from seat to seat, stairs included. It keeps to the left, calls at every stop, opens its doors and waits at red lights.
- [x] **House fronts.** Balconies, bay windows, light wells, stair towers and fire escapes, and narrow towers between low houses.
- [x] **Roundabouts.** On about one route in five a narrow street meets the wide road at one, with a bed of trees in the middle.
- [x] **A terminus.** Five bays with a colour and a letter each, lines on the ground, a board with a map, crossings and signs to the taxis and the ferry. Walk to a bus, open its door, tap your card and choose a seat; then it leaves.
- [x] **Every bus is a story.** One takes you on a free ride, the others, each with its own number and colours, into their stories.
- [x] **Generated routes.** Every ride has its own: 6 to 10 stops, crossroads where the bus waits for the green light and turns, and things that happen on the way, from a stalled taxi to a power cut.
- [x] **Generated streets.** Another seed is another street: buildings, signs, shops, people and traffic. The same seed is always the same street.
- [x] **Weather.** Clear to rainstorm, or changing by itself. Rain falls, runs down the glass, drips from awnings, fills puddles and dries up again.
- [x] **Shops with interiors.** A convenience store, a ramen bar, an izakaya and a bakery, a few on each street. Those at the terminus can be walked into, and four stairways climbed.
- [x] **People.** Twelve passers-by and a cook, who wait, sit, work and walk over the crossing.
- [x] **Light.** Path traced light inside the bus, shadows that sweep through it as lamps and neon pass, and the cabin mirrored in its own windows.
- [x] **A dark night.** The picture is dim and warm on purpose. A brightness page on the first start fits it to your screen.
- [x] **Stories.** A story is a folder with two text files: its own route, scenes, weather, dialogue, choices and camera. No code needed. See [docs/stories.md](docs/stories.md).
- [x] **Saves.** By itself, at every line and choice, as readable JSON. See [docs/saves.md](docs/saves.md).
- [x] **Menu and settings.** Picture quality, frame rate, language and more, changed while you look at the street.
- [x] **Voices.** The story and the stop announcements are spoken in Cantonese, Mandarin or English, whatever language the text is in. The voices are computer-generated.
- [x] **Sound.** Rain, engine, doors, bell, crossing, thunder. Upstairs you hear the roof, downstairs the engine.
- [x] **Chinese and English.** Menus, key hints and stories. The signs in the street stay Chinese.
- [x] **Tuning panel.** Every look parameter is a slider, saved per district.
- [ ] **Getting off.** Leave the bus at a stop and walk into the shops.
- [ ] **More city.** Other districts.

## Quick start

To play, download a package for Linux, Windows or macOS from the [releases](https://github.com/Bill092738/hk-night-bus/releases), unpack it and start it.

To run it from the source, you need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and a graphics card. All assets are in the repository.

```sh
git clone https://github.com/Bill092738/hk-night-bus.git
cd hk-night-bus
dotnet run --project src/NightBus.Game -c Release
```

On a weak graphics card, set **Quality** to Low in the settings, or add `-- --level 0`.
The first page has **L** for English.

## Controls

The keys that work are listed along the bottom of the picture; the settings can move the list to the top or turn it off.

| Key | |
| --- | --- |
| Mouse | Look around |
| 1–5 | Walk to a seat: three upstairs, two downstairs |
| W A S D | Walk, at the terminus; Shift hurries, Space takes the nearest bus |
| E / click | Use what the dot is on: a bus door, the door of a taxi and its driver, the board, the stairs, a seat. Space while walking sits down at once |
| F | Get off at an interchange, to change to the bus in front |
| Q | The bag: the wheel, ← → or 1–5 choose, Space or a click takes a thing out, the mouse turns it, Q puts it back |
| C | Watch from the street |
| Space | Stop or start the bus |
| R | Weather: automatic, clear, light, moderate, heavy, storm |
| N | New street |
| M / Esc | Menu: stories, settings, quit |
| B | Brightness |
| Tab | Tuning panel; before the bus leaves the terminus also the seed of the street |
| F11 / F12 | Fullscreen / save a picture to `out/` |
| H | Hide text |

In a story:

| Key | |
| --- | --- |
| Space, Enter, click | Go on |
| ↑ ↓, wheel, 1–4 | Choose |
| A / L | Go on by itself / what has been said |
| Q | The bag; the line waits |
| Esc | Menu |

## Command line

`--km`, `--seat`, `--outside`, `--eye` and `--story` skip the main menu. The game can also render without a window:

```sh
G="dotnet run --project src/NightBus.Game -c Release --"
$G --seed 1234 --km 0.60 --seat U01A --screenshot out/a.png --exit
$G --km 0.15 --weather storm --screenshot out/b.png --exit
$G --eye 207,-3.4,1.6 --yaw 80 --screenshot out/c.png --exit   # stand anywhere in the street
$G --record out/clip.mp4 --seconds 30                          # needs ffmpeg
$G --story last-bus --record out/story.mp4 --seconds 150       # plays by itself
$G --bench 300
```

`$G --help` lists everything. `dotnet run --project src/NightBus.Tools -c Release -- shops 1234` tells where the shops of a street are; `-- story stories/last-bus` checks a story.

Clips have sound. `--voice yue`, `cmn`, `en` or `off` chooses the voices.

## Architecture

```text
┌───────────────────┐  models, textures  ┌──────────┐      ┌────────────────────┐
│  blender/         │ ─────────────────▶ │ assets/  │ ───▶ │  NightBus.Game     │ ──▶ window, PNG, video
│  scripts/         │  compiled shaders  │          │      │  MonoGame renderer │
└───────────────────┘                    └──────────┘      └─────────▲──────────┘
                                                                     │ street, ride, signals, weather
                                                           ┌─────────┴──────────┐
                                                   seed ──▶│  NightBus.Core     │
                                                           │  no graphics       │
                                                           └────────────────────┘
```

The core decides what is where and what moves; the game only draws it. That
is why a thousand streets can be checked in about two seconds without a
graphics card. [architecture.md](docs/architecture.md) has diagrams of the
modules, one rendered frame and the ride.

| Layer | Technology |
| --- | --- |
| Generator and rules | C# on .NET 10, standard library only |
| Renderer | [MonoGame](https://monogame.net) DesktopGL 3.8: baked light, soft shadow maps, planar reflections |
| Shaders | HLSL (Shader Model 3), compiled on Linux without Wine by [ShadowDusk](https://kaltinril.github.io/ShadowDusk/) |
| Models | Python scripts for Blender 5; people adapted from [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox) |

## Rebuilding the assets

You only need this to change models, textures or shaders. It takes Blender 5 and Python with Pillow and NumPy. The bus needs the Blender from [blender.org](https://www.blender.org/download/), because Linux packages often lack its denoiser; set `BLENDER` to its path:

```sh
scripts/build_assets.sh                  # everything, or name some: signs modules furniture shops bus shaders
```

Checks and tests:

```sh
dotnet run --project src/NightBus.Tools -c Release -- check 1000
dotnet test -c Release
```

`scripts/publish.sh` makes self-contained packages in `dist/`: folders and archives for Linux and Windows, and an app in a zip for Macs with Apple silicon (`arm64`) or Intel (`x86_64`). All of them can be made on Linux; `scripts/publish.sh osx-arm64` makes just one.

The Mac app needs macOS 13 or later. It is not notarized by Apple, so the first start is blocked: open System Settings > Privacy & Security and click "Open Anyway" ([Apple's guide](https://support.apple.com/guide/mac-help/mh40616/mac)). The zip has the steps in English and Chinese.

Voices and sounds are made by two scripts of their own. Voices need an NVIDIA card with 6 GB and about 12 GB of disk space:

```sh
scripts/setup_voices.sh DIR                                      # once
DIR/env/bin/python scripts/make_voices.py DIR stories/last-bus   # records only what has changed
python3 scripts/make_sounds.py DIR2
```

## Project structure

```text
.
├── src/
│   ├── NightBus.Core/     # Street generator, layout checks, ride, signals, weather, stories
│   ├── NightBus.Game/     # Renderer, input, menus, dialogue, sound, tuning panel
│   └── NightBus.Tools/    # Shader compiler front end, seed checks
├── tests/                 # xunit tests
├── blender/               # Python scripts that build the models
├── scripts/               # Textures, voices, sounds, asset build, packaging
├── stories/               # One folder per story
├── site/                  # The web page, with the street generator as WebAssembly
├── packaging/             # What goes into the Mac app
├── assets/                # Generated and downloaded assets, look presets
├── licenses/              # Licence texts shipped with the packages
└── docs/                  # Design, architecture, real-world references
```

## Limitations

- **Windows and macOS are experimental.** Every release is tried on GitHub's computers: on macOS it draws a picture, on Windows it starts. Nobody has played on either yet.
- **A new street takes 4 to 7 seconds to load**, most of it spent on light and shadow.
- **Passengers in the bus do not act.**
- **You can only get off at an interchange**, to change to the bus in front. Only the shops at the terminus can be walked into.
- **Passengers never get on or off.**

## Documentation

| Document | Contents |
| --- | --- |
| [docs/CHANGELOG.md](docs/CHANGELOG.md) | What changed, and what is planned |
| [docs/architecture.md](docs/architecture.md) | Diagrams of the modules, a rendered frame and the ride |
| [docs/stories.md](docs/stories.md) | How to write a story and lay out a route |
| [docs/saves.md](docs/saves.md) | Where progress and settings are kept, and the format |
| [docs/design.xml](docs/design.xml) | The design document (Chinese) |
| [docs/references.md](docs/references.md) | Real-world dimensions behind the junctions, stops and terminus |
| [THIRD_PARTY.md](THIRD_PARTY.md) | Every asset and library, its source and its licence |

## License

The code is released under the [MIT License](LICENSE) © 2026 Bill092738. The project's own models and textures are under [CC BY 4.0](LICENSE-ASSETS.txt): use them freely, with credit. The AI-generated pictures in [`art/`](art/README.md) are CC0.

Third-party assets and libraries keep their own licenses, listed in [THIRD_PARTY.md](THIRD_PARTY.md). The people come from the Microsoft Rocketbox avatar library (MIT).
