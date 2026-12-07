# Project status — read this first

This note is from Aisha's Claude to whoever works on this repo next, especially Mariam's Claude. It says exactly where the project stands.

- Last updated: 2026-12-04
- Branch: `forest-level1-merge` (based on Mariam's `level-2`)
- Last commit when written: `9a050e4`

## Team
- **Aisha** made Level 1 ("The Guardians' Glade"), the rest areas between levels and the shared UI.
- **Mariam** made the MainMenu and Level 2 ("The Lake of Stones").
- **Level 3** is planned together and is not made yet.

Mariam can push to `forest-level1-merge` directly. Please update this file when something important changes.

## Engine
Unity 6000.3.10f1, URP 17.3, Input System. UI is uGUI with the legacy `Text` component, built at runtime from code.

## Game flow (all of it works and was play-tested)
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
2. **Testing**: Aisha played the whole game from start to end on 2026-12-04 and everything works.
3. **Merge into `level-2`** through a Pull Request, once both of you agree.

## Team character (third-person look) — added by Mariam's Claude, 2026-12-04
- The character model (`Assets/Characters/MechanicGirl/`, brought back from the `level-2` branch) is shown on **every** first-person player in the game, with a third-person camera.
- It is done **without editing any scene or anyone's player script**: `Assets/IslandUI/Scripts/Character/CharacterSkin.cs` adds itself at runtime (on every scene load) to any `ForestEscape.FirstPersonController` (Aisha) or global `FirstPersonController` (Mariam, Level 2).
  - Movement, hearts, interaction (E), lantern, wake-up, rests, Level2Bridge: all unchanged. The camera is pulled behind the character **only while it renders** (URP `beginCameraRendering`) and put back at the eyes right after, so all gameplay code still sees a first-person camera.
  - The model's own scripts/rigidbody/colliders are stripped; only its Animator is driven (Speed, IsMoving, IsGrounded, Jump, Land...).
- **On/off + tuning**: `Assets/IslandUI/Resources/CharacterSkinSettings.asset` (Use Character, camera distance, shoulder, height). Untick *Use Character* for plain first-person.
- If you add Level 3 with either FirstPersonController, it gets the character automatically.
- Note: the MechanicGirl model is a paid IdaFaber asset — the team should confirm it was purchased.

## Level 3 = the cave (Mariam Moataz) — being integrated by Mariam's Claude, 2026-12-04
- Cave files came from branch `Origin-CaveLevel` (a separate project) with `git checkout origin/Origin-CaveLevel -- <cave paths>`.
- **Tools > Island UI > Set Up Level 3 (Cave)** (`Assets/IslandUI/Editor/Level3Setup.cs`) does the rest:
  - moves her files into `Assets/Cave/`; `CaveScene` → **`Assets/Cave/Level3.unity`**, `gradProject` (card puzzle) → `Assets/Cave/Level3_Puzzle.unity`;
  - replaces her capsule player with Mariam's `FirstPersonController` + `LevelHUD` (so CharacterSkin, E, pause work);
  - the puzzle box gets `CavePuzzleStation` (press E); `CaveLevelManager` loads `Level3_Puzzle` **additively** over the cave;
  - winning the card puzzle → `SaveSystem.SetKey(3)`, `SaveSystem.SetLevelReached(4)`, then the "Key of the Cave Found!" panel;
  - Build Settings: `Level3` right after `ForestRest2`, then `Level3_Puzzle`.
- **For Aisha's Claude**: Level 3 currently uses Mariam's own HUD (no hearts / KEYS / level bar). `Level2Bridge` only runs for scene `Level2`. If you want the shared HUD in Level 3, a similar bridge for `Level3` (hook `CaveLevelManager` / `MemoryGameManager.OnGameWin/OnGameLose`) is the way.
- After Level 3: the ending (planned: the lake drains and a vault with the treasure appears under it).

## Known quirks
- **Water package popup**: the "Easy Setup Stylized Water — Upgrade to Pro" window appears after every script reload. Just close it.
- **Pink mountains**: close Unity, delete `Library/ShaderCache` and `Library/ShaderCache.db`, then reopen.
- **Lighting warning**: "Lighting data asset is incompatible" in Level 2 is harmless.

## Level 2 → Level 3 through the sealed cave (added by Mariam's Claude, 2026-12-04)
**Mariam's decision:** after the Key of the Lake the player does NOT go back to camp — she goes straight to the cave.
- The cave mouth is placed in `Level2` with **Tools > Island UI > Add Cave Entrance (Level 2)** (`Assets/IslandUI/Editor/CaveEntranceSetup.cs`).
- `Assets/IslandUI/Scripts/Level2/CaveEntrance.cs` (an `Interactable`): locked until the lake gem/key is taken
  (it checks the `GemPickup` is inactive, so the F9 shortcut works too). Then E opens the teammate's 8-Puzzle.
- `Assets/IslandUI/Scripts/Puzzles/EightPuzzle/EightPuzzleBoard.cs` = the teammate's logic, copied unchanged;
  `CaveRockPuzzle.cs` = the tablet UI (blocks `FirstPersonController`, disables `LevelHUD` while open so Esc closes the tablet).
- Solved → ground shake, the rock slides aside, light inside, toast "A passage has opened in the rocks...", walking in fades to `Level3`.
- **Small edit in `Level2Bridge.cs`** (`CloseComplete` + `SetStage(5)`): if a `CaveEntrance` is in the scene, Continue points
  the quest card and compass to "Sealed Cave" instead of making the Forest Path exit. With no cave in the scene it behaves as before.
- So `ForestRest2` is no longer on the main route (Level2 → Level3). It is still in Build Settings; the team can decide to keep or drop it.

## Changes on 2026-12-05 (Mariam's Claude)
- **Footsteps everywhere = Mariam's clips.** `Assets/IslandUI/Scripts/Character/IslandFootsteps.cs` plays
  `Assets/Audio/Edited/Footstep_Grass_*` on terrain and `Footstep_Stone_*` elsewhere (clips are set in
  `Resources/CharacterSkinSettings.asset`). One-line edit in `ForestEscape/Player/FirstPersonController.cs`
  (`HandleBobAndSteps`): it calls `IslandFootsteps.Play(...)` first and only falls back to the synth "step".
- **Level2Bridge:** the "STONE ORDER" strip is no longer built (it showed the puzzle answer). Objective text now says
  the order is hidden in the note. `BuildOrderStrip()` is still in the file, just not called.
- **MainMenu → Level1** loads through `SceneFader.Load(...)` (black "Loading..." screen) to hide the first heavy frames.
- **CharacterSkin:** the model's Animator uses unscaled time, so she doesn't T-pose while an intro pauses time.
- **Level3 end:** win the card puzzle → `CaveKey` rises from the box → take it (saves key 3) → `CaveExit` at the west end
  of the tunnel: rock slides away, daylight. Walking into it loads `CaveExit.nextScene` (empty for now = level-complete
  panel). When the ending scene exists, put its name in **Cave Exit (daylight) > Next Scene**.
  Built with **Tools > Island UI > Add Cave Key + Exit (Level 3)**.
- Water asset: its auto "Upgrade to Pro" popup is switched off (`WaterProUpgradeWindow.cs`), it stole focus on every Play.
- **IslandOutside** (`Assets/Scenes/IslandOutside.unity`, built by **Tools > Island UI > Build Island Outside**):
  a copy of the main-menu island where the player comes OUT of the cave after Level 3 (Level3's Cave Exit loads it).
  It is in Build Settings right after Level3_Puzzle. This is where the ending / temple will be built next.
- Level 2 cave entrance: the flat black "Cave Darkness" quad is gone; the mouth now has a real rock tunnel (dark inside rock).
- **Compass in Mariam's levels:** `IslandCompass` (Assets/IslandUI/Scripts/Level3) = same look as Aisha's compass
  (UIKit/UIRes sprites). `IslandCompass.Show(target, "Name")`. Level3: box → key → "Way Out". IslandOutside: `CompassTarget`.
- **Temple (2026-12-06):** "Ancient Temple" in IslandOutside, built from the *Cartoon Temple Building Kit* pieces by
  **Tools > Island UI > Place Temple (Island Outside)** (floor, steps, walls, gate at +Z, pillars, altar + glow, ruins/plants).
  It has a `CompassTarget` so the compass leads there from the cave; arriving shows a toast. Next: the ending at the altar.

## Ending at the temple (Mariam, IslandOutside)
- Scripts in `Assets/IslandUI/Scripts/Ending/` (global namespace):
  - `TempleAltar` (Interactable on "Altar (press E)", a trigger box over the 3 altar blocks): needs `SaveSystem.KeyCount >= 3`
    (in the Editor `editorAllowMissingKeys` lets you test without keys). The 3 keys fly into the keyholes -> rumble -> chest rises.
  - `TreasureChest` (Interactable): hidden until `Rise()`; E opens the lid, gold light + sparkles, then `EndingScreen.Play()`.
  - `EndingScreen` (on "Temple Ending"): builds its own canvas: flash -> "Congratulations!" -> credits -> Main Menu / Quit.
    Team names are the `credits` array (names only, no roles). Sets `SaveSystem.SetLevelReached(5)`.
- Editor: `Tools > Island UI > Add Temple Ending (Island Outside)` (rebuild resets the credits to the defaults in EndingScreen.cs: names only — Mariam Shaban, Aisha, Ann, Mariam Moataz),
  `Tools > Island UI > Test Ending (start at the temple)` (Play standing at the chest spot, facing the altar).
- `Place Temple` now sits the floor just above the highest ground under it, adds a "Temple Foundation" block,
  clears terrain grass under the floor and puts ruins/plants back on the ground.
  NOTE: re-running Place Temple deletes the whole temple incl. the ending -> run Add Temple Ending again afterwards.

## One pause menu everywhere (2026-12-07)
- Mariam's scenes (Level2, Level3, IslandOutside) now show the SAME pause menu as Level 1: `IslandPauseMenu`
  (Assets/IslandUI/Scripts/Level) is a copy of `GameUI.BuildPause/BuildSettings/BuildControls` using UIKit/UIRes,
  created at runtime by `LevelHUD.Pause()` (Esc or Level2Bridge's pause icon). LevelHUD's old `pausePanel` is no longer shown.
- Buttons: Resume, Settings (SettingsData, same as Level 1), Controls, Restart Level (reloads the active scene),
  Main Menu, Quit Game. Esc inside Settings/Controls goes back first.
- Objective line: `IslandPauseMenu.Objective` (Level2Bridge.Objective sets it); otherwise "Follow the compass to the X"
  from `IslandCompass.CurrentTarget`.
- If Level 1's pause changes, copy the change into IslandPauseMenu too.

## Intro cutscene (2026-12-07)
- Story: grandfather's journal (island, temple, 3 keys: forest/lake/cave) -> flying over the ocean -> storm -> plane crash
  -> Level 1 wake-up. `IntroCutscene` (Assets/IslandUI/Scripts/Intro) plays ON the MainMenu island when Start is pressed
  (`MainMenu.playIntro`, then it loads `gameSceneName`). No extra scene. Esc skips.
- Sounds: Assets/IslandUI/Resources/Intro/Intro_*.mp3/wav (loaded by name; missing ones are skipped,
  a code-made engine drone replaces Intro_PlaneEngine). Flight path + ocean are computed from the terrain at runtime.
- IslandOutside sound: `IslandAmbience` (started by TempleAltar.Awake): birds + wind + calm music (Resources/Outside),
  crossfading to the mysterious Intro_Music within ~70 m of the temple; fades out when the ending screen starts.
- TempleAltar.Awake also adds an invisible "Altar Blocker" collider (3.2 m tall) so the player can't climb the altar.
