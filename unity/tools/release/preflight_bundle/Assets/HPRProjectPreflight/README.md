# HPR Project Preflight

Read-only Unity Editor diagnostics for Input Readiness, Animator Controllers, saved rendering assets, and the resolved com.unity.pipeline package state used by automation workflows. Open **Tools > HPR > Project Preflight Bundle**, then select **Run Input + Animator + Rendering audits (read only)**. The separate Input, Animator and Rendering auditor windows remain available.

The package contains exactly four namespaced first-party vendor folders: `Assets/HPRInputReadiness/`, `Assets/HPRAnimatorContract/`, `Assets/HPRRenderReadiness/`, and `Assets/HPRProjectPreflight/`. The scripts are **Editor-only**, and the default audit does not write assets, edit Player Settings, install packages, modify Animator Controllers, or upload files. Independent descriptions and limitations are in the Input, Animator and Rendering folders' READMEs. This bundle does not fix code or guarantee animation/runtime correctness. Results may be incomplete and must be interpreted with all three scanners' scope and safety limits.

## Pipeline compatibility

The combined audit also reads the saved project package manifest and lock file without writing them. It reports whether `com.unity.pipeline` is absent, unresolved, malformed, invalid, pre-1.x, or in the 1.x command-stability generation. A 1.x result is a compatibility signal only; it does not certify every CLI, agent skill, or project extension.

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

**Commercial candidate; not yet published.** The current source candidate is intended for integration into the existing HPR Project Preflight product. Native import/Editor compilation was verified in Unity 2022.3.22f1 for this combined module. See LICENSE.md and ThirdPartyNotices.md for buyer terms, AI disclosure and provenance. A separate receipt for this exact archive and Editor version must be retained for acceptance evidence. Historical acceptance of another archive does not establish this revision's compatibility. Seller must complete the combined-package review before submission.
