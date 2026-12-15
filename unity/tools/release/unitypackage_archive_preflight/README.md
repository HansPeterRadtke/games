# Unitypackage Archive Upgrade Preflight — private original product candidate

An isolated Editor-only publisher/buyer pre-import safety preview: two actual
`.unitypackage` archives, strictly bounded read-only TAR.GZIP inspection,
metadata GUID/path/content comparison, fail-closed warnings and create-only
JSON export. Choose **upgrade** if one archive replaces an older version, or
**coexistence** to check two independently installed packages for reused GUIDs,
clashing asset paths and silent overwrites. These are deliberately different
checks: a valid migration move can be an independent-product GUID collision. No Unity AssetDatabase import operation or guessed references.

The existing `package_boundary_audit` checks currently installed package
assets; this product instead checks **raw archived releases before import**.
It complements but does not replace existing buyer-package regression QA.
The strict archive interpreter intentionally refuses unusual/huge packages.
Only real native Editor and independent buyer installation receipts can
support compatibility. The package is not approved for retail or publishing.

Producer private QA belongs in `qa/` and never inside `Assets/`.

## Buyer first-run demonstration (native first-party sample archives)

The original version required two outside `.unitypackage` files before a
buyer could see how the Editor window worked. The current candidate includes
three small real Unity-exported original instructional archives under
`Assets/HPRArchivePreflight/Samples`. The window gives one-click previews of
`ADDITIONS_ONLY` and an intentionally replaced GUID; there is no import
operation and no assertion of a Unity engine defect. The reproducible
first-party authoring scripts and pre-export source manifests are under
`qa/` with unique immutable private original export receipts. The archive
contains only the product's Editor sources, documentation, licensing notice,
and supplemental original training files.

Unity submission rules section 2.2.a restrict archives that obscure most
product content. Here the nested files serve directly as small, transparent
example input for an archive-comparison tool, but **official retailer review
is still required** and no legal or sales clearance is implied. Do not ship
a nested-archive approach if the official reviewer rejects it.


## December 5 — private source revision 0.2.0: selected saved reference impact

A selected-file extension shows actual saved text candidates referring to
old archive asset identities, not just a list of changed archive assets.
The read-only core detects omitted GUIDs, reused old paths, retained GUIDs
with moves/content/importer changes, local signed 64-bit IDs, and explicit
unsupported mentions. The upgrade comparator now keeps simultaneous move
and byte/importer differences and handles case-insensitive occupancy. The
existing independent-package semantics remain separate.

The new Editor source and its GUID are additive; existing vendor GUIDs and
the three genuine sample archives are retained. The current source verifier
expects twelve asset paths and four C# sources, not the historical eleven
paths/three sources. Historical native archives must be compared to their
historical source and receipts, never silently relabeled as this revision.
The private .NET source contracts exercise the real archive reader and
saved-text parser with preserved native Unity 2022/6 buyer references and
original archives, plus synthetic negative inputs. Compilation against the
installed Editor API reference assemblies is source compatibility only.
Native licensing, GUI workflow, real independent buyer import, screenshots
and retail acceptance remain separate. No new standalone listing authorized.

The private headless ReferenceImpactCli project compiles the identical
engine-independent scanner into an offline .NET 8 command-line tool. It
requires two existing absolute archive paths, an absolute saved-project
root, one new out-of-project report and explicit Assets-relative selections.
Exit zero only means no affected candidates in checked text; one means
affected candidates; two means incomplete/refused. Use --help. The CLI
and its build/QA files remain producer-only, not the Editor buyer payload.


## Private 0.3.0 source increment: serialized archive dependency review

Opt-in inspection of bounded saved text payloads inside the incoming archive;
distinguishes included, conventional built-in, external and optional baseline-only
GUID candidates. It is not a complete dependency graph or a native import result.
The core also rejects inconsistent explicit file/ancestor and implicit case-folded
folder hierarchies. Existing sample bytes and asset GUIDs remain unchanged.
The private offline CLI supports --dependencies PROPOSED PROJECT_ROOT NEW_REPORT
[BASELINE]. Reports are create-only outside the supplied project root. Native GUI,
buyer import and marketing acceptance remain separate; no new listing is implied.
Current source has thirteen vendor asset paths and five editor scripts.


The future licensed native acceptance recipe stages the producer-only
HprArchiveDependencyFixture and HprArchiveDependencyNativeQa after vendor
export. It makes genuine complete and deliberately omitted-dependency Unity
archives, checks the saved reference and both reviews after an author process
restart, imports the incomplete archive in the independent buyer, then imports
the complete one and verifies the actual target resolves. The fixture and
its source never enter the vendor package. This recipe requires broker
admission and a valid Unity license. API compilation is not native execution.
Unity 6.6 marks the classic local ExportPackage API obsolete; the two private
fixture export calls deliberately retain the common installed 2022/6.6 API
with a narrowly scoped warning suppression. This does not select an
organization, sign a package, or grant publisher authority. Actual local
export compatibility still requires the licensed native test.

## December 15 — private source revision 0.3.2

Independent-package coexistence no longer treats exact shared GUID/path/source
identity as a clean no-overlap result. It returns REVIEW_SHARED_IDENTITIES so
separately distributed products must coordinate ownership and lifecycle of
shared assets. No archive bytes are changed by the scanner. Native acceptance
and independent buyer verification remain required before release.
