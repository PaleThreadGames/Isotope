# Zone 1: Enclave Zero — The Maker's Foundry (Level Design Document)

> **Canon References:** [05_World_and_Areas.md](file:///d:/projects/PaleThreadGames/games/Isotope/Docs/05_World_and_Areas.md) (Zone 1), [00_QC_Audit_Report.md](file:///d:/projects/PaleThreadGames/games/Isotope/Docs/00_QC_Audit_Report.md) (Unified Canon §2.1–2.4)  
> **Player Physics Reference:** [PlayerController.cs](file:///d:/projects/PaleThreadGames/games/Isotope/Assets/Scripts/Player/PlayerController.cs), [Physics2DSettings.asset](file:///d:/projects/PaleThreadGames/games/Isotope/ProjectSettings/Physics2DSettings.asset)  
> **Scene Builder:** [Zone1SceneBuilder.cs](file:///d:/projects/PaleThreadGames/games/Isotope/Assets/Scripts/Editor/Zone1SceneBuilder.cs)

---

## 1. Player Movement & Platforming Metrics

All room dimensions, ledge heights, and pit gaps are derived directly from `PlayerController.cs` and `Physics2DSettings` (`gravity = -30 u/s²`, `gravityScale = 1`, player collider `0.64 × 1.38` units, `Ground` = Layer 6):

| Metric | Formula / Source | Theoretical Max | Safe Design Envelope |
| :--- | :--- | :---: | :---: |
| **Horizontal Run Speed** | `moveSpeed = 8 u/s` | `8.0 u/s` | `8.0 u/s` |
| **Single Jump Height** | $v_y = 12 \Rightarrow \frac{12^2}{2 \times 30}$ | `2.40 u` | `≤ 2.00 u` |
| **Single Jump Gap (Flat)** | $t = \frac{24}{30} = 0.80\text{ s} \Rightarrow 8 \times 0.80$ | `6.40 u` | `3.00 – 5.00 u` |
| **Double Jump Height** | $2.40 + \frac{11^2}{60}$ | `4.42 u` | `2.50 – 3.80 u` |
| **Double Jump Gap (Flat)** | $t \approx 1.31\text{ s} \Rightarrow 8 \times 1.31$ | `10.48 u` | `6.00 – 9.00 u` |
| **Magnetic Slip-Step (Dash)** | `dashForce = 24`, `dashDuration = 0.2 s` | `4.80 u` | `4.00 – 4.50 u` |
| **Double Jump + Dash Gap** | Combined air reach + `0.1 s` coyote time | `15.28 u` | `10.00 – 13.00 u` |

---

## 2. Macro Spatial Flow

Enclave Zero progresses left-to-right from safe sanctuary to outer industrial hazards, culminating in the vertical **Four-Way Junction** atrium:

```text
[Room 1: Paradox Cradle] ──> [Room 2: Maker's Bench] ──> [Room 3: Hall of Failures]
                                                                 │
                                                                 ▼
[Room 6: Four-Way Junction] <── [Room 5: Freight Approach] <── [Room 4: Turbine Wing]
   ├── West Hatch (Open) ─────────> Lead-Lined Crypts
   ├── South Freight Drop (Open) ─> Sub-Rail Arteries
   ├── Upper Shaft (Alpha Seal) ──> Condenser Spires
   └── East Bio-Lock (Alpha+Gamma)> Isotopic Conservatory
```

---

## 3. Room-by-Room Level Design

### Room 1: The Paradox Cradle *(Awakening & Safe Onboarding)*
- **Bounds:** `X: -28 to -8` (`20 u` wide) × `Y: 0 to 12` (`12 u` tall).
- **Atmosphere:** Cool cyan glow (`#3BF0FF`) from the central Paradox Containment Cradle cutting through oiled gunmetal grey (`#2E3338`) and warm tungsten-amber (`#E89A3C`) perimeter worklamps.
- **Landmarks:**
  - **The Paradox Cradle Table** (`X = -20, Y = 0`): Awakening spawn (`SceneEntrance`: `EnclaveZero_Start` at `X = -20, Y = 1.2`).
  - **Coiled Copper Electromagnets:** Flanking containment pylons at `X = -23` and `X = -17`.
  - **Scorched Blast-Ring:** Floor decal/marker centered at `X = -20, Y = 0` where Dr. Aris Thorne first caged the entropic node.
  - **Overhead Sealed Drafting Room** (`X: -22 to -14, Y: 12 to 18`): Visible dead crane terminal above the ceiling grate (future Cathode-Ray Core backtrack landmark; sealed for now).
- **Platforming & Onboarding:**
  - Safe zero-enemy space.
  - A single `1.6 u` step-up maintenance block at `X = -13, Y = 0 to 1.6` (`3 u` wide) teaches the **Single Jump** (`1.6 u < 2.4 u` max) before stepping through the `5 u`-tall East doorway (`X = -8`).

---

### Room 2: The Maker's Bench & Workshop *(Hub & Safe Zone)*
- **Bounds:** `X: -8 to 14` (`22 u` wide) × `Y: 0 to 12` (`12 u` tall).
- **Atmosphere:** Warm tungsten-amber `Point Light 2D` (`#E89A3C`) pooling over the central workbench, steady diesel-analog generator hum.
- **Landmarks:**
  - **Maintenance Workbench #1 ("The Maker's Bench")** at `X = 2, Y = 0` (`MaintenanceWorkbench` trigger). Entering the zone logs safe-zone status and allows inspecting Thorne's schematic board (no upgrade menu in Zone 1).
  - **Analog Schematic Board** at `X = 6, Y = 2.5`: Diegetic wall board displaying ISO-08's baseline chassis.
  - **Chalk-White Subatomic Equations** at `X = -3, Y = 3.0`: Scrawled across the concrete bulkhead.
- **Enemies:** None (safe refuge).

---

### Room 3: The Hall of Failures *(Lore Gallery & Verticality Intro)*
- **Bounds:** `X: 14 to 42` (`28 u` wide) × `Y: 0 to 12` (`12 u` tall).
- **Canon Rule:** Houses **empty test-rigs, chalk-annotated blueprints, and salvaged casing scraps** of `ISO-01` through `ISO-07`. **Strictly NO final corpses** (per Unified Canon §2.2).
- **Landmarks:**
  - **7 Alcoved Test-Rig Bays** spaced every `3.2 u` from `X = 17.5` to `X = 36.7` (`ISO-01` *"The Cold Frame"* through `ISO-07` *"The Hollow Meridian"*).
  - **Cracked Furnace Floor** at `X = 28, Y = 0`: Visual landmark for future Isotope-Chamber Fission Blast backtrack (Slag-Pit Vault).
- **Platforming:**
  - **Crate Step** at `X = 17.5, Y = 1.6` (`2 u` wide) -> **One-Way Catwalk** (`OneWayCatwalk`) spanning `X = 20 to 36` at `Y = 3.2`.
  - Teaches **Double Jump** (`3.2 u` from floor `Y = 0`, well within `4.42 u` max) and **Drop-Through** (`Down + Jump` or crouch) on `OneWayCatwalk`.
- **Enemies:** 1 introductory **Slag-Husk** patrolling the far-east threshold (`X = 42.0`) leading into the outer Turbine Maintenance Wing.

---

### Room 4: Outer Perimeter / Turbine Maintenance Wing *(Brownout Hazard & First Combat)*
- **Bounds:** `X: 42 to 82` (`40 u` wide) × `Y: -4 to 14` (`18 u` tall).
- **Signature Hazard — 45-Second Brownout Cycle (`BrownoutCycleController`):**
  - **Normal Power (30 s):** Outer-wing `Light2D` sources glow warm tungsten-amber (`#E89A3C`).
  - **Brownout State (15 s):** Backup generator trips, firing `OnBrownoutStarted` and shifting lights to emergency red (`#FF2A2A`). Dormant scavengers stir from vents; `OnPowerRestored` fires at `45 s`.
- **Platforming Metrics (Collapsed Conduit Pit at `Y = -4`):**
  1. **Entry Ledge (`X = 42 to 48, Y = 0`) → Platform A (`X = 51 to 55, Y = 0.5`):**
     - Gap: `3.0 u` horizontal, `+0.5 u` rise. Comfortable **Single Jump** (`max 6.4 u`).
  2. **Platform A (`X = 55`) → Platform B (`X = 59.5 to 63.5, Y = 2.0`):**
     - Gap: `4.5 u` horizontal, `+1.5 u` rise. **Single Jump** or **Double Jump** safety margin.
  3. **Platform B (`X = 63.5`) → Platform C (`X = 69.5 to 73.5, Y = 1.0`):**
     - Gap: `6.0 u` horizontal, `-1.0 u` drop. **Double Jump** (`max 10.48 u`) or **Magnetic Slip-Step Dash** (`4.8 u`).
  4. **Platform C (`X = 73.5`) → Exit Ledge (`X = 77 to 82, Y = 0`):**
     - Gap: `3.5 u` horizontal, `-1.0 u` drop. **Single Jump**.
- **Enemy Placement:**
  - **Slag-Husk #1** (`X = 61.5, Y = 2.6` on Platform B): Ground scavenger; patrols `4 u` deck, aggroes during Brownout.
  - **Slag-Husk #2** (`X = 79.5, Y = 0.6` on Exit Ledge): Guards the Room 5 threshold.
  - **Cherenkov Midge-Swarm #1** (`X = 57.0, Y = 3.5`): Hovering aerial nuisance above gap A→B, encouraging mid-air Pogo or Slip-Step timing.
  - **Cherenkov Midge-Swarm #2** (`X = 66.5, Y = 3.8`): Hovering above gap B→C.

---

### Room 5: Lower Slag-Conduit & Freight Approach *(Crane Platforming & Bruiser)*
- **Bounds:** `X: 82 to 120` (`38 u` wide) × `Y: -6 to 14` (`20 u` tall).
- **Platforming & Mechanics:**
  - **Entry Ledge:** `X = 82 to 88, Y = 0`.
  - **Lower Slag-Conduit Deck:** `X = 88 to 114, Y = -4` (wide combat arena).
  - **Moving Crane Platform #1 (`MovingCranePlatform`):** Shuttles horizontally between `(91, 0.5)` and `(99, 0.5)` (`3.5 u` wide, `2.5 u/s`, `0.8 s` wait). Reachable from Entry Ledge (`3.0 u` gap).
  - **Moving Crane Platform #2 (`MovingCranePlatform`):** Shuttles diagonally/vertically between `(104, -1.0)` and `(108, 2.5)` (`3.5 u` wide, `2.2 u/s`, `0.8 s` wait).
  - **One-Way Catwalk #1 (`OneWayCatwalk`):** `X = 92 to 100, Y = -2.0` (recovery step `2.0 u` above lower floor `Y = -4`).
  - **One-Way Catwalk #2 (`OneWayCatwalk`):** `X = 102 to 112, Y = 4.0` (high freight bypass, `1.5 u` jump above Crane #2's upper waypoint).
  - **Exit Ledge:** `X = 114 to 120, Y = 0` (`2.0 u` drop from Catwalk #2, or `4.0 u` climb from lower deck via `Y = -2` catwalk + double jump).
- **Enemy Placement:**
  - **Rebar Amalgam (Bruiser)** (`X = 103.0, Y = -3.2` on Lower Freight Deck): Heavy ground enemy patrolling `X = 94 to 110`. Players can either engage it on the wide `26 u` deck or bypass overhead via Crane #1 → Crane #2 → Catwalk #2.
  - **Slag-Husk #3** (`X = 107.0, Y = 4.6` on Upper Catwalk #2): Keeps the high route active.

---

### Room 6: The Four-Way Junction *(Vertical Atrium & Canonical Exits)*
- **Bounds:** `X: 120 to 144` (`24 u` wide) × `Y: -8 to 20` (`28 u` tall).
- **Architecture:**
  - Central shaft (`X = 128 to 136`, `Y = -8 to 18`) bridged at `Y = 0` by a `OneWayCatwalk` so ISO-08 can cross or drop down to the lower sub-level.
  - Staggered `OneWayCatwalk` climb tiers at `Y = 3.5` (East), `Y = 7.0` (West), `Y = 10.5` (East), `Y = 14.0` (West/Center) — each `3.5 u` step is comfortably cleared with **Double Jump** (`max 4.42 u`).
- **4 Canonical Exits (`ZoneGateBlocker`):**
  1. **West Quarantine Hatch** (`X = 120.5, Y = -4.0`) — `GateType.Open` → *Zone 2: The Lead-Lined Crypts*.
  2. **South Freight Drop** (`X = 132.0, Y = -7.5`) — `GateType.Open` → *Zone 3: The Sub-Rail Arteries*.
  3. **Upper Emergency Shaft** (`X = 132.0, Y = 17.5`) — `GateType.AlphaBlastDoor` → *Zone 4: The Condenser Spires* (Locked until Alpha-Emitter Core).
  4. **East Bio-Lock** (`X = 143.5, Y = 3.5`) — `GateType.AlphaAndGammaSeal` → *Zone 6: The Isotopic Conservatory* (Locked until Alpha + Gamma Cores).

---

## 4. Scope Constraints Check
- **No Bosses** in Zone 1 (per Unified Canon §2.3 & task scope).
- **No Player Upgrades / Core Pickups** implemented in Zone 1 (Maintenance Workbench is a safe-zone / schematic inspection stub only).
- **No Final Corpses** of `ISO-01..07` in the Hall of Failures (empty test-rigs, blueprints, and casing scraps only).
