# Development handoff

Assist branch `codex/phase2` starts at `edd7a7d`, directly after `bdd43fa` on
`claude/hopeful-noether-moer26`. No PR opened. Run `git log --oneline edd7a7d..HEAD` for milestone IDs.
The shared commit had no separate push run. Phase 2 push run 50007058729 passed.
Baseline Release tests passed 74/74. Fall milestone passed 89/89 including simulated
catches, steering, jump clocks, stale items, overrides and failed catches.

FallAssist defaults off in the port. Uses shared arbitration and existing movement guard.
Only observed Climbable paths qualify. Port compatibility-only objects, unknown terrain,
missing collider and absent ground hits are unsupported. A grab may still leave downward
speed. Cooldown is estimated. Ground sampling uses the root collider and static surfaces.
Game member names for effective force/speed follow snapshot comments and need verification.
Active item identity only. Category, flags, condition and muscle health remain unknown.

No real assembly build or gameplay validation in this environment. First run
`dotnet build tools/compile-check -p:CuManagedDir=<Managed>` with Windows v13.2.2.
Verify effective force/speed visibility, collider offset, ground mask, item metadata and
the compatibility grab path before enabling. Follow docs/port-integration.md offline.
Enable diagnostics_csv and debug_overlay, then module.fall_assist in a disposable save.
Compare identical falls with assistance off/on. Record frame, projected impact time,
tier, output owner, actual catch and damage. Try a low drop, distant rope, near rope,
ladder, vine, immediate regrab, ragdoll and manual lateral override. Expect no input
on safe or ineligible falls and immediate release on catch, override or F10.
Check failed attempts stop within 0.65 real seconds plus one update. Keep actual
logs separate from mock tests. Never commit Managed files or game content.

Next work includes mining, hand controllers, optional ownership, Navigator contracts
and separately verified PC 1.0.1 hooks.

## Mining milestone
Fall commit 7d9e2e5 passed Actions 50007832463. Release 94/94 including
five mining cases. Smart level, opt in. Only observed pickaxe cooldown rises with
matching recoil after near-rest trigger braking. Aim correction uses prior screen position.
No resource identification or verified live impulse multiplier. Test misses, tool changes,
aim drift, moving targets and manual takeover offline before use. No game build or run.

## Hands milestone
Mining 87f6f53 passed Actions 50007996593. Release 100/100. Full level only.
`AssistHost.Instance.Hands.EnterPlayerCode(code, visibleCentres, Time.unscaledTimeAsDouble)`
accepts explicit digits and calibrated visible button centres in window coordinates.
Cancel() discards the sequence. API only, no calibration or code entry UI yet.
One active pointer. No benefit verified for Q on keypad. All other games excluded.
Feedback adapts damping to observed consciousness and strength with bounded bias.
Test repeated digits, click latency, layout changes, tremor and override offline.
Press observations cannot prove that the keypad accepted a digit. No real build/run.

## Optional ownership milestone
Hands 5247044 passed Actions 50008220727. Release 104/104. Optional bridge builds
separately and tests use fake flag writers. See optional/HGInputOwnership for integration.
The port is unchanged. No live interception, real assembly build or gameplay test.

## Runtime v1
Optional ownership 2e1a0a8 passed Actions 50008374889. Release 106/106.
Navigator codex/runtime-v1 at 0848038 passed 19/19 Python tests (17 baseline).
Identical CSV cases exercise priority ties, manual lockouts, stop, online and
steered velocity. Python is offline only. Shared in-process clients must load one
Runtime assembly. No live Navigator transport, real compilation or in-game test.

## Port verification (supersedes earlier missing references)
Runtime 8a1b31a passed Actions 50008560633. Navigator 0848038 passed 50008531721.
Private draft Managed references located. Port v13.2.2 Release compilation passed
with zero warnings/errors. Release tests 109/109. Common Unity reader now uses
Body.col, actual force/speed, limb muscle health, item flags, condition, and active
slot swing multiplier. Port checks enabled compatibility component, binding, stamina
and nearby matching colliders. Its own scan can lag 120 ms. Reversed controls
disable corrections. Confirm catch and resource targeting manually. No gameplay run.

## Official PC milestone
Port cef2950 passed Actions 50008950895. Release 110/110, including shared client
unload/reload. Both Windows builds compiled with zero warnings/errors. Official PC
1.0.1 plus BepInEx 5.4.23.6 passed eight static call-site checks. See
optional/OfficialPC/README.md. Stock offline build only. No Harmony execution,
Windows gameplay or Android testing. PC support is narrower than the port.

## In-game hand command integration
PC 04c7d09 passed Actions 50009316103. Release 115/115. Both real Windows
reference builds passed. No game launched. Supersedes the API-only limitation.

At Full level with auto_hands enabled and keyboard connected, open an empty keypad,
wait for pointer lockout to expire, press F9 and type your known digits. Backspace
edits, Enter confirms. F9 or Escape cancels. The counter shows length only.
Check that each visible button is hit once and that a missed press cancels the
sequence. The solution is never read. No automatic retry. On standard HandCrankMinigame
use F9 for up to five seconds of rotation. Check release at stamina 20 or battery
99.5%, on pointer input, on F10, and when changing games. The distinct HG crank,
touch-only command entry and other games are unsupported. Q has no observed benefit
for these two single-pointer tasks. All medical and self-harm tasks are excluded.

## Terrain and safety verification
Hand commands 2aae20e passed Actions 50009647078. Local Release 130/130
(74 baseline, 56 added unit and simulation cases). This includes seven fall
override and inhibition cases from concurrent codex/alpha-windows d7d5fc5.
No changes pushed to that branch or codex/fall-assist. No open Assist PR at check.
Navigator codex/runtime-v1 0848038 still passes 19/19 and both vector directories match.

Mining now requires an observed BlockGround sweep and declines ambiguous building
or animal hits. It uses limb origin and swing multiplier and allows 90 ms for
observed recoil. It cannot confirm which block took damage. Guard tests cover
both axes and jump, including the unchanged two-second limit and one-second
cooldown across suspension. A shared stop during client tick cancels pending output.
Enable diagnostics_csv to record channel acquisitions, releases and gate changes,
without pointer positions or keypad values. PC writes BepInEx/config/CUNeural_Assist.csv.

Final local checks passed on both Windows reference sets (zero warnings/errors)
and the eight offline PC hook patterns. No Windows gameplay, Android build or
live ownership migration was tested. Next run the offline gameplay matrix above.
For current HEAD CI see the tests workflow filtered to codex/phase2 on GitHub.

## Live alpha for PC, codex/live-alpha
Started from 401adf1 and Navigator b6937d1, preserving prior branches.
Shared PC integration ba49833 passed Actions 50022325054. Navigator integration
80a3eba passed 50022330421. No outstanding PR found. No release or training.

The PC host patches four scoped methods and checks the 1.0.1 MVID. Both products
use it. Assist.enabled selects the local modules. Navigator is the only route
controller and submits keys to the shared arbiter. The resolved movement group
yields to a higher priority physical correction. F10 is shared. F8 suspends
assistance while editing levels, locale, toggles and strength. F7 records a local
CSV for tools/alpha/Validate.html. The desktop validation page was tested with
134 Wine samples in headless Chromium, including a terminal stop with no owner.
No private launcher or game material belongs in the packages.

Phase 3/4 alpha scope includes hand damping with measured residual adaptation,
explicit player-selected pick angle with release on stalled visible progress,
standard crank, visible battery HG crank and keypad. No hidden answers, consumables,
medical or self-harm automation. Fall steering is reduced by low stamina, injuries,
consciousness or strength and rejects steep or late landing approaches. Mining
adapts braking to observed speed response. Tests and simulations cannot establish
live catch rate or safety of tool use. Preserve backups and validate before use.

Verified Windows reference builds on PC and mobile with no compiler warnings.
14 PC input patterns verified. Wine 10 with Xvfb, BepInEx x64 5.4.23.6 and
HideManagerGameObject=true reached an actual generated world. A temporary launcher
in an isolated profile skipped the startup menu and requested a normal new run.
Assist alone observed the player. Navigator alone arrived on one route. Two combined
runs reached six targets (walk and crawl). Cancel, pause, unreachable and stop
passed on the later combined and standalone Navigator trials. A preliminary world
had no cancellation target. Graphical Windows input, live hand/mining/fall actions,
localization rendering, Android and later game versions remain unverified.
Test instructions and loader options are in tools/alpha/README.txt. Build the PC
project and Navigator in Release, then run python tools/alpha/package.py with
the Navigator checkout and local output directory. The standalone installer
was tested with PowerShell 7 on Linux using a local loader ZIP, including refusal
of an existing install. The Windows shell and online download remain untested.

Final regression run passed 144 Assist cases and 42 Navigator cases including Mono
parity. Navigator 617725d passed 50023647052. An additional combined run reached
three more destinations. Cancellation and unreachable passed, no suitable target
was available for the stop and pause cases on that terrain. Treat skipped cases
as missing evidence. See the current branch push workflow for the latest CI.
