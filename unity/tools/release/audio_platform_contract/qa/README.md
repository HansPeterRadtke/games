# Private native acceptance; exclude QA from the buyer payload

The buyer archive contains only Assets/HPRAudioPlatformContract. The three
original PCM WAVs can be reproduced into a new directory using
generate_original_sounds.py. Their native Unity 2022 authored importer meta
files preserve stable GUIDs and the demonstrated overrides. Do not copy raw
vendor source or replace the original importer metadata in a buyer project.

In a fresh private author project, import the vendor root and use
AudioContractNativeQa.Configure only when deliberately creating the sample
fixture from unconfigured WAV files. It writes importer settings solely
inside the exact private author. Run AudioContractNativeQa.Run and Export
with HPR_AUDIO_QA_OUT set to the parent of the project and HPR_AUDIO_EXPORT
set to a new absolute archive outside the project. Export uses native Unity.

Import that exact archive into a separate private consumer in each supported
Editor, then run AudioContractNativeQa.Run. It checks all four configured
targets, the Standalone-to-Android three-clip sample, policy on/off,
cancellation, unsupported/empty/same target rejection, stale selected policy
and export refusal. verify_archive.py checks exact vendor files and GUID
metadata against native archive and imported consumer. verify_native_audio.py
independently reconstructs original WAV identities, numeric serialized
AudioImporter settings, actual returned reports and optional policy counts.

AudioContractMutationQa builds a separate private fixture by copying one
original WAV into Assets/HprAudioPrivateQA. Configure different override
rate and quality, check actual report, deliberately change the private
importer, and prove that the older export is refused and fresh equal
observations are accepted. HPR_AUDIO_MUTATION_OUT and
HPR_AUDIO_MUTATION_PROJECT identify the exact private consumer.

The package reviews configured Editor observations; no active-target switch,
runtime platform compatibility, actual memory or decoder claim. Private
tests may modify only explicitly created QA fixtures. No commercial
authorization follows.
