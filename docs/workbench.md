# The workbench · 工作台

A page in the browser for whoever works on the game: look at seeds, lay out routes, go through the models and textures, and write stories. In Chinese and English; the button at the top right changes the language.

```sh
dotnet run --project src/NightBus.Workbench -c Release        # then open http://localhost:5180
```

It needs the repository and the [.NET 10 SDK](https://dotnet.microsoft.com/download), nothing else. It is not in the packages for players, and players cannot choose the routes made with it.

## For the game

| Page | What it does |
| --- | --- |
| **Seeds** | The plan and facts of a seed. Searches for seeds by what they have: a roundabout, three lanes, no tunnel, four turns |
| **Routes** | Copies the route of a seed, or begins with a plain one. Stops, junctions, events, footbridges and the ends of a wide road are dragged along a line; whatever the generator could not build is named at once. Saved in `routes/`, where the scenes of stories can take it. The houses always come from the seed |
| **Assets** | Every model and texture with a picture that can be turned, its triangles, size, licence, and what uses what. Mark one **to fix** or **to improve**, with a note and a priority; the marks are in `art/review.json`. Nothing is changed here: models are made in `blender/`, textures in `scripts/` |
| **Structure** | Finds junctions, roundabouts, shops, stairs and events of a street by kind or name, and shows what the checks found, there or in the next 25 streets |

## For stories

| Page | What it does |
| --- | --- |
| **Script** | As cards, as text, or both side by side. A card is one line of `script.txt`, so both are the same text and can be changed in turn. The English and Cantonese scripts stand below each line and follow when lines are added, moved or removed |
| **Branches** | Where each choice leads, and which parts nothing leads to |
| **Scenes** | Seed or saved route, seat, weather, and the people in the street, put down with a click on the plan |

Every change is checked while you write: mistakes with their line, lines without a translation or a recording, and how long the story takes. The files stay what [stories.md](stories.md) describes, so any other editor works too. If a file has been changed elsewhere since it was opened, saving is refused instead of overwriting it.

## The game window

**Open in the game** and ▶ beside a line start one window of the game, compiled first if need be, and later tell the same window what to show. A story can begin at any line: what leads there the shortest way is done without waiting, choices, counters, weather and seat included. This window saves nothing, and closes with the workbench.

## Keys

Ctrl+S saves. In the script, Ctrl+Z and Ctrl+Shift+Z undo and redo when no field is being typed in; a line moves with Alt+↑ and Alt+↓ on its number. In the plan of a route the arrow keys move what is chosen, with Shift ten steps at a time.

## How it is made

`src/NightBus.Workbench` is a small web server on top of `NightBus.Core`, so it knows the same rules as the game; the page in `web/` is plain JavaScript without a build step. It listens only on this computer, answers no other web page, and writes only to `routes/`, `stories/` and `art/review.json`. What the checks say is translated in `Words.cs`; a new message there needs a line, `WorkbenchTests` names those that lack one. The window of the game is `NightBus --remote`, which reads one `PreviewOrder` per line from standard input.
