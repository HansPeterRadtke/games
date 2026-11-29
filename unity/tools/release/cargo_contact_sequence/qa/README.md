# Private first-party cargo contact source QA

The buyer Assets contains only three original HPR C# scripts plus buyer docs and original GUID metadata; this qa folder is NOT distributed.

The pure planner source checks use 180 randomized plans and more than 144,000 original checks over geometric anchor continuity, six phase boundaries, no independent cargo teleport, explicit grounded dock, speed and distance limits, illegal/NaN values, no automatic snapping, user source input immutability and repeatability.

The original runtime player source is compiled and run against TEST-ONLY fake Unity Transform, Rigidbody, Time, ContextMenu and MonoBehaviour objects. It validates hierarchy and source pose refusal, no auto physics control, pause/resume, external scene drift stop, profile snapshot and full seventeen-second playback. The original Editor Inspector is similarly executed against a TEST-ONLY fake UnityEditor API and cannot move objects during source inspection. Original runtime and Editor C# source are separately compiled against the real installed Unity2022.3.22f1 and Unity6000.6.8f1 Engine/Editor managed assemblies, with no runtime UnityEditor dependency.

All of these are SOURCE-ONLY and simulated-gui checks. No Unity Editor source was run, no Play Mode, imported Scene, render screenshot, real animation or legal buyer acceptance exists under the previous denied native workload. Private evidence and a genuine future native author/buyer acceptance are separate prerequisites for any commercial release.

Buyer usability source check: the Inspector source time slider automatically fits the actual plan length rather than always showing a 360-second range, and the first-party fake Editor API asserts a seventeen-second maximum for the default example plus bounded diagnostic fallback for invalid profiles. This is simulated Editor source, not real native visual acceptance.

Runtime visual-skip regression: original source previously accepted Advance(17f), which jumps all intermediate pickup and drop poses in ONE rendered frame despite a mathematically valid trajectory. New first-party tests invoke the actual Unity-adapter source with repeated 0.1-second frame steps and separately assert that oversized Advance deltas fail closed with no applied transforms, no elapsed-time advancement, and an explicit reason. Native Editor visual smoothness is still unverified.
