# Material Assignment Compare — private candidate 0.1.1

Open **Tools > HPR > Material Assignment Compare**. Select two separate
before/after scene hierarchies or prefab assets. Use independently preserved
source assets rather than two copies pointing at one already edited mesh.
Run Compare assignments; inspect differences and candidate observations.
Export a complete matching snapshot to a new ordinary outside-project file.
Schema 2 includes each selected root's native project-scoped object ID,
separate from relative renderer keys. Identically named objects with
identical assignments in one scene cannot substitute for the selected
root at export. An unsaved/dirty scene or root whose native identity
cannot be resolved can be reviewed, but not exported; manually save the
scene, then compare again. The tool never saves it for you. This is
current object attribution, not proof of historical content or a
cross-project identity.

Pair by unique relative object names and renderer type, ignoring root name
and sibling order. Duplicate sibling names and multiple same-type renderers
are ambiguous and refuse a complete comparison; renamed/reparented objects
appear removed/added. Matching is a structural correspondence assumption,
not a semantic proof that two parts are the same. Supports MeshRenderer
with MeshFilter and SkinnedMeshRenderer; other renderer types are explicitly
excluded. Uses persistent asset GUID plus signed 64-bit local file ID.
Nonpersistent mesh/material references refuse completeness. Unresolved
references are not considered equal. Mesh vertex count, submesh count,
index count and topology are metadata only. The tool does not read or
compare full vertices, UVs, bones, bind poses, animations, textures, material
property values or pixel appearance. Two references to the same edited asset
cannot establish historical content equality.

Inspect extra/fewer/null material slots and empty submeshes; layering may
be intentional. Never automatically delete slots or change meshes.
Read-only; no material instantiation, mutation, saving or package install.
Bounds: 4096 transforms, 16384 components, 2048 supported renderers,
16384 combined submesh/material slots per hierarchy and 25000 findings per
list. Missing scripts, ambiguous paths, unsupported serialized layout or
cancellation mark incomplete. No runtime, performance or 3D functional
certification. Private license; no public distribution authorized.
