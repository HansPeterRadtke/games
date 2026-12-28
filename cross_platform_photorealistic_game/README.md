# Canonical cross-platform photorealistic game foundation

The core directory is the authoritative engine-neutral simulation. Unity and Unreal consume it through adapters; rendering is never the source of game truth.

The first playable proof is deliberately low-detail: fixed-step player movement, gravity, solid fence collision, jump-over-fence movement, explicit events, and save/reload. The Unity engine proof loads the same C++ core through a native x64 DLL and passes the same behavioral contract.

The stable project layout is core/, adapters/, assets/, tests/, scripts/, docs/, and engine-unity/. Unreal remains adapter scaffolding until UE5 is installed on a target machine.
