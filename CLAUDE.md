# Project status — read this first

This note is from Aisha's Claude to whoever works on this repo next, especially Mariam's Claude. It says exactly where the project stands.

- Last updated: 2026-12-04
- Branch: `forest-level1-merge` (based on Mariam's `level-2`)
- Last commit when written: `9a050e4`

## Team
- **Aisha** made Level 1 ("The Guardians' Glade"), the rest areas between levels and the shared UI.
- **Mariam** made the MainMenu and Level 2 ("The Lake of Stones").
- **Level 3** is planned together and is not made yet.

Don't push to `forest-level1-merge` without telling Aisha. Use a new branch or a Pull Request instead.

## Engine
Unity 6000.3.10f1, URP 17.3, Input System. UI is uGUI with the legacy `Text` component, built at runtime from code.

## Game flow (all of it works)
1. `MainMenu` (Mariam's)
2. `Level1`
3. `ForestTrail`: walk, night rest, then a riddle that opens the gate
4. `Level2` (Mariam's)
5. `ForestRest2`: night rest, then the gate to Level 3
6. `Level3`: **not made yet**

The build order is set in `ProjectSettings/EditorBuildSettings.asset`.

## Where things are
- **Aisha's code**: `Assets/ForestEscape/`, which holds `Scripts/`, `Editor/`, `Resources/` and `Scenes/` (Level1, ForestTrail, ForestRest2).
- **Mariam's files**: `Assets/Scenes/` and `Assets/IslandUI/`. **They were not edited.**
- **How Level 2 gets the shared HUD**: `Assets/ForestEscape/Scripts/Level2/Level2Bridge.cs` adds it at runtime whenever the scene named `Level2` loads. It does the following:
  - Hides Mariam's Tries counter, lose panel and complete panel.
  - Sets `LevelHUD.completeDelay` very high, so her complete panel never blocks the player.
  - Redraws her prompt and toasts in the game's style.

## Shared UI (whole game)
- 3 hearts, the quest card, a compass with distance, and a pause button.
- A key counter that shows `KEYS x / 3`.
- A level bar at the top: 3 boxes that show a lock, the current level, or a tick, and a treasure that opens when all 3 keys are found.
- A red "Level Failed" card:
  - **Retry** restarts only the current level.
  - **Main Menu** goes back to the main menu.
- Progress is saved by `Scripts/Core/SaveSystem.cs` (keys and `LevelReached`).

## Level 2 (changed only through the bridge)
- **The key**: the lake gem shows as the same golden key as Level 1 ("Key of the Lake").
- **Stone order strip**: a "STONE ORDER" strip at the top shows PURPLE > BLUE > RED. It is read from the `<color>` tags in the Explorer's Note, so if the note changes, the strip follows.
- **Losing hearts**: a wrong stone or falling into the water costs one heart.
- **Finishing the level**:
  1. Taking the key shows the "LEVEL 2 COMPLETED" card, in the same design as Level 1's.
  2. **Continue** lets the player walk again.
  3. The compass leads to a glowing "Forest Path" at the place where she entered Level 2.
  4. Walking into it loads `ForestRest2`.
- **Test shortcut (editor only)**: press **F9** in Level 2 to act as if the key was taken.

## Rest areas (ForestTrail, ForestRest2)
- **Building them**: they are built from menu items, so rebuild them instead of editing them by hand:
  - Forest Escape > Build Forest Trail
  - Forest Escape > Build Forest Rest 2
  - The code is in `Editor/TrailBuilder.cs`. Each scene has its own terrain asset.
- **Scripts**:
  - `Gameplay/RestSequence.cs`: the story.
  - `Gameplay/DayNight.cs`: the lighting.
  - `UI/GameUI.Dialogue.cs`: inner thoughts, choice buttons, the supplies card and the timers.
- **The story, in order**:
  1. A "Night falls in 10s" countdown.
  2. 8 seconds of dusk, with a "Getting dark..." countdown.
  3. The camp supplies card.
  4. Choices: light the lantern (F), check the map (M), walk to the camp spot, pitch the tent, light the fire, sleep.
  5. "The night passes..." appears, the hearts refill, and morning comes.
- **ForestTrail**: after the rest, the Riddle Stone (press E) opens the Lake Gate. The answer is "A lake".
- **ForestRest2**: at dawn the Level 3 gate opens only if a scene named `Level3` is in Build Settings. Otherwise the game shows a "coming soon" toast.

## Next steps
1. **Make Level 3.**
   - Name the scene exactly `Level3` and put it in Build Settings after `ForestRest2`.
   - When its key is taken, call `SaveSystem.SetKey(3)` and `SaveSystem.SetLevelReached(4)`.
2. **Test the whole game from start to end.** These parts were not tested in real play:
   - Solving Level 2's stone puzzle by hand and walking to the key.
   - Level 1's Fail card.
   - Level 1's Continue button, which leads to the trail.
3. **Merge into `level-2`** through a Pull Request, once both of you agree.

## Known quirks
- **Water package popup**: the "Easy Setup Stylized Water — Upgrade to Pro" window appears after every script reload. Just close it.
- **Pink mountains**: close Unity, delete `Library/ShaderCache` and `Library/ShaderCache.db`, then reopen.
- **Lighting warning**: "Lighting data asset is incompatible" in Level 2 is harmless.
