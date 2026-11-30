// Copyright (c) Multiverse. Private first-party original source-only candidate.
// Compares existing saved HPR Project Preflight snapshots without running Unity scans.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace HPR.ProjectPreflightDelta
{
    [Serializable]
    public sealed class HprSavedInputFinding
    {
        public string severity, rule, asset, detail;
        public int line;
    }
    [Serializable]
    public sealed class HprSavedInput
    {
        public string result,inputHandling,inputSystemPackage;
        public bool findingsTruncated,scriptScanTruncated;
        public int scriptsRead,definiteRisks,uncertainRisks;
        public List<HprSavedInputFinding> findings;
    }
    [Serializable]
    public sealed class HprSavedAnimatorFinding
    {
        public string severity,rule,asset,scope,parameter,detail;
    }
    [Serializable]
    public sealed class HprSavedAnimator
    {
        public string status;
        public bool incomplete;
        public int controllersChecked,statesChecked,transitionsChecked,definiteFindings;
        public List<HprSavedAnimatorFinding> findings;
    }
    [Serializable]
    public sealed class HprSavedRenderingFinding
    {
        public string severity,code,assetPath,host,shader,explanation;
    }
    [Serializable]
    public sealed class HprSavedRendering
    {
        public string status,pipeline,folder;
        public int unverified,materialPathsInspected,materialSubassetsInspected,
            prefabPathsInspected,rendererSlotsInspected,definiteFailures,reviews;
        public List<HprSavedRenderingFinding> findings;
    }
    [Serializable]
    public sealed class HprSavedPreflight
    {
        // Filled at read time from original bytes, not trusted from JSON.
        public string sourceSha256;
        public string unityVersion,status;
        public HprSavedInput input;
        public HprSavedAnimator animator;
        public HprSavedRendering rendering;
    }
    [Serializable]
    public sealed class HprDeltaFinding
    {
        public string direction,category,severity,rule,asset,scope,parameter;
        public int occurrences;
    }
    [Serializable]
    public sealed class HprPreflightDeltaReport
    {
        public string schema="hpr-preflight-release-delta-v1";
        public string status="NOT_COMPARED";
        public string baselineUnityVersion,currentUnityVersion;
        public string baselineSourceSha256,currentSourceSha256;
        public string baselineStatus,currentStatus;
        public string baselineInputHandling,currentInputHandling;
        public string baselineRenderPipeline,currentRenderPipeline;
        public string baselineRenderFolder,currentRenderFolder;
        public string verificationGap;
        public bool incomplete,versionMismatch,configurationChanged,
            sourceCoverageChanged,summaryStatusChanged;
        public int newFindingsCount,clearedFindingsCount,unchangedFindingsCount;
        public string limitations="Compares source preflight reports only. A disappeared finding does not prove a repair if source scope, importer behavior or Unity versions differ. No Player/console/runtime shader or graphics check; no automatic fixes or source writes.";
        public List<HprDeltaFinding> newFindings=new List<HprDeltaFinding>();
        public List<HprDeltaFinding> clearedFindings=new List<HprDeltaFinding>();
    }
    public static class HprPreflightDeltaCore
    {
        public const int MaximumReportFindings=16000;
        public const int MaximumDiffItems=3000;
        public const int MaximumFieldLength=4096;
        private sealed class Accumulator
        {
            public HprDeltaFinding item;
            public int count;
        }
        private static bool ValidField(string value)
        {return value != null && value.Length > 0 && value.Length <= MaximumFieldLength;}
        private static string JoinFields(params string[] parts)
        {
            var result=new StringBuilder();
            foreach(var value in parts)
                result.Append(value.Length).Append(':').Append(value);
            return result.ToString();
        }
        private static void Add(Dictionary<string,Accumulator> into, string category,
            string severity,string rule,string asset,string scope,string parameter)
        {
            if (!ValidField(severity) || !ValidField(rule) || !ValidField(asset) ||
                !ValidField(scope) || !ValidField(parameter))
                throw new InvalidOperationException("The saved finding has an absent or oversized identity field.");
            string key=JoinFields(category,severity,rule,asset,scope,parameter);
            if (!into.TryGetValue(key,out var accumulator))
                into.Add(key,accumulator=new Accumulator {
                    item=new HprDeltaFinding {category=category,severity=severity,rule=rule,
                        asset=asset,scope=scope,parameter=parameter},count=0 });
            accumulator.count++;
        }
        private static bool KnownCombinedStatus(string status)
        {
            return status == "ISSUES_FOUND" || status == "REVIEW_REQUIRED" ||
                status == "NO_ISSUES_IN_CHECKED_CONTRACTS";
        }
        private static bool KnownSeverity(string severity)
        {return severity=="ERROR"||severity=="RISK"||severity=="REVIEW"||severity=="WARNING"||severity=="INFO";}
        private static bool Risk(string severity)=>severity=="ERROR"||severity=="RISK";
        private static bool Review(string severity)=>severity=="REVIEW"||severity=="WARNING";
        private static bool CheckedSnapshot(HprSavedPreflight snapshot)
        {
            return snapshot != null && ValidField(snapshot.unityVersion) &&
                KnownCombinedStatus(snapshot.status) &&
                snapshot.input != null && snapshot.animator != null &&
                snapshot.rendering != null &&
                snapshot.input.findings != null && snapshot.animator.findings != null &&
                snapshot.rendering.findings != null &&
                !snapshot.input.findingsTruncated && !snapshot.input.scriptScanTruncated &&
                !snapshot.animator.incomplete && snapshot.rendering.unverified == 0 &&
                snapshot.input.result != "INCOMPLETE" &&
                snapshot.animator.status != "INCOMPLETE" &&
                snapshot.rendering.status != "INCOMPLETE" &&
                snapshot.status != "INCOMPLETE" &&
                snapshot.rendering.status != "NOT_SCANNED" &&
                (snapshot.input.result=="RISKS_FOUND"||snapshot.input.result=="REVIEW_REQUIRED"||
                 snapshot.input.result=="NO_OBVIOUS_RISK_DETECTED") &&
                (snapshot.animator.status=="ISSUES_FOUND"||snapshot.animator.status=="NO_ISSUES_IN_CHECKED_CONTRACTS") &&
                (snapshot.rendering.status=="ERRORS_FOUND"||snapshot.rendering.status=="REVIEW_REQUIRED"||
                 snapshot.rendering.status=="CLEAR_WITH_LIMITS") &&
                snapshot.input.scriptsRead>=0 && snapshot.input.definiteRisks>=0 && snapshot.input.uncertainRisks>=0 &&
                snapshot.animator.controllersChecked>=0 && snapshot.animator.statesChecked>=0 &&
                snapshot.animator.transitionsChecked>=0 && snapshot.animator.definiteFindings>=0 &&
                snapshot.rendering.materialPathsInspected>=0 && snapshot.rendering.materialSubassetsInspected>=0 &&
                snapshot.rendering.prefabPathsInspected>=0 && snapshot.rendering.rendererSlotsInspected>=0 &&
                snapshot.rendering.definiteFailures>=0 && snapshot.rendering.reviews>=0 &&
                ValidField(snapshot.input.inputHandling) &&
                ValidField(snapshot.input.inputSystemPackage) &&
                ValidField(snapshot.rendering.pipeline) && ValidField(snapshot.rendering.folder) &&
                snapshot.input.findings.Count + snapshot.animator.findings.Count +
                    snapshot.rendering.findings.Count <= MaximumReportFindings &&
                snapshot.input.findings.All(f=>f!=null&&KnownSeverity(f.severity)) &&
                snapshot.animator.findings.All(f=>f!=null&&KnownSeverity(f.severity)) &&
                snapshot.rendering.findings.All(f=>f!=null&&KnownSeverity(f.severity)) &&
                !ContradictoryClear(snapshot);
        }
        // Historical source reports may carry a stale clear verdict. Do not
        // turn such reports into accepted baselines, even if both are identical.
        private static bool ContradictoryClear(HprSavedPreflight s)
        {
            if(s.status!="NO_ISSUES_IN_CHECKED_CONTRACTS")return false;
            return s.input.result!="NO_OBVIOUS_RISK_DETECTED"||
                s.animator.status!="NO_ISSUES_IN_CHECKED_CONTRACTS"||
                s.rendering.status!="CLEAR_WITH_LIMITS"||
                s.input.definiteRisks>0||s.input.uncertainRisks>0||s.animator.definiteFindings>0||
                s.rendering.definiteFailures>0||s.rendering.reviews>0||
                s.input.findings.Any(f=>Risk(f.severity)||Review(f.severity))||
                s.animator.findings.Any(f=>Risk(f.severity)||Review(f.severity))||
                s.rendering.findings.Any(f=>Risk(f.severity)||Review(f.severity));
        }
        private static Dictionary<string,Accumulator> Index(HprSavedPreflight snapshot)
        {
            var index=new Dictionary<string,Accumulator>(StringComparer.Ordinal);
            foreach(var item in snapshot.input.findings)
            {
                if(item == null)throw new InvalidOperationException("Input finding missing");
                // Line numbers and natural-language details change after edits;
                // treat a shifted line as the SAME logical input problem.
                Add(index,"INPUT",item.severity,item.rule,item.asset,"(asset)","(rule)");
            }
            foreach(var item in snapshot.animator.findings)
            {
                if(item == null)throw new InvalidOperationException("Animator finding missing");
                Add(index,"ANIMATOR",item.severity,item.rule,item.asset,
                    item.scope ?? "(scope)",item.parameter ?? "(parameter)");
            }
            foreach(var item in snapshot.rendering.findings)
            {
                if(item == null)throw new InvalidOperationException("Rendering finding missing");
                Add(index,"RENDERING",item.severity,item.code,item.assetPath,
                    item.host ?? "(host)","(shader-check)");
            }
            return index;
        }
        private static void DiffEntries(HprPreflightDeltaReport result,
            Dictionary<string,Accumulator> previous,Dictionary<string,Accumulator> current)
        {
            var allKeys=new SortedSet<string>(previous.Keys,StringComparer.Ordinal);
            allKeys.UnionWith(current.Keys);
            foreach(var key in allKeys)
            {
                previous.TryGetValue(key,out var older);
                current.TryGetValue(key,out var newer);
                int oldCount=older==null?0:older.count;
                int newCount=newer==null?0:newer.count;
                result.unchangedFindingsCount+=Math.Min(oldCount,newCount);
                if (oldCount == newCount)continue;
                if (result.newFindings.Count + result.clearedFindings.Count >= MaximumDiffItems)
                {
                    result.incomplete=true;
                    return;
                }
                var origin=newCount>oldCount?newer:older;
                var item=new HprDeltaFinding {direction=newCount>oldCount?"NEW":"CLEARED",
                    category=origin.item.category,severity=origin.item.severity,
                    rule=origin.item.rule,asset=origin.item.asset,scope=origin.item.scope,
                    parameter=origin.item.parameter,occurrences=Math.Abs(newCount-oldCount)};
                if (newCount>oldCount)
                {result.newFindings.Add(item);result.newFindingsCount+=item.occurrences;}
                else
                {result.clearedFindings.Add(item);result.clearedFindingsCount+=item.occurrences;}
            }
        }
        public static HprPreflightDeltaReport Compare(HprSavedPreflight baseline,
            HprSavedPreflight current)
        {
            var report=new HprPreflightDeltaReport {
                baselineUnityVersion=baseline==null?null:baseline.unityVersion,
                currentUnityVersion=current==null?null:current.unityVersion,
                baselineSourceSha256=baseline==null?null:baseline.sourceSha256,
                currentSourceSha256=current==null?null:current.sourceSha256,
                baselineStatus=baseline==null?null:baseline.status,
                currentStatus=current==null?null:current.status,
                baselineInputHandling=baseline==null||baseline.input==null?null:baseline.input.inputHandling,
                currentInputHandling=current==null||current.input==null?null:current.input.inputHandling,
                baselineRenderPipeline=baseline==null||baseline.rendering==null?null:baseline.rendering.pipeline,
                currentRenderPipeline=current==null||current.rendering==null?null:current.rendering.pipeline,
                baselineRenderFolder=baseline==null||baseline.rendering==null?null:baseline.rendering.folder,
                currentRenderFolder=current==null||current.rendering==null?null:current.rendering.folder
            };
            if(!CheckedSnapshot(baseline) || !CheckedSnapshot(current))
            {
                report.incomplete=true;report.status="INCOMPLETE";
                report.verificationGap="At least one saved report is absent, unrecognized, truncated or missing required category findings. No clean comparison is possible.";
                return report;
            }
            report.versionMismatch=!string.Equals(baseline.unityVersion,current.unityVersion,
                StringComparison.Ordinal);
            report.configurationChanged=baseline.input.inputHandling != current.input.inputHandling ||
                baseline.input.inputSystemPackage != current.input.inputSystemPackage ||
                baseline.rendering.pipeline != current.rendering.pipeline ||
                baseline.rendering.folder != current.rendering.folder;
            report.summaryStatusChanged=baseline.status != current.status ||
                baseline.input.result != current.input.result ||
                baseline.animator.status != current.animator.status ||
                baseline.rendering.status != current.rendering.status;
            report.sourceCoverageChanged=baseline.input.scriptsRead != current.input.scriptsRead ||
                baseline.animator.controllersChecked != current.animator.controllersChecked ||
                baseline.animator.statesChecked != current.animator.statesChecked ||
                baseline.animator.transitionsChecked != current.animator.transitionsChecked ||
                baseline.rendering.materialPathsInspected != current.rendering.materialPathsInspected ||
                baseline.rendering.prefabPathsInspected != current.rendering.prefabPathsInspected ||
                baseline.rendering.materialSubassetsInspected != current.rendering.materialSubassetsInspected ||
                baseline.rendering.rendererSlotsInspected != current.rendering.rendererSlotsInspected;
            try
            {
                DiffEntries(report,Index(baseline),Index(current));
            }
            catch(Exception e)
            {
                report.incomplete=true;
                report.verificationGap="Source finding identity or output limit prevented safe comparison ("+
                    e.GetType().Name+").";
            }
            report.status=report.incomplete?"INCOMPLETE":
                report.versionMismatch || report.configurationChanged ||
                report.sourceCoverageChanged || report.summaryStatusChanged?"REVIEW_REQUIRED":
                report.newFindingsCount>0?"REGRESSIONS_FOUND":"NO_NEW_FINDINGS_WITH_LIMITS";
            if (!report.incomplete && (report.versionMismatch || report.configurationChanged ||
                report.sourceCoverageChanged || report.summaryStatusChanged))
                report.verificationGap="Different Unity version, audit settings, reported category status or scanned source coverage; compare only after reviewing why source evidence changed.";
            return report;
        }
    }
}
