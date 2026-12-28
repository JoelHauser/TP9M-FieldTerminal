# TP-9M Field Terminal (PDA)

*A fork of [TP9M-FieldTerminal](https://github.com/Maximozev/TP9M-FieldTerminal) by Maximozev, reworked into a Zone-style PDA. It replaces the original: use one or the other.*

A worn, metal-cased PDA in the style of the Zone that you take out during a raid. Your thumb switches it on as it comes up and off as you put it away. It shows the live map, your tasks, a diary of what you finished and raid statistics while you keep moving.

![Taking it out, switching it on, using it and switching it off](docs/forge/clip-power.gif)

![Pointing and clicking with the mouse](docs/forge/clip-mouse.gif)

![Looking the PDA over](docs/forge/clip-inspect.gif)

![Wiping rain off the screen](docs/forge/clip-wipe.gif)

![Walking, jumping, stepping aside and turning](docs/forge/clip-walk.gif)

![The pages, drawn with example contents](docs/images/pages.png)

![The three themes](docs/images/themes.png)

![The map in the colours of each theme](docs/images/map-themes.png)

*Map of Woods by [Shebuka](https://github.com/the-hideout/tarkov-dev-svg-maps), recoloured. This one picture is under [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/), like the map.*

![Changing the theme restarts the PDA](docs/forge/clip-themes.gif)

*The pictures are drawn outside the game, with the mod's own screen, movements and model. Where they show the whole device, the map is a stand-in.*

- **Real buttons:** the thumbs press the button that is for what you do: the pad and OK, menu, back and camera. The buttons move, the lights show what it is doing, and the screen reacts when the button is down.
- **Ready at once:** one press and the page you left is there.
- **Mouse:** the pointer is on the PDA's screen as soon as it is up. It moves at your in-game mouse sensitivity. Point, click and drag the map while you keep walking. The right thumb follows your hand.
- **Closer to your eyes:** the mouse wheel brings the PDA nearer or further away. It stays where you left it, also when you put the PDA away and take it out again. One step past the furthest and your character lowers it, so you see almost everything around you. One step back and it is up again.
- **Look it over:** press `L` and your character looks at it from both sides and rolls it over to see the back.
- **It has weight:** the PDA and your arms move with your steps, trail when you turn, swing when you stop, and dip when you land. Buttons give under the thumb, and the case with them. Standing still, the hands tap, shift their grip, tilt it to the light or rest for a moment.
- **Rain and snow:** drops land on the glass and the case, bead up, swell, join and run down in streaks, the way it is tilted and shaken, and drip off the lower edge. Snow piles up, slides off in clumps when shaken and melts under a roof. When it gets hard to read, your character sweeps the glass clear with the right hand, not always in the same way.
- **Real glass:** the sun, lamps, torches and muzzle flashes shine on the screen, and dust and finger marks show where light falls on them.
- **A battery:** the PDA is an item you buy from Prapor at loyalty level 1 for 100,000 roubles, with AA batteries inside. It weighs nothing and works from anywhere in your gear, also from your backpack or secure container. The battery only goes down while the PDA is in front of you with its screen on. Press `R` and your character turns it over, slides the cover open and puts in a fresh one. AA batteries last 20 minutes, a rechargeable battery 45 and a GreenBat 180. Prapor sells AA batteries too. A battery sign on the screen shows what is left, warns you at 20% and 5%, and blinks red when it is empty or missing. Not for you? Set **PDA type** to **Original** in the F12 menu.
- **Map:** centered on you, with zoom, from the map mod you like: [Satellite](https://github.com/mrfums/satellite) with photographs from above and the floors inside buildings, or [Dynamic Maps](https://github.com/acidphantasm/SPT-DynamicMaps). Both take the colours of your theme. Drag it to look around, or use the buttons in its corner. `PgUp` and `PgDn` change the level.
- **Your choice on the map:** the **Layers** button switches teammates, enemies, extracts, tasks, loot and more on and off. At first Satellite shows only what helps you find your way.
- **Tasks:** all active tasks, those for the current map first, with trader, description and progress. Buttons above the list show or hide tasks by map.
- **Diary:** finished objectives, finished tasks and achievements of this raid.
- **Stats:** your character with the gear you wear, carried value, the most valuable thing you found in this raid, kills, combat, health, looting and more.
- **Three themes:** a worn Zone PDA, an old handheld computer and a modern field display. Each has its own layout, its own colours and its own way to start. Change it and the PDA restarts, back on the page where you were.
- **Make it yours:** a settings page on the PDA itself, with ready-made or your own colours for every theme, the case, glass, brightness, how you hold it, weather, sound and mouse. Everything is saved.
- **Precious metals:** besides ten paints the case comes in gold, silver, rose gold, copper, black chrome and five more brushed metals that mirror what is around you.
- **Two hands or one:** normally held with both hands. With a handgun you can hold it in one hand and still shoot and aim.
- **Camera:** there is one on the back. Aim with the mouse, zoom with the wheel and take photos. They are saved in the folder `PDA Photos` in your SPT folder. There is a flash too: off, on or automatic. Or switch it to video: MP4 films with the sound of the game, up to five minutes each, in the folder `PDA Videos`. A stabilizer keeps them calm while you walk, and with the flash switched on the light on the back shines all the time in video mode.
- **Light:** there is a light on the back too, for when you hold your pistol beside the PDA. It is fixed to the PDA and shines where your hand points it. Set its strength, range, width, edge, colour and shadows. This is still experimental.
- **Makes way for your pistol:** reload with the pistol out, or draw one with an empty chamber, and the PDA is switched off and put down first, then comes back. On a quick reload it drops out of the way at once and is still on when it returns.
- **Smoke meanwhile:** with [SMOKER](https://github.com/JoelHauser/Smoker) 2.1.1 or newer the cigarette stays in your lips. Now and then, or with `Alt` + `L`, your right hand moves the PDA aside and the left one takes the cigarette out for a drag or a look. The PDA stays on and keeps working.
- **Adjustable screen:** make it brighter or darker with two keys while it is out.
- **Night vision:** the screen stays sharp with goggles on. The game's blur of close things is off while the PDA is out.

## Requirements

**You need:** SPT 5.0 (client 1.3.5.1.48982) or SPT 4.1 (made for 4.1.6 and 4.1.7). There is a separate download for each.

**For the map page, one of these map mods.** With both installed you choose on the PDA. Without one, the map page stays empty and everything else works.

| Map mod | SPT 5.0 | SPT 4.1 | Good to know |
|---|---|---|---|
| [Satellite](https://github.com/mrfums/satellite/releases) | 2.0.1, the zip with `spt5` in its name | 2.0.1, the zip without `spt5` | Photographs from above, floors, loot and tasks. It has a server part too. The first time, take the full zip: `NoMaps` has no pictures in it. |
| [Dynamic Maps](https://github.com/acidphantasm/SPT-DynamicMaps/releases) | 1.4.0 or 1.4.1 | 1.3.0 or 1.3.1 | Drawn maps. It has a server part too. |

**Not needed, but they work together:**

| Mod | What it adds |
|---|---|
| [SMOKER](https://github.com/JoelHauser/Smoker) 2.1.1 or newer | Smoking while you use the PDA. 2.1.1 is not out yet; with 2.1.0 this part stays off. |
| [Continuous Load Ammo](https://github.com/ozen-m/SPT-ContinuousLoadAmmo) | Load a magazine with the PDA out: it is put away first, and your weapon comes back when the magazine is done. |
| [UI Fixes](https://github.com/tyfon7/UIFixes) | The PDA keeps its name on its icon, and a tag you give it is shown as you set it there. |
| Flogger | Its Quick sell line in the PDA's menu is short. |
| [Stance Overhaul](https://github.com/space-commits/spt-stance-overhaul/releases) (SPT 4.1 only) | The handgun is held beside the PDA while that is out, and goes back to its stance afterwards. |

The mod has a small server part that adds the PDA to Prapor. It replaces the original TP9M-FieldTerminal.

## Install

1. Download the zip for your SPT from the [releases](https://github.com/JoelHauser/TP9M-FieldTerminal/releases): the one that ends in `SPT5.0` or the one that ends in `SPT4.1`. They are not interchangeable.
2. Close the game and the server.
3. Unpack the zip into your SPT folder, the one with the `BepInEx` folder in it. You should then have `BepInEx/plugins/TP9M-FieldTerminal` and `SPT_Runtime/user/mods/TP9M-FieldTerminal`.
4. Install a map mod from the list above, if you want the map.
5. Start the game and buy the PDA from Prapor. Put it anywhere in your gear, go into a raid and press `J`.

**Update:** unpack the new zip over the old files. **From 1.0.0 or older:** the PDA is an item now, so buy one from Prapor, or set **PDA type** to **Original** under **Realism** in the F12 menu to have it as before. **Coming from the original mod:** the same, it goes into the same folder. **Remove:** first take the battery out of every PDA you have, then sell or discard them. Close the game and the server, delete `BepInEx/plugins/TP9M-FieldTerminal` and `SPT_Runtime/user/mods/TP9M-FieldTerminal`, and `BepInEx/config/com.maximozev.fieldterminal.cfg` if you also want the settings gone.

## Controls

| Key | What it does |
|---|---|
| `J` | Take out or put away. It comes out in both hands, and your weapon is put away until you put the PDA away. |
| `Ctrl` + `J` | Take your handgun out beside the PDA, or put it away again |
| `Alt` + `J` | Next page |
| `Left` / `Right` | Previous / next page |
| `Up` / `Down` | Pick a task or a setting, or scroll. On the map: open the list of layers. |
| `PgUp` / `PgDn` | Map one level up or down, with both hands on the PDA. `Enter` goes back to the level you are on. |
| `Enter` | Show or hide a task's details, change the picked setting, or center the map on you again |
| Mouse | Move the pointer. Click anything on the screen, drag the map, the sliders and the scroll bar. |
| Mouse wheel | Bring the PDA closer to your eyes or further away. Past the furthest it is lowered, and the mouse turns your view again. |
| `Alt` + mouse wheel | Zoom the map, or scroll |
| `Alt` + `Up` / `Down` | On the settings page: next or previous group |
| `R` | Change the battery, with both hands on the PDA. It takes the fullest one from your pockets, rig or backpack. The PDA's icon in your inventory shows the charge that is left. To take the battery out, right-click the PDA in your inventory: **Unload battery**. |
| `L` | Look the PDA over, with both hands on it. Press it again, click or use the PDA to stop. |
| `Alt` + `L` | With SMOKER: look at the cigarette in your lips |
| `Tab` | Put it away, like `J`. You can switch this off. |
| Hold right mouse button | Turn your view as usual |
| Free look key | Look around while the PDA stays in front of your body |
| `]` | Open or close the camera, with both hands on the PDA. Left mouse button or `Enter`: photo, or start and stop a video. Mouse wheel: zoom. Hold the right mouse button for the pointer. |
| `[` | Light on the back on or off, with the PDA in one hand and the pistol in the other |
| `-` / `=` (`+`) | Screen darker / brighter, with one or two hands. Your choice is saved. |

Changing pages, scrolling, zooming, the mouse and the distance need both hands on the PDA. The inventory stays closed until you put the PDA away. `Tab` means the key you use for the inventory.

The **Hold** settings page sets how high and how close you hold the PDA, how much it moves with you, and what the wheel does. The cursor, the scroll direction and the `Tab` switch are on the **Mouse** page. A key for wiping the screen yourself can be set in the F12 menu.

## Settings

Open the **Settings** page on the PDA. What you change there works at once and is saved in `BepInEx/config/com.maximozev.fieldterminal.cfg`, so it is still there after a restart and after an update. The keys can be changed in that file or in the F12 menu, which shows only what you are likely to need there: fine tuning appears with its advanced settings, and the rest is on the PDA. The last page puts everything back except the keys.

The **Map** page of the settings picks the map mod (**Map from**; Automatic takes Satellite when it is installed) and everything that is shown on the map. Your choices for Dynamic Maps only count on the PDA: your own map screen stays as it is. What is switched off in Dynamic Maps itself cannot be shown on the PDA. **Show** has ready-made choices for Satellite: Navigation, Loot, Everything, or your own.

**Map in theme colours** is on by default. Switch it off to see the maps in their own colours.

**Weather amount**, on the **Weather** page, sets how quickly rain and snow gather. **Wipe when covered** sets how much of the screen has to be covered before your character wipes it, and **Least time between wipes** how long it waits at least. **Automatically wipe screen** switches it off.

**Case**, on the **Look** page, changes what the PDA is made of. **Colours** has ready-made ones for the screen, among them Black and gold, Platinum and Neon.

**Light**: everything about the light on the back, and whether it comes on by itself with the pistol. **Camera**: opens it, and sets the flash, the size of the photos (1024 x 768, 1600 x 1200 or 2048 x 1536) and videos (800 x 600, 1440 x 1080 or 1920 x 1440), the video stabilizer (off, on or strong), and the frames per second of videos: 60, 90 or 120. A video cannot have more than your game shows.

**Battery percentage** and **Battery colours**, on the **Screen** page: a number on the battery sign, and whether it takes the colours of your theme, goes from green to red, or stays plain. Whether the PDA needs batteries is under **Realism** in the F12 menu, and so is **Battery life**: one slider that makes all of them last from a quarter to ten times as long. Below it each kind has its own minutes. So is **Start-up time**: how many seconds the PDA takes to start. 2 is normal, lower is quicker, and 0 is at once.

**Cursor**, on the **Mouse** page, changes the pointer: six shapes, and any of them larger, smaller or in another colour.

## If something does not work

Look in `BepInEx/LogOutput.log` for lines with `Maximozev-FieldTerminal`. Everything you do with the PDA is written there too, in lines that start with `Action:`. If an update of a map mod changes something this mod needs, only that part stops, and one of these lines says which.

## Build it yourself

This branch is the version for SPT 4.1. The one for SPT 5.0 is on [`main`](https://github.com/JoelHauser/TP9M-FieldTerminal/tree/main).

You need the .NET 10 SDK and an SPT folder where the game was started once with BepInEx.

```
dotnet run -f net472 --project tests/FieldTerminal.Core.Tests
dotnet build -c Release src/FieldTerminal/FieldTerminal.csproj -p:GameDir="C:\SPT"
python tools/package.py
```

The build is in `src/FieldTerminal/bin/Release/TP9M-FieldTerminal`, the zip in `dist`.

The sources of the model, sounds and hand poses are here too:

- `assets/model/build_pda.py` makes the model, its moving parts and its textures in Blender 4.5. The results are in `assets/model/build`.
- `assets/model/build_rugged.py` and `assets/model/build_console.py` make the tablet and the console in the same way, with `kit.py`. `tools/model/pack_textures.py` packs the textures into the small files the mod loads. The tablet and the console are shelved and not in the download; `-p:AllDevices=true` builds them in.
- `tools/screen/make_chrome.py` draws the frame around the pages, the icons and the pointer, `tools/screen/make_tabs.py` the signs of the Field theme, `tools/screen/make_glass.py` the marks on the glass.
- `tools/model/make_batteries.py` makes the batteries, their shapes and their labels. Run `pack_textures.py` after it.
- `tools/sounds/make_sounds.py` makes the device's own sounds, `tools/sounds/make_candidates.py` the ones to choose from (run it first, into `assets/sounds/candidates`).
- The movements are calculated in code: `src/FieldTerminal/PdaPoses.cs`, `src/FieldTerminal/ArmPoser.cs` and `src/FieldTerminal.Core`. `tools/hand_preview` finds how the hands hold each device (`units.json`, written into the code by `write_units.py`) and draws everything in Blender. It needs the hand mesh from your own game, which is not included.

## Tests

The rules that need no game are tested automatically (279 tests, all pass for 1.1.0 on both SPT 5.0 and SPT 4.1). This still has to be seen in a raid with 1.1.0:

- [ ] The PDA in the backpack, in the secure container and in a case: it comes out, and the battery change works
- [ ] The charge on the PDA's icon in the inventory: as the battery drains, after a change, and without a battery
- [ ] Taking out and putting away, with both hands and with a handgun: calm and without the hands going through the case, and the thumb is on the button when the screen changes
- [ ] The thumbs on the right button for tabs, back, layers, the camera, clicks and arrows, and nothing jumping between them, while changing pages, picking and opening tasks, scrolling and zooming
- [ ] The mouse: as fast as the game's own sensitivity, there as soon as the screen is on, clicks, dragging the map, walking while pointing, looking around with the right button, no shots or turning while pointing
- [ ] The wheel: closer and further, remembered the next time, and with `Alt` on every page
- [ ] Lowering the PDA with the wheel, looking around and walking with it lowered, and raising it again with the wheel or a page key
- [ ] `L`: looking it over, stopping halfway, reloading or putting it away meanwhile, and `L` examines the weapon again when the PDA is away
- [ ] The height it is held at, and the motion when walking, sprinting, stopping, turning, jumping and crouching
- [ ] The inventory key puts the PDA away, or does nothing when that is switched off, and opens the inventory again when it is away
- [ ] Free look with the PDA out
- [ ] Rain and snow on the glass and the case, outside and under a roof, and wiping it off, by itself and with a key
- [ ] The Satellite map: connecting, floors, changing maps during a raid, and a map it has no picture of
- [ ] The layers list and what each choice shows and hides, with both map mods
- [ ] The sun in the glass is gone behind your head
- [ ] The metal cases: how they shine in the sun, inside and at night, and changing them
- [ ] The page stays bright with TraceSix
- [ ] The three themes: the restart, the page and line it comes back to, the map after it, their colours, and the paints of the case
- [ ] The map in the colours of each theme: names easy to read, changing floors, the switch for it, and your own map screen and mini map looking as they always did
- [ ] Frame rate with the PDA away, out, and on the map and stats pages; no stutter when it is taken out
- [ ] Reflections: sun behind you, lamps, torch, indoors, night
- [ ] Winter: no snow on the PDA when looking down
- [ ] Shooting and aiming with a handgun while holding the PDA
- [ ] Running, in both modes
- [ ] Healing, grenades, climbing, looting, reloading and changing weapons while it is out or on its way
- [ ] The five pages, with and without Dynamic Maps
- [ ] The settings: each one works at once, and is still there after restarting the game
- [ ] The buttons and the zoom bar on the map, the filters above the tasks and the diary
- [ ] Opening doors and picking things up with the PDA out: the hand is seen, and the PDA comes back
- [ ] The camera: never black, also with mods that change the light, the fog or reflections (the log says what it had to do without), sky, grass, bushes and shadows in the picture, shade that is not black and snow that is white with TraceSix, the flash, its brightness by day and night, zoom, photos in all sizes, and scopes looking right afterwards
- [ ] The video stabilizer while walking, running and turning, and switched on and off in the middle of a video. The light in video mode: on with the flash, off when that is switched off, with photos and when the camera closes
- [ ] Videos: smooth in all three rates, right colours, the sound of the game in time with the picture and nothing of other programs, ending after five minutes, snow and grass still there afterwards, playing in your usual player, and the file is there when the camera or the game is closed meanwhile
- [ ] Taking it out while looking down: it comes up from below the view
- [ ] Standing still for some minutes: the hands move now and then
- [ ] Smoking with the PDA out: a drag, a look with `Alt` + `L`, throwing it away, and a door, the pistol or putting the PDA away in the middle of it
- [ ] Walking sideways with the pistol out: the PDA stays calm and clear of the gun
- [ ] With the pistol out: turning quickly, putting the PDA away without touching the gun, also with a stance mod, a reload, a quick reload, looking into the magazine and clearing a jam
- [ ] Heavy rain: drops run over the lower edge and drip off, and a wipe leaves only a faint film for a moment
- [ ] Held close and put away: it goes back first, then down, and comes out as close as it was
- [ ] Taking it out while examining the weapon: the examining stops and the weapon goes down at once
- [ ] The light: by night and in dark rooms, every setting, a reload, putting it away
- [ ] Brightness keys, night vision
- [ ] With Continuous Load Ammo: its key with the PDA in both hands and beside the pistol, picking the ammo with the wheel, and the weapon back afterwards
- [ ] Dying and extracting with the PDA out, then a second raid

## Credits and license

Original mod by [Maximozev](https://github.com/Maximozev/TP9M-FieldTerminal). This fork, with the new PDA, screen, animations, mouse and sounds, by [JoelHauser](https://github.com/JoelHauser). The devices, their textures and the electronic sounds are original. Its look is a nod to the S.T.A.L.K.E.R. games; nothing from them is included, and this mod has no connection to them. The handling sounds are played from your own game installation and are not included. The maps come from separate mods, which are not included: Dynamic Maps by mpstark, CJ, acidphantasm and contributors, and Satellite by Fums, whose map scans are under [CC BY-NC 4.0](https://creativecommons.org/licenses/by-nc/4.0/).

MIT license, see [LICENSE](LICENSE).
