# HPR Timeline Signal Contract Audit — new private original Unity Editor asset

A narrow static saved-prefab Timeline signal contract review, separate from the existing first-party HPR Playable Director Binding Audit (generic track binding types) and Animation Event Receiver Audit (AnimationClip callbacks). These are different Unity source contracts and must not be sold as duplicated generic validators. This first-party Editor source is not a full scene/Player/runtime validator, a guaranteed signal-fix product, or a shipped commercial asset.

Original public user problems: November 19, 2025 developer reported Unity SignalReceiverInspector faults caused by emitting a SignalAsset without a matching SignalReceiver Reaction: https://discussions.unity.com/t/error-signals-or-timeline-trying-to-figure-it-out/943802 . June 19, 2026 developers reported Timeline SignalReceiver behavior that worked in Editor but required runtime re-binding for Player builds: https://discussions.unity.com/t/setgenericbinding-does-nothing-in-builds-but-work-fine-in-editor/950774 . November 11, 2026 a Timeline graph reportedly became invalid mid-frame after a signal; this is a separate runtime graph-lifecycle issue outside this static checker: https://discussions.unity.com/t/timeline-signal-seems-to-invalidate-the-graph-for-just-that-one-frame/1741631 .

Competition: broad generic validation products already include Odin Validator, Assets Validator and Unity Project Validator; Timeline Ez Events (~USD 18) also provides runtime event alternatives. No paid buyer, revenue, willingness to pay, supported deployment, income margin or refund/support cost is verified for this narrower static audit. The older actually native-tested four-module Project Preflight suite remains a more credible near-term commercial priority with the sole established seller.

Buyer source is only Assets/HPRTimelineSignalContract with Editor C# and Unity metadata, README, private LICENSE and AI provenance. QA outside buyer assets uses isolated pure C# contract and real Unity managed API compile, not the actual Editor. The earlier native workload denial applied to that historical source-only attempt. Fresh native qualification after licence restoration and separate broker admission is recorded below. No new 3D model, GLB, preview, 3D Place catalogue entry, published Unity Asset Store submission or sale occurred.

Additional independently reproduced compatibility evidence: the first-party private source-only API metadata verifier reads the genuine installed Unity2022.3 Unity.Timeline.dll assembly metadata (without loading or executing Unity), and the actual installed Unity6.6 Timeline public source API. Public SignalReceiver.GetReaction, SignalEmitter.asset, TimelineAsset markerTrack/GetRootTracks and TrackAsset GetChildTracks/GetMarkers exist in both inspected versions. This DOES NOT certify runtime Player/scene behavior or a successfully installed Unity buyer package.

Source-level post-ABI correction: the scanner now distinguishes persistent SignalAsset sub-assets by Unity file GUID plus local asset file ID, not by GUID alone. Separate signals with the same parent .asset file and same displayed name can otherwise be incorrectly deduplicated and hide a reaction gap. The private synthetic scanner test reproduces that exact missing-reaction case. Both installed Unity versions compile the corrected public Editor API call; genuine native importer and Player testing remain separate unmet gates.

## November 29 verified source correction: saved Timeline track output contracts

The first private version was prone to false clear: a same-prefab SignalReceiver having a matching signal could conceal the actual emitting Timeline SignalTrack was unbound or bound to a different receiver. New source queries PlayableDirector.GetGenericBinding for each persistent TrackAsset, records both SignalAsset and unique TrackAsset GUID/local-file ID, and only checks receiver bound to that track. SIGNAL_TRACK_NOT_BOUND_TO_SAVED_RECEIVER is REVIEW, not proof of failure; scene-only/runtime overrides may legitimately change the binding. Synthetic Unity tests reproduce unbound tracks, wrong bound receivers and repeated SignalAssets on separate tracks, with installed Unity2022/Unity6 real API compiles. This was a historical source-only revision; no native Editor import, GUI acceptance or Player build had been performed at that revision.


## December 13 native signed-identity correction

A real Unity 2022 fixture saved negative signed local file identifiers for
a SignalAsset sub-asset and several Timeline tracks. The old exact
source stopped with INCOMPLETE instead of reporting the known saved
reaction gaps. The corrected scanner accepts nonzero signed IDs,
preserves each finding's track and signal identity, and separates
directors with identical display paths using an ordinal local to the
current scan. Malformed later observations clear any partial findings.
The same saved fixture produced six expected findings without changing
its saved bytes; separate fresh native buyers also exercised same-name
SignalAsset sub-assets and same-name sibling directors. The earlier
source-only evidence remains historical. This remains a read-only
diagnostic, not runtime Timeline/Player acceptance or a new paid SKU.

### Exact private 0.1.1 qualification — December 13

Receipt CALTASK_2bb27bb3534495fb33dc. Native archive SHA-256
`5bcf6ad6100a5badd1a3df3a07711658de41d0c65a625b2a4a13428eb7f3cee0`
(10,835 bytes); source ZIP SHA-256
`07fee1878fc5a5ddeb0399849a1dab0094073d7de6750b7c5afb7fab5a3bf737`.
Twelve buyer paths, seven original GUID groups, four payload changes,
all metadata and original private licence preserved.

Native original-source witness used real Unity 2022 Timeline 1.7.6
saved prefabs. Initial QA-only listener overload error and incorrect
assumption about the main asset display name were corrected without
modifying the old buyer source or replacing its saved fixture. The
old scanner refused a legitimate negative SignalAsset local ID and
returned INCOMPLETE with zero findings. The corrected scanner read
those same saved assets: seven prefabs, seven directors, eight
emitters and six expected review findings; no saved data changed.
Separate fresh imports in Unity 2022.3.22f1 with the local installed
Timeline 1.7.6 tarball and Unity 6000.6.8f1 with built-in Timeline
6.6.0 each inspected eight prefabs, nine directors and ten emitters.
Seven expected findings were returned, including the missing reaction
of one of two same-name same-file SignalAsset sub-assets and the
second same-name sibling director. The valid reference was not flagged.
All saved files and checked project settings remained byte-exact.

Actual Unity 2022 graphical scan and first finding source-prefab
selection clicks passed. External JSON creation and refusal of an
existing target, in-project target, linked directory, missing parent
or wrong extension passed through the actual native export method;
no successful native file-chooser test or Unity 6 GUI claim. Two actual
native screenshot crops and separate illustrated private guide retained.
No Timeline playback, runtime callback execution or Player test claimed.

The first synthetic scanner rerun exposed an obsolete positive-only
rule in the private fake Unity API; corrected against the native
witness, then 38 core and 31 synthetic scanner assertions passed.
Both installed API compiles completed without errors or warnings.
Full regression suite 1,144 passed, 28 skipped. Exact fresh local Asset
Store Tools validation in Unity 2022: 33/34, strict exit 1, only missing
demo scene warning, no compile errors. All 813 checked validator
files and buyer files preserved; existing local exporter compatibility
patch remains disclosed. No dummy scene, external upload, paid SKU,
provider approval or commercial licence. Independent seller review of
the current exact private diagnostic remains outstanding.

## December 14 candidate 0.1.2 — saved callback Off flags
The exact previous private archive reported no saved wiring gaps in a real Unity 2022 two-prefab fixture, but actual Play Mode activated only the RuntimeOnly reaction target, not the Off target. Saved prefab bytes were unchanged. The new source distinguishes an all-Off persistent UnityEvent reaction (REVIEW) from an empty reaction and a reaction containing at least one non-Off record. Unknown callback state or more than 512 records per reaction fails closed. V4 report schema deliberately distinguishes this revision. It does not validate target/method validity, execute customer signals, or certify dynamic listeners, scenes, or Player builds. This candidate requires separate native import and regression qualification; the independent seller acceptance of the earlier exact 0.1.1 private companion does not automatically transfer. No separate paid SKU or commercial release approved.

0.1.2 private native qualification, CALTASK_b26cbc1005b0b8580d42:
The old exact package missed the disabled reaction in both installed editor
versions, while actual Play Mode activated only the enabled target. New exact
native imports in 2022.3.22f1 / Timeline 1.7.6 and 6000.6.8f1 / Timeline 6.6.0,
plus a 2022 upgrade from 0.1.1, report exactly one disabled-reaction review;
the enabled case is not flagged. Saved fixture and vendor bytes are preserved.
The initial new Unity 6 playback execution produced the expected result but
crashed on editor shutdown; a separate clone of that exact imported project
passed scan and actual playback with normal editor exit. Actual GUI scan and
source-prefab selection passed in both installed versions, with real screenshots.
Native export creation and five refusal guards passed; the file chooser itself
was not tested. Core 44 assertions, synthetic scanner 37 assertions, both API
compiles, full suite 1144 passed / 28 skipped. Exact 12 paths / 7 original
GUID groups, four payload changes, all metadata and original private licence
preserved. Native archive SHA256 ab128ea83c564bb7e519a253cecd1dccae5c782d37966e34ec4b8123d9123e76.
Source ZIP SHA256 f1191f24ae977ccc9be0fdc1f213aea473b59928c2955e248750da39c49ff8cc.
Illustrated private guide SHA256 f6fe26cee0d66344f4ba8e8c32da497db89dc395a23f20cfca65e437d5fc396c.
This is representative fixture playback evidence, not general runtime/build
validation. Private evaluation only, no commercial licence or paid demand.
The single seller's earlier private 0.1.1 acceptance is not approval of 0.1.2.

The original eight-prefab fixture also passed on both native editors after
importing 0.1.2 over 0.1.1: seven prior findings, exact persistent identities
and saved fixture/vendor files preserved.
