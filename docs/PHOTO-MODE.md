# Photo mode proposal

Status: proposal, not implemented. Decisions below were made by Bill on
2026-12-29; engineering fill-in is marked as such. Reference points are the
photo modes of Genshin Impact and Cyberpunk 2077, distilled to the
parameters both share and adapted to a game about sitting on a night bus.

Work by 圆头耄耋.

## Goal

A photo mode beside the existing screenshot button (the screenshot stays;
photo mode gets its own key). The point is to step off the seat: frame the
bus, the street and the rain from outside, with real lens controls, and
render the shot at higher resolution than the screen.

## Decisions (Bill, 2026-12-29)

1. **Camera range is limited to the player's camera range.** The photo
   camera flies freely but stays within a radius around where the player
   is; it does not leave the generated street or look at the seams.
2. **Freezing time is optional.** A toggle: freeze everything, or let
   rain and neon keep moving while the bus and people hold still. (Frozen
   rain hangs in the air as lines; moving rain reads as atmosphere.)
3. **Real depth of field.** A proper post-process DOF, not distance fog.
   Focus distance and aperture sliders, autofocus toggle.
4. **Filters are optional presets, kept subtle:** Default (none),
   Retro (2005 compact-camera / film feel), and a 2077-style grade.
   Exposure, contrast, vignette and grain sliders sit under the presets.
   Do not overdo it.
5. **Output is configurable:** resolution (screen / 2x / 4x supersample,
   up to 4K-class), aspect ratio including portrait, PNG. Filename carries
   the seed and stop name so a photo is reproducible from the generator.
6. **Entry is a new key.** The existing screenshot button is kept as is.

## Parameters (distilled from Genshin / 2077, adapted)

- Camera: free flight within the allowed radius, focal length shown as
  equivalent millimetres (24-135mm), roll (for portrait shots), slow
  "precise" movement toggle, reset to seat view.
- Lens: focus distance, aperture, autofocus on/off.
- Scene toggles (the analogue of pose/hide-character): hide UI, hide
  passengers and pedestrians, hide the bus.
- Grade: exposure compensation, contrast, highlights, vignette, grain,
  filter preset + intensity.
- Composition: rule-of-thirds grid, level indicator.
- Presets: save up to three lens+grade combinations.

Not taken from the references: character poses/expressions (no protagonist),
spawnable lights and NPCs (2077), stickers and frames.

## Engineering notes (fill-in, to verify against the code)

- Off-screen render target at the chosen output resolution, reusing the
  normal scene pass; the screenshot button can later share this path.
- DOF as a depth-based post shader (HLSL, Shader Model 3 like the rest);
  needs a depth texture from the scene pass.
- Filters as one grade shader with preset uniforms; intensity lerps
  toward identity so "subtle" is the default.
- Freeze toggle splits simulation time: world actors vs rain/neon.
- Player-facing words via L("中文", "English") like the rest of the game;
  changelog entry when it ships.

## Open questions

- Exact camera radius, and whether it follows the bus or the seat.
- Default output resolution and where photos land on disk
  (Pictures subfolder of the game directory?).
- Which key, and whether photo mode is reachable from the terminus and
  on foot as well as from the seat.
