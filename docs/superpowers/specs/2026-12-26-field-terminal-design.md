# TP-9M Field Terminal (PDA): design

Status: approved on 2026-12-26.

## Why

Checking tasks means opening a full menu, which leaves the player open to being flanked or shot.
The PDA shows the map and the current tasks in the player's hand while they keep moving, and in
one-handed mode they can still shoot back.

## Decided by the author

- First release has everything, including one-handed hipfire and ADS.
- An original PDA in the style of the game: rugged military handheld with an armored case and tall screen. The reference
  pictures are only loose references for the idea and how it is held, not a device to copy.
- Ronin (the local Qwen worker) helps with some of the tasks.
- Tasks tab: active tasks for the current map only, with objectives and progress.
- Controls: configurable keybinds plus scroll wheel.
- One-handed mode is for handguns only.
- The map comes from the Dynamic Maps mod.
- Custom model plus three animations: two-handed draw, switch to one hand, crossed-arms ADS.
  Source files are included.

## What is installed on this PC (checked)

| Part | Finding |
|---|---|
| Game | 1.3.5.1.48982, Unity 6000.5.7f1, compiled as IL2CPP |
| Mod loader | BepInEx 6 on .NET 10, so SPT 4 style client mods and examples do not carry over |
| Dynamic Maps | 1.4.0, MIT license, client and server parts installed |
| Tools | Unity 6000.5.7f1, Blender 5.1.2 (connected), .NET 10 SDK in `BuildTools/dotnet10`, WTT Unity 6 SDK |

## What the installed code offers (read from the files, not tried in game)

- `ModdedMapScreen` in Dynamic Maps has public methods to show its map inside another mod's panel:
  `TryRegisterExternalMap(ownerId, host, "Main" or "Mini")`, `UnregisterExternalMap`,
  `SetExternalMapInputEnabled`, `IsExternalMapVisible`. Registering needs an active raid, a map for that
  location, and `GameUtils.ShouldShowMapInRaid()` to be true. Dynamic Maps also has a
  `HasMapInInventory` check, so a setting there may require carrying a map.
- `MapView` has public `SelectTopLevel`, `SelectLevelByCoords` and `AddMapMarker`.
- The game's `QuestController.Quests`, `Quest.Conditions`, `Quest.Progress` and
  `Quest.CalculateConditionProgress` hold live task data.
- The game has a left-hand item system (`LeftHandController`) and ships compass and radio transmitter
  left-hand models.
- Handguns are the classes `Pistol` and `RevolverPistol`. `Revolver` alone also covers shotguns and launchers.

## Approaches

**A. Drive the arms ourselves, on top of the game's own animation (recommended).**
The PDA is attached to the left hand, and our clips move the arm bones after the game has posed them.
In one-handed mode only the left arm is ours, so the handgun, its recoil, hipfire and ADS stay the game's own.
Trade-off: blending with sprinting, leaning and reloading is our work.

**B. Use the game's left-hand item system, like the compass.**
Less animation code, but it is built around the game's own items and animator, with no two-handed pose and no
crossed-arms ADS. We would still need most of A on top.

**C. Make the PDA a full in-hand item, like the rangefinder.**
A good fit for two-handed mode, but the game treats it as the held item, so no handgun can be out with it.
That rules out one-handed mode.

## Behavior

**Two-handed.** The draw key puts the weapon away and raises the PDA in both hands. The player can walk. The scroll
wheel zooms the map or scrolls tasks.

**One-handed.** The switch key moves the PDA to the left hand and draws the handgun from the holster. Without a
handgun, the PDA stays two-handed and says why. Hipfire and ADS work normally. On ADS the left forearm crosses
under the gun arm with the screen still readable. The scroll wheel controls the PDA only while a modifier key is
held, because the game uses the wheel for movement speed.

**PDA gets out of the way** when the player reloads, clears a jam, heals, throws a grenade, opens the inventory,
climbs, or switches to a weapon that is not a handgun. It returns after short actions and closes after long ones.

**Screen**

    +----------------------+   +----------------------+
    | [MAP]  TASKS   14:32 |   |  MAP  [TASKS]  14:32 |
    |                      |   | CUSTOMS              |
    |     (live map from   |   | > Task name      1/3 |
    |      Dynamic Maps)   |   |   [x] Objective      |
    |          ^           |   |   [ ] Objective  4/7 |
    |                      |   | > Task name      0/2 |
    | Floor 1      zoom x2 |   |   [ ] Objective      |
    +----------------------+   +----------------------+

Tasks with unfinished objectives come first. The list changes when the game reports progress.
A task that names no map is listed under "Any map".

**Default keys** avoid the F row, because the author uses a 68-key AULA WIN68. `J` is free in their game bindings and their mods.

**Keys (all configurable):** draw or put away, switch one/two hands, switch tab, scroll modifier, change floor,
re-center on player.

**Look.** An original device that could belong in the game: worn olive-drab and black polymer, rubber corner bumpers,
exposed screws, scratched edges, a stubby antenna, a few chunky side buttons, a stencilled serial label and strips
of tape. The screen has a dark background, muted green-grey lines and amber highlights, readable at arm's length.

## Claude's calls, easy to change

- The PDA is always available with a key, not an inventory item. Nothing is added to the profile, so removing the
  mod can't break a save.
- Client mod only. No server part is needed for this.
- Without Dynamic Maps, the Tasks tab still works and the Map tab says what is missing.
- First person only. Other players seeing the PDA is not covered.

## Not in this release

Buying or finding the PDA, batteries, flea market or messages on the PDA, multiplayer support.

## Failure would be

The PDA blocking a shot, a reload or healing; hands stuck after using it; a visible frame rate drop; or a screen
that is unreadable while walking.

## Order of work, riskiest first

1. Technical proof: a plain box in the left hand that shows the live map while a handgun hipfires and aims.
   This tests the three unknowns: moving arm bones in this game version, Dynamic Maps drawing on a surface in the
   hand, and leaving the handgun untouched. If one fails, stop and bring back the finding.
2. Tasks tab with live data, keys and scroll.
3. PDA model and textures in Blender, using the requested blender-skills repository as guidance.
4. Arm rig and the three animations in Blender, exported through Unity 6000.5.7f1.
5. Both modes, and every "gets out of the way" case.
6. Package, install guide, and an in-game test checklist that separates tests run from tests to do by hand.

## Ronin's part

First drafts of self-contained files that a test can judge (task filtering, progress text, key settings), searches
across the game's class lists, and explaining long game logs after test raids. Claude reviews all of it, and does
the arm movement, animation and integration work.

## Testing

Task filtering, progress text, mode switching and key handling are kept separate from game code and get automated
tests. Hand poses, map drawing and shooting can only be judged in a raid.
