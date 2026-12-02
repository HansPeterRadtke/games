# HPR Collider Pair Lab 0.1.2 — private evaluation

When objects unexpectedly pass through each other or refuse to interact,
the project collision matrix is only one part of Unity's layer decision.
Individual collider overrides and override priorities can change it. Even masks that only affect other
layers may participate in a priority conflict for this pair. The tool
shows that separately from a collider with no overrides.

Open Tools > HPR > Collider Pair Lab. Choose two exact BoxCollider,
SphereCollider or CapsuleCollider components on loaded scene objects,
or select exactly two objects with one collider each. The observed section
shows the current matrix decision, each collider's relevant override and
priority, and the resulting layer filter. The other-conditions section
flags several separate reasons that actual contacts may not occur.

Use Copy observed layer rules to what-if to start an independent comparison.
Change the hypothetical matrix, A/B rules and priorities. The comparison
calculates only the layer rule; nothing is applied. Reset restores the
example. The tool does not move objects, call physics simulation, modify
assets, change settings, or add runtime components.

The product is Editor-only, offline, with no external packages. Read the
separate exact private acceptance receipt for tested Unity versions.
3D primitive collider pairs only. Nonzero attached Rigidbody layer masks,
articulations, prefab assets, 2D, ECS, CharacterController and other
collider types are outside the verified initial rule scope. A layer
allowance is not contact, trigger callback, raycast or gameplay proof.
Explicit pair ignore is an additional observed condition, not a change
to the layer rule. No complete physics debugging or performance claim.
Use the built-in Physics Debugger and actual target Player tests for
geometry, motion, contact behavior and runtime-specific issues.

Private evaluation only. No commercial redistribution or marketplace
approval. License and notices are included.
