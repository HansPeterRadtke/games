# Private native acceptance (not buyer payload)

Version 0.1.1 adds original instructional sample sprites. The analysis
and editor window implementation remain byte-identical to version 0.1.0.
The deterministic drawing generator uses an original, single-sprite
importer template, creates a new output directory, and preserves fixed
GUIDs derived from each sample's relative path. The preview and manifest
produced by the generator are private evidence, not shipped assets.

Use Unity's native classic package export of Assets/HPRSpriteThemeContract
in a disposable author project, and import that archive in a separate
consumer project per editor. Run SpriteThemeSampleQa.Run with
HPR_THEME_SAMPLE_OUT pointing to the private consumer's parent directory.
It verifies the eight documented findings against the actual installed
sample folder selections. Run the existing SpriteThemeNativeQa.Build
and Run in the disposable consumer to check the original independent
folder and master-atlas fixtures as well.

verify_archive.py checks the exact source payload and GUID metadata in
the archive. For a Unity 2022-authored 0.1.1 sample package, the native
Unity 6.6 texture importer upgrades the thirteen sample PNG meta files
from schema 12 to 13. The separate verify_sample_buyer.py checks the
specific observed conversion, including new serialized single-sprite
metadata and exact unchanged remaining settings. It does NOT relax the
original archive verifier, and does not permit changes to source PNGs,
GUIDs, importer settings, or any other vendor files. Actual native
reports must additionally prove identical sprite identities and findings
in both editor versions. Never substitute schema similarity for actual
native observations.

All QA is private; no automatic sample mutation or package manager
changes in a customer project, no runtime guarantee, and no commercial
release authorization follows from a local test.
