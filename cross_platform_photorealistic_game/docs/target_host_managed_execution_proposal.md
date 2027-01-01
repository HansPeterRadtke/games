# Proposed managed graphical acceptance route — not an authorization

Project: `owner-dynamic-20261228-cross-platform-photoreal-55add6f0`.
Internal repair: `rp_b65ddcf1c81a17c902ea` (keep open until verified recovery).

The System Integrity Supervisor independently reproduced `project_client_refused_or_unverified` for the dynamic project identity. This is correct under the current policy: dynamic owner-queue identities are not production named-service identities. No project-side whitelist, policy bypass, SSH launch, existing lease reuse or direct process launch is permitted. The Broker maintainer (`supplementary-resource-broker`) has no enrolled Worker Manager route; coordination is through the existing internal exchange and Integrity Supervisor. This document proposes requirements for maintainer review, not a claim that the maintainer accepted them.

## Nitro — Linux-only staged route; request for maintainer decision

The Windows PowerShell runner is **not** a Nitro payload. Do not register, submit or execute `scripts/run_unity_world_slice_on_host.ps1` on Nitro. The Linux scripts are distinct immutable payload candidates and are not yet broker templates or admitted jobs.

1. Ask the Broker maintainer to identify **an existing eligible managed-service/project identity**, or explicitly decline delegation. The identity must be permitted to act on this game project's behalf without granting the dynamic identity named-service capability. Record the exact authorized principal, resource, immutable template ID, executable/argv, working directory and duration. Do not select or reuse another project's identity merely because its credentials work.
2. First authorize only the read-only inventory payload `scripts/inspect_linux_engine_prerequisites.py` under a unique template such as `unity-linux-prerequisite-inventory-v1`, with a short bounded booking and no engine launch, compilation, network scan or SSH. The output must identify OS/architecture, candidate Unity and Unreal Editor paths, compiler/CMake/Python/Git availability and graphical-session environment. The script now checks known Linux Unity paths and common UE Linux installation paths, plus optional explicit candidates. This inventory has not been run on Nitro.
3. Review the inventory. If a usable Linux Unity Editor, native compiler, writable managed output, interactive graphical session and sufficient safe capacity are all verified, separately authorize the immutable `scripts/run_unity_world_slice_linux_managed.sh` payload under a distinct template such as `unity-linux-world-slice-acceptance-v1`. Its build phase uses Unity's Linux target; the player phase requires a graphical session. Do not infer this grant from the inventory booking.
* **Host compatibility must be established before choosing a job template.** Nitro is a Linux host; the existing `scripts/run_unity_world_slice_on_host.ps1` is a Windows-specific runner requiring the Windows Unity Editor and Visual Studio C++ toolchain, so it cannot be submitted as a Nitro job. Historical Nitro inventory found Unity Hub but no verified Editor executable. The Broker maintainer must first approve a low-impact managed inventory step and verify a Linux Unity Editor, native compiler, real graphical session and sufficient storage. Only then can an independently reviewed Linux build-and-smoke runner be registered as a distinct immutable managed job. If these prerequisites are unavailable, Nitro must remain untested; a Windows script must not be used as a fictitious Linux acceptance route. Preserve another worker's local changes rather than resetting or overwriting them.
* Broker reservation must account for CPU, RAM, GPU, disk, host thermal/safety headroom and existing consumers. Integrity measured nominal CPU reservations of **6700/8000 millicores** and normal host safety at the time of its inspection; this is **not** free admission for a new build or render. The maintainer must select actual supported numeric amounts and a time window after fresh resource measurements, without evicting or interrupting existing users.
* Before any execution, capture exact broker authorization, booking ID, active lease/grant, host, eligible project identity, scoped template and resource amounts. Launch only through the approved managed-job adapter, and verify exact PID/start identity and broker ownership; retain lifecycle observations and release only after verified process exit. Do not retry a refused booking or uncertain start as a fresh effect.
* Retain a source-matched executable SHA-256, native build and Unity Editor logs, actual player exit code, PNG screenshot and decode/variation check, interaction/save/load runtime marker, host inventory, canonical Git SHA and immutable evidence manifest. These are acceptance receipts, **not** evidence of broker authorization on their own.

## ThinkStation — separate Windows host enrollment prerequisite

The Broker's machine roster does not include ThinkStation. A graphical run is forbidden until the authorized administrator enrolls that host with a verified native capacity/safety controller, authenticated per-project managed-job grants and tested execution adapter. Confirm actual host hardware inventory, CPU/RAM/GPU safety observations, supported graphical desktop, disk headroom and protected existing users. Only after enrollment and a separate explicit Windows managed-job grant may the source-matched Windows world-slice script `scripts/run_unity_world_slice_on_host.ps1` run on ThinkStation. No automatic transfer of a Nitro grant or assumption that ThinkStation is a supported controller target.

## Evidence required to close the internal repair

An actual policy-authorized managed route, fresh accepted booking/grant and native job identity with PID and ownership, plus successful host-native graphical interaction, save and restore with screenshot and executable/log hashes. Keep the case open while any prerequisite is missing. This document does not register a broker resource, reserve capacity, modify policy, or start a process.

A **candidate Linux-only managed-job payload** is now tracked as
`scripts/run_unity_world_slice_linux_managed.sh`, with a Linux build target in
`SharedCoreBuild.BuildLinux` and a separate Linux PNG/log/hash evidence parser.
This payload is **not** an admitted job template, does not create broker grants,
and has **not** been run on Nitro. The broker maintainer must first authorize a
bounded inventory, establish that a Linux Unity Editor, compiler, graphics
session and safe free capacity exist, review the script and grant a separate
eligible scoped managed-job identity. The broker controller, not the script,
must attach the exact booking/lease, PID, cgroup and ownership evidence. The
Linux verifier checks exit, a single noncontradictory PASS marker, decoded PNG
pixels, and hashes; it explicitly does not certify broker admission. The
Windows PowerShell runner remains Windows-only for a separately enrolled host.

For the first **low-impact, separately broker-admitted Nitro inventory**, a
read-only candidate payload is `scripts/inspect_linux_engine_prerequisites.py`.
It checks a small explicit list of Unity Editor executable paths, native
compiler and Unreal Editor command availability, operating system and graphics
session environment; it does not launch engines or compile anything. The
Broker maintainer must authorize an eligible identity, host, booking and
managed execution adapter **before** running it on Nitro. The output is
capability inventory, not evidence that the game has run.

The Linux candidate now writes its build-input fingerprint to the Linux build
artifact directory rather than the Windows build directory. This keeps the
platform-specific evidence separated and prevents a Linux run from appearing
as a Windows build receipt.


## Current-turn route correction — 2027-01-01

The next action is explicitly split by host and operating system. Nitro has a proposed bounded Linux inventory template first, followed only after positive inventory by a distinct Linux Unity acceptance template. ThinkStation remains a separate administrator enrollment and Windows grant. Neither template has been registered with the Broker, no managed-job identity has been delegated, and no host inventory or graphical process was launched in this turn. The project client still returns `project_client_refused_or_unverified`; that refusal was not retried.


## Platform-specific build fingerprint and receipt validation

The Linux candidate now fingerprints its own managed runner, evidence verifier
and read-only inventory script, as well as shared gameplay and Unity sources.
The Windows candidate fingerprints its Windows build, player verification and
evidence collection scripts separately. The Linux evidence verifier checks
that the fingerprint explicitly identifies Linux, that every recorded source
file still matches its recorded size and SHA-256, and that the combined digest
recomputes correctly. Its output includes the fingerprint file SHA-256 and
combined source digest. A changed source file or a Windows fingerprint is
rejected even when a synthetic PNG and PASS marker are present. These checks
are local contract tests, **not** broker authorization or actual host runtime
proof.


## Evidence output ownership

The Linux player evidence verifier now rejects screenshots whose resolved
parent directory differs from the exact managed job output directory. This
prevents an unrelated or previous run's screenshot from being accepted solely
because its path appears in a PASS marker. This does not authenticate the
process or grant: the broker controller still must independently attach
booking, lease, exact PID/start identity, cgroup and host ownership evidence.
