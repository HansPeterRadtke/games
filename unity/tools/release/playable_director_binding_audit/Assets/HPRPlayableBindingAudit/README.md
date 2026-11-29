# HPR Playable Director Binding Audit — PRIVATE source candidate

Open Tools > HPR > Playable Director Binding Audit and scan Assets or a specific prefab folder. The scanner reads saved prefab PlayableDirector generic output bindings and reports missing required track bindings, missing assets, unresolved output keys and suspect bound types for human review. Does not automatically rebind, repair, save, play, load scenes or modify customer assets. It cannot certify scene-only directors, cross-scene reference restoration, Addressables remapping, Timeline clip exposed references, runtime graph behavior, target platforms or Editor compatibility.

A warning is not proof a game is broken; a prefab may legitimately receive track bindings at runtime or from a scene. `CLEAR_WITH_LIMITS` is only for inspected saved prefab outputs in supported scope. Create-only JSON exports must be outside the Unity project in an ordinary unlinked folder. The safety caps are 2000 prefabs, 20000 directors, 80000 outputs and 2000 displayed findings, with incomplete result on exception, canceled scan or cap.

This tool is private, not published, not approved for buyer distribution and not yet natively accepted in any Unity Editor. Source tests cannot replace actual Unity import, Editor GUI screenshots, disabled-domain-reload Play Mode and seller licensing review.

If the same playable asset exposes multiple typed outputs using one source-object binding key, the inspector labels them `REUSED_OUTPUT_BINDING_KEY_REVIEW`. Sharing a key may be intentional, so this remains a review and not an error. The tool never changes, merges or rebinds any output.
