CUNeural Accessibility | 0.1.0-alpha | Windows x64
Official Casualties: Unknown 1.0.1 only. Offline single-player, stock game assembly.
Use a disposable save. No multiplayer, mobile, newer builds or other input mods.
This local test kit contains no game files. No trained weights are required.

INSTALL / 설치
1. Close the game. Extract exactly one ZIP outside the game directory. Use the
   Accessibility Bundle for both features. Do not stack the individual packages.
2. Run Install.cmd and enter the directory containing CasualtiesUnknown.exe.
   The script verifies the game and files. It downloads BepInEx 5.4.23.6 x64
   from the official BepInEx GitHub release if needed. For offline install put
   BepInEx_win_x64_5.4.23.6.zip beside Install.ps1. The SHA-256 is pinned.
3. Existing loader settings are preserved. In BepInEx/config/BepInEx.cfg use
   [Chainloader]
   HideManagerGameObject = true
   This setting was necessary for Unity update callbacks in the Wine test.
4. If PowerShell is restricted, install that loader manually and copy the
   BepInEx/plugins/CUNeural folder into the game's BepInEx/plugins. Never
   overwrite old plugins. Move the earlier CUNeural folder out of the game first.
5. Start offline. Check BepInEx/LogOutput.log for 'Installed scoped 1.0.1 input
   hooks' and, where installed, 'Navigator registered on shared PC host'.

게임을 종료하고 ZIP 하나만 별도 폴더에 압축 해제하세요. 둘 다 쓰려면 번들을
선택하세요. Install.cmd를 열어 게임 실행 파일이 있는 폴더 경로를 입력하세요.
기존 모드 파일은 게임 밖에 백업하세요. BepInEx 설정은 위와 같이 확인하세요.
오프라인 싱글 플레이의 테스트 세이브에서만 사용하세요.

CONTROLS / 조작
F10 toggles emergency stop for both clients. F7 toggles local motion and input
recording. Open Validate.html in Edge and select the resulting CU-*.csv under
BepInEx/config. No network, codes, screenshots or pointer coordinates are recorded.
F10은 공동 긴급 정지, F7은 로컬 기록 시작 및 종료입니다. Validate.html에서 CSV를 여세요.

Assist: F8 opens the settings panel and suspends automation. Save to close.
Fall protection is opt-in at Minimal or higher. Mining is opt-in at Smart or
higher. Full permits explicit F9 hand actions. F9 again or Escape cancels.
At an empty keypad type your own digits after F9, then press Enter. For the
standard crank press F9 with adequate charge capacity and stamina. With a pick
equipped, aim in the upper lock ring and press F9 to hold that chosen angle.
No code or lock answer is read. Misses and tool wear remain possible.
F8에서 한국어와 강도를 선택하세요. 낙하 보호와 채굴 보정은 기본으로 꺼져
있습니다. 전체 단계에서는 F9로 손 보조를 시작하고 F9 또는 Esc로 취소합니다.

Navigator: use the round button at top right and click a reachable destination.
Movement keys or Cancel stop the route. The gear opens settings. The deterministic
controller is the default. Navigator-only includes the common PC host and Core
libraries. Without Assist.enabled it registers no Assist modules.
우측 상단 원형 버튼을 누르고 목적지를 클릭하세요. 이동 키로 취소할 수 있습니다.

TROUBLESHOOTING / 문제 해결
No controls: check game hash, HideManagerGameObject, stop state, level, focus,
module toggles and duplicate plugins. Do not bypass the build ID check. Records
can contain play-session data. Inspect before sharing. Only use examples as a
reference for the corresponding BepInEx/config file. Never set CUNAV_TRIALS in
normal play. The test harness can automatically move the player.
Remove: close the game and move BepInEx/plugins/CUNeural outside the game.
Keep the loader if another mod uses it. Restore previous settings from your backup.
Known limits: headless Wine checks do not validate Windows rendering, UI fonts,
real keyboard timing, fall catches, recoil, hand effects or all terrain.
