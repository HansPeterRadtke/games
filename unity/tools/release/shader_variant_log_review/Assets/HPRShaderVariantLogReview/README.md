# Missing Shader Variant Review — private original candidate 0.1.1

A read-only Editor utility for comparing supported missing shader-variant
diagnostic messages from saved Unity Player logs. It groups repeated messages
by shader name, subshader index, pass index, shader stage and an ordered-set
normalization of the keywords (case-sensitive). It preserves occurrence counts
and first/last source line numbers. It shows signatures newly observed, seen in
both logs, or not observed again. Absence from a later log is not proof of a fix.

Open Tools > HPR > Missing Shader Variant Review. Choose a completed saved
current Player log, optionally choose an earlier log from a comparable test,
and select Review saved logs. Use the text filter and always-visible subshader, pass and stage to locate
repeated diagnostics; expand source line numbers when needed. The two included
teaching files are original synthetic messages, not captured engine errors.
The example warning stays visible in the completed review.

Unity's strict shader variant matching (Player Settings) can log a missing
variant and its requested keywords in a built Player. Turn that setting on
only in a disposable test build if appropriate. This tool never changes it
for you. Compare the same graphics API, build target, quality configuration,
scene coverage and test actions. Pass index is not the ShaderLab PassType
enum; this tool does not guess the corresponding variant collection entry.

Supported message format: the explicit single-line Unity-style message
"Shader <name>, subshader <number>, pass <number>, stage <stage>: variant
<keywords> not found" (optional final period; empty set is "<no keywords>").
Only these messages are grouped. Potential missing-variant messages that do
not match the supported form, invalid UTF-8, unreadable/changed logs, excessive
length or counts cause an incomplete review rather than a clean result.
The snapshot limit is 32 MiB, 250,000 lines, 8,192 characters per line and
5,000 distinct signatures. Display is capped to 150 matching rows at a time.
Close the application and use a saved log copy. Export creates a new JSON
file outside the project, never replacing an existing file. The report
contains the exact snapshot SHA-256, filenames, grouped shader diagnostics,
and limitations. Review names and diagnostics before sharing. Two identical
input digests are identified as the same byte snapshot, not independent runs.
A shader name in the log is not a verified asset GUID. No full diagnostic coverage
or root cause determination is claimed. Other logging styles, shader errors,
timestamps, platform prefixes, dynamic runtime behavior, compiler and build
stripping details, and unexercised scenes are outside this first version.

The utility is Editor-only, no player code, no external dependency, no
network access, no automatic shader edit, build or stripping hook. It
does not install a shader variant or guarantee correct rendering. It is
a private original candidate, not an authorized commercial listing.
