# Original private HPR Git Asset Identity Audit

New distinct Editor utility, separate from the existing Package Boundary Audit (installed vendor snapshot upgrades), Unitypackage Archive Preflight (raw archive comparison), Scene Identity Guard (serialized local GameObject identities) and Prefab Source Chain (serialized prefab dependencies). This tool compares actual local Git HEAD/index/working tree asset metadata. It is intended as a possible optional release/handoff capability of the integrated preflight suite, not another automatic standalone listing.

## Buyer problem and current market evidence

A real Unity developer reported a prefab that existed locally but was missing in Linux builds; the developer confirmed the cause was an untracked local metadata ID change, causing source references to resolve on the local machine but not the repository: https://discussions.unity.com/t/prefab-referenced-from-starting-scene-missing-from-build/1673693 (August 2025). Another developer discussion describes missing scripts from lost Unity GUIDs: https://discussions.unity.com/t/how-do-i-find-out-and-fix-the-warning-the-referenced-script-on-this-behaviour-in-this-object-is-missing/1691140 (October 2025). Unity's own September 2025 technical article describes malformed saved YAML and reference errors: https://discussions.unity.com/t/unity-6-2-catching-and-fixing-malformed-asset-prefab-or-unity-files-before-they-break-your-project/1684262 .

Competition is strong. Project Review provides baseline comparisons and build-readiness guards; RefSafe Pro supports changed-asset scans and CI; Project Validator has 21 general rules; Release Check Pro covers build and asset release analysis. Source URLs:
- https://assetstore.unity.com/packages/tools/utilities/project-review-380456
- https://assetstore.unity.com/packages/tools/utilities/refsafe-pro-project-validator-cleaner-363422
- https://assetstore.unity.com/packages/tools/utilities/project-validator-410282
- https://assetstore.unity.com/packages/tools/utilities/release-check-pro-game-asset-validator-401728
- https://assetstore.unity.com/packages/tools/utilities/odin-validator-227861

Those public product descriptions establish substantial overlap, not paid buyer conversion, actual competitor revenue or demand for this exact narrower Git check. Existing native-tested integrated Project Preflight and Gameplay Suite retain priority. The new capability is only a candidate for a differentiated integrated handoff workflow. Time-to-cash, price, likely sales, refund/support costs and net owner earnings remain unknown. Do not submit a low-differentiation standalone product. The single existing seller controls commercial review and separate authorized publication.

The private real Git source tests live in qa, excluded from buyer Assets. Exact verified native/source test results are in receipt-bound protected producer evidence; prior native workload denials for other products are not retried. No new 3D model or catalogue registration is involved.

## November 30 market correction and second revision

Direct official competition is stronger than the earlier marketplace-only comparison. Unity's August 2026 CLI release added an Editor-free, license-free project integrity check for missing/orphaned metadata, duplicate GUIDs and merge conflicts. October restored the checks; September fixed false metadata warnings inside native plug-in containers. The November release notes continue to describe this command. Unity CLI also offers version-control health, status, hooks and change analysis. Sources (official, checked November 30): https://docs.unity.com/en-us/unity-cli/release-notes/2026/august ; https://docs.unity.com/en-us/unity-cli/release-notes/2026/september ; https://docs.unity.com/en-us/unity-cli/release-notes/2026/october ; https://docs.unity.com/en-us/unity-cli/release-notes/2026/november ; https://docs.unity.com/en-us/unity-cli/reference/uvcs-commands .

A March 2026 developer reported grey UI and missing prefabs after another teammate pulled the repository, despite attempted LFS recovery; forum replies suggested metadata identity desynchronization, not a verified resolution of the original bug: https://discussions.unity.com/t/unity-ui-link-missing-after-github-pull/1711961 . The official Unity explanation distinguishes file GUID and internal object fileID: https://docs.unity.com/en-us/engine/6000.7/manual/assets-and-media/assets-managing-runtime/assets-direct-reference . These are concrete pain and API facts, not paying demand.

Commercial decision: do not market this as a standalone general metadata validator. Differentiate by exact committed/staged/saved ID comparison, identifying actual saved scene/prefab reference candidates and an integrated Editor workflow. Broad official CLI features may also overlap this; no exclusivity or revenue claim. Keep the integrated Project Preflight/Gameplay products above speculative thin standalone listings. Seller must review customer value, price, support and commercial rights before any authorized submission.

This second private revision corrects false positives inside opaque native plug-in containers, adds missing committed/staged folder metadata diagnostics, rejects malformed duplicate GUID fields and conflict markers, and provides bounded earlier-identifier saved reference tracing with independent incomplete coverage. It improves human-readable UI and preserves the original seven asset identifiers. No v1 native acceptance is silently inherited; see the exact new native and source receipts.
