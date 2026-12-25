# Changelog

Notable changes to HK Night Bus, newest first. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/). There are no
releases or version numbers yet, so each entry is one update pushed to
`main`, named by its date and subject. What comes next is listed first.

## Planned

Roughly in this order. Nothing here is promised, and the order may change.

- **Sound.** Rain on the roof, engine, doors, stop bell, crossing signals, and
  a volume page in the settings.
- **Saved stories.** Leave a story and carry on later.
- **People who act.** Passengers and passers-by who turn, walk or get on when
  a script says so. Riders are part of the baked bus model today.
- **Getting off.** Leave the bus at a stop, walk into the shops, take the
  next bus.
- **More city.** Turning at junctions, other districts.
- **Windows.** Run the package on a real Windows computer; so far it has only
  been built.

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
