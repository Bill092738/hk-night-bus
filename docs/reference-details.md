# Reference details · 實物參考細節清單

Permanent reference branch, maintained by 圓頭耄耋. Never merged into
main. Real-world Hong Kong details, circa 2005, to fold into the game.
An item is collected only if at least one holds: (1) it does not
infringe, (2) we can replicate it ourselves, (3) its licence permits
redistribution and commercial use. Assetised references preferred;
otherwise reference links. Follow Hong Kong format standards.
Implemented items are compacted to one line each (see below) so this
file stays cheap to read; unimplemented items keep their detail.
Check an item off / move it to Implemented when it lands in game.


## How to use this file (read this first)

Work is split by difficulty. **Part A is for a large model
(Claude Opus)**: generator architecture, lane-connection maths,
naming systems, planning judgement — anything needing design
decisions, visual/multimodal judgement, or divergent thinking.
**Part B is for a smaller, faster model (Gemini Helium)**:
well-specified checklist items with dimensions and sources, high
volume, low ambiguity. The large model should read the whole file
for context before designing; the small model should jump straight
to its assigned Part B section and ignore Part A. When an item is
implemented, move it to the Implemented list in Part B, compacted
to one line. Boundaries: if a Part B item turns out to need a
design decision, stop and hand it up to Part A scope instead of
guessing; Part A designs must land as concrete specs a Part B
model can execute without re-deciding.


# Part A — for Claude Opus (design and judgement)

## Road generator: hierarchy, expressways, interchanges, tunnels

Reference for a more complex generator: varied terrain and city
layouts, tunnels, elevated roads, two-way and multi-lane roads,
expressway ramps, bus-bus interchanges (BBI) on expressways.
Everything Hong Kong practice, circa 2005.

### Road hierarchy and how much of each exists

TD/TPDM classes: Expressway (EX), Urban/Rural Trunk Road (UT/RT),
Primary Distributor (PD), District Distributor (DD), Local
Distributor (LD), Rural Road (RR). Annual Traffic Census network
lengths (km, major+minor) give realistic generation weights:

| Class | HK Island | Kowloon | New Territories |
|---|---|---|---|
| Expressway | 14 | 13 | 142 |
| Trunk | 22 | 60 | 87 |
| Primary Distributor | 53 | 68 | 83 |
| District Distributor | 81 | 98 | 135 |
| Local Distributor | 228 | 219 | 443 |
| Rural Road | – | – | 200 |

Applied 0.1.2: expressway ~8% of route length (~1 in 9 free rides),
trunk roads ~2 in 5. Keep the table for future districts: in the
urban core a route is mostly LD/DD streets with PD crossings and
rare EX; an expressway segment is a deliberate structure, not noise.
Expressways carry ~39% of vehicle-km on ~8% of network length.
Ten strategic routes (1–10), route number black on
yellow shield, exit numbers white on black, numbered sequentially
with letter suffixes (2A, 2B). Left-hand traffic; lanes numbered
from the median (lane 1 = fast lane by the central reservation).
Source: TD Annual Traffic Census, Appendix H (atc.td.gov.hk).

### Cross-sections

- [x] Expressway/trunk basics done 0.1.2 (see Implemented). Remaining:
  lane ~3.65 m, hard shoulder 3.3 m full length (since 1989; older
  Tuen Mun Road / Tolo Highway 1–2 m), metal guardrail (older) vs
  concrete step barrier (newer), cat's eyes, rumble strips, start/end
  of expressway signs, 80–110 km/h (70 in tunnels/urban sections);
  trunk bus lanes, signalised junctions mixed with grade-separated
  (Waterloo Road, Kwun Tong Road keep lights), 50–70 km/h.
- [ ] DD/LD streets: two-way single carriageway is the norm away
  from one-way grids — centre line (solid/broken/double white),
  parking bays, loading areas, 50 km/h. One-way systems concentrate
  in dense cores (Mong Kok, Causeway Bay). Generator should roll
  one-way vs two-way by district type, not globally.
- [ ] Rural: single carriageway winding, narrow shoulders, passing
  places, village houses, no pavements in places.

### Markings that sell an expressway

- [ ] **White hatched gore areas** at every diverge/merge: chevron
  hatching between slip road and mainline, bordered by solid white
  lines — must not be entered. Merging/diverging chevron patterns
  differ in direction. This is the "white grid" that channels
  traffic at ramps; draw it as a tapering triangle, length scales
  with speed.
- [ ] Lane lines dashed white; edge lines solid white (thick at
  hard shoulder); double white lines with hatching = no crossing.
- [x] Countdown bars before exits done 0.1.2. Remaining: lane
  destination arrows and place-name road lettering on approach.
- [ ] Yellow box junctions and zigzags stay on surface streets;
  expressway has none of the yellow kerb-line system.

### Signs: green gantries

- [x] Green expressway / blue trunk signs and green gantry lane
  signs done 0.1.2. Remaining: white local-destination panels, white
  border, English above Traditional Chinese, Transport typeface,
  downward arrow under destination names, advance sign ≥500 m before
  a grade-separated junction repeated at the deceleration lane.
- [ ] Exit number in white-on-black box; route shield black on
  yellow; expressway symbol; distance in km; chainage markers
  (green on expressway, blue on trunk).
- [ ] Roundabout advance signs show exit arrangement, green panel
  for expressway exit, white for local.

### Interchange forms found in Hong Kong

Land is tight, so forms are compact and often stacked/asymmetric:
diamond and half-diamond with signalised ramp terminals;
cloverleaf (rare, older); stack interchanges (e.g. Kwai Chung,
Tsing Yi); trumpet at route ends; braided ramps where exits are
close; slip roads threaded between buildings and over water.
Ramps are usually single-lane, tight radius, with chevron signs,
advisory speed plates, and retaining walls / noise barriers
(transparent acrylic panels common by 2005). Weaving sections are
short — buses cross several lanes in a few hundred metres.

### Elevated roads

Done 0.1.2: viaduct at 3rd–4th floor height, streets alive below,
flyovers over crossroads, footbridges over trunk roads. Remaining
detail: piers in central reservation or straddling the road below,
expansion joints, drainage pipes down piers, shadowed street
underneath with its own stops/parked cars; exemplars Island Eastern
Corridor (1989), Kwun Tong Bypass (1991), West/East Kowloon
Corridors, Princess Margaret Road flyover.

### Tunnels (open by 2005)

Done 0.1.2: tunnel through a hill, tiled walls, no rain inside;
toll plaza fan-out where tunnel meets interchange. Remaining:
portal face/name sign/height restriction, lane signals (green
arrow / red cross), ventilation building, manual booths + Autotoll
lanes (2005; no free-flow), lighting gradient at portals, emergency
lay-bys/cross-passages, speed 70–80. Period exemplars: Cross-Harbour
1972, Eastern 1989, Western 1997; Lion Rock, Aberdeen, Shing Mun,
Tate's Cairn, Tai Lam.

### Bus-bus interchanges on expressways (the airport-route pattern)

Generic form done 0.1.2–0.2.0: diverge to platform with shelters/
hut/railings, change buses there (0.1.3), night works at both ends
(0.2.0), rejoin. The three real Hong Kong types below remain
unmodelled in their specifics:

- [ ] **Toll-plaza BBI, closed type** — Shing Mun Tunnels BBI
  (1991, first at a tolled tunnel): platforms A1–A5 / B1–B3 grouped
  by destination area along the toll plaza, no legal pedestrian
  entry — you can only arrive and leave by bus, which is why
  transfer there needs no Octopus confirmation. No railing between
  bus bays and live lanes in the original layout.
- [ ] **Toll-plaza BBI, open type** — Tai Lam Tunnel BBI (1998):
  open-air platforms both directions outside the toll plaza, 50+
  routes, transfer discount (paper transfer tickets until Octopus
  took over 2002), local terminus/taxi/minibus under the viaduct at
  Pat Heung Road a minute's walk away, no toilets originally
  (terrain-constrained), queue railings with seats added later.
- [ ] **Lantau Link / airport pattern** — Lantau Link Toll Plaza
  interchange: airport and Tung Chung buses stop at the plaza
  between Tsing Ma Bridge and North Lantau Highway; same
  diverge–platforms–merge geometry.
- Remaining geometry: saw-tooth/parallel bays grouped by destination,
  flag poles, queue railings, white hatched gores at both ends,
  footbridge only where an open type meets a local road; vending
  machine, timetable boards.

### Generator architecture notes (Minecraft analogy)

Partly applied (route skeleton + stamped expressway/trunk/tunnel/
interchange/roundabout structures, 0.1.2–0.2.0); district noise and
varied city layouts remain (changelog Planned: More city). Modern
Minecraft separates noise terrain from structure placement; same split:
1. **District noise layer**: land use / density / terrain height
   fields decide urban core vs new town vs rural vs harbour edge,
   which sets road-class probabilities from the table above.
2. **Route skeleton**: choose a sequence of segments (street →
   distributor → expressway/tunnel/elevated → BBI → street) with
   lengths scaled by class: expressway segments are long and
   straight-ish (route total grows when one is rolled), streets
   short and turny. Stops only where the class allows (no stops on
   expressway mainline; BBI or slip-road stops instead).
3. **Structure placement**: interchanges, tunnel portals, toll
   plazas, BBIs and elevated transitions are placed structures with
   their own geometry, stamped onto the skeleton — not emergent
   from noise.
4. **Detail pass**: markings, gantries, barriers, noise screens,
   lighting type by class (sodium on expressway, mixed on streets).

## Road naming, stop naming, and junction marking generation

### Hong Kong street-name grammar

Suffix encodes road class (Lands Department naming guidelines):
道/路 Road (district/urban trunk), 街 Street (district distributor
or minor road with buildings), 徑 Path (footpath/minor), 里 Lane
(short narrow passage between buildings), 巷 Lane (very narrow
back alley), 坊/圍 Square/Crescent/Court (road around an open
space), 臺 Terrace (hillside platform road), 大道 Boulevard,
公路 Highway, 繞道 Bypass, 走廊 Corridor, 交匯處 Interchange,
橋/大橋 Bridge, 隧道 Tunnel, 海旁 (waterfront). English name is
usually Cantonese romanisation of the Chinese stem + translated
suffix (Nathan Road = 彌敦道 is the colonial-era exception pattern:
English person/place names from the early period). Direction words
（東/西/南/北， 上/下） translate in English.

Themed naming done 0.1.2 (one theme per old district, stop names
from nearby streets, 30 more trilingual stops). Remaining systems
to pick per district so names cohere instead of reading random:
- Theme sets: trees （大角咀）, English counties （九龍塘）, auspicious
  business characters （觀塘工業區）, numbers + meaning （新蒲崗八街）.
- Shared first character: 青衣 streets start with 青； 天水圍
  everything starts with 天.
- Nearby place/village names systematised （荃灣， 沙田火炭）.
- Colonial layer in old cores: governors, officials, ships,
  British places; trades and gentry names in Chinese districts.
Rules from LandsD: no duplicates or near-duplicates, harmonious
with neighbours, no personal/organisation names (modern practice),
extensions keep the existing name. Generator: maintain a used-name
set per city seed, sample stem from the district theme, suffix from
road class, reject collisions and near-homophones.

### Stop naming

Hong Kong stop names are landmarks, not street numbers: estate or
building （廣福邨）, junction of two roads （彌敦道近窩打老道 style /
"X Road near Y Street"), facility （碼頭， 體育館， 街市）, village,
or the road + a local feature. Terminus names are place names.
BBI names are the tunnel/bridge + 轉車站. Generate from the same
district theme pool as the buildings actually placed, so the name
matches something visible from the bus.

### Signs driven by names

- Street name plates (implemented; on posts at corners since 0.2.0).
- Direction signs name the *next* decision (green gantry destination
  done; advance listing remains): advance sign lists
  destinations reachable via each exit, coloured by the class of
  road they lead to (green expressway / blue trunk / white local).
  Generator must therefore know the route graph ahead, not just the
  current segment — names come from downstream district/terminus
  names in the skeleton.
- Road lettering repeats destination + arrow in-lane before splits.

### Junction marking generation: prior art (licence-checked)

The hard part is lane connectivity through a junction and painting
markings that follow it (guide lines, hatched gores, box junctions,
stop/give-way lines, lane arrows). Open-source references, all
usable under the project's MIT code licence if credited in
THIRD_PARTY.md; verify licence file at adoption:

- **Intersection Marking Tool** (Cities: Skylines mod, macsergey,
  MIT): anchor points on lane boundaries at junction mouths,
  markings as curves between anchors, area fills (box junction,
  hatching, chevrons) as patterned bars. The anchor-point model is
  the key idea to borrow.
- **Improved Lane Connections** (CS1 mod): documented lane-math
  algorithm — distribute in-lanes to out-lanes by strict ratios,
  prefer 1-to-1 forward connections, dedicated turning lanes,
  supports left-hand traffic by mirroring. Algorithm write-up with
  pictures on its GitHub.
- **RoadBuilder** (Unreal plugin, MIT): junctions/ramps/forks
  generation, gore area generation, lane marking styles, OpenDRIVE
  export. Closest to "expressway ramp done right" in open source.
- **ika RoadGeneration** (RWTH Aachen, MIT): generates OpenDRIVE
  networks — junction lane connections, roundabouts, roadmarks as
  data. Good model for a lane-level graph representation.
- **Godot Road Generator** (MIT): cross-section interpolation,
  procedural intersections, highway ramp prefabs.
- **Parish & Müller (2001) procedural city**: L-system road growth
  with local constraints — the classic reference for network growth
  patterns (grid/radial/organic) if the generator ever grows a
  network instead of a route skeleton.

Recommended approach for this game: do not simulate traffic; model
each junction as anchor points (lane boundary positions at each
mouth) + a lane-connection table from the lane-math rules, then
paint markings as offset curves between anchors. Gore hatching =
polygon between diverging edge lines filled with chevron bars.
Box junction = clipped rectangle grid. This keeps markings correct
by construction when road class changes mid-route (street →
expressway slip), which is exactly the hard case.

### Integration verdict for this codebase (.NET 10, Core stdlib-only)

None of these drop in as a library — all are bound to another
engine (Unity/CS, Unreal, Godot) or language (C++, GDScript). What
transfers cheaply is algorithms and data models, reimplemented in
Core (pure C#, no graphics dependency):

1. **Improved Lane Connections — borrow the algorithm (best fit).**
   Pure lane-count mathematics with documented rules and pictures;
   a few hundred lines to reimplement, no engine coupling, LHT by
   mirroring. Output is exactly the lane-connection table the
   marking painter and bus pathing need.
2. **Intersection Marking Tool — borrow the anchor model.** Its
   code is Unity/CS-coupled, but the design (anchors on lane
   boundaries at junction mouths, markings as curves between
   anchors, patterned area fills) ports directly to a Core
   geometry pass emitting marking polylines/polygons for the
   renderer. MIT, credit in THIRD_PARTY.md if code is adapted.
3. **ika RoadGeneration — borrow the data model only.** C++ /
   OpenDRIVE; its road/laneSection/lane/roadmark/junction structs
   are a proven schema for the generator's internal representation.
   Do not add an OpenDRIVE dependency.
4. **RoadBuilder / Godot Road Generator — reference only.** Unreal
   C++ and GDScript respectively; useful to see how gore areas and
   ramp forks are parameterised, not code to port.


# Part B — for Gemini Helium (specified checklist work)

## Long-term sources

- 香港巴士大典 hkbus.fandom.com — primary source: termini, stop
  flags, saloon fittings, route history.
- Transport Department: TPDM (Transport Planning and Design Manual),
  Traffic Aids Drawings (cleaned copy: milleleaf/hk-roads on Hugging
  Face), Road Users' Code ch. 8 (markings).
- Highways Department Standard Drawings (street furniture, signs).
- KMB annual reports / press releases (irasia); government press
  releases (info.gov.hk); LegCo papers for PTI design briefs.
- Wikimedia Commons HK categories (road signs SVG, taxis) — mostly
  PD-HK/CC, check per file; look, don't ship, unless licence allows.

## Implemented (compacted; detail in git history of this file)

- 0.1.1 street furniture: hydrants (red fresh / yellow sea water),
  steel & concrete bollards, litter bins, green post boxes (green
  since May 1997, royal cipher under paint), hand-painted minibus
  signs on wheel-rim bases, taxi stand, lit phone booths.
- 0.1.1 traffic signs before junctions; yellow tactile paving at
  signalised crossings.
- 0.1.1 street name plates: white bg, black characters/border,
  pointed ends with building-number ranges (HyD H2206D: 324 mm high,
  English above Chinese).
- 0.1.1 taxi rebuilt to long-wheelbase Crown Comfort measures
  (4,695×1,695×1,515 mm, WB 2,785, 175/80R14, red body silver roof,
  no maker's badge; 2005 = 5-seat pre-facelift LPG).
- 0.1.1 yellow kerb line stops where the bus-stop box begins.
- 0.1.1 terminus: inspector's bicycle, timetable by regulator's
  office, promenade planters; five-bay terminus with bay letters/
  colours, departure board, map, zebra crossings, railings,
  regulator's hut, taxi rank, direction signs (0.1.0–0.1.1).
- Traces of people at closed shutters: posters, to-let notices,
  price boards, plants, stools, tables, buckets, brooms, bicycles.
- 0.1.2 expressway: elevated dual 2–3 lanes, reserve lamps, parapets, glass screens, streets below, green gantries, countdown bars, traffic; ~8% of route length (~1 in 9 rides).
- 0.1.2 trunk roads (dual 2–3, hedge median, blue signs, ~2 in 5), tunnels (tiled, dry), toll-plaza fan-out, footbridges, flyovers.
- 0.1.2 bus-bus interchange (diverge–platform–rejoin); 0.1.3 changing buses there; 0.2.0 night works at both ends.
- 0.1.2 themed street naming + 30 trilingual stops; 0.2.0 name plates on posts at corners.
- 0.1.2–0.2.0 terminus shops/back lanes/flower beds, sittable taxis, enterable ramen/convenience/izakaya/bakery, stairways, housing behind platforms (saw-tooth/TOD still remaining).
- 0.2.0 roundabouts (~1 in 5): planted centre, stone-sett rim, give-way lines, zebras, signs.
- 0.2.1 indoor light rebaked (shops, stairways, bus, taxi).

## Terminus platforms (remaining)

- [ ] Rectangular terminus signs on shelter roof ends: white route
  no. / yellow destination / white streets served; progressively
  removed through the 2000s, so a mixed look is truthful for 2005.
- [ ] Queue railings per bay; central LED/plasma departures panel +
  PA + CCTV (KMB 2001 annual report pattern).
- [ ] 2002-style digital interactive bus stop at one bay.
- [ ] Terminus layout plan board at the entrance.
- [ ] Saw-tooth bays / TOD stacking (see planning section): podium
  or platform park above, stacking bays separate from boarding,
  covered walkways, footbridge to promenade. Current five parallel
  lanes are the older Star Ferry pattern — fine, but land-hungry.

## Stop flags and poles

- [ ] KMB 波板糖 round red flag + bilingual name plate = correct
  2005; NOT the 2011 merged design.
- [ ] Yellow compulsory-stop flag variant.
- [ ] Temporary movable-base flag; 「暫停使用」 bag over flag.
- [ ] Concrete shelters (older) vs post-1990 aluminium shelters.
- [ ] Bus stop cage marking: dashed-line box, 13 m modules
  (「以虛線界定的巴士站」, TPDM Vol.9 Ch.2); yellow kerb line
  interrupted at cage ends (done at kerb, cage itself pending?).

## Bus saloon

- [ ] Pink seats: 1997 all-pink 2+2; 2002 meteor-pink ergonomic,
  440 mm wide / 585 mm back / 105°, seat belts, folding armrests.
- [ ] Red 落車鐘 stop bell; yellow poles and straps; yellow-edged
  stairs.
- [ ] Octopus reader + cash box, exact fare, no change; no QR /
  contactless in 2005.
- [ ] Flip-dot or early orange LED destination blind; side dotted
  route diagram.

## Street furniture and road surface (remaining)

- [ ] Yellow box junctions, zigzag markings, red road studs at left
  edge; single/double yellow kerb lines (no stopping).
- [ ] Tong lau ground floor: scissor gates, arcade, letter boxes.
- [ ] Vertical layered neon blade signs; cha chaan teng interior as
  next shop type.
- [ ] Public housing: laundry poles, corridor details.
- [ ] Direction signs remaining: white local / yellow temporary
  (blue trunk + green expressway done 0.1.2); English above
  Traditional Chinese; circular = orders, triangular = warnings,
  rectangular = info.
- [ ] Pedestrian railings Type 2/4: 1000 mm top rail, 1500 mm
  panels, galvanised (HyD Section 2 drawings H2135C–H2144).
- [ ] Queued batches: subway entrances (footbridges done 0.1.2),
  pedestrian signals (green man), street lamp types, manhole/drain covers.

## Seasonal: a Christmas night, 2005

- [ ] Tsim Sha Tsui East: tungsten bulb strings on wire mesh over
  glass façades, static motifs, warm visible bulbs. LED video walls
  are late-2000s; dynamic graphics later still.
- [ ] A Symphony of Lights: nightly 20:00 since 2004-01-17, but the
  Kowloon side only joined 2005-12-23 — Christmas 2005 was the first
  both-shores Christmas.
- [ ] WinterFest 2005 (Nov 25–Jan 2): Statue Square / Chater Garden
  Christmas town + wish corridor; Park Lane ~1,100 ft of lights +
  3 m castle, lit Nov 29. Decorations up in November, down early
  January for Lunar New Year.

## Period guardrails (2005)

No LED video walls, smartphones, QR codes, contactless bank cards,
2011 stop-flag design, 2023–24 文悦古典明朝体 street plates, red
post boxes, 4-seat facelift taxis, Octopus in taxis. Diesel taxis
shrinking (imports ceased 2001, illegal 2006); LPG dominant.

## Terminus planning: land use (remaining guidance)

Hong Kong does not leave empty apron. Moves to apply as the
terminus evolves: saw-tooth bays over parallel pits (TD guidance);
stacking/layover bays separate from boarding (e.g. 4 pick-up +
1 drop-off + 8 stacking in ~5,800 m² podium PTI, regulators'
offices ~22 m²); TOD stacking — terminus as ground floor of
housing/mall podium, or platform park on the roof (2005 Tsim Sha
Tsui East design: 9 saw-tooth + 7 stacking bays under landscaped
podium park, footbridges to promenade — because Star Ferry
terminus on prime harbourfront was considered wasted land);
waterfront edge = railed promenade, buses landward; taxi rank one
queuing lane (16 taxis within ~3,700 m² in later Star Ferry
redesign); every corner used (GMB bays, toilets, kiosk, bicycle
parking, refuse point, planters); roofed pedestrian desire lines,
one-way vehicle circulation, single entry/exit throat; yellow
hatching only at keep-clear areas, white bay lines and arrows
inside the terminus.
Sources: td.gov.hk road-safety/bus-friendly measures; LegCo
CB(1)577/2023(02); 2005 PWSC paper 74TI (TST East transport link).

## Ambient sound candidates (licence-checked)

CC0 = anything, no credit; CC BY = credit in THIRD_PARTY.md;
royalty-free packs = commercial use, raw files not redistributable.
Verify licence on the file page at download; record it by the asset.

- [ ] Pedestrian crossing beep: synthesise in code (pulsed tone,
  slow on red, fast grouped on green, faster as green flashes;
  eATS since Apr 2003 kept the classic tone, ~80 dB day / ~60 dB
  night auto-level). Sync rate to light phase. Reference only:
  CC0 al.barbosa "Hong Kong Pedestrian Crossing Signal"
  (sfxfree.com/license/fs-150856); CC BY 4.0 kevp888 HK stoplight
  (Freesound); Lok Wah evening recording, licence to verify
  (freesound.org/people/jumpbug99/sounds/699220).
- [ ] Cantonese chatter / shop spill: Freesound HK recordings
  (Sheung Wan street ambience; 2007 wet-market vendor calls —
  period-perfect; Peak mall-entrance Cantonese walla), check each
  licence. Paid royalty-free if a specific bed is needed:
  freetousesounds HK traffic / market / backstreet libraries
  (Nathan Road beeping + chatter, night bus stop, taxi stand,
  Sham Shui Po & Choi Hung walla, alley air-con drip + chatter).
- [ ] Synthesise or source: convenience-store door chime, cha chaan
  teng clatter and order calls, mahjong tiles upstairs, air-con
  condenser hum and condensate drip. Avoid recognisable broadcast
  TV/radio (licence + period).
- [ ] Wind/rain/harbour: CC0 Freesound beds without birdsong or
  foreign traffic signatures; water lapping on seawall, distant
  ferry horn, typhoon-shelter rigging clink; street-canyon wind,
  awning flap (pair with weather system).
