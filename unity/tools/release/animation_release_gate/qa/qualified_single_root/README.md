# Exact private single-root / dual-pipeline qualification

The standalone module sources remain in their canonical repositories' existing
folders. The pinned `layout.json` and `assemble_bundle.py` reproduce all 51
tested buyer files in one root, preserving 28 original GUIDs and the one new
shader GUID. The current export-guard revision keeps all 29 GUIDs and
changes only the combined window, buyer guide and notice; the preceding
single-root archive and its original layout are preserved as historical
evidence. The assembler changes one standalone guide's folder wording only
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

The producer-only linked-directory fixture verifies the saved-path guard in
Unity 2022 Built-in and Unity 6.6 active URP, including native external
creation and refusal of linked or missing directories and existing targets.
The tutorial fixtures are tied to the earlier exact archive and do not ship.
See the producer README for the current independent seller decision.
