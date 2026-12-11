# Exact private single-root / dual-pipeline qualification

The standalone module sources remain in their canonical repositories' existing
folders. The pinned `layout.json` and `assemble_bundle.py` reproduce all 51
tested buyer files in one root, preserving 28 original GUIDs and the one new
shader GUID. The assembler changes one standalone guide's folder wording only
during assembly. It rejects changed input bytes and pre-existing outputs.
The original three-root export/QA scripts and archives remain historical.

The C# files here are producer-only fixtures, restricted to the exact isolated
receipt. They do not ship. The native exporter and migration fixture require
Unity 2022.3.22f1; the lifecycle fixture requires active Unity 6000.6.8f1 URP.
The migration fixture tests explicit native Editor folder movement in a
disposable previous-package installation. Never run it on a customer project.
The practice fixture checks both clean originals and controlled changes to
copies; the render/lifecycle fixtures use the saved scene and exact copied
faults. The GUI runner clicked the actual combined scan button, not a mock.
Earlier baseline URP rendering showed magenta across the original sample
geometry; the corrected original schematic shader renders the four colors in
both tested pipelines without package includes. No HDRP, runtime dispatch,
end-user platform or commercial guarantee.
