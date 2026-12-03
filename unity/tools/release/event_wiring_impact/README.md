# HPR Event Wiring Impact
Original private editor-only candidate. Source and native QA separate.
No commercial distribution or external storefront approval.

## 0.1.2 — saved asset identity and captured selection

Repeat occurrences of the same selected ScriptableObject no longer produce
false inspection gaps. Selection equality compares the actual Unity object
set, not its abbreviated description. Subassets sharing an asset path
have distinct names/local identifiers in the selection summary.
The 2022.3.22f1 and 6000.6.8f1 native baseline/control and independent
author/export and consumer import tests used the exact 12 vendor files
and preserved all seven asset identities. Nineteen prior listener cases
plus the saved ScriptableObject identity and duplicate-selection checks
passed in each editor. The actual Unity 2022 graphical test used a real
scan-button click and controlled selection changes to check the captured
scope warning; Unity 6 graphical acceptance of this revision is not claimed.
Original saved asset bytes and imported vendor files were unchanged.
Result-row labels themselves can still be identical for same-name
subassets; exact target filtering uses object identity. No runtime, player,
general accessibility or commercial approval claim.

Private QA: qa/run_asset_identity_acceptance.sh receives the corrected
pinned manifest, prior v0.1.1 manifest and native archive, fresh output and
isolated work directories and installed editor version. It checks the
prior defect as a negative control and the corrected behavior separately;
run only using the approved managed job pool. The private graphical
driver, original screenshots, failure evidence and complete package
readbacks are retained with the owner release receipts outside Git.
