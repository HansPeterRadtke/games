# Engine-neutral asset pipeline

Keep authored source models, materials, textures and licenses in source/ and reproducible exchange exports in export/. Use glTF 2.0 for mesh/material exchange when supported; preserve meters, canonical Y-up/Z-forward/right-handed orientation, object identity, author/source, license and texture color space in a sidecar manifest. FBX may be used for animation interchange when necessary, but it is not the authoritative source. Do not copy unknown third-party commercial assets into this repository.

The first proof uses simple geometric placeholders. Do not conflate an engine rendering with validation of physical dimensions, mesh contact or source identity.
