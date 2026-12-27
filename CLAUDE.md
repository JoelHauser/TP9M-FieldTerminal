# TP-9M Field Terminal (PDA)

**Branch `spt-4.1`**: the SPT 4.1.x version (BepInEx 5, Mono, net472). See "SPT 4.1" below first; the rest was written for the 5.0 version on the other branch and holds for both unless it says otherwise.

SPT 5.0 client mod: BepInEx 6 IL2CPP, .NET 10, Harmony. Fork of Maximozev/TP9M-FieldTerminal, reworked into a Zone-style PDA. Players read `README.md`; this file is for whoever works on the code.

## State

- **0.23.0** (2026-12-27, 4.1 and 5.0): the map comes from Satellite or Dynamic Maps (`PdaMap`), with choices for what is on it and a list of layers; rain and snow can be seen and build up; TraceSix no longer blanks the page; the sun in the glass is hidden behind the head. 198 tests pass. Two reviews of the new code are worked in. Installed 2026-12-27 in `H:\SPT4.1.X` and `H:\SPT4.1.X FIKA` (the 5.0 build in `H:\5PT`). **Not run in a raid yet**, and Satellite itself was in none of these games. Look at: the first connection to Satellite, "Satellite: line closed" in the log (its time in a frame), how much snow and rain there is, "the PDA's own work" while it snows.
- **0.22.1** (2026-12-27): review of the whole code, nothing new for the player. Everything that a raid leaves behind is cleared in one place (`Leave`), an error while putting the PDA away no longer repeats, a PDA that the game destroys gives the weapon back, theme changes no longer tint pictures, the map gets its own colours back at once. Speed: `PlainMath` (vector maths without calls into the game, for `PdaController`, `ArmPoser`, `PdaPoses`), `FirstRuns` in `WorkWatch.cs` (compiles the mod's methods ahead), long lists and the map in steps. 163 tests pass, `.work/run` 27 runs 0 wrong, all interop checks pass, every page and movement is the same as before. **Not run in a raid yet.** Look in the log for "Compiled ahead", "the game took" (whose time the switch to one hand is) and the longest work in one frame.
- 0.22.0 (2026-12-27): the map of Dynamic Maps is drawn in the colours of the theme (setting "Map in theme colours", on). `MapInk` (Core) gives every kind of ground its colour, `MapPaint` recolours the live map and gives the colours back when it is shown elsewhere. 169 tests pass, all interop checks pass. Installed in `H:\5PT` on 2026-12-27. **Not run in a raid yet.** Look at: names on the map with every theme, the first seconds after taking it out, the player's own map screen (must look as always), changing floors.
- 0.21.0 (2026-12-27): three devices to choose from (setting "Device": Field PDA, Rugged tablet, Handheld console). Changing it while one is out puts that away and takes the new one out, on the same page. Each device has its own model, grip, thumbs and wipes. 166 tests pass, all interop checks pass. Played on Woods 2026-12-27 without exceptions from the mod: all devices, all themes, one hand. Not covered: rain and snow, putting it away with the key, extracting. Longest work in one frame: 34 ms changing colours, 26 ms first time out, 21 ms new pages and one hand.
- 0.20.0 (2026-12-27, installed for a few hours, never played as far as known): four interfaces (Zone, Terminal, Handheld, Field; players see "Theme") with a restart animation that comes back to the same page and line, a lowered hold one wheel notch below the furthest, a new wipe in three variations.
- 0.19.0 was played, without exceptions from the mod. The user found the wipe poor (it came from behind the tablet, and not in one sweep); 0.20.0 replaces it.
- Look at first in a raid: changing the device (also from the F12 menu, and interrupted), the restart with the map open (`DynamicMapsBridge.Refit`), the font of the Handheld theme, the wipe, turning with the mouse while it is lowered, one-handed mode (never tried in a raid).
- 0.17.0 was played: inspect clipped and bent joints oddly, first pull-out had a frame spike. Both are addressed in 0.19.0. 0.18.0 was never installed.
- No GitHub release yet.

## SPT 4.1

0.22.1 was played in a winter raid 2026-12-27 (no Dynamic Maps): all good but for winter snow on the glass. 0.22.2 fixed that (confirmed in a raid) and blanked the page with TraceSix, which 0.23.0 fixes. The sources are those of 5.0 with as few changes as possible, so that its changes can be merged over. What differs is in `src/FieldTerminal/Compat` and `src/FieldTerminal.Core/Compat`; put new differences there too:

- `Core/Compat/Polyfills.cs`: what .NET 4.7.2 lacks. Core and its tests build for both.
- `Compat/Il2Cpp.cs`: stand-ins for the IL2CPP names (`IntPtr` is the object itself). `Compat/Game41.cs`: every member the 4.1 game names or hides differently.
- `Compat/BorrowedMap.cs`: Dynamic Maps for 4.1 (1.3.0, 1.3.1) has no `TryRegisterExternalMap`, so this moves its raid map into the PDA from outside. A version with that function is used directly. `Compat/MapSheet.cs`: its floors are SVG sprites here, not meshes.
- `FirstRuns` compiles with `GetFunctionPointer` and leaves out classes that run something when first used, because Mono runs that too.
- `Compat/Teardown.cs`: everything is undone when the plugin is loaded again while the game runs.
- Nothing may be taken out of a dictionary while going through it: .NET 10 allows that, the older runtime throws.

```
dotnet run -c Release -f net472 --project tests/FieldTerminal.Core.Tests
dotnet build -c Release src/FieldTerminal/FieldTerminal.csproj -p:GameDir="H:\SPT4.1.X"
dotnet run -c Release --project tools/check41 -- "H:\SPT4.1.X" .work/dm41/rel-1.3.0 .work/dm41/rel-1.3.1
```

`tools/check41` checks the built plugin against a game folder: used members, patch targets and their parameters, private names, shaders, embedded files, names in Dynamic Maps. Run it for both installs.

## Rules

- Push to the fork (JoelHauser), never to the original author's repo. Commits, pushes, releases and pull requests only when asked.
- Keep the GUID `com.maximozev.fieldterminal` and the folder `BepInEx/plugins/TP9M-FieldTerminal`: it replaces the original in place.
- The version is in `Directory.Build.props` and `src/FieldTerminal/Plugin.cs`; the README names it too, with the number of tests.
- No README in the release zip. Player-facing text is short.
- Nothing from the S.T.A.L.K.E.R. games, and no meshes or sounds from Tarkov, in the repo. They stay in `.work/`, which is ignored.

## Design decisions

- The design of the PDA is liked: refine it (worn, vanilla, not futuristic), never replace it.
- All devices show the same interface; only the case and the hands differ. No brand names, logos or parts of real products on them.
- The mouse is always on the PDA's screen while it is out; there is no setting for that. Holding the right mouse button turns the view, the free look key looks around. Walking keeps working. The inventory stays closed.
- It is just pulled out and put away: no belt or pouch, in words or sounds.
- Animations are calm and natural: no flips or flourishes, not fast.
- The wipe is one sweep, right to left, with the hand in front of the tablet all the time, never from behind it. Drops go only where the glove passes.
- Lowered, as much of the case's upper edge stays in view with every device (`PdaPoses.Lowered` takes its height).
- After the wipe the right hand drops straight down out of view; on the console it must not drift along the lower edge.
- The mouse turns the view only while the PDA is lowered or the look button is held.
- Drops and snow are dynamic (tilt, jolts, wind, how hard it falls), never a fixed overlay.
- Every action in and out of the PDA is logged through `ActionLog`. Do the same for new ones.

## Code

- `src/FieldTerminal.Core`: rules and movements without the game, unit tested. `InspectMotion`, `IdleMotion`, `WipeMotion`, `WetGlass` (drops, flakes, the case), `Shake` (what the water feels), `Themes`, `Reboot` (the stages of the restart), `DeviceUnit` (everything that differs between devices), `UnitSwap` (when one is changed for another).
- `src/FieldTerminal`: the game side. `PdaController` runs everything, `ArmPoser` places the arms, `PdaPoses` has the poses, `PdaScreen` and the pages draw the screen, `DeviceModel` loads a device's mesh and textures a little each frame, `Skin` says where everything is in each interface, `BootView` draws the restart, `DeviceWeather` hands the weather to the game (`Weathering`, `SnowCover`, `WeatherLook` in Core make it), `Glass` the materials, `GlassPasses` what is done to the glass between the game's steps of drawing, `PdaMap` is the only way to the map, `Settings` the options, `WorkWatch` the timings in the log.

Another device: a model script like `assets/model/build_console.py`, textures through `tools/model/pack_textures.py`, an entry in `tools/hand_preview/units.json`, then `fit_grip.py`, `fit_index.py`, `fit_thumbs.py` (one at a time, they all write `units.json`), the wipes, `write_units.py`, and a description in `Units.cs`. `Units.Hands.cs` and `WipeWays.cs` are generated.

Satellite (`src/FieldTerminal/Satellite`, `Core/Satellite`): our own client for the pages its server part serves at `/satellite/` (`api/maps`, `api/places`, `api/things`, the stream `api/stream`, picture tiles). `SatelliteLink` listens on a thread, `SatelliteWorker` opens and colours pictures on another, `SatellitePlan` decides what is drawn. The tiles are WebP; `Vp8Picture` is our own reader, written from RFC 6386. Satellite is CC BY-NC 4.0: never copy its code, lists or pictures, never ship them, and keep its credit on the map.

Traps:

- The glass has the mark of the hands only between `AfterGBuffer` and the snow (`GlassPasses`). After that it must be 0, or TraceSix's pass OBJCLEAR blanks the page. In Unity 2022 a surface whose shader sets no stencil also wipes the case's mark.
- The sky mirrored in the glass does not know the player: `HeadShade` and `GlassShadow` hide the sun behind him.
- Meshes have to run clockwise seen from outside: the game's shaders leave out the back. All drops and flakes were invisible because of that until 0.23.0. A test checks it.
- Snow and drops on the case use the shader of the case, not that of the glass, which glows.
- Markers of Dynamic Maps are hidden with a see-through group only (`MapMarks`), never switched off: the player's own map shows the same ones.
- A map that Satellite does not have fails for that raid only, or the page would go back and forth between two maps.
- The map on the PDA is the player's own map, moved over. Whatever is changed on it has to be given back. Its drawings are meshes with a colour per point; all maps use the same few colours (`MapInk.Legend`).
- The game squashes the arms in depth (`RibcageScaleCurrent`, 0.80 at a field of view of 65). `ArmPoser` works in the collarbone's space with `TransformPoint`/`TransformVector`; one average scale puts the hands inside the case.
- The page has to lie in front of the case's own glass (`DeviceUnit.Front`), or the screen is black.
- The elbow is a hinge. Do not turn it sideways to reach a place.
- `Hidden/Snowy` paints snow on everything whose stencil & 3 is 0. The case uses `_StencilType` 2; the glass is in render queue 2010, water and flakes in 2011, and `GlassPasses` finds them by that.
- The 14 colours of a theme must all differ: a change of theme finds each part of the page by its old colour. A test checks it, and that the text can be read.
- Weather: `RainController.IsCameraUnderRain`, `Intensity`, `FallingVectorV3`; in winter it is snow.
- `LookX`/`LookY` are only above zero while the game's free look key is held.
- BepInEx overwrites `LogOutput.log` at every launch: copy a raid's log first.

## Build and check

```
dotnet run -c Release --project tests/FieldTerminal.Core.Tests
dotnet build -c Release src/FieldTerminal/FieldTerminal.csproj -p:GameDir="H:\5PT" -p:DeployToSpt=false
python tools/package.py
```

Before installing, also run `jitcheck`, `patchsig.cs`, `icallcheck.cs` and `ptrtrap.cs` from `SPTStudy/tools` on the built DLL. Install only with the game and the server closed, after backing up the files that are replaced and the settings file.

## Animations: measure, do not judge by eye

Local only, in `.work/` (it needs the game's glove mesh):

- `NOPIC=1 bash .work/seqs.sh 64 two one look wipe snow idle walk mouse` plays the mod's own code outside the game, then `python .work/measure.py sq_two sq_look ...` lists joint angles, hands in the case and speeds. `!!` is past what a real joint can do.
- Known and out of view: with the PDA scrolled closest the left forearm turns 108 degrees; walking and turning reaches 103 for a moment.
- `.work/wipefit.py` fits the wipes, `.work/putwipes.py` writes them into `units.json` and `write_units.py` from there into `WipeWays.cs`, `.work/wipemeasure.py` measures them.
- Previews of the real screen code: `.work/uimap` (with the map in the theme's colours: `bin/Ui.exe looks 740 looks` draws every interface and the restarts) and `.work/ui_devices` (plays the sequences; `seqs.sh` and `wipeseqs.sh` build it and write into `.work/ui` and `.work/uiw`, which are only output folders now). `measure.py`, `par.py`, `clip.sh` and the like read those recordings, so play the sequence first.
- `.work/checks.sh <dll>`: the four interop checks.
- `.work/par.py`, `.work/par2.py`: rendered stills. `.work/clip.sh`: the clips in `docs/forge`.
- `tools/hand_preview/measure.py <Device> .work/thumbs.json <runs>` measures the other devices; `PDA_UNIT` picks the device in the preview, `sequence.py` and `wipefit.py`.
- `.work/stills.sh <Device> <name> <width> <samples> eye hold near low one` renders the holds. It works in `.work/dev`, the copy in which 0.21.0 was made (with its built previews): bring the sources there up to date first.
- `.work/run` (`dotnet build -c Release .work/run`, then `bin/Run.exe`) runs the real `PdaController` against a stand-in for the game and changes devices in every interrupted way.

`tools/hand_preview` repeats the C# arm solver and the drops in Python: change both together.
