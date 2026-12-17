# CUNeural_Assist

*Casualties: Unknown*(Orsoniks)의 물리 기반 조작을 보조하는 모듈형 시스템이다. 플레이어 대신 게임을
진행하지 않는다. 플레이어가 하려는 행동을 정상적인 게임 입력만으로 더 안정적이고 효율적으로 수행하도록
돕는다. 목적지 이동, 경로 탐색, 자율 탐험은 범위 밖이다(CUNeural_Navigator의 영역).

> **상태: Phase 1 진행 중 (초기 인프라).** 실제 게임에서는 아직 아무것도 검증하지 않았다. 보조 기능 모듈
> (FallAssist 등)은 아직 없다. 자세한 내용은 [docs/status.md](docs/status.md)를 보라.
> 비공식 팬 프로젝트이며 원작자와 관련이 없다. **이 저장소에는 게임 파일, 에셋, 디컴파일 코드가 없고,
> 앞으로도 넣지 않는다.**

## 구조

Phase 0 조사([docs/phase0-research.md](docs/phase0-research.md)) 결과, 게임은 Unity(Mono/IL2CPP)이고
보조 입력은 물리 프레임 안에서 처리돼야 한다. 그래서 런타임은 C#으로 작성했다. 설계 문서의 디렉터리 구조를
다음과 같이 조정했다.

| 설계 문서 | 이 저장소 |
|---|---|
| `core/game_state` | `src/CUNeural.Assist.Core/State` (공통 스냅샷 인터페이스) |
| `core/input_arbitration` | `src/CUNeural.Assist.Core/Input` |
| `core/module_manager` | `src/CUNeural.Assist.Core/Modules` |
| `core/risk_analysis`, `core/physics_prediction` | `src/CUNeural.Assist.Core/Physics` |
| `controllers/pid` | `src/CUNeural.Assist.Core/Controllers` |
| `config/` | `src/CUNeural.Assist.Core/Config`, [config/assist.example.ini](config/assist.example.ini) |
| `diagnostics/` | `src/CUNeural.Assist.Core/Diagnostics`, `src/CUNeural.Assist.Core/Safety` |
| `integration/game_adapter`, `input_adapter` | `src/CUNeural.Assist.UnityPort` (모바일 포트용) |
| `tests/` | `tests/CUNeural.Assist.Core.Tests` (xUnit), `tools/compile-check` |
| `modules/*` | Phase 2부터 `src/CUNeural.Assist.Core/Modules/...` |

- **Core** (`netstandard2.0`, C# 9): Unity에 의존하지 않는다. 그래서 일반 .NET으로 단위 테스트하고, 같은
  소스를 Unity에서 그대로 컴파일한다.
- **UnityPort**: 모바일 포트(HGSoft)용 어댑터다. 포트에 이미 있는 가상 입력 계층 `HGInput`을 쓴다.
  Android가 IL2CPP라서 DLL이 아니라 **소스로** 포트 Unity 프로젝트에 넣는다.
- **정식 PC 1.0.1**: 상태 읽기는 공유할 수 있지만 입력 백엔드(BepInEx + Harmony)가 필요하다.
  아직 구현하지 않았다.

## 빌드와 테스트

```sh
dotnet test tests/CUNeural.Assist.Core.Tests          # Core 단위 테스트 (.NET 8 SDK)
dotnet build tools/compile-check -p:CuManagedDir=<포트>_Data/Managed   # 실제 포트 DLL 대상 컴파일 검사
```

`compile-check`는 Windows 포트의 `Assembly-CSharp.dll`과 Unity 모듈 DLL을 참조해 Core와 어댑터를 함께
컴파일한다. 게임 API 이름이 틀리면 실패한다. 게임 DLL은 각자 로컬에서 지정한다.

포트에 적용하는 방법과 게임 안 테스트 방법은 [docs/port-integration.md](docs/port-integration.md)를 보라.

## 원칙

- 체력, 피해, 아이템, 능력치를 직접 바꾸지 않는다. 게임 상태는 읽기만 한다.
- 모든 보조 입력은 중앙 중재기를 거친다. 플레이어 입력, 일시정지, 메뉴, 사망, 상태 읽기 실패, 모듈 오류,
  긴급 정지, 온라인 세션 중에는 즉시 해제한다([docs/input-arbitration.md](docs/input-arbitration.md)).
- 시뮬레이션 결과(`mock`)와 실제 게임 결과(`actual`)를 섞지 않는다. 진단 CSV의 모든 행에 `data_source`가
  들어간다(CUNeural 규약).
- 오프라인 동작, 로컬 설정, 낮은 오버헤드(프레임당 할당 없음을 목표).

## 라이선스

아직 정하지 않았다(소유자가 결정). 관련 저장소 CUNeural과 CUNeural_Navigator에도 라이선스 파일이 없어서
코드를 복사하지 않았다.
