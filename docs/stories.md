# Writing stories

A story is a folder in `stories/` with its text files. No code and no rebuild: the game reads them again every time the story is started. Any text editor will do; the [workbench](workbench.md) shows the same files as cards, draws the branches and plays from any line.

```
stories/last-bus/
  story.json    title, and the scenes: route, weather, seat, people in the street
  script.txt    what is said and what happens
  script.en.txt the same in English, if you like
  script.yue.txt what the Cantonese voices say, if there are any
  voice/        the recordings
```

Check one without opening a window. This builds every scene, plays the story 40 times with different choices, and names the line of any mistake:

```bash
dotnet run --project src/NightBus.Tools -c Release -- story stories/last-bus
```

In the game its bus stands at the terminus, with the number and destination of the first scene's route: choose **Stories** in the menu and get on. The first four stories, in the order of their folders, have a bay; all of them are on the board. `NightBus --story last-bus` starts one directly. Adding `--record F.mp4 --seconds N` films it on automatic.

## script.txt

One thing per line. The first must be `@scene`.

| Write | Meaning |
| --- | --- |
| `司機：尾班車。` | Someone speaks. The name has up to 8 characters; `：` and `:` both work. |
| `雨停了。` | Narration. Start with `\` if it has a colon that does not name a speaker. |
| `* 點頭 -> nod` | A choice, up to 4 in a row. Without `-> label` the script simply goes on. |
| `== nod ==` | A place to jump to. |
| `# note` | Ignored, like empty lines. |

A line holds up to 96 Chinese characters or about 170 Latin letters, a choice 18 or about 30. A name of several words needs a capital on each: `Old Man: ...`.

| Direction | What it does | Waits? |
| --- | --- | --- |
| `@scene night` | Load a scene from `story.json`; the loading picture covers it | yes |
| `@title 第一章｜尾班車` | Title card; the part before `｜` is the small line | yes |
| `@wait 2.5` | Seconds | yes |
| `@wait stop 石井里` | Until the bus stands there with its doors open (name, or number from 0) | yes |
| `@wait at 300` | Until the bus has passed 300 m | yes |
| `@wait drive` | Until the bus has left the stop | yes |
| `@bus hold`, `@bus go` | Stop the bus or keep it at its stop; `go` shuts the doors and leaves | |
| `@look 36 -4 1.8` | Turn the head: degrees right, degrees up, seconds | |
| `@seat U05A` | Walk to another free seat (`assets/seats.json`). Between the decks that takes about 25 seconds. | yes |
| `@camera seat`, `outside`, `street 493 -0.3 1.6` | In the bus, in front of it, or standing: metres along, right of the middle, up | |
| `@fade out 2`, `@fade in 2` | To black and back; words stay readable on black | yes |
| `@riders glass` | The passengers of the upper deck: `all`, `glass` (their seats are empty, but the windows still mirror them) or `gone`. Every scene begins with `all`. | |
| `@vanish fa05` | Take away somebody of the scene's `people` who has `"loose": true` | |
| `@have board`, `@have board 7`, `@lose board` | Puts a thing into the player's bag (key Q), turns it to one of its pages, or takes it away. It stays from scene to scene. Things and pages are in `src/NightBus.Core/Bag.cs`; put the direction before the line that speaks of it. Everybody has the music player anyway. | |
| `@weather storm`, `@rain 0.4` | auto, clear, light, moderate, heavy, storm; or a strength from 0 to 1 | |
| `@preset walled`, `@preset auto` | Hold one look (`assets/presets`), or blend by district again. `glass` turns up the lights of the cabin and makes its windows mirrors; it works best on a `dark` stretch. | |
| `@set trust 1`, `@add trust 1` | Counters, whole numbers starting at 0 | |
| `@if trust >= 2 -> knew` | Jump if true: `==` `!=` `>` `<` `>=` `<=` | |
| `@goto door`, `@end` | Jump; finish | |

The bus keeps driving while people talk, and while the player looks into the bag. It calls at each stop for 16 seconds, so use `@bus hold` where a conversation must not be interrupted. At the last stop it waits.

## story.json

```json
{
  "title": "尾班車",
  "about": "One or two lines for the menu.",
  "scenes": {
    "night": { "seed": 61, "seat": "L09A", "weather": "moderate", "route": { }, "people": [ ] },
    "after": { "seed": 28, "at": 285, "weather": "clear" }
  }
}
```

`"livery"` beside the title paints its bus: `red`, `green` (default), `blue`, `yellow` or `white`.

Everything in a scene is optional.

| Key | Meaning |
| --- | --- |
| `seed` | Which city fills the route. The same seed always gives the same street. |
| `route` | See below. Left out, it is the N28 of the free ride. |
| `at` | Start here, already moving. Left out, the bus stands at its bay of the terminus, up to 32 m before the first stop's 46. |
| `seat`, `weather`, `rain`, `preset` | How the scene begins |
| `roam` | `true` lets the player change seats and weather between lines |
| `people` | `{ "who": "fa05", "at": 488.6, "x": -2.75, "turn": 35, "umbrella": true }`. `x` is right of the middle of the road, `turn` is clockwise from the bus's direction. The names are in `src/NightBus.Core/Cast.cs`. `"loose": true` lets the script take them away with `@vanish`. |

### Routes

```json
"route": {
  "number": "N61", "destination": "井欄尾", "length": 600, "walledFrom": 333,
  "junctions": [ { "at": 264, "left": true, "right": true, "signals": true, "name": "望月街", "english": "Mong Yuet Street" } ],
  "stops": [ { "at": 46, "name": "海旁總站", "english": "Hoi Pong Terminus", "shelter": true } ]
}
```

Distances are metres along the street. The names appear on stop flags, street plates, the blind of the bus and the display inside.

- The street starts at the harbour terminus, becomes the old town at 108 m and the walled block at `walledFrom`.
- The first stop is always at 46. There are 2 to 8, at least 60 m apart; the street runs on 100 m past the last. Shelters only fit in the old town.
- Side streets lie in the old town, 72 m apart, at multiples of 3 m. Traffic lights need a street on both sides.
- `"turn": "left"` or `"right"` in a junction makes the bus turn there. It needs `left`, `right` and `signals` all true. Turns must be 120 m apart and alternate, and to the right lies the harbour: a first turn to the right needs `at` 310 or more.
- `"happenings": [ { "kind": "taxi", "at": 425 } ]` puts something in the way: `crossing` (people run over the street), `taxi` (one has stalled; the bus waits nine seconds), `works` (a narrow place), `dark` (no power for 64 m). Keep them 25 m or more from stops and junctions.
- `"highway"` puts an expressway between the old town and the walled block:

  ```json
  "length": 1860, "walledFrom": 1596,
  "highway": { "from": 360, "to": 1596, "lanes": 2, "number": 12, "name": "望月", "english": "Mong Yuet",
               "interchange": 840, "tunnelFrom": 981, "tunnelTo": 1161 },
  "stops": [ …, { "at": 840, "name": "望月隧道轉車站", "english": "Mong Yuet Tunnel Interchange", "shelter": true }, … ]
  ```

  `to` is the same as `walledFrom`. Leave out `interchange`, or both ends of the tunnel, for a road without them. The
  checker says what does not fit; the ramps alone take 171 m at each end, and the ground needs 60 m to rise to the hill. Keep
  `from` at 350 or more, or the wide road runs into the harbour.

  `"level": true` in it makes a trunk road instead: just as wide, but down on the ground, with pavements, houses and trees
  beside it. It has no ramps, so 126 m are enough without a tunnel.
- `"footbridges": [ 256.5, 471 ]` puts footbridges over the street: from house to house in the old town, with stairs over a
  trunk road. In the old town the middle of a shopfront looks best: a multiple of 3 m and a half more.
- `"flyover": true` in a junction with traffic lights takes another road over it.

The checker explains any rule a route breaks.

## In English too

Add the title to `story.json` and put the words in `script.en.txt`:

```json
"english": { "title": "The Last Bus", "about": "One or two lines for the menu." }
```

There must be a line for every line; directions, labels, choices and counters must follow `script.txt` in the same order, with the same names, so `@wait stop` keeps the Chinese name of the stop. The checker names the first line that differs. Without a translation the story plays in Chinese and the menu says so. Changing the language takes effect when a story is started.

## Voices

The language of the voices is a setting of its own. What each one reads:

| Voice | Reads |
| --- | --- |
| Mandarin | `script.txt` |
| English | `script.en.txt` |
| Cantonese | `script.yue.txt` |

`script.yue.txt` is the same script written the way people talk: 唔好意思 for 不好意思, 喺度 for 在這裡, 落車 for 下車. Written Chinese read out in Cantonese sounds like a newsreader. It is only spoken, never shown, and the names of the speakers must be those of `script.txt`.

Say in `story.json` what everybody sounds like. 旁白 is the narrator. Simplified Chinese works best here; age, sex, tone and pace are what matters:

```json
"voices": { "旁白": "三十多岁的女性，声音低而轻，语速偏慢。", "司機": "五十岁左右的男性，声音低沉沙哑，语气平淡疲惫。" }
```

Then record (see the README for setting it up):

```bash
DIR/env/bin/python scripts/make_voices.py DIR stories/last-bus
```

Every speaker gets one invented voice, kept in `voice/cast`, and speaks all languages with it. The program reads each line several times, keeps the take that speech recognition understands best, and lists the lines you should listen to. If one is wrong, `--again NAME` makes it anew; so does changing its words. A recording is named after its speaker and words, so a line you have changed is silent until it is recorded again, and moving lines costs nothing. The story checker counts what is missing. The names of the stops on the story's own route are recorded too.

Do not use the voice of a real person as a description or a sample. Say somewhere that the voices are computer-generated; this repository does so in the README and in `THIRD_PARTY.md`.

## In code

Progress is saved at every line; see [saves.md](saves.md). `StoryPlayer` runs a script against `IStage` (`src/NightBus.Core/StoryPlayer.cs`). The game implements it in `NightBusGame.Story.cs`; the checker and the tests implement it without graphics. A new direction needs its usage in `Script.cs`, a case in `StoryPlayer.Do`, and usually a method on `IStage`.

## Not possible yet

Getting off the bus and walking, changing who sits in it (riders are part of the baked bus model; `@riders` can only hide those upstairs), people who walk or gesture on cue, and sounds or music on cue.
