# HPR Rig Exposure Audit 0.1.0 — private evaluation candidate

Open Tools > HPR > Rig Exposure Audit. Select an Animator on the root of a
scene instance of an imported model prefab. The tool observes the exact
original model link, the current importer setting, configured exposure
paths, source and current Animator hierarchy flags and Avatar identity.

Enter an optional original transform path to inspect it alongside configured
paths. Optimized model hierarchies may flatten paths. The tool first checks
actual imported paths, then shows leaf-name candidates with an explicit
limitation. It counts scene objects linked to those exact imported source
objects and distinguishes unrelated same-name scene objects. A unique name
candidate does not prove the original hidden bone's identity or that editing
an exposed attachment controls skinning. The current and source hierarchy
flags are compared only for the same valid Avatar.

The report is read-only and describes a captured state. Inspect again after
changes. It does not repair or reimport a model, certify the engine's internal
skeleton or visibility, scan every animation, or certify arbitrary manually
assembled rigs. Unpacked instances and unsupported original links are
explicitly not evaluated. Bounded to 8,192 transforms per hierarchy and 256
requested paths. Copy explicitly writes a textual report to the clipboard.
No runtime component, third-party packages or network requests.

Private evaluation only; native installation/GUI/pipeline qualification
pending. No commercial distribution permission.
