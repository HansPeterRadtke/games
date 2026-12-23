# HPR Automation Compatibility Preflight — private source candidate 0.1.1
Read-only local Editor diagnostic for Unity automation compatibility. It reports the actual Unity Editor version and resolved com.unity.pipeline generation from saved project files, warning when a pre-1.x Pipeline package predates Unity's current 1.x command-stability policy. It does not run, install, upgrade or contact Unity CLI/Pipeline and does not claim every 1.x CLI/agent/plugin combination is compatible. Private evaluation only.


## Diagnostic boundary

The scanner resolves `com.unity.pipeline` from its matching package object in `packages-lock.json`, rather than searching for the next `version` string anywhere after the package name. This keeps the diagnostic deterministic when lock-file entries contain additional nested objects or unrelated version fields. The package remains read-only and private.
