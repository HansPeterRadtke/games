# HPR Automation Compatibility Preflight — private source candidate 0.1.2
Read-only local Editor diagnostic for Unity automation compatibility. It reports the actual Unity Editor version and resolved com.unity.pipeline generation from saved project files, warning when a pre-1.x Pipeline package predates Unity's current 1.x command-stability policy. It does not run, install, upgrade or contact Unity CLI/Pipeline and does not claim every 1.x CLI/agent/plugin combination is compatible. Private evaluation only.


## Diagnostic boundary

The scanner resolves `com.unity.pipeline` from its matching package object in `packages-lock.json`, rather than searching for the next `version` string anywhere after the package name. This keeps the diagnostic deterministic when lock-file entries contain additional nested objects or unrelated version fields. The package remains read-only and private.

## Buyer evaluation workflow (Unity 2022.3.22f1)

1. Import the private `.unitypackage` into a disposable Unity project. Do not import it into a production project solely for evaluation.
2. Open **Tools > HPR > Automation Compatibility Preflight**.
3. Click **Review saved project state**. The window reads `Packages/manifest.json` and, if present, `Packages/packages-lock.json` from the open project. It does not write either file.
4. Check the displayed Unity Editor version, resolved Pipeline version, and any diagnostic findings. A `REVIEW` result is a prompt for human inspection, not an automatic package-upgrade instruction.

The following diagnostic outcomes are expected:

- `NO_RESOLVED_PIPELINE`: no Pipeline declaration was found in the saved manifest.
- `PIPELINE_LOCK_FORMAT`: Pipeline is declared, but the lock file has no `dependencies` object (including a missing lock file).
- `PIPELINE_UNRESOLVED`: Pipeline is declared, but its resolved version could not be read from its matching lock entry.
- `PIPELINE_VERSION_INVALID`: the resolved version does not start with a numeric major version.
- `PRE_1_PIPELINE`: the resolved Pipeline major version is below one.
- `STABLE_1X_POLICY`: the resolved Pipeline major version is one or later; this does not establish compatibility of installed automation clients.
- `PROJECT_FILES_UNREADABLE`: the project files could not be read; inspect file access and project state.

## Verified scope and limitations

The private version 0.1.2 package was imported and compiled in a fresh Unity **2022.3.22f1** Editor project. Its imported C# script GUID and `Assembly-CSharp-Editor` identity were checked by a separate native Editor verification run. This does not establish GUI usability on every platform, compatibility with Unity 6, or Asset Store acceptance. No screenshots, sample projects, or Unity Pipeline binaries are included in this minimal package. The source candidate now contains a Unity Asset Store buyer-license notice. It does not itself constitute publication or a sale; buyer rights arise only after a valid Asset Store purchase under the applicable Unity Asset Store EULA. See `LICENSE.md` and `ThirdPartyNotices.md`.

## Asset Store seat requirements

This package is an Editor extension. If published under Unity Asset Store terms, the publisher must verify the product is configured with the correct Extension license type. Unity's current EULA FAQ states that an Extension asset requires a seat to be purchased and assigned for each person who installs it in a project. Confirm the final license type and seat workflow in the Publisher Portal before listing; this source package does not administer seats.
