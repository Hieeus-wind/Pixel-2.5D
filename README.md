# Aetherlands Online

A cooperative **HD-2D / 2.5D pixel-art fantasy action RPG** built with **Unity 6** and **Photon Fusion 2 (Shared Mode)** for 2 to 8 players. Original procedural pixel-art characters, items, VFX, and UI inhabit a 3D world of timber bridges, coastal villages, turquoise water, and highland forests—generated deterministically from code.

---

## Features

- **Multi-Scene Adventure Flow:**
  - `00_Bootstrap` → `01_Auth` (Local Login / Register / Guest) → `02_Character` (4-Slot Select & Procedural Character Creator) → `03_ServerLobby` (Region & Channel Browser) → Live Gameplay Zones.
- **Playable Zones:**
  - **Coastal Crossing** (`10_CoastalCrossing`) — Timber bridge crossing over turquoise shallows with fishing spots and northern portal archway.
  - **Coastal Village** (`11_CoastalVillage`) — Central island hub with stone fountain, market stall shop, cottages, east fishing pier, and portals to the Crossing & Whispering Forest.
  - **Whispering Forest** (`12_WhisperingForest`) — Highland forest island with waterfall pond, waterwheel mill, ancient ruins, crystal mine, harvestable world resource nodes (Ancient Oak, Forest Herb, Blue Crystal), monsters, and a co-op boss arena.
- **Procedural Character Creator:**
  - 4 character slots per account, customizable body type, skin tone, eyes, hairstyles, shirts, pants, boots, hats, accessories, and color palettes, saved atomically to local JSON.
- **Action RPG Combat & Co-op Boss:**
  - 4 weapon classes (`Iron Shortsword`, `Flint Shiv`, `Oak Shortbow`, `Apprentice Staff`) with Primary Attacks, Weapon Specials, and Dodge Roll i-frames.
  - 3 monster archetypes (`Shore Crab`, `Spore Creature`, `Armored Guardian`) plus the 2-phase **Reef Warden** co-op boss, pooled pixel-art VFX, floating combat numbers, and Downed/Respawn vitals loop.
- **Coastal Fishing, Gathering & Economy:**
  - Stardew-style fishing minigame (cast power, bite indicator, tension reel bar) across coastal piers and shorelines.
  - 36-slot Inventory with 9-slot Hotbar, Market Shop, HP/MP/XP leveling, consumables (`Coastal Potion`, `Mana Elixir`), and bilateral player-to-player trading.
- **Multiplayer (Photon Fusion 2 Shared Mode):**
  - Supports 2–8 players per zone room with synchronized movement, appearance, held items, fishing animations, nameplates/levels, chat, trading, and shared forest resource node states.
  - Works both **Solo** and in **Multiplayer** directly inside the Unity Editor (including **Unity Multiplayer Play Mode**).

---

## Tech Stack & Requirements

- **Unity:** `6000.3.6f1` (Universal Render Pipeline `17.3.0`, Input System `1.18.0`)
- **Multiplayer:** Photon Fusion `2.1.3` (Shared Mode) + Unity Multiplayer Play Mode `2.0.2`
- **Testing:** Unity Test Framework `1.6.0` (EditMode & PlayMode suites)

---

## Getting Started

1. Clone this repository and add the project folder in **Unity Hub**.
2. Open the project with **Unity `6000.3.6f1`** and let packages finish importing.
3. *(Optional for online multiplayer)* Configure your Photon Fusion App ID in `Assets/Photon/Fusion/Resources/PhotonAppSettings.asset`.
4. Open [00_Bootstrap.unity](Assets/Aetherlands/Generated/Scenes/00_Bootstrap.unity) (full flow) or any gameplay scene under `Assets/Aetherlands/Generated/Scenes/` and press **Play**.

### Testing Multiplayer in the Editor
- Open **Window > Multiplayer > Multiplayer Play Mode** to spin up 2+ Editor players side by side and join the same channel/room.

---

## Controls

| Action | Input |
|---|---|
| Move | `W A S D` / Arrow Keys |
| Primary Attack / Cast & Reel (when Fishing Rod equipped) | `Left Click` (or `Space` / `E` for fishing) |
| Weapon Special | `Right Click` / `Q` |
| Dodge Roll | `Left Shift` |
| Interact (Portals, Shop, Resource Nodes) | `E` |
| Hotbar Selection | `1`–`9` / Mouse Wheel |
| Use Potion | `F` |
| Inventory | `I` / `Tab` |
| Shop | `B` |
| Social / Chat / Trade | `T` |
| Multiplayer / Room Panel | `M` |
| Close Panel | `Esc` |

---

## Project Structure

```text
Assets/Aetherlands/
├── AppFlow/        # Session root, scene transitions, portals, zone & world-node state
├── Character/      # Procedural sprite composer, appearance data & LRU sprite cache
├── Combat/         # Weapons, enemy AI, co-op boss, damage rules, pooled pixel-art VFX
├── Economy/        # Item definitions, 36-slot inventory, shop & bilateral trade rules
├── Editor/         # Deterministic procedural mesh/pixel/scene bakers
├── Fishing/        # Fishing state machine, minigame physics, water detection & visuals
├── Generated/      # Deterministically baked scenes, prefabs, ScriptableObjects & textures
├── Integration/    # Bridges between networking, fishing, and economy systems
├── Networking/     # Photon Fusion 2 Shared Mode runner, world record, sync & policies
├── Persistence/    # Local JSON auth (PBKDF2-SHA256) and atomic character save store
├── Presentation/   # Custom URP shaders (water & 2.5D depth-sorted traveler cutout)
├── Runtime/        # Core character motor, camera, input, and held-item visuals
├── Tests/          # EditMode & PlayMode automated test suites
├── UI/             # 100% code-generated Silver-Slate pixel-art RPG HUD & menus
└── Vitals/         # HP, Mana, XP/Leveling, and downed/revive rules
```

---

## Regenerating Baked Assets & Scenes

All generated scenes, catalogs, and network prefabs can be deterministically rebuilt from the Unity menu bar under **`Tools > Aetherlands`**:

- **Bake Economy Assets** — Rebuilds `ItemCatalog` and item assets.
- **Bake Combat Assets** — Rebuilds `CombatCatalog`, weapons, and enemies.
- **Bake Fishing Assets** — Rebuilds `FishingConfig` and fish species.
- **Bake Vitals Assets** — Rebuilds `VitalsConfig`.
- **Bake Network Prefabs** — Rebuilds & registers `NetworkedTraveler` and `CoastalWorldRecord`.
- **Bake App Flow & Gameplay Scenes** — Rebuilds all app-flow & zone scenes and updates Build Settings.
- **Bake Coastal Benchmark** — Rebuilds the standalone `CoastalBenchmark.unity` scene.

---

## Running Tests

Open **Window > General > Test Runner** in Unity Editor to run:
- **EditMode Tests** (`Aetherlands.*.EditTests`) — Domain logic, procedural baking determinism, economy, fishing, combat, vitals, persistence, and networking policies.
- **PlayMode Tests** (`Aetherlands.Coast.PlayTests`) — Scene integration, movement, portal backtracking, resource node persistence, and authoritative combat verification.
