# Engine and toolchain compatibility snapshot

As of 2026-12-28, ThinkStation has Unity 6000.7.0f1 and 6000.0.3f1 installed. The Unity 6000.7.0f1 batch-mode adapter contract compiles and executes successfully.

Nitro has Unity Hub but no discoverable Unity editor binary. Neither Nitro nor ThinkStation currently has a discoverable Unreal Engine 5 editor binary.

The portable core is intentionally C++14-compatible. This is required by the only C++ compiler currently available on ThinkStation, Strawberry GCC 4.9.2. The same source passes its deterministic contract test on Nitro and ThinkStation with that language level.

The engine boundary remains domain/game state plus explicit adapters. The adapter layer must not become the source of authoritative world truth. Unreal integration remains pending until a UE5 toolchain is available.
