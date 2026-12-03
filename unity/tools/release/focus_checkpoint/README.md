# HPR Focus Checkpoints — private evaluation v0.1.0

A read-only Unity Editor utility for developer-armed, delayed, named UI
Toolkit focus observations in an existing Play Mode menu. It does not replace
navigation, send input, record user text values, or add Player code.
See the exact vendor-root README, private license and AI assistance notice.

## Native evidence and limits

The twelve original vendor files and seven asset GUIDs are unchanged in the
independently imported Unity 2022.3.22f1 and 6000.6.8f1 native packages.
Actual graphical tests clicked Arm in both real Editor windows, observed
the recreated named control, and checked a genuine MATCH result. Other
native cases cover detached, invalid, missing, duplicate, hidden, disabled,
zero-layout and wrong-document controls, actual matching/mismatching focus,
and no-focus expectation. Unity 6 additionally passed two consecutive
native Play Mode cycles with domain reload disabled, including result reset,
explicit cancellation, mismatch and cancellation on exiting Play Mode.
The fast-play harness calls product actions directly, not mouse clicks.
Actual graphical acceptance is separate from those lifecycle probes.

These tests use private Built-in-pipeline fixtures, with focus changes
made by fixture code, not physical gamepad input. No URP/HDRP, Player build,
physical input-device, accessibility, clipping or general runtime
certification is implied. The authentic private screenshots are 1040 pixels
wide, not a claim of approved marketplace gallery media. Unity 6.5+
pipeline support and other current marketplace submission requirements need
separate qualification, as do commercial rights and seller authorization.

Private QA is outside the Assets root. The exact receipt-specific native
driver and import verifier are retained under qa/; their existing scope
guards intentionally restrict them to the designated private fixture
directories. HprFocusFastPlayQa.cs is a private lifecycle probe, not vendor
code; its exact managed runner and original logs are retained with the
private producer evidence. Never export QA, generated fixtures, caches or
private records as buyer assets. Use normal broker admission and storage
guards before any native Editor run. No external publication is authorized.
