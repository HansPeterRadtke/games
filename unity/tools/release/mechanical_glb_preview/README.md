# Mechanical GLB preview — private liftpod integration

This is reusable original preview and verification source, not a new
3D model or an Asset Store listing. The first target is the existing
first-party AMR liftpod functional baseline v7 (GLB SHA-256
`ddbb24347caffebbd58d7201fad24e7f907349261f51ee572059caa96dc3aa06`).
The source model, native private scene, test package and screenshot
evidence are kept in the existing protected producer records; raw
model bytes and third-party packages are not committed here.

The tested native dependency is Unity glTFast 6.21.0 (Apache-2.0;
registry archive SHA-256
`ba8f64c37e815a72fd93f1ec3863dd04bb6deccd79143502566e00bbbd1b2617`).
Actual editor 6000.6.8f1 and its resolved dependency lock are recorded
separately. Do not infer Unity 2022 compatibility or install the moving
main branch. The private buyer archive does not redistribute glTFast.

The runtime component accepts explicit imported prefab and non-legacy
clips. It plays or scrubs one clip at a time; each selection starts with
a fresh imported instance, so old animated values cannot leak into
unanimated properties. It uses a manual PlayableGraph; the imported
looping clip endpoint is represented by a documented near-end time.
The sample is not a physics controller, simultaneous layer-mixing
system, collision test, industrial certification or built Player.

## Reproducible private qualification

In an isolated new Unity project, install the exact glTFast package,
copy the exact first-party GLB to Assets/Liftpod.glb, and place
MechanicalImportQa.cs in Assets/Editor. Provide HPR_GLB_QA_OUT as the
parent of the isolated project directory named project. Provide
sample-times.json with five exact clip names and seven source key times
each. Execute MechanicalImportQa.Run, then Reopen in a separate native
editor process; do not overwrite previous evidence. verify_native.py
independently decodes source TRS tracks, reflects the coordinate system,
checks native hierarchy/triangle count/clip targets and compares
sampled and manually evaluated Playables poses against source keys.
MechanicalCurveQa.Read is a separate read-only full component-curve
witness; verify_curves.py checks exact source keys and reports midpoint
diagnostics separately from actual native playback.

For the private example author, use Assets/HPRLiftpodUnityReview with
the exact GLB and metadata, runtime component and guide/notice files.
The author-only script creates the genuine native scene and exports
only the owned vendor root. The private native package is not created
by the source-only tests. In fresh buyer projects, import that exact
archive after configuring glTFast and the desired render pipeline.
HprMechanicalPreviewPlayQa.Run requires a disposable graphical editor
and an actual native Game View. The test switches clips, seeks exact
source keys, plays, then requests real mouse selection and Play actions
through its marker files. Verify runtime-final.json with
verify_runtime.py against the independently GLB-checked native poses.
Preserve the exact original model, package, scene, dependencies, source
hashes, screenshots and failed attempts. Do not alter the 3D catalogue
or infer retail authorization from this private technical evidence.

## Observed qualification (13 December 2026)

The exact v7 liftpod imported with all 559 source nodes, 504 mesh
renderers, 63,564 triangles, eight materials and all five animation
clips. The native scene reopened with identical witness output. All
14,294 source key values and 14,280 component-curve midpoints passed
the independent readback; midpoint component checks are not a
continuous native Player playback guarantee. The exact private native
archive SHA-256 is
`28009f6bdeddf2c2025d390328ac23e6b4bf74ffd13653214a0c28c1e9cc7d41`.
Both Built-in and Universal Render Pipeline buyer projects imported it,
played and scrubbed the clips, accepted real mouse clip selection and
Play, and returned to their saved scene with unchanged vendor files
and recorded settings. Fourteen sampled poses in each pipeline
(23,478 local transform comparisons per pipeline) exactly matched the
independently checked native reference, with zero missing materials
or unsupported shaders. The initial QA compile error and first URP
mouse-action timeout were preserved and corrected/retried. Unity
startup QuickSearch exception and shutdown JobTempAlloc warnings
remain recorded; their cause is not established by this qualification.
No Player build, physics, wider model/version compatibility or retail
listing is claimed. This is a technical review scene, not final
commercial key art or proof of a commercial license.

## Registry and repeated Fast Enter Playmode qualification (13 December 2026)

The exact previous private archive (same SHA-256 and eleven vendor files)
was imported into a fresh Unity 6.6 URP buyer project with manifest
`com.unity.cloud.gltfast: 6.21.0` resolved from the official Unity registry.
The lock entry was registry/6.21.0, not a local tarball. The 831 ordinary
package payload files matched the retained registry archive; the two
signature/attestation files were absent in Unity's extracted cache and
package.json differed only by Unity's added fingerprint.

FastPlayQa.Run (HPR_FASTPLAY_OUT is the isolated buyer directory containing
project) verifies three consecutive cycles with DisableDomainReload and
three with DisableDomainReload plus DisableSceneReload. Each cycle starts
paused, switches across all five clips, verifies exact source-key poses,
then exits while actively playing. It checks same-domain identity, no stale
runtime instance, one restored editor preview, unchanged shipped files
and restored EditorSettings. verify_fastplay.py compares all 36 sampled
poses to the prior independently decoded source reference: 60,372 local
transform comparisons, zero mismatches. Scope: exact Unity 6000.6.8f1 and
URP 17.6.0; not a new native package or Player build.

EmptySceneControlQa.Run repeats the same six cycles on a separate saved
empty scene in the same isolated project with no active preview component.
With native allocation diagnostics enabled, both the product and empty
control reproduced the QuickSearch startup exception and three JobTempAlloc
shutdown warnings. Native top allocation frames identify text-generation
structures in both runs (1,056 versus 876 logged allocations respectively).
No product stack frame was visible. This proves these warning classes
can occur without an active product, not that every allocation or possible
incremental contribution is unrelated to the product. Keep raw logs and
the comparative diagnostic result. No warning suppression or engine
settings workaround was applied to the shipped package.

These checks address the seller's registry and fast-play evidence requests
for the existing private supplement. Unity retail mesh format requirements
remain unresolved: the shipped mesh is GLB, not one of the formats listed
in section 2.4.a. Do not treat successful dependency installation as a
retail submission, approved dependency delivery, rights grant or approval.
Do not automatically convert or duplicate the original model for retail.
