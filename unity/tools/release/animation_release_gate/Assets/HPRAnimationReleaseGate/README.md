# HPR Animation Release Gate — private integrated Unity Editor tool — dispatch revision 1 with practice example

One original read-only window combines the separate first-party HPR Animator Contract Audit and HPR Animation Event Receiver Audit for teams reviewing animation changes before a release. Its target use is a developer about to release an animation-heavy game whose controller transitions and prefab Animation Events may silently contain incompatible or impossible conditions. No automatic repairs are performed. The tool does not edit assets, simulate animation playback or repair callbacks.

Open **Tools > HPR > Animation Release Gate**. Click **Run BOTH animation release checks (read-only)**. Animator Controller parameter contract and impossible-transition checks always cover saved controllers in `Assets/`. Animation Events are scanned on saved prefab Animators in `Assets` by default; optionally select a narrower existing Assets folder for the Event scan only. A combined status of `ERRORS_FOUND` indicates an Animator contract violation or an event that truly requires a missing receiver. `REVIEW_REQUIRED` indicates intentional optional callbacks, overlapping event markers, saved disabled Animator components, inactive GameObjects or ancestors, or no inspected relevant assets. `INCOMPLETE` takes precedence if either original scanner cannot verify its scope. `CLEAR_WITH_LIMITS` means no issues within the checked contracts, not proof of runtime correctness or game release readiness.

The window displays the original Animator and Event findings, including each saved Animator hierarchy and explanation. A saved configuration review has no callback name; it is not proof of actual runtime suppression. Missing required receivers remain visible even if the saved Animator is disabled or inactive. The window opens each detailed original first-party window. Export a fresh private combined JSON report **outside the Unity project**. The export cannot overwrite an existing file, refuses missing or linked/reparse-point output directories and their ancestors, and omits runtime data; still treat report asset paths and source names as private. Choose an existing ordinary directory outside the project. This is a conservative saved-path check, not a guarantee against concurrent filesystem replacement. For detailed use and exact limitations see the included `HPRAnimatorContract/README.md` and `HPRAnimationEventAudit/README.md`.

This is a **three-module fixed-scope bundle in one root**. Import the complete package under `Assets/HPRAnimationReleaseGate`; the Animator Contract and Event Receiver modules are its subfolders. Their original `.meta` GUID identities are preserved. No private author/buyer QA is included. Do not install standalone copies alongside this package. The former private three-root packages are separate historical releases. Use a new empty Unity project for evaluation. For an existing private evaluation installation, back up the project first and close all other copies. In Unity Project view, move the original `Assets/HPRAnimatorContract` and `Assets/HPRAnimationEventAudit` folders into `Assets/HPRAnimationReleaseGate` using the Editor, not operating-system copying. If a target folder already exists, or you have modified a vendor file, do not overwrite or merge it blindly. Verify GUID-preserving movement and compilation before importing this exact bundle. This is the same existing product identity, not a second paid product.

**Technical constraints:** saved editable `Assets` Animator Controller assets and saved prefab-linked Animation Events only. No scene-only animator, dynamically created controller, runtime added listener, newer unsupported method payload, external package prefab, AnimatorOverrideController binding, source-independent nested prefab variant scan, real Player, blending, deterministic state reachability, or full platform compatibility. The contradictory-transition detector proves only unsatisfiable conjunctions on one known, uniquely declared Bool, Float or Int parameter. A transition with feasible conditions may still never fire for other reasons. Scan safety caps may require narrowing scope; confirm provider policy before listing. No customer telemetry or network calls.

**Private evaluation licence, NOT PUBLISHED.** Source is original first-party HPR with AI-assisted code and text, to be disclosed accurately by the sole existing sales worker. Current Unity Asset Store provider terms, commercial EULA, approved media, price, customer support, actual buyer demand and rights are separate unverified gates; no public distribution, promotion or marketplace upload has been authorized.


## Practice example and documentation

Use a new empty Unity project for this exercise. Import this exact three-module
bundle. Open `HPRAnimationReleaseGate/Examples/AnimationGatePractice.unity`.
The three colored teaching stations represent the controller contract, the
callback receiver and a nested Animator. They are original schematic props,
not separate commercial models. Their original schematic color shader has separate Built-in and Universal
Render Pipeline passes, with no external shader-package dependency. The
materials use illustrative face shading rather than physical lighting.
The Editor scanner does not depend on either rendering pipeline. The scene and its saved prefab assets
are a visual reference, not a runtime playback certification.

The included examples are deliberately **valid**. They do not inject known
failures into a customer's ordinary project scan. In a clean project, select
the Examples folder in Animation Release Gate and scan: expect one controller,
zero Animator findings, three prefab-linked event observations, zero failures
and zero reviews. The overall status is CLEAR_WITH_LIMITS, not a release guarantee.

For a guided fault exercise, create a separate folder under Assets outside
the vendor root. Duplicate `ReadyController.controller`,
`BlueController.prefab`, `OrangeReceiver.prefab` and `GreenNested.prefab` into
that folder (do not duplicate the clip, script or materials). Assign the
copied controller to the blue copy's Animator in Prefab Mode, save, exit,
and select the separate folder for the Event scan. The other copies can retain
their original valid controller. Expect two controllers scanned project-wide,
three scoped event observations and no findings. The original sample stays intact.

On the copied controller, open the Animator window, select the Idle-to-Ready
transition and add another condition on the same Bool parameter `Ready`,
with the opposite value (false). The original true condition must remain.
This conjunction cannot be satisfied. In the orange prefab copy, disable the
Animator component and remove the attached `HprGatePracticeReceiver` component
from the same GameObject. In the green prefab copy, deactivate the `Active
container` GameObject above `Animated child`; leave the child's Animator enabled
and receiver attached. Save each changed copy, then exit Prefab Mode. Do not
change the originals or enter Play Mode for this deliberate fault exercise.

Run the combined scan again with your copied prefab folder selected. Expect
one UNSATISFIABLE_TRANSITION_CONDITIONS finding, one NO_RECEIVER_METHOD
failure, one ANIMATOR_DISABLED_SAVED review and one ANIMATOR_INACTIVE_SAVED
review. The missing callback remains a latent saved-asset issue even though
its Animator is disabled. Expand the hierarchy in the green prefab to see the
nested path reported. The report can be exported to a fresh JSON file outside
the Unity project. No file is repaired or written by the diagnostic itself.

Restore the copies manually or discard the exercise folder when finished.
Do not remove the example assets while your copies still reference them.
The included sample controller and prefabs contribute to project-wide scan
counts; you can remove the Examples folder after the exercise if no required
scene or copy references it. No actual runtime callback delivery, HDRP support or end-user
platform guarantee is implied. Private evaluation only;
no commercial distribution or marketplace authorization.
