# Changelog

## Unreleased source correction
- avoid the legacy keyboard API in New-only demo projects; use an optional separately constrained Input System adapter while preserving legacy and Both behavior
- isolate the Package Manager sample scene and its ability/effect references with distinct sample metadata; preserve the original package demo and existing consumer projects
- declare Unity UI as a package dependency for the saved demo and scene builder; explicitly reference its runtime assembly
- native Unity 6000.4.0f1 clean embedded-package import resolved UGUI 2.0.0 transitively, all 35 relevant EditMode cases passed, and the separate demo validator passed; the FPS saved dependency record was regenerated in an isolated copy. The development version remains 0.1.0 pending separate retail release approval; no released archive is replaced.

## 0.1.0 - 2026-03-28
- removed the package dependency on `com.hpr.core`
- replaced generic HUD/status events with package-owned ability events
- added standalone demo validation and release documentation
