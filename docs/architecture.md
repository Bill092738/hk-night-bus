# Architecture

## Modules and data

```mermaid
flowchart LR
  subgraph Offline["Offline: scripts/build_assets.sh"]
    BL["blender/*.py<br/>models, baked shop light"]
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
  end
  subgraph Game["NightBus.Game (MonoGame)"]
    ASM["Assets"] --> PPL["People<br/>poses the cast"] --> STR
    PPL -->|walkers, riders| REN
    ASM --> STR["Street<br/>vertex buffers, baked light, light list"]
    LAY --> STR
    LOOP["NightBusGame<br/>input, seats, camera, traffic, HUD, panel"] --> REN["Renderer + RainRenderer"]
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
  P["Uniforms: camera, preset, weather<br/>rank the 32 strongest lights"] --> A
  A["1 Street: opaque → road paint → shop glass<br/>then taxis, people, other buses"] -->|colour| F
  A -->|depth| F["2 Fog"]
  F --> H["3 Light halos (additive)"]
  H --> R["4 Rain: streaks, drips, splashes, spray"]
  R --> Q{"Camera in the bus?"}
  Q -->|yes| B["Blurred copy"] --> C["5 Cabin and wet glass<br/>refracts the finished street"]
  Q -->|no| D
  C --> D["6 Bloom pyramid"]
  D --> E["7 Grade: exposure, colour, grain, fade"] --> U["HUD and panel"] --> W["Window, PNG or ffmpeg"]
```

The bus seen from outside is drawn in step 1. Depth from step 1 is also read by the halos and the rain.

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
