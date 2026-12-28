# Verified host layout and setup — 2026-12-28

Canonical games repository on Nitro: /data/src/github/games, Git origin https://github.com/HansPeterRadtke/games, branch main. Project relative path: cross_platform_photorealistic_game/. The prior standalone nested Git metadata is historical and not the canonical publication location.

ThinkStation (Windows): D:\data\src\github\games was absent when checked on 2026-12-28. D:\data\games exists but is a different collection of game directories, not a verified Git checkout of the canonical games repository. Earlier standalone proof artifacts exist at D:\data\src\github\cross_platform_photorealistic_game_shared and D:\data\src\github\cross_platform_photorealistic_game_unity; these are outside the canonical layout and are not the production checkout. When authorized and resource-admitted, establish the games repository at D:\data\src\github\games and use D:\data\src\github\games\cross_platform_photorealistic_game\ for the same project-relative structure. Preserve standalone evidence until the checkout and engine tests are verified.

ThinkStation Unity editors: 6000.0.3f1 and 6000.7.0f1; verified Unity batch contract on 6000.7.0f1. ThinkStation C++ compiler found: Strawberry GCC 4.9.2, supports C++14. Nitro GPU: RTX 3060 Laptop GPU. ThinkStation GPU: RTX 2080. Neither target had a discoverable Unreal Engine 5 editor; Nitro had Unity Hub without a discoverable Unity editor.

A resource-broker project-client status call returned project_client_refused_or_unverified in the current turn. No denied model or large host workload is to be launched; investigate admission through the existing broker before heavy builds, downloads, engine installation or rendering.
