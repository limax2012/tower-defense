# Maximal Bastion

Maximal Bastion is an industrial cyberpunk tower-defense game built with C# and .NET 10. Windows uses MonoGame DesktopGL; the browser and Flutter mobile application use the same C# engine through WebAssembly and WebGL. The Flutter app adds a touch interface for phones. The game combines 30-wave campaigns, Endless play, branching tower upgrades, tactical devices, persistent progression, and deterministic balance tools. The Windows build also supports direct two-player online co-op.

## Current feature set

- Four arenas with distinct route geometry, build areas, visual treatments, starting economies, and 30 campaign waves each.
- Easy, Medium, Hard, and Bastion difficulty profiles.
- Standard, Signal Gauntlet, Core Six, and Entrenched modes, plus a solo Sandbox Lab.
- Ten towers. Every tower has two tier-two doctrines, two compatible tier-three roles, a unique Protocol, and an Apex promotion with independent automatic Protocol activation.
- Seven general targeting modes: First, Last, Strongest, Weakest, Nearest, Fastest, and Armored. Signal Gauntlet adds Support targeting for its signal enemies, and Sandbox exposes it for signal testing.
- Pulse Plates, a three-level Plate Forge, Surge Nodes, automatic Protocol activation, and configurable wave auto-start.
- One rolling autosave, expandable manual save slots, save duplication/deletion, recovery generations, run history, final-layout inspection, medals, achievements, and career records.
- Contextual Tower Intel with complete live statistics, upgrade comparisons, Protocol controls, and lifetime contributions.
- Soft colored fog summarizes Burn, Slow, Armor Break, and Expose, with exact values available by hovering or selecting an enemy. Stun has fine branching blue discharges, brief contact sparks, and a restrained chassis shudder over planted feet or tracks. Reduced Effects keeps steady electrical contacts without vibration. Support carriers show their application radius; recipients do not receive redundant buff auras. Health bars remain visible from entry, shields retain a quiet shell and capacity meter, and family-specific grounded movement reinforces enemy scale.
- Direct two-player Windows co-op with host-authoritative commands, deterministic local simulation, reconnect repair, shared defenses, and visible remote cursor/placement state.
- Night Grid art direction: furnace works, rain-soaked rooftop skybridges, virtual hard-light platforms, reactor infrastructure, mechanical defense hardware, hostile drones, dark tactical panels, and bounded energy effects. All art is generated at runtime; no external asset downloads are required. A shuffled gameplay soundtrack and menu music accompany effects that combine harmonic glow, concise arcade gestures, and tactile contacts through embedded, offline-authored samples.
- Headless deterministic agents, isolated regression tests, and a hidden UI renderer for verification without taking desktop focus. Verified strategy traces can be [exported as timelapse replay videos](docs/strategy-solver.md#timelapse-replay-videos).

Play opens one run setup containing illustrated map selection, difficulty, mode, and Start Run. The main menu presents Play, Co-op, Load, History, Settings, and Quit where supported in one evenly spaced column, with a taller Play control. Two framed live defense feeds flank its action list. Menus share graphite command surfaces, peripheral service infrastructure, Barlow/Oxanium typography, and restrained ambient motion. Action buttons use subdued accents; cyan highlights identify selected run options. Solo and co-op pause controls follow the same evenly spaced column structure. The animated title uses an armored prism tower emblem. Mode and difficulty explanations appear consistently on hover. Settings use Display, Audio, and Gameplay tabs. Selected towers show complete current statistics with optional lifetime details, and results offer overview and statistics views; achievements, medals, and records have separate tabs. See the [interface design system](docs/interface-design.md). Reduced Effects freezes decorative menu motion and suppresses decorative combat lighting in the feeds.

## Build and run

Install the .NET 10 SDK, open PowerShell in the repository root, and run:

```powershell
dotnet restore MaximalBastion.sln
dotnet run --project src\MaximalBastion\MaximalBastion.csproj -c Release
```

This workspace may also contain a local SDK at `.dotnet\dotnet.exe`. MonoGame's content build invokes `dotnet`, so add that directory to `PATH` when using it:

```powershell
$env:Path = "$PWD\.dotnet;$env:Path"
.\.dotnet\dotnet.exe restore MaximalBastion.sln
.\.dotnet\dotnet.exe run --project src\MaximalBastion\MaximalBastion.csproj -c Release
```

A Release build creates `src\MaximalBastion\bin\Release\net10.0\MaximalBastion.exe`.

Create a self-contained Windows x64 package with:

```powershell
dotnet restore MaximalBastion.sln -r win-x64 --disable-build-servers
powershell -ExecutionPolicy Bypass -File scripts\publish-windows.ps1
```

The published application is `.build\releases\windows\MaximalBastion.exe`, and the distributable archive is `.build\releases\MaximalBastion-0.1.0-Windows.zip`.

### Browser build

Install the WebAssembly build tools once for optimized Release packages:

```powershell
dotnet workload install wasm-tools
```

Run the solo WebAssembly version locally with:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\serve-browser.ps1
```

Open `http://127.0.0.1:5080/`. This command uses a non-AOT Debug build for quick local iteration. Use the optimized release below for playing and measuring frame rates. The browser build must be served over HTTP or HTTPS; opening `index.html` directly from the filesystem is not supported by WebAssembly asset loading.

To test the optimized AOT release locally, run:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\serve-browser.ps1 -Publish
```

Full effects use a shared prebuilt primitive atlas to batch WebGL draws and avoid generating ring textures during combat. Browser acceleration, CPU/GPU speed, output resolution, and background load still affect the achievable frame rate. Developer frame timings are available through `maximalBastion.diagnostics.read()` in the browser console; measure with the tab visible, after loading finishes, and without a build running.

The command reuses the optimized release while its source files are unchanged and rebuilds it when necessary. Add `-Rebuild` to force a fresh package. Release publishing performs WebAssembly ahead-of-time compilation and can take several minutes. Use the command without `-Publish` during normal development.

Create a static browser package with:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish-browser.ps1
```

The script writes the static site to `.build\releases\browser` and creates `.build\releases\MaximalBastion-0.1.0-Browser.zip`. The archive has `index.html` at its root and can be uploaded as an HTML game to a static host such as itch.io. Browser saves, records, and settings are retained in browser storage for the site origin and are separate from the Windows files under `%LocalAppData%`. They persist across ordinary browser sessions, but do not transfer between browsers, devices, or different host origins and are removed when that site's stored data is cleared.

Build both release packages with:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish-releases.ps1
```

The combined release script also creates matching release notes and SHA-256 checksums under `.build\releases`.

[Releases.json](src/MaximalBastion/ContentData/Releases.json) supplies the in-game What's New screen and [changelog](CHANGELOG.md). Keep one short player-facing sentence per version, newest first. A `null` date marks an upcoming version at the top. The latest dated version must match the build and supplies the standalone release notes. Run `powershell -ExecutionPolicy Bypass -File scripts\export-release-notes.ps1` to regenerate the changelog.

The browser build contains the complete solo campaign, Endless, Sandbox, persistence, Tower Intel, records, audio, settings, and fullscreen flow. Online co-op remains a Windows feature.

### Flutter mobile application

The mobile app shares C# gameplay, authored JSON, save schemas, statistics and battlefield rendering with the existing game. Flutter owns the adaptive phone interface: an icon-and-price tower dock, touch placement, contextual tower controls, readable upgrade comparisons, zoom, and scrollable reference screens. It bundles the runtime for offline solo play.

With Flutter and Android SDK/JDK tools installed, build a development APK from the repository root:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-mobile.ps1 -Debug
```

Omit `-Debug` to build optimized Flutter and AOT C#/WebAssembly. Output packages are under `.build/releases`. Both variants currently use development signing. The iOS project is included and requires macOS/Xcode for native compilation and device verification.

See [mobile architecture, build and verification](docs/mobile-architecture.md) for ownership boundaries, controls, native persistence, web preview, and device tests. After a shared mechanics/content edit, rebuild the runtime and mobile package; there is no Dart gameplay copy to update.

## Campaign structure

Each arena contains one 30-wave campaign on every difficulty. Waves 21–30 form the final escalation and unlock Apex tower promotions. Victory is awarded after wave 30, and Endless begins at wave 31 using the arena's wave-30 enemy lineup as its anchor.

| Arena | Base credits | Build areas | Surge Nodes | Campaign enemies |
| --- | ---: | ---: | ---: | ---: |
| Cinderworks | 400 | 8 | 0 | 2,158 |
| Rainline Heights | 390 | 9 | 0 | 2,173 |
| Prism Nullspace | 380 | 6 | 3 | 2,336 |
| Helix Reactor | 360 | 6 | 9 | 2,383 |

Surge Nodes grant focused attack-rate, range, damage, or armor-piercing bonuses. The active node is shown during placement and in Tower Intel; effective node and Signal Beacon modifiers are included in displayed stats. Node feedback uses the node's own color, while active Signal Beacon support energizes green receiving circuits on tower hardware.

### Difficulties

| Difficulty | Enemy health | Enemy speed | Starting credits | Lives | Campaign waves |
| --- | ---: | ---: | ---: | ---: | ---: |
| Easy | 94% | 99% | 100% | 20 | 30 |
| Medium | 100% | 100% | 100% | 12 | 30 |
| Hard | 106% | 101% | 100% | 6 | 30 |
| Bastion | 112% | 102% | 100% | 1 | 30 |

Tower statistics do not change with difficulty, wave number, map, or elapsed time.

### Modes

- **Standard** enables the complete roster and every tactical system.
- **Signal Gauntlet** introduces Accelerator, Restorer, Bulwark, Suppressor, and Disruptor signal enemies from the early campaign onward without bonus opening credits. Accelerators raise formation speed by 20%; Restorers repair 10% maximum health every 5 seconds; Bulwarks grant 10% maximum-health shielding every 5 seconds up to a 20% reserve; Suppressors suppress every combat tower in their pulse radius; and Disruptors pause one high-investment tower in reach every 5 seconds. The Support targeting mode prioritizes signal enemies and otherwise selects the strongest available target.
- **Core Six** restricts the roster to Needle Turret, Frost Spire, Shard Fan, Ember Coil, Breaker Cannon, and Signal Beacon with the standard opening economy.
- **Entrenched** disables Pulse Plates, Plate Forge, manual and armed Protocol controls, and selling without compensating credits. Apex towers retain their permanent self-activating Protocol system.
- **Sandbox Lab** provides unlimited resources and lives for controlled tower, upgrade, Protocol, status, enemy-rank, selectable signal-role, and campaign-wave experiments. Pulse Plates deploy freely from the Plates control or `Q`, with normal placement and field limits; Reset Test clears them. Wave signals are off by default and can be toggled before a replay; when enabled, waves use the same signal assignments as Signal Gauntlet. Standard and Elite ranks are available for every enemy family; Boss is available only for Regenerator. Sandbox sessions do not create competitive saves or run-history records.

## Towers and tactical systems

| Tower | Cost | Default target | Role |
| --- | ---: | --- | --- |
| Needle Turret | 90 | First | Efficient direct fire, ricochet, or piercing |
| Frost Spire | 140 | Fastest | Area damage and slowing |
| Shard Fan | 150 | First | Multi-shot short-range coverage |
| Watchtower | 190 | Strongest | Long-range priority damage |
| Ember Coil | 220 | Strongest | Burn pressure and splash |
| Breaker Cannon | 250 | Armored | Armor and shield counterplay |
| Signal Beacon | 300 | None | Attack-rate and range support |
| Arc Relay | 320 | First | Chained damage and control |
| Siege Mortar | 360 | First | Predictive capped splash damage |
| Prism Beam | 450 | Strongest | Durable-target pressure and Expose |

Each tower family progresses from compact T1 hardware to larger T2, specialized T3, and expanded Apex assemblies. Fitted tier lights supplement these structural silhouettes. Tower Intel contains the exact current values, preview deltas, lifetime damage/kills/control, active boosts, node state, owner in co-op, and Apex state. A colored coupler marks node coverage beneath the snapped preview. Intel shows the active node and Beacon bonuses before purchase. The dashed edge on upgrade hover shows the new reach when it differs from the current solid edge.

Pulse Plates begin with one stored charge, support up to 16 deployed plates, and carry two pulses. A direct active-wave purchase starts at 60 credits and rises by 15 for each additional direct purchase during that wave; the price resets on the next wave. Plates deal fixed area damage, stun and slow their blast, and use bounded knockback with reduced displacement against elites and bosses.

The Plate Forge costs 300 credits and creates stored Plates only while a wave is active. Its three levels improve production from 34 to 26 to 20 seconds, raise storage from 3 to 4 to 5, and add plate-damage bonuses at the later levels.

## Controls

Combat advances in 1/60-second steps on desktop, browser and mobile. At 2× the game runs twice as many steps per second. The renderer can draw between steps without changing combat outcomes.

- Left click selects, places, or activates a control. Right-click or press `Escape` to cancel placement.
- Click an enemy to keep its family, rank, signal, live defenses, and active conditions open in Intel as it moves. Click again to cycle through overlapping enemies. Gold brackets and a linked meter identify the pinned enemy. Right-click, press `Escape`, or click empty ground to clear the pin. Hover inspection is available when no enemy is selected. Placement previews retain priority.
- `1`-`0` prepares the corresponding tower.
- `Q` prepares a Pulse Plate. Placing it uses a stored plate or buys one during an active wave. Sandbox allows free deployment at any time.
- `G` prepares or selects the Plate Forge.
- `E` activates or resets the selected tower's Protocol.
- `A` arms or disarms automatic Protocol use for the selected tower. With no tower selected, it selects the armed tower. The Protocol row stays visible and shows the shared manual cooldown.
- `U` and `I` choose the upper/first and lower/second upgrade paths.
- `X` applies an eligible Apex promotion.
- `T` opens targeting in Intel. The current priority stays highlighted until you click another option or use its number key.
- `Delete` or numpad `Del` (with Num Lock on or off) sells the selected tower or Forge where selling is permitted, or removes the selected tower in Sandbox.
- `D` enables or disables a selected tower in Sandbox.
- Hover over Remaining to see how many enemies are on the field and how many are queued.
- `Space` starts/readies a wave. `S` toggles 1x/2x speed.
- `Escape` clears enemy selection or cancels placement first; otherwise it pauses solo play or requests a shared pause in co-op. `P` also pauses when placement is inactive.
- Middle click sends a co-op location ping.
- `F11` toggles borderless desktop fullscreen. `F4` toggles the debug overlay in Debug builds.

Settings can hide hotkey badges without disabling any keyboard shortcuts. Sandbox adds compact hotkeys for enemy selection, group/rank/health selection, spawning, test reset, tower clearing, campaign-wave selection, and the `L` wave-signal toggle; the active controls are shown in its interface.

Towers and the Plate Forge snap to a legal build spot within 12 logical pixels. Pulse Plates snap to an available spot on the road. The preview and tooltip move together to the spot where a click will place the defense. The footprint is green when placement is available and red when blocked. The tooltip also shows any tower node bonuses.

## Saves and records

On first use, existing settings, saves, and history from `%LocalAppData%\MinimalBastion` are copied without overwriting newer data. Browser storage and native mobile application identifiers remain stable so updates retain existing player data.

Persistent data lives under `%LocalAppData%\MaximalBastion`:

- `Saves\autosave.json` is the single rolling autosave.
- `Saves\slot-n.json` files are expandable manual slots.
- `History` stores run summaries and read-only final defense layouts.
- `settings.json` stores display, audio, effects, hotkey-badge, and auto-start preferences.
- `Logs\latest-crash.log` stores the latest unexpected top-level failure.

Save and settings writes are atomic and retain one bounded `.bak` recovery generation. Saves can be duplicated into a manual slot, including the autosave, and deleted with confirmation.

Each eligible wave clear creates a checkpoint before the next solo wave can start, even with a zero-second delay. After a defeat, **Retry Wave** restores the preceding checkpoint and waits for you to start the wave. You can adjust the defense first. Your automatic start preference applies again after the retry.

In the desktop Load menu, click a save to select it or double-click to load it. Double-clicking a co-op save continues it solo. Choose **Host Co-op** to reopen it for two players. The game records who placed each tower, and both players can control it.

Run History keeps one record per defense. Wave 30 locks in campaign medals, clear time, remaining credits and the winning tower choices. Continuing into Endless updates the latest result and inspectable field while preserving those accomplishments and the deepest wave reached. A saved or recorded victory provides evidence of the clear. Older Endless results alone cannot establish the exact wave-30 build or balance.

Records include tower contributions, economy, tactical-system use, the complete enemy field remaining at defeat and an inspectable final layout. Career tracks 28 run medals, 56 achievements and best results by profile.

## Online co-op

Online co-op uses direct TCP on port `28741` for a private two-player match. The host PC is the server; there is no matchmaking, hosted relay, automatic UPnP, or encrypted transport. Internet hosting normally requires forwarding TCP `28741` and allowing the application through the host firewall. A peer VPN such as Tailscale or ZeroTier can provide the reachable network path instead.

To play:

1. Choose **Online Co-op**.
2. The host chooses **Host Online Game**, configures the arena, difficulty, and mode, then shares the displayed address and six-character code.
3. The guest enters the host address or DNS name and code. Port `28741` is added automatically when no port is supplied.

The handshake validates the compiled build and recursive gameplay-content fingerprint. Both peers simulate deterministic fixed ticks locally while the host sequences commands and repairs divergence with bounded compressed snapshots. Shared state includes enemies, waves, credits, lives, towers, upgrades, targeting, sales, Plates, Forge, Protocols, speed, pause, and ready state. Both players may operate every tower regardless of who placed it.

If Player 2 disconnects, the host preserves and pauses the match. Rejoining with the same address and code restores the authoritative state. Co-op restart keeps the connection and initializes a fresh match; Main Menu ends the session. See [docs/co-op-architecture.md](docs/co-op-architecture.md) for protocol and synchronization details.

## Verification and balance tools

Run the complete isolated verification workflow with:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\verify.ps1
```

The script builds into `%TEMP%`, runs the deterministic regression executable, and invokes a hidden non-activating renderer under `.artifacts\verification\ui`. Visual verification uses the canonical 2560x1440 scene size and includes a 3840x2160 display-density smoke scene. It does not replace files used by a running game or send keyboard/mouse input. Use `-SkipVisuals` to omit rendering.

Capture an eight-second enemy lane at normal camera scale with:

```powershell
$env:MAXIMAL_BASTION_CROWDED_PILOT = "1"
dotnet run --project src\MaximalBastion -c Debug -- --capture-enemy-lane .artifacts\enemy-lane C
Remove-Item Env:\MAXIMAL_BASTION_CROWDED_PILOT
```

The diagnostic renders 60 Hz simulation at 30 captured frames per second, using the normal 2560x1440 scene and a 1280x720 output. Named capture variants use the same gameplay HUD policy, debuff fog, artwork, and simulation fixtures. Enemy health meters remain visible from entry. `MAXIMAL_BASTION_PILOT_PREVIEW=1` saves selected frames while still advancing every tick; `MAXIMAL_BASTION_PILOT_BODY_ONLY=1` suppresses enemy durability meters for the comparison. Use `MAXIMAL_BASTION_GROUND_CONTACTS=1` instead of the crowded-pilot flag for locomotion evidence, or `MAXIMAL_BASTION_STATE_EVIDENCE=1` for shield grants, repair pauses, overdrive, signal recipients, and lifecycle cleanup. With none of those flags, `MAXIMAL_BASTION_LANE_EVIDENCE=1` adds an ordinary authored wave and dense four-map evidence to the Brute/Runner lane; `MAXIMAL_BASTION_EVIDENCE_ONLY=1` captures that evidence directly. `MAXIMAL_BASTION_LANE_REDUCED=1` selects Reduced Effects where supported. Captures include settings, authoritative state, checksums, rendering/HUD counts, and stance-cycle identifiers. Focused hidden checks use `MAXIMAL_BASTION_STATUS_ONLY=1`, `MAXIMAL_BASTION_HUD_ONLY=1`, or `MAXIMAL_BASTION_CONSTRUCTION_ONLY=1` with `--verify-ui`; the full verification runs their gameplay-facing assertions together. Presentation alone never establishes a human recognition score.

For complete authored-wave captures, combine `MAXIMAL_BASTION_EVIDENCE_ONLY=1` with `MAXIMAL_BASTION_WAVE_EVIDENCE=1`. `MAXIMAL_BASTION_WAVE_SELECTION=ordinary|holdout|both` selects Cinderworks wave 17 / seed 1421 and Rainline wave 9 / seed 7331. Both use normal simulation speed and retain two seconds after the wave settles. `MAXIMAL_BASTION_WAVE_PREVIEW=1` saves periodic stills while recording every frame's truth. The capture metadata retains authoritative enemy conditions and rendering counts for matched comparisons.

Use `MAXIMAL_BASTION_PROFILE_EVIDENCE=1` with evidence-only mode for three warmed-up repeats of ordinary and crowded scenes in Full and Reduced Effects. It records capture-disabled, present-to-present timing with a reusable scene target, memory and effect counts. These hidden-window measurements are not GPU timestamps or interactive gameplay FPS. `MAXIMAL_BASTION_CORNERS_ONLY=1` with `--verify-ui` checks the four districts' rail joins.

`MAXIMAL_BASTION_PROFILE_LONG=1` extends the profiler to three complete ordinary-wave runs per effects mode, recording periodic memory/particle samples and identifying the settled tail separately. `MAXIMAL_BASTION_VIEWPORT_EVIDENCE=1` with evidence-only mode exports all four districts at native, enlarged, letterboxed and minimum persisted window sizes. The 320x180 limit is a display stress case; it does not establish useful text or condition readability.

Verify the mastered loudness, true-peak headroom, and dynamic range of every music asset with FFmpeg installed:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\verify-audio-mix.ps1
```

Export the live effects palette and six Sandbox combat mixes with the shipped music, including normal and accelerated late-wave and boss scenes:

```powershell
dotnet run --project tests\MaximalBastion.Tests -c Debug -- --verify-audio .artifacts\audio
```

This requires FFmpeg and writes WAVs, event traces, and voice/headroom measurements. The palette excludes unused sound-bank entries. Measurements and offline exports support an audible review; they do not establish perceived balance with the soundtrack. See [sound design](docs/audio-design.md) for the art brief, all weapon and event identities, event timing, mix limits, and the runtime audition procedure.

The effects palette uses 303 embedded finished WAVs: 228 weapon samples and 75 event/interface samples. Their recipes combine controlled procedural cores, Csound material, and selected ElevenLabs source recordings. Protocol keeps its exact short procedural harmonic signal. Prism fires discrete zaps with a brief harmonic afterglow. Normal builds and playback need no external audio tools, service access, or credentials.

With the .NET SDK, Python, and FFmpeg/FFprobe available, install the pinned authoring dependency and check the finished samples:

```powershell
python -m pip install -r scripts/audio/requirements.txt
python scripts/audio/finish-soundscape.py --check
```

The workflow exports the authoring cores, processes archived selected source material using explicit recipes, and compares the resulting WAVs without calling a generation service. Omit `--check` to write rebuilt finished assets. The separate `scripts/audio/render-materials.py --check` command verifies the 72 Csound source samples; on Windows it downloads a pinned authoring tool into ignored `.artifacts/audio-tools`. See [sound design](docs/audio-design.md#sound-sources-and-playback) for source provenance and the full authoring workflow.

Representative headless commands:

```powershell
dotnet run --project tests\MaximalBastion.Tests -c Release -- --balance
dotnet run --project tests\MaximalBastion.Tests -c Release -- --simulate --strategy Experienced --seed 1337
dotnet run --project tests\MaximalBastion.Tests -c Release -- --simulate-full --difficulty all --runs 3
dotnet run --project tests\MaximalBastion.Tests -c Release -- --simulate-full --strategy Experienced --difficulty hard --challenge all --max-wave 30 --runs 3
dotnet run --project tests\MaximalBastion.Tests -c Release -- --simulate-full --strategy Experienced --difficulty bastion --challenge all --max-wave 30 --runs 3
dotnet run --project tests\MaximalBastion.Tests -c Release -- --simulate-full --map relay_divide --max-wave 40 --runs 10
```

Reports are written under `.build\balance`. Filters include strategy, seed, run count, map, difficulty, mode, target wave, forced tower paths, checkpoint continuation, Protocol/Apex controls, Signal Gauntlet counter-pressure controls, build/footprint holds, summary output, and output path. Defeat reports include every surviving enemy group, its remaining health and shield, and enemies still queued. See [AUTONOMOUS_BALANCE.md](AUTONOMOUS_BALANCE.md) for the full harness and interpretation guidance.

## Documentation

- [CHANGELOG.md](CHANGELOG.md): concise player-facing release notes.
- [GAME_DESIGN.md](GAME_DESIGN.md): current player-facing rules, progression, and design goals.
- [TOWER_DEFENSE_DESIGN.md](TOWER_DEFENSE_DESIGN.md): current technical architecture and runtime invariants.
- [AUTONOMOUS_BALANCE.md](AUTONOMOUS_BALANCE.md): simulation harness, commands, metrics, and measured baselines.
- [BALANCE_REPORT.md](BALANCE_REPORT.md): current balance assessment and human-testing priorities.
- [STRATEGY_GUIDE.md](STRATEGY_GUIDE.md): tower roles, upgrade use cases, targeting, map planning, and expert-agent assumptions.
- [docs/co-op-architecture.md](docs/co-op-architecture.md): transport, authority, synchronization, reconnect, and co-op UI.
- [docs/tower-defense-research.md](docs/tower-defense-research.md): durable design principles used by the project.
- [docs/enemy-condition-rendering.md](docs/enemy-condition-rendering.md): condition sources, color ownership, physical cues, and visibility rules.
