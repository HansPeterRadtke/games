# HPR Git Asset Identity Audit

**Private original evaluation candidate. Not published, not licensed for customer distribution.** An Editor-only, read-only local version-control handoff checker. Unity references often depend on .meta GUID identity. If a prefab works locally but its saved metadata differs from the committed revision, another developer or build machine may resolve references differently. This checker reports the actual difference instead of guessing from a successful local build.

## Quick start

1. Keep the Unity project at the root of a local Git repository. Install a trusted Git command-line executable on the system PATH; the repository needs at least one commit. The utility does not install Git or access a remote.
2. Save project assets, finish other Git/Editor modifications, and open **Tools > HPR > Git Asset Identity Audit**.
3. Click **Check saved Assets against local commit and index**. The scan runs in a bounded background worker; cancellation preserves an incomplete result. Review the status, then use the findings and their Select buttons to inspect the original assets. The full report is pageable and can be exported as a new private JSON file outside the project. The utility never changes metadata, stages files, imports or repairs assets, or runs a build.
4. In a deliberately disposable Git test project, commit an ordinary prefab and its .meta, then change only the saved metadata GUID. The report distinguishes working-versus-index, working-versus-HEAD and staged-versus-HEAD changes. Restore or repair identities yourself only after checking the actual intended asset references; the utility never prescribes automatic recovery.

## What it checks

- Real local committed HEAD, Git index and working Assets file/folder pairs; missing metadata partners, deleted local tracked assets, untracked/ignored metadata, and new or removed staged paths.
- Exact Unity GUID comparison using actual Git blob bytes. Identical GUIDs with different metadata bytes require review; CRLF-only changes do not count as changed settings. Both SHA-1 and SHA-256 Git object formats are supported.
- Repeated GUIDs among readable metadata in each of the committed, index and working snapshots; path case collisions including parent folder names.
- Unresolved merges, unsupported entries, linked paths, unreadable files, absent HEAD, cancellation, changed Git state and exceeded safety limits are incomplete, never a clean scan.

ISSUES_FOUND means an actual identity or pair integrity risk was detected; it does not prove a particular reference has already broken. REVIEW_REQUIRED means a difference or potentially intentional omission needs inspection. INCOMPLETE means the bounded scan cannot certify even its narrow scope. CLEAR_WITH_LIMITS means no issue was found in the checked scope, not a working game or valid build.

## Boundaries

Saved Assets source only, excluding hidden/temporary folders and Unity-ignored names (dot-prefix, tilde suffix, .tmp, CVS). No Packages, subasset fileID reconstruction, runtime or scene references, Git remote parity, LFS content, nonmetadata payload comparison, asset database import or build verification. A Git repository that contains the Unity project as a subfolder is not supported by this first version; the tool refuses rather than guessing relative paths. Use an ordinary quiet local working tree, not hostile or concurrently modified files. HEAD and index are rechecked; working tree reads are not a globally atomic snapshot. Empty-folder metadata can legitimately have no working folder in a checkout.

The safety limits (fifty thousand paths per inventory, one megabyte per metadata blob, two hundred and fifty-six additional blob reads, two thousand retained findings, sixty-second scan deadline) yield explicit incomplete coverage, not a clean result. These are conservative engineering bounds for this private candidate, not a retail feature gate. Larger projects and platform-specific behaviors require real measurement and approval before marketing.

The initial supported environment is Linux source QA with actual Git and installed Unity managed Editor API compilation; only specifically recorded native editor receipts support stronger claims. No native visual or buyer compatibility is implied by source QA. Windows/macOS, sparse/partial clones and external Git implementations remain unverified. No third-party product dependency beyond the user's independently installed Git executable. No telemetry or network access is intended.

## Changed identifier reference impact (second private revision)

After finding changed or removed metadata identifiers, the audit now searches bounded saved Unity text scenes and prefabs for ordinary serialized object-reference tokens using the earlier identifier. Results give the original filename and one-based source line, the earlier metadata path, and whether that identifier still exists in readable local metadata (for example after a move or reassignment). Null references are excluded. These are source candidates for review, not proof of broken runtime references. Binary or malformed scenes, unreadable inputs, truncation or cancellation make this additional scan incomplete. No scenes or prefabs are opened, repaired or saved by the audit.

The revised interface shows plain-English findings, an independent expandable saved-reference section, paged results and optional technical details. Native plug-in containers ending in .bundle, .framework, .androidlib or .plugin are opaque; their container identity is checked, not metadata for every internal binary or link. Missing committed or staged folder metadata is diagnosed separately. Duplicate malformed GUID fields and conflict markers are refused.

Reference scanning is deliberately limited to standard Unity YAML scene/prefab flow mappings containing nonzero fileID, guid and type; not a full YAML parser, and other serialized asset types, external packages, dynamic references and alternate representations are outside scope. The scan limits are four thousand ninety-six candidate files, four megabytes per file, sixty-four megabytes total and two thousand retained matches; incomplete coverage is explicit. Existing original release packages remain unchanged. See the private producer receipts for the exact native versions and workflows actually verified.
