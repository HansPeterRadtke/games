# HPR Package Lock Review — private saved-source candidate

This is a distinct optional package-handoff diagnostic, not another approved
commercial listing. The built-in Package Manager already supplies requested
and resolved versions and dependency views. The narrow benefit here is an
offline read-only comparison of two saved package states, without package
resolution, redownloading, or opening the other project.

Only Assets/HPRPackageLockReview and its root metadata are vendor payload;
private QA belongs in qa/. The pure bounded parser, observed-field comparison,
and file reader execute with .NET in the private QA harness. The real Unity
API reference builds are source compatibility only. No native installation,
GUI, actual importer, package resolution or marketplace clearance is implied.

Private verification: build qa/LockContracts.csproj with an owned admitted
scratch directory for object/output, an offline NuGet configuration, and
run LockContracts.dll SCRATCH_DIRECTORY. The same executable supports
--inspect PACKAGES_DIRECTORY and --compare OLD_PACKAGES NEW_PACKAGES.
It reads only the two ordinary bounded saved files and conventional embedded
entry paths (does not follow them or inspect content). This is a private
producer QA CLI, not an advertised buyer binary or substitute for native
Editor acceptance. Source-bound actual fps_demo and asset_basket_showcase
results are in the protected producer receipt. Keep project names private.

For subsequent licensed native acceptance, import the exact vendor root into
clean independent projects on supported installed versions. Exercise a real
saved pair, direct missing/changed requests and embedded-path observations;
load a baseline and compare, test malformed input, re-scan and clipboard
summary via actual GUI interaction; verify original files unchanged and
inspect real original screenshots. No new license activation, publisher
terms, marketplace upload or commercial rights are authorized here.

December 5 private revision: actual ordinary embedded package.json identities and
declared dependency maps are compared without following symbolic links. An alternate
folder name does not imply a missing package. Duplicate, unreadable or linked
entries mark the inventory incomplete and suppress absence claims in comparison.
Original source package and native acceptance holds remain preserved.
