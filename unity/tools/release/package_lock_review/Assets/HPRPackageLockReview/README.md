# HPR Package Lock Review 0.1.3 — private evaluation only

Before moving a Unity project to another machine, inspect what its saved
package manifest requests and what its generated lock records. Open Tools >
HPR > Package Lock Review, inspect the current project's Packages folder,
and optionally select a saved baseline Packages folder. If the native folder
chooser is inconvenient, paste its exact absolute path into the private
path field and choose Capture typed path. Enter the folder that contains
manifest.json and packages-lock.json, not the project root or a JSON file.
A draft does not change the existing baseline until you explicitly capture it.
The path field clears after the attempt and on window disable; the actual
captured path remains in memory for the existing copy freshness check. Paths
are not added to copied reports. Relative, malformed, missing or linked
inputs are refused, using the same read-only capture and refusal rules as
the folder chooser. Review differences
and copy a redacted local summary. Clear the baseline to return to a single capture. Copy re-reads the exact captured current files (and baseline when comparing). If the manifest, lock, observed embedded files or conventional path status changed or became unavailable, the affected capture is cleared and the clipboard is left untouched. Re-inspect or reload before copying. Snapshots are not a live Package Manager view. It reports direct requests absent from
the saved lock, missing recorded dependency edges, requested/resolved
differences, recorded local sources, missing or linked conventional
embedded paths, and changes in recorded lock fields and registry routing.
Ordinary immediate package.json manifests are now checked by declared identity,
including alternate directory names, duplicate identities, actual dependency maps,
versions and source differences. Comparison also detects changed declarations when
the saved lock remains identical. Linked, unreadable and malformed entries
make the inventory incomplete; added/removed manifest claims are withheld.
A conventional embedded path missing is a review observation, not proof
that an embedded package is missing: differently named folders are valid.

Select ordinary trusted saved project files. Both files must have a dependencies object and be bounded UTF-8 JSON. This checks only documented/recognized fields, not every possible future setting; it is not a security sandbox against concurrent hostile file changes. No external package
dependencies or Unity Package Manager network operations. No package
asset content, credentials, registry endpoints, raw request strings or recorded
hashes are displayed or exported. Package names may reveal private project
information; copy only intentionally. No automatic edits or repairs. It
does not determine if a package is downloadable, signed, licensed,
compatible, actually installed, or if the resolver would pick another
version. Saved dependency or registry fields may have valid differences.
This first-party Editor-only candidate is for private evaluation. See the separate exact native qualification receipt for tested versions and workflow boundaries. No commercial distribution authorized.

The embedded inventory scans at most 512 immediate entries, with a 64 KiB per-manifest and 8 MiB total byte bound. It checks observed declarations, not complete package asset contents.
