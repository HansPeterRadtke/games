# Canonical host setup — updated 2026-12-29

Nitro canonical games repository: /data/src/github/games, remote https://github.com/HansPeterRadtke/games, branch main. Project: cross_platform_photorealistic_game/.

ThinkStation canonical games repository: D:\data\src\github\games, cloned from the same remote on main. The last verified canonical ThinkStation checkout passed the shared native Unity contract.

ThinkStation Unity: 6000.7.0f1 is the verified engine. The project was verified to load the authoritative native C++ core through an x64 GameCore.dll compiled with the installed Visual Studio 2022 Community x64 C++ toolchain. The Unity contract passed twice, including native DLL loading, movement, collision, jump and jump-over-fence behavior.

ThinkStation Strawberry GCC 4.9.2 is 32-bit and is not suitable for the Unity x64 native plugin. The project uses the installed Visual Studio x64 compiler for the Windows Unity adapter while retaining C++14 compatibility for the shared core.

Nitro has GCC 13 and the portable core passes there. Nitro still has no discoverable Unity editor binary. Neither target currently has a discoverable Unreal Engine 5 editor.

The previous standalone ThinkStation proof directories and transfer archive were removed after the canonical checkout and native Unity contract were verified. The canonical project and remote Git history are authoritative.

The Resource Broker project client returned project_client_refused_or_unverified during this work. No model or large rendering workload was launched under that refusal.
