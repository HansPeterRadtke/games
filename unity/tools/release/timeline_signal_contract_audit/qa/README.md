# Private source QA for HPR Timeline Signal Contract Audit

The pure C# test runner validates missing signal IDs, absent same-prefab receiver, absent saved reactions, missing persistent callbacks, duplicate legitimate markers, deterministic findings, strict count/ID limits and fail-closed incomplete reports. The independent installed Unity API compiler references original Unity 2022.3 and Unity 6000.6 Editor/Engine managed libraries. Optional Unity Timeline is loaded only reflectively and is not embedded in buyer code.

QA is not included in the buyer Assets root. Actual Unity native Editor import/GUI/Play Mode/Player test remains unperformed because of a prior denied native workload. No commercial release rights were granted.

An additional synthetic Unity Editor source-only scanner test calls the ACTUAL buyer scanner code against first-party fake UnityEngine, UnityEditor and optional Timeline APIs. It checks cancellation, source completeness, nested marker tracks, missing reaction fields and guaranteed prefab unloading. Fake APIs are TEST ONLY and never shipped to the buyer. The pure classifier explicitly reports coverageComplete false on every malformed or rejected input.
