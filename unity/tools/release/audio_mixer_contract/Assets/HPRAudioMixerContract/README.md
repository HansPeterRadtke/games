# Audio Mixer Contract Review — private evaluation 0.1.0

Open **Tools > HPR > Audio Mixer Contract Review** in stable Edit Mode.
Choose one to eight distinct saved AudioMixer assets under Assets. Type or
paste the exact exposed parameter names your project or settings package
expects, one per line. Inspect to compare every required name with every
selected mixer using Unity's public AudioMixer.GetFloat method. A missing
name is an observation, not an instruction to rename an asset or script.

Case and spaces are literal. Empty lines are ignored; whitespace-only and
duplicate exact names are rejected. At most 64 names, 256 characters each,
and 16,384 characters in total. The report is incomplete if a mixer or
sub-asset is dirty, cannot be identified, or review is interrupted. Save
your own intended edits before reviewing. No project assets are modified.

The view can show missing names only. Copy complete review (JSON) copies
all results and the exact inspected identities, not just visible rows.
The action performs a fresh review and rejects changed observations.
Snapshots are not live monitors. Reinspect after changes; dependency hashes
are native Unity observations, not full file content hashes. Clipboard text
may contain private asset paths; share only when appropriate.

This is not a scanner of C# string references, an automatic fix, a mixer
parameter enumerator, or proof of sound routing, parameter type/units,
snapshot value, runtime writes, decoder support or built Player behavior.
It checks explicitly supplied names on selected saved Assets mixers only.

## Guided practice

In a disposable project open Examples/Scenes/MixerContractPractice.unity
and enter Play Mode. Two real saved AudioMixer assets illustrate a script
expecting MasterVolume on both, although the legacy mixer exposes MasterVol.
The sample reads the actual native parameter lookups; it changes no mixer
values and plays no audio. Stop Play Mode, select the two mixer assets
Current.mixer and Legacy.mixer in the inspection window, and inspect
MasterVolume. Expect one present and one missing. Add MasterVol as a
second requirement to observe the complementary results. Add mastervolume
to see the exact case mismatch. The report is only for the chosen names.

To practice a repair, make a disposable copy of Legacy.mixer, use Unity's
Audio Mixer window to rename its exposed parameter, and inspect again.
Do not change original assets or production audio configuration. No
settings or required names are installed into your scripts on import.

Private evaluation only. No commercial distribution or storefront
submission approved.
