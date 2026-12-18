# Arrow Escape: tap-to-escape arrow puzzle

Tap an arrow and it slides out along its head direction, with the body following like a snake. If another arrow sits anywhere on its path, it bumps into it and you lose a life. Clear the board to win.

## Quick start
1. **Tools ▸ Arrow Escape ▸ Set Up Demo Scene** creates `Assets/Levels/Level_01.asset` (a generated level that can be solved) and an `Arrow Board` object with `GridBoard` and `ArrowGameController`. It also sets up the main camera.
2. Press **Play**. When the level list runs out, new solvable levels are generated at random.
3. The controller draws no UI. Add your own Canvas and wire the scripts in `UI/` (see below).

## Layout
| Folder | What |
|---|---|
| `Core/ArrowGrid.cs` | **Base grid.** Tracks which arrow is in each cell, each arrow's head and direction, the cells on its ray, and blockers, including the snake rule for its own body. |
| `Core/ArrowData.cs`, `ArrowLevel.cs` | An arrow is a list of cells from tail to head. Its direction is `head - previous cell`. A level is a ScriptableObject. |
| `Core/ArrowRules.cs` | Placement rules A to D (plus the diagonal crossing rule), kept in one place. |
| `Core/ArrowEscapeSettings.cs` | Project-wide defaults (`Assets/Resources/ArrowEscapeSettings.asset`, opened from **Tools ▸ Arrow Escape ▸ Settings**). |
| `Core/ArrowPlacer.cs` | **Arrow placer.** Builds an arrow point by point (`Begin` / `TryAdd` / `TryExtendTowards` / `RemoveLast` / `Commit`). Dropping a point back on the previous cell backtracks. |
| `Core/GridScanner.cs` | **Solvability scanner.** Builds a dependency graph and runs a topological sort. It reports the solution order, the arrows that are free right now, stuck arrows, deadlock cycles (head-on pairs are flagged), and arrows blocked by their own body. |
| `Core/LevelGenerator.cs` | Random levels drawn with the placer. An arrow is kept only if the scanner still says the board can be solved. |
| `Rendering/ArrowSpline.cs` | Slices a path by arc length and rounds corners with quadratic Bezier curves. Catmull-Rom is offered as another style. |
| `Gameplay/` | `GridBoard` (mapping between cells and the world, plus the board view), `ArrowView` (LineRenderer body and head mesh, escape and bump animations), `ArrowGameController` (input, lives, hint, win/lose; exposes events and has no UI). |
| `UI/` | `ArrowGameHUD`, `LivesDisplay`, `ResultPanel`: optional scripts that connect your own UI to the controller. |
| `Editor/` | Scene-view level editor (`GridBoardEditor`) and menu items. |

## Wiring your UI
The controller sends **C# events** (`LevelStarted`, `LivesChanged`, `ArrowsChanged`, `ArrowEscaped`, `ArrowBlocked`, `Won`, `Lost`, `WarningChanged`). It also has matching **UnityEvents** (`onWon`, `onLivesChanged`, ...) that you can wire in the Inspector, for example to play sounds or VFX. These public methods can go straight onto a Button's OnClick: `Hint()`, `Restart()`, `NextLevel()`, `PreviousLevel()`, `LoadLevel(int)`.

| Script | Put it on | Wire |
|---|---|---|
| `ArrowGameHUD` | anything in your Canvas | TMP texts for level, arrows and lives (the text you type is the template: `Level {0}`, `{0}/{1}`; with no placeholder it shows just the number), the warning text, a progress `Image` (Filled), and the Hint, Restart and Skip buttons. Every field is optional. |
| `ReversalsDisplay` | your reversals container | one `Image` per reversal, plus full and empty sprites (or tint/hide). Icons beyond the board's `Max Reversals` are hidden. |
| `TutorialPanel` | any always-active object (e.g. the Canvas) | `Panel` = your tutorial panel's root, with an optional `Canvas Group` for fading. The panel shows when the scene starts and closes on a left-click or tap, after `Min Show Time`. While it's open the game is paused (`Pause Time` stops the timer and the spawner) and arrow taps and the reverse key are ignored, so the closing click never hits an arrow. Other options: `Show Only Once` (remembered per scene), `Close Sound`, and the `onShown` / `onClosed` events. |
| `DebugButtons` | any object | `Win Button`, `Lose Button`, and optionally `Time Out Button`. Each ends the level at once with the same panel, sounds and events as a real win, loss or time-out. With `Editor And Dev Builds Only`, the buttons hide in release builds. The controller methods are `ForceWin()`, `ForceLose()` and `ForceTimeOut()`. |
| `LivesDisplay` | your lives container | one `Image` per life, plus full and empty sprites (or tint/hide). A lost life gets a small punch animation. |
| `ResultPanel` | an **always-active** parent, such as the Canvas | A **Victory** panel (Continue, Retry, Quit), a **Failure** panel (Skip, Retry, Quit) and an optional **Time Out** panel (Skip, Retry, Quit). Each panel has a `Root` (a child to show or hide) and an optional `CanvasGroup` for fading. Quit loads `Quit Scene Name` if set; otherwise it raises `On Quit`, and with no listeners it closes the app (or stops Play mode). The script never touches your texts. |

**Continue / Skip:** these play the next entry in the controller's `Levels` list. When the list runs out, they load the next level scene (`Load Next Scene When List Ends`). That's `Next Scene Name` if you set it. Otherwise it's the current scene's name with its number + 1 ("Level 1" → "Level 2"), or, for a name without a number, the next scene in the Scene List. After the last level scene, `After Last Level Scene` (e.g. "Main Menu") loads; if that's empty, play continues with generated levels. **Every scene you want to load must be in Build Profiles > Scene List**, or the Console shows a warning and a generated level plays instead. The HUD's level number comes from the scene name ("Level 3" → 3), or from `First Level Number` if you set it.

**Which level plays:** with `Start From Board Level` on (the default), Play starts with the level assigned to the `GridBoard`. If that asset is in the controller's `Levels` list, Continue and Skip carry on from there. If it isn't, it's added to the end of the list first.

**Timer:** tick `Use Timer` on the controller to give each level `Time Limit` seconds, counted from when it loads. Each wrong tap also takes `Mistake Penalty` seconds off (15 by default). At 0 the level is lost (`Lost`/`onLost`, with `TimedOut` true), and the `ResultPanel` shows its **Time Out** panel, or the Failure panel if Time Out has no root. Clearing the board stops the timer. To show the timer, add `TimerDisplay` to a TextMeshPro object; it writes M:SS itself and hides when the timer is off. `TimePenalty`/`onTimePenalty` fire on each penalty if you want feedback.

**Pan:** add `CameraPan` to the camera and hold the right mouse button to drag the view around. Set `Bounds Object` to your background plane, quad or sprite: its Renderer bounds (or Collider bounds, if it has no renderer) form the area the camera can never show past. `Edge Padding` shrinks that area. If the view is bigger than the area on one axis, it stays centred on that axis. This uses a custom clamp rather than a Cinemachine 2D Confiner, because the controller and `CameraZoom` set the camera directly and a Cinemachine Brain would overwrite them. With `CameraZoom` on the same camera, zooming stays inside the same bounds, and scrolling all the way out still returns to the fitted view.

**Zoom:** add `CameraZoom` to the camera. The scroll wheel zooms in toward the cursor, up to `Max Zoom` (2x). Scrolling out eases the camera back to its home view, which it reaches exactly at 1x. Home is the camera as the controller fitted it when the level loaded. `Smooth Time` sets how soft the movement feels.

**Hint** flips one free arrow to its inverted colour and back (`hintPulses`, default 3, each lasting `hintPulseDuration`). **Outline:** tick `Outline` on the `GridBoard` and set its colour and width. It applies the next time a level loads.

All three find the controller automatically if you leave the field empty. A tap that lands on UI doesn't reach the board, because `blockTapsOverUI` raycasts through the EventSystem. The camera keeps room for your bars at the top and bottom through `topScreenMargin` and `bottomScreenMargin`.

## Diagonals (45-degree steps)
Each level asset has an **Allow Diagonals** checkbox. When it's off, the level uses the original 4-direction rules, so existing levels behave exactly as before. When it's on:
- Arrows can step, turn and point in 8 directions. Each turn can be at most 90°. Sharper 135° hairpins are rejected because they make it hard to tell whether an arrow can get out. The level inspector warns about any existing arrows that break this rule and offers **Remove Invalid Arrows**.
- **Crossing rule:** a diagonal step can't cut through another diagonal step, whether it belongs to another arrow or to the same arrow. This applies when placing arrows and when they move. If two separate arrows sit on either side of a diagonal step but aren't joined diagonally, the line passes through the gap between them.
- The solver works the same way. A blocker is now either a cell or a diagonal segment. Removing an arrow only ever frees space, so the scan stays exact.
- **Editor:** when you drag diagonally, a cell only registers once the cursor is near its centre. This stops the point where 4 cells meet from adding a stray sideways step. Clicking cells one at a time is unaffected.
- **Animation:** the slide is measured in grid steps, so the body doesn't stretch around 45° bends.
- **Turning a level's checkbox off** asks before removing any arrows that use diagonal steps.

The project settings hold:
- the default for new level assets (`newLevelsAllowDiagonals`)
- whether random levels generated at runtime use diagonals (`generatedLevelsAllowDiagonals`)
- how strongly the generator favours diagonals (`generatedDiagonalChance`)

The editor's **Generate Solvable** button follows the level's own checkbox.

## Reversing arrows (in play)
Press **E** with the cursor over an arrow to flip it end to end. Its tip moves to its old tail cell and points the way the body leads out of that cell. The key is `Reverse Key` on the controller, and `Allow Reversing` turns the feature off.
- **Limit:** `Max Reversals` on the **GridBoard** (default 3, 0 = never). The count resets each time a level loads. Once none are left, E does nothing.
- **Refused reversals:** if the reversal would leave the board impossible to clear, it doesn't happen. The arrow stays where it is and flips to its inverted colour 3 times (`Reverse Warning Pulses` / `Reverse Warning Pulse Duration`). A refused reversal costs no life, no time and no reversal.
- **Sounds:** `Reverse Sound` plays on a reversal, and `Reverse Warning Sound` plays on a refusal. Either can be left empty for silence.
- **Showing the count as icons:** add `ReversalsDisplay`, which works like `LivesDisplay`. It takes one `Image` per reversal, plus a full sprite and an empty sprite (or tint/hide). A used reversal switches to empty with a small punch.
- **Showing the count as text:** `ArrowGameHUD` has a `Reversals Text`. Type `{0}` for the reversals left and `{1}` for the max, e.g. `Reverse: {0}/{1}`.
- **Hooks:** the C# events `ArrowReversed(id)`, `ReverseRefused(id)` and `ReversalsChanged(left, max)`, plus the UnityEvents `onArrowReversed`, `onReverseRefused` and `onReversalsChanged`. A UI button can call `ReverseArrow(id)` or `ReverseArrowAt(cell)`.

## Spawning arrows (in play)
Add `ArrowSpawner` to any GameObject in a scene that should have it (e.g. Level 5). Every `Interval` seconds (default 8) it adds one random arrow to the board.
- **Valid arrows only:** each arrow is drawn with the same placer as the level tools, so it fits in empty cells and follows every placement rule (neighbours, no overlap, no self-crossing, turn limits, diagonals only if the level allows them). Its length is random between `Min Length` and `Max Length` (2–8), and shorter when space is tight. It's only placed if the board can still be cleared afterwards.
- **On hold:** if nothing fits, the spawn waits and rechecks every `Retry Interval` until something fits; the next countdown starts only after it spawns. It also waits while an arrow is flying out.
- **Winning:** nothing spawns once the board is empty, so clearing every arrow (spawned ones included) still wins. The HUD's arrow count grows with each spawn.
- **Look and sound:** new arrows take a palette colour and fade in over `Fade In Duration`. The spawner's `Spawn Sound` plays at the new arrow's tip on each spawn.
- **Hooks:** `onSpawned` / `onSpawnHeld` on the spawner, `ArrowSpawned(id)` / `onArrowSpawned` on the controller. `TimeUntilSpawn` and `OnHold` are there for a countdown display.

## Colours
Arrows store a `colorSlot`, which is an index into the GridBoard's `Palette` (slot 0 is the first colour), so an arrow keeps its colour when others are added or removed. In the GridBoard inspector, **Paint Colour** picks the slot for new arrows. Press **C** over an arrow in the Scene view to apply it. Arrows with slot -1 use their old automatic colour. Generated levels pick a random slot for each arrow.

## Level editor (select the GridBoard, then click **Place Arrows**)
- **Drag** from an empty cell to draw. Release to commit. The first cell is the tail and the last cell is the tip.
- **Click cells one at a time.** Click the tip again, or press Enter, to commit.
- **Drag or click back** onto the previous cell to remove the tip. **Right-click** or **Backspace** does the same.
- **Right-click an arrow** while not drawing to delete it. **R** over an arrow reverses it. **Esc** cancels the arrow you're drawing.
- The hovered cell turns green or red and shows which rule it breaks.
- **Scan Level** (or Auto-scan) outlines stuck arrows in red and deadlock cycles in magenta.
- **Generate Solvable** fills the level with random arrows.
- Every edit supports Undo.

## Why the scanner is exact
Removing an arrow only frees cells, so an arrow that can escape now can still escape after any other move. That means the board can be solved exactly when the graph of which arrow waits on which has no cycles and no arrow blocks itself. No search is needed.
