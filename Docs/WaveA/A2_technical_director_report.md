# A2 — Unity and Blender Technical Director report (BELLWROUGHT toolchain verification)

Agent: A2. Date: 2026-09-04 (runs 23:45–00:10 local, UTC-7). Machine: Artemis (i9-12900KF, RTX 4070 Ti SUPER, Windows 11 26200).
Scratch root (all logs/projects cited below): `C:\Users\phoen\AppData\Local\Temp\claude\C--Users-phoen-OneDrive-Desktop-Phoenix-Feather-Studios-Projects\f49a9c2a-2735-40ee-bb9b-186d8abfbf3a\scratchpad\A2\` — abbreviated `<A2>` in this file.

## Result
**Partial.** Blender 5.2 pipeline: **Pass** (all of B). Unity 6000.3.21f1 CLI: **Blocked** by licensing — every Editor launch exits **198 "No valid Unity Editor license found"** because the Personal entitlement license has passed its offline validity window and the Unity Hub is signed out (evidence in A.1). A.2–A.4 and C are staged in the temp project and ready to run the moment the Hub is signed in; they were not executed. D, E, F are complete. One P0 (licensing) is open and needs a human action (sign in to Unity Hub); it is not fixable by an agent.

## Work completed
- Read spec §9, §10, §25, §26, §27; `Q:\PFS-Media\PIPELINE-3D.md` §1–4; `Q:\PFS-Media\CONVENTIONS.md`; `Docs\GOALS.md`; `.gitattributes`; `.gitignore`. `AGENTS.md` and `Docs\CLAUDE_RUNTIME.md` did not exist in the repo when I started (23:40) — not read. Read (read-only) the root agent's uncommitted `Tools\local.config.example.json` and `Tools\verify_environment.ps1` to align config keys.
- A.1: extracted the URP template into `<A2>\tmpproj`, ran Unity batchmode 4 ways (with/without `-nographics`; `-createProject -cloneFromTemplate` twice). Diagnosed the exit-198 root cause from `Unity.Licensing.Client.log` and the license XML. Started Unity Hub (no credentials entered) and confirmed by screenshot it is at the sign-in screen.
- A.2: queried `https://packages.unity.com/<pkg>` for all candidate packages, recorded latest stable versions whose `unity` field ≤ 6000.3 and their dependencies; recorded the built-in package versions shipped inside 6000.3.21f1 (URP 17.3.0, Test Framework 1.6.0, uGUI 2.0.0 containing TextMeshPro, `com.unity.textmeshpro` 5.0.0 = shim). Pinned manifest staged in tmpproj. In-Editor resolution **not run** (license).
- A.3/A.4: EditMode + PlayMode test assemblies, runtime asmdef, and `SmokeBuild.cs` (Mono, IL2CPP, `BuildProfile`/`BuildPlayerWithProfileOptions`, `ReportEnvironment`) staged in tmpproj. **Not run** (license).
- A.5: Editor / Player / Test Framework command-line references fetched (6000.3 pages) and distilled in §A.5.
- B.1–B.4: wrote and ran `smoke_pipeline.py` twice (two-bone+socket armature, skinned body, two slotted Actions, EEVEE 512² preview, glTF per PIPELINE-3D §4.1, FBX per §4.2, `.blend` save, validation summary, non-zero exit on failure); re-imported both exports in a fresh Blender; parsed the GLB JSON directly; hashed both runs.
- C: Unity import **not run** (license). Format decision made from official docs + the Blender re-import evidence.
- D: 16 PowerShell 5.1 templates (`_common.ps1` + 15 wrappers) in §D.
- E: export/import convention for this project in §E.  F: risk register in §F.

## Files changed
- `C:\PFS\projects\bellwrought\Docs\WaveA\A2_technical_director_report.md` (this file, new)
- `C:\PFS\projects\bellwrought\Docs\TECHNICAL_SOURCE_LOG.md` (new)
- Nothing else in the repo. No git write commands were run. No Unity project was opened inside the repo. Nothing under `C:\Users\phoen\OneDrive\**` was touched.
- Side effects outside the repo: scratch tree `<A2>\` (temp projects, scripts, logs); **Unity Hub 3.20.0 was launched and is still open at its "Sign in" screen** (PIDs 3040/13976/63096/68676 at 23:53). Nothing was typed into it.

## Commands run
(All Unity runs went through `<A2>\run_unity.ps1`, which records `cmd=`, `exit=`, `wall_seconds=` into `<A2>\logs\<name>.summary.txt`.)
- `tar -xzf "...\com.unity.template.3d-cross-platform-17.0.14.tgz"` into `<A2>\extract` → exit 0, 2050 entries; `cp -r extract/package/ProjectData~/. tmpproj/` → OK. Template has **no `ProjectSettings\ProjectVersion.txt`** (added by hand: `m_EditorVersion: 6000.3.21f1`).
- `Unity.exe -batchmode -nographics -quit -projectPath <A2>\tmpproj -logFile <A2>\logs\A1_smoke_open.log` → **exit 198, 5.1 s**. Log: `[Licensing::Module] Error: Access token is unavailable; failed to update` / `[Licensing::Client] Error: Code 404 ... Found 0 entitlement groups and 0 free entitlements matching requested entitlement ids` / `[Licensing::Module] Error: 'com.unity.editor.headless' was not found.` / `No valid Unity Editor license found. Please activate your license.` / `Application will terminate with return code 198`.
- `Unity.exe -batchmode -quit -projectPath <A2>\tmpproj -logFile ...A1_smoke_open_graphics.log` (no `-nographics`) → **exit 198, 2.0 s**, identical licensing lines (the Editor requests `com.unity.editor.headless` in batchmode regardless of `-nographics`).
- `Unity.exe -batchmode -nographics -quit -createProject <A2>\tmpproj_clone -cloneFromTemplate C:\Program Files\...\com.unity.template.3d-cross-platform-17.0.14.tgz` (path passed unquoted through `Start-Process -ArgumentList @(...)`) → **exit 1, 2 s**: `DisplayDialog: Error Failed to resolve project template: The file or folder [C:\Program] was not found.` — PS 5.1 `Start-Process -ArgumentList` does **not** quote array elements containing spaces.
- Same with the tgz path explicitly wrapped in `"…"` → template accepted (no resolve error; `tmpproj_clone\{Assets,Library,Logs,Packages,ProjectSettings,Temp}` were created), then **exit 198, 6.1 s** at the license gate. So `-createProject -cloneFromTemplate` is syntactically accepted by 6000.3.21f1; completion is unverified until licensed.
- `powershell -File run_unity.ps1 -Name A1_smoke_open -UnityArgs @('-batchmode','-nographics',...)` → PS error `A parameter cannot be found that matches parameter name 'nographics'` — `-File` re-parses array literals; must invoke with `-Command "& 'script.ps1' -UnityArgs @(...)"` or pass a single string.
- `Get-Process | ? ProcessName -like '*Unity*'` before Hub start → none. `Start-Process "C:\Program Files\Unity Hub\Unity Hub.exe"` → Hub 3.20.0 + `Unity.Licensing.Client` running; license file mtime unchanged (`2026-08-04 18:12:06 -0700`); screenshot shows "Welcome to Unity Hub — Sign in".
- `python urllib` GET `https://packages.unity.com/<pkg>` ×21 → `<A2>\logs\A2_registry_versions.txt`, `A2_registry_dependencies.txt`, raw JSON in `<A2>\registry\`.
- `blender.exe --background --factory-startup --python introspect_api.py -- introspect_api.json` → exit 0, 2.0 s (operator property enumeration + slotted-action RNA).
- `blender.exe --background --factory-startup --python smoke_pipeline.py -- --out <A2>\blender\run1 --name bellwrought_smoke` → **exit 0, wall 6.0 s** (script 3.93 s). Second run into `run2` → exit 0, wall 4.1 s.
- `blender.exe --background --factory-startup --python smoke_pipeline.py` (no `--out`) → **exit 1** (`--out required`) — non-zero propagation confirmed.
- `blender.exe --background --factory-startup --python reimport_check.py -- run1\sk_bellwrought_smoke.glb run1\sk_bellwrought_smoke.fbx reimport_run1.json` → exit 0.
- `python gltf_json_dump.py run1\sk_bellwrought_smoke.glb` → animation/node/skin listing; `sha256sum` over both runs.

## Evidence
- Unity logs: `<A2>\logs\A1_smoke_open.log` (+`.summary.txt`), `A1_smoke_open_graphics.log`, `A1_createProject_clone.log`, `A1_createProject_clone2.log`.
- Licensing: `%LOCALAPPDATA%\Unity\Unity.Licensing.Client.log` lines 23262–23300 (06:50:04Z): `Ignoring license: this license does not contain any currently valid entitlement nor any revocation (LicenseGroupOfflineValidityPeriodIsExpired)`; `Failed to update license file. [Code: 401] Token not found in cache`. License file `%LOCALAPPDATA%\Unity\licenses\UnityEntitlementLicense.xml` (5853 B, IssueDate 2026-08-05T01:12:07Z, `<UpdateDate>2026-09-04T01:12:07.584Z`, EntitlementGroup `Product="Unity Personal"` with entitlements `com.unity.editor`, `com.unity.editor.ui`, **`com.unity.editor.headless`**, `com.unity.editor.dark-skin`, `platforms.android/ios/uwp`).
- Registry: `<A2>\logs\A2_registry_versions.txt`, `<A2>\logs\A2_registry_dependencies.txt`, `<A2>\registry\*.json`. Built-ins: `<A2>\logs\builtin_package_versions.txt`.
- Blender: `<A2>\logs\B_introspect.log`, `<A2>\blender\introspect_api.json`, `<A2>\logs\B1_smoke_run1.log`, `B1_smoke_run2.log`, `B1_exitcode_test.log`, `<A2>\blender\run1\{summary.json, sk_bellwrought_smoke.glb, sk_bellwrought_smoke.fbx, bellwrought_smoke.blend, cap_bellwrought_smoke_preview.png}` (+ `run2\`), `<A2>\logs\B3_reimport.log`, `<A2>\blender\reimport_run1.json`, `<A2>\logs\B3_glb_json_dump.txt`, `<A2>\logs\B3_axis_check.txt`, `<A2>\logs\B4_determinism_hashes.txt`.
- Hashes (SHA-256): `sk_bellwrought_smoke.glb` run1 = run2 = `7b2e4f801ea1fae54884d7dedcbc1408c7e911e4ad5e6d7de1858a6993764142` (16 956 B). `.fbx` run1 `eb964156baed8b81265ea8a370968290adda6e01025bebd5529fb594cb7f38b5` vs run2 `d2946e231c03faa51901c099b5692b2c1076e9d0ef60662ff9883ea22b13014f` (104 748 B each). `.blend` run1 `1da6e7fa…936e8` vs run2 `5c60c5e4…5ce8`.
- Staged temp project for A.2–A.4/C: `<A2>\tmpproj\` (manifest, asmdefs, tests, `SmokeBuild.cs`, `Assets\Bellwrought\Art\Generated\Smoke\sk_bellwrought_smoke.{glb,fbx}`).
- Screenshot of Hub sign-in screen taken via Windows-MCP at 23:59 (not saved to disk; described in A.1).

## Remaining risks
See §F. Headline: **P0** Unity license refresh requires a human Hub sign-in; until then no Unity CLI gate can run, Fencepost 0's "scaffold compiles" and "EditMode smoke test XML" cannot be evidenced. **P1** PlayMode-via-CLI and IL2CPP build on this VS 2022/2026 mix are unverified. **P2** glTFast Mecanim clips are "not assigned and cannot be played back without further work" (official feature table) — drives the FBX recommendation in §C.

## Shared-contract change requested
1. **Wrapper contract (§9.2):** every wrapper must (a) treat Unity exit code **198** as "license invalid — sign in to Unity Hub" and stop the gate chain immediately; (b) quote every argument containing whitespace before `Start-Process -ArgumentList` (PS 5.1 does not); (c) never pass `-quit` together with `-runTests`; (d) decide test pass/fail from the results XML (`test-run result="Passed"` and `failed="0"`), not from the Editor exit code.
2. **Player CLI contract (new, needed by capture/perf/memory/run_build wrappers):** the Player must accept `-bw-scenario <name>`, `-bw-capture-dir <dir>`, `-bw-qa-save <dir>`, `-bw-exit-after-seconds <n>`, `-bw-perf-json <path>`, `-bw-memory-snapshot-dir <dir>`, `-bw-seed <int>` via `System.Environment.GetCommandLineArgs()`, and must never write to the normal save path when `-bw-qa-save` is present.
3. **Art convention (§25.3/25.4):** socket bones (`Weapon_R`, `Weapon_L_Helper`, `LockOn`, `VFX_*`) must be **deform bones** (`use_deform=True`, no weights) — a non-deform `Weapon_R` was dropped by the studio's mandatory `export_def_bones=True` (evidence in B.3). Alternative: bone-parented Empties (also verified to survive).
4. **Interchange for project-local rigged art:** FBX (not glTF) for `sk_`/`a_` assets under `Assets\Bellwrought\Art\Generated\` — a documented, project-local deviation from PIPELINE-3D §1 (which bans FBX for *shared* packs). Needs a decision record. Reasons in §C.
5. **Blender scripts:** must not use `Action.fcurves` (absent in 5.2 — see B.2); use `slots/layers/strips/channelbag`.

---

# A. Unity CLI smoke — 6000.3.21f1

## A.1 Batchmode open, licensing, `-createProject`

| Run | Args | Exit | Wall | Outcome |
|---|---|---|---|---|
| A1_smoke_open | `-batchmode -nographics -quit -projectPath tmpproj` | 198 | 5.1 s | licensing failure (quoted above) |
| A1_smoke_open_graphics | `-batchmode -quit -projectPath tmpproj` | 198 | 2.0 s | identical licensing failure |
| A1_createProject_clone | `-createProject … -cloneFromTemplate <unquoted spaced path>` | 1 | 2.0 s | `Failed to resolve project template: The file or folder [C:\Program] was not found.` |
| A1_createProject_clone2 | same, path quoted | 198 | 6.1 s | template accepted, project skeleton created, then license gate |

Root cause (from `Unity.Licensing.Client.log`, 2026-09-05T06:50:04Z): the local `UnityEntitlementLicense.xml` is parsed successfully but **ignored** with `LicenseGroupOfflineValidityPeriodIsExpired`; the client then tries to refresh online and fails with `[Code: 401] Token not found in cache` — there is no cached Unity ID access token because **Unity Hub is not signed in** (Hub was not even running before I started it; after start it shows the "Sign in" screen). The license XML itself lists `com.unity.editor.headless` under **Unity Personal**, so `-batchmode`/`-nographics` are permitted on this plan once the license is refreshed — the failure is *staleness*, not *tier*. Official docs: "For Unity Personal, the Unity Hub is the only method for activating and returning licences" (LicenseActivationMethods, 6000.3) and "The following procedures don't apply to Unity Personal. To activate a license for Unity Personal, log in to the Unity Hub." (ManagingYourUnityLicense, 6000.3). The offline validity duration is **not** documented on the pages I could fetch (LicenseOverview only says "The license provides a grace period … you must reconnect to the internet before the grace period ends") — unverified duration. Observed: `UpdateDate` 2026-09-04T01:12Z, rejected as expired at 2026-09-05T06:46Z (~29.5 h later); I cannot tell from this alone whether the window is ~24 h or the Hub session lapsed earlier.

**Fix (human, one click):** sign in to Unity Hub (it is open at the sign-in screen). The Licensing Client will rewrite `UnityEntitlementLicense.xml`; re-run `Tools\verify_environment.ps1`. A background monitor in my session watches for that file to change.

Compile errors / package resolution: **not observable** — the Editor never reached project loading (no `[Package Manager] Resolving` / compiler lines in any log; the only UPM line is `Connected to IPC stream "Upm-…"`).

Two PowerShell 5.1 pitfalls found (both reproduced, both must go into the wrapper contract):
1. `powershell.exe -File script.ps1 -UnityArgs @('-batchmode','-nographics')` binds `-nographics` as a *script parameter* → `A parameter cannot be found…`. Use `-Command "& 'script.ps1' …"` or a single pre-joined string.
2. `Start-Process -FilePath unity -ArgumentList $array` joins with spaces and does not quote → `C:\Program Files\…` is split. Quote each element containing whitespace (`if ($a -match '\s') { '"' + $a + '"' }`), as the root agent's `Invoke-NativeCapture` already does.

## A.2 Package compatibility (registry + built-ins; in-Editor resolution pending license)

Source: `GET https://packages.unity.com/<name>` on 2026-09-04 (raw JSON kept in `<A2>\registry\`). "Resolvable" = highest non-prerelease version whose `unity` field ≤ 6000.3. Built-in = shipped in `…\6000.3.21f1\Editor\Data\Resources\PackageManager\BuiltInPackages\<pkg>\package.json`.

| Package | Resolvable for 6000.3 | `unity` min | Deps of note | Note |
|---|---|---|---|---|
| com.unity.render-pipelines.universal | **17.3.0 (built-in)** | 6000.3 | core 17.3.0, shadergraph 17.3.0 | registry only has legacy 10.x; the editor supplies 17.3.0. Template manifest says 17.0.1 — pin **17.3.0**. |
| com.unity.inputsystem | **1.20.0** (2026-07-21) | 6000.0 | modules.uielements | 1.19.0 was the last 2022.3-compatible. |
| com.unity.cinemachine | **3.1.7** (2026-06-09) | 2022.3 | **com.unity.splines 2.0.0** | Splines pulled transitively. |
| com.unity.animation.rigging | **1.4.1** (2026-01-17) | 6000.0.23f1 | burst 1.4.1, test-framework 1.1.24 | docs site still shows 1.3.1 changelog. |
| com.unity.test-framework | **1.6.0 (built-in)** | — | ext.nunit 2.0.5 (built-in) | registry latest stable 1.4.6; 2.0.1-pre.18 is prerelease. Inference (unverified): the built-in 1.6.0 wins regardless of manifest pin. |
| com.unity.ugui | **2.0.0 (built-in)** | 2019.2 | modules.ui, modules.imgui | **Contains TextMeshPro**: `Runtime\TMP\TextMeshPro.cs`, `TextMeshProUGUI.cs` present. Registry only has 3.0.0-exp.4. |
| com.unity.textmeshpro | 5.0.0 (built-in, `"type": "shim"`) | 2023.2 | ugui 2.0.0 | package.json: "This package is no longer supported. TextMeshPro functionalities are now included in the com.unity.ugui package." → **do not add**. |
| com.unity.recorder | **5.1.7** (2026-08-03) | 6000.0 | timeline 1.8.7, collections 1.2.4, bindings.openimageio 1.0.2 | changelog 5.1.7: "Raised the minimum supported Unity version to 6000.0". |
| com.unity.memoryprofiler | **1.1.12** (2026-03-10) | 2022.3 | burst, collections, mathematics, profiling.core, editorcoroutines | 1.2.0-pre.1 is prerelease. |
| com.unity.ai.navigation | 2.0.14 (2026-07-14) | 6000.0 | modules.ai | **Recorded, recommend against** unless a boss needs NavMesh (spec §9.4). Not in staged manifest… it *is* in the template; I left it pinned so the smoke resolves the same set; remove in the real project. |
| com.unity.cloud.gltfast | 6.20.0 (2026-08-25) | 6000.0 | burst 1.8.30, collections 2.6.8, mathematics 1.3.3 | 7.0.0-exp.1 exists (experimental). Only needed if §C picks glTF. |
| com.unity.timeline | 1.8.13 | 6000.0 | — | Recorder dependency. |
| com.unity.ide.visualstudio | 2.0.28 | 2021.3 | — | keep; drop rider/collab-proxy/visualscripting from the template. |

Staged `<A2>\tmpproj\Packages\manifest.json` pins exactly: ai.navigation 2.0.14, animation.rigging 1.4.1, cinemachine 3.1.7, cloud.gltfast 6.20.0, ide.visualstudio 2.0.28, inputsystem 1.20.0, memoryprofiler 1.1.12, recorder 5.1.7, render-pipelines.universal 17.3.0, test-framework 1.6.0, timeline 1.8.13, ugui 2.0.0; `packages-lock.json` deleted to force fresh resolution. **Local UPM cache** (`%LOCALAPPDATA%\Unity\cache\packages\packages.unity.com\`) contains none of these → first resolve needs network (each package is 10–100 MB; expect several minutes). Command to finish A.2 once licensed: `Unity.exe -batchmode -nographics -quit -projectPath <A2>\tmpproj -logFile <A2>\logs\A2_resolve.log`, then read `Packages\packages-lock.json`.

## A.3 EditMode / PlayMode via CLI — staged, not run

Staged: `Assets\Bellwrought\Scripts\Runtime\Bellwrought.Runtime.asmdef` (+ `SmokeMath.cs`), `Assets\Bellwrought\Tests\EditMode\Bellwrought.Tests.EditMode.asmdef` (references `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, `Bellwrought.Runtime`; `includePlatforms: ["Editor"]`; `precompiledReferences: ["nunit.framework.dll"]`; `defineConstraints: ["UNITY_INCLUDE_TESTS"]`) with one `[Test]`; `Tests\PlayMode\…` mirror with one `[UnityTest]` coroutine. Commands to run:
```
Unity.exe -batchmode -nographics -runTests -testPlatform EditMode -testResults <A2>\logs\A3_editmode.xml -logFile <A2>\logs\A3_editmode.log -projectPath <A2>\tmpproj
Unity.exe -batchmode -nographics -runTests -testPlatform PlayMode -testResults <A2>\logs\A3_playmode_nographics.xml -logFile <A2>\logs\A3_playmode_nographics.log -projectPath <A2>\tmpproj
Unity.exe -batchmode            -runTests -testPlatform PlayMode -testResults <A2>\logs\A3_playmode_graphics.xml -logFile <A2>\logs\A3_playmode_graphics.log -projectPath <A2>\tmpproj
```
No `-quit` (docs: "The Editor's regular -quit command-line argument is not supported while tests are running"). The 6000.3 Test Framework page states "There is currently no common definition for exit codes reported by individual Unity components under test" → wrappers parse the NUnit3 XML (`<test-run result="Passed" total= passed= failed= …>`). Whether PlayMode needs graphics is **unverified**; both variants are queued.

## A.4 Build via CLI — staged, not run

`Assets\Bellwrought\Scripts\Editor\SmokeBuild.cs` (asmdef `Bellwrought.Editor`, Editor-only) compiles against: `UnityEditor.Build.Profile.BuildProfile` (`GetActiveBuildProfile`, `SetActiveBuildProfile`), `BuildPlayerWithProfileOptions { buildProfile, locationPathName, options }`, `BuildPipeline.BuildPlayer(BuildPlayerWithProfileOptions)` — all documented for 6000.3 (BuildPipeline.BuildPlayer page lists this overload and marks the `string[]`/`EditorBuildSettingsScene[]` overloads legacy). Entry points: `Bellwrought.Editor.SmokeBuild.BuildWindowsMono`, `.BuildWindowsIL2CPP`, `.BuildWithProfile` (`-buildProfilePath`, `-buildOutput` via `GetCommandLineArgs`), `.ReportEnvironment`. Commands:
```
Unity.exe -batchmode -nographics -quit -projectPath <A2>\tmpproj -executeMethod Bellwrought.Editor.SmokeBuild.ReportEnvironment -logFile <A2>\logs\A4_env.log
Unity.exe -batchmode -nographics -projectPath <A2>\tmpproj -executeMethod Bellwrought.Editor.SmokeBuild.BuildWindowsMono   -buildOutput <A2>\Builds\Mono\Bellwrought_Smoke.exe   -logFile <A2>\logs\A4_build_mono.log
Unity.exe -batchmode -nographics -projectPath <A2>\tmpproj -executeMethod Bellwrought.Editor.SmokeBuild.BuildWindowsIL2CPP -buildOutput <A2>\Builds\IL2CPP\Bellwrought_Smoke.exe -logFile <A2>\logs\A4_build_il2cpp.log   (15-min cap)
<exe> -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -logFile <A2>\logs\A4_player.log   (kill after 5 s)
```
(`-quit` omitted for the build methods because they call `EditorApplication.Exit(code)`.) Toolchain facts for IL2CPP: 6000.3 system requirements say Windows Player IL2CPP needs "Visual Studio 2019 with C++ Tools component or later" and Windows SDK 10.0.19041.0+; VS 2022 17.14 (installed) satisfies this. Whether Unity's toolchain discovery also accepts VS 2026 18.5 if it is picked first is **unverified**. Build Profiles: "Unity saves the build profile as an asset file that is ready for use with version control"; Player Settings overrides, additive scripting defines and a per-profile scene list are documented; `-activeBuildProfile <path>` "must be relative to the root folder of the project". Executable size / build time / `Player.log` location: **not measured**. Template `ProjectSettings.asset` shows `scriptingBackend: {}` (no override → Unity default; the actual default for Standalone in 6000.3 will be printed by `ReportEnvironment`), `m_ActiveColorSpace: 1` (Linear), `activeInputHandler: 1` (Input System only), no Windows entry under `m_BuildTargetGraphicsAPIs` (Auto Graphics API). Windows default API in Unity 6.x is not stated on the 6000.3 pages I fetched; a web search says DX12 became the default for new projects as of 6.1 — **treat as unverified until `ReportEnvironment` prints `gfx=`**.

## A.5 Command-line arguments the wrappers need (docs.unity3d.com 6000.3, accessed 2026-09-04)

Editor (`Manual/EditorCommandLineArguments.html`):
- `-batchmode` — runs without human interaction, suppresses dialogs; on an unhandled exception "Unity immediately exits with return code 1".
- `-nographics` — "Unity doesn't initialize the graphics device"; cannot bake GI (Enlighten needs a GPU). Harmless for compile/resolve/EditMode/build; questionable for PlayMode (unverified).
- `-quit` — quit after other commands finish; **not** with `-runTests`.
- `-projectPath <path>`; `-logFile <path>` (`-` = stdout; quote spaced paths).
- `-executeMethod <ClassName.MethodName>` — static method in an Editor script; extra args via `System.Environment.GetCommandLineArgs`.
- `-buildTarget <name>` — accepted names include `win64`, `win`, `android`, `linux64`, `osxuniversal`, `webgl`, …
- `-createProject <path>`, `-cloneFromTemplate <tgz>` (both accepted by 6000.3.21f1, see A.1).
- `-activeBuildProfile <path relative to project root>` (Unity 6).
- `-accept-apiupdate`, `-disable-assembly-updater`, `-ignorecompilererrors` (never in gates), `-silent-crashes`, `-stackTraceLogType`, `-timestamps`, `-noUpm`, `-upmLogFile <path>`, `-job-worker-count N`, `-gc-helper-count N`, `-force-d3d11|-force-d3d12|-force-vulkan|-force-glcore`.
- Licensing args `-username/-password/-serial/-returnlicense` **do not apply to Personal** (docs) and must never be used by wrappers.
Test Framework (`Manual/test-framework/reference-command-line.html`): `-runTests`, `-testPlatform EditMode|PlayMode|<BuildTarget>`, `-testResults <xml>`, `-testFilter <names;regex;!negate>`, `-testCategory`, `-assemblyNames`, `-testSettingsFile`, `-runSynchronously` (EditMode only), `-orderedTestListFile`, `-playerHeartbeatTimeout` (default 10 min), `-forgetProjectPath`, `-repeat N`, `-retry N`, `-randomOrderSeed N`.
Player (`Manual/PlayerCommandLineArguments.html`): `-screen-width N`, `-screen-height N`, `-screen-fullscreen 0|1`, `-screen-quality <name>`, `-window-mode exclusive|borderless`, `-monitor <1-based>`, `-popupwindow`, `-logFile <path>`, `-nolog`, `-force-d3d11|-d3d12|-vulkan|-glcore`, `-force-device-index`, `-single-instance`, `-batchmode`, `-nographics`, `-parentHWND`, `-disable-gpu-skinning`, `-systemallocator`.
Unity 6 changes relevant here: Build Profiles (`BuildProfile`, `BuildPlayerWithProfileOptions`, `-activeBuildProfile`) supersede the classic Build Settings; `-buildWindows64Player` still exists but bypasses profiles.

# B. Blender 5.2 headless pipeline

Environment (from `bpy` in the run): `Blender 5.2.0 LTS (hash fbe6228777e7 built 2026-07-14)`, Python `3.13.13`, glTF add-on `io_scene_gltf2` **5.2.39**, FBX add-on **5.15.0**. GPU during render: backend `OPENGL`, `NVIDIA GeForce RTX 4070 Ti SUPER/PCIe/SSE2`, driver `591.86` (`gpu.platform.*` is only callable after a render has initialized the GPU context; before that it raises `SystemError: … requires the gpu module to be initialized`).

## B.1 Smoke script — PASS ×2
`<A2>\blender\smoke_pipeline.py` (sha256 `38cf3e5e…`). Built: armature `bellwrought_smoke` with `Root`→`Spine_01`→{`Weapon_R` (use_deform **False**), `VFX_Chest` (deform, unweighted)}; skinned cylinder+nose body facing **−Y**, Triangulate modifier, transforms applied, backface culling on; Empty `LockOn` bone-parented to `Spine_01`; custom props `library_id="bellwrought.smoke.a"`, `pfs_forward="-Y"`; scene fps 60; two Actions `bellwrought_smoke_idle` [1–48] and `bellwrought_smoke_attack` [1–24] (Root location + Spine_01 rotation keys). Results: `SUMMARY {"ok": true, …, "errors": []}`; bones 4; `zero_weight_vertices 0`; `mesh_tris_after_modifiers 74, all_tris True`; **EEVEE headless render OK** (`BLENDER_EEVEE`, 512×512, 16 TAA samples, 1.12 s, 261 796 B PNG, visually correct — lit body, nose on the −Y side); Workbench fallback not exercised. glTF export `FINISHED`, 16 956 B; FBX `FINISHED`, 104 748 B; `.blend` 564 292 B saved. Exit 0; exit 1 when `--out` missing.

## B.2 Slotted-actions API (Blender 4.4+; verified in 5.2.0)
RNA facts from the installed binary (`introspect_api.json`): `Action` has `slots`, `layers`, `is_action_layered`, `is_action_legacy`, `frame_range`, `curve_frame_range`, `use_frame_range`, `frame_start/end`, method `fcurve_ensure_for_datablock`; **`Action.fcurves` is absent** (the 4.4 release notes called the legacy F-Curve API "deprecated, and will be removed in Blender 5.0" — confirmed removed: `legacy_fcurves_attr_present: false`). `AnimData` has `action`, `action_slot`, `action_suitable_slots`, `last_slot_identifier`, `action_slot_handle`. `ActionSlots.new/remove`; `ActionSlot.identifier/target_id_type/name_display/handle`; `ActionKeyframeStrip.channelbag(slot, ensure=False)`, `.key_insert`; `ActionChannelbagFCurves.new/new_from_fcurve/ensure/find/remove/clear`. Working snippet (ran in `smoke_pipeline.py`):
```python
ad   = arm.animation_data_create()
act  = bpy.data.actions.new("bellwrought_smoke_idle"); act.use_fake_user = True
slot = act.slots.new(id_type='OBJECT', name=arm.name)      # slot.identifier == "OB" + name
ad.action = act
ad.action_slot = slot                                      # explicit; auto-assign heuristics are not relied on
arm.pose.bones["Spine_01"].keyframe_insert("rotation_euler", frame=24)   # creates layer/strip/channelbag
cb = act.layers[0].strips[0].channelbag(slot)              # -> 6 fcurves: pose.bones["Root"].location[0..2], Spine_01.rotation_euler[0..2]
# swapping clips on the same armature: ad.action = other; ad.action_slot = other.slots[0]
```
Observed after creation: `slots=[("OBbellwrought_smoke","OBJECT")]`, `layers=1`, `strip.type="KEYFRAME"`, `is_action_layered=True`, `is_action_legacy=False`. Multiple Actions per armature = multiple Action data-blocks each with one OBJECT slot for the armature; the exporter picks them up as below.

## B.3 glTF animation modes and re-import
`bpy.ops.export_scene.gltf` in 5.2.39 exposes `export_animation_mode` ∈ {`ACTIONS` (default), `ACTIVE_ACTIONS`, `BROADCAST`, `NLA_TRACKS`, `SCENE`}; upstream descriptions (glTF-Blender-IO `__init__.py`, main): ACTIONS "Export actions (actives and on NLA tracks) as separate animations"; ACTIVE_ACTIONS "All the currently assigned actions become one glTF animation"; BROADCAST "Broadcast all compatible actions to all objects…"; NLA_TRACKS "Export individual NLA Tracks as separate animation"; SCENE "Export baked scene as a single animation". Naming (upstream `blender/exp/animation/action.py`): one glTF animation per action, `name = blender_action.name`; only when the same action is used with a second slot on the same target type does it become `action.name + "-" + slot.name_display`. Blender manual (latest): Actions mode "exports active actions or those stashed to NLA tracks"; a single-armature scene gets all compatible actions.

Exact operator call used (PIPELINE-3D §4.1 preset):
```python
bpy.ops.export_scene.gltf(filepath=glb, export_format='GLB', use_selection=True,
    export_extras=True, export_cameras=False, export_lights=False,
    export_yup=True, export_apply=True,
    export_texcoords=True, export_normals=True, export_tangents=True,
    export_vertex_color='MATERIAL', use_mesh_edges=False, use_mesh_vertices=False,
    export_materials='EXPORT', export_image_format='AUTO', export_morph=True,
    export_def_bones=True, export_armature_object_remove=False, export_skins=True,
    export_animations=True, export_animation_mode='ACTIONS', export_frame_step=1, export_force_sampling=True,
    export_optimize_animation_size=True, export_anim_slide_to_zero=False,
    export_draco_mesh_compression_enable=False)
```
GLB JSON (direct parse, `B3_glb_json_dump.txt`): `asset.generator "Khronos glTF Blender I/O v5.2.39"`; **animations = [`bellwrought_smoke_attack` (9 channels, t 0.0167–0.400 s), `bellwrought_smoke_idle` (9 channels, t 0.0167–0.800 s)]** — one animation per Action, stable names = action names; nodes = `bellwrought_smoke` (extras `library_id`, `pfs_forward`) → {`bellwrought_smoke_body` (skin 0, mesh 0, extras `library_id`), `Root` → `Spine_01` → {`VFX_Chest`, `LockOn`}}; skin joints = [Root, Spine_01, VFX_Chest]; mesh attributes `POSITION NORMAL TANGENT TEXCOORD_0 JOINTS_0 WEIGHTS_0`; material `doubleSided` absent (= single-sided; backface culling honored). **`Weapon_R` is absent** (non-deform + `export_def_bones=True`). Axis check: POSITION max = `[0.30, 1.60, 0.525]` — the −Y nose (Blender) is at **+Z** in glTF, confirming PIPELINE-3D rule 1. Time starts at 1/60 s because frame 1 at 60 fps is not slid to zero (`export_anim_slide_to_zero=False`); set it True for looping clips if the engine side cares (Unity's importer doesn't).
Fresh-session re-import (`reimport_run1.json`): glb → objects `bellwrought_smoke` (ARMATURE, extras intact), `bellwrought_smoke_body` (MESH, extras intact), `LockOn` (EMPTY, `parent_type BONE`, `parent_bone Spine_01`), plus an importer-generated `Icosphere` bone-shape object (not in the GLB); armature bones `Root, Spine_01, VFX_Chest`; **actions `bellwrought_smoke_attack`, `bellwrought_smoke_idle`** each with slot `OBbellwrought_smoke`, 30 fcurves (sampled), placed on NLA tracks named after the actions; frame ranges shown as 0.4–9.6 / 0.4–19.2 because the importing scene is 24 fps (glTF stores seconds). FBX re-import: all 4 bones (incl. `Weapon_R`, `use_armature_deform_only=False`), extras intact, actions named `bellwrought_smoke|bellwrought_smoke|bellwrought_smoke_attack` / `…_idle` (FBX importer's `object|stack|layer` naming), frame ranges 1–24 / 1–48, 49 baked fcurves; material `use_backface_culling False` after FBX round-trip (FBX does not carry the flag).

## B.4 Determinism
Two identical runs: **`.glb` byte-identical** (sha256 `7b2e4f80…4142`). **`.fbx` differs** (33 383 differing bytes; header carries `CreationTime` with `Year/Month/Day/Hour/Minute/Second/Millisecond` fields at offsets 165–356 — first diffs at 339/368 are inside the Minute/Second/Millisecond block; the remainder was not analyzed). **`.blend` differs** (expected; not analyzed). Consequence: hash-gating of *exports* works for glb but not FBX; for FBX, gate on the **source `.blend` hash** (PIPELINE-3D §1 pattern) and treat the FBX as a regenerable artifact. PIPELINE-3D also warns the glTF exporter is deterministic within a Blender version only; the sidecar pins `dcc_version`.

# C. Unity import of Blender output — recommendation

Not run in Unity (license). Facts: Unity 6.3 Model Importer natively imports `.fbx .dae .dxf .obj` (and proprietary `.blend/.ma/.max/.c4d` only with the DCC installed); glTF is **not listed** ("Unity uses the .fbx file format as its internal importing chain. It's best practice to use the .fbx file format whenever possible"). glTF needs `com.unity.cloud.gltfast` — **6.20.0** (2026-08-25) resolves for 6000.3 (min Unity 6000.0 since 6.19.0), registers a `ScriptedImporter` for `.gltf/.glb`, imports meshes/skins/morph targets/materials for URP, and for animation: "via legacy Animation System ✅", "via Mecanim ☑️ — Animation clips can be imported Mecanim compatible, but they won't be assigned and cannot be played back without further work", "via Playable API ⛔ removed". The native FBX path gives the Rig tab (Generic/Humanoid Avatar, root node) and per-clip Animation-tab settings (clip splitting, Loop Time/Pose, Root Transform Rotation/Position(Y)/Position(XZ) bake-into-pose, Mask, Curves, Events, Mirror) — all things §10.3/§25.7 need for attack-data validation and root-motion policy.

Trade-off, honestly: glTF wins on determinism (byte-stable), studio conformance (PIPELINE-3D bans FBX as *shared* interchange), extras (`library_id` carried), and correct metal-rough PBR. FBX wins on everything animation-side in Unity: Mecanim Avatar generation, per-clip import settings and events, root-motion controls, Animation Rigging/Humanoid compatibility, zero third-party importer, and Unity's own recommendation; its costs are non-determinism (gate on source hash instead), no backface-culling flag, and a proprietary format.

**Recommendation for THIS project (project-local generated art under `Assets\Bellwrought\Art\Generated\`, not shared packs): FBX for every rigged/animated asset (`sk_*`, `a_*`) and, to keep one importer path, FBX for static props (`sm_*`) too.** Use the studio §4.2 FBX operator settings (`apply_scale_options='FBX_SCALE_UNITS'`, `axis_forward='-Z'`, `axis_up='Y'`, `apply_unit_scale=True`, `bake_space_transform=True`, `add_leaf_bones=False`, `use_tspace=True`, `mesh_smooth_type='FACE'`) but with `use_armature_deform_only=False` **or** deform-flagged sockets, `bake_anim_use_all_actions=True`, `bake_anim_use_nla_strips=False`, `bake_anim_simplify_factor=0.0`, `use_custom_props=True`. Record this as a decision (project-local deviation from PIPELINE-3D §1; `.blend` stays source of truth so a `.glb` can be emitted later for any prop promoted to a shared pack). Do **not** add glTFast unless that promotion happens. Unverified: Unity-side scale/rotation of this FBX recipe (expected 1.0 scale, identity rotation) — verify with `ReportEnvironment`-style import log on first licensed run.

# D. PowerShell 5.1 wrapper templates

Conventions: Windows PowerShell 5.1 only; `Set-StrictMode -Version Latest; $ErrorActionPreference='Stop'`; no `&&`, `||`, ternary, `??`; explicit exit-code checks; UTF-8 without BOM via `[IO.File]::WriteAllText`; every path quoted when passed to a native exe; each wrapper writes `Logs\<wrapper>_<timestamp>.log` and exits non-zero on real failure. Machine paths come from `Tools\local.config.json` (keys used: `unityEditor`, `blender`, `ffmpeg`, `captureRoot`, `buildArchiveRoot`, `localBuildRoot`, `qaSaveRoot`; the root agent's example also has `unityVersion`, `blenderVersion`, `python`, `mediaRoot`, `artSourceRoot` — used where present).

### Tools\_common.ps1 (dot-sourced by every wrapper)
```powershell
# Tools\_common.ps1 — shared helpers. Windows PowerShell 5.1. Dot-source: . (Join-Path $PSScriptRoot '_common.ps1')
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$ProgressPreference    = 'SilentlyContinue'

$script:ToolsDir = $PSScriptRoot
if ([string]::IsNullOrEmpty($script:ToolsDir)) { $script:ToolsDir = Split-Path -Parent $MyInvocation.MyCommand.Path }
$script:RepoRoot = Split-Path -Parent $script:ToolsDir
$script:LogDir   = Join-Path $script:RepoRoot 'Logs'
$script:LogPath  = ''
$script:Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

function Write-Utf8NoBom([string]$Path, [string]$Content) {
    $dir = Split-Path -Parent $Path
    if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
    [System.IO.File]::WriteAllText($Path, $Content, $script:Utf8NoBom)
}
function Start-RunLog([string]$Name) {
    if (-not (Test-Path -LiteralPath $script:LogDir)) { New-Item -ItemType Directory -Force -Path $script:LogDir | Out-Null }
    $stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
    $script:LogPath = Join-Path $script:LogDir ($Name + '_' + $stamp + '.log')
    Write-Utf8NoBom $script:LogPath ('# ' + $Name + ' ' + (Get-Date -Format 'o') + "`n")
    Write-Host ('LOG   ' + $script:LogPath)
    return $script:LogPath
}
function Write-Log([string]$Message) {
    $line = (Get-Date -Format 'HH:mm:ss') + ' ' + $Message
    Write-Host $line
    if ($script:LogPath -ne '') { [System.IO.File]::AppendAllText($script:LogPath, $line + "`n", $script:Utf8NoBom) }
}
function Fail-Run([string]$Message, [int]$Code) {
    Write-Log ('FAIL  ' + $Message)
    if ($Code -eq 0) { $Code = 1 }
    exit $Code
}
function Read-LocalConfig() {
    $path = Join-Path $script:ToolsDir 'local.config.json'
    if (-not (Test-Path -LiteralPath $path)) { Fail-Run ('missing ' + $path + ' (copy local.config.example.json)') 2 }
    $cfg = Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach ($k in @('unityEditor','blender','ffmpeg','captureRoot','buildArchiveRoot','localBuildRoot','qaSaveRoot')) {
        $v = $cfg.PSObject.Properties[$k]
        if ($null -eq $v -or [string]::IsNullOrEmpty([string]$v.Value)) { Fail-Run ('local.config.json missing key ' + $k) 2 }
    }
    if (-not (Test-Path -LiteralPath $cfg.unityEditor)) { Fail-Run ('unityEditor not found: ' + $cfg.unityEditor) 2 }
    if (-not (Test-Path -LiteralPath $cfg.blender))     { Fail-Run ('blender not found: ' + $cfg.blender) 2 }
    return $cfg
}
function Quote-Args([string[]]$Items) {
    $out = @()
    foreach ($a in $Items) { if ($a -match '\s') { $out += ('"' + $a + '"') } else { $out += $a } }
    return ($out -join ' ')
}
# Runs a native exe; returns exit code. Timeout kills the process and returns 124. Optional stdout/stderr capture files.
function Invoke-Native([string]$Exe, [string[]]$ArgList, [int]$TimeoutSec, [string]$StdOut, [string]$StdErr) {
    $argString = Quote-Args $ArgList
    Write-Log ('RUN   "' + $Exe + '" ' + $argString)
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $splat = @{ FilePath = $Exe; PassThru = $true; NoNewWindow = $true }
    if ($argString.Length -gt 0) { $splat['ArgumentList'] = $argString }
    if (-not [string]::IsNullOrEmpty($StdOut)) { $splat['RedirectStandardOutput'] = $StdOut }
    if (-not [string]::IsNullOrEmpty($StdErr)) { $splat['RedirectStandardError']  = $StdErr }
    $p = Start-Process @splat
    $done = $true
    if ($TimeoutSec -gt 0) { $done = $p.WaitForExit($TimeoutSec * 1000) } else { $p.WaitForExit() }
    if (-not $done) { try { $p.Kill() } catch { } ; Write-Log ('TIMEOUT after ' + $TimeoutSec + ' s'); return 124 }
    $sw.Stop()
    Write-Log ('EXIT  ' + $p.ExitCode + ' after ' + [math]::Round($sw.Elapsed.TotalSeconds,1) + ' s')
    return $p.ExitCode
}
# Unity batchmode. Never pass -quit together with -runTests. Exit 198 = license; stop everything.
function Invoke-Unity([object]$Cfg, [string[]]$UnityArgs, [string]$LogName, [int]$TimeoutSec) {
    $ulog = Join-Path $script:LogDir ($LogName + '_unity.log')
    $all = @('-projectPath', $script:RepoRoot, '-logFile', $ulog) + $UnityArgs
    $code = Invoke-Native $Cfg.unityEditor $all $TimeoutSec '' ''
    if ($code -eq 198) { Fail-Run ('Unity exit 198: no valid Editor license. Sign in to Unity Hub, then retry. See ' + $ulog) 198 }
    if (Test-Path -LiteralPath $ulog) {
        $txt = [System.IO.File]::ReadAllText($ulog)
        if ($txt -match 'Scripts have compiler errors' -or $txt -match '\): error CS') { Fail-Run ('compiler errors in ' + $ulog) 5 }
        if ($txt -match 'An error occurred while resolving packages') { Fail-Run ('package resolution error in ' + $ulog) 6 }
    }
    return $code
}
# NUnit3 results from the Unity Test Framework. Pass only if result=Passed and failed=0.
function Read-TestResults([string]$XmlPath) {
    if (-not (Test-Path -LiteralPath $XmlPath)) { Fail-Run ('no results XML at ' + $XmlPath) 7 }
    [xml]$x = Get-Content -LiteralPath $XmlPath -Raw
    $r = $x.'test-run'
    $o = New-Object PSObject -Property @{ result=$r.result; total=[int]$r.total; passed=[int]$r.passed; failed=[int]$r.failed; inconclusive=[int]$r.inconclusive; skipped=[int]$r.skipped }
    Write-Log ('TESTS result=' + $o.result + ' total=' + $o.total + ' passed=' + $o.passed + ' failed=' + $o.failed + ' skipped=' + $o.skipped)
    return $o
}
function Assert-File([string]$Path, [string]$What) { if (-not (Test-Path -LiteralPath $Path)) { Fail-Run ($What + ' missing: ' + $Path) 8 } }
```

### Tools\verify_environment.ps1
```powershell
# Tools\verify_environment.ps1 — machine + license + toolchain preflight. Exit 0 only if every REQUIRED check passes.
param([switch]$SkipUnity)
. (Join-Path $PSScriptRoot '_common.ps1')
Start-RunLog 'verify_environment' | Out-Null
$cfg = Read-LocalConfig
$fail = 0
if ($PSVersionTable.PSVersion.Major -ne 5) { Write-Log ('WARN  PowerShell ' + $PSVersionTable.PSVersion + ' (templates target 5.1)') }
Write-Log ('unityEditor ' + $cfg.unityEditor); Write-Log ('blender ' + $cfg.blender)
$ff = Get-Command $cfg.ffmpeg -ErrorAction SilentlyContinue
if ($null -eq $ff) { Write-Log 'FAIL  ffmpeg not on PATH'; $fail++ } else { Write-Log ('ffmpeg ' + $ff.Source) }
# Blender headless smoke (factory startup, prints version, exits 0)
$probe = Join-Path $script:ToolsDir 'blender\probe_version.py'
Assert-File $probe 'probe_version.py'
$c = Invoke-Native $cfg.blender @('--background','--factory-startup','--python',$probe) 120 '' ''
if ($c -ne 0) { Write-Log 'FAIL  blender probe'; $fail++ }
# Unity license state: parse the Licensing Client log tail before touching the project
$lic = Join-Path $env:LOCALAPPDATA 'Unity\Unity.Licensing.Client.log'
if (Test-Path -LiteralPath $lic) {
    $tail = Get-Content -LiteralPath $lic -Tail 400 | Out-String
    if ($tail -match 'LicenseGroupOfflineValidityPeriodIsExpired' -or $tail -match 'Token not found in cache') { Write-Log 'WARN  Licensing Client recently reported an expired/unrefreshable license — sign in to Unity Hub if Unity exits 198' }
}
if (-not $SkipUnity) {
    # Compile + report environment; the method calls EditorApplication.Exit(0).
    $c = Invoke-Unity $cfg @('-batchmode','-nographics','-executeMethod','Bellwrought.Editor.BuildCommands.ReportEnvironment') 'verify_environment' 1800
    if ($c -ne 0) { Write-Log ('FAIL  Unity ReportEnvironment exit ' + $c); $fail++ }
}
foreach ($d in @($cfg.localBuildRoot, $cfg.qaSaveRoot)) { if (-not (Test-Path -LiteralPath $d)) { New-Item -ItemType Directory -Force -Path $d | Out-Null } }
foreach ($d in @($cfg.captureRoot, $cfg.buildArchiveRoot)) { if (-not (Test-Path -LiteralPath $d)) { Write-Log ('WARN  media root not reachable: ' + $d) } }
if ($fail -gt 0) { Fail-Run ($fail.ToString() + ' required check(s) failed') 1 }
Write-Log 'PASS  environment verified'; exit 0
```

### Tools\open_editor.ps1
```powershell
# Tools\open_editor.ps1 — open the project in the GUI Editor (no batchmode). Does not wait.
. (Join-Path $PSScriptRoot '_common.ps1')
Start-RunLog 'open_editor' | Out-Null
$cfg = Read-LocalConfig
$ulog = Join-Path $script:LogDir 'open_editor_unity.log'
$args = Quote-Args @('-projectPath', $script:RepoRoot, '-logFile', $ulog)
Write-Log ('RUN   "' + $cfg.unityEditor + '" ' + $args)
$p = Start-Process -FilePath $cfg.unityEditor -ArgumentList $args -PassThru
if ($null -eq $p) { Fail-Run 'Unity did not start' 1 }
Write-Log ('PID   ' + $p.Id + ' log ' + $ulog); exit 0
```

### Tools\rebuild_art.ps1
```powershell
# Tools\rebuild_art.ps1 — export every bellwrought_* .blend source to Assets\Bellwrought\Art\Generated via Tools\blender\export_all.py.
param([string]$Only = '')            # optional subject filter, e.g. 'player_vessel'
. (Join-Path $PSScriptRoot '_common.ps1')
Start-RunLog 'rebuild_art' | Out-Null
$cfg = Read-LocalConfig
$srcRoot = $cfg.PSObject.Properties['artSourceRoot']; if ($null -eq $srcRoot) { Fail-Run 'local.config.json needs artSourceRoot' 2 } else { $srcRoot = $srcRoot.Value }
$script_py = Join-Path $script:ToolsDir 'blender\export_all.py'; Assert-File $script_py 'export_all.py'
$outRoot = Join-Path $script:RepoRoot 'Assets\Bellwrought\Art\Generated'
$manifest = Join-Path $script:RepoRoot 'Docs\ASSET_MANIFEST.json'
$blends = Get-ChildItem -LiteralPath $srcRoot -Recurse -Filter '*.blend' | Where-Object { $_.Directory.Name -like 'bellwrought_*' -and ($Only -eq '' -or $_.Directory.Name -like ('*' + $Only + '*')) }
if ($blends.Count -eq 0) { Fail-Run ('no bellwrought_* .blend sources under ' + $srcRoot) 3 }
$failed = 0
foreach ($b in $blends) {
    $stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
    $blog = Join-Path $script:LogDir ('rebuild_art_' + $b.BaseName + '_' + $stamp + '.txt')
    $c = Invoke-Native $cfg.blender @('--background','--factory-startup',$b.FullName,'--python',$script_py,'--','--out',$outRoot,'--manifest',$manifest,'--log',$blog) 900 '' ''
    if ($c -ne 0) { Write-Log ('FAIL  ' + $b.FullName + ' exit ' + $c + ' (see ' + $blog + ')'); $failed++ } else { Write-Log ('OK    ' + $b.Name) }
}
if ($failed -gt 0) { Fail-Run ($failed.ToString() + ' export(s) failed') 1 }
Write-Log ('PASS  exported ' + $blends.Count + ' source file(s) to ' + $outRoot); exit 0
```

### Tools\validate_art.ps1
```powershell
# Tools\validate_art.ps1 — Blender validators + stale-export detection (source newer OR source hash changed).
param([switch]$Strict)               # Strict: mtime-newer alone fails (release verification); default: hash mismatch fails, mtime-only is a warning
. (Join-Path $PSScriptRoot '_common.ps1')
Start-RunLog 'validate_art' | Out-Null
$cfg = Read-LocalConfig
$srcRoot = $cfg.PSObject.Properties['artSourceRoot']; if ($null -eq $srcRoot) { Fail-Run 'local.config.json needs artSourceRoot' 2 } else { $srcRoot = $srcRoot.Value }
$genRoot = Join-Path $script:RepoRoot 'Assets\Bellwrought\Art\Generated'
$errors = 0
# 1) Blender-side validators (each script exits non-zero on failure)
foreach ($py in @('validate_scene.py','validate_rigs.py','validate_actions.py','validate_exports.py')) {
    $p = Join-Path $script:ToolsDir ('blender\' + $py); Assert-File $p $py
    foreach ($b in Get-ChildItem -LiteralPath $srcRoot -Recurse -Filter '*.blend' | Where-Object { $_.Directory.Name -like 'bellwrought_*' }) {
        $c = Invoke-Native $cfg.blender @('--background','--factory-startup',$b.FullName,'--python',$p,'--','--generated',$genRoot) 600 '' ''
        if ($c -ne 0) { Write-Log ('FAIL  ' + $py + ' on ' + $b.Name); $errors++ }
    }
}
# 2) Staleness: every export has a sidecar <export>.export.json written by export_all.py: { "source": "<abs .blend>", "sourceSha256": "...", "exportedUtc": "..." }
foreach ($side in Get-ChildItem -LiteralPath $genRoot -Recurse -Filter '*.export.json') {
    $meta = Get-Content -LiteralPath $side.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
    $export = $side.FullName.Substring(0, $side.FullName.Length - '.export.json'.Length)
    if (-not (Test-Path -LiteralPath $export)) { Write-Log ('FAIL  sidecar without export: ' + $side.FullName); $errors++; continue }
    if (-not (Test-Path -LiteralPath $meta.source)) { Write-Log ('FAIL  source missing for ' + $export + ': ' + $meta.source); $errors++; continue }
    $hash = (Get-FileHash -LiteralPath $meta.source -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($hash -ne ([string]$meta.sourceSha256).ToLowerInvariant()) { Write-Log ('FAIL  stale (source hash changed): ' + $export); $errors++; continue }
    $srcTime = (Get-Item -LiteralPath $meta.source).LastWriteTimeUtc; $expTime = (Get-Item -LiteralPath $export).LastWriteTimeUtc
    if ($srcTime -gt $expTime) { if ($Strict) { Write-Log ('FAIL  stale (source newer than export): ' + $export); $errors++ } else { Write-Log ('WARN  source newer than export (hash equal; mtime only): ' + $export) } }
}
# 3) Exports without sidecars are unmanaged
foreach ($f in Get-ChildItem -LiteralPath $genRoot -Recurse -Include *.fbx,*.glb -File) { if (-not (Test-Path -LiteralPath ($f.FullName + '.export.json'))) { Write-Log ('FAIL  export without sidecar: ' + $f.FullName); $errors++ } }
if ($errors -gt 0) { Fail-Run ($errors.ToString() + ' art validation error(s)') 1 }
Write-Log 'PASS  art validated'; exit 0
```

### Tools\regenerate_unity_content.ps1
```powershell
# Tools\regenerate_unity_content.ps1 — regenerate data assets (attacks, bosses, vows, settings) from authored JSON/CSV via an Editor method.
. (Join-Path $PSScriptRoot '_common.ps1')
Start-RunLog 'regenerate_unity_content' | Out-Null
$cfg = Read-LocalConfig
$report = Join-Path $script:LogDir 'regenerate_unity_content_report.json'
$c = Invoke-Unity $cfg @('-batchmode','-nographics','-executeMethod','Bellwrought.Editor.ContentCommands.RegenerateAll','-bwReport',$report) 'regenerate_unity_content' 1800
if ($c -ne 0) { Fail-Run ('RegenerateAll exit ' + $c) $c }
Assert-File $report 'regeneration report'
$r = Get-Content -LiteralPath $report -Raw -Encoding UTF8 | ConvertFrom-Json
if ([int]$r.errors -gt 0) { Fail-Run ($r.errors.ToString() + ' content validation error(s) — see ' + $report) 1 }
Write-Log ('PASS  regenerated ' + $r.generated + ' asset(s)'); exit 0
```

### Tools\run_editmode_tests.ps1
```powershell
# Tools\run_editmode_tests.ps1 — Unity Test Framework EditMode via CLI. No -quit (docs). Pass/fail from XML.
param([string]$Filter = '')
. (Join-Path $PSScriptRoot '_common.ps1')
Start-RunLog 'run_editmode_tests' | Out-Null
$cfg = Read-LocalConfig
$outDir = Join-Path $script:RepoRoot 'TestResults\EditMode'; if (-not (Test-Path -LiteralPath $outDir)) { New-Item -ItemType Directory -Force -Path $outDir | Out-Null }
$xml = Join-Path $outDir ('editmode_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '.xml')
$a = @('-batchmode','-nographics','-runTests','-testPlatform','EditMode','-testResults',$xml)
if ($Filter -ne '') { $a += @('-testFilter',$Filter) }
$c = Invoke-Unity $cfg $a 'run_editmode_tests' 3600
$r = Read-TestResults $xml
if ($r.result -ne 'Passed' -or $r.failed -gt 0 -or $r.total -eq 0) { Fail-Run ('EditMode tests not passed (editor exit ' + $c + '); XML ' + $xml) 1 }
Write-Log ('PASS  ' + $xml); exit 0
```

### Tools\run_playmode_tests.ps1
```powershell
# Tools\run_playmode_tests.ps1 — PlayMode via CLI. Default -nographics; -WithGraphics re-runs with a graphics device (unverified which is required).
param([string]$Filter = '', [switch]$WithGraphics)
. (Join-Path $PSScriptRoot '_common.ps1')
Start-RunLog 'run_playmode_tests' | Out-Null
$cfg = Read-LocalConfig
$outDir = Join-Path $script:RepoRoot 'TestResults\PlayMode'; if (-not (Test-Path -LiteralPath $outDir)) { New-Item -ItemType Directory -Force -Path $outDir | Out-Null }
$xml = Join-Path $outDir ('playmode_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '.xml')
$a = @('-batchmode'); if (-not $WithGraphics) { $a += '-nographics' }
$a += @('-runTests','-testPlatform','PlayMode','-testResults',$xml,'-playerHeartbeatTimeout','600')
if ($Filter -ne '') { $a += @('-testFilter',$Filter) }
$c = Invoke-Unity $cfg $a 'run_playmode_tests' 5400
$r = Read-TestResults $xml
if ($r.result -ne 'Passed' -or $r.failed -gt 0 -or $r.total -eq 0) { Fail-Run ('PlayMode tests not passed (editor exit ' + $c + '); XML ' + $xml + '; if no tests ran under -nographics, retry with -WithGraphics') 1 }
Write-Log ('PASS  ' + $xml); exit 0
```

### Tools\build_windows.ps1
```powershell
# Tools\build_windows.ps1 — build a Build Profile (Development | QACapture | Release) to localBuildRoot; archive Release to buildArchiveRoot.
param([ValidateSet('Development','QACapture','Release')][string]$Profile = 'Development', [int]$TimeoutMinutes = 60)
. (Join-Path $PSScriptRoot '_common.ps1')
Start-RunLog ('build_windows_' + $Profile) | Out-Null
$cfg = Read-LocalConfig
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$sha = ''; try { $sha = (& git -C $script:RepoRoot rev-parse --short HEAD 2>$null) } catch { }
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrEmpty($sha)) { $sha = 'nogit' }
$outDir = Join-Path $cfg.localBuildRoot ($Profile + '_' + $stamp + '_' + $sha)
$exe = Join-Path $outDir 'Bellwrought.exe'
$profileAsset = 'Assets/Settings/Build Profiles/' + $Profile + '.asset'    # relative to project root (docs: -activeBuildProfile wants a project-relative path)
$c = Invoke-Unity $cfg @('-batchmode','-nographics','-executeMethod','Bellwrought.Editor.BuildCommands.BuildProfileToPath','-bwProfile',$profileAsset,'-bwOutput',$exe) ('build_windows_' + $Profile) ($TimeoutMinutes * 60)
if ($c -ne 0) { Fail-Run ('build exit ' + $c) $c }
Assert-File $exe 'built executable'
$size = (Get-ChildItem -LiteralPath $outDir -Recurse -File | Measure-Object -Property Length -Sum).Sum
$meta = @{ profile=$Profile; commit=$sha; unity=$cfg.unityVersion; builtUtc=(Get-Date).ToUniversalTime().ToString('o'); exe=$exe; bytes=$size } | ConvertTo-Json
Write-Utf8NoBom (Join-Path $outDir 'build.json') $meta
Write-Log ('BUILT ' + $exe + ' (' + [math]::Round($size/1MB,1) + ' MB)')
if ($Profile -eq 'Release') {
    if (-not (Test-Path -LiteralPath $cfg.buildArchiveRoot)) { Fail-Run ('buildArchiveRoot unreachable: ' + $cfg.buildArchiveRoot) 9 }
    $zip = Join-Path $cfg.buildArchiveRoot ('PFS_BELLW_ReleaseWin64_' + $stamp + '_' + $sha + '.zip')
    Compress-Archive -LiteralPath $outDir -DestinationPath $zip -CompressionLevel Optimal
    Write-Log ('ARCHIVED ' + $zip)
}
Write-Log ('PASS  ' + $outDir); Write-Output $exe; exit 0
```

### Tools\run_build.ps1
```powershell
# Tools\run_build.ps1 — launch a built exe with QA save redirection and a player log; optional auto-exit. Returns the player exit code.
param([Parameter(Mandatory=$true)][string]$Exe, [int]$Width = 1920, [int]$Height = 1080, [int]$ExitAfterSeconds = 0, [string[]]$ExtraArgs = @())
. (Join-Path $PSScriptRoot '_common.ps1')
Start-RunLog 'run_build' | Out-Null
$cfg = Read-LocalConfig
Assert-File $Exe 'executable'
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$plog = Join-Path $script:LogDir ('player_' + $stamp + '.log')
$qaSave = Join-Path $cfg.qaSaveRoot $stamp; New-Item -ItemType Directory -Force -Path $qaSave | Out-Null
$a = @('-screen-width',"$Width",'-screen-height',"$Height",'-screen-fullscreen','0','-logFile',$plog,'-bw-qa-save',$qaSave)
if ($ExitAfterSeconds -gt 0) { $a += @('-bw-exit-after-seconds',"$ExitAfterSeconds") }
$a += $ExtraArgs
$timeout = 0; if ($ExitAfterSeconds -gt 0) { $timeout = $ExitAfterSeconds + 60 }
$c = Invoke-Native $Exe $a $timeout '' ''
Assert-File $plog 'Player.log'
$txt = [System.IO.File]::ReadAllText($plog)
if ($txt -match 'Exception' -or $txt -match 'Crash!!!') { Fail-Run ('exceptions/crash in ' + $plog) 1 }
if ($c -ne 0) { Fail-Run ('player exit ' + $c + '; log ' + $plog) $c }
Write-Log ('PASS  player log ' + $plog + ' qaSave ' + $qaSave); exit 0
```

### Tools\capture_combat_lab.ps1
```powershell
# Tools\capture_combat_lab.ps1 — run a Combat Frame Lab scenario in a QACapture build, collect frames/JSON, encode mp4 with ffmpeg.
param([Parameter(Mandatory=$true)][string]$Exe, [Parameter(Mandatory=$true)][string]$Scenario, [int]$Seconds = 30, [int]$Seed = 1)
. (Join-Path $PSScriptRoot '_common.ps1')
Start-RunLog ('capture_combat_lab_' + $Scenario) | Out-Null
$cfg = Read-LocalConfig
Assert-File $Exe 'executable'
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$dir = Join-Path $cfg.captureRoot ('CombatLab\' + $Scenario + '_' + $stamp); New-Item -ItemType Directory -Force -Path $dir | Out-Null
$c = & (Join-Path $script:ToolsDir 'run_build.ps1') -Exe $Exe -Width 1920 -Height 1080 -ExitAfterSeconds $Seconds -ExtraArgs @('-bw-scenario',$Scenario,'-bw-capture-dir',$dir,'-bw-seed',"$Seed",'-bw-debug','1')
if ($LASTEXITCODE -ne 0) { Fail-Run ('scenario run failed (' + $LASTEXITCODE + ')') $LASTEXITCODE }
$frames = Get-ChildItem -LiteralPath $dir -Filter 'frame_*.png' -File
if ($frames.Count -eq 0) { Fail-Run ('no frames captured in ' + $dir) 1 }
Assert-File (Join-Path $dir 'timeline.json') 'timeline.json'
$mp4 = Join-Path $dir ('cap_combatlab_' + $Scenario.ToLowerInvariant().Replace('-','_') + '.mp4')
$c = Invoke-Native $cfg.ffmpeg @('-y','-framerate','60','-i',(Join-Path $dir 'frame_%06d.png'),'-c:v','libx264','-pix_fmt','yuv420p','-crf','18',$mp4) 600 '' ''
if ($c -ne 0) { Fail-Run ('ffmpeg exit ' + $c) $c }
Write-Utf8NoBom (Join-Path $dir 'capture.json') (@{ scenario=$Scenario; exe=$Exe; frames=$frames.Count; seed=$Seed; utc=(Get-Date).ToUniversalTime().ToString('o'); purpose='combat-lab' } | ConvertTo-Json)
Write-Log ('PASS  ' + $mp4); exit 0
```

### Tools\capture_boss.ps1
```powershell
# Tools\capture_boss.ps1 — deterministic boss scenario capture (e.g. morrowfang-phase1-all-attacks) into Captures\Bosses.
param([Parameter(Mandatory=$true)][string]$Exe, [Parameter(Mandatory=$true)][string]$Scenario, [int]$Seconds = 120, [int]$Seed = 1)
. (Join-Path $PSScriptRoot '_common.ps1')
Start-RunLog ('capture_boss_' + $Scenario) | Out-Null
$cfg = Read-LocalConfig
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$dir = Join-Path $cfg.captureRoot ('Bosses\' + $Scenario + '_' + $stamp); New-Item -ItemType Directory -Force -Path $dir | Out-Null
& (Join-Path $script:ToolsDir 'run_build.ps1') -Exe $Exe -Width 1920 -Height 1080 -ExitAfterSeconds $Seconds -ExtraArgs @('-bw-scenario',$Scenario,'-bw-capture-dir',$dir,'-bw-seed',"$Seed",'-bw-debug','0')
if ($LASTEXITCODE -ne 0) { Fail-Run ('scenario run failed (' + $LASTEXITCODE + ')') $LASTEXITCODE }
$frames = Get-ChildItem -LiteralPath $dir -Filter 'frame_*.png' -File
if ($frames.Count -eq 0) { Fail-Run ('no frames captured in ' + $dir) 1 }
$mp4 = Join-Path $dir ('cap_boss_' + $Scenario.ToLowerInvariant().Replace('-','_') + '.mp4')
$c = Invoke-Native $cfg.ffmpeg @('-y','-framerate','60','-i',(Join-Path $dir 'frame_%06d.png'),'-c:v','libx264','-pix_fmt','yuv420p','-crf','18',$mp4) 900 '' ''
if ($c -ne 0) { Fail-Run ('ffmpeg exit ' + $c) $c }
Write-Utf8NoBom (Join-Path $dir 'capture.json') (@{ scenario=$Scenario; exe=$Exe; frames=$frames.Count; seed=$Seed; resolution='1920x1080'; utc=(Get-Date).ToUniversalTime().ToString('o'); purpose='boss' } | ConvertTo-Json)
Write-Log ('PASS  ' + $mp4); exit 0
```

### Tools\run_performance_capture.ps1
```powershell
# Tools\run_performance_capture.ps1 — Release build, 1920x1080 High; player writes perf JSON; check §27.1 thresholds.
param([Parameter(Mandatory=$true)][string]$Exe, [string]$Scenario = 'veyr-projectile-peak', [int]$Seconds = 90)
. (Join-Path $PSScriptRoot '_common.ps1')
Start-RunLog 'run_performance_capture' | Out-Null
$cfg = Read-LocalConfig
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$dir = Join-Path $script:RepoRoot ('TestResults\Performance\' + $Scenario + '_' + $stamp); New-Item -ItemType Directory -Force -Path $dir | Out-Null
$json = Join-Path $dir 'perf.json'
& (Join-Path $script:ToolsDir 'run_build.ps1') -Exe $Exe -Width 1920 -Height 1080 -ExitAfterSeconds $Seconds -ExtraArgs @('-bw-scenario',$Scenario,'-bw-perf-json',$json,'-screen-quality','High')
if ($LASTEXITCODE -ne 0) { Fail-Run ('perf run failed (' + $LASTEXITCODE + ')') $LASTEXITCODE }
Assert-File $json 'perf.json'
$p = Get-Content -LiteralPath $json -Raw -Encoding UTF8 | ConvertFrom-Json
$bad = 0
if ([double]$p.frameMedianMs -ge 12.0)   { Write-Log ('FAIL  frame median ' + $p.frameMedianMs + ' ms >= 12'); $bad++ }
if ([double]$p.frameP95Ms -ge 16.7)      { Write-Log ('FAIL  frame P95 ' + $p.frameP95Ms + ' ms >= 16.7'); $bad++ }
if ([double]$p.mainThreadMedianMs -ge 9) { Write-Log ('FAIL  main thread median ' + $p.mainThreadMedianMs + ' ms >= 9'); $bad++ }
if ([double]$p.gpuMedianMs -ge 11)       { Write-Log ('FAIL  GPU median ' + $p.gpuMedianMs + ' ms >= 11'); $bad++ }
if ([double]$p.gcBytesPerFrameMedian -gt 0) { Write-Log ('WARN  GC ' + $p.gcBytesPerFrameMedian + ' B/frame median (target 0 where practical)') }
if ($bad -gt 0) { Fail-Run ($bad.ToString() + ' performance threshold(s) failed; ' + $json) 1 }
Write-Log ('PASS  ' + $json); exit 0
```

### Tools\run_memory_capture.ps1
```powershell
# Tools\run_memory_capture.ps1 — 30-minute memory loop; player takes Unity.Profiling.Memory.MemoryProfiler.TakeSnapshot .snap files after warmup and at end.
param([Parameter(Mandatory=$true)][string]$Exe, [int]$Minutes = 30)
. (Join-Path $PSScriptRoot '_common.ps1')
Start-RunLog 'run_memory_capture' | Out-Null
$cfg = Read-LocalConfig
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$dir = Join-Path $script:RepoRoot ('TestResults\Performance\memory_' + $stamp); New-Item -ItemType Directory -Force -Path $dir | Out-Null
& (Join-Path $script:ToolsDir 'run_build.ps1') -Exe $Exe -Width 1920 -Height 1080 -ExitAfterSeconds ($Minutes * 60 + 120) -ExtraArgs @('-bw-scenario','memory-30-minute','-bw-memory-snapshot-dir',$dir,'-bw-perf-json',(Join-Path $dir 'memory.json'))
if ($LASTEXITCODE -ne 0) { Fail-Run ('memory run failed (' + $LASTEXITCODE + ')') $LASTEXITCODE }
$snaps = Get-ChildItem -LiteralPath $dir -Filter '*.snap' -File
if ($snaps.Count -lt 2) { Fail-Run ('expected >=2 .snap files (post-warmup, end), found ' + $snaps.Count) 1 }
$m = Get-Content -LiteralPath (Join-Path $dir 'memory.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$growth = [double]$m.retainedEndMB - [double]$m.retainedPostWarmupMB
Write-Log ('retained post-warmup ' + $m.retainedPostWarmupMB + ' MB, end ' + $m.retainedEndMB + ' MB, growth ' + [math]::Round($growth,1) + ' MB')
if ($growth -gt [double]$m.allowedGrowthMB) { Fail-Run ('retained memory did not plateau (growth ' + $growth + ' MB > ' + $m.allowedGrowthMB + ')') 1 }
Write-Log ('PASS  ' + $dir); exit 0
```

### Tools\verify_release.ps1
```powershell
# Tools\verify_release.ps1 — Release build, dev-feature exclusion, release smoke (§27.6 steps 1-3,9-10), art freshness.
. (Join-Path $PSScriptRoot '_common.ps1')
Start-RunLog 'verify_release' | Out-Null
$cfg = Read-LocalConfig
& (Join-Path $script:ToolsDir 'validate_art.ps1') -Strict
if ($LASTEXITCODE -ne 0) { Fail-Run 'art validation failed (strict)' $LASTEXITCODE }
$exe = & (Join-Path $script:ToolsDir 'build_windows.ps1') -Profile Release | Select-Object -Last 1
if ($LASTEXITCODE -ne 0) { Fail-Run 'release build failed' $LASTEXITCODE }
Assert-File $exe 'release exe'
$dataDir = Join-Path (Split-Path -Parent $exe) 'Bellwrought_Data'
# Dev-only assemblies/objects must not ship: the Development profile defines BW_DEV and compiles Bellwrought.Diagnostics; Release must not.
if (Test-Path -LiteralPath (Join-Path $dataDir 'Managed\Bellwrought.Diagnostics.dll')) { Fail-Run 'Bellwrought.Diagnostics.dll present in Release build' 1 }
$mono = Join-Path $dataDir 'Managed\Bellwrought.Runtime.dll'
if ((Test-Path -LiteralPath $mono) -and ((Get-Content -LiteralPath $mono -Raw -Encoding Byte) | Out-Null) -eq $null) { }   # placeholder: IL2CPP builds have no Managed dlls
# Release smoke: title -> hub -> quit, driven by the player's -bw-scenario release-smoke; checks Player.log for exceptions via run_build.
& (Join-Path $script:ToolsDir 'run_build.ps1') -Exe $exe -Width 1920 -Height 1080 -ExitAfterSeconds 120 -ExtraArgs @('-bw-scenario','release-smoke')
if ($LASTEXITCODE -ne 0) { Fail-Run 'release smoke failed' $LASTEXITCODE }
# Relaunch + Continue (§27.6 steps 11-12)
& (Join-Path $script:ToolsDir 'run_build.ps1') -Exe $exe -Width 1920 -Height 1080 -ExitAfterSeconds 60 -ExtraArgs @('-bw-scenario','release-smoke-continue')
if ($LASTEXITCODE -ne 0) { Fail-Run 'release continue-smoke failed' $LASTEXITCODE }
Write-Log ('PASS  release verified: ' + $exe); exit 0
```

### Tools\run_all_gates.ps1
```powershell
# Tools\run_all_gates.ps1 — sequential gates; stops at the first failure; writes Logs\gates_<stamp>.json.
param([switch]$SkipPerf, [switch]$SkipMemory)
. (Join-Path $PSScriptRoot '_common.ps1')
Start-RunLog 'run_all_gates' | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$results = New-Object System.Collections.Generic.List[object]
function Gate([string]$Name, [scriptblock]$Body) {
    Write-Log ('GATE  ' + $Name)
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    & $Body
    $code = $LASTEXITCODE; if ($null -eq $code) { $code = 0 }
    $sw.Stop()
    $results.Add(@{ gate=$Name; exit=$code; seconds=[math]::Round($sw.Elapsed.TotalSeconds,1) })
    Write-Utf8NoBom (Join-Path $script:LogDir ('gates_' + $stamp + '.json')) ($results | ConvertTo-Json)
    if ($code -ne 0) { Fail-Run ('gate ' + $Name + ' failed with ' + $code) $code }
}
$T = $script:ToolsDir
Gate 'verify_environment'        { & (Join-Path $T 'verify_environment.ps1') }
Gate 'validate_art'              { & (Join-Path $T 'validate_art.ps1') }
Gate 'regenerate_unity_content'  { & (Join-Path $T 'regenerate_unity_content.ps1') }
Gate 'run_editmode_tests'        { & (Join-Path $T 'run_editmode_tests.ps1') }
Gate 'run_playmode_tests'        { & (Join-Path $T 'run_playmode_tests.ps1') }
$script:DevExe = ''
Gate 'build_windows_QACapture'   { $script:DevExe = (& (Join-Path $T 'build_windows.ps1') -Profile QACapture | Select-Object -Last 1) }
Gate 'capture_combat_lab'        { & (Join-Path $T 'capture_combat_lab.ps1') -Exe $script:DevExe -Scenario 'player-vigil-full-kit' -Seconds 30 }
Gate 'capture_boss'              { & (Join-Path $T 'capture_boss.ps1') -Exe $script:DevExe -Scenario 'morrowfang-phase1-all-attacks' -Seconds 120 }
Gate 'verify_release'            { & (Join-Path $T 'verify_release.ps1') }
if (-not $SkipPerf)   { Gate 'run_performance_capture' { & (Join-Path $T 'run_performance_capture.ps1') -Exe $script:DevExe } }
if (-not $SkipMemory) { Gate 'run_memory_capture'      { & (Join-Path $T 'run_memory_capture.ps1') -Exe $script:DevExe } }
Write-Log ('PASS  all gates; summary Logs\gates_' + $stamp + '.json'); exit 0
```
Notes on the templates: (1) `Invoke-Unity` hard-stops on 198 with the Hub instruction — this is the single most likely failure on this machine. (2) The `-bw-*` player arguments are a proposed contract (see "Shared-contract change requested" #2). (3) `verify_release.ps1` contains one placeholder line (IL2CPP builds have no `Managed\*.dll`); the root agent should replace the dev-exclusion check with a marker appropriate to the chosen backend (e.g. a `BW_RELEASE` string the Player logs at boot). (4) `run_all_gates` uses `Select-Object -Last 1` on `build_windows.ps1` output because that script's last line is the exe path.

# E. Export/import convention for THIS project

| Topic | Rule | Basis |
|---|---|---|
| Units / scale | Blender metric, unit scale 1.0, 1 BU = 1 m; transforms applied; no negative scale; Triangulate modifier + Apply Modifiers | PIPELINE-3D §3 rules 1–3; spec §25.3; verified in B.1 (`all_tris True`) |
| Axes / forward | Author facing **−Y** in Blender, +Z up. glTF: `+Y up` → asset faces **+Z** (verified: nose POSITION max z=+0.525). FBX: `axis_forward='-Z'`, `axis_up='Y'`, `apply_scale_options='FBX_SCALE_UNITS'`, `apply_unit_scale=True`, `bake_space_transform=True` so Unity imports at scale 1, identity rotation, forward = Unity +Z (Unity-side result unverified until the licensed import run) | PIPELINE-3D §3/§4.2; B.3 axis check |
| Armature | Exactly one armature object per asset, named `<subject>` (e.g. `player_vessel`); armature data `<subject>_rig`; rest pose = T/A-pose at export; root bone `Root` at origin | spec §25.3/25.4 |
| Bone naming | Exactly spec §25.4: `Root, Pelvis, Spine_01, Spine_02, Chest, Neck, Head, Clavicle_L/R, UpperArm_L/R, LowerArm_L/R, Hand_L/R, Thigh_L/R, Shin_L/R, Foot_L/R, Toe_L/R, Weapon_R, Weapon_L_Helper, Mantle_01..n` — PascalCase with `_L/_R` suffix (Unity's Humanoid auto-mapper also keys on these tokens) | spec §25.4 |
| Sockets | `Weapon_R`, `Weapon_L_Helper`, `LockOn`, `VFX_Chest`, `VFX_Hand_L/R`, `VFX_Feet`… are **deform bones with no weights** (`use_deform=True`) so both `export_def_bones=True` (glTF) and `use_armature_deform_only=True` (FBX) keep them; alternative: bone-parented Empties (verified to survive glTF as child nodes, FBX as empties). A non-deform socket bone is silently dropped by the studio glTF preset (verified) | B.3 |
| Collision proxies | Separate mesh objects named `<subject>-colonly` (boxes/capsules), `<subject>-convcol` if silhouette matters; exported in the same file; Unity `AssetPostprocessor` in `Assets\Bellwrought\Scripts\Editor` strips the renderer and adds the collider (scoped to `Assets/Bellwrought/Art/Generated/`) | PIPELINE-3D §6; CONVENTIONS §7 |
| Actions (clips) | One Action per clip, `use_fake_user=True`, one OBJECT slot for the armature (`act.slots.new(id_type='OBJECT', name=arm.name)`), `use_frame_range=True` with explicit `frame_start/frame_end`; name `<subject>_<clip>` lowercase snake, e.g. `player_vessel_idle`, `morrowfang_lunge_bite`; looping clips carry the token `loop` (`player_vessel_idle_loop`) per CONVENTIONS §7. glTF ACTIONS mode yields one animation per Action with that exact name (verified); FBX yields `<armature>|<armature>|<action>` stacks in Blender re-import and one clip per stack in Unity (clip names to be set by the importer/postprocessor — unverified) | B.2/B.3; CONVENTIONS §7 |
| Scene fps | 60 fps in every `.blend`; export samples every frame (`export_frame_step=1`, `export_force_sampling=True`); semantic-event frames in `Docs\ASSET_MANIFEST.json` are authored at 60 fps and compared to clip duration on import (spec §10.3/§25.7) | spec §10.4 |
| Custom properties | `library_id` (`bellwrought.<category>.<subject>.<variant>`), `pfs_forward="-Y"`, `pfs_version`, `pfs_source_sha256` on the armature/root object; carried as glTF `extras` (verified) and FBX custom props (verified with `use_custom_props=True`) | PIPELINE-3D §4.1 |
| Materials | Backface culling **on** in every material; `m_<subject>` naming; metal-rough PBR only; textures local to the source folder; Unity URP Lit remap in-editor (FBX path does not carry the culling flag — verified `use_backface_culling False` after FBX round-trip; URP Lit is single-sided by default so this is benign) | PIPELINE-3D §3 rule 5, §5 |
| File names | `sk_<subject>[_<variant>].fbx` (rigged), `sm_<subject>[_<variant>].fbx` (static), `a_<subject>_<clip>.fbx` only if clips are ever split into separate files (default: clips travel inside `sk_`), `t_<subject>_<map>.png` (`_bc _n _orm _maos _e`), `cap_<...>.png/.mp4` for previews; lowercase snake; no version tokens, no spaces, ASCII only, path ≤ 200 chars | CONVENTIONS §1, §3, §4, §8 |
| Source location | `Q:\PFS-Media\source\<category>\bellwrought_<subject>\bellwrought_<subject>.blend` + `bellwrought_<subject>.asset.json` sidecar with `"origin": "self"`, `ref\`, `tex_master\`; `<category>` ∈ `characters`, `bosses`, `weapons`, `hub`, `arenas` (mirrors spec §25.2's `ArtSource/Blender/*`). The repo keeps only text: `Docs\ASSET_MANIFEST.json`, `Tools\blender\*.py`. `local.config.json.artSourceRoot` points at `Q:\PFS-Media\source` | spec §25.2; .gitignore comment "heavy media lives on Q:\PFS-Media"; CONVENTIONS §2 |
| Export location | `Assets\Bellwrought\Art\Generated\<Category>\<subject>\sk_<subject>.fbx` + `.meta` (committed together) + `sk_<subject>.fbx.export.json` sidecar `{source, sourceSha256, dccVersion:"5.2.0", exporter:"io_scene_fbx 5.15.0", exportedUtc, settingsHash}`; previews to `Q:\PFS-Media\artifacts\BELLW\previews\` (not in repo) | spec §10; PIPELINE-3D §8 (commit `.meta` with the asset) |
| Stale detection (`validate_art.ps1`) | Primary: `SHA256(source .blend) != sidecar.sourceSha256` → **stale, fail**. Secondary: `source.LastWriteTimeUtc > export.LastWriteTimeUtc` → warn normally, **fail** under `-Strict` (release verification, spec §25.9 "export timestamp older than source"). Hash is primary because git checkouts and OneDrive/Q: syncs rewrite mtimes, and because FBX bytes are non-deterministic so the *export* cannot be hashed for freshness (B.4) | PIPELINE-3D §1 hash-gating; B.4 |

# F. Risk report (spec §8 classes)

| ID | Class | Risk | Evidence | Mitigation / owner |
|---|---|---|---|---|
| A2-R1 | **P0** (impossible toolchain until fixed) | Unity Personal entitlement license is stale and cannot refresh: every Editor launch exits 198. Fencepost 0's "scaffold compiles" / "EditMode XML" cannot be evidenced. | A.1 logs; Licensing Client log `LicenseGroupOfflineValidityPeriodIsExpired`, `401 Token not found in cache`; Hub sign-in screen | Human: sign in to Unity Hub (open now). Wrappers stop on 198. Root agent: track license refresh cadence in RISK_REGISTER; offline validity duration is undocumented — assume Hub must stay signed in. |
| A2-R2 | **P0** (license) | Command-line license activation does not apply to Personal; any wrapper using `-username/-password/-serial` would violate both docs and the credential rule. | ManagingYourUnityLicense (6000.3) | Never script activation. |
| A2-R3 | P1 | PlayMode-via-CLI behaviour with `-nographics` unverified; if PlayMode needs a graphics device, `run_all_gates` must run it with graphics (slower, needs a session). | Test Framework CLI page silent on it | Both variants staged (A.3); wrapper has `-WithGraphics`. |
| A2-R4 | P1 | IL2CPP build unverified on this machine; VS 2022 17.14 satisfies "VS 2019 with C++ Tools or later", but VS 2026 18.5 side-by-side may be picked first by Unity's toolchain probe. IL2CPP builds are much slower than Mono (unmeasured here). | system-requirements 6000.3 | Ship Mono for Development/QACapture; decide IL2CPP for Release only after a timed build; 15-min cap in wrapper. |
| A2-R5 | P1 (hit detection/camera API drift) | Cinemachine 3.1.7 renames: namespace `Unity.Cinemachine`; `CinemachineVirtualCamera/FreeLook → CinemachineCamera`; `Transposer → CinemachineFollow`; `FramingTransposer → CinemachinePositionComposer`; `Composer → CinemachineRotationComposer`; `Collider → CinemachineDeoccluder`; `CinemachineCore.Instance` → static; `m_` prefixes removed; input via `CinemachineInputAxisController`. Any 2.x-era sample code is wrong. Pulls `com.unity.splines 2.0.0`. | Cinemachine 3.1 what's-new; registry deps | Camera owner writes against 3.1.7 names only; fixed 2.5D camera likely needs only `CinemachineCamera` + `CinemachinePositionComposer` + impulse. |
| A2-R6 | P1 | Input System 1.20.0 is the resolvable version (docs site indexes 1.14.2); `activeInputHandler: 1` in the template = Input System only. Controller certification (§26.5 Session C) still requires the physical pad — connected, but untested by me. | registry; template ProjectSettings | Pin 1.20.0; keep legacy Input Manager disabled. |
| A2-R7 | P2 (perf/art) | URP 17.3 Render Graph: custom passes must implement `RecordRenderGraph(RenderGraph, ContextContainer)` with `AddRasterRenderPass`/`AddBlitPass`; `Execute/OnCameraSetup` are Compatibility-Mode-only. A full-screen outline can use the **Full Screen Pass Renderer Feature** (injection points Before Transparents / Before Post / After Post; `_BlitTexture`; ShaderGraph Fullscreen) without custom code. | URP 6000.3 render-graph pages | Prefer Full Screen Pass Renderer Feature for the outline; write custom passes render-graph-native; never enable Compatibility Mode. |
| A2-R8 | P2 | glTFast Mecanim clips "won't be assigned and cannot be played back without further work"; Playables removed; no Rig tab. Choosing glTF would push avatar/clip wiring into custom importer code. | glTFast 6.20 feature table | §C: FBX for project-local rigged art. |
| A2-R9 | P2 | FBX exports are byte-non-deterministic (timestamp) → cannot hash-gate exports; and FBX loses `use_backface_culling`. | B.4; B.3 | Gate on source hash + sidecar (E). URP Lit single-sided default. |
| A2-R10 | P2 | Blender 5.2 removed `Action.fcurves`; any copied 4.x snippet using it fails. Socket bones must be deform bones. | B.2; B.3 | Tools\blender\*.py use layered API; validate_rigs.py asserts `use_deform=True` on sockets. |
| A2-R11 | P2 | EEVEE headless works on OpenGL backend (driver 591.86) — verified; Vulkan backend untested; Workbench fallback untested. | B.1 | Keep `--factory-startup`; if a driver update breaks EEVEE, `--engine WORKBENCH` path exists in the smoke script. |
| A2-R12 | P2 (instrumentation) | Windows PowerShell 5.1 quirks reproduced: `-File` mis-binds array args; `Start-Process -ArgumentList` drops quotes on spaced paths; `2>&1` on natives wraps stderr as errors under `Stop`. | A.1 | `_common.ps1` quotes args, uses redirect files, invokes wrappers via `&`. |
| A2-R13 | P2 (scope) | `com.unity.ai.navigation` 2.0.14 resolves but spec §9.4 says avoid unless a boss needs it; it is in the template manifest by default. | registry; template | Remove from the real manifest; arena-local steering. |
| A2-R14 | P2 (perf) | Windows default graphics API for new Unity 6.x projects may be DX12 (web search, unverified on 6000.3 docs); DX12 vs DX11 affects the §27.1 numbers and Recorder/capture behaviour. | search only | `ReportEnvironment` prints `gfx=`; pin the API explicitly in Player Settings (Auto Graphics API off) once measured. |
| A2-R15 | P2 | First package resolution needs network (empty local UPM cache) — Cinemachine+Splines, Input System, Recorder+OpenImageIO, glTFast+Burst/Collections: several hundred MB. | `%LOCALAPPDATA%\Unity\cache\packages\packages.unity.com` empty for these | Run A.2 resolve once online; commit `packages-lock.json`. |
| A2-R16 | P3 (naming/path) | Repo path `C:\PFS\projects\bellwrought` is short; the scratch path used here is 170+ chars and Unity accepted it, but CONVENTIONS §8 caps paths at 200 and Unity `Library\` adds depth. Windows long-path is enabled machine-wide (root agent's note). | A.1 runs succeeded at 170-char project path | Keep generated art paths shallow (`Art\Generated\<Category>\<subject>\`). |
| A2-R17 | P3 | Splash screen: Unity 6.3 Player Settings expose "Show Splash Screen"; docs page states no plan restriction; community reports say Personal can disable it in Unity 6. Not verified in a build. | class-PlayerSettingsSplashScreen; search | Verify in the first Release build; not a gate. |
| A2-R18 | P3 | Recorder 5.1.7 requires 6000.0+ and pulls `com.unity.bindings.openimageio`; use only if in-Player frame dumping (ScreenCapture) proves insufficient. | Recorder changelog/deps | Optional. |

Not verified (explicit): in-Editor package resolution and exact `packages-lock.json`; EditMode/PlayMode CLI runs; Mono/IL2CPP build size/time; `Player.log` location on this machine; Unity import scale/rotation of the FBX recipe; glTFast import in Unity; offline validity duration of the Personal license; Windows default graphics API on 6000.3; Workbench fallback; Vulkan backend in Blender.
