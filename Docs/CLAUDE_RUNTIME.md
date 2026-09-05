# CLAUDE_RUNTIME.md — session, model, and capability verification

Verified 2026-09-04 by the root agent before any repository modification. Re-verify at the start
of every new session and append a dated block; never overwrite history.

## 1. Model and effort

| Item | Observed | How it was verified | Status |
|---|---|---|---|
| Model | `claude-fable-5-1` (Claude Fable 5.1) | Session system prompt names the model and exact ID | Verified as session self-report. No external API echo is available from inside the session. |
| Effort | `CLAUDE_EFFORT=xhigh` | `env` from the Bash tool in the session process | Verified as environment value |
| "Extra" label | The launcher and master prompt call the selected mode "Extra". The desktop-app UI label was not observable from inside the session. | `/status` is a terminal-dialog command; the desktop Code tab does not expose it to the agent | NOT independently verified. Recorded as: product label "Extra" (user-selected, per launcher) corresponds to the API/env vocabulary `xhigh`. |
| Fallback | No model substitution observed. Policy: if any later turn reports a different model, stop modifications and surface it. | Continuous | Policy recorded |
| Claude Code | 2.1.139 | `claude --version` | Verified |
| Agent SDK | 0.3.26 | `CLAUDE_AGENT_SDK_VERSION` | Verified |
| Session | `f49a9c2a-…` (desktop app, Code tab, bypass-permissions mode) | env | Verified |

## 2. Claude Code capabilities available to this session

| Capability | State | Evidence |
|---|---|---|
| Native subagents (Agent tool) | Available: `general-purpose`, `Explore`, `Plan`, `claude`, `claude-code-guide`, `memory-curator`, `vault-librarian`, `statusline-setup`, nimble agents | Tool listing at session start |
| Project agent definitions (`.claude/agents/*.md`) | Written for the record under `.claude/agents/`; this session's Agent tool can only address the types listed at startup, so Wave A ran as `general-purpose` agents carrying the same contracts | This file, AGENTS.md |
| Worktrees | Available (`EnterWorktree`/`ExitWorktree` deferred tools; Agent `isolation: worktree`) | Tool listing |
| `/goal` | **Not invocable by the agent.** Attempting `Skill(goal)` returned: "goal is a UI command, not a skill. Ask the user to run /goal themselves — it cannot be invoked via the Skill tool." Durable substitute: `Docs/GOALS.md` (committed, one ACTIVE fencepost). The user may additionally run `/goal <text>` in the terminal. | Skill tool error 2026-09-04 |
| `/loop` | Available (skill `loop`); used only for bounded monitoring | Skill listing |
| Hooks | Active user hooks: SessionStart (memory inject), SessionEnd, PreCompact (session capture) | `~/.claude/settings.json` |
| Computer use / desktop | Available: `computer-use` MCP, `Windows-MCP` (Screenshot, Click, Type…), in-app Browser pane, Claude-in-Chrome | Tool listing (deferred; loaded via ToolSearch) |
| Image inspection | Available (Read tool renders PNG/JPG) | Tool description |
| Web research | Available: WebSearch/WebFetch (deferred), context7 docs MCP, browser-use plugin | Tool listing |
| Background commands | Available (Bash `run_in_background`, Monitor) | Tool listing |
| Unity MCP bridge | Skill `unity-mcp-skill` present; no MCP-for-Unity server connected in this session | MCP listing |

## 3. Toolchain

| Tool | Version | Path | Verification |
|---|---|---|---|
| Unity Editor (chosen) | **6000.3.21f1** (Unity 6.3 LTS) | `C:\Program Files\Unity\Hub\Editor\6000.3.21f1\Editor\Unity.exe` | Modules present: `windowsstandalonesupport` (win64 il2cpp+mono, dev+nondev), `il2cpp`, `mono`, Android. Templates: `com.unity.template.3d-cross-platform-17.0.14.tgz` (Universal 3D/URP), 2d-cross-platform, 3d-high-end. Licensing client served entitlements to `UnityEditor/6000.3.21f` on 2026-08-25. |
| Other Unity editors | 6000.0.74f1, 6000.4.4f1, 6000.5.6f1 | `…\Hub\Editor\<ver>\` | Not used. 6000.4/6000.5 are non-LTS; 6000.0 is the older LTS used by sibling projects. |
| Unity license | Personal (entitlement license) | `%LOCALAPPDATA%\Unity\licenses\UnityEntitlementLicense.xml` (2026-08-04) | Splash screen optional in Unity 6. Personal permits Windows standalone builds. |
| Unity Hub | 3.20.0 | `C:\Program Files\Unity Hub\Unity Hub.exe` | Registry |
| Blender | **5.2.0 LTS** (Python 3.13.13) | `C:\Program Files\Blender Foundation\Blender 5.2\blender.exe` | `--background --factory-startup --python-expr` smoke: `BLENDER_OK 5.2.0 LTS`; glTF and FBX exporters present |
| Git | 2.53.0.windows.1 | PATH | |
| Git LFS | 3.7.1 | PATH | Installed locally in this repo |
| PowerShell | Windows PowerShell **5.1 only** (no `pwsh` 7) | `powershell.exe` | Wrapper scripts must be 5.1-compatible: no `&&`, no ternary, explicit `$LASTEXITCODE`, UTF-8 via `[IO.File]::WriteAllText` |
| Python | 3.14.4 (default `python`/`py`), 3.13.13 and 3.12.11 as uv-managed (Astral) runtimes; uv 0.11.7 | PATH / `py -0` | `py -3.13` does NOT resolve (Astral runtimes are not registered with the py launcher). Tools use `uv run --python 3.13 python …`; audio/analysis scripts get a `uv` venv (numpy, scipy). Blender's embedded Python 3.13.13 has numpy 2.3.4. |
| Node | 24.13.0 | PATH | |
| ffmpeg | 8.1.2 (gyan.dev full) | PATH | Used for capture encoding and frame strips |
| Visual Studio | 2022 Community 17.14 and 2026 Community 18.5 | | C++ toolchain for IL2CPP available |

## 4. Machine

| Item | Value |
|---|---|
| OS | Windows 11 Home 10.0.26200 |
| CPU | Intel i9-12900KF, 16 cores / 24 threads |
| RAM | 64 GB |
| GPU | NVIDIA GeForce RTX 4070 Ti SUPER, driver 32.0.15.9186 (WMI reports 4 GB VRAM; that is the 32-bit WMI field cap, not the true 16 GB) |
| Display | 3840×2160 @ 60 Hz |
| Controller | Xbox Wireless Controller present (Bluetooth; `XboxComposite` + XINPUT HID). Physical controller certification is possible. |
| Disk | C: 153 GB free (studio alert threshold 100 GB); Q: 1087 GB free; D: 436 GB free |

## 5. Placement decisions forced by studio rules

- Session cwd `C:\Users\phoen\OneDrive\Desktop\Phoenix Feather Studios Projects` is legacy and read-only. Nothing is written there.
- Repository: `C:\PFS\projects\bellwrought` (slug `bellwrought`, project code `BELLW`).
- Heavy media: `Q:\PFS-Media` (`.blend` sources under `source/<category>/bellwrought_<subject>/` with `origin: self` sidecars; QA captures and build archives under `artifacts/BELLW/`). Machine paths live in ignored `Tools/local.config.json`.
