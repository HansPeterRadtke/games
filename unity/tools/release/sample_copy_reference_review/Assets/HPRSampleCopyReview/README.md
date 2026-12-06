# Sample Copy Reference Review — private candidate 0.1.0

A read-only Editor diagnostic for imported package samples. A sample can look
editable while its saved scene or ability still references the installed
package's original asset. This tool reports direct resolved package references
with a same-filename (case-sensitive), same-main-asset-type candidate inside
the selected imported sample folder.

Open Tools > HPR > Sample Copy Reference Review. Select the imported folder
under Assets, choose the exact installed package, and run the review in stable
Edit Mode. Expand/filter results, ping the currently referenced package asset,
and review all local candidates before deciding whether a reference should
change. Multiple candidates are explicitly ambiguous. Legitimately shared
assets may produce a review row. The tool does not guess author intent or
automatically remap anything. Export is optional, create-only, outside the
project, and may contain private asset names.

Coverage: Unity's imported AssetDatabase, nonrecursive resolved asset
dependencies, common asset/scene/material/animation/media extensions, exact
filename and main asset type. Normal script/assembly references are excluded.
No field-level/subasset identity, missing GUID, unsaved scene, dynamically
loaded or runtime reference certification. Zero rows is not proof of sample
independence. Results become stale after project changes; rerun. Limits are
1500 inventory entries, 50000 dependency edges, 600 findings and 32 candidates
per edge; canceled/refused/truncated results remain incomplete. Unity's own
internal enumeration is not a hard memory sandbox.

Original C# Editor source; no third-party implementation, telemetry, runtime
component, network, automatic package changes or reference edits. Private
technical candidate only; see LICENSE.md. Do not copy QA fixtures or logs
into the buyer payload. Native compatibility and seller review are separate
from commercial release authorization.
