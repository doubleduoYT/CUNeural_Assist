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


## codex/fall-assist
Integrated codex/phase2 7d9e2e5 (CI 50007832463 passed) after it appeared
during development. Retained its shared runtime and single FallAssist.
The superseded a0ba0e3 branch failed Jump override in run 50007821318 because
Phase 1 only applied player activity after module decisions. Keep this regression
on the pre-tick implementation plus stop, focus, invalid, online and minigame tests.
No change to the port relative to phase2. No deployment. PPO belongs to Navigator.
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

## Integrated snapshot
codex/fall-assist fbc9ed0 passed 96/96 in 50007997085. Integrated concurrent
codex/phase2 through 8a1b31a. Contract directory matched Navigator 0848038
byte for byte. Next verify desktop hooks with local references, calibrate
grab and recoil in Windows and collect ground observations for ledge protection.
Neither mobile deployment nor a plugin release is authorized.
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

## Windows alpha
codex/alpha-windows integrates 1e9428a and 2aae20e at d7d5fc5
(CI 50009994751). The official PC plugin now emits focus, inhibit and channel
mask changes for the external monitor. Package version 0.1.0-alpha uses
BepInEx numeric metadata 0.1.0. Official PC 1.0.1 local reference compile
and eight Cecil call-site checks passed. Local Release tests 122/122.
No Windows execution. Keep F10 and physical overrides in the first manual test.
No mobile files in the package. Shared runtime dependencies stay one-way.

Verified e6a9630 with Actions 50010889492. The official PC example disables
each feature until explicitly enabled. No destination planner or release.
The monitor and paired package builder are in Navigator codex/alpha-windows.
