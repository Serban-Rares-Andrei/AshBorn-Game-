# AshBorn — 3D Stylized Action RPG (Unity 6 · URP)

<p align="center">
  <img src="AshBorn_Profile_Picture.png" alt="AshBorn" width="220" />
</p>

**AshBorn** is a 3D third-person Action RPG built in **Unity 6 (`6000.7.1f1`)** with the **Universal Render Pipeline (URP)**, custom **HLSL shaders**, and a procedural **Blender-to-Unity** asset pipeline.

---

## Core Features

### 3 Playable Hero Classes & Action Combat
Switch classes and weapon styles seamlessly, each with dedicated animations, VFX, and skill trees:
- **Knight (Melee):** Heavy 3-hit axe combo, directional Dash with wind/dust bursts, Guard & timed Perfect Parry, **Whirlwind (`Q`)**, and **Leap Slam (`R`)**.
- **Archer (Ranged):** Charged bow aiming with over-the-shoulder camera zoom, dodge roll with instant-draw synergy, **Arrow Rain (`Q`)**, and **Volley (`R`)**.
- **Shadow Ninja (Stealth / Ranged):** Shuriken ammo & reload loop, Shadow Blink dash, **Ambush / Mark (`Q`)**, and **Giant Shuriken (`R`)**.

### RPG Progression, Loot & Boss Encounters
- **Skill Trees & Attributes:** Per-class skill trees, attribute allocation (`STR`, `DEX`, `AGI`, `VIT`, `PER`, `INT`, `ARC`), Essence Stones, and World Tier progression.
- **Inventory & Equipment:** Grid-based inventory, item rarities (`Normal` → `Magic` → `Rare` → `Unique` → `Mythic`), world loot drops with ground showcase animations, and treasure chests.
- **Boss & Mini-Boss Encounters:**
  - *Witch Mini-Boss* with wind gusts, flying hat minions, and the Witch's Portal Emerald quest item.
  - *Gorgoroth, Stormtusk Monarch* (Zone 1 Boss) summoned via the shattered storm portal with multi-shot intro & first-kill finale cutscenes, repeatable boss farm loop, and Sanctum Emerald progression into the Mage's Tower.

### Seamless Multi-Zone World
- **Starter Village:** Central hub with Blacksmith Forge (live fire/sparks/smoke), Training Yard (dummies & Apple Toss minigame), East Farm, Watchtower, Lake & Watermill, enterable Mage's Tower (5-slot Emerald Sanctum Altar), Dragon Skeleton Bridge, and NE Arched BridgeGate.
- **Zone 1 — Storm Hills (Lv. 1–5):** Winding S-curve highland with dynamic storm weather (`ZoneAtmosphereTrigger`), procedural lightning strikes (`StormLightningManager`), progressive enemy packs, and the Apex Storm Barrow Boss Arena.
- **Zone 2 — Frostlands (Lv. 5–15):** Vast Nordic valley (~2.8x larger than Zone 1) featuring:
  - A glacial lake with **22 calibrated jumpable lilypads** and an anchored Viking Drakkar longship.
  - Distance-progressive frost/snow splatmap (`Zone2FrostTerrainURP`) and player-following snowfall/blizzard (`Zone2AtmosphereTrigger`).
  - Viking timber gates, glowing runestones, watchtowers, flickering braziers, and wind-animated banners.
  - **Modular Circular Arena Island (`Zone2_CircularArenaIsland`):** Self-contained 40m-radius arena with a 360° mountain ring and sculpted conical underbelly built for future sky levitation.
- **360° Distant Vista Backdrop:** Seamless horizon mountain ring and river/lake continuations wrapping all playable zones with zero colliders and `0.000m` boundary seams.

---

## Technical Highlights

- **Analytical World Synchronization (`WorldHeightField`, `StormHillsHeightField`, `Zone2FrostlandsHeightField`):** Shared heightfield math keeps terrain meshes, `CharacterController` grounding, `ThirdPersonCamera` collision, and AI navigation 100% synchronized across zone seams.
- **Custom URP HLSL Shaders (`Assets/SoloLeveling/Scripts/Shaders/`):**
  - `AnimeTerrainURP.shader` & `Zone2FrostTerrainURP.shader` — Tri-planar/splat terrain blending with organic frost & snowdrift progression.
  - `StylizedWaterURP.shader` — Dual-normal flow-advected river/lake water with depth-based absorption, underwater caustics, Fresnel sky reflection, and shoreline foam.
  - `DistantVistaTerrainURP.shader` — Multi-biome horizon terrain with macro-scale anti-tiling.
  - `HeraldicClothWindURP.shader` & `GoldenHourSkyboxURP.shader` — Vertex-displaced wind banners/capes and dynamic procedural skybox.
- **Editor Tooling & Blender Pipeline:** Automated scene/zone builders (`Zone1StormHillsBuilderEditor`, `Zone2FrostlandsBuilderEditor`, `DistantVistaBackdropBuilderEditor`) and Python/Blender export scripts under `Blender/`.

---

## Tech Stack

| Layer | Technology |
| :--- | :--- |
| **Engine** | Unity 6 (`6000.7.1f1`) · Universal Render Pipeline (URP) |
| **Language** | C# (Gameplay, AI, UI, Editor Builders) · HLSL (Custom Shaders) |
| **3D & Animation** | Blender + Python (`bpy`) procedural generation & FBX export |
| **Input & UI** | Unity Input System · Procedural & Canvas UI (`SystemUI`, `InventoryUI`, `SkillTreeUI`) |

---

## Project Structure

```text
Assets/SoloLeveling/
├── Animations/          # Animator controllers & avatar masks
├── Editor/              # Scene, Zone 1, Zone 2, Vista & character setup builders
├── Materials/           # URP materials, generated textures & baked zone meshes
├── Models/              # Exported Blender FBX models & layout JSONs
├── Prefabs/             # Configured character, enemy & environment prefabs
├── Scenes/              # StarterVillage.unity (main playable world)
└── Scripts/
    ├── Audio/           # ProceduralSFX
    ├── Combat/          # IDamageable, Projectile, BoarHealthAndXP, EnemyStatusDebuff
    ├── Core/            # HunterStats, GameBalanceConfig, SkillTreeData
    ├── Inventory/       # InventoryManager, ItemDatabase, WorldLootDrop, TreasureChest
    ├── Player/          # HunterController, ThirdPersonCamera
    ├── Shaders/         # Custom URP HLSL shaders
    ├── Training/        # TrainingDummy, SpikedParryDummy, AppleTossMinigame
    ├── UI/              # SystemUI, InventoryUI, SkillTreeUI, FloatingTextManager
    ├── Visuals/         # CharacterRigAnimator, CombatVFX, DynamicClothChainPhysics
    └── World/           # WorldHeightField, BossPortalGate, Zone2CircularArenaIsland, etc.
Blender/                 # Source .blend files & Python generation/export scripts
```

---

## Running Locally

1. Clone the repository (Git LFS is used for `.fbx`, `.blend`, `.png`, `.mp4`, and `.asset` binaries):
   ```bash
   git clone https://github.com/Serban-Rares-Andrei/AshBorn-Game-.git
   ```
2. Open the project in **Unity `6000.7.1f1`**.
3. Open `Assets/SoloLeveling/Scenes/StarterVillage.unity` and press **Play**.
