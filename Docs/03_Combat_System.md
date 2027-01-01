# ISOTOPE — Combat System Design Specification (`03_Combat_System.md`)

**Document Status:** Production Design Spec  
**Canon Baseline:** *ISOTOPE Design & Lore Bible (V7)*  
**Target Engine / Genre:** Unity 2D URP — 2D Sci-Fi Horror Metroidvania Platformer  

---

## 1. Combat Philosophy & Core Loop

Combat in *ISOTOPE* is not a power fantasy—it is **controlled containment under lethal pressure**. You pilot **ISO-08**, a heavy, lead-and-tungsten analog bio-mechanical vessel powered by **The Paradox Core**, a harnessed fragment of **The Entropy** itself. Every shot fired, every Proton lost, and every healing cycle performed is an exercise in subatomic brinkmanship: pushing an unstable reactor hard enough to survive without letting your own molecular cohesion unbind.

### 1.1 The Four Pillars of Combat Tension

1. **Deliberate, Analog Weight:** ISO-08 is an old-world machine of pistons, lead shielding, and magnetic coils. Attacks carry recoil, windup, and commitment. Positioning, sightlines, and terrain awareness matter more than frantic button-mashing.
2. **The Ion Economy (Entropy as Fuel):** Every corrupted creature defeated sheds **Anions**, which ISO-08’s internal magnetic siphon pulls into his **Conductivity Meter** (**Ion Concentration**). That single meter governs survival (**Fusion** healing), risk (**Field Purge** core swaps), traversal (**Alpha-Emitter** thruster jumps), and lethal momentum (**The Excited State**).
3. **Hostile Healing (Fusion vs. Radioactive Decay):** Recovering a lost **Proton (P+)** requires planting your feet and holding the Stabilization key to channel **Fusion** (33% Conductivity Meter). Taking a hit mid-channel does not merely cancel the heal—it triggers **Radioactive Decay**, a violent AOE explosion that permanently shears away **one additional Proton** for the rest of the combat encounter.
4. **Aggressive Momentum (The Excited State):** Exceeding **80% Ion Concentration** pushes ISO-08 into the **Excited State** (+10% movement speed, +10% jump height, augmented melee impact), but constantly leaks ions into the atmosphere. Players must choose between spending Ions to play it safe via Fusion or staying wounded and fighting aggressively to ride the overdrive threshold.

### 1.2 The Moment-to-Moment Combat Loop

```
[ Assess Threat & Terrain ]
        │
        ▼
[ Engage with Equipped Subatomic Core + Tungsten Pile-Driver ]
        │
        ├──► Harvest Anions (Kill Drops / Gamma-Scythe Siphon / Melee / Lenz Parry)
        │           │
        │           ├──► Ion Concentration > 80%? ──► [ EXCITED STATE ]
        │           │        (+10% Move, +10% Jump, Augmented Melee, Constant Ion Leak)
        │           │        └─ Stay aggressive to sustain overdrive
        │           │
        │           └──► Protons Lost (Empty Shells)? ──► [ FUSION HEAL (33% Ion) ]
        │                    ├─ Safe window -> Fuse Empty Shell into Proton (P+)
        │                    └─ Hit during channel -> [ RADIOACTIVE DECAY ]
        │                          (Heavy AOE Blast + Permanent -1 Proton for Encounter)
        │
        └──► Wrong Core for Threat / Phase?
                    ├─ At Maintenance Workbench -> [ WORKBENCH REALIGNMENT ] (Instant, Safe, Stability Buff)
                    └─ In Combat / Wilds        -> [ FIELD PURGE SEQUENCE ] (5s Shutdown, -33% Current Ion)
```

### 1.3 Proton Cohesion Stress (Reconciling Discrete Protons with % Mitigation)

ISO-08’s vitality is tracked strictly as discrete **Protons (P+)** orbiting **The Nucleus** HUD. To support fractional damage modifiers cleanly (such as the **Alpha-Emitter Core’s** `-15% physical impact damage`) without introducing hidden RNG, each Proton possesses **100 Cohesion Units** under the hood:

* **Standard Hit:** Inflicts **100 Cohesion Stress** $\rightarrow$ immediately ejects **1 Proton** (**Ionization**).
* **Heavy Boss / Slam Hit:** Inflicts **200 Cohesion Stress** $\rightarrow$ ejects **2 Protons**.
* **Alpha-Emitter Mitigation (-15% Physical Impact):** A standard physical strike inflicts **85 Cohesion Stress**. The active Proton does not eject; instead, it visibly fractures into a sputtering **Stressed Proton** (15 Cohesion remaining). A second physical hit (or environmental chip damage) ejects it, and a heavy 200-stress physical slam is reduced to **170 Cohesion Stress**—ejecting only **1 Proton** instead of 2 and leaving the next Proton stressed.
* **Environmental Ionization (e.g., Heavy Water Marshes):** Accumulates continuous Cohesion Stress per second until a Proton reaches 0 and ejects.
* **Cathode-Ray Overload:** Overrides Cohesion Stress on any hit—taking damage while Cathode-Ray is equipped violently ejects **2 Protons** regardless of baseline impact size.

---

## 2. Complete Core Combat Breakdown: The Blaster & Subatomic Cores

ISO-08’s primary weapon is **The Blaster**, an arm-integrated particle projector that shapes entropic energy from the Paradox Core. Aiming supports **8-directional firing** (cardinal + diagonals, plus downward firing while airborne) to handle claustrophobic bunker shafts and airborne anomalies.

**Unified Blaster Control Model:**
* **Primary Fire (Tap):** Standard core discharge.
* **Charged / Secondary Projection (Hold Primary or Dedicated Alt-Fire):** Activates core-specific secondary behaviors (e.g., Cathode-Ray piercing charge, Isotope-Chamber Plasma Bubble deployment).

---

### 2.1 Core 1: The Alpha-Emitter Core (*"Heavy Tank"*)

> *Scientific Lore:* Alpha radiation consists of large, heavy particles ($^4\text{He}^{2+}$) with minimal penetration capabilities but devastating kinetic force over short distances.

* **Tactical Role:** Frontline crowd control, shield-breaker, and immovable anchor in tight corridors. Excels when cornered by aggressive melee horrors; struggles in wide vertical arenas or against distant snipers.
* **Blaster Function (Atomic Shotgun):**
  * **Projectile:** Fires a cone of **7 dense particulate pellets** across a **28° spread**.
  * **Range Profile:** Optimal lethal range **0–4.5m**; sharp kinetic falloff from **4.5–7.0m**; particles dissipate completely at **7.5m**.
  * **Firing Cadence:** **0.85s** between shots (1.18 shots/sec). Heavy pneumatic recoil pushes ISO-08 backward **0.35m** if airborne (usable for subtle air-stall positioning), while grounded shots lock ISO-08’s boots firmly into the floor.
  * **Charge / Alt-Fire (*Compressed Slug* — Hold 0.65s):** Tightens spread to **12°** and concentrates kinetic impulse (+40% stagger and +50% shield-shatter multiplier) at the same short range.
  * **Special Properties:** Massive kinetic knockback that sends lightweight horrors tumbling into walls/hazards; **shatters enemy physical and chitin shields** in 1–2 point-blank blasts.
  * **Acoustic Signature:** **Extreme.** Deafening concussive boom; immediately draws blind acoustic hunters in *The Lead-Lined Crypts*.
* **Canonical Passive Buffs (V7):**
  * Chassis density increases: ISO-08 takes **15% less damage from physical impacts** (85 Cohesion Stress per standard physical hit).
  * **Completely immune to being staggered or knocked back** by enemy attacks.
* **Canonical Passive Debuffs (V7):**
  * General movement speed is **reduced by 15%**.
  * **Initiating a jump consumes a minor portion of the Ion Concentration bar (4% Ion per jump)** to fire auxiliary stabilization thrusters.
    * *Zero-Ion Fallback ("Dry Jump"):* If Ion Concentration is below 4%, ISO-08 can still jump to prevent traversal softlocks, but the thrusters sputter—reducing jump height by **25%** and emitting a loud metallic grind.
* **Environmental Progression Gate (V7):** Heavy concussive Alpha blasts shatter **rusted, lead-shielded blast doors** blocking paths through old laboratory facilities.

---

### 2.2 Core 2: The Cathode-Ray Core (*"Glass Cannon / Speedster"*)

> *Scientific Lore:* Accelerates a volatile stream of pure electrons (Beta radiation) at extreme velocity, focused into a coherent beam.

* **Tactical Role:** Precision skirmisher, sniper, and high-mobility kiter. Rewards flawless evasion and sightline discipline; punishes a single mistake catastrophically.
* **Blaster Function (Piercing Electron Laser):**
  * **Projectile:** **Hit-scan** beam with **infinite range** (travels instantly to the first solid terrain or target along the aim vector).
  * **Uncharged Tap (*Electron Pulse*):** Fires a razor-thin blue-white beam every **0.38s** (2.63 shots/sec). Single-target hit-scan, low knockback, negligible recoil, crisp precision damage.
  * **Charged Shot (*Overdriven Cathode Lance* — Hold 0.90s):** Unleashes a thick, searing electron beam that **punches cleanly through multiple lined-up targets and thin metallic obstructions** (grates, rusted bulkheads, security glass, and lightweight metal shields). Deals **2.4x** base pulse damage and leaves a brief glowing ionized trail for 0.35s.
  * **Electrical Signature:** **Extreme.** Emits a high-voltage arc spike that instantly alerts electrical-tracking leviathans beneath the sludge in *The Heavy Water Marshes*.
* **Canonical Passive Buffs (V7):**
  * Hyper-conductive circuitry increases **baseline locomotion speed by +20%**.
  * **Slashes the cooldown of the evasion dash in half (50% reduction: 1.20s $\rightarrow$ 0.60s).**
* **Canonical Passive Debuffs (V7):**
  * High thermal overload makes the chassis fragile: when struck, ISO-08 violently loses **two Protons instead of one**.
  * The resulting **Nuclear Jitter** screen shake lasts **twice as long (2x duration)**.
* **Environmental Progression Gate (V7):** Concentrated electron streams can be fired into **dead old-world laboratory terminals from long range** to override power locks and activate ancient elevator shafts.

---

### 2.3 Core 3: The Gamma-Scythe Core (*"Damage-Over-Time / Siphon"*)

> *Scientific Lore:* Gamma rays occupy the highest-energy electromagnetic spectrum, effortlessly passing through solid matter and destabilizing atomic bonds from within.

* **Tactical Role:** Attrition specialist, stealth hunter, and Ion battery. Unmatched against shielded, wall-hiding, or acoustically sensitive enemies, and capable of fueling the Excited State without securing kills—at the severe cost of losing all healing capability.
* **Blaster Function (Silent Penetrating EM Wave):**
  * **Projectile:** Projects a **silent, invisible crescent wave** of electromagnetic energy (telegraphed to the player only by subtle air-refraction distortion and a soft Geiger-tick on the Blaster barrel).
  * **Penetration:** Passes **completely through solid terrain, cover, and organic shields** up to **11.0m**.
  * **Firing Cadence:** **0.55s** between waves (1.82 waves/sec); zero physical recoil.
  * **Damage & Status:** Deals **negligible baseline impact damage** (approx. 10% of a standard shot), but applies **1 stack of *Molecular Decay*** per wave (up to **5 stacks** per target; duration **6.0s**, refreshed on new application).
    * *Molecular Decay* melts enemy health continuously over time, scaling non-linearly at higher stacks (5 stacks = rapid structural liquefaction).
  * **Charged / Alt-Fire (*Broadband Sweep* — Hold 0.75s):** Projects a wider vertical wave (2.5x height) that applies **2 stacks** of *Molecular Decay* to every entity behind walls or shields within its arc.
  * **Acoustic Signature:** **Silent (0 dB).** Does not alert blind acoustic hunters in *The Lead-Lined Crypts*—making Gamma-Scythe the premier stealth-horror weapon.
* **Canonical Passive Buffs (V7):**
  * Afflicted enemies **continuously shed Anions while alive** (approx. **+1.8% Ion Concentration/sec per afflicted target**, scaling slightly with stack count).
  * ISO-08’s internal magnet **siphons these Anions mid-combat** to replenish his Conductivity Meter without needing to score a kill.
* **Canonical Passive Debuffs (V7):**
  * Intense gamma feedback prevents standard repairs: **the *Fusion* healing mechanic is completely disabled** while this core is equipped. (Holding the Stabilization key produces only a dead metallic buzz and a red HUD lockout glyph.)
  * The **Excited State meter drains twice as fast (2x Ion leak rate)**.
* **Environmental Progression Gate (V7):** High-frequency Gamma radiation dissolves **toxic, radioactive organic barriers** grown over doorways by entropic anomalies.

---

### 2.4 Core 4: The Isotope-Chamber Core (*"Tactical Trapper"*)

> *Scientific Lore:* Forces the Paradox Core into a volatile, controlled fission reaction, manifesting localized pockets of supercritical unstable matter.

* **Tactical Role:** Area denial, ambush planner, and high-risk room-clearer. Dominates chokepoints, multi-enemy gauntlets, and predictable boss charge lanes, but demands strict spatial discipline to avoid self-detonation.
* **Blaster Function (Plasma Bubble & Fission Blast):**
  * **Primary Tap (*Standard Blaster Round*):** Fires a fast, low-yield **Standard Ion Bolt** every **0.35s** (range **12m**). Deals modest damage on its own, serving primarily as the remote detonator for Plasma Bubbles and a tool for finishing weakened stragglers.
  * **Secondary / Hold-Release (*Plasma Bubble* — 0.45s cast, 1.10s cooldown):** Launches a slow-moving, heavy **Plasma Bubble** that drifts **3.5m** forward before decelerating to a hovering halt.
    * *Limit:* Up to **2 active Plasma Bubbles** simultaneously at baseline (launching a 3rd safely dissipates the oldest; expandable to **3 active Plasma Bubbles** via the *Delayed Breeder Fuse* Workbench Overclock in Doc 04). Lifetime: **18.0s**.
    * *Proximity Mine Behavior:* If an enemy touches or enters the bubble’s **1.2m** trigger radius, it detonates for moderate AOE damage and stagger.
    * ***Fission Blast* (Manual Detonation):** If ISO-08 shoots his own hovering Plasma Bubble with a **Standard Blaster Round**, it triggers a supercritical **Fission Blast**—a massive, room-clearing **6.5m radius** shockwave dealing devastating AOE damage, heavy armor fracture, and chain-detonating any other Plasma Bubbles within range (0.12s staggered cascade for cinematic punch).
* **Canonical Passive Buffs (V7):**
  * **Exponentially increases the radius and output of ISO-08’s *Radioactive Decay* blast** (the AOE explosion triggered when struck during a Fusion healing sequence): radius expands from **3.5m $\rightarrow$ 8.5m**, and damage output triples (**3.0x**), turning a botched heal into a catastrophic room-clearing counter-detonation.
* **Canonical Passive Debuffs (V7):**
  * **Self-Damage Vulnerability:** Triggering a **Fission Blast** within **4.0m** of ISO-08 violently ejects **1 Proton** from his nucleus (or **2 Protons** if standing directly inside the 1.8m epicenter) and triggers full Nuclear Jitter. Proximity-mine auto-detonations also deal self-damage if ISO-08 is within **2.2m**.
* **Tactical Utility:** While *Alpha*, *Cathode*, and *Gamma* hold the three primary V7 environmental progression gates, Isotope-Chamber’s Fission Blasts excel at clearing dense cluster-spawns, breaking fortified ambush rooms, and detonating volatile industrial fuel/isotope canisters scattered across ruined facilities.

---

### 2.5 Subatomic Core Quick-Reference Comparison

| Core | Playstyle | Range | Primary Threat Role | Passive Buffs (V7) | Passive Debuffs (V7) | Progression Gate (V7) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Alpha-Emitter** | Heavy Tank | Short (0–7.5m) | Knockback, shield shatter | -15% physical impact dmg; immune to stagger/knockback | -15% move speed; jumping costs Ion Concentration | Rusted lead-shielded blast doors |
| **Cathode-Ray** | Glass Cannon / Speedster | Infinite (Hit-scan) | Precision, multi-target pierce | +20% move speed; evasion dash cooldown halved (50%) | Lose **2 Protons** on hit; **2x** Nuclear Jitter duration | Dead old-world lab terminals (remote power override) |
| **Gamma-Scythe** | DoT / Siphon | Medium (11m, wall-pierce) | Bypass terrain/shields, stealth, Ion siphon | Afflicted foes shed Anions continuously while alive | **Fusion healing disabled**; Excited State drains **2x faster** | Toxic radioactive organic doorway barriers |
| **Isotope-Chamber** | Tactical Trapper | Short–Mid (Mines + 12m bolt) | Chokepoint denial, room-clearing Fission Blast | Exponentially boosts **Radioactive Decay** radius & output | Vulnerable to own **Fission Blast** (ejects own Protons) | *(Tactical combat / ambush control)* |

---

## 3. Melee, Evasion & Defensive Systems

ISO-08 is never solely dependent on ranged fire. When horrors close the distance in pitch-black bunkers or when Ion reserves run dry, ISO-08 relies on heavy analog close-quarters hardware.

### 3.1 Analog Melee Tool: The Tungsten Pile-Driver

Mounted on ISO-08’s left forearm (opposite the Blaster arm), the **Tungsten Pile-Driver** is a spring-loaded, electromagnetically assisted hydraulic ram forged from depleted-tungsten composite. It strikes with a brutal industrial *thud* and a puff of superheated air—never weightless, always tactile.

* **Directional Strikes (4-Way):**
  * **Forward Strike (2-Hit Cadence):**
    * *Strike 1 (Piston Jab):* 6f startup (100ms), 4f active, 12f recovery. Crisp forward thrust (reach: **1.9m**).
    * *Strike 2 (Hydraulic Cross-Ram):* 9f startup (150ms), 5f active, 18f recovery. Heavy follow-through (+30% damage, moderate knockback).
  * **Upward Strike (Vertical Ram):** Clears ceiling-crawlers, lunging leapers, and overhead spores (reach: **2.1m**).
  * **Downward Strike (*Kinetic Recoil Vault / Pogo*):** Performed while airborne. Driving the Pile-Driver downward onto an enemy, armored carapace, metallic hazard node, or un-detonated **Plasma Bubble** triggers a pneumatic recoil bounce—launching ISO-08 upward by **75% of normal jump height** and resetting mid-air evasion dash.
    * *Isotope-Chamber Synergy:* Pogo-striking your own Plasma Bubble does **not** detonate it; instead, it bounces ISO-08 safely upward and shoves the bubble downward/forward by **2.0m**—enabling creative vertical traversal and tactical mine-nudging.
* **Anion Extraction:** Every melee hit shears loose a small burst of **+5% Ion Concentration** directly from corrupted flesh, giving players a reliable close-range method to build meter for Fusion or sustain the Excited State.
* **Excited State Melee Augmentation (>80% Ion Concentration — V7 Canon):**
  * **+35% melee damage** and **+50% stagger/poise damage**.
  * **Ionized Shockwave:** Each Pile-Driver impact discharges a crackling amber-cyan arc extending reach by **+0.8m** and hitting clustered foes in a narrow frontal cone.
  * **Enhanced Siphon:** Melee hits extract **+8% Ion Concentration** instead of +5%, rewarding aggressive close-quarters play to outpace the Excited State’s radioactive ion leak.

### 3.2 Evasion Dash: Magnetic Slip-Step

ISO-08 fires directional lateral coils to execute a short, low-profile thruster surge along the ground or mid-air.

* **Baseline Specs (60 FPS):**
  * **Distance:** **4.2m** over **0.22s** (13 frames).
  * **Invulnerability Window (i-frames):** Frames **2–10** (**150ms** of true invulnerability against physical strikes and projectiles; does *not* bypass continuous environmental Ionization pools).
  * **Recovery:** 5 frames (83ms) before firing or dashing again; can cancel into melee on frame 12.
  * **Baseline Cooldown:** **1.20s** (resets on touching ground only after cooldown completes; mid-air dash limited to 1 per jump unless reset via Pogo Strike).
  * **Ion Cost:** **0% Ion** (free at baseline so mobility is never softlocked).
* **Core & State Modifiers:**
  * **Cathode-Ray Core (V7):** Cooldown **halved to 0.60s**; dash distance increased by **+15%** (4.8m) due to hyper-conductive circuitry.
  * **Alpha-Emitter Core:** Heavy chassis trims dash distance to **3.4m**, but ISO-08 retains **full stagger/knockback immunity** throughout startup and recovery.
  * **Excited State (>80% Ion):** Increases dash velocity by **+10%** and leaves a brief static discharge wake that lightly interrupts tiny swarmers.
* **Horror Stealth Trade-off:** The Slip-Step vents pressurized air and emits a sharp magnetic whine—audibly alerting blind acoustic hunters in *The Lead-Lined Crypts* and pinging electrical-sensing leviathans in *The Heavy Water Marshes*.

### 3.3 High-Skill Defensive Mechanic: Magnetic Polarity Repulse (*Lenz Parry*)

Rooted in **Lenz’s Law** (an induced magnetic field always opposes the motion that created it), ISO-08 can momentarily invert the polarity of his forearm coils to violently repel incoming kinetic or entropic force.

* **Input & Timing (60 FPS):**
  * **Startup:** 2 frames (33ms).
  * **Active Repulse Window:** **9 frames (150ms)** — tight enough to demand enemy read mastery and preserve horror tension.
  * **Whiff Penalty:** **22 frames (367ms)** of exposed coil-venting recovery where ISO-08 cannot dodge, shoot, or move. Missing a Repulse in a dark hallway is lethal.
* **On Successful Repulse:**
  * **Zero Proton Loss:** Completely negates incoming damage and Cohesion Stress.
  * **Kinetic Reversal:** Physical melee lunges are forcefully halted, inflicting **heavy stagger (1.2s open window)** on the attacker; entropic energy projectiles are **reflected back** along ISO-08’s aim line at 1.5x velocity.
  * **Magnetic Induction:** Instantly generates **+12% Ion Concentration** (making Lenz Parry a thrilling way to jump-start the Excited State or earn emergency Fusion charge).
  * **Hitstop & Audio:** 6-frame freeze-frame, resonant tungsten *clang* layered with a deep sub-bass electromagnetic thrum.
* **Hard Horror Limits (Unparryable Attacks):**
  * **Singularity / Reality-Tear Attacks** (e.g., *The Null Point’s* gravity inversions or spatial rifts), **continuous environmental Ionization**, and **unblockable boss grabs** (telegraphed by a dissonant crimson-violet flash and reversed-audio screech) **cannot be repulsed**. Players must read the threat and reposition.

---

## 4. Ionic Stabilization, Fusion & Excited State Mastery

### 4.1 The Nucleus (Health UI & Damage States)

* **Starting Protons:** ISO-08 begins with **5 Protons (P+)** orbiting **The Nucleus** (expandable up to **10 Protons** via **5 Proton Core Expansions** found in world exploration).
* **Ionization (Taking Damage):**
  * Ejects **1 Proton** (or **2 Protons** with Cathode-Ray), leaving a flickering, unstable **Empty Shell** in its orbital track.
  * Triggers **Nuclear Jitter**—a violent, high-frequency camera shake + brief chromatic analog distortion (0.28s baseline; **0.56s** under Cathode-Ray).
  * Grants **1.00s of post-hit invulnerability** (chassis flickers with unstable static) to prevent instant multi-frame shredding, except against continuous hazard pits which respawn ISO-08 at the last safe ledge at the cost of 1 Proton.
* **Empty Shell Vulnerability & Critical Cohesion:**
  * Every Empty Shell increases the erratic wobble of the remaining orbiting Protons and raises the background **Geiger-counter click rate** in the audio mix.
  * At **1 Proton remaining (*Critical Cohesion*)**, the Nucleus pulses deep crimson, analog HUD filaments dim slightly, and ISO-08’s internal cooling fan emits an audible distressed whine.
* **Stability Collapse (0 Protons):** Magnetic containment fails. ISO-08’s chassis locks upright for 0.6s before unbinding into a silent cloud of drifting subatomic particles (**Game Over**).

### 4.2 Ion Concentration & Anion Harvesting

* **Conductivity Meter:** Scaled **0%–100%**, displayed diegetically as a glowing analog vacuum-tube filament with an **80% Excited Threshold notch** etched into the glass.
* **Anions:** Defeated corrupted creatures burst into 3–8 glowing cyan-amber **Anion motes**. ISO-08’s magnetic siphon automatically pulls Anions within a **4.5m** radius (expanding to **6.5m** while Excited). Uncollected Anions dissipate into ambient entropy after **9.0s**.
* **Passive Siphon (Gamma-Scythe):** Enemies afflicted with *Molecular Decay* stream micro-Anions directly into ISO-08’s core from up to **12.0m** away, even through walls.

### 4.3 Fusion (Healing) & Radioactive Decay — Exact Frame & Timing Design

| Phase | Duration (60 FPS) | Mechanical State |
| :--- | :--- | :--- |
| **1. Magnetic Lock (Startup)** | **0.25s** (15f) | Player holds Stabilization key. ISO-08 plants boots, draws arms inward, and projects a faint electromagnetic cage. Releasing now cancels cleanly with 0% Ion spent. |
| **2. Active Fusion Channel** | **1.15s** (69f) | **Conductivity Meter drains progressively up to 33%** as Anions spiral into the Nucleus. ISO-08 is rooted in place and emits a rising analog capacitor hum (audible to acoustic enemies). Releasing early aborts safely (0.20s recovery), refunding unspent Ion beyond what was drained. |
| **3. Completion (Proton Fused)** | Instant + **0.15s** (9f) recovery | **Total time: 1.40s.** An Empty Shell snaps into a solid, glowing **Proton (P+)** with a warm resonant chime. |

**Interrupt Condition — *Radioactive Decay* (V7 Canon):**
* If ISO-08 takes **any damage** during **Phase 2 (Active Fusion Channel)**:
  1. The Fusion fails; the full **33% Ion Concentration** cost is lost.
  2. **Volatile AOE Blast:** An immediate shockwave erupts from ISO-08’s chassis—**3.5m radius**, **120 damage**, heavy stagger/knockback to all nearby enemies.
     * *With Isotope-Chamber Core Equipped:* Radius expands exponentially to **8.5m**, damage surges to **360**, and the blast fractures heavy enemy armor across the room.
  3. **Permanent Encounter Proton Loss:** In addition to the interrupting hit’s Ionization, **1 additional Proton is permanently sheared off for the rest of the combat encounter**. Its orbital becomes a charred, locked **Decayed Shell** (sealed with a cracked amber hazard ring) that **cannot be healed via Fusion** until the combat encounter concludes (all aggroed threats defeated, boss phase cleared, or ISO-08 rests at a Maintenance Workbench).

### 4.4 The "Excited" State (>80% Ion Concentration)

* **Activation Threshold:** Reaching **80.1%+ Ion Concentration** immediately ignites the **Excited State** (deactivates with a small hysteresis buffer at **78.0%** so the state never flickers rapidly on the boundary).
* **Canonical System Buffs (V7):**
  * **+10% movement speed** (stacks multiplicatively with core modifiers—making Excited Cathode-Ray blistering fast and Excited Alpha-Emitter noticeably more agile).
  * **+10% jump height** (opens aggressive vertical combat angles and higher Pogo clearances).
  * **Augmented melee impact** (+35% damage, +50% stagger, Ionized Shockwave reach extension, +8% Anion extraction per hit).
* **Ion Leak Pacing:**
  * **Baseline Leak Rate:** **-3.5% Ion Concentration per second** while Excited (gives ~5.7 seconds of overdrive from a full 100% bar without fresh Anions).
  * **Gamma-Scythe Leak Rate (V7):** **2x faster (-7.0% Ion Concentration per second)** — requiring active *Molecular Decay* on at least 3–4 targets (or aggressive Pile-Driver strikes) to hold the Excited State indefinitely.
* **Mastery Tension:** Because Fusion costs **33% Ion**, healing from 100% drops you to 67%—instantly extinguishing the Excited State. Skilled players learn to fight at 2–3 Protons while riding 85–100% Ion, using superior speed, jump height, and Lenz Parries to stay untouched rather than sacrificing momentum to heal.

---

## 5. Core Swap Protocol in Practice

Because each Subatomic Core radically rewires ISO-08’s stats, defenses, and progression capabilities, hot-swapping mid-swing would erase tactical identity and horror tension. Core swaps are strictly governed by V7’s **Core Swap Protocol**.

### 5.1 Workbench Realignment (Safe Swap)

* **Location:** Lead-shielded **Maintenance Workbenches** (Save Points) found in safe bunker alcoves and old-world lab stations.
* **Execution:** Instantaneous, **0% Ion cost**, completely safe. Also clears any locked **Decayed Shells** from prior Radioactive Decay events.
* **Temporary Stability Buff (*Calibrated Cohesion* — V7 Canon):**
  * Swapping (or realigning) at a Workbench wraps ISO-08’s outermost Proton in a pale-gold **Calibrated Lattice** lasting **90 seconds** (or until struck).
  * Absorbs the first **50 Cohesion Stress** of incoming damage—completely negating minor environmental chip ticks or preventing a single standard hit from immediately fracturing a Proton under Alpha-Emitter, without turning ISO-08 into an invincible tank.

### 5.2 Field Purge Sequence (Vulnerable Swap)

* **Location:** Anywhere outside a Maintenance Workbench.
* **Resource Cost (V7):** Instantly consumes **33% of ISO-08’s current Ion Concentration bar** (e.g., 90% $\rightarrow$ 60%; 60% $\rightarrow$ 40%) to flush radioactive residue from the outgoing core.
  * *Zero-Ion Safeguard:* At 0% Ion, Field Purge can still be initiated so players are never softlocked behind an environmental gate, but the un-flushed core vents a loud **Thermal Flash** that alerts nearby enemies within 14m.
* **The 5.0-Second Mechanical Shutdown Loop (V7):**
  * **0.0s – 1.0s (*Vent & Kneel*):** ISO-08 drops to one knee, magnetic shielding powers down, and hydraulic vents hiss loudly as the old core unlocks.
  * **1.0s – 3.5s (*Core Extraction & Residue Flush*):** The Ion cost is consumed; glowing radioactive vapor bleeds from ISO-08’s chest cavity. ISO-08 is **100% immobilized—unable to move, jump, dodge, parry, or fire**.
  * **3.5s – 5.0s (*Core Seating & Re-Ignition*):** The new core locks into the Paradox Core housing; analog capacitors whine back up to operating pitch; shielding snaps back online at 5.0s.
* **Interruption Rule:** Taking any damage during the 5.0-second shutdown **aborts the swap** (retaining the previous core while the 33% Ion flush remains spent) and inflicts standard Ionization + Nuclear Jitter.

### 5.3 Designing Encounters & Boss Transitions Around the Core Swap Protocol

The 5-second Field Purge is one of *ISOTOPE’s* greatest horror generators. Encounter and level design actively leverage it:

1. **Preparation Rewards:** Observing environmental clues before an arena (e.g., shattered lead doors hinting at armored brutes, long sightlines with distant power relays, or acoustic silence in *The Lead-Lined Crypts*) rewards players who realigned at the preceding Workbench—granting both the ideal core and *Calibrated Cohesion*.
2. **Mid-Fight Panic Windows:** Multi-phase bosses shift defensive profiles between phases (e.g., Phase 1 relies on heavy chitin shields favoring **Alpha-Emitter**, while Phase 2 retreats behind structural pillars and spawns organic barriers favoring **Gamma-Scythe** or **Cathode-Ray**). Players can either adapt with their current core + Pile-Driver or duck behind crumbling cover during a boss’s 6-second phase roar to gamble on a nail-biting **5-second Field Purge**.
3. **Horror Stealth Purges:** In *The Lead-Lined Crypts*, realizing you need silent **Gamma-Scythe** while holding deafening **Alpha-Emitter** forces you to tuck into a side alcove, wait for a blind acoustic hunter to shuffle past, and hold your breath as the Field Purge’s hydraulic vents hiss in the dark.

---

## 6. Enemy Interaction Matrix, Status Effects & Game Feel

### 6.1 Core-vs-Defense Interaction Matrix

| Enemy Defense / Archetype | Alpha-Emitter | Cathode-Ray | Gamma-Scythe | Isotope-Chamber | Tungsten Pile-Driver |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Unarmored / Semi-Fluid Biomass** *(e.g., Marshes Mutants)* | High burst + massive knockback | High precision DPS | Steady DoT + constant Anion farm | Devastating Fission Blast clear | Strong; high Anion extraction |
| **Heavy Armor / Chitin Shields** *(Front-facing)* | **Counters:** Shatters shields in 1–2 shots | Blocked by heavy armor (pierces thin metal only) | **Counters:** Passes completely through shields | Fission Blast cracks armor from flank/AOE | Low dmg vs. shield; Pogo vaults over |
| **Thin Metallic Cover / Lined Swarms** | Blocked by cover | **Counters:** Charged shot pierces cover & full line | **Counters:** Passes through all solid terrain | Mines control chokepoints behind cover | Blocked by cover |
| **Acoustic Blind Hunters** *(Lead-Lined Crypts)* | **Dangerous:** Loud boom triggers instant frenzy | Moderate hum; alerts on impact | **Counters:** Completely silent (0 dB) | Quiet placement; Fission Blast alerts whole wing | Moderate metallic clang |
| **Electrical-Tracking Leviathans** *(Heavy Water Marshes)* | Low electrical spike | **Dangerous:** High-voltage beam pings instantly | Low signature; safe poke | Moderate signature | Safe mechanical impact |
| **Reality / Singularity Anomalies** *(Singularity Cradle)* | Stagger immunity counters gravity shoves | Infinite range punishes floating targets | Reliable DoT through shifting geometry | Mines anchor shifting lanes | Excited Shockwave disrupts illusions |

### 6.2 Status Effects & Combat Interactions

* ***Molecular Decay* (Enemy Debuff — Gamma-Scythe):**
  * Stacks 1–5 (6.0s duration, refreshed on hit). Deals continuous percentage-scaled structural damage that ignores armor and shields.
  * Visual: Sickly Cherenkov-green/amber distortion haze rising off the creature’s silhouette; visible micro-Anions peeling off and curving toward ISO-08.
* ***Kinetic Stagger / Poise Break* (Enemy State):**
  * Triggered by Alpha-Emitter blasts, Excited Tungsten Pile-Driver strikes, Lenz Parries, or Fission Blasts.
  * Interrupts enemy attack windups, pushes them backward, and exposes weak cores for **1.0–1.5s**.
* ***Fission Blast* (AOE Event — Isotope-Chamber):**
  * 6.5m room-clearing supercritical detonation triggered by shooting a Plasma Bubble with a Standard Blaster Round.
  * Chains to nearby bubbles (0.12s delay per hop); fractures armor; ejects ISO-08’s own Protons if within 4.0m.
* ***Ionization & Nuclear Jitter* (Player Damage State):**
  * Proton ejection leaves a flickering **Empty Shell**.
  * **Nuclear Jitter:** High-frequency horizontal/vertical micro-shake + analog CRT scanline tear (0.28s baseline; **0.56s** under Cathode-Ray).
* ***Radioactive Decay* (Player Interrupted-Heal Event):**
  * 3.5m AOE blast (8.5m + 3x damage with Isotope-Chamber) + permanently locks **1 additional Proton** into a charred **Decayed Shell** for the remainder of the combat encounter.
* ***Analog Resonance Drift* (Singularity Cradle Sensor Interference):**
  * When **The Null Point** speaks directly to ISO-08’s Paradox Core in *The Singularity Cradle*, ISO-08’s analog bio-mechanical frame remains **100% immune to digital/pixel glitching**. Instead, HUD and sensor distortions manifest strictly as physical **Analog Resonance Drift**—pegging brass gauge needles, phosphor burn-in, magnetic tape warble, and plumb-line drift.

### 6.3 Game Feel, Hitstop, Audio & Diegetic HUD Telegraphing

*ISOTOPE* avoids arcade "floatiness." Every impact should feel like heavy analog machinery colliding with cosmic rot.

#### Hitstop (Freeze-Frames at 60 FPS)
* **Standard Ion Bolt / Cathode Tap / Gamma Wave:** 0–1 frame (maintains crisp ranged cadence).
* **Tungsten Pile-Driver Hit:** 3 frames (5 frames in Excited State).
* **Alpha-Emitter Point-Blank / Shield Shatter:** 5 frames.
* **Lenz Parry (Magnetic Polarity Repulse):** 6 frames + brief radial magnetic ripple shader.
* **Fission Blast / Radioactive Decay:** 7 frames on detonation onset, followed by heavy low-frequency camera roll.
* **Player Ionization (Proton Ejected):** 5 frames of stark white-amber flash before **Nuclear Jitter** kicks in.

#### Analog Audio Feedback
* **The Nucleus:** Ambient Geiger-counter clicks scale dynamically with Empty Shells (silent at full Protons $\rightarrow$ sporadic ticks at 50% $\rightarrow$ frantic staccato rattle at 1 Proton).
* **Blaster Cores:** Distinct mechanical signatures—deep pneumatic cannon thump (**Alpha**), high-voltage glass-tube crackle (**Cathode**), eerie sub-audible Geiger hum (**Gamma**), and resonant liquid-metal *bloop* into bass-heavy nuclear thunder (**Isotope-Chamber**).
* **Fusion & Field Purge:** Rising vacuum-tube pitch tells the player how close Fusion is to completion without needing to stare at the HUD; Field Purge uses unmistakable hydraulic locks and steam vents that make the 5 seconds feel agonizingly long.

#### Diegetic HUD & Chassis Telegraphing
* **The Nucleus (Top-Left):** Orbiting, glowing **Protons (P+)**; hollow flickering **Empty Shells**; cracked amber-locked **Decayed Shells**; pale-gold **Calibrated Lattice** ring after Workbench Realignment; sputtering **Stressed Proton** cracks under Alpha-Emitter mitigation.
* **Conductivity Meter (Adjacent Analog Filament):** Smoothly glowing Ion level with a physical brass **80% Excited Notch**. Crossing 80% causes the filament to arc bright cyan-white and sparks micro-lightning across ISO-08’s shoulder coils in-world.
* **Active Core Readout:** Color-coded analog dial & matching light on ISO-08’s Blaster barrel (**Amber-Orange** = Alpha, **Electric Cyan** = Cathode, **Sickly Cherenkov Green** = Gamma, **Volatile Violet-White** = Isotope-Chamber), ensuring instant readability even in the pitch-black darkness of *The Lead-Lined Crypts*.
* **Singularity Cradle HUD Distortion (*Analog Resonance Drift*):** All HUD interference in *The Singularity Cradle* is rendered as physical analog instrument drift (jittering needles, dim phosphor ghosting, and warped oscilloscope lines—never digital/pixelated glitches), which players can momentarily clear by striking the glass housing (*"Tap the Glass"*, see Doc 07).
