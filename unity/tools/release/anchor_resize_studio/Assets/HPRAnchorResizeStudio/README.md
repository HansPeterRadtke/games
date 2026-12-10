# Anchor Resize Studio — private evaluation 0.1.0

A small, interactive Editor authoring tool for a manual Unity RectTransform.
Open **Tools > HPR > Anchor Resize Studio**. Load the teaching example:
a rectangle with center anchors sits near the upper-right edge of a
1000 × 600 parent. Under a compact parent, its original anchors make it
extend beyond the right edge. The proposed top-right anchors preserve its
reference geometry and right/top margins. Compare the three before/after
cards, select a different anchor preset or Custom, and change the
hypothetical compact/wide parent dimensions.

## Work with your own manual rectangle

1. In Edit Mode select exactly one active, ordinary scene object whose
   RectTransform has a RectTransform parent and no children.
2. Choose **Capture selected RectTransform**. The tool reads the actual
   parent's local rectangle and verifies that the observed four corners
   agree with the supported axis-aligned anchor model.
3. Choose the proposed preset or enter ordered custom anchor values
   from zero to one. The reference rectangle is fixed; other sizes
   are hypothetical. Inspect both predicted boxes and their status.
4. Only when the original object is still selected and unchanged, choose
   **Apply proposed anchors (Undoable)** and confirm. The tool checks
   native reference geometry after the change. It never saves the scene.
   Unity Undo restores the prior transform. Capture again after Undo,
   selection/geometry changes or other edits.
5. Copy the full comparison JSON explicitly for your own notes. It
   contains original/proposed anchors, offsets, pivot, parent sizes
   and bounds/status for the three sizes. No automatic file writes,
   network access, clipboard reading or project scan.

## What is actually modeled?

Each rectangle edge is parent size times its normalized anchor plus
the corresponding offset. Coordinates start at the parent's lower-left,
not the screen or the parent's pivot. At the reference size the proposed
offsets preserve both rectangle edges and pivot. Predicted dimensions
can shrink to zero or become inverted; the tool reports this, rather than
pretending the result fits. Teal/ orange indicate within/outside the
parent rectangle, not visibility, overlap, hit testing or clipping.

Parent sizes are finite 1–100000 local units; anchor and pivot values are
within 0–1, ordered anchors; finite offsets within ±200000 units.
The simple geometry preview is independent of CanvasScaler, screen DPI,
layout rebuilds, actual devices, fonts and safe-area processing. It is NOT
a substitute for Unity Game View, Device Simulator or real device tests.

For native capture/apply, this version deliberately refuses rotated or
scaled leaf objects, nested children, prefab instances, Prefab Mode,
inactive or non-active-scene objects, driven transforms, missing scripts,
layout/animation/custom components and unsupported ancestor components.
Allowed components are Transform/RectTransform, Canvas/CanvasGroup and
CanvasRenderer, and known basic Unity UI Image/RawImage/Text and ancestor
CanvasScaler/GraphicRaycaster. No runtime components are added. This
conservative scope does not certify external scripts or future layout
rebuilds. It checks immediate reference geometry only. Changes elsewhere
can affect a later real layout; inspect and test it separately.

Private evaluation only. No commercial license or marketplace release.
Actual supported editor versions, import/Undo and graphical evidence
are recorded in the corresponding immutable private acceptance receipt.
