# Private QA — NOT buyer source

The original pure core and synthetic UI interaction checks have executed
under a separately admitted managed-job booking. Run
`run_source_acceptance.sh` under a valid grant to reproduce core/API checks. It compiles
and executes the exact pure core against analytical cases, boundary cases,
500 independently implemented one-tick oracle cases, 100 independent upgrade-ranking cases, capacity-limit and tie checks, and the maximum
bounded workload, then compiles the exact editor sources and typed native
fixture against both installed Unity editor API versions. The separate
`GuiContractTests` compiles the actual window with synthetic UI API doubles
and verifies station selection, reset, invalidation, comparison, ranking,
error handling and clipboard behavior. It is not a real Unity GUI session.
Source-only API
compilation is not native import or graphical acceptance.

After storage headroom and native resource admission, use a fresh isolated
author and independent buyer, with only the exact Assets root. Export a
genuine Unity-authored package; verify its exact GUIDs, payloads and private
rights, import it into the buyer and stage HprProductionFlowNativeQa.cs
under the buyer's private Assets/Editor. Run
HprProductionFlowNativeQa.Verify in the real batch editor; inspect actual
JSON and native results. In a separate genuine GUI session, open Tools /
HPR / Production Flow Lab, load the example, compare, change one selected
station, verify stale results disappear and confirm the new comparison and
clipboard contents. Rank single-machine upgrades, check the example ranks Inspect first, verify the correct exclusion/zero-gain messaging and ranking JSON clipboard. Record genuine screenshots. Test supported editor
versions, stable Edit Mode / fast Play Mode, and applicable pipeline scope;
do not infer commercial rights, Player runtime or physical simulation
from these tests. No fixture, source QA runner or test project is buyer content.


### Version 0.1.1 scenario contract

The pure core tests exercise exact ordered inputs, Unicode and separator
escaping, maximum valid sizes, LF/CRLF and invalid records, and 100 additional
randomized scenario roundtrips against the independent tick oracle. The
window double exercises explicit copy/read, rejection before confirmation,
cancel and confirmed replacement, result invalidation and repeatable output.
The pre-feature window is a separate negative control. The actual editor
compile includes the version-specific HprProductionFlowScenarioNativeQa
fixture. The private native runner's production-flow-v011 kind runs both
original and new fixtures in a fresh dependency-free buyer and verifies
unchanged package configuration. Actual GUI clipboard confirmation and native
acceptance still require real Unity execution. No QA is shipped.


### v0.1.2 label layout

The existing window tests additionally exercise narrow, medium and wide
window sizes, verify the label width at actual field calls, and check global
style restoration after normal and interrupted draws. The old real window is
an executable negative control. Real graphical captures still determine
whether the text is legible; a synthetic width test alone cannot do so.
