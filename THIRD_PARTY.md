# Assets, libraries and their licences

What this repository contains, where it came from and whether it may be passed on. The per-file list is `assets/LICENSES.csv`; licence texts are in `licenses/` and `assets/fonts/`.

## In the repository

| What | Source | Licence | Redistribution | Commercial use |
|---|---|---|---|---|
| Asphalt and paving (colour, slope, height), concrete, plaster, shutter, fabric, painted metal textures | [ambientCG](https://ambientcg.com): Asphalt031, PavingStones092, Concrete034, Plaster001, CorrugatedSteel005, Fabric032, PaintedMetal001 | CC0 1.0 | Yes, no conditions | Yes |
| 7 street props `ph_*` (bin, crate, chair, rubbish bag, utility box, hand truck, cardboard box) | [Poly Haven](https://polyhaven.com) | CC0 1.0 | Yes, no conditions | Yes |
| Surfaces `room_*` (wood, steel, marble, cloth, plaster) and eight things `room_p_*` | [Poly Haven](https://polyhaven.com) and [ambientCG](https://ambientcg.com); each one is listed in `assets/LICENSES.csv` | CC0 1.0 | Yes, no conditions | Yes |
| 13 people `who_*` and their poses (`assets/people`, `assets/textures/who*`); some of them are also part of the shop and bus models | [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox) avatars and motion clips; made lighter, retextured and posed by `blender/import_people.py` | MIT, © 2020 Microsoft | Yes, with the notice in `licenses/Microsoft-Rocketbox-MIT.txt` | Yes |
| `LXGWWenKaiTC-Bold.ttf` | [LXGW WenKai TC](https://github.com/google/fonts/tree/main/ofl/lxgwwenkaitc) | SIL OFL 1.1 | Yes, with the licence text; not sold on its own | Yes, bundled in the game |
| `FusionPixel12-zh_hk.ttf` | [Fusion Pixel Font](https://github.com/TakWolf/fusion-pixel-font) 12px, built from Ark Pixel, Cubic 11 and Galmuri | SIL OFL 1.1 | Yes, with the licence texts in `assets/fonts/FusionPixel-OFL.txt`; not sold on its own | Yes, bundled in the game |
| Sounds in `assets/sounds`, except `knock_*`, `key_turn`, `chime`, `tap`, `tap_shut`, `blind_*`, `lid_*`, `put_down`, `duck` and `ac_*` | Recordings from [Freesound](https://freesound.org), by way of the [FSD50K](https://zenodo.org/records/4060432) dataset: rain by eaglechopper, BonnyOrbit and blewis20, bus by 13FPanska_Sychra_Petr, bell by Dr. Macak, thunder by ragamuffin, city by kmyers1316, footsteps by carrigsound, zip by paulocorona, bag by DapperDaniel, water by jodybruchon and anochrist, flushing by derjuli, drawers by tmrobin1, switch by hintringer, foil by Anthousai, window by thegoose09, door handle by beetleyourstrulynever, sliding door by Stroms and klangfabrik | CC0 1.0, each clip | Yes, no conditions | Yes |
| Voices in `assets/voice` and `stories/*/voice` | Computer-generated speech, made with [Ming-3.0-tts-0.5B](https://huggingface.co/inclusionAI/Ming-3.0-tts-0.5B) (MIT; the model itself is not included). The voices were designed from descriptions and are not those of real people | CC BY 4.0 | Yes, with credit | Yes |
| `knock_*`, `key_turn`, `chime`, `tap`, `tap_shut`, `blind_*`, `lid_*`, `put_down`, `duck` and `ac_*` sounds | Made by `scripts/make_sounds.py` | CC BY 4.0 | Yes, with credit | Yes |
| Pictures in `art/pictures`, also as `rooms.jpg`, `shopfronts.jpg`, `cab_vinyl.jpg` and `cab_beads.jpg` | Computer-generated from the prompts in `art/`, made with [Z-Image-Turbo](https://huggingface.co/Tongyi-MAI/Z-Image-Turbo) and [FLUX.2 klein 4B](https://huggingface.co/black-forest-labs/FLUX.2-klein-4B) (both Apache 2.0; the models themselves are not included). The people in them are not real | CC0 1.0 | Yes, no conditions | Yes |
| Shop signs, adverts, packaging, road markings and tile textures | Drawn by `scripts/make_*.py` and `import_textures.py`; lettering set in LXGW WenKai TC and Noto CJK, whose OFL puts no conditions on images | CC BY 4.0 | Yes, with credit | Yes |
| Buildings, street furniture, bus with its lightmaps, taxi and other traffic, umbrella, three shop interiors (without the people in them) | Built by `blender/*.py` | CC BY 4.0 | Yes, with credit | Yes |
| Code, shaders, presets | Written for this project | MIT | Yes, with the notice | Yes |

No asset is under a non-commercial or share-alike licence. All shop, product, operator and place names in the game are fictional.

The project's own work has two licences:

- **Code, shaders, scripts, presets and documentation:** MIT, see `LICENSE`.
- **Own models and textures** (the files marked `CC-BY-4.0` in `assets/LICENSES.csv`): CC BY 4.0, see `LICENSE-ASSETS.txt`. Suggested credit: "HK Night Bus by Bill092738, https://github.com/Bill092738/hk-night-bus, CC BY 4.0", with a note if you changed anything.

## Only in packaged builds (`scripts/publish.sh`)

These are downloaded from NuGet and not stored here. The packages carry their licence texts in `licenses/`.

| Library | Licence | Condition when passing on a build |
|---|---|---|
| MonoGame DesktopGL 3.8 | Ms-PL | Keep the notice |
| .NET runtime | MIT | Keep the notice |
| SharpGLTF, ImGui.NET, Dear ImGui, NVorbis, Cyotek.Drawing.BitmapFont | MIT | Keep the notice |
| FontStashSharp, SDL2 | zlib | Do not misstate the origin |
| StbTrueTypeSharp, StbImageSharp | Unlicense or MIT | None under the Unlicense |
| OpenAL Soft | LGPL 2 or later (parts BSD 3-Clause) | Keep the notice, say where the source is (https://github.com/kcat/openal-soft), and leave it a separate library file that can be replaced, as it is now |

## Only on the web page (`site/`)

Downloaded from npm when the page is built, not stored here. Their licence texts are written into the page's `licenses.txt`.

| Library | Licence |
|---|---|
| Carbon Design System (`@carbon/styles`, `@carbon/web-components`) | Apache 2.0 |
| Lit | BSD 3-Clause |
| IBM Plex Sans | SIL OFL 1.1 |
| .NET runtime, as WebAssembly | MIT |

ShadowDusk (MIT) and xunit (Apache 2.0) are used only to build and test.
