# Particle Lifecycle Contract — private evaluation 0.1.0

Open **Tools > HPR > Particle Lifecycle Contract**. Select a saved regular
prefab root under Assets in the Project window. The review includes native
ParticleSystem components in the root and children, including inactive
children. Model prefabs, variants, nested prefab instances, unsaved or
unresolved identities, live scene objects and Play Mode are outside scope.
VFX Graph and custom particle implementations are not inspected.

Choose policies deliberately. Natural finish flags looping, retained ring
buffers, explicit offscreen pause, and zero simulation speed for active
saved hierarchies. Preserve objects flags Destroy stop actions and review
of Disable/re-enable behavior. Root callback checks whether an active root
ParticleSystem is configured for Callback and identifies child callbacks
as separate scope; it does not inspect or execute user scripts. Inactive
children remain visible but are not presumed to run. These are configuration
findings, not a measured completion time or proof that an effect will return
to a pool.

The separate Sub-emitter references tab shows entry, event, probability,
target and module status. Empty/out-of-scope references, inactive targets,
zero probability and non-birth events lacking enabled burst emission are
review findings where applicable. These are not universal errors or crash
predictions. No graph traversal or simulation of selected customer assets
occurs. A disabled sub-emitter module is visible, not an active event.

Filter names or findings, or turn off flagged-only to see all observed
entries. The review is bounded to 512 emitters and 2048 entries; cancellation
or unsupported data makes it incomplete. Review again after project changes.
Export fresh matching JSON to a new ordinary file outside the project;
the exporter refuses overwrite, linked directories, stale observations and
incomplete reports. No automatic import, fix, simulation or target build.

The included teaching prefabs are original configuration-only fixtures, not
a visual-effects art library. Use a disposable project. See Samples/START_HERE.
The private evaluation license applies. No commercial distribution authorized.
