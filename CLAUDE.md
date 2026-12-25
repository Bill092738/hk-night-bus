# Working on HK Night Bus

- `NightBus.Core` must never reference MonoGame. Structural choices use `Rand`'s integer methods; never `HashCode.Combine`.
- After changing the generator: `dotnet run --project src/NightBus.Tools -c Release -- check 1000` and `dotnet test -c Release`. Bump `StreetLayout.GeneratorVersion` when existing seeds change.
- After changing anything visible: take screenshots (`--screenshot F.png --exit`, no window opens) from an upper seat, a lower seat and `--outside`, in both districts (`--km 0.13`, `--km 0.29`), and look at them.
- After editing `assets/shaders`, `blender/` or `scripts/make_signs.py`: `scripts/build_assets.sh [shaders|modules|bus|signs]`. Commit the outputs.
- Shaders are Shader Model 3 (DesktopGL). `common.fxh` is spliced in by the tool; do not `#include` it.
- Units are metres, Y up, module origin at bottom centre, front facing +Z. Module budgets: A 2,000 triangles, B 500, bus 30,000.
- Traffic drives on the left; bus doors are on the left. Signs over the road hang above 5.5 m.
- Period is about 2005: no LED video walls, smartphones, QR codes. No real brands. The walled block is not called Kowloon Walled City.
- Every downloaded asset goes in `assets/LICENSES.csv`. No NC licences.
- The author decides how it looks: expose new look parameters in `Preset` and the panel rather than hard-coding them.
