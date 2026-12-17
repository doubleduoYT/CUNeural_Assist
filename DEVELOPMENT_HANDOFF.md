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

## codex/fall-assist
Integrated codex/phase2 7d9e2e5 (CI 50007832463 passed) after it appeared
during development. Retained its shared runtime and single FallAssist.
The superseded a0ba0e3 branch failed Jump override in run 50007821318 because
Phase 1 only applied player activity after module decisions. Keep this regression
on the pre-tick implementation plus stop, focus, invalid, online and minigame tests.
No change to the port relative to phase2. No deployment. PPO belongs to Navigator.
