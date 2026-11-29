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
