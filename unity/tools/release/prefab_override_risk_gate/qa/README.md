# Private reproduction of Prefab Override Risk Gate source checks

This directory is NOT part of the Unity Asset Store buyer payload. Run
`bash qa/run_contract.sh` for small simulated-Unity C# behavioral fixtures,
and `bash qa/run_installed_unity_compile.sh` to compile the exact first-party
Editor source against installed Unity 2022.3.22f1 and 6000.6.8f1 API assemblies
without starting Unity. The latter needs local installed Editor DLLs and the
.NET eight SDK. Both scripts clean only their own temporary build directories.

**Important tracked-file guard:** The `games` repository root `.gitignore`
ignores `*.csproj`. `qa/ContractTests.csproj` and
`qa/CompileAgainstInstalledEditor.csproj` must be explicitly tracked. Without
both, source-only checks can pass on one workstation but cannot be replayed
from canonical Git on a new machine. Do not add binary `bin`/`obj` outputs.

A successful source compilation against installed DLLs is *not* a live Editor
project compilation, package import, supported-platform demonstration, buyer
workflow, real screenshot, Asset Store publication or authorization to sell.
Separate native acceptance with the existing resource broker and disk safety
is still required before the product can be buyer-ready.
