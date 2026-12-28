# Cross-Platform Photorealistic Game Foundation

Portable three-dimensional game simulation core with thin Unity and Unreal adapters.

The first benchmark is intentionally small: one player, one solid fence, fixed-step movement, gravity, jump, collision, deterministic events, and save/reload. The renderer and engine are not authoritative; the core owns state and consequences.

## Layout

- `core/` portable C++17 authoritative simulation
- `tests/` deterministic contract tests
- `adapters/unity/` Unity-side C# adapter scaffold
- `adapters/unreal/` Unreal-side C++ adapter scaffold
- `docs/` engine-neutral contract and validation notes

## Build

`cmake -S . -B build && cmake --build build && ctest --test-dir build --output-on-failure`

## Canonical repository

This directory belongs under the canonical games repository on its main branch, not in an independent nested Git repository. The project includes assets/ for source and exchange formats, scripts/ for validation, and docs/machine_setup.md for verified machine paths and limitations. Unity and Unreal integration are adapter scaffolds, not production-ready engine integrations.
