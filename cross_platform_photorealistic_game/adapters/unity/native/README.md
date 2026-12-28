# Shared-core Unity native adapter

The Unity adapter exposes the authoritative C++ core through a small C ABI. On Windows, Visual Studio's x64 toolchain builds GameCore.dll; Unity loads it from the engine-unity Assets Plugins x86_64 directory.

The bridge exposes commands and state queries rather than duplicating simulation logic in C#.
