# TP-9M Field Terminal (PDA) Implementation Plan

> Worked task by task in one session (superpowers:executing-plans). Steps use checkboxes.

**Goal:** An in-raid handheld PDA with the Dynamic Maps map and current-map tasks, usable two-handed or one-handed with a handgun.

**Architecture:** One BepInEx 6 client plugin. `FieldTerminal.Core` holds rules with no game types and is unit tested.
The plugin reads the game, poses the arms after the game's own animation, and hosts Dynamic Maps' map on the PDA screen.

**Tech Stack:** C# / .NET 10, BepInEx 6 IL2CPP, HarmonyX, Unity 6000.5.7f1, Blender 5.1, Dynamic Maps 1.4.0.

**Spec:** `docs/superpowers/specs/2026-12-26-field-terminal-design.md`

## Global Constraints

- One-handed mode only with `Pistol` or `RevolverPistol`.
- Client mod only; nothing is added to the player profile.
- First person, main player only.
- Works without Dynamic Maps: Tasks tab works, Map tab says what is missing.
- Never block firing, reloading, healing, grenades, inventory or climbing.
- Bundles must be built with Unity 6000.5.7f1 exactly.
- Original device design. Reference images are loose references only.
- Blender work follows `arjun988/blender-skills` (commit 7b6c2b1): blender-director, hard-surface, uv-workflow,
  materials, texture-workflow, rigging, animation, unity-export, qa-review.

## Review Focus

1. Player dies or extracts with the PDA out: everything is removed, no errors on the next raid.
2. Dynamic Maps has "require map in inventory" on and the player has no map: Map tab says so.
3. Handgun is dropped or runs dry in one-handed mode: PDA goes two-handed or away, hands never stick.
4. Factory day/night and Ground Zero low/high count as the same map for tasks.
5. Tasks with very long names or many objectives stay readable and scroll.

---

### Task 1: Rules library

**Files:** `src/FieldTerminal.Core/{TaskModels,TaskListBuilder,PdaStateMachine}.cs`, `tests/FieldTerminal.Core.Tests/Program.cs`

**Produces:** `TaskListBuilder.Build(IEnumerable<PdaTask>, string) -> IReadOnlyList<PdaTask>`,
`TaskListBuilder.ProgressText(TaskObjective) -> string`, `PdaStateMachine` with `Mode`, `Visible`, `Message`,
`ToggleDraw(PlayerContext)`, `ToggleHands(PlayerContext)`, `Tick(PlayerContext, float)`, `Reset()`.

- [x] Write the tests, see them fail to build, have Ronin draft the two logic files, review, see them pass.

### Task 2: Technical proof (go / no-go)

**Files:** `src/FieldTerminal/{Plugin,ArmPoser,ProofController,DynamicMapsBridge}.cs`

- [ ] Plain box held in the left hand with the live Dynamic Maps map on it, handgun untouched.
- [ ] Three selectable moments for posing the arm, cycled with a key, because the game solves its arm IK in a batch
      and the files alone do not show which moment wins. The log records which ones fire.
- [x] Builds with no errors.
- [ ] Loads with no errors in the log.
- [ ] **In raid:** box follows the hand, map draws and moves, handgun hipfires and aims, no visible fps drop.
- [ ] If any of these fails with every option, stop and report back.

### Task 3: Tasks tab, keys and scroll

- [ ] `GameTaskReader` turns `Player.QuestController.Quests` into `PdaTask`, using `CalculateConditionProgress`.
- [ ] Screen with MAP and TASKS tabs, clock, floor and zoom; refresh on change, at most twice a second.
- [ ] Config entries for every key; scroll needs the modifier in one-handed mode.

### Task 4: PDA model

- [ ] Production brief, blockout, detail, UVs, 2K textures, game mesh under 15k triangles, screen as its own mesh.
- [ ] Source `.blend`, scripts, FBX and textures in `Art/`. Renders reviewed.

### Task 5: Arm animations

- [ ] Arm rig with the game's bone names and proportions measured from the proof build.
- [ ] Clips: draw two-handed, two-handed idle, switch to one hand, one-handed idle, crossed-arms ADS, put away.
- [ ] Exported and played through the pose moment chosen in Task 2.

### Task 6: Both modes and getting out of the way

- [ ] `PdaStateMachine` drives weapon changes, clips and visibility. Covers every case in the spec and Review Focus 1 to 3.

### Task 7: Package and document

- [ ] Installable zip, README with build and install steps, in-game checklist marking tests run and tests still to do.
