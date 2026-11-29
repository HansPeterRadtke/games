# PRIVATE first-party source-only QA for HPR Cue Clock

These original test doubles, standalone source contracts, authored C# projects and original deterministic source randomization are not in the buyer's Assets/HPRCueClock root.

run_core_contract.sh tests hundreds of randomized short-frame and long-skipped-frame source plans using the actual pure first-party clock source. It tests zero-time events, same-time ordering, duplicate/invalid IDs, time bounds, pause/resume, no automatic replay, side-effect-throwing listener UNCERTAIN without automatic retry, stable snapshots, reentrant callback suppression, and same cue order across fast vs lag updates. A large skipped frame MAY attempt many cues in ONE rendered frame and does not recover missed visual keyframes.

run_runner_contract.sh uses a private first-party fake UnityEngine, UnityEvent and MonoBehaviour API only, and executes the ACTUAL buyer HprCueClockRunner source. It verifies a user needs explicit TryBegin, actual UnityEvent-style callback order and count, callback snapshot, Pause/Resume, no automatic restart, source rejection before any effect, logging of uncertain UnityEvent exceptions and refusal of implicit replay.

run_inspector_contract.sh uses a private first-party fake UnityEditor API executing the ACTUAL buyer HprCueClockInspector code. It verifies a missing source profile is rendered as INCOMPLETE, a valid source is shown READ ONLY and no callback is invoked by an Inspector repaint, and completed runtime attempted count displays without replay.

run_installed_unity_source_compile.sh compiles the real original buyer Runtime-only and Editor+Runtime C# source against the actual installed Unity2022.3.22f1 and Unity6000.6.8f1 public managed modules using isolated temporary C# project builds. This does not launch the Unity Editor or build a Player.

No test herein establishes real Animator-state behavior, true Unity GUI usability, UnityEvent persistent Inspector serialization, native Unity import, sound/visual sync, scene functionality, persistent/network exactly-once, or buyer release readiness. The previously denied native Unity workload MUST NOT be re-run or rerouted.

Uncertain side-effect UI regression: an exception after the callback may mean a state change already happened. The Unity runner logs the first uncertainty exactly once, does not log storms on subsequent Advance attempts, and StopWithoutReplay preserves the clear UNCERTAIN status instead of hiding it.

Lifecycle regressions: stop from inside callback, simultaneous stop and exception, frozen attempted-cue evidence against mutable listener input, completion not masked by later Stop, inactive component guard, simulated OnDisable inside dispatch, re-enable without replay, 120 randomized stop prefixes including tied timestamps, and invalid source edits not hiding prior uncertainty in Inspector. All Unity callback lifecycle doubles remain synthetic; actual native disable/destroy/scene unload behavior requires separate native acceptance.
