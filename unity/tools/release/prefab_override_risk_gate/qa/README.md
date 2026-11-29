# Private reproduction of Prefab Override Risk Gate source checks

This directory is NOT part of the Unity Asset Store buyer payload. Run
`bash qa/run_contract.sh` for small simulated-Unity C# behavioral fixtures,
and `bash qa/run_installed_unity_compile.sh` to compile the exact first-party
Editor source against installed Unity 2022.3.22f1 and 6000.6.8f1 API assemblies
without starting Unity. The latter needs local installed Editor DLLs and the
.NET eight SDK. Both scripts clean only their own temporary build directories.

**Tracked-source maintenance guard:** The `games` repository root ignores
generated Unity `*.csproj` files. This private `qa/.gitignore` explicitly
unignores ONLY hand-authored test project files within this QA folder, while
leaving Unity-generated project files elsewhere ignored. The authored
`ContractTests.csproj` and `CompileAgainstInstalledEditor.csproj` are tracked
in canonical Git. The source-only tests verify their tracking and that future
QA `.csproj` files in this folder remain visible. Do not add `bin`/`obj` outputs.

A successful source compilation against installed DLLs is *not* a live Editor
project compilation, package import, supported-platform demonstration, buyer
workflow, real screenshot, Asset Store publication or authorization to sell.
Separate native acceptance with the existing resource broker and disk safety
is still required before the product can be buyer-ready.

**Unexecuted native acceptance fixture, not test evidence:** For a NEW disposable author project only, copy `HprOverrideQaBehaviour.cs` to `Assets/HprOverrideQaBehaviour.cs` (runtime compilation), copy `HprPrefabOverrideRiskNativeQa.cs` to `Assets/Editor/HprPrefabOverrideRiskNativeQa.cs` (Editor compilation), and copy the vendor HPRPrefabOverrideRisk root with its original `.meta` identities. Export `HPR_PREFAB_RISK_QA_OUT` to a fresh directory under the project producer evidence root. Invoke `-executeMethod HprPrefabOverrideRiskNativeQa.Run` in an admitted Unity Editor batch run. This fixture authors a clean base prefab, a property-only variant, then a distinct structural variant with added/removed components and GameObjects plus an indexed-array override. It verifies status, reports and original file hashes. The fixture has not been executed natively; exact archive/buyer and GUI QA remain separate mandatory steps.
