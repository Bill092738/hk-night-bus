# Saves and settings

Everything is saved by itself, as JSON that can be read and mended by hand.

| | Folder |
| --- | --- |
| Linux | `~/.config/hk-night-bus/` |
| Windows | `%APPDATA%\hk-night-bus\` |
| macOS | `~/Library/Application Support/hk-night-bus/` |

| File | Holds | Written |
| --- | --- | --- |
| `settings.json` | Language, voices, volume, picture, key hints, movement | At every change |
| `saves/ride.json` | The last free ride | Every 5 seconds, and on leaving |
| `saves/story-ID.json` | One story: where it stands, every choice, and how it ended each time | At every line and the moment a choice is made |

**Continue** in the main menu takes up the newest of them. A story that has been begun asks whether to go on or start over. To forget something, delete its file.

A file is written beside the old one and then takes its place, so a crash or a power cut costs one line at most. A file that cannot be read is renamed to `.bad`, not deleted. A file from a newer version of the game is neither read nor overwritten.

Runs without a window neither read nor write any of this. A ride started with `--km`, `--seat` and the like is not saved; a story started with `--story` begins at the beginning and is saved.

## A story's file

```json
{
  "version": 1,
  "saved": "2026-12-25T14:01:54-05:00",
  "story": "last-bus",
  "progress": {
    "scene": "night",
    "step": 14,
    "text": "鄰座男人：也對。戲院都拆了，還留個站做甚麼。",
    "script": "5112074ba4da3c18",
    "counters": { "honest": 1 },
    "history": [ { "step": 10 }, { "step": 11, "option": 0, "text": "那個站去年取消了" }, { "step": 13 } ]
  },
  "stage": { "seat": "L09A", "weather": "Moderate", "outside": false, "lookRight": 36, "lookUp": -4, "dark": false },
  "ride": { "s": 84.35, "speed": 6.6, "clock": 15.4, "phase": "Driving", "nextStop": 1, "doors": 0, "dwell": 16, "paused": false, "committed": false },
  "endings": [ { "at": "2026-12-24T23:10:00-05:00", "choices": [ { "step": 11, "option": 0, "text": "那個站去年取消了" } ] } ]
}
```

| Key | Meaning |
| --- | --- |
| `version` | Of this format. It goes up when old files can no longer be read as they are. |
| `progress` | Missing when the story has been finished and not begun again |
| `step` | The step of the script that comes next, counted from 0 without comments and labels. It is the same in every language, so a story begun in Chinese goes on in English. |
| `text` | That step in `script.txt` |
| `script` | Fingerprint of `script.txt` |
| `history` | What was read, and with `option` what was chosen. The log is written from it in the language that is set. |
| `counters` | Those of `@set` and `@add` |
| `stage` | Seat, weather (`rain` if held at a strength), `preset` if held, camera (`street` if standing there), head in degrees, `dark` after `@fade out`, `bag` with the things and their pages after `@have`, `riders` and `vanished` after `@riders` and `@vanish` |
| `ride` | Metres along the street, metres a second, seconds since the start, and what the bus is doing |

If the script has been changed since, its fingerprint differs. The game then looks for the same words in the same scene; if they are gone, the scene starts again with the counters as they were; if the scene is gone too, so does the story.

The free ride has `seed` in place of `story` and `progress`.

## In code

`Save`, `StoryProgress`, `StageState`, `RideState` and `SaveFolder` are in `src/NightBus.Core/Save.cs`. `StoryPlayer` calls `IStage.Mark` wherever a story can be taken up again; `NightBusGame.Save.cs` writes it down with the stage. A new direction that changes the picture for good needs a field in `StageState`.
