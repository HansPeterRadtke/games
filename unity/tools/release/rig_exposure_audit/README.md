# HPR Rig Exposure Audit 0.1.0 — private evaluation

A read-only imported-rig inspector for the case where model optimization
hides bone objects and a prefab variant replaces its Animator. It
compares source and instance hierarchy flags only with the same valid
Avatar and uses exact imported-object links rather than matching by name.
Configured original exposure paths are distinguished from actual flattened
Transform candidates; a name candidate never proves hidden bone identity.

Actual native packages, twelve vendor files and seven unique asset GUIDs,
were exported and imported into both Unity 2022.3.22f1 and 6000.6.8f1.
The original private FBX was imported ordinary, optimized and with an
explicitly exposed shoulder. The native prefab variant was saved after
replacing the Animator through the Editor API. Both Editors observed the
same valid Avatar, source internal hierarchy and variant Transform
hierarchy; real GUI inspection showed the mismatch. Controls distinguished
unconfigured hidden paths, a source-linked renamed attachment, unrelated
same-name objects, missing/different Avatar and unlinked/invalid inputs.
Saved assets and settings remained unchanged during inspection.

Separate actual Unity 2022 Built-in Edit Mode camera evidence used the
same original mesh and an isolated fixed camera and unlit material:
ordinary, optimized and exposed original each rendered 23,796 foreground
pixels; the replaced-Animator variant rendered zero. Positive static and
empty controls passed. This reproduces the reported disappearance in
that specific private fixture, not a universal visibility guarantee.
The tool reports the mismatch; it neither renders nor repairs rigs.
No hardware-GPU, Player, HDRP or arbitrary customer rig qualification.
Copy/clear and free text editing are not independently GUI-qualified in
this acceptance. All vendor source and licenses are private evaluation,
not approved for commercial distribution.

The exact Unity6 native package also passed actual inspection with
active URP 17.6.0 after the private project initialized. The first full
scope check failed because startup changed two project settings before
the first click. That evidence is retained; the stabilized second run
passed both inspectors with unchanged original fixture, package, pipeline
and project-setting bytes. The camera disappearance observation above
remains limited to the separate Unity 2022 Built-in Edit Mode fixture.

The shared receipt-specific private QA sources in qa are not buyer
assets. Native runners refer to the exact retained receipt-owned source
and private fixtures; run only through the authorized broker. Archived
negative and original evidence is retained. The test FBX is not a
commercial 3D model deliverable.
