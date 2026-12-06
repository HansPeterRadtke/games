# HPR Project Preflight — private integrated Editor product candidate

The buyer package combines the independently developed **Input Compatibility Audit** and **Animator Contract Audit** with one Editor window for running both at once and exporting a create-only JSON report. Only the three original vendor roots under `Assets/` should be exported; private QA and exporter scripts in this directory's `qa/` are never buyer assets. This is not a generic asset cleaner, and it does not modify buyer source or fix problems automatically.

Test in isolated Unity projects by importing all three roots, then staging `qa/HprProjectPreflightNativeQa.cs` privately under `Assets/Editor` and invoking `-executeMethod HprProjectPreflightNativeQa.Run` with a fresh `HPR_PREFLIGHT_QA_OUT` path. This scans the *actual* current project's Animator Controllers and source, checks fail-closed combined status for uncertain/incomplete cases, and verifies one combined create-only JSON export. Export only after native QA via `qa/HprProjectPreflightExporter.cs` and a fresh `HPR_PREFLIGHT_BUNDLE_OUT` path, then import the resulting `.unitypackage` into an independent buyer project and compare all original files and package payload/GUID bytes.

Human graphical UX, seller terms, licensing, user willingness to pay and publication remain unverified. No Asset Store upload or marketing claim is authorized by these source files.

## Verified native acceptance, November 20–21

The exact private bundle archive exported by installed Unity 2022.3.22f1 contains twelve vendor paths and three original Editor-only C# sources, SHA-256 `f4d7fde3d6bf4b7adb44ef9be456c571101b8763fb569fe128002b008963ac4d`. Real independent native imports and eight regression checks passed in both Unity 2022.3.22f1 and Unity 6000.6.8f1 (URP/new Input System). Exact package/meta/GUID comparison and original-customer-file preservation passed both before and after QA. Evidence is registered under `/data/var/marketplace-account-setup/unity-input-audit-unity2022-20261120-night/`, not in Git. No genuine normal graphical screenshot or buyer retail acceptance exists; the Unity Software Terms dialog remains an owner-consent gate. Do not imply Unity 6.7+ compatibility, automatic repairs or seller approval.

## Additional private Rendering Readiness module
The current source bundle adds `Assets/HPRRenderReadiness` (saved shader references and prefab Renderer material-slot inspection), conservative REVIEW vs broken references, create-only out-of-project JSON and fail-closed combined status. This new bundle needs fresh real Unity author/consumer/native GUI tests in both advertised versions before replacing the historical three-module native archive. The original standalone HPR Render Readiness module is not independently authorized for a public paid listing.

### Private release rights and package provenance

The exact combined buyer archive includes `Assets/HPRProjectPreflight/LICENSE.md`
and `ThirdPartyNotices.md` so the four-module evaluation scope, first-party
source, AI-assisted development and explicit **no external publication** rights
remain clear when the archive is imported. Internal native test receipts do
not grant an Asset Store licence; current commercial buyer EULA/provider
terms must be separately reviewed by the existing one shared seller.

## Private native screenshot crop provenance check — November 29, 2026

An additional first-party offline QA utility, qa/verify_native_screenshot_crop_provenance.py, verifies that gallery candidate PNG excerpts are unaltered native Editor screenshot pixels. It reads a bounded private JSON manifest with original full Editor screenshot paths, SHA-256 digests, crop bounding boxes, output sizes and crop file digests, then verifies all source and output bytes and RGBA pixels exactly. The tool rejects symlink/traversing paths, sources outside the approved private producer tree, mismatched dimensions, changed original or crop images, non-PNG images and missing or oversized artifacts. It is read-only and does NOT crop images itself, launch Unity, guarantee source screenshot authenticity beyond the preserved accepted native receipt, or generate marketing artwork.

For the current private four-module original Unity2022 and Unity6 sources, replay the protected four-crop evidence with:

    python3 unity/tools/release/preflight_bundle/qa/verify_native_screenshot_crop_provenance.py --manifest /data/var/marketplace-account-setup/unity-producer-current/wave156-four-module-gallery-proof/PROVENANCE_CALTASK_d62b48b4d59e73d419cb.json

Expected independently verified result: four exact lossless native Editor crops, original files unmodified. The current crops contain dense diagnostics and are only private supplemental technical evidence, NOT polished or approved Asset Store gallery assets and NEVER screenshots of the newer untested UXML/prefab products. The one shared sales worker may inspect the complete private QA and commercial/release note adjacent to the manifest, but must not publish the images or source-only candidates without separate approval. This private QA utility is NOT part of the original accepted native buyer .unitypackage; no buyer root contents, original license or GUIDs are changed by its addition.

## Revised combined Editor overview — source-only, NOT NATIVE ACCEPTED

The current first-party combined window source groups Input, Animator and Rendering findings into separate foldout categories with a prominent combined status and category counts. Only twelve entries from each expanded category render at once; all original results remain in JSON. This responds to the tiny, crowded native screenshot from the earlier accepted private bundle, which is preserved unmodified as historical evidence. Asset selection buttons accept ordinary Assets-relative paths only. The explicit JSON export refuses symlinked directories, overwrites, in-project targets and oversized reports.

The historical native-tested four-module .unitypackage SHA, original GUI screenshots and Unity6 disabled-Domain-Reload receipts are unchanged; the newly modified source is NOT a buyer-accepted package and has no new authentic GUI screenshot. Private `qa/run_source_gui_contract.sh` tests the EXACT modified combined window against synthetic Unity API doubles; `qa/run_source_gui_installed_apis.sh` compiles the exact changed source against actual installed Unity 2022/6 reference assemblies. Both are source-only, NOT a substitute for native Editor consumer acceptance. `qa/StubPreflightReports.cs` and `qa/StubPreflightEditor.cs` are private QA, excluded from buyer package.


## One-root publisher source layout, November 29, 2026 — PRIVATE

The official October 23, 2026 Unity Asset Store submission rules normally require one Assets-level root. Both original native-accepted four-module Project Preflight packages were actually exported under four separate HPR roots. This is a concrete structural review risk even though old native import and disabled-Domain-Reload checks passed. The new first-party qa/stage_single_root_source.py assembles the current four original source modules and twenty original Unity GUID/meta identities beneath one new Assets/HPRProjectPreflightSuite root with a unique new parent GUID and an exact source provenance manifest. It does NOT create a Unity-authored .unitypackage, change original packages, authorize a marketplace licence or prove native Editor import.

qa/verify_unified_native_lineage.py compares the one-root stage with original two Unity2022/Unity6000 native archive bytes and explicitly reports any source newer than the old acceptance. At present the combined Editor window and README both changed after native acceptance. qa/run_unified_staged_api_compile.sh compiles the four genuine staged Editor sources together against installed Unity 2022 and Unity6 managed DLLs, which is source compatibility only. A fresh separately authorized true Unity Editor export, clean buyer project, updated customer documentation, genuine native GUI screenshots, standard seller-rights review, truthful AI and pipeline support statements remain mandatory. Full example commands, historical source verification and official contemporary publisher problem are documented in qa/README-unified-source-release.md. New output remains PRIVATE, NOT BUYER ACCEPTED and NOT PUBLISHED.

## Private one-root buyer-documentation correction — source only

The original one-root source stage now has an independently verified second, documentation-corrected option. Source-only qa/prepare_single_root_buyer_docs.py takes an exact approved original stage and creates a separate private revision under the same single HPRProjectPreflightSuite root. It changes only three buyer README paragraphs to name the actual nested root instead of old four-root paths and adds an original START_HERE.md + new unique Unity GUID. All twenty original Unity GUID/.meta files and all four Editor C# source bytes remain identical to the previous source stage, which is preserved. qa/verify_single_root_buyer_docs.py verifies all changes, the new guide, exact metadata and both immutable historical actual native-exported packages; four file payloads differ from previous native approval (the formerly updated combined Editor source and the three corrected module READMEs). The detailed source-only commands, safety constraints, buyer installation warnings and commercial approval gates are in qa/README-unified-source-release.md. This remains NOT a Unity-exported .unitypackage, NOT native-installed or buyer-accepted, NOT licensed for sale and NOT PUBLISHED.

## Optional Workshop and report export boundary correction

The separately staged private Workshop candidate adds a guided pair of
saved Animator and material teaching examples to the existing single-root
suite. It is an opt-in example generator for disposable projects, not a
second marketplace listing. The Rendering Readiness standalone report
export now rejects linked directory paths as well as direct in-project
paths. Preserve the exact earlier v6 archives for the current seller;
new source and workshop require independent native qualification and
commercial approval. See preflight_workshop/README.md.
