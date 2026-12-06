using System;
using System.Collections.Generic;
using System.Linq;

namespace HPR.AvatarMaskPathReview
{
    [Serializable]
    public sealed class MaskPath
    {
        public string path;
        public bool active;
        public int index;
    }

    [Serializable]
    public sealed class MaskPathFinding
    {
        public string path, status;
        public int maskEntries, activeEntries, hierarchyMatches, clipBindings;
    }

    [Serializable]
    public sealed class MaskPathReport
    {
        public int schemaVersion = 1;
        public string unityVersion, maskAsset, maskGuid, rootName, rootAsset, clipAsset, clipGuid, reason;
        public bool incomplete = true, clipRequested, humanoidClip;
        public int hierarchyTransforms, maskRows, activeRows, inactiveRows, transformCurveBindings,
            excludedCurveBindings, exactActive, exactInactive, missingActive, missingInactive,
            ambiguousPaths, duplicateMaskPaths, clipUnlisted, clipActive, clipInactive, clipUnresolved;
        public List<MaskPathFinding> maskFindings = new List<MaskPathFinding>();
        public List<MaskPathFinding> clipFindings = new List<MaskPathFinding>();
    }

    public static class MaskPathCore
    {
        public const int MaxTransforms = 8192, MaxMaskRows = 8192, MaxCurveBindings = 20000,
            MaxFindings = 6000, MaxPathLength = 1024;

        public static bool ValidPath(string path)
        {
            if (path == null || path.Length > MaxPathLength || path.IndexOf('\0') >= 0) return false;
            if (path.Length == 0) return true; // exact selected root
            return !path.Split('/').Any(x => x.Length == 0 || x == "." || x == "..");
        }

        public static MaskPathReport Compare(IEnumerable<string> hierarchy, IEnumerable<MaskPath> mask,
            IEnumerable<string> clip, bool clipRequested, Func<bool> cancel = null)
        {
            var r = new MaskPathReport {clipRequested = clipRequested, reason = "Review not completed."};
            try
            {
                if (hierarchy == null || mask == null || (clipRequested && clip == null))
                    throw new ArgumentException("Hierarchy, mask and requested clip data are required.");
                var nodes = new Dictionary<string,int>(StringComparer.Ordinal);
                var rows = new Dictionary<string,List<MaskPath>>(StringComparer.Ordinal);
                var curves = new Dictionary<string,int>(StringComparer.Ordinal);
                void Increment(Dictionary<string,int> d,string p)
                { d.TryGetValue(p,out int count);d[p]=count+1; }
                void Check(string p)
                {
                    if(cancel!=null&&cancel())throw new OperationCanceledException();
                    if(!ValidPath(p))throw new ArgumentException("Unsupported or invalid hierarchy/mask/curve path.");
                }
                foreach(string p in hierarchy)
                {
                    if(++r.hierarchyTransforms>MaxTransforms)throw new InvalidOperationException("Hierarchy limit reached.");
                    Check(p);Increment(nodes,p);
                }
                if(!nodes.TryGetValue("",out int roots)||roots!=1)
                    throw new InvalidOperationException("Exactly one selected root is required.");
                foreach(MaskPath row in mask)
                {
                    if(++r.maskRows>MaxMaskRows)throw new InvalidOperationException("Mask row limit reached.");
                    if(row==null)throw new ArgumentException("Null mask row.");
                    Check(row.path);
                    if(row.active)r.activeRows++;else r.inactiveRows++;
                    if(!rows.TryGetValue(row.path,out var list))rows.Add(row.path,list=new List<MaskPath>());
                    list.Add(row);
                }
                if(clipRequested)
                    foreach(string p in clip)
                    {
                        if(++r.transformCurveBindings>MaxCurveBindings)throw new InvalidOperationException("Curve binding limit reached.");
                        Check(p);Increment(curves,p);
                    }
                if(rows.Count+curves.Count>MaxFindings)throw new InvalidOperationException("Report row limit reached.");
                foreach(var pair in rows.OrderBy(x=>x.Key,StringComparer.Ordinal))
                {
                    Check(pair.Key);nodes.TryGetValue(pair.Key,out int matches);curves.TryGetValue(pair.Key,out int bindings);
                    int active=pair.Value.Count(x=>x.active);
                    string status;
                    if(pair.Value.Count>1){status="DUPLICATE_MASK_PATH";r.duplicateMaskPaths++;}
                    else if(matches>1){status="AMBIGUOUS_HIERARCHY";r.ambiguousPaths++;}
                    else if(matches==0){if(active>0){status="MISSING_ACTIVE";r.missingActive++;}else{status="MISSING_INACTIVE";r.missingInactive++;}}
                    else if(active>0){status="EXACT_ACTIVE";r.exactActive++;}else{status="EXACT_INACTIVE";r.exactInactive++;}
                    r.maskFindings.Add(new MaskPathFinding{path=pair.Key,status=status,maskEntries=pair.Value.Count,
                        activeEntries=active,hierarchyMatches=matches,clipBindings=bindings});
                }
                foreach(var pair in curves.OrderBy(x=>x.Key,StringComparer.Ordinal))
                {
                    Check(pair.Key);nodes.TryGetValue(pair.Key,out int matches);rows.TryGetValue(pair.Key,out var maskRows);
                    int count=maskRows==null?0:maskRows.Count,active=maskRows==null?0:maskRows.Count(x=>x.active);
                    string status;
                    if(matches!=1||count>1){status=matches==0?"CLIP_PATH_NOT_VISIBLE":matches>1?"CLIP_PATH_AMBIGUOUS":"CLIP_MASK_DUPLICATE";r.clipUnresolved++;}
                    else if(count==0){status="CLIP_PATH_UNLISTED";r.clipUnlisted++;}
                    else if(active>0){status="CLIP_EXACT_ACTIVE";r.clipActive++;}
                    else{status="CLIP_EXACT_INACTIVE";r.clipInactive++;}
                    r.clipFindings.Add(new MaskPathFinding{path=pair.Key,status=status,maskEntries=count,
                        activeEntries=active,hierarchyMatches=matches,clipBindings=pair.Value});
                }
                r.incomplete=false;
                r.reason="Exact selected-root path comparison only; not a prediction of runtime layer blending or humanoid masking.";
            }
            catch(OperationCanceledException){r.reason="Canceled; partial evidence is not a complete review.";}
            catch(Exception e){r.reason=e.Message;}
            return r;
        }
    }
}
