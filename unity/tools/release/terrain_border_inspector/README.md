# Terrain Border Inspector 0.1.1 — unpublished private evaluation

Stable product ID: hpr-terrain-border-inspector. This original read-only editor utility compares two saved root terrains using their exact CPU height profiles. The included three-tile native practice scene contains an intentionally mismatched fine-grid peak, a border hole, and a matched edge with different vertical offsets and ranges. It measures horizontal separation independently from projected common-span height differences and displays the actual neighbor links. It does not repair or connect terrain, synchronize GPU painting, test rendered LOD, physics, material seams or runtime/device behavior. See the consumer README for constraints and quick-start instructions.

## Exact release evidence: current private correction 0.1.1

Two defects were reproduced in Unity 2022.3.22f1 using the exact retained 0.1.0 archive: a corner-only contact incorrectly set the full-span flag when endpoint tolerance was large, and an invalid selection retained prior inputs and a stale inspection report. Version 0.1.1 requires positive common span for the full-span flag and clears old inputs and the snapshot before evaluating an explicit new selection. A subsequent valid selection must be inspected anew. All original asset GUIDs and the other 20 consumer files remain unchanged.

The exact corrected archive SHA-256 is `24475cd76da5b6ebd2642741ab9cddf25ea0f8a9c41ad7678bf3729f6f38bbf9` (18,676 bytes). The source ZIP SHA-256 is `165223c10c679310bb37a0690e0189157379536c489727fdac52355285eca874`. Author and separate buyer checks in Unity 2022.3.22f1 and 6000.6.8f1: 309 native checks and 25 reopen checks per buyer, exact archive/consumer bytes verified. Actual Unity 6.6 GUI checks include invalid selection, clearing the stale report, selecting valid objects, fresh inspection, clipboard, swap and narrow scroll; local Asset Store Tools category Tools/Terrain passed 34/34 with no issues. Native geometry and saved-scene limits are unchanged. This is a private same-product correction, not a new sale, retail SKU or independent seller approval.

## Historical 0.1.0 release evidence

The consumer payload is precisely the 23 files in Assets (13 GUID groups). Archive SHA-256: 8c38c30e80e67df63707cf52f7f5837a5ca5060c27d9bdda593a1d11a7bb2946 (18,524 bytes). Native author/export in Unity 2022.3.22f1; independent clean buyer imports in 2022.3.22f1 and 6000.6.8f1 each passed 287 checks, plus 25 checks after reopening. The exact archive and buyer bytes were compared before and after the checks. The intentionally missed-by-coarse-grid peak measured 1.2497711181640625 at Z 48.4375, 65 union knots; matched edge maximum 0.00030517578125 at 33 knots. Native tests include horizontal gap, overlap, partial span, no common span, reversed direction, reciprocal and asymmetric neighbor links, shared TerrainData, dirty scene and invalid transforms. These observations are bounded by the sample and editor API. Original QA scripts are separate from the consumer payload.

Graphical and official validator acceptance are separate from native batch checks. See the private seller packet for exact graphical/validator results, release hashes and acceptance limitations. Never use these private candidates with storefront upload scripts.

## Commercial evidence and limits

Unity community reports document seams despite identical source heightmaps or apparently connected tiles (threads 1638412, 1628060, 1545065 at discussions.unity.com). Terrain Stitcher (Asset Store 42671) offers much more extensive actual editing and stitching at USD 10, with 91 displayed ratings and 834 favorites at the observed market snapshot on 2026-12-10; these are not verified sales. The native Unity tools also connect neighbors. Terrain Split and Merge Utility (209845) is an overlapping but distinct USD 24 product. This narrower diagnostic might be useful as an evaluation tool, but willingness to pay is unverified. No retail SKU decision, commercial license, publication authorization or buyer acceptance is implied. Rights and AI-assisted origin are documented in the consumer root; preserve the private evaluation license. The separate shared seller handles approval and any authorized publication.

QA: TerrainBorderNativeQa.cs is the original isolated author/buyer fixture; TerrainBorderGuiQa.cs is the actual-window interaction fixture. verify_terrain_archive.py independently verifies exact archive and buyer identities against this source. Receipt-local logs, native projects, screenshots, scripts and archives remain in the protected producer receipt store rather than Git.


## December 11 — subsequent private seller verification

The sole seller independently verified the exact 0.1.1 archive, source ZIP,
retained native projects and saved report/graph identities. The technical
private candidate is qualified for seller review; the restrictive licence,
commercial hold and lack of verified paid demand remain unchanged. Actual
6.6 fixtures use Built-in rendering; active SRP and disabled-domain-reload
Play/return are not verified for this revision. No marketplace approval.
