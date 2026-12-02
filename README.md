# EternalSpire

**Eternal Return × Slay the Spire 2D 덱빌딩 로그라이크** (Unity `6000.5.0f1` / C#)

> *개발 상태: 코어 전투 루프, 챕터 맵/이벤트, 5슬롯 장비·진화 시스템, 세이브/로드, EditMode 단위·회귀 테스트 구현 완료 (UI/콘텐츠 폴리싱 진행 중)*

## 플레이 데모 (Play Mode)

![EternalSpire Gameplay Demo](Docs/media/gameplay_demo.gif)

---

## 주요 특징 (Key Features)

- **3계층 분리 아키텍처 (`Core` / `Data` / `Presentation`)**
  - `EternalSpire.Core` (`noEngineReferences = true`): Unity 엔진 의존성 없이 순수 C#으로 전투 규칙, RNG 스트림, 액션 큐, 맵 진행, 세이브 DTO를 구현해 빠른 EditMode 단위 테스트가 가능합니다.
  - `EternalSpire.Data`: `ScriptableObject` 기반 데이터 주도 설계(`CardDef`, `CharacterDef`, `EnemyDef`, `EquipmentDef`, `EvolutionTable`, `GameDatabase`, `StringTable`).
  - `EternalSpire.Presentation`: `CombatContext` 상태를 구독해 렌더링·연출(`TurnPlayback`, `CardFlight`, `UiMotion`, `CombatFeedback`)을 처리합니다.
- **결정론적 전투 엔진 (`CombatContext` & `ActionQueue`)**
  - 비재진입(Non-reentrant) FIFO `ActionQueue` + 무한 루프 방지 가드(`MaxActionsPerDrain = 10,000`) 및 우선 처리용 `EnqueueFront`.
  - 단일 데미지 파이프라인 (`Base + Strength + StrengthThisTurn + Gear → CharacterMechanic.ModifyOutgoing → Weak(0.75x) → Vulnerable(1.5x) → Block → HP`).
- **하이브리드 턴제 + 실시간 메카닉 (`CharacterMechanic`)**
  - 캐릭터별 고유 메카닉을 추상 클래스 `CharacterMechanic`으로 분리 (`BacMechanic`, `DaggerMechanic`, `VfMechanic`).
  - 쇼이치 단검 카드의 3.0초 제한시간 만료(`Now >= ExpiresAt`)는 모달·연출·일시정지 중 자동으로 멈추는 전투 전용 시계(`CombatContext.Tick`)로 동작합니다.
- **로그라이크 런 & RPG 성장 시스템**
  - 챕터별 루트/조우(`ChapterRoute`, `EncounterCatalog`), 미스터리 선택지 이벤트(`MysteryEventCatalog`), 상점/KIOSK, 휴식 강화, 5슬롯 장비·재료 진화(`EvolutionTable`).
  - 결정론적 스트림 분리 RNG(`RngStreams`) 및 원자적 JSON 자동 저장(`RunSaveStore`).
- **테스트 & 에디터 자동화**
  - `Tests/EditMode/` 내 **22개 테스트 파일**로 전투, 캐릭터 메카닉, 챕터 루트, 세이브/로드, Phase별 회귀 검증.
  - `Editor/`(`ArtSpritePostprocessor`, `BootstrapSetup`, `SampleContentBuilder`)를 통한 스프라이트 임포트 및 샘플 데이터 빌드 자동화.

---

## 프로젝트 구조

```text
Assets/EternalSpire/
├── Scripts/
│   ├── Core/           # 순수 C# 코어 로직 (noEngineReferences)
│   │   ├── Cards/      # 카드 계약/인스턴스
│   │   ├── Combat/     # CombatContext, ActionQueue, Combatant, Intent, CharacterMechanic
│   │   ├── Effects/    # 기본 카드/상태 효과
│   │   ├── Map/        # 챕터 진행, 루트, 조우/이벤트 카탈로그
│   │   ├── Mechanics/  # BacMechanic, DaggerMechanic, VfMechanic
│   │   ├── Rng/        # 스트림 분리 RNG
│   │   └── Run/        # 런 상태 및 세이브 데이터
│   ├── Data/           # ScriptableObject 정의, GameDatabase, RunSaveStore, StringTable
│   ├── Editor/         # 스프라이트 후처리기, 부트스트랩 및 콘텐츠 빌더
│   └── Presentation/   # Bootstrap, Screens, UI 컴포넌트 및 연출
└── Tests/
    └── EditMode/       # 22개 단위/회귀 테스트 스위트
```

---

## 기술 스택

- **Engine**: Unity `6000.5.0f1` (Universal 2D URP `17.5.0`, Input System `1.19.0`, uGUI `2.5.0`)
- **Language**: C#
- **Testing**: Unity Test Framework (EditMode)

---

## 테스트 검증 (EditMode 336 / 336 Passed)

`Unity Test Framework (EditMode)` 기준 **21개 테스트 스위트, 총 336개 테스트 전체 통과 (0 Failed, 2.68s)**:

![EditMode Test Results](Docs/media/editmode_tests.png)

---

## 참고 문서
- [멀티 에이전트 개발 및 아키텍처 로그](Docs/EternalSpire_MultiAgent_Log.md)
