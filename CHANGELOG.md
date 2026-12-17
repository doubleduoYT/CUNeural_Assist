# Changelog

## Unreleased

### Phase 0
- Research report on the real game (official 1.0.1 and mobile port v13.2.2) and the CUNeural /
  CUNeural_Navigator repositories: input paths, minigame catalogue, grab/climb rule, impact damage,
  mining recoil, feasibility per module (`docs/phase0-research.md`).

### Phase 1 (in progress)
- Core library (`netstandard2.0`): game snapshot interface, input arbiter, module manager with level
  gating and fault isolation, safety gate, latched emergency stop, INI config, diagnostics with
  mandatory `data_source`, physics prediction (trajectory, fall risk, grab reach, minigame hand model),
  PID controller, in-game input loopback test module.
- Mobile-port adapter: state reader, `HGInput` input backend, host and overlay. Compiles against
  the real port assemblies; not yet run in the game.
- 60 unit tests; CI runs them.
