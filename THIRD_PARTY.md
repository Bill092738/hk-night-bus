# Assets, libraries and their licences

What this repository contains, where it came from and whether it may be passed on. The per-file list is `assets/LICENSES.csv`; licence texts are in `licenses/` and `assets/fonts/OFL.txt`.

## In the repository

| What | Source | Licence | Redistribution | Commercial use |
|---|---|---|---|---|
| Asphalt (colour, normal), concrete, plaster, shutter textures | [ambientCG](https://ambientcg.com): Asphalt025C, Concrete034, Plaster001, CorrugatedSteel005 | CC0 1.0 | Yes, no conditions | Yes |
| 7 street props `ph_*` (bin, crate, chair, rubbish bag, utility box, hand truck, cardboard box) | [Poly Haven](https://polyhaven.com) | CC0 1.0 | Yes, no conditions | Yes |
| `LXGWWenKaiTC-Bold.ttf` | [LXGW WenKai TC](https://github.com/google/fonts/tree/main/ofl/lxgwwenkaitc) | SIL OFL 1.1 | Yes, with the licence text; not sold on its own | Yes, bundled in the game |
| Shop signs, adverts, packaging, road markings, LED text, paving and tile textures | Drawn by `scripts/make_*.py` and `import_textures.py`; lettering set in LXGW WenKai TC and Noto CJK, whose OFL puts no conditions on images | This project | Set by the project licence | Set by the project licence |
| Buildings, street furniture, bus, taxi, people, three shop interiors | Built by `blender/*.py` | This project | Set by the project licence | Set by the project licence |
| Code, shaders, presets | Written for this project | This project | Set by the project licence | Set by the project licence |

No asset is under a non-commercial or share-alike licence. All shop, product, operator and place names in the game are fictional.

**The project licence has not been chosen yet.** Until a `LICENSE` file is added, the parts marked "This project" are all rights reserved.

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

ShadowDusk (MIT) and xunit (Apache 2.0) are used only to build and test.
