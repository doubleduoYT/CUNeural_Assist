# 모바일 포트에 넣는 방법과 게임 안 테스트

대상: Casualties: Unknown Mobile(HGSoft) v13.2.2 계열 Unity 프로젝트(Unity 2022.3.62f3). 이 문서의
단계는 **아직 실제로 수행해 보지 않았다.** 이 환경에서는 Unity 에디터와 게임을 실행할 수 없다.

## 1. 소스 복사

포트 Unity 프로젝트에 다음 네 폴더를 복사한다(예: `Assets/Scripts/CUNeuralAssist/`).

- `src/CUNeural.Runtime/` 의 .cs 파일 (bin, obj 제외)
- `src/CUNeural.Assist.UnityCommon/` 의 .cs 파일
- `src/CUNeural.Assist.Core/` 의 `.cs` 파일 전체(`bin/`, `obj/`, `.csproj` 제외)
- `src/CUNeural.Assist.UnityPort/` 의 `.cs` 파일 전체

Assembly Definition 없이 `Assembly-CSharp`에 포함시키면 된다. 어댑터가 포트 클래스(`Body`, `HGInput` 등)를
직접 참조하기 때문이다. `AssistHost`는 `[RuntimeInitializeOnLoadMethod]`로 스스로 생성된다. 씬은 수정하지
않아도 된다.

IL2CPP 주의: 어댑터는 리플렉션을 쓰지 않는다. 코드 스트리핑으로 제거될 수 있는 멤버도 참조하지 않는다
(모두 게임이 직접 사용하는 public 멤버).

## 2. 설정 파일

첫 실행 때 `Application.persistentDataPath/CUNeural_Assist/assist.ini`가 생성된다. 예시는
[`config/assist.example.ini`](../config/assist.example.ini)에 있다. 기본값은 `level=Minimal`이고, 이
단계에서는 실제로 입력을 넣는 보조 모듈이 아직 없다.

## 3. 게임 안 확인 순서 (사용자 실행)

1. 싱글플레이로 월드에 들어간다.
2. **F11**로 디버그 오버레이를 연다. `State: ok`, `Inhibit: None`, 위치·속도가 실제로 바뀌는지 확인한다.
3. 일시정지(Esc), 콘솔(`)을 열고 `Inhibit`이 `Paused`/`MenuOrTextEntry`로 바뀌는지 확인한다.
4. 땅 위에 서서 **PageDown**을 누른다(입력 루프백 테스트). 캐릭터가 오른쪽, 왼쪽으로 몇 프레임씩 움직이고
   오버레이의 `input_loopback_test` 줄에 `PASS: ...`가 나와야 한다. 이 테스트는 보조 입력이
   `HGInput` → `PlayerCamera` → `Body.moveDir` 경로로 실제 게임에 전달되는지 확인한다.
5. 테스트 중에 A/D를 누르면 `aborted: player used the movement keys`가 나와야 한다(플레이어 우선).
6. **F10**으로 긴급 정지를 걸면 화면 왼쪽 위에 `ASSIST STOPPED`가 표시되고 `Inhibit`에 `EmergencyStop`이
   들어가야 한다. 다시 F10을 누르면 해제된다. 모바일에서는 세 손가락 탭으로 같은 동작을 한다.
7. Android: 터치로 이동하면서 4번을 반복한다. 터치가 있는 동안에는 테스트가 중단되고 키가 계속 눌려 있으면
   안 된다.

결과는 `docs/status.md`의 "실제 게임 검증" 표에 기록해 주면 된다(날짜, 빌드, 기기, PASS/FAIL, 비고).
`diagnostics_csv=true`로 두면 `CUNeural_Assist/diagnostics.csv`에 `data_source=actual` 이벤트가 기록된다.

## 4. 단축키

| 키 | 동작 | 비고 |
|---|---|---|
| F10 | 긴급 정지 켜기/끄기 | 포트가 F6(비행), F7(노클립), F8(멀티플레이 메뉴)을 이미 사용해서 피했다 |
| F11 | 디버그 오버레이 | |
| PageUp | 보조 수준 순환 (오버레이가 열려 있을 때만) | Off → Minimal → Smart → Full |
| PageDown | 입력 루프백 테스트 (오버레이가 열려 있을 때만) | |
| 세 손가락 탭 | 긴급 정지 (모바일) | |
