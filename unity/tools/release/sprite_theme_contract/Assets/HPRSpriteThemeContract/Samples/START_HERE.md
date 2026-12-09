# Sample: cool and warm interface themes

These original demonstration icons intentionally contain different sprite names
and layout metadata. They are instructional examples, not a production UI kit.

1. Open **Tools > HPR > Sprite Theme Contract**.
2. Select the `Samples/Baseline` and `Samples/Candidate` folders under
   `Assets/HPRSpriteThemeContract`. Click **Review theme contract**.
3. Inspect the eight findings: two missing names (Close, Inventory), two
   added names (close, Help), one ambiguous name (Shop), two layout
   differences (Panel, Settings), and one case-only suggestion (Close).
4. Filter by `Shop`, then clear the filter. Distinct Shop assets in the
   baseline folder and its InGame subfolder share the exact same name.
5. The Confirm icon retains the same observed layout even though its colors
   differ. Equal metadata never means equal artwork.
6. Optionally create two master Sprite Atlases yourself and add the two
   source folders separately; select those atlases in the same tool. This
   sample ships no packed atlas or runtime theme manager.
7. Save a fresh JSON report outside the project if desired.

The intentional discrepancies are not suggested production settings. This
is a read-only editor workflow; review before changing any source asset.
All thirteen PNGs were created specifically for this demonstration using
deterministic original procedural drawings. No third-party artwork or
font is included. ChatGPT assisted the sample generator and documentation.
Private evaluation license applies. Do not redistribute or publish.
