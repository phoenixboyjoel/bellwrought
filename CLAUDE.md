# BELLWROUGHT (BELLW)

Engine: Unity 6000.3.21f1 (Unity 6.3 LTS, URP) - Art: Blender 5.2.0 LTS - Repo: `C:\PFS\projects\bellwrought`

Fixed-camera 2.5D melee boss-rush vertical slice. One hub (The Unrung Cloister), one player
(The Unfinished), three weapons (Vigil Blade, Grave Maul, Thorn Glaive), six bespoke bosses.
The bosses are the product. Scope is protected: no open world, roster enemies, loot, crafting,
online, or seventh boss before the six pass.

## Read in this order at session start
1. `Docs/GOALS.md` - the single ACTIVE fencepost and its completion evidence.
2. `Docs/SHARED_CONTRACTS.md` - authority owners, interfaces, data schemas, file ownership.
3. `Docs/TASK_LEDGER.md` - what is open, who owns it, what evidence closes it.
4. `Docs/MASTER_PROMPT.txt` - the binding spec (6072 lines). Every number in it is a starting value
   and every gate in it is a requirement. Section line ranges are listed in `AGENTS.md`.
5. `Docs/CLAUDE_RUNTIME.md` - verified toolchain paths and session capabilities.

## Non-negotiables
- One authoritative owner each for: gameplay time, input routing, player state, movement, stamina,
  health, Toll, combat damage, Break, boss phase, save, scene flow, pause, settings. UI/audio/VFX/
  camera subscribe to immutable presentation events and never mutate combat truth.
- Attacks are data (validated ScriptableObjects). Animation events never subtract health.
- Bosses select the full attack branch before the tell and never read future input.
- Do not hide weak animation with particles, hit-stop, shake, zoom, or darkness. Fix the cause.
- A subagent report is not evidence. Compile, run, play, capture, inspect, then claim.
- Scene and prefab files: one per commit. Never hand-author `.meta` GUIDs.
- Heavy media (`.blend`, captures, video, build archives) goes to `Q:\PFS-Media` via
  `Tools/local.config.json`. Never write to `C:\Users\phoen\OneDrive\**`.
- Windows PowerShell 5.1 only on this machine: wrappers avoid `&&`, ternaries, and default
  encodings; every native call checks `$LASTEXITCODE`.
- Development-only tooling (F1 diagnostics, F2 capture, F8 Frame Lab, hitbox gizmos, forced
  attacks) is compiled out of the Release build profile.

## Commands
All wrappers live in `Tools/` and log to `Logs/`. See `README.md` for the list once Wave B lands.
