# Private native acceptance (not shipped in the buyer archive)

Only Assets/HPRParticleLifecycleContract is exported. Its two original
configuration-only teaching prefabs were authored and serialized by native
Unity 2022.3.22f1. Renderers are intentionally disabled and no materials,
runtime scripts or art are shipped. This is a diagnostic tool, not a
presentable particle-effect library.

In a newly created disposable private project, copy the vendor tree before
the two sample prefabs exist and invoke ParticleLifecycleNativeQa.Build
to create the configuration examples. The native author generates local
file IDs; the retained shipped prefab bytes and metadata are authoritative
for the exact package. Do not regenerate them to verify a buyer import.
Set HPR_PARTICLE_QA_OUT to a new private result directory and
HPR_PARTICLE_QA_PROJECT to its exact isolated Unity project path. Invoke
ParticleLifecycleNativeQa.Run; Export writes a new absolute archive from
HPR_PARTICLE_EXPORT. Each separate native buyer imports that exact archive.
verify_archive.py checks all vendor bytes and GUID groups. The independent
verify_native_particle.py reconstructs fixture component identities and
settings from actual saved YAML and compares native observations.

ParticleLifecyclePlayQa is a private actual Play Mode witness on separate
transient finite and looping objects, not a simulation of the intentionally
flagged sample prefabs. The original Edit Mode Simulate assumption failed;
do not infer runtime results from it. Retain the original failed evidence.
The GUI witness drives actual review, filtering, tab selection and policy
changes in a separate graphical Unity editor.

The buyer tool does not simulate or modify assets, execute callback scripts,
or guarantee pooling, target builds, particle appearance or completion time.
Private evaluation license unchanged.
