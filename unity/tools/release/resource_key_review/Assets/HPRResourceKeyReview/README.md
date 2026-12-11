# HPR Resource Key Review — private evaluation

Use this read-only Unity Editor diagnostic when separate packages or moved
folders can introduce two saved files with the same Resources lookup key,
or silently change the identity behind a previously unique key.

Open **Tools > HPR > Resource Key Review**. Click **Scan current / compare**
to inspect saved, imported Assets. Each collision row names its actual key,
asset path, main asset type and current identity. Use the filter, pagination,
and Locate current asset to inspect an individual file. Case is ignored
when grouping keys; the complete path relative to Resources is used, not
just the basename. A collision is a review candidate, not proof that every
typed lookup fails.

To investigate a package update, click **Capture baseline** before changing
anything, perform your normal backed-up update using Unity, and then click
**Scan current / compare**. The baseline uses Editor SessionState, survives
assembly reload within the same Editor session, and is not a durable project
snapshot. Closing the Editor ends that session. Replace or clear the baseline
explicitly. Current results become historical when the project or Play Mode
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

Only file-level main imported assets under the project's Assets folder
with a single canonical Resources directory in their path are inventoried.
Folders inside Editor and top-level StreamingAssets are excluded. Nested
Resources, unusual special-folder capitalization, extensionless paths and
unsupported main asset types are explicit review rows, not guessed keys.
Package assets, subasset identities, script call sites, dynamic strings,
Addressables, built Player inclusion/stripping and actual typed dispatch
are outside scope. A clean file-level inventory is not runtime assurance.
Unknown/incomplete/canceled scans cannot become a baseline or a successful
comparison. The limits are 300,000 imported paths, 12,000 candidates,
30,000 findings/change rows and a two-million-character session baseline.
Large projects may need a narrower follow-up design; no partial scan is
reported clean.

For example, in a disposable project create two folders under Assets,
each with a Resources/Items directory. Put one text asset named Sword.txt
in each. Scan: both files share Items/Sword. Capture a baseline with
one file, then use Unity to move that file outside its Resources directory
or rename it, and scan again. Delete only your disposable exercise copies.
Use this diagnostic together with actual Player testing when investigating
a Resources.Load failure.

Private evaluation only. No commercial distribution, redistribution,
marketplace upload or separate paid listing is authorized.
