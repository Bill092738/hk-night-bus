# Working on HK Night Bus

- `NightBus.Core` must never reference MonoGame. Structural choices use `Rand`'s integer methods; never `HashCode.Combine`.
- After changing the generator: `dotnet run --project src/NightBus.Tools -c Release -- check 1000` and `dotnet test -c Release`. Bump `StreetLayout.GeneratorVersion` when existing seeds change.
- After changing anything visible: take screenshots (`--screenshot F.png --exit`, no window opens) from an upper seat, a lower seat and `--outside`, in all three districts (`--km 0.046`, `--km 0.13`, `--km 0.60`) and at the crossroads (`--km 0.194 --signal 28`), and look at them. `--eye S,X,Y` stands a camera anywhere.
- After editing `assets/shaders`, `blender/` or `scripts/make_*.py`: `scripts/build_assets.sh [shaders|modules|furniture|shops|bus|signs]`. Commit the outputs.
- Shaders are Shader Model 3 (DesktopGL). `common.fxh` is spliced in by the tool; do not `#include` it.
- Junctions, stops and signals are laid out from `StreetLayout.Junctions`, `.Stops` and `Signals`; dimensions and their sources are in `docs/references.md`.
- Shops with interiors: `blender/build_shops.py` bakes their light; placement is `StreetLayout.PlanShops`; `NightBus.Tools shops SEED` lists them. Look at them from inside with `--eye` too. Interior budget 45,000 triangles with its people.
- People: `Cast.Street` lists them; `People.cs` poses them in the game and `blender/people.py` does the same sums for the shops, so change both. To change the cast or poses: `scripts/fetch_rocketbox.sh DIR`, `blender/import_people.py`, then `build_assets.sh shops`.
- The README has no screenshots and follows the layout of the author's other projects (MinePractice).
- Cabin light: `blender/cabin.py` bakes `cabin_*.png` (needs Blender from blender.org: `BLENDER=... scripts/build_assets.sh bus`, about 8 minutes on an RTX card). Any change to the bus, its seats or riders needs a new bake; `build_bus.py -- assets 0` rebuilds the model only, for a quick look. Riders are part of `bus.glb`.
- The look is dim and slightly warm, with a short view distance. Check pictures at gamma 1; `--brightness` shows the brightness page.
- Rain has one source, `Weather`; look at `--weather clear`, `heavy` and `storm`. Look parameters scale it in `Preset`.
- Units are metres, Y up, module origin at bottom centre, front facing +Z. Module budgets: A 2,000 triangles, B 500, bus 60,000 without its riders.
- Traffic drives on the left; bus doors are on the left. Signs over the road hang above 5.5 m.
- Period is about 2005: no LED video walls, smartphones, QR codes. No real brands. The walled block is not called Kowloon Walled City.
- Every downloaded asset goes in `assets/LICENSES.csv` and `THIRD_PARTY.md`. No NC licences.
- The author decides how it looks: expose new look parameters in `Preset` and the panel rather than hard-coding them.
