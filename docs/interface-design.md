# Interface design

## Art direction: Maximal Bastion

Maximal Bastion presents a besieged municipal defense network: power, transit, fabrication, and archive infrastructure kept operational by ceramic-armored defense machines. Graphite housings and pale service armor unify the world. Cyan is operational light, amber marks thermal and kinetic equipment, violet marks focused energy, and magenta identifies hostile corruption. District palettes add local character without changing the meaning of tactical cues.

`CommandSurfaceArt.Surface` draws quiet layered graphite, edge lighting, and recessed fasteners. `Infrastructure` frames outer command surfaces with a balanced power-distribution cabinet and server rack. Enclosed cable runs connect them along the top and bottom service lanes; jacketed taps connect each module to its side bus. Nested panels and HUD surfaces use the material alone. Amber gives history and achievements an archival tone, cobalt identifies saves, and results use their outcome accent. Moving light stays on the perimeter, outside reading and action lanes. Reduced Effects freezes this presentation-only motion.

The title pairs an armored prism tower emblem with a violet diamond core with a small, widely spaced cyan Maximal overline and a large pale Bastion wordmark. Solid Oxanium lettering and shallow metal depth preserve a clear hierarchy. Mirrored light traces travel along the lower power bus; a low-amplitude core glow animates behind the stable crest. The visible name is Maximal Bastion; project names use MaximalBastion, while content IDs and browser storage keys remain stable for save compatibility.

## Typography

`UiTypography` loads bundled Barlow Semi Condensed Medium for controls, prose, tooltips, and small labels, and Oxanium SemiBold for headings, tower names, branding, and key HUD values. Mixed-case headings use pale lettering and a subtle depth shadow, contrasting with compact uppercase control labels. Display glyphs are rasterized at 96 points and normalized to the common size system, keeping the large wordmark sharp. Measurement uses the same font and normalized scale as drawing. Font binaries and SIL OFL notices ship with both desktop and browser builds; the browser loading shell references the same source assets.

The main-menu defense lanes run fixed 60 Hz simulations. Rendering advances enemies, projectiles, and effect lifetimes by the remaining fraction of the simulation tick, keeping browser frame pacing smooth without changing combat timing. The browser loading screen reuses the prism emblem SVG used for the app icon.

## Shared components

The interface uses the 1280×720 logical canvas and the same coordinate conversion as the battlefield. `ColorPalette` owns dark surfaces, ice-white text, muted secondary text, and functional accent colors. Output resolution does not change these values.

`UIManager.Presentation.cs` centralizes menu margins, heading and control text scales, surface tints, and navigation geometry. Full-screen menus use a 24-unit outer margin. `DrawMenuPanel` provides a dark surface, fine border, and corner brackets. Play, Start, and Resume have a solid gold contact, a warmer face, and larger text. Secondary actions have thin edge accents. Disabled controls use muted labels and ignore input. Hover brackets and pressed feedback respond immediately. Reduced Effects suppresses the moving accent.

`DrawSetupChoice` marks the active category tab with a tinted surface and underline. Selected maps, difficulties, and modes use a continuous cyan frame, corner brackets, and a check mark. Selection remains visible after the pointer leaves. Hotkey badges are optional through Gameplay settings.

Page titles occupy a measured band between the frame's inner edge and the first visible element below: the upper wire, map cards, category controls, or a caption. `DrawHeading` centers glyph ink bounds and the two-unit depth shadow in that band, independent of the font's line spacing or the title's descenders. Modal titles use their own panel edges and content; secondary header buttons share the band's midpoint. Infrastructure geometry supplies the wire boundary. The complete home crest, lettering, and divider are centered as one composition.

Tower Intel shows the complete upgrade path below the tower name. Sandbox places the Enable or Disable button to the right of the name. Achievements use completion insignia and progress rails. Medals place a symbol for the feat inside a hexagonal rim, with a green check on earned medals. Records distinguish absent and qualifying runs. The result overview projects the route, build regions, and color-coded tower positions beside a district seal or a breached gate.

## Navigation and information hierarchy

| Screen | Default information and primary action | Additional information |
| --- | --- | --- |
| Home | Play, Tutorials, Load, History, Settings, and Quit where supported | Decorative live defense feeds and a link to What's New |
| Tutorials | Basic Defense in three waves or Advanced Defense in two | Gold markers, player-controlled reading pauses and links to setup, the next lesson or home |
| Run setup | Map, difficulty, mode, Start | The rule summary shows the hovered difficulty or mode in cyan semibold text |
| Settings | Display, Audio, Gameplay tabs | Switches, volume sliders, Auto waves delay arrows and Reset Hints |
| Achievements | Name, completion state, progress, short requirement | Medals and Records tabs; independent pages |
| History | Map, result, difficulty, mode, wave, date | Selectable tower statistics and read-only final layout |
| Saves | Slot, map, difficulty, mode, wave, timestamp | Overwrite, duplicate, and delete controls |
| Pause | One evenly spaced column of Resume, Settings, Save, Load, Restart Wave, and Main Menu | Game time and a second click to confirm the wave number |
| Results | Outcome, run identity, key totals, continuation/retry | Statistics and battlefield inspection |
| Loading | Loading state and activity indicator | No implementation diagnostics |

Home actions use 10-unit gaps with Quit and 12-unit gaps without it. The complete column, including its drop shadows, is centered inside the wire enclosure. What's New is centered in the service strip below it. Its screen pairs each of the three most recent changelog entries with a tower, version number, and release date or an Unreleased label.

Tutorial instructions occupy the lower-left deck clear of the route. Gold outlines identify available actions and a ring marks the placement or selection point. Intel frames the tower stats or armor value discussed at a reading pause. The pause menu disables Save and Load and offers Restart Tutorial for the active lesson. The hidden renderer exercises both lessons with pointer input and captures campaign tips during full verification or with `MAXIMAL_BASTION_TUTORIAL_ONLY=1` and `--verify-ui`.

The campaign debuff tip keeps the first observed effect visible long enough to read. While the tip is current, pinning an enemy highlights its active debuffs and timers in Intel. Hover notes remain available after dismissal. Tower notes follow the selected tower's current stats and highlight newly available effects when previewing upgrades. Empty stat cells reserved for future effects do not trigger notes.

Campaign tips use the vacant Intel card. The gold Tip button beside Defenses shows the upcoming wave or topic and opens the card over a selection. Got It dismisses that topic. Placement and target selection take priority over hints.

Pause actions use a consistent width and 12-unit vertical gaps. Resume is taller than the remaining actions, with a gold accent distinct from the coral Restart Wave button. Restart Wave is disabled between waves. Sandbox Lab offers Reset Lab instead.

Play opens run setup. Selecting a map changes the route preview. Start commits the selected map, difficulty, and mode. Difficulty and Mode use 12-unit Oxanium SemiBold lettering centered in the gaps between rows. A single line above Start summarizes the rules. Hovering a difficulty or mode previews its rules in the same space. Moving away restores the selected rules.

Settings shows a switch for each binary choice. The previous and next arrows cycle the Auto waves delay through Off, 0, 3, 5, and 10 seconds. A volume drag begins on the rail or thumb with a small margin. Dragging beyond the rail reaches the corresponding endpoint.

A pale outline on the results screen marks the action Enter will activate. Tab and the arrow keys reach Statistics as well as the action row. Escape dismisses Statistics before leaving results. In History, select a tower by clicking its row or using Up and Down to see purchases, upgrades, sales, Protocol activations, and control time.

Save and retry controls convey availability. Save screens retain explicit action feedback and storage errors. Automatic checkpoint updates are silent. Deleting a record or restarting requires a second activation. While deletion is armed, Cancel replaces Back and receives focus.

## Battlefield hierarchy

Tower hover and selection trace the foundation with a thin outline and reinforced corners. Placement previews use the same corner treatment.

Hovering the locked Apex button reveals its unlock condition. Hovering Remaining separates enemies on the field from those queued. Hovering ARMED identifies the tower assigned to Auto.

Lives, credits, wave state, and enemies remaining occupy four permanent metric columns beside wave/speed/pause controls. Credit changes and lives lost appear beside their respective totals. A Forge charge adds a brief +1 beside the stored Plate count. Map, difficulty, and mode occupy three open fields to the right of Pause, with balanced outer margins and vertically centered visible text. Map names use orange for Cinderworks, blue for Rainline, violet for Prism and green for Helix. Campaign and Sandbox use the same metric positions, text sizes, and value baselines. Sandbox shows infinity symbols for lives and credits and N/A for wave. Its authored-wave selection and signal toggle sit beside the Targets sidebar heading. Pause shows the persisted simulation clock as game time, which advances with game speed and excludes paused time.

The tower catalog uses the same two-column grid in play and field inspection. Each card is 144 by 39 logical pixels, with the first row at y=228 and 44 pixels between row starts. Cards show a neutral role and, where applicable, a gold price. Only the price turns coral when funds are short. In History's Final Layout, each card shows how many towers of that type were on the field at the end of the run, including zero. Hovering a card marks every matching tower with corner brackets in its accent color. The read-only rows above the catalog show Plate deployments, Forge placement and final level when available, Protocol activations, and whether the shared Auto slot was ever armed. A dash means the record has no Auto usage data.

Selected and placement-preview towers show their complete stat grid. Each tower type has a fixed stat order based on its starting level. Initially nonzero stats come first, then initially zero stats, preserving damage, rate, range, projectile speed, and specialized-effect order within each group. Upgrades, previews, and temporary modifiers update values without moving their cells. Shield bypass follows its starting availability. Placed towers show lifetime contribution below the grid. Target priority temporarily occupies the stat area, keeping the selected tower, current priority and management actions visible.

A snapped preview uses the pad's live Beacon coverage and node bonuses for both the range ring and the stat comparison. The strongest source for each bonus wins. Hovering an upgrade that changes range adds a dashed edge at the prospective radius.

The Intel heading stays visible beneath the tower catalog. When no details are open, a small, centered hint invites the player to select or hover for details.

The Pulse Plate and Plate Forge use the same grid. Plate damage includes the current Forge bonus. The Forge shows time per plate, maximum storage slots, and its plate damage bonus. Hovering its upgrade button compares the current and next levels in place. A shorter production interval appears in green.

In modes with manual Protocols, the controls show active Protocol names and remaining duration, the shared cooldown or readiness, and whether Auto is armed. Active status uses a restrained accent and a shrinking duration strip. With no tower selected, ARMED selects the armed tower. Selecting a tower allows Auto to be armed, disarmed, or transferred. Entrenched keeps the unavailable controls in place and grays them out. Its Protocol slot shows an Apex tower's readiness, active duration, or cooldown, giving priority to the selected Apex. Tactical device and node explanations appear in Intel. Sandbox's Plates control sits beside the Towers heading and shares the normal Q shortcut.

While carrying a defense over a control, Intel prompts for a build pad or road segment. The model and tooltip appear only over the battlefield. The tooltip identifies the action, exact credit shortfall or reason the spot is blocked. For towers, Plates, and the Forge, the model and tooltip move together to the green placement footprint. A blocked preview follows the pointer with the same footprint in red. On a compatible node the tower tooltip includes its bonus. The map, difficulty, and mode remain visible. Pulse Plate and Plate Forge controls highlight the active placement. Announcements appear below the top bar in competitive play when no placement is active. Entering a game and starting waves leave the battlefield clear.

## Verification

`scripts/verify.ps1` runs deterministic tests and hidden visual captures. Interface coverage includes menu navigation, setup selection, category visibility, overview/detail transitions, Escape behavior, settings, achievements, saves and confirmations, history, pause, results, placement, tower upgrades, and battlefield cues. Rendered screenshots require inspection in addition to pixel and interaction assertions.

Each captured menu includes a raster measurement of its title's upper and lower gaps. Verification writes `heading-measurements.json`, a Markdown table, and annotated copies under `heading-guides`. Missing headings, clipped titles, and asymmetric gaps fail verification. The checks also cover the higher-resolution Settings render.
