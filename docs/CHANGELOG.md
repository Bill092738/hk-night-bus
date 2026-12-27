# Changelog

Notable changes to HK Night Bus, newest first. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Each entry is one
update pushed to `main`, named by its date and subject; an entry that starts
with a version number is a [release](releasing.md) and includes everything
below it. What comes next is listed first.

## Planned

Roughly in this order. Nothing here is promised, and the order may change.

- **More sound.** Tyres on wet tarmac, wipers, passing taxis, the harbour,
  a radio.
- **People who act.** Passengers and passers-by who turn, walk or get on when
  a script says so. Riders are part of the baked bus model today.
- **Getting off.** Leave the bus at a stop, walk into the shops, take the
  next bus.
- **More city.** Other districts, and old streets with two directions, with
  their lanes led through the junctions.
- **Windows and macOS.** Run the packages on real computers; so far they have
  only been built.

## 2026-12-27 · Better light indoors

### Changed

- The light in the convenience store, the ramen bar, the izakaya, the bakery,
  the regulator's office and the stairways is path traced: soft shadows behind
  posters and shelves, colours that rub off on walls and ceilings. The mood of
  each room is as it was.
- The light in the taxi is worked out with more directions and bounces.
- The light in the bus is baked with four times the samples: less grain in its
  dark corners.

### Fixed

- Three warnings when building from source.

## 0.2.0 · 2026-12-26 · The workbench

### Added

- The workbench, a tool for authors: a page in the browser, in Chinese and
  English, that comes with the source. Stories as cards or as text, whichever is
  handier, with every branch drawn and the game playing from any line; routes laid
  out along a line; seeds searched by what their streets have; all models and
  textures with pictures, licences and marks for what to improve. See
  [its page](https://github.com/Bill092738/hk-night-bus/blob/main/docs/workbench.md).
- At the terminus the convenience store, the izakaya and a new bakery can be walked
  into, and four stairways climbed.
- Night works at both ends of an interchange, which used to stop at a bare
  railing: an excavator, a trench and floodlights behind the platform, and at
  its head a subway exit behind a hoarding, wrapped in bamboo and net.
- Roundabouts. On about one route in five the narrow street meets the wide road
  at one: a bed with trees and a tall lamp in the middle, a rim of stone setts,
  give-way lines, zebras and signs, and houses that stand back round it. The bus
  bears left, goes round and comes out in its lane.
- A block of houses behind the platforms of the terminus, where there was empty
  tarmac. Its long side runs at a slant, like the platforms, with shops that look
  at the buses. A road leads round it, and a lane leads through it, past a small
  yard, to the promenade: Suen Mei Lane.
- Above the second storey the stairs go on, behind a locked folding gate.

### Changed

- Street names stand on a post at the corner instead of hanging on the wall.
- What is sold in the shops: packets, bottles, cans, cup noodles, chilled meals
  and magazines have pictures, shapes and sizes of their own instead of coloured
  blocks. Posters, counters, tiles and the television have new pictures too.
- Where a street opens into a wide road without a roundabout: shops, windows and
  lamps instead of two blank walls, round kerbs, and lines that lead from the one
  into the other. Routes with a roundabout are new; all others stay as they were.
- Cars keep enough distance to stop when the one ahead does.
- The two spare buses at the terminus stand further forward, beside the lanes.
- The ceiling of a stairway follows the stairs up at the height of a room.
- The game needs about half as much memory while it loads.

### Fixed

- Black, flickering teeth in shop windows at the corners of houses, and corner
  shops that stayed dark behind a bare wall.
- A small orange lamp that hung in the air when the front door of a bus opened.

## 2026-12-26 · Come in

### Added

- All the shops at the terminus can be walked into: the convenience store and
  the izakaya too, with everything in the way that stands there.
- The convenience store has a sliding door that opens for whoever comes near,
  with a bell.
- A bakery, all dark wood and charcoal, with light on nothing but the bread. One
  is next to the convenience store, others are along the streets.
- Stairways. Some of the doors between the shops now stand open on real stairs
  instead of a picture, as narrow as in any old house: half a storey up, a turn,
  and half a storey back, with two shut doors on each landing. Four of them, at
  the terminus and in its lanes, can be climbed.

### Changed

- The convenience store is orange, red and cream, and lit in a warmer white.
- The hut at the terminus is the regulator's office from every side: somebody at
  the desk, the timetable, the keys. It used to show somebody's sewing room.
- `--shop NAME` walks into a shop by itself and replaces `--ramen`; `--stairs`
  climbs the stairs.

## 0.1.3 · 2026-12-26 · In the bag

Since 0.1.2, in short; the updates below have the details:

- **A bag.** Press Q: what one carries floats in front of the eyes, and the wheel
  goes from one thing to the next. A music player and a ring with two keys for
  everybody, and in "Fourteen Upstairs" the inspector's clipboard, which fills in
  as the story goes.
- **Changing buses.** At an interchange one can get off with F, watch one's own
  bus leave, and go on with the one in front.
- **A shop to walk into.** The ramen shop at the terminus is open.
- **A brisker ride.** At small stops of a free ride the doors open and shut, and
  on it goes.

## 2026-12-26 · In the bag

### Added

- A bag with five places. Q opens it: the picture blurs and darkens, and what is
  in it floats in front of the eyes. The wheel goes from one to the next, Space
  takes a thing out to turn it about with the mouse. The bus drives on meanwhile.
  It works on the bus, on foot, in a taxi and in stories, where a line that is
  on the screen waits until one looks up again.
- Everybody carries a music player of about 2005, with earphones on a cord. Its
  screen is lit, but it does not play anything yet.
- Everybody also has two keys on a ring, one of brass and one of nickel.
- In "Fourteen Upstairs" the inspector has the clipboard on which the passengers
  are counted. What is written on it follows the story and the answers given.
- For authors: `@have board 7` and `@lose board` in a script.

### Changed

- The key for pictures, F12, is no longer among the hints during a ride. It
  still works.

## 2026-12-26 · Change here

### Added

- One can get off at an interchange: press F while the doors are open. A bus of
  the same number stands at the head of the platform. One's own pulls out, goes
  round it and drives away, and the one in front waits to take one further.
  Whoever stays seated follows the other bus out.
- Railings round the platform of an interchange, and a lane to pass by.
- The ramen shop at the terminus can be walked into. Counter, stools, guests
  and everything else in there stand in the way as they should.

### Changed

- On a free ride the bus is brief at small stops: doors open, doors shut, and on
  it goes. It still takes its time at the termini, at interchanges and at
  markets, theatres, schools and estates. Stories keep their pace.

## 2026-12-26 · The whole line

### Fixed

- On the web page, "Whole route" left out the line of the bus on trunk roads,
  expressways and in tunnels.

## 0.1.2 · 2026-12-26 · More city

Since 0.1.1, in short; the updates below have the details:

- **Other roads.** Free rides also take to trunk roads with several lanes, go
  through tunnels, pass under footbridges and flyovers, and now and then climb
  to an expressway with interchanges and a toll plaza. There is traffic on them.
- **The terminus is a place.** Three shops with an inside, flower beds, and two
  back lanes that lead round a block of houses. One can sit down in a taxi at
  the stand; it does not drive yet.
- **More to look at.** Rooms behind lit windows, goods in the shops that fit
  their signs, sixteen adverts at the stops and eight on the buses, worn enamel
  signs.
- **Choose the street.** Tab before the bus leaves: type a seed, or take a
  random one, and read what the route passes.
- Streets have names that belong together, and thirty more stops are announced
  in Cantonese, Mandarin and English.

Seeds lead somewhere else than in 0.1.1, so a free ride saved there goes on in
another street. The two stories keep their routes.

## 2026-12-26 · Behind the terminus

### Added

- The left side of the terminus is a street like any other now: a convenience
  store, a ramen shop and an izakaya with their insides, signs over the other
  shops, a post box, a telephone, bins, plants and a minibus stop.
- Flower beds with rounded walls of small white mosaic tiles, and trees in them.
- Two lanes between the houses, for people on foot only. They meet behind: one
  can walk all the way round a block of houses in there, past a yard with a
  flower bed, an earth god's shrine at the dead end, wires, bare lamps and what
  people have put outside. The lanes are the same every evening.
- `--lanes` walks through them by itself, for a clip.

## 2026-12-26 · Under bridges

### Added

- Trunk roads: two or three lanes each way down in the street, with a hedge in
  the middle, trees and shops along wide pavements, and blue signs. Some go
  through a tunnel. About two in five free rides take one.
- Footbridges: from house to house over the old streets, with stairs over the
  trunk roads, roofed and lit, with people on them.
- Flyovers over some of the crossroads, with cars on them.
- Stories can have all three, see `docs/stories.md`.

### Changed

- Expressways are rare now, as they are in the city: about 8 % of the length of
  all roads, one free ride in nine. Every route has something else instead.
- Many seeds lead somewhere else.

## 2026-12-26 · Taxi?

### Added

- The taxi stand at the terminus is open to people on foot: off the kerb,
  round the taxis and across the road to the other pavement.
- The three taxis there have an inside. Point at the left rear door and press
  E to get in: seat covers, a driver on wooden beads, the meter, the fare
  table, rain on the windows. The driver has a word to say, and the door lets
  one out again. The taxis do not drive anywhere yet.
- Eight adverts for the sides of the buses, from herbal tea to the last
  episode of a drama. No two buses at the terminus wear the same one, and the
  next street has them on other buses.
- Two posters by the stairs of every bus.

### Changed

- The direction signs of the terminus are old enamel, scratched and rusty at
  the screws, with a small picture beside the words. Lit signs, the board and
  the stop flags have gathered some dust.

## 2026-12-26 · Choose the street

### Added

- The tuning panel (Tab) takes a seed, as long as the bus of a free ride has
  not left the terminus: type a number, step through them or take a random
  one, read what the route passes, and have it built.

### Changed

- An expressway is rarer: about every fourth free ride has one, not every
  second. Seeds that lost theirs lead somewhere else; those that kept it and
  those that never had one are as before.

## 2026-12-26 · Up on the expressway

### Added

- About every second free ride takes to an expressway: up a ramp between the
  houses, along a viaduct at the height of their third and fourth floors, and
  down again. Two or three lanes each way, a reserve with tall lamps, parapets,
  glass screens where bedrooms are near, and the streets still alive below.
- Green signs over the lanes, with the place the bus is going to, and bars
  counting down to the exit.
- Interchanges beside the expressway, where the bus leaves its lane for a
  platform with shelters and a hut, and joins the others again.
- Tunnels through a hill, with tiled walls and no rain inside. Where a tunnel
  and an interchange meet there is a toll plaza, its lanes spread out between
  lit booths; buses have a way past it.
- Traffic: private cars, taxis, vans, light buses and lorries. They come out of
  the road at the foot of the ramp, overtake, and make way for each other; the
  bus slows down behind them where everybody has to get into one lane.
- A preset of its own for the look up there, `highway`, with a longer view.
- The streets of one old town have names that belong together: the harbour, the
  night, trees or trades. Stops are called after the street beside them.
  Thirty more stops are announced in three languages.
- The street on the web page has the expressway too.

### Changed

- Some seeds lead somewhere else than before. The fixed N28 and the stories
  have not moved.

## 2026-12-26 · Someone is home

### Added

- Lit windows show a room: sixteen of them, from a kitchen to a mahjong table,
  with depth as the bus goes by. They were one plain colour.
- The smaller shops have goods on their shelves instead of coloured blocks:
  herbs, tea, tools, stationery, a tailor, a bakery, videos, repairs.
- Shops sell what their signs say: fish tanks in the seafood restaurant, green
  booths in the cafe, barber chairs at the hairdresser's.
- Sixteen adverts at the bus stops, up from two: loud ones that use every
  inch, and very quiet ones.
- `art/` holds the pictures with the prompts they were made from. They are
  AI generated and free for any use; the lettering is set by a script.

### Changed

- Neighbouring bus shelters no longer show the same advert.

## 2026-12-26 · A street that is always there

### Fixed

- On the web page, "Try a street" stayed black for some minutes after an
  update, when the browser put old files from its cache together with new ones.
  A page that has been replaced now loads itself again, and a download that
  fails says so.

## 0.1.1 · 2026-12-26 · Street details and a new taxi

### Added

- **Things by the kerb**: hydrants, red for fresh water and yellow for sea
  water near the harbour, steel and concrete bollards, purple litter bins,
  green post boxes, minibus signs painted by hand and standing in old wheel
  rims, a taxi stand, and here and there a telephone booth that is still lit.
- **Traffic signs** before the junctions, and yellow tactile paving at
  crossings with lights.
- **Traces of people** along closed shutters: posters, "to let" notices, price
  boards, plants, stools, folding tables, buckets, brooms and bicycles.
- At the terminus, an inspector's bicycle and a timetable by the regulator's
  office, and planters on the promenade.

### Changed

- **A new taxi**, built to the measures of the long saloons of the time, with
  lamps, bumpers, mirrors, window frames and wheel arches, and no maker's
  badge.
- Awnings, cloth and painted metal have textures of their own (CC0, from
  ambientCG) instead of that of concrete.
- Street name plates have pointed ends with house numbers.
- The yellow line at the kerb stops where the box of a bus stop begins.
- On the web page, the two Mac packages stand side by side.

## 0.1.0 · 2026-12-25 · The first release

The first packages to download. HK Night Bus is a small 3D game about sitting
on the top deck of a night bus and looking out of the window, in an invented
Hong Kong of about 2005.

- **A free ride** on a route of its own every time: neon streets, rain,
  crossroads, six to ten stops, and things that happen on the way.
- **Two stories**, The Last Bus and Fourteen Upstairs, with choices, and
  voices in Cantonese, Mandarin and English.
- **A terminus** to walk about in: find your bus, tap your card, choose a seat
  on either deck.
- Weather, picture settings, saves, and menus in Chinese and English.
- **A web page**, <https://bill092738.github.io/hk-night-bus/>, where every
  number builds its street in the browser, with the game's own generator.
- Known limits: you cannot get off on the way, and a new street takes a few
  seconds to load.

## 2026-12-25 · An app for the Mac

### Added

- **macOS, experimental.** `scripts/publish.sh` also makes `HK Night Bus.app`,
  zipped, for Apple silicon and for Intel. It can be made on Linux. Nobody has
  run it on a Mac yet. What was checked: the picture with OpenGL 2.1, the
  version Macs give the game, and every checksum in the app's signature.
- An icon for the app, drawn by `scripts/make_icon.py`.
- `--pan D` turns the head slowly in a recording, to look for flicker.

### Changed

- Halos are cut to the screen before they are drawn. A Mac lost a piece of
  those at the edge.
- On a Mac, F12 saves pictures in `Pictures/HK Night Bus`.
- `scripts/publish.sh` takes the platforms to build; without any it builds all.

### Fixed

- **Flicker while looking around.** Black triangles and bars showed through
  neon signs, white light boxes, the blinds of buses and red awnings whenever
  the view turned. Depth is now worked out from the eye instead of from the far
  end of the street, and awnings have a thickness.
- **White flashes in shop windows** at eye level, and upright ones straight
  ahead, seen mostly while walking about the terminus.
- The blind of a distant bus no longer loses letters as one moves.
- Lit windows, near and far, no longer change as the view turns, and goods in shop windows no longer
  look speckled.

## 2026-12-25 · Five bays

### Added

- **A terminus for several buses.** Five lanes side by side, each set back
  behind the last. Buses come in from a street behind and leave by the front,
  each on its own curve into the way out.
- **Finding the way**: every bay has a letter and a colour, on its lightbox,
  along its kerb and on lines on the ground. A board shows departures and a
  map. Zebra crossings in front of the buses, railings behind the platforms.
- A forecourt with a regulator's hut, a taxi rank and signs to the ferry, the
  railway and the old street. Road lettering: in, out, slow, bay letters.
- **Buses of other colours** with their own numbers. `"livery"` in
  `story.json` chooses one.
- `--hub` starts by the board, `--bay A` walks to a bay and gets on.
- Fourteen Upstairs is voiced in Cantonese, Mandarin and English.

### Changed

- **Stories begin at the terminus.** The menu leads there, and each bus into
  its story. One that has been begun asks whether to go on. The old list is
  on the board.
- Space takes the nearest bus.
- The terminus of every seed looks different from before.

## 2026-12-25 · Fourteen upstairs

### Added

- **A second story, 上層十四人 / Fourteen Upstairs**: about five minutes, four
  choices, three endings. It grew from the legend of a last bus whose driver
  counts fourteen people upstairs and finds nobody there. People, places and
  words are its own. In Chinese and English.
- `@riders all|glass|gone` empties the upper deck, or leaves its passengers in
  the window panes only.
- `@vanish` takes away a bystander marked `"loose": true`.
- `glass`, a look whose windows are mirrors. Any file in `assets/presets` can
  now be held by a story.

## 2026-12-25 · Ground you can see

### Added

- **Asphalt and paving in detail**: photographed surfaces of 2,048 pixels to
  1.8 m, with their slopes and heights, so lamps bring out every stone and
  joint.
- Trenches filled in and edged with tar, manhole covers, gratings in the
  gutter, tracks polished by wheels.
- `groundRelief` and `groundGloss` in the tuning panel.

### Changed

- **Only standing water mirrors.** Puddles gather in the hollows, the gutters
  and the wheel tracks, with ragged edges where stones stick out. The rest of
  the wet road only glints. Rings of raindrops show in puddles alone.
- The ground is sharp at a distance (16 instead of 4 samples).

## 2026-12-25 · Fronts that are not flat

### Added

- **Every house has a front of its own.** Bays stand out or step back;
  open balconies with washing, bay windows, ribbon windows, light wells full
  of drains, open staircases with a bulb on every landing, steel fire
  escapes, canopies over the shops, top floors that step back, huts and
  water tanks on the roofs.
- **Narrow towers**, two windows wide and up to twenty floors high, between
  the lower houses and round the terminus.
- In the walled block every flat is built out as far as somebody dared, or
  sits back in the wall.
- The towers behind have arms and notches instead of being boxes.
- `cityGlow`, a new look parameter: the light of the city thrown back by low
  cloud. It comes from one side, so the shapes of the fronts show at night.
  Tune it in the panel.

### Changed

- Street lamps in front of the houses round the terminus.
- Hanging signs keep clear of balconies.
- Every seed gives a new street (generator version 6).

## 2026-12-25 · Getting on

### Added

- **A free ride begins on foot** at the terminus. Walk about with WASD, Shift
  to hurry; rails, shelters, people and buses are in the way. The bus waits
  with its doors shut. Point the dot at the front door and press **E**: the
  doors open, you step in, hold your card to the reader and stand in the
  aisle.
- Point at a seat to sit down, or at the stairs to go up. The bus leaves once
  you sit.
- **Space** skips all that and sits you down at once.
- `--platform` begins there from the command line; `--board` gets on by
  itself, for clips.

### Changed

- The queue rail at the terminus is open at the bus door.
- A free ride is saved from the moment you sit.

## 2026-12-25 · The bus from outside

### Changed

- **The body of the bus is modelled**: three axles in proper wheel arches,
  round corners and roof edges, a black mask round the windscreens, wipers,
  mirrors on arms, twin lamps, grilles and stacked lamps at the back, a
  small blind by the entrance. It follows no single make.
- It belongs to an operator that does not exist, 海旁巴士, with a moon for a
  sign and herbal tea on its sides.
- The paint takes the light of the lamps and signs near by and shines wet.

## 2026-12-25 · Routes that turn

### Added

- **Every free ride has a route of its own**, made from the seed like the
  street: 6 to 10 stops instead of 4, 850 to 1,400 m, with its own number,
  destination and stop names. The game starts with another one every time;
  `--seed` asks for a certain one, `--n28` for the old fixed route.
- **The bus turns corners.** At three or four crossroads it waits for the
  green light and turns left or right at walking pace. The street it leaves
  goes on, another leads off, and the building on the inside of the bend is
  rounded, like many old corner houses. Arrows on the road say which way.
- **Things happen on the way**: people run over the street in front of the
  bus, a taxi has stalled and blinks until it starts again, a dug-up gutter
  leaves a narrow gap, and for a stretch the power is out and everything is
  dark.
- 18 new stop names, announced in all three languages.
- Stories can use turns and happenings in their routes.

### Changed

- Saves of a free ride made before this start on the new route of their seed.

## 2026-12-25 · A dot to aim with

### Added

- A small white dot in the middle shows where you look. Over something you can
  use it opens into a ring; **E** or a click uses it. It can be turned off in
  the settings, and goes with the text on **H**.

### Changed

- A seat is chosen by pointing at it exactly, and seats in front hide those
  behind.

## 2026-12-25 · A new cabin, and walking through it

### Added

- **The inside of the bus is rebuilt** after Hong Kong buses of about 2000 to
  2005: shaped seats with headrests, shells and grab handles; ribbed yellow
  posts that swing out to the ceiling, with bell pushes; strips of light and
  curved panels with air nozzles; speckled floor; stairs with yellow edges
  and rails; straps, luggage space and machinery boxes on the lower deck; a
  driver's place with door, wheel, dials, farebox and card reader; notices,
  hammers and emergency exit signs. [references.md](references.md) says what
  was looked at.
- **Changing seats is a walk**: get up, step into the aisle, go along it, up
  or down the stairs one step at a time, and sit down. The head turns the way
  the feet go, the mouse still looks around, and footsteps are heard. Space
  sits down at once.
- **View bobbing** with every step, like in block-building games. It can be
  turned off in the settings.
- `--walk SEAT` and `--glide` on the command line.

### Changed

- The seats are dusty plum instead of blue, the posts and rails textured.
- The light in the cabin is baked anew for all this. Frame times are
  about the same.
- `@seat` in a story waits until the player sits.

## 2026-12-25 · Saves

### Added

- **The game saves by itself**: a story at every line and every choice, a
  free ride every few seconds. **Continue** in the main menu goes on from
  there, with the same street, seat, weather and view, and the log of what
  was said. A story remembers each ending and the choices that led to it.
- Saves are readable JSON next to the settings, described in
  [saves.md](saves.md). They work across languages, and survive changes to
  the script as far as they can.

## 2026-12-25 · Voices and sound

### Added

- **Voices** in Cantonese, Mandarin and English, chosen in the settings
  apart from the language of the text. *The Last Bus* is spoken throughout,
  narrator included, and the bus announces every next stop. The voices are
  computer-generated, before the game is built, with Ming-3.0-tts; they
  belong to nobody.
- Cantonese is spoken the way people talk (唔好意思), from a script of its
  own, `script.yue.txt`; the subtitles stay in written Chinese (不好意思).
- **Sound**: rain on the street and on the roof, the engine with its gears,
  doors, the bell, the knocking of the crossing, thunder, the city at night.
  It depends on the seat: the roof is loud upstairs, the engine downstairs,
  and the street comes in when the doors open.
- Volume for the voices and for everything else.
- Lines appear at the pace they are spoken, and automatic play waits for the
  voice.
- Clips made with `--record` have sound.
- `scripts/make_voices.py` records what a story says and checks every line
  with speech recognition; `scripts/make_sounds.py` rebuilds the sounds.
- `--voice` on the command line.

### Changed

- The settings have two pages: text, voices and volume on the first, the
  picture on the second.
- A translation must have a line for every line, so that text and voice can
  be in different languages.

## 2026-12-25 · Main menu, settings, key hints, English

### Added

- **Main menu**, in front of the bus waiting at the terminus: take the bus,
  stories, settings, quit. Options that ask for a place to be, such as
  `--km`, `--seat` or `--story`, skip it.
- **Settings**, from the main menu or during a ride. Everything changes at
  once, with the street in view and the frame rate next to it, and is kept
  for the next start:
  - Quality: low, medium, high or highest, or one by one: render scale
    (50% to 200%), window reflections, cabin shadows, raindrops
  - Frame rate: as the screen, 60, 30 or 24
  - Fullscreen, brightness, language, place of the key hints
- **Key hints** that stay on screen during the ride: each key in a small box
  with what it does, pale, along the bottom edge. They show only the keys
  that work at the moment, and can move to the top or be turned off.
- **English**, for menus, hints, stop names and stories. A story brings its
  English words in `script.en.txt`; the checker compares it with the Chinese
  script, so the two cannot drift apart. The sample story has both.
- Menus work with the mouse as well as the keys.
- `--page`, `--level`, `--lang` and `--hints` on the command line.

### Changed

- Esc opens the menu during a free ride. It used to quit the game at once.
- The help text that showed for seven seconds at the start of a ride is gone;
  the key hints replace it.
- A story that ends leads back to the main menu.
- `--menu` is now `--page title`.

### Fixed

- Short key presses were lost when the game ran slowly.

## 2026-12-25 · Stories and routes

### Added

- **Stories**: a folder with two text files, without code. Scenes, routes,
  dialogue, choices, counters, camera and weather. See
  [stories.md](stories.md). *The Last Bus* is a sample.
- **Dialogue box** in a pixel font on translucent grey, a log of what was
  said, and title cards.
- `NightBus.Tools story` checks a story by playing it without a window.
- **Loading picture**: a bus drawn in lines and a ring of dots, in place of a
  blank screen.

### Changed

- Stops, side streets and districts are data (`Route`). Stop flags, street
  plates, the blind and the display inside follow the route.

## 2026-12-25 · Cabin light and a darker night

### Added

- Path traced light inside the bus, shadows that sweep through it, and the
  cabin mirrored in its own windows.
- A brightness page on the first start, and on **B**.

### Changed

- The whole picture is darker and slightly warmer.

## 2026-12-25 · People

### Changed

- Passers-by, passengers and the cook are detailed models from Microsoft
  Rocketbox instead of abstract figures.
- The code is under the MIT License, the project's own assets under
  CC BY 4.0.

## 2026-12-25 · Weather and shops

### Added

- Weather from clear to rainstorm: rain, water on the glass, puddles, drips.
- Three kinds of shops with interiors: convenience store, ramen bar, izakaya.

## 2026-12-25 · Junctions, stops and the terminus

### Added

- The harbour terminus, side streets, a crossroads with traffic lights and
  people crossing, and stops where the bus calls and opens its doors.
- The design document as XML.

## 2026-12-25 · First look demo

### Added

- A ride through one generated street, with free seats on both decks.
