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

## Historical saved dispatch configuration revision — source qualification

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
6000.6.8f1 APIs; native acceptance was outstanding at that time. The original native Editor
launch stopped before project load because no active Unity license existed.
The later exact native qualification below supersedes that historical gate
only for the unchanged dispatch-review-r1 archive.


## December 11 — exact saved-dispatch revision native qualification

Legitimate existing Unity entitlement recovery had already been verified.
The exact private source ZIP SHA-256
`8d4dc00467bd5e65255af8f5033de51062e1dec1d69c8f0e8fdac024cccca0de`
retains all ten consumer files and six original GUID groups. The exact
10,341-byte native archive was exported in Unity 2022.3.22f1:
`1bbb067da928bf0a3ad001d4c9644ed10b79a0dab6ef564ef9760ab0b1b092ca`.
The original exact 2022 archive reproduced the omission of saved disabled
and inactive configuration reviews while preserving two latent missing
receiver findings. Importing the corrected archive into that same saved
buyer project retained all fixture bytes and yielded two disabled-component
reviews, one nested inactive-ancestor review and both missing receiver
findings. Active controls and an inactive controller without events did
not produce the new warning. Two referenced clips produce one configuration
review per Animator. Separate fresh buyer imports in 2022.3.22f1 and
6000.6.8f1 passed the original eight-prefab/ten-event fixture and the
additional six-prefab/ten-event saved-dispatch fixture with exact vendor
and saved fixture bytes preserved.

The actual Unity 6.6 saved-folder scan and review/failure filter controls
passed, with original screenshots retained. The first graphical fixture
attempt refused its own output directory because of an erroneous trailing
slash comparison; the corrected exact-directory check passed, with no
vendor change. The historical old archive and failure evidence are retained.
The assigned false `Animator.fireEvents` value was observed true on reopening
the earlier saved prefab, so this is not a persistence or actual callback
delivery claim. No new fast Play Mode, runtime playback, selected payload
compatibility or rendering-pipeline acceptance is implied. Private QA is
in `qa/qualified_dispatch_r1/`, excluded from buyer files. The restrictive
private license, prior accepted archive and single seller approval boundary
are unchanged; no new paid SKU or marketplace effect.

The installed local Asset Store Tools 12.0.0 validator (Tools/Animation)
passed 33 of 34 checks, with one missing-demo-scene warning, no compilation
errors and exit 1. This is not a clean marketplace verdict. The exact
archive has no included teaching scene; the native QA fixtures are private
and excluded. Do not insert a dummy scene merely to silence the warning.
Any buyer-facing example must be meaningful and separately qualified.
No current marketplace acceptance or new commercial authorization follows.


## December 11 — subsequent private seller verification

The sole seller independently verified the exact private dispatch-review-r1
archive, saved fixture graph and old/new report correspondence. Local
validator still has the missing-demo warning. The two retained Animation
Release Gate archives share the six GUIDs and eight unchanged files, but
contain the older main script and guide. Do not infer co-install safety, an
updated integrated archive or new runtime/Play Mode acceptance. Preserve the
no-standalone commercial decision, private rights and Workshop priority.
No commercial authorization or marketplace approval.


The scanner also reports `OVERLOADED_RECEIVER_METHODS` when the saved Animator GameObject contains more than one method with the same AnimationEvent function name. This is review-only evidence, not proof of runtime failure; it is intended to expose the name-based overload warning Unity users encounter with Animation Events.
