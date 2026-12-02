# Private navigation QA (not buyer content)

NavigationContractTests executes the real HprBuildSceneMatrixWindow.OnGUI
with a minimal deterministic fake Editor/asset database. The predecessor
window selects the wrong object at a stale path; the corrected handler
resolves the stored GUID, checks forward and reverse mappings and the actual
loaded scene, and refuses uncertain identities. The same test exercises
deleted/moved scenes, replacement, inconsistent reads, wrong object path,
lookup errors, live-only versus historical-only rows and malformed identifiers.
The fake tests are not Unity native or graphical acceptance.

CompileInstalledSceneMatrix builds the exact product and private native
fixture against installed managed Editor APIs. Unity 2022 deliberately
retains its unsupported-version message; Unity 6.6 is the actual supported
version under test. Fresh Unity execution, actual click interaction and
seller approval remain separate. The updated native fixture creates original
and replacement scenes only in the disposable private buyer project and
checks the real asset identities without altering them during navigation.

The native runner checks the existing storage floor before each Editor launch,
requires the exact navigation receipt, and verifies the imported vendor folder
both before and after the fixture. The archive and buyer checks require exact
authored payloads and GUID identity, allowing Unity to canonicalize importer
metadata. These checks do not certify the fixture until Unity actually runs.
