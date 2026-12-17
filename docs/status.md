# 구현 상태

최종 갱신: 2026-12-17. "검증"은 실제로 실행해 본 것만 적는다.

## 검증 수준 표기

- **단위**: Core 단위 테스트 통과 (.NET 8, Linux, `mock` 데이터)
- **컴파일**: 실제 포트 v13.2.2 Windows `Assembly-CSharp.dll`을 참조해 컴파일 성공 (경고 0, 경고를 오류로 처리)
- **실게임**: 실제 게임에서 동작 확인. **현재 해당 항목 없음**

## Phase 0 — 조사: 완료

[phase0-research.md](phase0-research.md)

## Phase 1 — 핵심 인프라: 진행 중

| 항목 | 상태 | 검증 |
|---|---|---|
| 게임 상태 스냅샷 공통 인터페이스 (`GameSnapshot`) | 구현 | 단위 |
| 포트 상태 수집기 (`PortStateReader`) | 구현 | 컴파일 |
| 입력 중재기 (우선순위, 채널 독립, 플레이어 잠금, 전역 해제) | 구현 | 단위 |
| 포트 입력 백엔드 (`HGInput` 가상 키/포인터, 소유권, hand-over, 포인터 passthrough) | 구현 | 컴파일 |
| 플레이어 입력 감지 (하드웨어 키·마우스, 터치, 가상 이동축) | 구현 | 컴파일 |
| 모듈 관리자 (보조 수준 게이트, 모듈별 on/off·강도, 오류 격리, 실행 시간 측정) | 구현 | 단위 |
| 안전 게이트 (일시정지/메뉴/사망/상태 불가/온라인/포커스/오류) | 구현 | 단위 + 컴파일 |
| 긴급 정지 (래치, F10, 세 손가락 탭) | 구현 | 단위(래치), 컴파일(키) |
| 설정 (INI, 로컬 저장, 잘못된 값 복구) | 구현 | 단위 |
| 진단 (모듈 통계, `data_source` 필수 CSV) | 구현 | 단위 |
| 디버그 오버레이 / 상태 표시줄 | 구현 | 컴파일 |
| 입력 루프백 테스트 도구 (게임 안에서 실행) | 구현 | 단위(mock), **실게임 미실행** |
| 물리 예측: 탄도 궤적, 낙하 위험 등급, 잡기 가능 판정, 미니게임 손 모델, PID | 구현 | 단위 |
| 설정 UI (슬라이더 등) | 미구현 | 현재는 INI 파일과 단축키만 있음 |
| 정식 PC 1.0.1 입력 백엔드 (BepInEx/Harmony) | 미구현 | 미검증 |
| 화면 기반 대체 백엔드 | 미구현 | CUNeural에 재사용할 화면 인식 코드가 없음 |
| CI | 구현 | Core 테스트만 실행(게임 DLL이 없어 컴파일 검사는 로컬 전용) |

## Phase 2 이후

FallAssist는 공유 Runtime의 지면 예측과 잡기 가능 판정을 이용한다. 기본 설정은 꺼짐이다. 쿨다운은 추정하며 실제 입력과 착지 결과는 미검증이다.

MiningAssist는 관측한 곡괭이 반동만 보정한다. AutoHands는 사용자가 제공한 키패드 입력과 보정 좌표를 받는 API 단계다. 두 기능 모두 실게임 미검증이다.

LedgeProtection, SmartGrip, AutoBalance, 키패드 외 미니게임 컨트롤러,
InteractionAssist, TremorCompensation, ToolAssist, MedicalAssist, EnergyAssist, EmergencyAssist,
InventoryAssist, AdaptiveAssist — **모두 미구현.**

## Phase 1에서 발견한 사항

- 미니게임 손은 의식 100%일 때 과소감쇠된다. 포인터를 목표에 바로 두면 10% 넘게 오버슈트한다
  (`MinigameHandModel` 테스트). AutoHands에는 감쇠 제어가 필요하다.
- 포트는 F6/F7/F8을 이미 사용한다. Assist 기본 단축키를 F10/F11로 정했다.
- 포트 터치 버튼은 엣지 방식이라 가상 키 공유에 한계가 있다([input-arbitration.md](input-arbitration.md)).
- `Body.jumpCooldown`은 private이라 읽지 않는다. 잡기 판정을 할 때 점프 직후 0.5초 동안은 "알 수 없음"으로
  다뤄야 한다.

## 실제 게임 검증 기록

| 날짜 | 빌드 | 기기 | 항목 | 결과 | 비고 |
|---|---|---|---|---|---|
| — | — | — | (아직 없음) | — | — |
