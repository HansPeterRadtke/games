# HPR Resource Key Review — private evaluation

Use this read-only Unity Editor diagnostic when separate packages or moved
folders can introduce two saved files with the same Resources lookup key,
or silently change the identity behind a previously unique key.

Open **Tools > HPR > Resource Key Review**. Click **Scan current / compare**
to inspect saved, imported Assets. Enable **Include registered package assets**
to inspect the combined lookup namespace of project assets and installed
packages. Each collision row names its actual key,
asset path, main asset type and current identity. Use the filter, pagination,
and Locate current asset to inspect an individual file. Case is ignored
when grouping keys; the complete path relative to Resources is used, not
just the basename. A collision is a review candidate, not proof that every
typed lookup fails.

To investigate a package update, click **Capture baseline** before changing
anything, perform your normal backed-up update using Unity, and then click
**Scan current / compare**. The baseline uses Editor SessionState, survives
assembly reload within the same Editor session, and is not a durable project
snapshot. Closing the Editor ends that session. Each scope keeps its own
baseline; switching scope clears the displayed results and restores only
that scope's baseline. Capture a new baseline after upgrading from 0.1.1.
Replace or clear the baseline explicitly. Current results become historical when the project or Play Mode
state changes. Scan again. Findings distinguish a changed key, unchanged key
with moved file, case-only spelling, changed main type, new or no longer
inspected candidate, and a key reassigned between uniquely identified supported file candidates.
Collision groups contain a row for each candidate file, not just one row per key.
No comparison assumes
that a deleted asset was necessarily destroyed; it may be out of scope.
The tool does not rewrite calls, rename files, fix references, import packages,
or invoke Resources.Load. Locate loads only the explicitly selected main
asset, after verifying the current GUID-to-path association.

## Scope and limits

Only file-level main imported assets with a single canonical Resources
directory in their path are inventoried. The default Assets-only mode
does not inspect installed package conflicts. The optional package-inclusive
mode reads imported Assets and the AssetDatabase paths of registered
packages, including embedded packages. Package names are not part of
the Resources key. A registry or path that cannot be verified is not
silently treated as clean. Package changes invalidate displayed results;
the report describes observed registered/imported assets, not an atomic
package-manager transaction or pending package resolution.
Folders inside Editor and top-level StreamingAssets are excluded. Nested
Resources, unusual special-folder capitalization, extensionless paths and
unsupported main asset types are explicit review rows, not guessed keys.
Unregistered package paths and package StreamingAssets are not assigned
guessed keys. Unimported files, subasset identities, script call sites, dynamic strings,
Addressables, built Player inclusion/stripping and actual typed dispatch
are outside scope. A clean file-level inventory is not runtime assurance.
Unknown/incomplete/canceled scans cannot become a baseline or a successful
comparison. The limits are 300,000 imported paths, 12,000 candidates,
30,000 findings/change rows and a two-million-character session baseline.
Large projects may need a narrower follow-up design; no partial scan is
reported clean.

## Included guided practice scene

Open `Examples/Scenes/ResourceKeyPractice.unity` in a disposable Unity
project and enter Play Mode. The optional example component performs two
actual typed Resources lookups: both files are named Sword.txt, but their
keys end in Items/Sword and Other/Sword. The screen displays their distinct
observed text. Stop Play Mode before using the Editor scanner. The optional
scene does not change the read-only scanner or require any runtime component
in your own game.

With Assets-only scope selected, in an otherwise empty project the two original sample files contribute
exactly two supported candidates, with no collision. The scanner includes
them in normal project-wide totals. The original source is clean: no
deliberate broken lookup or duplicate key is shipped.

To practice a change without altering the shipped example, create disposable
folders in an isolated project and use Unity to copy the two Sword.txt
assets into these exact new paths:

- Assets/HPRResourceKeyExercise/A/Resources/HPRResourceKeyExercise/Items/Sword.txt
- Assets/HPRResourceKeyExercise/A/Resources/HPRResourceKeyExercise/Other/Sword.txt

Capture a baseline. Duplicate the first exercise file into
Assets/HPRResourceKeyExercise/B/Resources/HPRResourceKeyExercise/Items/Sword.txt,
and use Unity to move the second exercise file into
Assets/HPRResourceKeyExercise/A/Resources/HPRResourceKeyExercise/Renamed/Sword.txt.
Scan again. You should see two collision rows for the exercise Items/Sword
key, an added candidate, and a GUID-preserving key change from Other/Sword
to Renamed/Sword. The original two practice keys remain unchanged. The tool
does not decide which duplicate would load, and the exercise is not a
production asset layout. Clear your session baseline and remove only the
disposable exercise folder when finished. Do not copy conflicting resources
into a real release project.

For package conflict review, enable the package-inclusive scope before
capturing a baseline. After your own normal package update, scan again
with the same scope. The path column identifies the installed package.
A unique candidate that keeps its GUID and key is not a content-diff
or dependency-version report. This tool neither modifies nor installs
packages. A collision remains a review finding, not a claim about which
file a Player will load.

Use actual Player testing for real build-only failures. The optional practice
scene is an Editor Play Mode illustration, not a built Player certification.

Private evaluation only. No commercial distribution, redistribution,
marketplace upload or separate paid listing is authorized.


Baseline validation also rejects two distinct GUIDs claiming the same saved asset path. Such an inventory cannot be a valid native file-level capture and is never compared as if complete.
