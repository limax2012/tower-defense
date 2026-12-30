# Maximal Bastion — Current Game Design

## Design goals

Maximal Bastion is a tactical tower-defense game about readable positioning, permanent build decisions, complementary tower roles, and adapting to deliberate enemy compositions. Its industrial presentation places a municipal defense network among besieged fabrication, transit, archive, and power districts. Mechanical silhouettes and restrained neon accents keep target priority, tower identity, range, routes, and enemy conditions legible in dense late waves.

The core campaign is intended to be learnable without being solved by one universal build. Maps, difficulty profiles, and modes change which openings, coverage patterns, and support combinations are efficient. The final ten campaign waves and Endless convert an established defense into a reinvestment and scaling problem rather than a separate match.

## Match flow

1. Choose Play, then select an arena, difficulty, and mode.
2. Place towers within the arena's build areas using the opening budget.
3. Start the next wave. Manual early calls and automatic starts chosen in advance can award 20 credits.
4. Defeat enemies before they traverse the complete route. Escapes cost lives according to enemy rank and type.
5. Between waves, add, upgrade, specialize, retarget, sell, save, or inspect Tower Intel as the selected mode permits.
6. Secure the campaign by completing all 30 waves. Wave 21 begins the final escalation and unlocks Apex promotions.
7. Continue into Endless waves beginning at 31.

Defeat occurs when lives reach zero. Victory/results preserve a read-only final layout and detailed contribution/economy/tactical statistics.

Pausing freezes gameplay timers, including the between-wave countdown, early-call bonus window, and automatic wave-start delay. They resume from their remaining time when play resumes.

## Arenas

- **Cinderworks** is the baseline route with eight broad build areas and a 400-credit opening.
- **Rainline Heights** uses long rooftop skybridges and compact crossfire opportunities. It starts at 390 credits.
- **Prism Nullspace** compresses placement into six areas around three Surge Nodes and starts at 380 credits.
- **Helix Reactor** is the most demanding arena. Its low 360-credit opening and stronger late pressure are offset by nine small specialized Surge Nodes that reward deliberate placement.

Every arena owns its complete campaign wave data. Route length, build geometry, node access, economy, enemy order, density, and scaling are balanced together rather than applying one universal wave list.

## Difficulty and modes

Difficulty changes enemy health/speed, starting credits, and lives. Every profile uses the same 30-wave campaign. Medium is the 100% combat baseline with 12 lives. Hard raises enemy health and speed with a six-life margin. Bastion raises them further and allows no breach: it begins with one life.

Modes change available decisions:

- **Standard** is the complete ruleset.
- **Signal Gauntlet** adds enemy support and disruption roles while preserving the full defensive toolset.
- **Core Six** restricts the roster to Needle, Frost, Shard, Ember, Breaker, and Beacon with the standard opening economy.
- **Entrenched** makes towers permanent and disables Plates, Forge, selling, and manual or armed Protocol activation. Apex towers retain automatic Protocol activation.
- **Sandbox Lab** exposes real combat and campaign waves in a noncompetitive test environment. Test/Reset Protocol affects only the selected tower, bypassing the shared manual cooldown without changing other towers' timers or Apex automation. Reset Test clears targets, plates, tower metrics, and Protocol timers while preserving placed towers. Pulse Plates deploy freely with normal placement and active-field limits. Wave signals are optional and off by default.

Competitive modes use the selected difficulty's opening economy without compensating credits. They never change tower damage or utility over time.

## Economy

- Enemy rewards and wave rewards fund towers, upgrades, Apex promotions, tactical devices, and emergency responses.
- Selling normally returns 60% of invested tower/Forge cost. Entrenched disables selling.
- Direct Pulse Plate purchases start at 60 credits and rise by 15 for each additional purchase in the same active wave. The price resets next wave.
- A Plate Forge exchanges a large permanent investment and remote build freedom for recurring stored Plates during active waves.
- Apex promotions provide a compact late-game credit sink beginning with the final campaign act.

The economy is intentionally tight during campaign openings. Rewards retain their full value through wave 14, are halved for waves 15–24, and are quartered from wave 25 onward. The ordinary kill-reward taper still begins after wave 10. The late campaign pressure curve accounts for those smaller reinvestment steps instead of increasing health by a visually tidy but unsupported amount. Apex and completed coverage provide compact late investments, and Endless health growth eventually outpaces a static defense.

## Tower progression

Each tower has three permanent levels:

- Level 1 establishes the base role.
- Level 2 chooses one of two doctrines.
- Level 3 chooses one of two final roles compatible with either doctrine.

This produces four complete builds per tower. Doctrines emphasize a statistical or delivery approach; final roles provide the larger mechanical identity. Upgrade previews show exact current-to-next values, including utility fields such as slow strength/duration, projectile speed, arcs, splash, Expose, Armor Break, or Beacon aura changes. Slow values show effective movement reduction under the plain SLOW heading. An upgrade that does not change that value keeps it neutral while showing its actual duration, area, range, and damage improvements.

Wave 21 unlocks one Apex promotion for completed level-three towers. Apex preserves the selected build's identity while raising its late-game ceiling. It is a permanent upgrade, remains available in Entrenched, and is recorded in saves, history layouts, and contribution data.

Each tower family has four distinct hardware stages. T1 uses a compact functional assembly; T2 adds specialized weapon supports; T3 gains advanced emitters, armor, or capacitor banks; Apex has a larger final assembly with a distinctive silhouette. Shots, beams, impacts, and Beacon broadcasts follow the same progression while retaining the family's color and weapon identity. Tier differences remain visible with Reduced Effects enabled.

## Tower roles

- **Needle Turret:** low-cost direct coverage; develops ricochet or piercing pressure.
- **Frost Spire:** area slow and damage; defaults to Fastest so it spreads control efficiently. Its crystal and coolant assembly rotate together at a steady speed, with discharge centered on the crystal.
- **Shard Fan:** short-range multi-projectile coverage against groups. An exposed central aperture launches guided plasma shards in any direction, with three radial focusing assemblies evolving into paired petals at higher tiers. The assembly turns at a steady speed independent of its targets. The core flashes at discharge, and brief filaments follow the actual departing shots. Targeting and projectile travel begin at the tower center.
- **Watchtower:** long-range priority damage and remote coverage.
- **Ember Coil:** persistent burn, with paths for faster application, intensity, area spread, or armor interaction.
- **Breaker Cannon:** armored/shielded target counter with heavy-hit and wider break options.
- **Signal Beacon:** non-targeting aura support. Overlapping Beacons use the strongest applicable bonus rather than stacking identical effects.
- **Arc Relay:** chained damage and control; gains value from groups and slowed targets without making that synergy mandatory.
- **Siege Mortar:** predictive long-range area fire. It uses current target movement at launch and bounded impact caps to prevent unbounded packed-wave damage. Its concentric launch assembly turns slowly at a constant speed, independently of the selected target.
- **Prism Beam:** sustained durable-target pressure and Expose support.

Targeting remains a player-controlled tactical layer. Signal Gauntlet adds Support, which prioritizes its signal enemies; Sandbox also exposes it for controlled signal tests. The general modes weight route progress, health, distance, speed, or armor. A targeting choice opens a menu and does not change until the replacement is confirmed.

## Protocols and automatic activation

Every tower has a named temporary Protocol with a defined duration, cooldown, effects, and automatic trigger. Manual activation rewards timing; automation reduces repetitive input and selects only one armed tower at a time. Automatic conditions reflect the tower's role, such as enemy density, armored pressure, engaged supported towers, or elite/boss presence.

Every tower's rails, emitters, and cooling assemblies carry operational lighting in its weapon palette. Localized light responds to firing, while active Protocols intensify the machinery and surround it with a luminous energy field. Short family-specific flows distinguish inward charge, swirling frost, outward heat and pressure, electrical branches, optical refraction, and transmitted signals. Fields appear promptly, remain strong throughout the active duration, and fade at expiration. Separate green receiver contacts identify active Signal Beacon support. Surge Node coverage is identified by node-colored receiving couplers during placement and by its named source in Tower Intel; placed towers do not carry an additional node marker. An attached controller marks the tower armed for automatic Protocol activation: three chasing lights indicate waiting, and a steady ON display identifies the active Protocol duration. These states remain separate from tower level, selection, and placement feedback. Reduced Effects retains powered hardware and active Protocol fields at a fixed decorative phase. In Entrenched, the Protocol slot displays Apex readiness, active duration, or cooldown.

Protocol ignition releases short, uneven energy discharges in the tower's weapon palette. Area Protocols propagate through their authored burst radius, with frost fragments, electrical branches, refracted light, heat, or pressure suited to the weapon. Protocols without an area burst use a compact release or inward charge around the machine. The brief ignition and sustained field are separate visual states; neither changes the Protocol's damage, targeting, or timing.

## Tactical devices

Pulse Plates snap to legal route positions and trigger twice. They deal fixed area damage, stun, slow, and bounded knockback. A per-enemy push grace and reduced elite/boss displacement prevent plate chains from becoming permanent route denial. The deployed field is capped at 16. The Plate button shows the field count alongside stored stock or the price of one Plate during a wave. Storage capacity appears once a Forge is built. The button and its Q shortcut start placement only when a Plate is available and the field has room.

The Plate Forge produces stored Plates only while enemies are being fought. Its levels improve cadence and storage and later strengthen plate damage. This prevents downtime waiting from generating free inventory.

## Enemies and statuses

Five enemy families cover light, fast, armored, shielding, and regenerating pressure. Their visible size order is Runner, Crawler, Brute, Aegis, Regenerator. Graphite armor and recessed magenta reactors connect the family designs. Runner uses interceptor propulsion; Crawler has four legs, Brute six, Aegis eight, and Regenerator a symmetric tracked chassis. Elites reinforce each family's machinery. Regenerator alone has a Boss rank, the Bastion Core; Sandbox rank choices follow this same roster. At half health, Boss overdrive opens protective components and brightens the core. The Bastion Core lifts paired rear exhaust shutters, with narrow magenta flow directed straight behind the chassis and a brief cyan contour flash when its shield refills. Walking contacts stay planted while supporting the body and return through controlled shallow swings. Turning steps shorten gradually and stay inside the road deck. Actual travel drives feet and track motion, including Slow, Stun, and resume. Campaign waves combine profiles and rank pressure per arena.

Enemy Intel states the exact rank-adjusted escape penalty as `BREACH PENALTY: N LIFE/LIVES`. Standard Crawler, Runner, and Brute cost one life; Aegis costs three and Regenerator five. Elite adds one to its family's cost; Boss costs at least ten. Health and speed multipliers do not change this penalty.

Signal Gauntlet adds visible signal roles to ordinary enemies:

- **Accelerator:** increases nearby enemy speed by 20% while the signal enemy remains in formation range.
- **Restorer:** repairs nearby enemies for 10% of maximum health every 5 seconds.
- **Bulwark:** grants nearby shields equal to 10% of maximum health every 5 seconds, up to a 20% shield reserve.
- **Suppressor:** reduces the attack rate and damage of every combat tower in its pulse radius for a short duration; affected towers display `SUPPRESSED`.
- **Disruptor:** every five seconds, pauses the highest-investment tower in reach. Rank increases its single-target pause and reach; a recovery lockout prevents multiple Disruptors from repeatedly disabling the same tower at once.

Each arena owns its campaign wave composition. Difficulty profiles scale that same enemy lineup, while Signal Gauntlet deterministically assigns signal roles: Accelerator appears on wave 2, Restorer on wave 3, Bulwark on wave 4, Suppressor on wave 5, and later formations alternate signal enemies. Wave 20 narrows the ordinary formation to one Restorer and one Suppressor around its boss Disruptor; other elite or boss groups use Disruptor. Sandbox wave replays can enable these assignments for unlimited-resource formation tests; manual Sandbox spawning remains the controlled way to isolate any enemy, rank, health scale, or signal role.

Shield is a separate temporary durability pool above health. Every family displays shield light whenever its shield pool is positive, independently of signal role. Aegis has an authored shield; Bulwark signals can grant shields to nearby recipients from any family. Ordinary hits remove raw shield before armor mitigation is evaluated; shield-bypassing attacks skip that pool and damage health through the normal armor calculation.

Slow reduces movement by at most 60%; additional slow strength above that cap does not reduce speed further. Slow uses one shared timer and retains the stronger of its active magnitude and each incoming application. An application sets the remaining duration to the greater of the current remaining time and its incoming duration; durations do not add together. Weaker hits can therefore maintain a stronger Slow while it remains active. Elite and Boss status durations are reduced to 70% and 40%, respectively. Deep Chill Permafrost already reaches the slow cap before Apex; its Apex still improves duration, splash radius, range, damage and firing rate, and enables an independent automatic Protocol.

Burn retains one timed application per source, with at most two sources dealing damage at once. Each simulation update ranks sources by `max(0, storedDps - max(0, effectiveArmor - armorPierce) / tickInterval)` and selects the highest two. Effective armor includes current Armor Break and burning's single 2-point armor reduction. Shields and Expose do not affect selection. Equal scores favor higher stored burn DPS, then the lower source ID. Actual ticks still resolve shields and Expose normally.

Every retained burn's duration counts down; only selected sources advance their tick phases. Other sources can take over if selected burns expire or effective armor changes. Reapplying the same source refreshes its duration, replaces its damage and pierce, and preserves its tick phase.

Signal enemies identify their capability through their existing gem: white for Accelerator, green for Restorer, blue for Bulwark, orange for Suppressor, and saturated purple for Disruptor. Each complete carrier body renders above ordinary enemies and combat effects; overlapping carriers occlude one another normally, including their gems. The three support sources expose their true application radii with restrained colored outlines. Successful transfers produce brief source and recipient feedback. Disruption dims a tower's powered parts and interrupts its conductors with purple fault contacts; core, diamond transmission, receiving tower, and status label share that color. Disruption purple is more saturated than Prism's lighter lavender violet. Suppressor sends orange radio wavefronts to affected receivers.

Burn, Slow, Armor Break, and Expose appear as soft colored fog regions over the chassis. The cloud drifts gently, fades in when the first debuff arrives, and dissipates after the last expires. Fixed color partitions change without rotating or reshaping the cloud. Their colors match the relevant tower families. Stun has a short electrical state with fine Arc-blue branches, sparks, and restrained chassis vibration over grounded feet or tracks. Native regeneration and speed buffs do not add recipient fog or asymmetric body animations. An actively repairing Regenerator softly pulses the existing octagonal metal frame immediately around its jewel in green beneath the debuff fog. The gem retains its signal color. The frame returns to its ordinary metal color immediately during the one-second damage pause or at full health; Reduced Effects holds them steady while repair is active, and resting Intel portraits omit the pulse.

Hovering shows current condition names, durations, and magnitudes; clicking an enemy pins its live Intel panel. Its portrait uses a symmetrical resting stance independently of battlefield motion. Every visible enemy has a health meter with a two-pixel fill inside a closed frame; shields have a separate one-pixel fill. Hovering leaves their dimensions unchanged. The shield shell remains whole while reserve exists, reacts to impacts, and collapses when broken. Reduced Effects retains steady fog regions, signal identity, quiet electrical contacts, shields, and grounded movement. Damage resolution applies armor, shields, pierce, rank modifiers, Expose, Armor Break, burn, splash caps, and source attribution deterministically.

## Campaign and Endless

Waves 1–30 form the campaign on every difficulty. Waves 21–30 are the final arena-specific escalation, unlock Apex investment, and build toward a demanding wave-30 capstone. Endless begins at wave 31 and rotates balanced, runner, armored, regenerator, and boss themes.

Endless health follows accelerating growth, while count, speed, cadence, and spawn delay use performance-minded caps/floors. The goal is escalating durability and composition pressure without allowing unit count alone to overwhelm rendering.

## Persistence and metagame

The game maintains one rolling autosave and expandable manual slots. Manual slots can be duplicated or deleted. A completed wave is saved before the next automatic start at every delay (0, 3, 5 or 10 seconds).

During an active campaign or Endless wave, Restart Wave in the pause menu returns to the preceding checkpoint and keeps the selected speed. All changes since the checkpoint are undone, including tower placements and the early-call bonus. Wave 1 uses the opening setup. Restart Wave and the post-defeat Retry Wave both leave the build window open until the player starts the wave.

Run History is independent from saves. The first recorded campaign victory fixes the achievements earned with the wave-30 defenses, lives, time and credits after rewards. The same run can earn further Endless milestones. A later breach, sale or retry changes the latest report while the career retains the accomplishment.

Tower Intel exposes complete current statistics and exact upgrade comparisons when selecting or placing a tower. Mode and difficulty descriptions appear in run setup. Medals reward notable single-run constraints and outcomes; achievements combine progression, repeated accomplishments, profile clears, and long-term records so the player retains visible goals after learning the campaign.

## Presentation

The main menu has one primary Play action and two live defense feeds. Play opens a single setup screen with illustrated map cards, difficulty, mode, and a Start button. Selecting a map only changes the setup selection. Menus share a layered command-deck environment, restrained cyan selection accents, clear primary actions, and compact labels. Peripheral furnace banks, linked decks, virtual planes, and reactor rings connect the interface to all four districts. Moving edge signals and slow holographic rotation add atmosphere. Reduced Effects freezes decorative motion. Hovering over a difficulty or mode previews its rules. Cyan borders and corner brackets mark the selected options.

The Tutorials menu offers two independent lessons on Cinderworks with Easy and Standard rules. In Basic Defense, the first wave lets players see overlapping fire before upgrading the Needle and activating Rapid Cycle. The second introduces specialization and pauses at the first Pulse Plate discharge. The third pauses when the armed Needle activates Rapid Cycle automatically. Touch practice uses the opening campaign wave through manual Protocol activation.

Advanced Defense opens with a fully deployed basic Needle and Piercing Rail facing one Brute. A single combat pause lets players inspect Armor and Pierce separately. Before wave two, players add a Breaker Cannon, inspect its built-in Pierce and assign Armored to the Rail while keeping the basic Needle on First.

The second wave runs uninterrupted at reduced enemy speed. Each of two Brutes gets a head start on a Runner. All three towers engage the Brute before the Runner overtakes it. Labels above the towers show the basic Needle switching to the leader while the Rail and Breaker continue firing at the Brute. Players control reading pauses and start each wave themselves. Practice leaves saves, history and career progress untouched.

The campaign debuff tip describes the first effect observed on an enemy. Intel explains active effects on pinned enemies and the relevant stats on selected towers. Upgrade and Protocol notes distinguish the source of an effect. For example, the Breaker Cannon starts with Pierce, Breach Order applies Armor Break to nearby enemies, and either Breaker specialization adds Armor Break to regular hits.

Campaign tips give advance notice of the first Runners, Brutes, Aegis units, Regenerators and boss on the selected map. Other tips explain Surge Nodes, Signal Gauntlet targeting, refunds, Plate costs and Forge production, enemy effects and the Apex unlock. They use idle Intel space and a button beside Defenses. Reading a tip leaves combat running. Players can dismiss individual topics, reset them or turn off campaign hints in Gameplay settings.

The HUD keeps lives, credits, wave state, and run controls visible. Tower and tactical information appears on selection or hover. Selected and placement-preview towers show complete current statistics. Upgrade comparisons use the same grid, and placed towers always show lifetime contribution beneath it. Wave hover reveals secondary wave information. Placement guidance takes priority over announcements. Results offer overview and statistics views. History lists run identity and outcome, with statistics and final layouts on a separate detail screen. Save rows show slot, map, difficulty, wave, and timestamp. Settings and career screens divide their information into tabs. Escape closes an expanded detail layer before leaving its screen. See [interface design](docs/interface-design.md).

The simulation uses a 1280×720 logical canvas rendered internally at 2560×1440 and fitted into a clipped 16:9 viewport. Palette constants are independent from scaling. Four cyberpunk environments share clear route edges, bracketed build surfaces, and dark tactical panels with ice-white text. Cinderworks uses copper furnace machinery and grated work decks; Rainline Heights uses rain-slick utility decks and raised causeways above an automated cooling and data complex; Prism Nullspace uses violet hard-light lanes and suspended armored archives; Helix Reactor uses green containment rings and coolant channels. Ceramic armor and graphite chassis unify the machines. Cyan marks precision and control hardware; amber marks kinetic and thermal weapons; violet marks focused beam hardware; green marks support; magenta identifies hostile machine optics.

Twin-barrel sentries, long railguns, spread launchers, cryo rotors, thermal coils, capacitor relays, mortar apertures, prism emitters, and holographic beacons share a modular armored chassis. Enemies use walking legs, swept drone hulls, armor, and illuminated optics. Directional weapons track targets. Shard, Frost, and Mortar assemblies turn continuously around centered emitters. Recoil, beam cores and trails trace each shot.

At both 1× and 2× speed, a hit lights the enemy's armor in the tower's color. Darts and lances throw piercing sparks. Shard Fan cuts a glowing slash for each pellet. Several hits on one enemy heat the same patch of armor. Frost Spire's icy charge flares on contact and releases mist that thins toward the edge of the slowing area. Ember Coil scatters cinders in every direction. Breaker Cannon chips the struck hull. Its specialized rounds send a gold shockwave through nearby armor. Mortar bursts drive debris through a chartreuse pressure cloud. Arc Relay connects enemies with short, rapidly shifting blue-white bolts. Violet reflections split across the Prism beam. Pulse Plates release irregular pockets of light. Signal Beacon pulses appear on supported towers.

Destroyed enemies shed metal debris. Escape feedback contracts inward, and completed Forge charges draw energy toward the machine. Rising embers, rain and distant air traffic, floating data crystals, and rotating reactor rings give each location its own ambient motion. Fitted foundation lighting, translucent hardware placement previews, and brief credit-change readouts provide interaction feedback. Range boundaries use thin continuous lines. Surge Nodes appear as embedded relay devices. Compact receiving couplers beneath placement previews inherit each covering node's color without connection lines. Tower Intel names the active node and distinguishes it from green Beacon support. Reduced Effects freezes environmental animation and simplifies combat bursts while preserving their direction and weapon identity. Range, status, placement, and node cues retain priority in dense waves.

## Balance intent

- Campaign openings should reward route understanding and efficient coverage.
- No tower or complete upgrade path should be mandatory across every arena.
- Support and control should be measured alongside direct damage, not judged only by kills.
- Long range pays for coverage but should not dominate well-positioned short-range towers.
- Surge Nodes are an arena resource, not a free global multiplier; their small footprints should force tradeoffs.
- Bastion is a premier challenge, while Easy and Medium provide room to learn systems.
- Bot completion rates compare configurations and detect regressions; they are not direct forecasts of expert human success.

Measured baselines and known interpretation limits are maintained in [AUTONOMOUS_BALANCE.md](AUTONOMOUS_BALANCE.md) and [BALANCE_REPORT.md](BALANCE_REPORT.md).
