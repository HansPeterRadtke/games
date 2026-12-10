# Audio Platform Contract — private evaluation 0.1.0

Open **Tools > HPR > Audio Platform Contract**. Select a saved subfolder
under Assets containing native imported AudioClip assets. Choose two
different targets (Standalone, Android, iOS, WebGL) and Review.

The table reports the settings Unity returns for each target, distinguishing
an explicit override from a target-translated inherited default. An optional
team policy flags clips without an explicit candidate override; leave it off
if inheritance is intentional. Compare load type, codec setting, sample-rate
mode, effective configured override rate, meaningful compression quality,
and preload. Global mono, ambisonic and background load settings are
informational. Dormant quality/rate fields remain in the full JSON snapshot;
they do not independently create differences.

This is not a memory estimate, a codec support matrix, a build test or an
automatic optimizer. It does not claim that a difference is a defect.
Unity may translate or normalize settings per platform/version; actual
runtime playback, decoder availability and measured memory require a
representative build and profiler. Review stable Edit Mode only. Unsupported
custom importers, unresolved or dirty assets, cancellation, empty scopes,
and the 2048-clip limit make a review incomplete. Select a narrower folder.
No import/reimport, asset edits, build-target switch or network access occurs.

Filter by path or field. Toggle off differences-only to see every clip.
Export a fresh complete report to a new ordinary file outside the project.
The export rechecks the selected source and observations and never overwrites.

The included Samples folder contains three short original procedural sounds
with intentionally different target settings. See Samples/START_HERE.md.
Use for learning the workflow, not a production sound effects library.
Private evaluation license applies. No commercial distribution authorized.
