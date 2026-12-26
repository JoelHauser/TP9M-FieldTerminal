# Notifications and Stats tabs

**Why:** see during a raid what was achieved in it, without leaving the PDA. Asked for on 2026-12-26; the examples
there (achievements with what they are about, finished subtasks, inventory value, most valuable item, kills by type)
were a start, not a fixed list.

**Goals**
- Tab order: Map, Tasks, Notifications, Stats. Left and Right go one tab back or on.
- Notifications: newest first, each with picture, name, what it was about, and how long ago. A mark on the tab while there is something unread.
- Stats: carried value and the change since the raid started, most valuable item, kills by type, the last kills, and a few numbers.
- Only this raid. The next raid starts empty.

**Not:** pop-ups, sounds for notifications, history over raids, editing anything.

**Approaches**
1. Watch the game's own data (task objectives, achievements, victims, counters) a little every frame, and compare it with the start of the raid. Picked: nothing in the game is changed, and a game update breaks less.
2. Hook the game's notification methods. Exact moment, but many methods, and each is a risk in a raid.

**Rules**
- What was already done when the raid started is never shown. An objective is shown once, even if it is undone and done again.
- Values are the game's handbook prices. Attachments, plates and loaded ammunition count with the item they are in.
- Kills: scavs, sniper scavs, PMCs, bosses, boss guards, raiders, rogues, cultists, others. Scavs, PMCs and bosses are always listed.
- Items are counted in small steps, so the game does not stutter.

**Added the same day**
- Stats: the player's 3D character from the character menu on the left, and on the right as many numbers as are useful (combat, body, looting, raid, last kills), scrolled with Up, Down or the wheel.
- The character is a copy of the menu's own display with its camera and lights. If it cannot be shown, the numbers still are.
- Dynamic Maps is used by name through its public functions for other mods. After an update of it, a part that no longer fits is switched off alone and named in the log.
