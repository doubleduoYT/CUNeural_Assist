# Phase 0 — 조사 결과 (Research & Inspection)

작성일: 2026-12-17. 이 문서는 실제로 읽고 확인한 코드와 파일만을 근거로 한다. 확인하지 못한 것은
"미확인"으로 표시한다. **이 저장소에는 게임 파일, 디컴파일 코드, 에셋을 넣지 않는다.** 아래에 나오는
클래스·멤버 이름과 수치는 연동에 필요한 사실만 기록한 것이다.

## 1. 조사 대상

| 대상 | 내용 | 결과 |
|---|---|---|
| `doubleduoYT/CUNeural` | Python. `rewards.py`, `metrics.py`, `recording.py`, MOCK grid env, PPO smoke 스크립트 | 실제 게임 연동 코드(화면 캡처, 입력, 게임 상태 수집) **없음**. README도 "No real-game runtime has been verified" |
| `doubleduoYT/CUNeural_Navigator` | Python 표준 라이브러리만 사용하는 합성 grid A* 프로토타입 | 실제 게임 연동 없음. 본 프로젝트 범위 밖(경로 탐색)이므로 코드 재사용하지 않음 |
| `doubleduoYT/CUNeural_Assist` | 조사 시점에 빈 저장소 | 본 프로젝트를 여기서 시작 |
| C:U 정식 1.0.1 (Windows, 비공개 draft release asset) | `CasualtiesUnknown_Data/Managed/Assembly-CSharp.dll` (Mono, netstandard2.1, Unity 2022.3) | ILSpy 8.2로 로컬 디컴파일하여 읽음(302개 파일). 저장소에는 넣지 않음 |
| 모바일 포트 v13.2.2 (Casualties_Mobile 비공개 브랜치의 C# 604개, Windows 포트 Managed DLL) | 포트 전용 `HG*` 클래스 포함. Windows는 Mono, Android는 IL2CPP | 읽음. 어댑터 컴파일 검증용으로 Windows 포트 DLL을 참조(저장소에는 넣지 않음) |

라이선스: CUNeural, CUNeural_Navigator 모두 LICENSE 파일이 없다(Navigator README: "Licensing ... will be
determined by its owner"). 따라서 코드를 복사하지 않고, CUNeural의 **규약**(모든 기록에 `data_source`
= `actual`/`mock` 필수, CSV 지표)만 따른다.

## 2. 게임 기술 구조 (확인됨)

- 엔진: Unity 2022.3, 2D 물리(`Rigidbody2D`). PC는 Mono, 포트 Android는 IL2CPP.
- 플레이어: `PlayerCamera.main.body` (`Body`). 주요 public 필드: `rb`, `standing`, `grounded`, `moveDir`,
  `targetLookPos`, `handSlot`, `limbs[]`, `jumpSpeed`, `maxSpeed`, `currentClimbable`, `lastTimeStepVelocity`,
  `averagePain`, `consciousness`, `stamina`, `energy`, `isRight`, `attackCooldown`, `alive`, `conscious`.
  두 빌드 모두 public이다.
- 이동 상수(`maxSpeed`, `jumpSpeed`, `moveForce`, `slowdownAmount`)는 스크립트가 아니라 프리팹에 있으므로
  **런타임에 읽어야 한다** (값 미확인).
- 상태 플래그: `PauseHandler.paused`, `ConsoleScript.instance.active`, `MinigameBase.main.currentMinigame`,
  `PlayerCamera.main.woundView.activeSelf`, `craftingPanel.activeSelf`, `radialOpen`.
- 포트 온라인 상태: `HGMultiplayerState.Enabled`, `HGExplorationClient.Active`,
  `HGDirectMultiplayerV107.SessionActive`. 이 중 하나라도 참이면 Assist는 동작하지 않는다(싱글플레이 전용).

### 2.1 손 조작의 실제 모델 — 요구사항과 다른 점

C:U에는 **양손을 독립적으로 자유롭게 움직이는 조작이 없다.** 실제 구조는 다음과 같다.

- 조준: 마우스 위치가 `body.targetLookPos`가 되고, 팔과 공격 방향이 이를 따른다.
- 활성 손: `body.handSlot` (0/1), `switchhands` 키(Q)로 전환한다. 공격(Mouse0)은 활성 손의 아이템을 쓴다.
- 미니게임: 화면 위의 **손 하나**(`MinigameBase.handPos`)가 마우스를 따라 물리적으로 움직인다.
  손 스프라이트 좌우는 `handSlot`으로 정해진다.

따라서 "최적의 손 선택"은 **활성 손 슬롯 선택(Q 전환 여부)** 으로, "양손 역할 분배"는 **슬롯별 아이템
배치**로 해석한다. "손을 뻗어 줄 잡기"는 아래 2.4의 실제 잡기 규칙으로 바꾼다.

### 2.2 입력 경로

| 빌드 | 입력 읽기 | 주입 방법 | 상태 |
|---|---|---|---|
| 포트 (Android/Windows) | `HGInput.GetKey/GetKeyDown/GetKeyUp/mousePosition/GetAxis` | `HGInput.SetVirtualKey`, `SetVirtualMousePosition`, `SetVirtualMoveAxis` (게임에 이미 있는 가상 입력 계층) | 코드 확인, 어댑터 컴파일 확인. **실기 미검증** |
| 정식 PC 1.0.1 | `UnityEngine.Input`을 직접 호출. 가상 입력 계층 없음 | BepInEx 5 + Harmony로 `UnityEngine.Input` 패치, 또는 OS 입력 주입 | **미구현, 미검증.** BepInEx는 정식 배포판에 포함돼 있지 않음 |

포트 주의 사항(코드로 확인):

1. 터치 조작(`HGTouchButton`, `HGUnifiedTouchModeManager`, `HGMobileTouchMouse`, `HGTrackpadPointer` 등)도
   **같은 가상 입력 계층**에 쓴다. 그래서 Assist는 `HGInput.ReleaseAllVirtualKeys()`를 절대 호출하지 않고,
   자신이 누른 키만 해제한다. 이미 눌려 있는 키는 누르지 않는다(소유권 충돌 방지).
2. `SetVirtualKey`의 down/up 엣지는 `Time.frameCount + 1` 프레임에 보인다(1프레임 지연).
3. `SetVirtualMousePosition`을 호출하면 이후 1.5초 동안 하드웨어 마우스가 무시된다
   (`HGInputDriver.MarkTouchPointerUsed`). 그대로 두면 플레이어가 마우스를 움직여도 최대 1.5초 동안
   반영되지 않는다. 그래서 어댑터는 조준을 반환한 뒤 1.5초 동안 실제 마우스 위치를 가상 포인터로
   그대로 전달한다(pointer passthrough).
4. `HGInputDriver.OnApplicationFocus(false)`는 가상 키를 모두 해제한다. Assist도 포커스를 잃으면 해제한다.

### 2.3 미니게임 손 물리 (두 빌드 동일, 60 Hz 고정 갱신)

`MinigameBase.UpdateHandPhysics` / `GetMousePos` 기준 (창 좌표 ±524로 제한):

- 목표 = (마우스 화면 좌표 − 창 위치) / uiScale + 떨림
- 떨림 = (Perlin(t) − 0.5) 2D × `averagePain` × clamp01(1 − RES·0.06) × `handShakeForce`
  (`handShakeForce`는 런 설정 `minigamehandshake`)
- k = 0.25·의식/100, a = (4 + STR·0.3)·의식/100, dt = 1/60
- v ← lerp(v, clampMag((목표 − 손)·k, 75), a·dt); v ← lerp(v, 0, 1.5·dt); 손 += v·dt·120

이 모델은 `CUNeural.Assist.Core.Physics.MinigameHandModel`에 독자 구현했다. 컨트롤러는 이 모델로
시뮬레이션 검증한다(결과는 `mock`으로 표시).

**설계 결정:** TremorCompensation은 떨림 생성기(시간 기반 Perlin)를 내부에서 미리 계산해 상쇄하지 않는다.
사람이 관측할 수 없는 정보를 쓰는 것은 "게임 내부 효과를 삭제하는 것"과 같기 때문이다. 대신 관측된 손
위치에 대한 피드백 제어와 스무딩만 사용한다.

### 2.4 잡기와 등반 (FallAssist / SmartGrip의 실제 수단)

- `Body`는 매 프레임 `moveDir.y > 0.5` (위 키)이고 등반 중이 아니면
  `StartClimbing(Climbable.GetClosestClimbable(position))`을 호출한다.
- 잡기 성공 조건: `standing`(래그돌 상태가 아님), `jumpCooldown ≤ 0`, 같은 등반물을 1.25초 안에 다시 잡지
  않았을 것, 등반물 경로까지 거리 < **1.0**. **전체에서 가장 가까운 등반물 하나만** 검사한다.
- 잡은 직후 `climbVelocity`는 현재 낙하 속도를 이어받고 점차 줄어든다. 그래서 잡자마자 바로 멈추지는 않는다.
- 공중 이동: 서 있는 상태에서 `|vx| < maxSpeed`이면 공중에서도 좌우 힘이 적용된다. 등반물 쪽으로 몸을
  옮기는 국소 보정에 쓸 수 있다.
- 포트에는 추가로 `HGSevenClimbableCompat`가 있다. W/S를 누르고 반경 2.1 안에 이름에
  rope/vine/ladder/hydreed/mushroom이 들어간 오브젝트가 있으면 속도를 직접 설정한다.
  정식판에는 없는 동작이다.

결론: "손을 뻗어 줄을 잡는 행동"은 게임에서 **위 키 입력 + 거리 1.0 이내 + 서 있는 상태**로 이루어진다.
FallAssist는 궤적을 예측해 이 조건이 성립하는 시점에 위 키를 누르고, 필요하면 좌우 입력으로 거리를 좁힌다.

### 2.5 낙하 피해 (`Limb.ImpactDamage`, 두 빌드 동일. 포트는 무적 검사를 추가함)

충격량 F = |상대속도| × |cos(상대속도, 접촉 법선)| (사지별). `jumpSpeed`(J)의 배수로 판정한다.

| 조건 | 결과 |
|---|---|
| F ≤ J | 피해 없음 |
| F > J | 근육 피해 F·0.33/방어, 착용물 내구도 감소, 화면 흔들림 |
| F > U(1.55J, 4.4J) (근육<50이면 ×0.632) | 피부 피해, F > 2.6J면 출혈 |
| 머리/주요 부위, F > 2J, 66% | 내출혈 |
| F > U(3.5J, 5J)·clamp01(근육/100+0.5) | 탈구 |
| F > U(4J, 7J)·clamp01(근육/100+0.5) | 골절 |
| 머리 | 의식 −1.6F/방어 |

`Core.Physics.FallRiskModel`이 이 등급을 구현한다. 무작위 구간은 하한(보수적)과 기대값으로 계산한다.

### 2.6 채굴 반동 (`Body.Attack`)

- 명중하면 서 있는 몸에 충격 `−aim · knockBack · m`이 가해진다 (`ForceMode2D.Impulse`).
  `m` = 슬롯 `armPowerMult` × (1 + bonusStrength·0.166) × (1 + STR·0.0334) × (보조 계수).
  곡괭이 `knockBack`: pickaxe 300, titaniumpickaxe 300, woodpickaxe 280 (아이템 정의 기준).
- 반동의 크기와 방향은 결정적이므로 미리 예측할 수 있다.
- 지면에서 이동 입력이 없거나 속도와 반대 방향이면 `velocity.x *= 1 − slowdownAmount·legSpeedMult`
  감쇠가 적용된다. 반대 방향 입력은 감쇠와 이동 힘을 **둘 다** 받는다. 따라서 "반동 반대 방향으로 짧게
  누르기"가 정상 입력만으로 쓸 수 있는 가장 강한 제동이다. 오버슈트를 막기 위해 속도가 0 근처에 오면
  입력을 놓아야 한다.
- 공격 쿨다운(`attackCooldown`)과 `atk.staminaUse`만큼 스태미나가 소모된다.

### 2.7 에너지 비용 (EnergyAssist 비용 모델)

스태미나: 공격 −`staminaUse`, 점프 −1·(1+과적재)(수중 ×0.35), 기타 지속 소모. 에너지(수면 주기)는 시간
기반으로 줄어든다. 손 이동은 스태미나를 소모하지 않는다. 그래서 "손 이동 거리" 비용은 정확도와 안정성
지표로 쓰고, 에너지 비용은 공격·점프 횟수로 계산한다.

## 3. 미니게임 목록 (확인됨)

공통: `Minigame` 추상 클래스(`HandType`, `GuideLocaleString`, `NeedsItem`, `Start`, `Update(uiCasts)`,
`PhysicsUpdate`, `CanExit`). 실행 중인 미니게임은 `MinigameBase.main.currentMinigame`이다. 클릭 =
attack 키(Mouse0) → `handClicking`/`handStartedClicking`/`handStoppedClicking`.

| 클래스 | 빌드 | 손 | 용도 | Assist 정책 |
|---|---|---|---|---|
| `BandageMinigame` | 공통 | Grasp | 붕대 | 자동화 대상 (MedicalAssist, 플레이어가 시작한 경우만) |
| `SyringeMinigame` | 공통 | Grasp | 주사 | 자동화 대상 (MedicalAssist) |
| `ShrapnelMinigame` | 공통 | Grasp/Tweezers | 파편 제거 | 자동화 대상 (MedicalAssist) |
| `DislocationMinigame` | 공통 | Grasp/Wrench | 탈구 정복. 통증>75 또는 뼈 속도>60이면 실패 | 자동화 대상, 속도 제한 필요 |
| `AEDMinigame`, `HGAEDMinigame` | 공통 / 포트 | Grasp/Point | 제세동 | 자동화 대상 |
| `ManualDefibMinigame`, `HGManualDefibMinigame` | 공통 / 포트 | Grasp/Point | 수동 제세동 | 자동화 대상 |
| `HandCrankMinigame`, `HGHandCrankMinigame` | 공통 / 포트 | Grasp | 크랭크 회전 | 자동화 대상 (AutoHands) |
| `LockpingMinigame` | 공통 | Point/Lockpick | 자물쇠 | 자동화 대상 (AutoHands) |
| `CargoMinigame` | 공통 | Grasp | 화물 | 자동화 대상 (AutoHands) |
| `ProsthesisRepairMinigame` | 공통 | Grasp | 의수 수리 | 자동화 대상 |
| `KeypadMinigame` | 공통 | Point | 키패드 | 플레이어가 **입력한** 코드만 대신 누른다. 숨은 코드를 읽어 오지 않는다 |
| `AmputationMinigame` | 공통 | Blade | 절단(되돌릴 수 없음) | 기본 **제외**. 명시적 승인이 있을 때만 위치 보정 |
| `SelfHarmMinigame` | 공통 | SelfHarm | 자해 | **영구 제외.** 자동화와 보조 모두 하지 않음 |

미니게임 시작 경로: `Item`, `Openable`, `PlayerCamera`, `SurgicalDeviceBehavior`, `SelfHarmer`.
미니게임별 세부 성공 조건은 Phase 3에서 컨트롤러를 만들 때 하나씩 문서화한다.

## 4. 기능별 구현 가능성

| 기능 | 게임 수단 | 가능성 | 비고 |
|---|---|---|---|
| FallAssist | 위 키 + 공중 좌우 입력 | 높음 | 서 있는 상태에서만 잡을 수 있다. 래그돌 낙하 중에는 불가능 |
| LedgeProtection | 좌우 입력 해제·반대 입력 | 높음 | 지면 레이어 "Ground" 레이캐스트로 절벽 감지 |
| MiningAssist | 반동 반대 방향 짧은 입력, 조준 유지 | 높음 | 반동 크기를 계산할 수 있음 |
| AutoHands / MedicalAssist | 가상 포인터 + Mouse0 | 높음(포트) | 손 물리 모델이 결정적 |
| TremorCompensation | 포인터 피드백 제어 | 중간 | 피드백만 사용(2.3 결정) |
| SmartGrip | 활성 손 전환, 클릭 위치 보정 | 중간 | "잡기"는 줍기/미니게임 클릭 |
| AutoBalance | 이동 입력, 웅크리기 | 낮음~중간 | 서 있는 몸은 게임이 이미 자세를 유지한다. 래그돌 상태의 자세 제어 입력이 없음 |
| InventoryAssist | 가상 포인터 드래그 | 중간 | UI 좌표 매핑 필요 |
| 정식 PC 1.0.1 | BepInEx + Harmony | 미검증 | 입력 백엔드만 새로 필요. 상태 읽기 코드는 공유 가능 |

## 5. 기술적 제약

- 이 환경에서는 게임을 실행할 수 없다(Windows/Android 런타임, GPU 없음). 그래서 실제 게임 동작은 하나도
  검증하지 않았다. 검증한 것은 (a) Core 단위 테스트와 (b) 어댑터가 실제 포트 `Assembly-CSharp.dll` 및
  Unity 모듈 DLL을 참조해 컴파일된다는 것뿐이다.
- Android(IL2CPP)에서는 외부 DLL을 로드할 수 없다(포트 `HGModRuntimeRequirements` 안내와 같음). 포트에서는
  어댑터 소스를 포트 Unity 프로젝트에 넣어 함께 빌드해야 한다. 포트의 BepInEx/Harmony는 빈 껍데기(stub)다.
- 정식 1.0.1과 포트의 `WorldGeneration`은 1,325줄이 다르다. 그 밖의 핵심 클래스(`Climbable`, `Minigame`,
  `AttackInfo`, 대부분의 미니게임)는 같거나 입력 계층만 다르다.
