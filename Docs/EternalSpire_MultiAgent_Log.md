# EternalSpire — Multi-Agent Development & Architecture Log (Portfolio Reference)

> **Project**: `EternalSpire` (Eternal Return × Slay the Spire 2D Deckbuilding Roguelike)  
> **Engine**: Unity `6000.5.0f1` (Universal 2D URP, Input System 1.19.0, uGUI 2.5.0)  
> **Collaboration Model**: Antigravity (Coordinator / Architecture & Integration) + Claude (`claude-opus-5-5`: Core Engine, Data Layer, EditMode Tests) + Codex (`gpt-6.2-sol`: Presentation UI, 2D VFX/Feel, Play Mode Smoke Verification)

---

## Phase-by-Phase Summary (Phases 0–13)

| Phase | Claude (`Core` / `Data` / `Tests`) | Codex (`Presentation` / `Editor` / `Play Mode`) | Verification |
|---|---|---|---|
| **Phase 0** *(Project & Core)* | `EternalSpire.Core` (`noEngineReferences`): `RngStreams`, `ChapterRoute`/`ChapterProgress` (ported from `DreamRogue2`), `CardContracts`, `CombatContext` + `ActionQueue`, `RunState` (food cap 2, out-of-combat only) | Unity 2D URP setup, `ProjectSettings`, `EternalSpire.Presentation` & `Editor` (`BootstrapSetup.CreateBootstrapScene`), `Bootstrap.unity` | Unity EditMode **45/45** |
| **Phase 1** *(Lobby, Select & Combat)* | `EternalSpire.Data` (`GameDatabase`, `CharacterDef`, `CardDef`, `EquipmentDef`, `ConsumableDef`, `EnemyDef`, `EvolutionTable`, `StringTable`), `SampleContentBuilder`, `BacMechanic`/`DaggerMechanic`/`VfMechanic` | `UiKit`, `LobbyScreen`, `CharacterSelectScreen`, `CombatScreen`, `ScreenFlow` wiring + Canvas raycast Play Mode smoke | Unity EditMode **83/83** + Play Mode |
| **Phase 2** *(StS2 Layout & Hero Kits)* | 19 cards across 3 heroes (`리다이린`, `쇼이치`, `이바`), Weapon D skills, Ally defense cards, Potions & Food, 4 enemies, `CharacterDef.CreateMechanic` | StS2-style `CharacterSelectScreen` (full-screen portrait + bottom icons + summary above) & wide distant `CombatScreen` + Top Bar + `MapOverlay` | Unity EditMode **117/117** + Play Mode |
| **Phase 3** *(Rewards, Buffs & Rest)* | `StrengthThisTurn`, `GainEnergyEffect`, `GainNextTurnEnergyEffect`, Shoichi AoE `단검 회수`/`비약`, 18 `+` upgraded cards, 6 tier-2 weapons & 9 evolution rules | `VictoryRewardOverlay` (credits, 3-pick-1 card, food cap-2 replace), Rest `+` upgrade, `GearOverlay` (5-slot gear & deck view) | Unity EditMode **128/128** + Play Mode |
| **Phase 4** *(5-Slot Gear Stats & ?)* | Gear `MaxHp/Damage/EnergyBonus` into `RunState` & `CombatContext`, 5 ER materials (`생명의 나무`, `운석`, `미스릴`, `포스 코어`, `혈액팩`), 27-rule ladder, `MysteryRoomResolver` | Ch1 normal-fight material drop removal, stage-style Shop (no bottom cards), Ch1→2→3 boss progression, `?` room outcomes & ambush | Unity EditMode **150/150** + Play Mode (17/17) |
| **Phase 5** *(Li Q/D & ? Choices)* | Li D `맹룡과강` pure AoE (no BAC), Li Q `호연각` 1→2→3 chain (`InheritedDrunken` without spending extra BAC), `MysteryEventCatalog` (6 ER choice events) | 2-column StS2 `?` Event screen (`MysteryEventScreen`) with 2–3 choices, effect hints & ambush combat transition | Unity EditMode **170/170** + Play Mode |
| **Phase 6** *(Official ER Art)* | `ArtSpritePostprocessor`, imported Li/Shoichi/Eva portraits, SDs, skill icons, 3 weapon D icons, 5 material icons, `035. Perpetual Stew.png` | Aspect-preserved (`preserveAspect`) sprite rendering across Select, Combat, Shop, Gear, Rewards, Top Bar | Unity EditMode **176/176** + Play Mode (7 screenshots) |
| **Phase 7** *(Multi-Enemy & Drag)* | `EncounterCatalog` (up to 4 only on Elite `변이 닭 x4`, normal <= 3, Bears Ch2+), 7 enemies, 3 Draw cards, unified Food to `영원한 스튜` | Up to 4 non-overlapping enemy formations, dual targeting (Click + StS Drag-and-Drop with targeting line & hover highlight) | Unity EditMode **199/199** + Play Mode |
| **Phase 8** *(Li E, Start & Rest)* | Li E `술 뿌리기` (`AllEnemies` + `Weak 1` when BAC spent), `StartBlessingCatalog` (Neow-style start), `RunState.CanChangeGear` | Start blessing screen (no immediate combat), 2-column Campfire Rest stage (no hero SD), expanded Shop (materials + card buy/sell) | Unity EditMode **220/220** + Play Mode |
| **Phase 9** *(Auto-Save & Feel)* | `RunSaveData` + `RunSaveStore` (atomic JSON autosave, RNG streams, map & deck restore) | Lobby `이어하기` + silent autosave checkpoints + Screen Shake, Attack Lunge, Hit Flash, 2D Hit VFX, Damage Popups | Unity EditMode **229/229** + Play Mode (audio later removed cleanly -> **228/228**) |
| **Phase 10** *(Lumi Booth, Bat & Boar)* | `bat` (`박쥐`, max 2) & `boar` (`멧돼지`, 1–2) enemies & encounter rules, `shopkeeperLumi` sprite | Shop Lumi booth UI + `bat_x2`/`boar_x2` Play Mode verification | Unity EditMode **234/234** + Play Mode |
| **Phase 11** *(Skills Share, VFX & 2D Art)* | Shared `.claude/skills` to `.codex/skills` & `.agents/skills`; wired generated 2D `Campfire.png` + 6 enemy sprites (`EnemyDef.tint` for mutants) | `game-feel` + `card-game` tiered trauma shake, hit-stop (`Time.timeScale` guarded), hero/skill-specific 2D VFX + `Campfire`/enemy sprite rendering | Unity EditMode **240/240** + Play Mode |
| **Phase 12** *(ER KIOSK)* | `GameDatabase.kioskSprite` wired (`Kiosk.png`) | ER KIOSK modal (`물품 구매`, 1-button `장비 강화`, `카드` buy/upgrade/sell) + 1-use visit lock surviving autosave/resume | Unity EditMode **241/241** + Play Mode |
| **Phase 13** *(Blood Pack Lock & Settings)* | `blood_pack.minChapter` = 2 (locked in Ch1, unlocked Ch2+) | KIOSK red disabled cards + hover tooltips (`2챕터부터 구매 가능` / `크레딧 부족`), top-right Gear & `ESC` Pause/Settings (`GameSettings` PlayerPrefs) | Unity EditMode **241/241** + Play Mode |

---

## Key Architecture Highlights (for Portfolio)
1. **Strict 3-Layer Separation**: `EternalSpire.Core` (`noEngineReferences = true`) owns all deterministic game rules, RNG streams, action queue, and save DTOs, enabling fast EditMode unit testing (`241/241`) independent of Unity scenes.
2. **Data-Driven Content**: `ScriptableObject` definitions (`CardDef`, `CharacterDef`, `EquipmentDef`, `EvolutionTable`, `EnemyDef`) implement Core interfaces so content and art swap without modifying rules.
3. **Hybrid Turn-Based + Real-Time Mechanic**: Shoichi's 3.0s decaying dagger cards run on a combat-owned `double` clock (`Now >= ExpiresAt`) that automatically pauses across modals, animations, and Pause/Settings screens.
4. **Multi-Agent Workflow**: Ongoing development consolidated to 1 persistent Claude worker + 1 persistent Codex worker (`orca orchestration send`) coordinated by Antigravity.
