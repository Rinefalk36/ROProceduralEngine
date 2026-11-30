<div align="center">

# ROProceduralEngine

**Parametric 3D Procedural Liquid Rocket Engine Mod for Kerbal Space Program (1.12.x)**

*Dual-Mode Architecture: Seamless Stock KSP & Full Realism Overhaul / RSS / RP-1 / RealFuels / TestLite / Waterfall Support*

[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg)](LICENSE)
[![KSP Version](https://img.shields.io/badge/KSP-1.12.5-orange.svg)]()
[![Target](https://img.shields.io/badge/.NET-4.7.2-purple.svg)]()
[![Mode](https://img.shields.io/badge/Mode-Stock%20%7C%20RSS%2FRO%2FRP--1-success.svg)]()

</div>

---
<img width="1920" height="1080" alt="image" src="https://github.com/user-attachments/assets/f2e77215-62f4-4970-bb14-ad91cd48f640" />
Image by FakeKerman

## Table of Contents

1. [Overview](#overview)
2. [Dual-Mode Architecture: Stock KSP vs. RSS / RO / RP-1](#dual-mode-architecture-stock-ksp-vs-rss--ro--rp-1)
3. [3D Procedural Geometry & Power Cycles](#3d-procedural-geometry--power-cycles)
4. [Waterfall Dynamic Plume Integration](#waterfall-dynamic-plume-integration)
5. [RP-1 Tech Tree, Economics & Engineering Models](#rp-1-tech-tree-economics--engineering-models)
6. [Propellant Matrix (Stock & RealFuels)](#propellant-matrix-stock--realfuels)
7. [Mission Optimizer Studio](#mission-optimizer-studio)
8. [Installation](#installation)
9. [Building from Source](#building-from-source)
10. [License](#license)
11. [Acknowledgments](#acknowledgments)

---

## Overview

**ROProceduralEngine** is a parametric liquid-propellant rocket engine mod for Kerbal Space Program. Through a single procedural part (`RO_ProceduralLiquidEngine`) and an interactive **Detailed Menu** designer in the VAB/SPH, you can customize an engine's **throat diameter ($D_t$)**, **expansion ratio ($\varepsilon$)**, **nozzle contour**, **power cycle**, **chamber pressure ($P_c$)**, **mixture ratio ($O/F$)**, and **characteristic length ($L^*$)** in real time.

Every parameter change immediately updates:
* **3D Procedural Mesh:** Chamber geometry, nozzle contour, turbomachinery powerhead, feed plumbing, and gimbal actuators morph dynamically inside the editor.
* **1D Isentropic Gas Dynamics Solver:** Computes vacuum & sea-level $I_{sp}$, thrust, exit pressure ($P_e$), Summerfield flow separation, dry mass, and hardware cost.
* **Live 2D Cross-Section Preview:** Real-time CAD blueprint and plume color preview inside the Engine Designer window.

<img width="857" height="623" alt="image" src="https://github.com/user-attachments/assets/209bde72-9f9e-4563-afb6-51383c9282b5" />

---

## Dual-Mode Architecture: Stock KSP vs. RSS / RO / RP-1

[`RP1TechManager`](Source/Managers/RP1TechManager.cs) automatically detects at startup whether `RealFuels`, `RealismOverhaul`, `RP0`, or `TestLite` is installed and adapts the entire mod's behavior accordingly:

| Feature | Stock KSP Mode | RSS / RO / RP-1 Mode |
| :--- | :--- | :--- |
| **Engine Solver** | `ModuleEnginesFX` | `ModuleEnginesRF` + `ModuleEngineConfigs` |
| **Propellants** | `LiquidFuel + Oxidizer`, `MonoPropellant`, `LiquidFuel` | 17 RealFuels / CRP propellant combinations (5 categories) |
| **Ignitions** | **Unlimited** (hidden in PAW & UI) | Tech-gated (`0 = Pad-Only` .. `50x`) + exponential cost $\alpha^{n-1}$ |
| **Throttle Range** | **Full 0% – 100%** (hidden in PAW & UI) | Tech-gated minimum throttle floor (`100%` down to `10%`) |
| **Rated Burn Time** | **Unlimited** (hidden in PAW & UI) | Cooling-limited hard cap + TestLite overburn failure curve |
| **Ullage** | Disabled (`False`) | Enabled (`True`) |
| **Tech Tree** | Stock KSP R&D nodes | RP-1 R&D nodes + `ROpE_TechAndRules.cfg` |
| **Waterfall Plumes** | Active (when Waterfall is installed) | Active (propellant & $O/F$-reactive templates + GG dump stack) |

---

## 3D Procedural Geometry & Power Cycles

[`EngineGeometryBuilder`](Source/Geometry/EngineGeometryBuilder.cs) and [`EngineMaterialPalette`](Source/Geometry/EngineMaterialPalette.cs) generate zero-allocation procedural meshes (`Mesh.Clear` reuse) tailored to your selected architecture:

* **Nozzle Contours (`NozzleType`):**
  * **Bell (Rao Parabolic Bell):** High-efficiency parabolic contour with structural stiffening rings scaled by $\varepsilon$ and $P_c$, plus dark radiative niobium/carbon-carbon skirt transitions at high expansion ratios.
  * **Conical (15°):** Early-era straight 15° cone with longitudinal stiffening ribs.
  * **Annular Aerospike:** Altitude-compensating truncated plug with discrete annular thrust chambers and toroidal feed manifolds.
* **Power Cycles (`EngineCycleType`):**
  * **Pressure-Fed:** Open triangular spaceframe truss struts, spherical helium pressure regulator, and direct propellant feed lines (no turbopump).
  * **Gas Generator:** Side-mounted turbopump assembly with an open turbine exhaust dump pipe (with secondary Waterfall plume) at lower $\varepsilon$, or a wrap-around aspirator collar at vacuum $\varepsilon$.
  * **Staged Combustion:** Single large oxidizer-rich preburner tower (RD-180/191 style) for kerolox/hypergolics, or twin symmetric fuel/oxidizer preburners (RS-25/Raptor style) with hot-gas gooseneck ducts for cryogenics.
  * **Expander Cycle:** Open tubular thrust truss, horizontal high-RPM turbopump, and regenerative jacket-to-turbine return loop.

---

## Waterfall Dynamic Plume Integration

[`WaterfallIntegrationHelper`](Source/Integration/WaterfallIntegrationHelper.cs) dynamically updates `ModuleWaterfallFX` templates, nozzle-exit scaling, and secondary gas-generator exhaust plumes based on propellant chemistry and $O/F$ ratio:

* **Kerolox / RG-1 / Syntin:** Bright golden-amber exhaust with Mach diamonds.
* **Hydrolox ($LH_2/LOX$):** Translucent ice-blue / UV plume.
* **Methalox ($CH_4/LOX$):** Violet-magenta to cyan Mach diamonds.
* **Hypergolics ($UDMH/NTO$, $AZ50/NTO$, $MMH/MON3$):** Amber-peach at sea level, ghost-white in vacuum.
* **Pentaborane ($B_5H_9$):** Signature emerald-green boron-oxide flame.
* **Fluorine Oxidizers ($F_2/H_2$, $FLOX70$, $OF_2$):** High-energy electric cyan-violet plume.
* **Aluminized Slurry:** Incandescent white-gold $Al_2O_3$ particle exhaust.

---

## RP-1 Tech Tree, Economics & Engineering Models

When running with RSS/RO/RP-1, [`RP1TechManager`](Source/Managers/RP1TechManager.cs), [`EngineEconomics`](Source/Physics/EngineEconomics.cs), and [`PAWRangeController`](Source/UI/PAWRangeController.cs) enforce five coupled engineering systems:

1. **Exponential Ignition Cost & Cartridge Mass:**
   * Early `TL0` pumped engines are restricted to external pad ignition (`0` relights via `literalZeroIgnitions = True`).
   * Each additional relight adds inert spin-up gas bottle / TEA-TEB cartridge dry mass and scales hardware & RP-1 tooling costs exponentially:
     $$\text{Cost}_{\text{ignition}} = \text{BaseCost} \times \alpha^{\,n_{\text{ignitions}} - 1}$$
2. **Progressive Throttle Floor (`UI_FloatRange` Runtime Clamping):**
   * Early engines are locked to `100%` fixed thrust. As propulsion and landing nodes (`earlyLanding`, `lunarLanding`, `reusability`) unlock, the minimum throttle floor drops (`85%` → `70%` → `30%` → `10%`), clamping both the Detailed Menu and PAW sliders at runtime.
3. **Tech-Level Efficiency Curves ($\eta_{c^*}$, $\eta_F$, $P_{c,\max}$, $TWR$):**
   * Queries `ResearchAndDevelopment.GetTechnologyState(...)` live to scale characteristic velocity efficiency, nozzle thrust efficiency, chamber pressure ceiling, and turbopump/structural mass multipliers.
4. **User-Adjustable Rated Burn Time & Hard Cooling Limits:**
   * Cooling architecture enforces hard ceilings (*Solid Radiative/Ablative* max `60 s`, *Early Regenerative* max `180 s`, *Adv. Milled Regenerative* `380–1250 s+`).
   * Approaching the thermal ceiling causes asymptotic mass and cost growth and sharply shrinks `overBurnTime` on `ModuleTestLite`.
5. **Extensible Config File:**
   * All economic constants, RP-1 tech node names, and propellant unlock rules can be customized without recompiling in [`ROpE_TechAndRules.cfg`](GameData/ROProceduralEngine/Config/ROpE_TechAndRules.cfg).

---

## Propellant Matrix (Stock & RealFuels)

* **Stock KSP Mode:**
  * `LiquidFuel + Oxidizer` (standard `0.45 / 0.55` ratio)
  * `MonoPropellant`
  * `LiquidFuel` (pure liquid fuel)
* **RSS / RO Mode (17 Propellants across 5 Categories):**
  * **Hydrocarbon & Alcohol:** `Ethanol75/LOX`, `Kerolox (RP-1/LOX)`, `RG-1/LOX`, `Syntin/LOX`
  * **Hypergolic Storable:** `UDMH/NTO`, `Aerozine50/NTO`, `MMH/MON3`
  * **Cryogenic:** `Hydrolox (LH2/LOX)`, `Methalox (CH4/LOX)`
  * **Exotic Fluorine & Borane:** `FLOX70/CH4`, `F2/H2`, `OF2/RP-1`, `Pentaborane (B5H9)/LOX`, `Pentaborane (B5H9)/NTO`
  * **Monoprop & Slurry:** `HTP (H2O2)`, `Anhydrous Hydrazine (N2H4)`, `Aluminized Slurry (LH2 + Al + LOX)`

---

## Mission Optimizer Studio

[`EngineOptimizationSolver`](Source/Physics/EngineOptimizationSolver.cs) automatically tunes $\varepsilon$, $P_c$, $O/F$, and bell length for your mission profile:

* **Sea level:** Maximizes 1 atm liftoff thrust without flow separation.
* **Ascent:** Balances sea-level to vacuum performance for first-stage boosters.
* **Vacuum:** Maximizes vacuum $I_{sp}$ for upper stages and deep-space propulsion.
* **Max TWR:** Optimizes engine thrust-to-weight ratio for compact stages.
* **Reliability:** Prioritizes crewed-safe chamber pressure and TestLite burn reliability.
* **Fit SL / Fit vac:** Uses binary search on throat diameter ($D_t$) to match an exact target thrust (kN).

---

## Installation

1. Copy `GameData/ROProceduralEngine` into your KSP `GameData/` directory.
2. **Dependencies:**
   * **Stock KSP:** [ModuleManager](https://github.com/sarbian/ModuleManager) *(Waterfall is automatically supported if installed).*
   * **RSS / RO / RP-1 (Optional):** `RealFuels`, `RealismOverhaul`, `CommunityResourcePack`, `Waterfall`, `TestLite` / `RP-1`.
3. In the VAB/SPH, place **`Procedural Liquid Rocket Engine`** from the **Engines** category, right-click it, and click **`Detailed Menu`**.

---

## Building from Source

The project targets `.NET Framework 4.7.2` (`C# 7.3`) and uses reflection-based integration for RealFuels, TestLite, RP-1, and Waterfall, requiring only stock KSP 1.12.x managed assemblies:

```powershell
dotnet build ROProceduralEngine.csproj -c Release -p:KSPDir="C:\Games\KerbalSpaceProgram\English"
```

The compiled `ROProceduralEngine.dll` is automatically copied to `GameData/ROProceduralEngine/Plugins/`.

---

## License

This project is licensed under the **GNU General Public License v3.0 (GPL-3.0)** — see the [`LICENSE`](LICENSE) file for details.

---

## Acknowledgments

Developed with AI assistance from Google Gemini.
