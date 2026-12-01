# Flying Copter Claim — Godot 4 .NET starter (Level 1)

The C# version of Flying Copter Claim, Level 1, as a playable 3D game in
Godot 4. This is the "C# first, website after" step: same rules as the
console version, now with an actual board you can see and fly over.

This folder lives at `godot/` in the repo, added via PR (per the pact, the
only direct commit to `main` was the initial console base).

## What you get

- 40×24 board, raised platform, golden interior walls forming the
  chambers from `Level.cs`, stone-like floor tiles.
- Teal copter with a spinning rotor, hovering over the board. It leaves a
  pale trail on empty tiles; closing the trail back onto claimed ground
  flood-fills and claims the enclosed area — whole tiles only.
- 3 glossy bouncing balls (diagonal) and 2 slow spiky mines
  (orthogonal, move every 2nd tick), bouncing off walls and claimed tiles.
- Target **60%** to win, **3 lives**, integer % only (`claimed × 100 /
  801 claimable tiles`). No timer, no score.
- Angled top-down camera, like the AirXonix reference screenshot.
- HUD: Level 1, filled %, lives as hearts, Flying / You win! / Game Over.

## Requirements

- **Godot 4.3-stable, .NET edition** (`Godot_v4.3-stable_mono_linux_x86_64.zip`
  on Linux, the equivalent mono build on Windows/macOS). The standard
  (non-.NET) edition cannot run C# — make sure the download has `mono`
  in its name.
- **.NET 8 SDK** (`dotnet --version` should print `8.x`). On Ubuntu 24.04:
  `sudo apt-get install -y dotnet-sdk-8.0`. On Windows/macOS, the
  installer from Microsoft.

## Open and run

1. Open Godot 4.3 .NET edition.
2. Import the `godot/` folder (`godot/project.godot`) — or open it from the project list.
3. On first open the editor builds the C# solution; give it a minute.
   If the scene shows a script error about the `Main` class, use
   **Build → Build Solution** in the editor, then close and reopen the
   project. The editor generates `.godot/global_script_class_cache.cfg`
   when it builds — that file is editor state, not source.
4. Press **F5** (or the ▶ Play button) to run. `Main.tscn` is the main
   scene.

## Controls

| Key | Action |
| --- | --- |
| Arrow keys or WASD | Move the copter one tile |
| R | Restart the level |
| Esc / Q | Quit |

Enemies move on a timer (one tick every 0.45 s), not per keypress.
Losing a life erases the trail, respawns the copter on the bottom
border, and resets the enemies. At 0 lives, game over.

## How it is built

```
godot/project.godot            # Godot 4.3, main scene Main.tscn
Main.tscn                      # Scene: camera, sun, world environment, HUD
Main.cs                        # The only game script: builds the 3D board
                               # from the Game state, input, tick timer, HUD
FlyingCopterClaim.Godot.csproj # Godot.NET.Sdk 4.3.0, net8.0
FlyingCopterClaim.sln          # This project + the Core project
```

### Reused, not ported

The game rules are **not copied** into this project. `Main.cs` uses the
Core project by project reference:

```
../src/FlyingCopterClaim.Core/FlyingCopterClaim.Core.csproj
```

`Board`, `Game`, `Level`, `Enemy`, `Copter`, `Trail`, `Tile`,
`Position`, `Direction` are the exact same classes the console version
uses. Change a rule in Core and both versions follow. `Main.cs` only
renders: one thin box per tile (material swapped by tile state), taller
gold boxes for walls, a sphere + spinning rotor for the copter, glossy
spheres for balls, a sphere with six cones for each mine.

The 3D is all Godot primitive meshes for now — no Blender assets yet.
Tile (x, y) maps to world `(x - 19.5, 0, y - 11.5)`, so the board is
centred on the origin and the camera at `(0, 32, 36)` looks at it at
an angle. Camera framing and colours are first guesses; tune them in
`Main.cs` (`_Ready`) once you have seen it on a real screen.

## Headless self-test

The console version's `--selftest` has a Godot equivalent. It walks a
scripted rectangle (left along the bottom border, up 4, right 4, down 4)
and checks the claim, then restarts and ticks the enemies:

```bash
# From the `godot/` folder, with the Godot editor binary on PATH (Linux example):
godot --headless --path . -- --selftest
```

Expected output ends with `SELFTEST PASSED` (11 checks, including
"rectangle claims 20 tiles" and "rectangle fills 2%").

## Verification done on the build VM (Nov 26, 2026)

- `dotnet build FlyingCopterClaim.Godot.csproj` — **succeeded, 0 warnings,
  0 errors**. The Core project reference works; `Godot.NET.Sdk 4.3.0`
  restored from NuGet.
- Godot 4.3-stable mono editor, headless import
  (`--headless --path . --editor --quit`) — **exit 0, no errors**.
- Headless run of the game scene, 600 frames — **no errors**.
- Headless `--selftest` — **11/11 checks passed**, including the exact
  20-tile / 2% rectangle claim through the real `Game` instance.
- The VM had no `dotnet` installed, so the .NET 8 SDK (8.0.428) was
  installed to `~/.dotnet-sdk` just for this check, and the Godot editor
  (4.3-stable mono) was downloaded to `~/.godot-editor/` — neither is
  part of this project. On a normal machine, install both the standard
  way and Godot finds the SDK itself.

### What was NOT verified here — needs Vamz's machine

- **No visual check.** This VM has no GPU/display; the Godot editor
  GUI exits immediately here (even under Xvfb), so nobody has seen the
  board, camera framing, colours, copter, or HUD on screen. The camera
  position, FOV, and material colours are untested guesses.
- **No keyboard playthrough.** Movement, claiming by hand, enemy hits,
  and the win at 60% were verified only through the scripted self-test,
  not by playing.
- **No Windows/macOS check.** Only Linux was used here.

## Not done yet

- Blender `.glb` models (the copter, balls, mines, walls are primitives
  for now; the `.glb` pipeline is a later step).
- Web export — Godot 4 + C# cannot export to the web, so the website
  version is a separate step after the C# version, per Vamz's decision.
- Sounds, Level 2, partial-tile coverage, mines roaming claimed
  territory (all parked, see the draft issues file).
