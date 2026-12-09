# Sprite Theme Contract — private evaluation 0.1.1

Open **Tools > HPR > Sprite Theme Contract**. Select two saved, separate theme
folders under Assets, or two saved master Sprite Atlases, then select Review.
It compares exact, case-sensitive imported sprite names. Missing/additional
names, duplicate names on either side, and changes to pixel size, pivot, border
or pixels-per-unit are visible separately. A same-name distinct sprite is not
silently treated as one object. Repeated references to the same persistent
sprite are deduplicated. Case-only alternatives are suggestions, not matches.

Folder discovery uses Unity's public Sprite and Texture2D Asset Database
indexes and imported Sprite objects. Master atlas analysis uses the public
packable list (individual sprites, supported sprite textures and folders).
Variant, unresolved, empty, unsupported and oversized source scopes are
incomplete; do not treat them as an absence of problems. Do not mix folders and
atlases or overlapping folders. Review only stable Edit Mode; no source
asset is changed, packed, renamed, saved or reimported. No network or runtime
component. Export only a fresh matching report to a new ordinary file outside
the project. The tool does not overwrite files.

A matching source name is not proof of correct packed output or a particular
runtime lookup, image equality, texture memory, rendered layout, or a working
theme-switching system. Review intended differences and test your own packed
atlases and runtime separately. Variant atlas and arbitrary custom importer
behavior are outside the verified scope. Limits: 4096 source paths/packables,
8192 observed sprites per source and 16384 findings. Private native QA
fixtures are not buyer payloads. No commercial distribution authorized.


## Learn with the included original sample

See [Samples/START_HERE.md](Samples/START_HERE.md) for a complete read-only
walkthrough using thirteen original transparent PNG icons in two contrasting
theme folders. Expect eight findings. The sample intentionally has duplicate
and missing names, layout metadata differences and a case-only mismatch.
It is an instructional sample, not a production UI kit. No automatic import
changes, runtime component, package dependency or packed atlas is included.
The sample is under the product root and can be removed after learning the
workflow. The private license and AI assistance disclosure also cover it.
