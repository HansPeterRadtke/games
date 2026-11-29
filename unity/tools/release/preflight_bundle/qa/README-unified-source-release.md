# Private Project Preflight single-root source staging

**Status: SOURCE-ONLY, NOT NATIVE UNITY EXPORTED OR BUYER ACCEPTED, NOT PUBLISHED.** The two earlier Unity2022 and Unity6000 native accepted private packages remain unchanged and cannot be described as containing later source/UI updates.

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
