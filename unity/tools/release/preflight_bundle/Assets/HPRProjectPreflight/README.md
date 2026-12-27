# HPR Project Preflight

Read-only Unity Editor diagnostics for Input Readiness, Animator Controllers, saved rendering assets, plus Unity 7 CoreCLR migration risks and the resolved com.unity.pipeline package state. Open **Tools > HPR > Project Preflight Bundle**, then select **Run Input + Animator + Rendering audits (read only)**. The separate Input, Animator and Rendering auditor windows remain available.

The package contains one Assets/HPRProjectPreflightSuite/ root with four first-party audit modules and a Unity 7/CoreCLR migration audit: HPRInputReadiness, HPRAnimatorContract, HPRRenderReadiness, the combined HPRProjectPreflight window, and the Unity 7 migration scanner. Results must be interpreted with each audit's scope and safety limits.

## Pipeline compatibility

The combined audit also reads the saved project package manifest and lock file without writing them. It reports whether `com.unity.pipeline` is absent, unresolved, malformed, invalid, pre-1.x, or in the 1.x command-stability generation. A 1.x result is a compatibility signal only; it does not certify every CLI, agent skill, or project extension.

## Unity 7 / CoreCLR migration review

The combined audit includes a conservative source-pattern scan for documented Unity 7/CoreCLR migration risks. A match is a **REVIEW_REQUIRED** finding, not proof that the project will fail after upgrade; no automatic code or project changes are made. The scan is bounded to supported source/configuration file types and safe file-count and size limits. A clean result means no covered pattern was found in the checked files, not that the project is fully compatible with Unity 7 or CoreCLR.

## Review the results

The combined window groups findings by module, severity, rule and source asset. Use **Search findings**, **Area** and **Severity** to narrow the list. Select **Inspect group** to page through every retained original location and explanation. **Select source asset** highlights only a source whose saved identity still matches the audit. Project, Undo, Play Mode or rendering-folder changes mark the displayed report historical; re-audit before navigation or UI export. Source identity checks are bounded to 256 paths, eight MiB per file and 32 MiB total per audit, including metadata. Unsupported, dirty, linked, oversized or unverified sources remain readable as findings but must be inspected manually. This does not certify unchanged dependencies or all project files. Return to matching groups or clear the filters without changing the scan result.

Input and Animator are project-wide checks. An optional saved Assets folder narrows only Rendering. The rendering scanner detects missing shader references and reviews empty material slots and recognized shader-family mismatches. It does not convert materials.

- **ISSUES_FOUND:** definite diagnostic findings in the checked scope.
- **REVIEW_REQUIRED:** potential issues need inspection.
- **INCOMPLETE:** coverage is not established, including missing or unfamiliar report data.
- **NO_ISSUES_IN_CHECKED_CONTRACTS:** none of the covered rules matched.

A filter with no matching groups is not a successful audit. The overall outcome takes account of both module summaries and individual findings. Unknown or missing finding data never silently becomes a clear result. Informational notices alone do not constitute a risk. A definite issue cannot be hidden by an incorrectly low module count.

Choose **Export combined JSON to NEW file** for the retained original module records and the same conservative overall result shown in the Editor. Select a new absolute JSON filename outside the project. Existing files, linked directories and outputs exceeding four megabytes are refused. The result shows whether export succeeded. No scan automatically changes assets or settings.

## Scope and evaluation

The individual module READMEs explain their coverage, limits and expected false positives. Results are not a guarantee of animation playback, input behavior, shader variants, rendering compatibility or Player correctness. For large projects, inspect incomplete coverage rather than treating a scan cap as a pass. Test the actual target Unity version and rendering environment before release.

Commercial Editor extension. The suite is distributed as a single first-party package under the buyer terms in LICENSE.md and the provenance and AI disclosure in ThirdPartyNotices.md.
