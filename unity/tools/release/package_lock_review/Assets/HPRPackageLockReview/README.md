# HPR Package Lock Review 0.1.0 — private evaluation only

Before moving a Unity project to another machine, inspect what its saved
package manifest requests and what its generated lock records. Open Tools >
HPR > Package Lock Review, inspect the current project's Packages folder,
and optionally select a saved baseline Packages folder. Review differences
and copy a redacted local summary. It reports direct requests absent from
the saved lock, missing recorded dependency edges, requested/resolved
differences, recorded local sources, missing or linked conventional
embedded paths, and changes in recorded lock fields and registry routing.
A conventional embedded path missing is a review observation, not proof
that an embedded package is missing: differently named folders are valid.

Select ordinary trusted saved project files. Both files must have a dependencies object and be bounded UTF-8 JSON. This checks only documented/recognized fields, not every possible future setting; it is not a security sandbox against concurrent hostile file changes. No external package
dependencies or Unity Package Manager network operations. No package
content, credentials, registry endpoints, raw request strings or recorded
hashes are displayed or exported. Package names may reveal private project
information; copy only intentionally. No automatic edits or repairs. It
does not determine if a package is downloadable, signed, licensed,
compatible, actually installed, or if the resolver would pick another
version. Saved dependency or registry fields may have valid differences.
This first-party Editor-only candidate requires real native Unity import,
user interaction, screenshots and rights review before sale. Source tests
are not native acceptance. No commercial distribution authorized.
