// Copyright (c) Multiverse. Original PRIVATE first-party source-only Unity Editor tool.
// Pure C# contract classification; absent scene/runtime wiring is always REVIEW, not proven error.
using System;
using System.Collections.Generic;
using System.Linq;

namespace HPR.TimelineSignalContract
{
    [Serializable]
    public sealed class SignalObservation
    {
        public string prefabPath;
        public string directorPath;
        public int directorOrdinal;
        public string signalId;
        public string signalName;
        public string trackId;
        public string trackName;
        public bool bindingInspected;
        public bool boundToSavedCandidateReceiver;
        public bool missingSignalAsset;
        public int persistentReceivers;
        public int persistentReactionEvents;
        public int persistentCallbacks;
        public int persistentEnabledCallbacks;
        public bool anyReceiverInPrefab;
    }
    [Serializable]
    public sealed class SignalContractFinding
    {
        public string prefabPath;
        public string directorPath;
        public int directorOrdinal;
        public string signalName;
        public string signalId,trackId,trackName;
        public string rule;
        public string detail;
        public string confidence = "REVIEW";
    }
    [Serializable]
    public sealed class SignalContractReport
    {
        public string schema = "HPR_TIMELINE_SIGNAL_CONTRACT_V4";
        public string status = "INCOMPLETE";
        public string reason = "Not scanned.";
        public int prefabsInspected;
        public int directorsInspected;
        public int emittersInspected;
        public int sourceObservations;
        public int issueCount;
        public bool coverageComplete;
        public List<SignalContractFinding> findings = new List<SignalContractFinding>();
        public string limitations = "Saved prefab SignalEmitter track output binding to same-prefab SignalReceiver candidate and saved reactions and saved UnityEvent enabled-state flags only; callback target/method validity is not checked. Scene override and runtime assignments may replace the saved track binding. Editor/Player playback, dynamic Addressables, Timeline graph lifetime and runtime callback execution are NOT tested. A review finding is not proof the event fails. No assets are repaired or modified.";
    }
    public static class HprTimelineSignalContractCore
    {
        public const int MaxPrefabs=1500;
        public const int MaxDirectors=10000;
        public const int MaxEmitters=25000;
        public const int MaxFindings=2000;
        public const int MaxCallbacksPerReaction=512;
        public const int MaxName=256;

        private static bool ValidId(string value)
        {
            if(string.IsNullOrEmpty(value) || value.Length>MaxName)return false;
            foreach(char c in value)
                if(char.IsControl(c))return false;
            return true;
        }
        public static SignalContractReport Analyze(
            IList<SignalObservation> observations,
            int prefabs,int directors,int emitters,
            bool complete)
        {
            var report=new SignalContractReport{
                prefabsInspected=prefabs,
                directorsInspected=directors,
                emittersInspected=emitters,
                coverageComplete=complete
            };
            if (!complete || observations==null || prefabs<0 || prefabs>MaxPrefabs ||
                directors<0 || directors>MaxDirectors ||
                emitters<0 || emitters>MaxEmitters ||
                observations.Count>MaxEmitters || emitters!=observations.Count ||
                directors<1 || emitters<1 || prefabs<1)
            {
                report.coverageComplete=false;
                report.reason="No complete bounded saved-prefab Timeline signal inspection.";
                return report;
            }
            var dedupe=new HashSet<string>(StringComparer.Ordinal);
            foreach(var item in observations)
            {
                if(item==null || !ValidId(item.prefabPath) ||
                    !ValidId(item.directorPath) || item.directorOrdinal<0 || item.directorOrdinal>directors ||
                    !ValidId(item.signalName) ||
                    !ValidId(item.trackName) || !ValidId(item.trackId) ||
                    !item.bindingInspected ||
                    (!item.missingSignalAsset && !ValidId(item.signalId)) ||
                    (!item.boundToSavedCandidateReceiver && item.persistentReactionEvents>0) ||
                    (item.boundToSavedCandidateReceiver && item.persistentReceivers==0) ||
                    (!item.anyReceiverInPrefab && item.persistentReceivers!=0) ||
                    item.persistentReceivers<0 || item.persistentReactionEvents<0 ||
                    item.persistentCallbacks<0 ||
                    item.persistentCallbacks>MaxCallbacksPerReaction ||
                    item.persistentEnabledCallbacks<0 ||
                    item.persistentEnabledCallbacks>item.persistentCallbacks ||
                    item.persistentReactionEvents>item.persistentReceivers ||
                    (item.persistentReactionEvents==0 && item.persistentCallbacks>0))
                {
                    report.coverageComplete=false;
                    report.findings.Clear();
                    report.issueCount=0;
                    report.reason="Untrusted or incomplete signal observation metadata.";
                    return report;
                }
                report.sourceObservations++;
                var seenKey=item.prefabPath.Length+":"+item.prefabPath+
                    item.directorPath.Length+":"+item.directorPath+
                    ":"+item.directorOrdinal.ToString(System.Globalization.CultureInfo.InvariantCulture)+":"+
                    item.trackId.Length+":"+item.trackId+
                    item.signalName.Length+":"+item.signalName+
                    (item.signalId??"").Length+":"+(item.signalId??"");
                if(!dedupe.Add(seenKey))
                {
                    // Multiple emitters with the same SignalAsset can be fully
                    // legitimate; do not conflate them with duplicate receiver
                    // keys or automatically diagnose a broken binding.
                    continue;
                }
                string rule=null,detail=null;
                if(item.missingSignalAsset)
                {
                    rule="EMITTER_WITHOUT_SIGNAL_ASSET";
                    detail="Saved signal marker has no SignalAsset. This may be an intentionally unfinished marker; inspect manually.";
                }
                else if(!item.anyReceiverInPrefab || item.persistentReceivers==0)
                {
                    rule="RECEIVER_OUTSIDE_INSPECTED_PREFAB";
                    detail="No candidate SignalReceiver found in this saved prefab. Scene-level or runtime receivers may exist, and track bindings may target other objects.";
                }
                else if(!item.boundToSavedCandidateReceiver)
                {
                    rule="SIGNAL_TRACK_NOT_BOUND_TO_SAVED_RECEIVER";
                    detail="The signal track output is not bound to any candidate SignalReceiver inside this saved prefab. A scene override or runtime binding may be intentional.";
                }
                else if(item.persistentReactionEvents==0)
                {
                    rule="NO_MATCHING_SAVED_REACTION";
                    detail="The saved track-bound SignalReceiver has no matching saved reaction for this emitted asset, even if another unbound candidate receiver does. Runtime registration or scene reassignment may still be intentional.";
                }
                else if(item.persistentCallbacks==0)
                {
                    rule="REACTION_HAS_NO_SAVED_CALLBACK";
                    detail="A matching saved reaction has no persistent UnityEvent callback. Runtime listeners or deliberate no-op events may exist.";
                }
                else if(item.persistentEnabledCallbacks==0)
                {
                    rule="REACTION_HAS_ONLY_DISABLED_SAVED_CALLBACKS";
                    detail="All persistent UnityEvent callback records on this saved reaction are Off. A runtime listener or deliberate disable may be intentional; a non-Off record alone does not establish a callable target or method.";
                }
                if(rule!=null)
                {
                    if(report.findings.Count>=MaxFindings)
                    {
                        report.findings.Clear();
                        report.status="INCOMPLETE";
                        report.reason="More than the bounded maximum signal findings; no complete review claim.";
                        report.coverageComplete=false;
                        return report;
                    }
                    report.findings.Add(new SignalContractFinding{
                        prefabPath=item.prefabPath,
                        directorPath=item.directorPath,
                        directorOrdinal=item.directorOrdinal,
                        signalId=item.signalId,trackId=item.trackId,trackName=item.trackName,
                        signalName=item.signalName,
                        rule=rule,
                        detail=detail
                    });
                }
            }
            report.issueCount=report.findings.Count;
            report.findings=report.findings
                .OrderBy(f=>f.prefabPath,StringComparer.Ordinal)
                .ThenBy(f=>f.directorPath,StringComparer.Ordinal)
                .ThenBy(f=>f.directorOrdinal)
                .ThenBy(f=>f.trackId,StringComparer.Ordinal)
                .ThenBy(f=>f.signalName,StringComparer.Ordinal)
                .ThenBy(f=>f.signalId,StringComparer.Ordinal)
                .ThenBy(f=>f.rule,StringComparer.Ordinal).ToList();
            report.status=report.issueCount>0?
                "REVIEW_REQUIRED":"NO_SOURCE_GAPS_IN_INSPECTED_SIGNALS";
            report.reason=report.issueCount>0?
                "Possible source signal/reaction gaps; verify scene/runtime binding before treating these as defects.":
                "Only inspected saved prefab track output receiver bindings, reactions and callback enabled-state flags were checked. This cannot certify Unity scene overrides, Player build or Timeline playback.";
            return report;
        }
    }
}
