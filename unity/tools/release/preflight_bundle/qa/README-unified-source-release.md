# Private Project Preflight single-root source staging

**Historical v1/v2 source stages: SOURCE-ONLY, NOT NATIVE UNITY EXPORTED OR BUYER ACCEPTED, NOT PUBLISHED.** See the v3 follow-up below for the independently tested exact one-root native candidate. The two earlier Unity2022 and Unity6000 native accepted private packages remain unchanged and cannot be described as containing later source/UI updates.

### Why this is a material release correction

Unity Asset Store Submission Guidelines, updated October 23, 2026, section 2.1.a normally require all product assets to be nested beneath ONE root under Assets. Both old native-exported Project Preflight archives have exactly twenty Unity asset identities distributed across FOUR top-level roots: HPRInputReadiness, HPRAnimatorContract, HPRRenderReadiness and HPRProjectPreflight. This is a genuine publisher-review structural rejection risk despite earlier native buyer tests.

An Asset Store developer reported on November 23, 2026 that several submissions were rejected despite the official Unity Validator producing zero errors or warnings. Automated tool passing does not confer curation approval or verify presentation, rights, target pipelines or AI-source disclosure.

Official guidelines: https://assetstore.unity.com/publishing/submission-guidelines
Contemporary publisher discussion: https://discussions.unity.com/t/package-rejections-despite-passing-asset-store-validator-with-0-errors-warnings/1742509

### New first-party private source staging tool and exact user workflow

Run with a fresh output path that is a direct child of the protected private Nitro producer folder:

    python3 -B unity/tools/release/preflight_bundle/qa/stage_single_root_source.py --output /data/var/marketplace-account-setup/unity-producer-current/NEW_PRIVATE_SOURCE_STAGE

The tool copies exactly TWELVE original Editor/README/rights source files and TWENTY original original Unity metadata GUID files byte-for-byte under the single new Assets/HPRProjectPreflightSuite folder. The new parent folder requires ONE new pinned unique GUID. Thirty-three staged Unity files, including metadata, result. The protected provenance report is outside Assets. The original approved native exports and working source are never modified. An existing destination, symlinked input, duplicate or missing GUID, unknown extra file, oversized file or unsafe output directory causes a refusal, not silent partial acceptance. An unfinished newly created stage is cleaned by its creating tool only.

Read-only verification of the staged source against real native historical exports:

    python3 -B unity/tools/release/preflight_bundle/qa/verify_unified_native_lineage.py --stage /absolute/private/new-stage --unity2022 /absolute/old/native2022.unitypackage --unity6000 /absolute/old/native6000.unitypackage --receipt /absolute/private/new-stage/NEW_LINEAGE_EVIDENCE.json

This requires the original twenty Unity .meta GUID/importer bytes to be unchanged. It counts original historical asset paths and transparently lists any source files that changed after native testing. At the current source revision, the combined Project Preflight Editor UI and combined README are the two altered historical payloads; the ten other actual original file payloads remain unchanged. Source-only success is NOT new native buyer acceptance.

After a genuine new resource-broker source-QA grant, compile the exact FOUR actual first-party staged Editor source scripts together against both already installed Unity 2022.3.22f1 and Unity 6000.6.8f1 managed API assemblies:

    bash unity/tools/release/preflight_bundle/qa/run_unified_staged_api_compile.sh /absolute/private/new-stage

No Unity process, importer, Play Mode, GUI screenshot, package exporter, buyer project, website, account, or third-party service is invoked.

### Honest release/rights gaps

The staged original README bytes are preserved by design, so some old text still describes the four former Assets-level roots. This must be corrected in separately reviewed buyer documentation after a permitted native author/buyer test. The private LICENSE.md explicitly forbids distribution; only the owner/sole shared seller can approve commercially appropriate rights and publisher terms. The newer combined Editor UI source and its README differ from earlier actually accepted native packages, and need new genuine Editor installation, GUI click, screenshots, new Unity-authored ExportPackage and independent clean buyer import. The older native-accepted Unity6.6+ disabled-Domain-Reload test does not automatically certify this revision.

Official Asset Store sections 1.3.c, 2.1, 2.3, 2.5 and 3.1 require accurate supported versions, URP/HDRP compatibility for new Unity6.5+ submissions where applicable, one-root structure, readable namespaced code, docs, disabled Domain Reload Play mode for Unity6.6+, and truthful marketing/AI-content descriptions. The staged Editor-only source uses no rendering shaders, but URP/HDRP buyer compatibility has NOT been independently tested. Passing this private structural audit is NOT guaranteed to produce marketplace acceptance.

Commercial priority remains the already native-tested four-module Project Preflight bundle, now with a verified single-root source staging pathway. Do not create another overlapping standalone paid listing without genuine buyer evidence. Only the established shared seller coordinates publication, licensing, AI disclosure, genuine marketing media and owner approval. No new 3D model or 3D Place catalogue record was created by this Editor-only work.

### Corrected private buyer onboarding source stage — November 29 follow-up

The original one-root v1 staging deliberately retained every original source/document byte. Consequently three module READMEs still described historical four-root installation, even though their files were moved under one root. This is not an acceptable final buyer onboarding experience.

A second original first-party tool now creates a separate, create-only source v2 candidate from a VERIFIED original v1 stage:

    python3 -B unity/tools/release/preflight_bundle/qa/prepare_single_root_buyer_docs.py --base-stage /absolute/protected/v1-private-stage --output /absolute/protected/NEW_FRESH_v2-private-stage

The v2 stage keeps ALL twenty originally accepted Unity GUID/.meta identity bytes, the earlier unique parent-folder GUID and ALL FOUR original Editor C# scripts absolutely unchanged. It makes only THREE precisely reviewed README sentence corrections, within the Animator, Rendering and combined Project Preflight module manuals, to name the new one-root path and warn against installing both layouts simultaneously. It adds one original START_HERE.md quickstart with its own separate unique Unity .meta GUID. Exactly thirty-five buyer Assets source/meta entries remain beneath one root. The new protected v2 JSON evidence is outside the buyer Assets folder and records original/source plus staged hashes for every file and explicitly lists the three changed README payloads.

The original v1 stage, old accepted native-exported Unity2022 and Unity6000 packages, canonical original source assets and other workers' files are not changed. If any original GUID or byte differs, a linked stage is supplied, a source path is untrusted, the desired output already exists, extra files appear or an expected original README sentence changes, the v2 tool fails before creating/replacing the result. Only a newly created incomplete owned stage can be cleaned up after failure. The separate first-party read-only verifier is:

    python3 -B unity/tools/release/preflight_bundle/qa/verify_single_root_buyer_docs.py --base-stage /absolute/protected/v1-private-stage --new-stage /absolute/protected/v2-private-stage --unity2022 /absolute/original/Unity2022.unitypackage --unity6000 /absolute/original/Unity6000.unitypackage --receipt /absolute/protected/v2-private-stage/NEW_CREATE_ONLY_QA.json

This checks exact permitted document edits, four preserved original C# source bytes, original twenty GUID/meta bytes, the new guide's distinct provenance and all thirty-five staged file paths against the old exported Unity archive identities. Source comparison against the two actually Unity-exported historic archives now documents FOUR revised content files: the combined Editor GUI source plus the three buyer README files. This is expected and MUST be retested in a fresh real native Editor author/buyer project, not silently inherited from the old acceptance.

Source-only tests include attempts to overwrite an existing owner directory, corrupt/duplicate GUIDs, change first-party original code or READMEs and forge changed hash metadata, create links or extra source files, plus exact positive checks on the original retained native archive SHA-256. No buyer archive is created and no private-evaluation licence is upgraded.

Run the unchanged all-four-module installed API source compiler using the NEW v2 output. The private new guide is an original truthful installation/user workflow rather than a fake native screenshot or proof that the software is accepted. A genuinely new broker-approved Unity Editor author ExportPackage and independent clean buyer import, supported URP/HDRP and disabled Domain Reload, original high-quality GUI media, valid commercial buyer EULA and sole seller approval all remain necessary. An exact private screenshot or revision of the old accepted four-root package is NOT a demonstration of v2 buyer usability.

Official current Unity Asset Store one-root rule and human review policy: https://assetstore.unity.com/publishing/submission-guidelines . Contemporary seller frustration on November 23 despite clean validator: https://discussions.unity.com/t/package-rejections-despite-passing-asset-store-validator-with-0-errors-warnings/1742509 . A separate competitor Project Review already offers editor-only scene/prefab baselines at about $11.99 with insufficient ratings (https://assetstore.unity.com/packages/tools/utilities/project-review-380456), while the developer also announced LogicTruss, a broader read-only prefab/UnityEvent/reference graph tool on November 23 (https://discussions.unity.com/t/logictruss-trace-dependencies-unityevent-wiring-and-serializereference-graphs-across-your-unity-project-with-thirteen-project-health-audits/1742553/1). These sources support the choice to improve the established four-module release rather than launch an unvalidated sequence of overlapping thin paid scanners. They DO NOT establish this product's sales, pricing power, after-sale support or time to cash.


### November 30 follow-up: private v3 native release candidate

The v3 tool prepares a new, exact author stage from the verified v1 and v2 stages. It keeps the 35 Assets files, all 22 asset identities (including the original 20), and the four Editor scripts unchanged from the v2 stage. Only four pinned onboarding passages/files are corrected so the documentation refers to the separate native acceptance receipt without claiming commercial permission.

    python3 -B unity/tools/release/preflight_bundle/qa/prepare_single_root_native_stage.py prepare --base /absolute/private/v1 --docs /absolute/private/v2 --output /absolute/private/new-v3

With explicit fresh resource admission, the native runner uses separate create-only author and buyer projects, exports one root in the actual Unity Editor, imports the actual package into a fresh buyer, and independently verifies tar member paths, metadata bytes, asset identities and payload bytes. It exercises saved broken shader/empty material, Animator and Input fixtures and the combined audit, then verifies exact imported product bytes again:

    bash unity/tools/release/preflight_bundle/qa/run_native_single_root_acceptance.sh /absolute/private/new-v3 /absolute/private/new-acceptance /data/tmp/hpr-preflight-one-root-native-UNIQUE 6000.6.8f1

The exact Unity 6000.6.8f1 private candidate passed native author export, independent clean buyer import, rendering/Animator/Input combined QA, both archive identity readbacks, real Edit/Play/Edit with Domain Reload disabled, and the native graphical rescan. The actual screenshots are technical evidence; the interface is still dense and not approved retail media. The prior four-root releases are preserved. The legacy QA scripts accept a separate, explicitly scoped one-root buyer argument only when a final identity receipt exists; this avoids copying the buyer into an unrelated path merely for testing.

No package is public or commercially licensed. Do not infer additional Unity versions, URP/HDRP coverage, retail media quality, store acceptance or sale from a source compile or this Unity6 test. Consult the exact version-specific native receipts. Unity's own CLI integrity and changed-asset diagnostics overlap the proposed paid tools; prioritise a useful integrated workflow and actual buyer value rather than additional overlapping listings.

### Optional Input Action Contracts source variant (private)

Use the existing independently verified four-module native author stage and
its manifest SHA-256 from the exact native identity receipt. The create-only
`stage_optional_input_contracts.py` tool validates the base bytes, copies
the current original optional module under the one vendor root, rejects GUID
collisions and changes only the new candidate's START_HERE to explain the
separate optional scan. All 28 asset GUIDs are retained. The main three-audit
summary does not incorporate the optional scan. Do not install the
standalone module alongside the merged variant.

    python3 -B unity/tools/release/preflight_bundle/qa/stage_optional_input_contracts.py --base /absolute/private/verified-stage --base-manifest-sha256 SHA_FROM_NATIVE_RECEIPT --output /absolute/private/fresh-optional-stage

The source compiler includes all five staged Editor scripts, without starting
Unity or installing Input System. This is a separate private source candidate,
not the existing native release, a fifth audit in the combined report, a new
public SKU, or a commercially authorized package. Native author/buyer,
optional package-present/absent behavior and real graphical acceptance remain
required. Do not pass this source variant to the four-module-only native
runner without a corresponding five-module acceptance fixture.

## Paired private input-risk demonstration — source preparation only

The existing v6 base includes a read-only input scanner. A dedicated
positive/guarded fixture can isolate that scanner from the previous Animator
and shader defects. The only runtime script is a MonoBehaviour with an
uncalled method; it has no Update method, scene attachment or executed input.
The positive source contains one unguarded legacy Input.GetKeyDown call at
line eight; the otherwise identical control wraps that call in
ENABLE_LEGACY_INPUT_MANAGER. Keep the actual effective input mode New only
in both fresh private projects. This is diagnostic demonstration QA, never
content to include in a commercial archive.

The pinned source overlays, original native archive identities and local
Input System tarball identities are retained in the producer's
wave210-CALTASK_b38f6a51bbc41f5ee2e9 evidence folder. Both editor-specific
pairs have identical asset metadata and dependency manifests within their
pair. The overlays are not imported Unity projects. Do not copy the QA
fixture into a real customer project or change the accepted vendor files.

For a separately authorized native run, create two fresh isolated consumer
projects for one supported editor, import that editor's exact retained v6
native package, use its pinned local Input System tarball (1.7.0 in
2022.3.22f1; 1.20.1 in 6000.6.8f1), and verify the actual resolved lock.
No registry/network fallback. Preserve all vendor bytes and project settings.
After initial native setup, independently verify activeInputHandler=1,
without an overriding custom Build Profile. Use only the appropriate fixture
overlay's Assets files in each project; the manifest is intended for initial
dependency setup, not an overwrite of an existing lock or customer's
configuration. Require the exact fixture and metadata hashes before/after
each scan. Capture the genuine graphical scan and actual exported JSON for
each fixture, with the original screenshots retained. No other runtime
scripts, Animator Controllers, materials or Renderer assets belong in this
minimal Built-in test. No native input call is invoked.

The read-only QA oracle checks the two real exports when they exist:

    python3 -B unity/tools/release/preflight_bundle/qa/verify_input_demo_pair.py --editor 2022.3.22f1 --positive /absolute/private/positive.json --guarded /absolute/private/guarded.json

For Unity 6 use the other pinned editor value. It requires the one exact
RISK finding in the positive case, zero input findings in the guarded case,
matching editor/mode/dependency/coverage, identical other modules except
the rendering timestamp, and the explicit rendering no-assets review in
both. The guarded combined result is still REVIEW_REQUIRED, not a clean
whole-project verdict. Unknown, incomplete, duplicate, stale-scope or
different-source findings fail closed.

The oracle verifies report content only; it cannot establish that Unity
actually ran, the JSON was exported by the genuine GUI, the dependency was
resolved, or the source remained unchanged. Those require separate native
logs, actual package/import/fixture hashes, observed GUI action and original
screenshots. The current broker denied native admission; the four fixture
overlays and seven small offline oracle tests are the only new evidence.
Do not infer native acceptance or release permission from them.

### December 3 actual dual-editor paired acceptance

The exact retained v6 packages and pinned local Input System dependencies
passed the isolated positive/guarded native scan in Unity 6000.6.8f1 and
2022.3.22f1. Actual GUI Scan button clicks produced one definite legacy-input
finding and then zero input findings in the separate guarded fixture.
The no-render-assets review remained in both, so the guarded combined result
is still REVIEW_REQUIRED. Export used the public SaveReportFresh API on the
actual clicked window report, not a click on the native file chooser.
All 35 vendor files, 22 GUIDs, saved fixture sources, settings and dependency
lock were verified unchanged during scan. The private genuine 1240-pixel
screenshots show the positive and guarded result in both editors.

The original 2022 driver rejected its rendered button five pixels lower
than the prior Unity 6 calibration. The corrected exact driver is
drive_input_pair_gui.py. It requires unique actual title, expected rendered
width/height, button fill/borders and contrast, then the native scan witness.
Its two actual geometry controls and negative controls passed. The old
failure and all original results are retained. The receipt-specific private
runner and QA witnesses are in producer waves 211 and 212, and the final
dual native readback in wave212-CALTASK_846dcc071ef8b77e13f9. The driver
requires the existing isolated virtual display and exact receipt-specific
native QA handshake; never apply to a real owner/customer browser or scene.
No commercial approval, physical-device execution, general pipeline/Player
compatibility or marketplace gallery acceptance is implied.
