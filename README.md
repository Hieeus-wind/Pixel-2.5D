# Aetherlands Online

**Aetherlands Online** is a cooperative **HD-2D / 2.5D pixel-art fantasy action RPG** built with **Unity 6 (`6000.3.6f1`)**, **Universal Render Pipeline (`17.3.0`)**, and **Photon Fusion 2 (`2.1.3` Shared Mode)** for **1 to 8 players**.

Every visual asset, 2.5D character sprite, enemy animation frame, VFX strip, UI frame, world surface tile, and retro PCM audio clip is **100% deterministically generated from code** — zero third-party art packs, zero fragile external asset dependencies.

![Coastal Village HD-2D Overview](media/screenshots/11_Village_Upgraded_Overview.png)

---

## Visual Showcase & Trailer (Real Unity Game View)

> **Gameplay Trailer Video (32s, 720p H.264):** [Watch / Download `media/Aetherlands_Trailer.mp4`](media/Aetherlands_Trailer.mp4)

| Coastal Crossing (Sunset) | Coastal Village (Garden & Plaza) |
| :---: | :---: |
| ![Coastal Crossing Sunset](media/screenshots/10_Crossing_Sunset_1815.png) | ![Coastal Village Garden](media/screenshots/11_Village_Garden_CloseUp.png) |

| Whispering Forest (Live Combat & VFX) | Sunken Reef Boss Arena (Moonlit Boss Fight) |
| :---: | :---: |
| ![Whispering Forest Combat](media/screenshots/12_Forest_Combat_Action.png) | ![Sunken Reef Boss Fight](media/screenshots/13_Reef_Boss_Combat.png) |

| Village Noticeboard Bounties (`[J]`) | Co-op Room Chat & Bilateral Trade (`[T]`) |
| :---: | :---: |
| ![Village Noticeboard Quests](media/screenshots/11_Village_Quests_HUD.png) | ![Village Co-op Chat](media/screenshots/11_Village_Chat_HUD.png) |

---

## Core Features

### 1. Full 8-Scene Adventure & Account Flow
- **`00_Bootstrap`** → **`01_Auth`** (PBKDF2-SHA256 Login/Register, 5-failure/60s lockout, Ban Gate, 3-layer **Forgot Password** via Security Question / One-Time `XXXX-XXXX` Recovery Code / 24h Admin Temp Reset Token, Guest Mode) → **`02_Character`** (4 character slots/account, Change Password, Stardew-style procedural **Character Creator**) → **`03_ServerLobby`** (Live Photon Shared Lobby room browser, Region selector, Channel & Start Zone picker) → **4 Live Gameplay Zones**.
- **Live Bilingual UI (`EN / VI`):** Instant English ↔ Vietnamese switching across all menus, HUD panels, 30 items, 4 zones, 5 security questions, and both Admin Management surfaces, using Vietnamese-complete OS dynamic fonts.

### 2. Four Interconnected HD-2D Playable Zones
- **`10_CoastalCrossing`** — Timber bridge crossing over sunlit turquoise shallows with boathouse, palm trees, fishing spots, and northern portal archway.
- **`11_CoastalVillage`** — Central island hub featuring a flower-ringed stone fountain, striped Market Stall shop, half-timbered cottages with window flowerboxes, raised tilled-soil vegetable gardens, Village Noticeboard (`[E]` / `[J]`), east fishing pier, and portals to the Crossing & Whispering Forest.
- **`12_WhisperingForest`** — Highland forest with waterfall pond, arched footbridge, waterwheel mill, ancient stone ruins, crystal mine, 9 synchronized harvestable resource nodes (`Ancient Oak`, `Forest Herb`, `Blue Crystal`), forest monsters, and the northern Boss Gate.
- **`13_SunkenReefArena`** — Pale mossy sea-temple boss arena ringed with glowing cyan runes, pixel corals, and the **Reef Warden** 2-phase co-op encounter.

### 3. 24-Hour Day/Night Cycle, Custom URP Shaders & Dynamic Weather
- **24-Hour HD-2D Day/Night (`Dawn` / `Day` / `Sunset` / `Night`):** Smooth sun/moon directional light arc, horizon fog, sky & ambient palettes, URP Bloom/ACES Tonemapping, and night-boosted warm streetlamps & glowing cyan crystals (`CoastalSurface.shader`, `TravelerOccluded.shader`, `CoastalWater.shader`).
- **Dynamic Weather & Aether Storm (`Clear` / `Rain` / `CoastalFog` / `AetherStorm`):** Stardew-style thin 1px diagonal pixel rain streaks + crisp ground splash ripples, quantized pixel raindrop ripples on `CoastalWater.shader`, fog density modulation, `AetherStorm` cyan lightning flashes + `+2 MP/sec` bonus mana regen, and procedural thunder PCM audio.
- **Nocturnal Ecology & Handheld Aether Lantern:** At night, 3 rare glowing nocturnal fish (`Moonlight Squid`, `Abyssal Angler`, `Starlight Koi`) become catchable, forest enemies move 15% faster and drop `Moonshard`, and holding the craftable **Aether Lantern** illuminates the terrain with a real URP Point Light for both local and remote teammates.

### 4. Action RPG Combat, Multi-Frame Animations & Co-op Boss
- **4 Weapon Classes:** `Iron Shortsword`, `Flint Shiv`, `Oak Shortbow`, and `Apprentice Staff` — each with mouse-aimed Primary Attacks, Weapon Specials (`RMB` / `Q`), and `Left Shift` Dodge Roll with 0.30s i-frames.
- **Multi-Frame Procedural Pixel Animations & 17 VFX:** 52 crisp `#343448`-outlined animation frames across 4 enemy/Boss archetypes (`Shore Crab`, `Spore Creature`, `Armored Guardian`, `Reef Warden Boss`) × 6 states (`Idle`, `Run`, `Windup`, `Attack`, `Hurt`, `Death`), plus solo & multiplayer **Player Downed / Ally Revive (`[E]`)** animations and 17 pooled pixel-art VFX strips.
- **Idempotent Co-op Rewards:** Authoritative Master-client enemy state sync, `attackSeqId` hit deduplication, deterministic loot drops, `BOSS DEFEATED!` victory banner, and `EncounterGrants` ledger preventing duplicate reward exploits.

### 5. Coastal Fishing, Crafting, Equipment & Noticeboard Bounties
- **Stardew-Style Coastal Fishing:** 9 procedural fish species (6 coastal + 3 nocturnal), rainy-weather rare-catch bonus, click-on-water aim guard (UI clicks never trigger accidental casts), cast charge bar, `!` bite indicator, tug-of-war reel minigame, and rod-tip-locked fishing line animations.
- **Economy, Crafting & Equipment:** 30 procedural items (120 `FilterMode.Point` sprite resources), 36-slot Inventory, 9-slot Hotbar, 7 atomic crafting recipes (including `Crystal Blade`, `Oak Buckler`, `Reef Mail`, `Tidecaller Ring`, `Herbal Tonic`, `Aether Lantern`), 3 live stat-boosting Equipment slots (`Weapon` / `Armor` / `Accessory`), Market Shop, and bilateral Player-to-Player Trading.
- **Village Noticeboard Bounties (`[E]` / `[J]`):** 3 rotating daily bounties (Fishing, Forest Gathering, Co-op Combat/Boss) with live progress tracking, idempotent reward claims (Gold + XP + Bonus Items), and automatic midnight rollover.

### 6. Multiplayer (Photon Fusion 2 Shared Mode) & Admin Suite
- **2–8 Players per Zone Room:** Synchronized position, 28-byte custom appearance, held items (including Aether Lantern light), fishing animations, combat hits/downed/revive, forest resource nodes, chat, bilateral trade, `NetworkTimeOfDay`, and `NetworkWeatherKind` — designed for late join and seamless Master Client handover with zero Fusion RPCs on `CoastalWorldRecord`.
- **Dual-Surface Admin Management Suite (Sole-Admin Policy):**
  - **Unity Editor:** `Tools > Aetherlands > Admin Control Center` (4 tabs: Accounts & Security, Characters & Economy, Live World & Multiplayer, Audit Log & Backup/Restore).
  - **In-Game (`[F10]`, Admin-only):** Live world controls, 1-click Dawn/Noon/Sunset/Night & Clear/Rain/Fog/Storm buttons, and slash commands (`/time`, `/weather`, `/give`, `/gold`, `/tp`, `/broadcast`, `/kick`, `/mute`, `/unmute`, `/resetnodes`, `/respawnboss`).

---

## Tech Stack & Requirements

| Component | Version |
|---|---|
| **Unity Editor** | `6000.3.6f1` |
| **Render Pipeline** | Universal Render Pipeline (`17.3.0`) |
| **Input System** | `com.unity.inputsystem` (`1.18.0`) |
| **Multiplayer** | Photon Fusion `2.1.3` (build `2390`) — **Shared Mode ONLY** |
| **Local Multi-Window QA** | Unity Multiplayer Play Mode (`2.0.2`) |
| **Testing** | Unity Test Framework (`1.6.0`) |

---

## Getting Started

1. Clone this repository and open the folder in **Unity Hub** using **Unity `6000.3.6f1`**.
2. Wait for Unity packages and Fusion SDK to finish importing.
3. *(Optional for online Photon Cloud rooms)* Set your Photon Fusion App ID in `Assets/Photon/Fusion/Resources/PhotonAppSettings.asset`.
4. Press **Play** in Unity Editor — **`Tools > Aetherlands > Play Mode > Start Play From 00_Bootstrap`** is enabled by default so Play Mode always boots cleanly into `00_Bootstrap` → `01_Auth` → `02_Character` → `03_ServerLobby`.
5. **Multi-Window Editor Multiplayer:** Open **Window > Multiplayer > Multiplayer Play Mode**, enable 1+ Virtual Players, and join the same Channel & Region from `03_ServerLobby` (each MPPM clone automatically isolates its local save profile under `AetherlandsSave/mppm_<id>/`).

---

## Controls

| Action | Input |
|---|---|
| Move | `W A S D` / Arrow Keys |
| Primary Attack / Cast & Reel (click directly on water with Rod) | `Left Click` (or `Space` / `E` for fishing) |
| Weapon Special Skill | `Right Click` / `Q` |
| Dodge Roll (0.30s i-frames) | `Left Shift` |
| Interact (Portals, Market Stall, Noticeboard, Resource Nodes, Ally Revive) | `E` |
| Hotbar Slot Select | `1`–`9` / Mouse Wheel |
| Quick Consume Potion | `F` |
| Inventory / Equipment / Crafting | `I` / `Tab` |
| Market Shop | `B` |
| Noticeboard Daily Bounties | `J` |
| Social / Roster / Chat / Trade | `T` |
| Room / Multiplayer Panel | `M` |
| Admin Console *(Admin account only)* | `F10` |
| Close Active Panel / Cancel Fishing | `Esc` |

---

## Project Structure

```text
Assets/Aetherlands/
├── AppFlow/        # AppSessionRoot, SceneTransitionManager, portals, zones & world nodes
├── Audio/          # 100% procedural 22050Hz PCM audio (18 SFX + 4 looping zone BGMs)
├── Character/      # Stardew-style 32x48 sprite composer, appearance data & LRU cache
├── Combat/         # 4 weapons, enemy/Boss AI, 52-frame EnemySpriteArt, 17 pooled VFX
├── Economy/        # 30 items, 120 pixel icons, 36-slot inventory, crafting & equipment
├── Editor/         # Deterministic landscape, catalog, prefab & multi-scene bakers + Admin Window
├── Fishing/        # 9 fish species (incl. 3 nocturnal), water spot detector & reel minigame
├── Generated/      # Deterministically baked scenes, meshes, prefabs, textures & catalogs
├── Integration/    # Bridges for networking, combat sync, fishing & economy
├── Networking/     # Photon Fusion 2 Shared Mode runner, world record & sync policies
├── Persistence/    # PBKDF2-SHA256 local JSON auth, recovery, sole-admin, audit & backups
├── Presentation/   # Custom URP 17.3.0 shaders (CoastalSurface, CoastalWater, TravelerOccluded)
├── Quests/         # Pure C# daily rotating Noticeboard Bounty catalog & tracker
├── Runtime/        # Motor, camera, 24h DayNightCycle, WeatherController, Atmosphere & Localization
├── Tests/          # 111 EditMode + 14 PlayMode automated tests (incl. 8P & 2-Machine Cloud)
├── UI/             # 100% code-generated Silver-Steel & Slate-Navy RPG HUD, menus & F10 Console
└── Vitals/         # HP, Mana, Level/XP, regen, consumables & downed/revive rules
```

---

## Deterministic Asset & Scene Baking

Rebuild any generated assets cleanly from the Unity menu bar under **`Tools > Aetherlands`**:

- **Bake Economy Assets** — Rebuilds `ItemCatalog` and all 30 item definitions.
- **Bake Combat Assets** — Rebuilds `CombatCatalog`, weapons, and enemy/Boss definitions.
- **Bake Fishing Assets** — Rebuilds `FishingConfig` and all 9 fish species.
- **Bake Vitals Assets** — Rebuilds `VitalsConfig`.
- **Bake Network Prefabs** — Rebuilds & registers `NetworkedTraveler` and `CoastalWorldRecord`.
- **Bake App Flow & Gameplay Scenes** — Rebuilds `00_Bootstrap`..`13_SunkenReefArena` and updates `EditorBuildSettings`.
- **Bake Coastal Benchmark** — Rebuilds the standalone `CoastalBenchmark.unity` scene and shared surface materials.

---

## Automated Verification

Open **Window > General > Test Runner** in Unity Editor:
- **EditMode (`111 / 111`):** Covers procedural bake determinism, economy/crafting/equipment, fishing rules, combat domain & animations, vitals, persistence/recovery/admin, networking policies, audio, localization (`EN/VI`), `DayNightCycleTests`, `WeatherTests`, and `BountyTests`.
- **PlayMode (`14 / 14`):** Covers `CrossingTests` (3), `AppFlowPlayTests` (4), `FullProjectEndToEndPlayTests` (5, including live 8-player Photon Cloud session, chat, trade, forest harvest, Master handover, crafting & Boss Arena), and `TwoMachineCrossScenePlayTests` (2, independent 2-machine cross-scene traversal).
