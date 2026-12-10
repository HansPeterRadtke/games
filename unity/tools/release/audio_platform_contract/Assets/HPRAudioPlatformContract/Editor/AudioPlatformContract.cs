#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace HPR.AudioPlatformContract
{
    [Serializable] public sealed class TargetSettings
    {
        public bool explicitOverride, preloadAudioData;
        public string loadType, compressionFormat, sampleRateSetting;
        public float quality;
        public uint sampleRateOverride;
    }
    [Serializable] public sealed class ClipObservation
    {
        public string path, guid, localId;
        public bool forceToMono, ambisonic, loadInBackground;
        public TargetSettings baseline, candidate;
        public List<string> differences=new List<string>();
        public bool targetOverrideMissing;
    }
    [Serializable] public sealed class ContractReport
    {
        public int schemaVersion=1, compared, settingsDiffer, explicitnessDiffers, targetOverrideMissing;
        public bool incomplete=true, requireExplicitTarget;
        public string scopePath, scopeGuid, baselineTarget, candidateTarget, unityVersion, reason;
        public List<ClipObservation> clips=new List<ClipObservation>();
    }

    /// <summary>Read saved AudioImporter settings. Never changes the active build target or an asset.</summary>
    public static class AudioContractReview
    {
        public const int MaxClips=2048, MaxText=1024, MaxExportBytes=16*1024*1024;
        public static readonly string[] TargetNames={"Standalone","Android","iOS","WebGL"};
        const string Scope="Configured target importer settings returned by this Editor, including translated defaults. Differences are observations, not optimization failures or measured runtime memory, codec, build or playback results.";
        static void Stable()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the review in stable Edit Mode.");
        }
        static string Checked(string s)
        {
            if(string.IsNullOrEmpty(s)||s.Length>MaxText||s.IndexOf('\0')>=0)
                throw new InvalidOperationException("Missing or oversized source identity.");
            return s;
        }
        static BuildTargetGroup Target(string name)
        {
            if(!TargetNames.Contains(name,StringComparer.Ordinal)||
               !Enum.TryParse<BuildTargetGroup>(name,out var value)||value==BuildTargetGroup.Unknown)
                throw new ArgumentException("Select a supported target: Standalone, Android, iOS or WebGL.");
            return value;
        }
        static void Cancel(Func<bool> cancel)
        {if(cancel!=null&&cancel())throw new OperationCanceledException();}
        static string GuidOf(Object o,out string localId)
        {
            if(o==null||!EditorUtility.IsPersistent(o)||EditorUtility.IsDirty(o)||
               !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out string guid,out long id)||
               string.IsNullOrEmpty(guid)||id==0)throw new InvalidOperationException("A saved persistent source identity is unavailable.");
            localId=id.ToString(CultureInfo.InvariantCulture);return guid;
        }
        static TargetSettings Read(AudioImporter importer,BuildTargetGroup target)
        {
            // GetOverrideSampleSettings returns translated defaults for the requested target
            // when no explicit override exists. Do not substitute defaultSampleSettings.
            bool explicitOverride=importer.ContainsSampleSettingsOverride(target);
            AudioImporterSampleSettings s=importer.GetOverrideSampleSettings(target);
            if(!Enum.IsDefined(typeof(AudioClipLoadType),s.loadType)||
               !Enum.IsDefined(typeof(AudioCompressionFormat),s.compressionFormat)||
               !Enum.IsDefined(typeof(AudioSampleRateSetting),s.sampleRateSetting)||
               float.IsNaN(s.quality)||float.IsInfinity(s.quality)||s.quality<0||s.quality>1||
               (s.sampleRateSetting==AudioSampleRateSetting.OverrideSampleRate&&s.sampleRateOverride==0))
                throw new InvalidOperationException("Unrecognized or invalid imported settings.");
            return new TargetSettings{explicitOverride=explicitOverride,loadType=s.loadType.ToString(),
                compressionFormat=s.compressionFormat.ToString(),sampleRateSetting=s.sampleRateSetting.ToString(),
                quality=s.quality,sampleRateOverride=s.sampleRateOverride,preloadAudioData=s.preloadAudioData};
        }
        static bool UsesQuality(string format)=>format=="Vorbis"||format=="MP3"||format=="AAC";
        static void Compare(ClipObservation row)
        {
            var a=row.baseline;var b=row.candidate;var d=row.differences;
            if(a.loadType!=b.loadType)d.Add("LOAD_TYPE");
            if(a.compressionFormat!=b.compressionFormat)d.Add("COMPRESSION_FORMAT");
            if(a.sampleRateSetting!=b.sampleRateSetting)d.Add("SAMPLE_RATE_MODE");
            // Dormant override/quality fields are retained in the snapshot but not flagged
            // as independently meaningful when they do not apply on either side.
            if(a.sampleRateSetting=="OverrideSampleRate"&&b.sampleRateSetting=="OverrideSampleRate"&&a.sampleRateOverride!=b.sampleRateOverride)d.Add("OVERRIDE_SAMPLE_RATE");
            if(a.compressionFormat==b.compressionFormat&&UsesQuality(a.compressionFormat)&&a.quality!=b.quality)d.Add("COMPRESSION_QUALITY");
            if(a.preloadAudioData!=b.preloadAudioData)d.Add("PRELOAD_AUDIO_DATA");
        }
        public static ContractReport Review(Object folder,string baselineTarget,string candidateTarget,bool requireExplicitTarget=false,Func<bool> cancel=null)
        {
            var r=new ContractReport{unityVersion=Application.unityVersion,baselineTarget=baselineTarget,candidateTarget=candidateTarget,requireExplicitTarget=requireExplicitTarget};
            try
            {
                Stable();var a=Target(baselineTarget);var b=Target(candidateTarget);
                if(a==b)throw new ArgumentException("Select two distinct build targets.");
                if(folder==null)throw new ArgumentException("Select a saved audio source folder.");
                r.scopePath=Checked(AssetDatabase.GetAssetPath(folder));
                if(!r.scopePath.StartsWith("Assets/",StringComparison.Ordinal)||!AssetDatabase.IsValidFolder(r.scopePath))
                    throw new ArgumentException("Select a saved subfolder under Assets.");
                r.scopeGuid=GuidOf(folder,out _);
                var guids=AssetDatabase.FindAssets("t:AudioClip",new[]{r.scopePath});
                if(guids==null||guids.Length==0)throw new InvalidOperationException("No imported AudioClip assets found.");
                if(guids.Length>MaxClips)throw new InvalidOperationException("Audio source limit reached; narrow the selected folder.");
                var seen=new HashSet<string>(StringComparer.Ordinal);
                foreach(var guid in guids.Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal))
                {
                    Cancel(cancel);
                    string path=Checked(AssetDatabase.GUIDToAssetPath(guid));
                    if(!path.StartsWith(r.scopePath+"/",StringComparison.Ordinal)||path.IndexOf('\\')>=0)
                        throw new InvalidOperationException("Unresolved or out-of-scope audio asset.");
                    var importer=AssetImporter.GetAtPath(path) as AudioImporter;
                    var clip=AssetDatabase.LoadMainAssetAtPath(path) as AudioClip;
                    if(importer==null||EditorUtility.IsDirty(importer)||clip==null)
                        throw new InvalidOperationException("Unsupported or unsaved native AudioImporter at "+path);
                    string actualGuid=GuidOf(clip,out string localId);
                    if(actualGuid!=guid||!seen.Add(actualGuid+":"+localId))
                        throw new InvalidOperationException("Unexpected source identity at "+path);
                    var row=new ClipObservation{path=path,guid=actualGuid,localId=localId,
                        forceToMono=importer.forceToMono,ambisonic=importer.ambisonic,loadInBackground=importer.loadInBackground,
                        baseline=Read(importer,a),candidate=Read(importer,b)};
                    Compare(row);
                    row.targetOverrideMissing=requireExplicitTarget&&!row.candidate.explicitOverride;
                    r.clips.Add(row);
                    if(row.differences.Count>0)r.settingsDiffer++;
                    if(row.baseline.explicitOverride!=row.candidate.explicitOverride)r.explicitnessDiffers++;
                    if(row.targetOverrideMissing)r.targetOverrideMissing++;
                }
                r.clips=r.clips.OrderBy(x=>x.path,StringComparer.Ordinal).ToList();
                r.compared=r.clips.Count;r.incomplete=false;r.reason=Scope;
            }
            catch(OperationCanceledException){r.reason="Canceled; incomplete review.";}
            catch(Exception e){r.reason=e.Message;}
            return r;
        }
        public static void ExportNew(ContractReport report,Object folder,string baselineTarget,string candidateTarget,bool requireExplicitTarget,string destination)
        {
            if(report==null||report.incomplete||string.IsNullOrEmpty(destination)||!Path.IsPathRooted(destination))
                throw new ArgumentException("Complete report and absolute new destination required.");
            string json=JsonUtility.ToJson(report,true);
            var fresh=Review(folder,baselineTarget,candidateTarget,requireExplicitTarget);
            if(fresh.incomplete||JsonUtility.ToJson(fresh,true)!=json)
                throw new InvalidOperationException("Source observations changed; run a fresh review.");
            string project=Directory.GetParent(Application.dataPath).FullName.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            string full=Path.GetFullPath(destination);
            if(full.Equals(project,StringComparison.OrdinalIgnoreCase)||full.StartsWith(project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Report must be outside the Unity project.");
            foreach(var path in new[]{project,Path.GetDirectoryName(full)})
                for(var p=new DirectoryInfo(path);p!=null;p=p.Parent)
                    if(!p.Exists||(p.Attributes&FileAttributes.ReparsePoint)!=0)
                        throw new IOException("Use existing ordinary directories, not a link.");
            if(Encoding.UTF8.GetByteCount(json)>MaxExportBytes)throw new IOException("Report output limit.");
            using(var f=new FileStream(full,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var w=new StreamWriter(f,new UTF8Encoding(false)))w.Write(json);
        }
    }
}
#endif
