# Unity native candidate — Animation Event Receiver Audit

This is a genuinely new first-party private product, distinct from HPR Animator Contract Audit (controller/Blend Tree **parameters**) and HPR FBX Clip Identity Audit (clip GUID/time). It checks **legacy native AnimationEvent method receiver contracts** on saved prefab Animator GameObjects and exact duplicate timestamp/name warnings without editing project files. It does not replace the broader paid commercial Animation Events system or the project-wide Animation Tools Missing Reference Finder.

All deliverable buyer files must be inside `Assets/HPRAnimationEventAudit/` only. `qa/` is producer-only and must never ship. The source copyright/rights are private until the single seller verifies commercial terms, provider policy, model-assisted production disclosures, and actual buyer value. No purchases, external publication, Asset Store upload or customer claims are permitted by this source.

Native test and visual acceptance belong in private production evidence; initial acceptance target is patched Unity 6000.6.8f1 on Linux with no runtime or render pipeline dependency. Later versions, other platforms, legacy Animation, package prefabs and dynamic controllers require independent checks. A technically passing native package is not buyer-tested or approved for sale.

## Native Unity six point six fast Play Mode acceptance

The separate private QA script `qa/HprFastPlaymodeAcceptance.cs` has been run in
an independently imported buyer project with the eight-prefab ten-event native
fixture. It actually entered Play Mode with `DisableDomainReload` enabled,
scanned in Play and Edit states and restored its previous Editor settings. The
real test receipt and Editor logs remain in private producer evidence. This
test-only file is **outside `Assets/HPRAnimationEventAudit`** and must **never**
be shipped in a buyer package. It requires a private fresh native fixture
project and a create-only `HPR_EVENT_AUDIT_PLAYMODE_RECEIPT` environment path;
launching it requires prior current resource-broker admission. The real QA was
run in patched Unity 6000.6.8f1 only; no Unity twenty twenty-two fast-play
claim or final platform certification follows.

## Saved dispatch configuration revision — source only

The December 4 revision adds separate review observations for saved disabled
Animator components and inactive GameObjects or ancestors, once per Animator
with events. Receiver defects are still reported because runtime activation
can change dispatch. It does not certify runtime Animator.fireEvents,
selected payload compatibility or actual event delivery. Existing asset
GUIDs are unchanged. The earlier native and fast Play Mode receipts above
belong to the previously tested package, not this source revision.

The shared producer-only clip_binding_matrix/qa project includes a saved
dispatch fixture and checks the prior receiver regressions. The revised
source and fixture compile against the installed Unity 2022.3.22f1 and
6000.6.8f1 APIs; native acceptance is still outstanding. The current native
Editor launch stopped before loading a project with no active Unity license.
No new buyer package or release approval follows.
