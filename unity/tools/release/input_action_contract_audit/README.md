# HPR Input Action Contracts — private original Unity Editor tool

New original product identity. It complements the existing legacy/new Input API migration scanner rather than duplicating it. It checks saved official InputActionReference object identifiers (including imported action-asset subobjects) and prefab PlayerInput defaults against the assigned action asset. It does not edit or install packages, execute a game, inspect arbitrary scene component fields, validate binding interactions/devices or fix engine bugs.

## Verified user problem and competition (November 30, 2026)

- Unity developer discussion October 13, 2026, reports a Player Input actions field intermittently becoming null on a prefab, stopping control behavior: https://discussions.unity.com/t/input-action-asset-vanishes-from-player-input-on-player-prefab/1739098 . The cause is unverified; a saved missing assignment can be diagnosed, not an intermittent cause.
- A multi-year developer discussion on a missing default action map after rename has a May 2025 Unity6 follow-up: https://discussions.unity.com/t/cannot-find-action-map-player-in-actions-inputactionasset/901010 . A saved unresolved map name is directly relevant; runtime strings elsewhere are outside this tool.
- A 2025/January 2026 InputActionReference inspector problem was reported fixed in Input System 1.18.0: https://discussions.unity.com/t/input-action-reference-unassigned-from-assets/1701677 . Do not market this tool as fixing that resolved issue.
- Official API behavior and default-map settings: https://docs.unity.cn/Packages/com.unity.inputsystem%401.13/api/UnityEngine.InputSystem.InputActionReference.html and https://docs.unity3d.com/ja/Packages/com.unity.inputsystem%401.4/api/UnityEngine.InputSystem.PlayerInput.html . The current installed 1.20.1 tarball's saved property names and method signatures were also inspected.
- Direct free alternative: Unity's Input Debugger reports live device, enabled action and user information, not this saved-prefab-specific contract scan: https://github.com/Unity-Technologies/InputSystem/blob/develop/Packages/com.unity.inputsystem/Documentation~/the-input-debugger-window.md .
- Asset Store alternatives include Input System Visual Manager (https://assetstore.unity.com/packages/tools/input-management/input-system-visual-manager-254181), Scylla Input (https://assetstore.unity.com/packages/tools/input-management/scylla-input-383116), and Input Hub (https://assetstore.unity.com/packages/tools/input-management/input-hub-a-complete-input-management-system-for-unity-408138). They are broader authoring/runtime tools with overlapping input-management needs. General project validators also compete. The research does not establish uniqueness or willingness to pay.

Commercial rank: existing integrated preflight first (nearer acceptance and one seller); this distinct saved Input System diagnostic second as a potential narrowly separated optional module, not a thin redundant listing; gameplay suite next for greater visual/support costs; generic standalone validators and previously denied native companion runs remain lower. Net sales, support costs, refunds, time to cash and feasible revenue per owner hour cannot be defensibly estimated without actual demand and commercial qualification. No owner commercial grant, external listing or sale.

## Private QA

Only the original Assets/HPRInputActionContracts root and its own folder metadata are distributable inputs, subject to separate commercial authorization. All qa sources and fixtures are private. Run installed API source compilation; broker admission is required before starting the native author and clean buyer runner. The author does not install the optional Input System package and verifies explicit incomplete status. The buyer uses an installed official tarball, verifies no new registry dependencies, imports the exact native archive, authors real .inputactions, action-reference assets and nested inactive PlayerInput prefabs, and reopens them in a separate Editor process. Archive verification compares all source and buyer bytes and all six original identities. The real GUI witness observes actual mouse/keyboard scan, search, source selection, clear and retype; it does not manipulate the report or selection to manufacture success.

Historical v1 only — native Unity6.6 with Input System 1.20.1: actual fresh import, four deliberately broken saved contracts, one intentionally runtime-assigned review, valid controls, cancellation, create-only external export and unchanged native fixture bytes passed. Real graphical workflow and screenshots passed; interface is technical, not approved retail media. See the exact protected producer manifest for actual additional tested versions and pipeline/Play Mode evidence. Never infer untested native versions from source compile. No commercial license or publication.


## Current private source revision (December 1, 2026)

This is the same product, not a new listing. The prior v2 exact source-reference navigation, readable labels, scope and severity filtering are retained. The v3 revision adds saved PlayerInput action-event routing diagnosis and tightens the combined inspected-object limit. It does not certify target methods or runtime behavior. The optional module is still intended for possible integration into the primary Preflight product. Source-only, not a buyer-ready release.

The installed Input System 1.7.0 and 1.20.1 original package sources were inspected: the public action-event getters return saved state, and PlayerInput.InitializeActions uses FindAction(string), skipping empty or unresolved identifiers. The diagnostic follows that lookup, distinguishes configured from inactive/unconfigured rows, and treats duplicate configured stable IDs as review. Unity's public historical changelog records silent missing-action behavior (case 1259577). Related current developer reports include https://discussions.unity.com/t/player-input-messaging-behaviour-change/1721653 and https://discussions.unity.com/t/missing-reference-exception-input-system/1702244 . These show troubleshooting demand, not that those specific issues are caused by deleted action IDs or fixed by this tool. No paying demand or revenue is established.

An isolated regression reproduced the v2 missing-event false clear before the change. The new synthetic route cases, existing buyer workflow and all Unity source regressions passed, as did compilation against both installed Unity editor API versions. The revised private typed native fixture also compiled against preserved actual Unity 6.6/Input System 1.20.1 assemblies. None of those compilations is native Editor execution. The exact v3 import, saved prefab round-trip, GUI, Fast Enter Play Mode and active pipeline checks remain outstanding. Historical v1 native receipts and screenshots cannot be used as evidence for v2 or v3.


## Current v4 private source correction — December 1

The same optional module now checks saved enabled callback method names on connected PlayerInput action routes. A removed method on a resolvable target is an error; an unresolved target is a review, not proof of failure, since a static callback may be legitimate. Existing inherited, overloaded or static method names are not marked missing. The name-level reflection is read-only and never invokes customer code. It does not validate signatures or static target types. Disabled, unconfigured and disconnected callback rows are not checked for method names. Earlier native receipts remain historical, and exact v4 must still pass fresh native import and GUI acceptance before a buyer claim.


## Current v5 private source candidate — direct prefab field coverage

The optional direct saved InputActionReference consumer-field scan now
finds unset and broken assignments where they are used in a prefab, even
when the referenced action asset is outside the chosen folder. Existing
default scan and public two-argument API remain unchanged. No general
reference graph, automated repair, runtime or engine bug fix is claimed.
Keep every older v4 and optional integrated source archive exact; this new
revision requires its own native acceptance and separate seller review.


## Current private source revision — package-version persistence risk

The optional consumer-field scan now records the installed Input System package version and emits one scan-level `INPUT_ACTION_REFERENCE_PACKAGE_RISK` REVIEW finding only when at least one direct consumer field is observed and the package is older than 1.18.0. Unity's 1.18 release explicitly lists the fix for `InputActionReference` not being set on Prefabs and ScriptableObjects. This does not claim that a particular project is affected; it asks the buyer to verify saved references after editing.

If the installed Input System package version is unavailable or unparseable, the scan reports INPUT_SYSTEM_PACKAGE_VERSION_UNKNOWN instead of silently assuming the persistence fix is present.
