# TP-9M Field Terminal (PDA)

SPT 5.0 client mod: BepInEx 6 IL2CPP, .NET 10, Harmony. Fork of Maximozev/TP9M-FieldTerminal, reworked into a Zone-style PDA. Players read `README.md`; this file is for whoever works on the code.

## State

- **0.20.0** (2026-12-27): four interfaces (Zone, Terminal, Handheld, Field; players see "Theme") with a restart animation that comes back to the same page and line, a lowered hold one wheel notch below the furthest, a new wipe in three variations. 149 tests pass, all interop checks pass. **Not run in a raid yet.**
- 0.19.0 was played, without exceptions from the mod. The user found the wipe poor (it came from behind the tablet, and not in one sweep); 0.20.0 replaces it.
- Look at first in a raid: the restart with the map open (`DynamicMapsBridge.Refit`), the font of the Handheld theme, the wipe, turning with the mouse while it is lowered, one-handed mode (never tried in a raid).
- 0.17.0 was played: inspect clipped and bent joints oddly, first pull-out had a frame spike. Both are addressed in 0.19.0. 0.18.0 was never installed.
- No GitHub release yet.

## Rules

- Push to the fork (JoelHauser), never to the original author's repo. Commits, pushes, releases and pull requests only when asked.
- Keep the GUID `com.maximozev.fieldterminal` and the folder `BepInEx/plugins/TP9M-FieldTerminal`: it replaces the original in place.
- The version is in `Directory.Build.props` and `src/FieldTerminal/Plugin.cs`; the README names it too, with the number of tests.
- No README in the release zip. Player-facing text is short.
- Nothing from the S.T.A.L.K.E.R. games, and no meshes or sounds from Tarkov, in the repo. They stay in `.work/`, which is ignored.

## Design decisions

- The design of the PDA is liked: refine it (worn, vanilla, not futuristic), never replace it.
- The mouse is always on the PDA's screen while it is out; there is no setting for that. Holding the right mouse button turns the view, the free look key looks around. Walking keeps working. The inventory stays closed.
- It is just pulled out and put away: no belt or pouch, in words or sounds.
- Animations are calm and natural: no flips or flourishes, not fast.
- The wipe is one sweep, right to left, with the hand in front of the tablet all the time, never from behind it. Drops go only where the glove passes.
- The mouse turns the view only while the PDA is lowered or the look button is held.
- Drops and snow are dynamic (tilt, jolts, wind, how hard it falls), never a fixed overlay.
- Every action in and out of the PDA is logged through `ActionLog`. Do the same for new ones.

## Code

- `src/FieldTerminal.Core`: rules and movements without the game, unit tested. `InspectMotion`, `IdleMotion`, `WipeMotion`, `WetGlass` (drops, flakes, the case), `Shake` (what the water feels), `Themes`, `Reboot` (the stages of the restart).
- `src/FieldTerminal`: the game side. `PdaController` runs everything, `ArmPoser` places the arms, `PdaPoses` has the poses, `PdaScreen` and the pages draw the screen, `Skin` says where everything is in each interface, `BootView` draws the restart, `DeviceWeather` the drops, `Glass` the materials, `Settings` the options, `WorkWatch` the timings in the log.

Traps:

- The game squashes the arms in depth (`RibcageScaleCurrent`, 0.80 at a field of view of 65). `ArmPoser` works in the collarbone's space with `TransformPoint`/`TransformVector`; one average scale puts the hands inside the case.
- The elbow is a hinge. Do not turn it sideways to reach a place.
- `Hidden/Snowy` paints snow on everything whose stencil & 3 is 0. The case uses `_StencilType` 2; the glass is in render queue 2010, water and flakes in 2011.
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
- `.work/wipefit.py` fits the wipes, `.work/wipeputs.py` writes them into the code, `.work/wipemeasure.py` measures them. `.work/ui`: `bin/Ui.exe looks 740 looks` draws every interface and the restarts.
- `.work/checks.sh <dll>`: the four interop checks.
- `.work/par.py`, `.work/par2.py`: rendered stills. `.work/clip.sh`: the clips in `docs/forge`.

`tools/hand_preview` repeats the C# arm solver and the drops in Python: change both together.
