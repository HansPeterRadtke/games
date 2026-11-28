# New private Unity product — HPR Managed Reference Recovery Risk Audit

A first-party read-only Unity Editor inspector for missing `[SerializeReference]`
types, distinct from the Animation Event Receiver Audit, Animator Contract,
FBX Clip Identity and package boundary/Build Scene audits. The concrete problem
is risk of serialized managed-reference data loss during class/assembly renames
and prefab edits. It does not modify or repair data, run network requests,
show serialized field contents or depend on paid components.

The buyer-facing deliverable source is ONLY `Assets/HPRManagedReferenceRisk/`.
The producer-only `qa/` native fixtures must not ship. The exact native-tested
versions, real screenshots and buyer-ready status must be separately verified
in protected seller evidence before any claims or distribution. All rights
remain private pending current approved commercial provider terms and a suitable
buyer EULA.

## Domain Reload–disabled fast Play Mode native QA

The separate producer-only `qa/HprManagedRiskFastPlaymodeAcceptance.cs` checks
true Unity six Editor Edit → Play → Edit transitions with Domain Reload
disabled. It reads the same saved actual broken-type fixture in both states and
verifies prefab, ScriptableObject and package manifest bytes remain intact; it
restores the original Enter Play Mode options. It requires the isolated native
buyer fixture and a unique create-only `HPR_MANAGED_RISK_PLAYMODE_RECEIPT`
environment path and must never be exported in a buyer package. Actual Play
Mode acceptance must be observed separately before claiming it passed.
