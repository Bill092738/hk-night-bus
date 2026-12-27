# Architecture

## Modules and data

```mermaid
flowchart LR
  subgraph Offline["Offline: scripts/build_assets.sh"]
    BL["blender/*.py<br/>models, baked shop light<br/>path traced cabin lightmaps"]
    PY["scripts/make_*.py<br/>signs, shop atlas"]
    FX["shaders/*.fx<br/>via NightBus.Tools"]
  end
  BL --> AS[("assets/")]
  PY --> AS
  FX --> AS
  RB["Rocketbox avatars<br/>blender/import_people.py"] --> AS
  subgraph Core["NightBus.Core (no graphics)"]
    SEED(["seed"]) --> LAY["StreetLayout<br/>plots, shops, signs, junctions, stops"]
    LAY --> CHK["LayoutCheck"]
    RIDE["Ride<br/>position, speed, doors"]
    SIG["Signals<br/>48 s cycle"] --> RIDE
    SEED --> WEA["Weather<br/>rain, wet, puddles, glass"]
    RIDE -->|speed| WEA
    PRE["Preset<br/>look per district"]
    STO[("stories/<br/>story.json, script.txt")] --> PLA["StoryPlayer<br/>lines, choices, directions"]
    STO -->|route, seed| LAY
  end
  subgraph Bench["NightBus.Workbench (browser page, for authors)"]
    WB["seeds, routes, assets, stories"]
  end
  LAY --> WB
  CHK --> WB
  WB <--> STO
  WB <--> ROU[("routes/<br/>art/review.json")]
  WB -->|"PreviewOrder, --remote"| LOOP
  subgraph Game["NightBus.Game (MonoGame)"]
    ASM["Assets"] --> PPL["People<br/>poses the cast"] --> STR
    PPL -->|walkers| REN
    ASM --> STR["Street<br/>vertex buffers, baked light and shadow, light list"]
    LAY --> STR
    STR -->|street lights| CAB["CabinLight<br/>light per window, 8 followed lights"] --> REN
    PLA <-->|IStage| LOOP
    LOOP["NightBusGame<br/>input, seats, camera, traffic, dialogue, panel"] --> REN["Renderer + RainRenderer"]
    STR --> REN
  end
  AS --> ASM
  AS --> PRE
  RIDE --> LOOP
  WEA --> REN
  PRE --> REN
```

## One frame on the GPU

```mermaid
flowchart TD
  P["Uniforms: camera, preset, weather<br/>rank the 32 strongest lights"] --> S["0 Bus: 8 shadow maps, one per followed light<br/>cabin mirrored in the left, right and front panes"] --> A
  A["1 Street within the view distance: opaque → road paint → shop glass<br/>then taxis, people, other buses"] -->|colour| F
  A -->|depth| F["2 Fog"]
  F --> H["3 Light halos (additive)"]
  H --> R["4 Rain: streaks, drips, splashes, spray"]
  R --> Q{"Camera in the bus?"}
  Q -->|yes| B["Blurred copy"] --> C["5 Cabin and wet glass<br/>refracts the finished street, reflects the cabin"]
  Q -->|no| D
  C --> D["6 Bloom pyramid"]
  D --> E["7 Grade: exposure, colour, grain, the player's brightness, fade"] --> U["Words on a 360-row pixel grid, panel"] --> W["Window, PNG or ffmpeg"]
```

The bus seen from outside is drawn in step 1. Depth from step 1 is also read by the halos and the rain.

## Light

Nothing here is ray traced while the game runs. What does not move is worked out beforehand.

| Where | How |
| --- | --- |
| Street | At load, per vertex: every nearby lamp and sign, with a ray through a tree of the street's triangles (`Blockers`) to see whether something is in the way. A blocked light keeps 14 % for what bounces. |
| Cabin and riders | Cycles path traces the bus once per source (`blender/cabin.py`): the ceiling tubes, and fourteen groups of windows. Light adds up, so the game multiplies each map with what that source gives now. |
| Moving shadows in the cabin | The eight strongest street lights each get a depth map, projected through the face of the bus they shine into. Edges soften with the size of the lamp and the distance from what blocks it. |
| Panes | The cabin is drawn again from the eye's mirror image, once per plane of glass. |
| Shops | Per vertex, in `blender/build_shops.py`. |

`Preset.ViewDistance` is where the night has swallowed everything; the street is cut into 32 m patches and those beyond it are not drawn.

## Routes that turn

`RouteMaker` draws turns, side streets, stops and happenings from the seed, and throws away what `Route.Problems()` or `Footprint.Clash()` refuse: a street with its houses is 34 m wide, and a route must not run into itself or the harbour. `StreetPath` bends the way of the bus along a quarter circle of 24 m. Everything along the street is placed in metres along that way and sideways from it, which also works round the inside of the bend; on the outside `Beside` runs straight on to the corner. `StreetLayout.BuildTurn` and `Street.Crossroads` build what lies off the way.

`Ride` handles happenings: it brakes, waits and tells what is going on in `Now` and `Past`; the game draws it.

## Loading and stories

`Loader` does the slow work on other threads and hands the graphics jobs back in slices of 5 ms, so the loading picture (`LoadingScreen`, drawn as triangles) keeps moving. `Route` is the data a street is built from; `Route.Problems()` names what the generator cannot build. Stories are described in [stories.md](stories.md).

## Menus and settings

`NightBusGame.Menu.cs` holds the pages, the settings and the key hints. A page is a list of `Row`s; `Hints()` returns the keys that work at the moment. `Settings` is what belongs to the player's computer and is saved; `Preset` is the look and belongs to the author. `Renderer.Resize` rebuilds its targets between frames, so the render scale can change at any time.

## Walking

`Walk` (Core) takes the eyes from one seat to another along the aisle and the stairs, in fixed steps so that it is the same at any frame rate, and counts the footfalls. `Look` adds the bobbing. The game adds the mouse on top and plays the footsteps.

## On foot

`Terminus` (Core) holds the geometry of the terminus: lanes, platforms, crossings, the curve by which each bus joins the way out (`Way`), and the way on foot to each bay (`Path`). Layout, ground, collisions, signs and the map on the board all read it. `NightBusGame.Terminus.cs` fills the bays: stories from A on, the free ride in E. The bus one stands nearest to is the one with an inside; the others are drawn as parked vehicles, and `Drive` swaps them. A story's own scenes know their bay, so its bus leaves from where the player got on. Colours of the buses are in `Renderer.Coats` and `Bus.fx`.

`Yard` (Core) is the terminus as somebody on foot meets it: kerbs, and boxes and circles taken from the modules that stand there. `Stroll` moves the player through it. `Walk.Board` leads from the platform to the aisle, `FromAisle` and `ToOtherDeck` from there. `Ride.Waiting` keeps the bus at the terminus: false with the doors shut, true with them open, null lets it go. `NightBusGame.Foot.cs` ties these together.

## Sound

`Soundscape` (Core) says how loud, how muffled and how fast everything is for the seat, the doors, the speed and the rain. `Mixer` (Core) adds it all up into 44.1 kHz stereo. `Sound` (Game) reads the OGG files, starts single sounds and voices, and passes the result on: to the sound card in pieces of 1024 samples, or into the clip that `--record` makes. Since the mixer knows no sound card, tests can look at its numbers.

`Spoken` names a recording after its speaker and words. `StoryPlayer` asks the stage to `Speak` line *n* and paces the letters to the length it gets back.

## Ride states

```mermaid
stateDiagram-v2
  [*] --> DoorsOpen
  DoorsOpen --> Driving: dwell over, doors shut
  Driving --> AtSignal: light not green
  AtSignal --> Driving: green
  Driving --> DoorsOpen: next stop
  DoorsOpen --> Ended: last stop
  Ended --> [*]: fade out, next seed
```
