# Bounce To The Rescue - Required Assets

Everything in the prototype uses generated placeholder art (`Assets/ImportedAssets/0GameAssets/BounceToRescue/Placeholder/`, made by
Tools > Bounce To Rescue > Generate Placeholder Art). Swap the sprites in place (same file name) or re-point the fields that
`Tools > Bounce To Rescue > Build Scene` assigns. Gameplay numbers (levels, pads, targets) live in
`Assets/ScriptableObjects/BounceToRescue/Level1-10.asset` (from the GDD, game units of a 1280x720 course, y down).

| Placeholder | Used for | Final asset needed |
|---|---|---|
| `bg_park.png` (2240x1280) | course + story background; the 1280x720 course sits in the middle, edges extend for wide screens | park / toy-park background, ground line at y=676 of the 720 course |
| `story_1-3.png` | opening storyboard pictures | 3 illustrations (broken machines; friends waiting + cable; how to launch) |
| `char_bear/puppy/duck/kitten/rabbit/fox/hedgehog/explorer.png` (256, face radius 56) | rescued friends (levels 1-10), story, banners | 8 character sprites (bear and puppy also appear together on level 10) |
| `ui_rounded.png` (9-slice 40) | pads, blocks, barriers, panels, cages, machines | pad / block / barrier art (purple, orange, blue pads; stone block; barrier) |
| `ui_circle.png` | ball, targets (green release button), HUD round buttons | ball sprite, target button (idle / done), round HUD button |
| `ui_triangle.png` | slingshot fork, stage arrows, flag | slingshot, flag |
| `ui_pause.png` | pause button icon | pause icon |
| `ui_cloud.png` | background clouds | clouds |
| Rescue machines (drawn from rounded boxes by `MechanismView`) | lift, bridge, canal, basket, gate, train, main gate | one animated machine per mechanism |

Sound: nothing is assigned. See `AudioXL/Bounce To The Rescue - Audio Script.md` (35 voice lines, 1 music loop, 14 SFX).

## Editor tools
- `Build Scene`: rebuilds MainCanvas, Scripts, story data and the 10 level assets.
- `Solve Hint Shots`: brute-forces every level with the C# physics port, proves it is winnable and writes the demo-hand shots into the builder.
- `Run Walkthrough` (play mode): plays all 10 levels through the real flow; result in the console.
- `Simulator UI Sweep`: Device Simulator layout check on 10 phones/tablets; PNGs in `Temp/SimulatorCaptures`.

## Round 2 notes
- **Clouds:** not baked into the background any more. A separate `Clouds` layer (`CloudDrift`) drifts two soft white clouds (`0GameAssets/BounceToRescue/Clouds/cloud_a.png`, `cloud_b.png`) at their real aspect, every other one mirrored; final cloud art can replace those sprites in the builder.
- **Confetti:** AssetKits Particle Image `ConfettiFullscreen` prefab (`Confetti.png`); no custom confetti art needed.
- **No floor:** the ball falls off the bottom of the screen on a miss, so no ground-bounce art or SFX is needed.
- **Lives:** 3 per level on levels 1-4, 5 from level 5.

## Round 3: final game art (BounceGameAssets)
All course art now comes from `Assets/ImportedAssets/BounceGameAssets/` only. The scene builder writes copies cropped to the visible pixels into `0GameAssets/BounceToRescue/Trimmed/`, re-cropped when a source PNG changes.
- BG.png: arena + story background
- Ball.png: ball, trail, tutorial ghost
- Slingshot.png + Tower Bottom/Tower top: launcher tower; cage tower; lift-pad pole
- Bounce pad.png: purple pads. Bounce pad 2.png: orange/blue pads (trampoline)
- Steel Beam.png (sliced, ends kept): slanted panels, long blocks, moving barriers, cage bars
- Wooden box.png (sliced, frame kept): chunky blocks
- Target red / Target green: targets before / after the hit (locked = red at half alpha)
- bear baby, Deer, Otter baby, Goat baby, Fox baby: the animals stuck in the cage (one per level, bear + deer on the last level)
- Story pictures: `0GameAssets/BounceToRescue/Story/`, built from the same art by `Docs/Tools/make_story_art.py`

## Round 4: basket crane + per-surface bounciness

Two ways an animal is stuck (`LevelData.escape`):

| Escape | Levels | Art | What happens on the win |
|---|---|---|---|
| Cage | 2, 4, 5, 7, 9, 10 | Steel Beam, Tower Bottom, Tower top | the cage lid lifts away, the animal hops |
| Basket | 1, 3, 6, 8 | Pole (crane), Rope (tiled), Basket, Lever | the lever is thrown, the basket is lowered to the grass, the animal hops out |

The basket layout follows `BounceGameAssets/Reff.png`. The level 6 target moved left (935, 470) so it clears the basket.

Bounciness lives in `SurfaceBounce` (Assets/Scripts/Gameplay/BounceSim.cs): purple pad 0.86, red trampoline 1.0 (all orange/blue pads, incl. the moving and rising ones), target 0.6. After changing them run **Tools > Bounce To Rescue > Solve Hint Shots**, then **Build Scene**.

New SFX: `LeverPull` (`sfx_lever_pull.wav`). Not used: `Wooden X-Braced Scaffolding Tower.png`.
