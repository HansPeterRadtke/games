# HPR Focus Checkpoints 0.1.0 — private evaluation
Tools > HPR > Focus Checkpoints. In Play Mode select a live scene UI Document,
enter a unique UI Toolkit element name and name the scenario. Arm a capture,
then focus the Game view and exercise the menu before the deadline. The tool
records what the panel reports at that instant. Repeat for opening, returning
from a modal, rebuilding a menu or changing navigation. Copy observations
to compare results. A missing, ambiguous, detached, hidden or unready control,
or a capture without Game view focus, is not a successful checkpoint.
Use descendant matching deliberately for composite controls. Expect no focus
means no focus anywhere in the selected document's shared panel.
The window changes no scene, asset, focus, navigation or input. It has no Player
code, dependencies, background telemetry or automatic replay. Results are
session-only; only explicit Copy writes the clipboard. It cannot certify
physical keyboard/gamepad routing, accessibility, input latency, clipping,
runtime behavior outside the capture instant or correctness of your UI.
Private evaluation only; no commercial distribution permission.
