# Learn with two saved configuration examples

Select FiniteReference.prefab in the Project window. Enable natural finish,
preserve objects and root callback. Review: the root is non-looping, does
not destroy itself and has Callback configured. Its child has an enabled
burst configured for the root death event. No callback implementation ships.

Select MixedLifecycle.prefab and review with the same policies. Its root
uses None stop action, its LoopChild loops, retains particles and pauses
offscreen, and its DestroyChild destroys itself when stopped. The inactive
child is shown only when flagged-only is disabled. The root's death entry
references a child with no burst. Review the separate sub-emitter tab.
These intentionally configured issues illustrate policy differences; there
is no guarantee that a given effect plays, stops or returns to a pool.

Disable one policy and review again. Try exporting the JSON to a new file
outside the project. Nothing is changed by the tool. These prefabs contain
no original visual artwork or runtime scripts and are not a VFX product.
