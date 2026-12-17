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
