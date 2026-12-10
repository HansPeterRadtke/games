#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using HPR.AudioPlatformContract;
using Object=UnityEngine.Object;

public static class AudioContractNativeQa
{
    const string Root="Assets/HPRAudioPlatformContract";
    const string Samples=Root+"/Samples";
    static string Output=>Environment.GetEnvironmentVariable("HPR_AUDIO_QA_OUT");
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
    static void Scope()
    {
        Check(Application.isBatchMode&&Directory.Exists(Output)&&
              Directory.GetParent(Application.dataPath).FullName==Output+"/project","Exact private project only.");
    }
    static AudioImporter Importer(string name)
    {
        var i=AssetImporter.GetAtPath(Samples+"/"+name+".wav") as AudioImporter;
        Check(i!=null,"Missing native AudioImporter: "+name);return i;
    }
    static AudioImporterSampleSettings Defaults(AudioImporter i)
    {
        var s=i.defaultSampleSettings;s.loadType=AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat=AudioCompressionFormat.PCM;s.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
        s.sampleRateOverride=44100;s.quality=1f;s.preloadAudioData=true;return s;
    }
    public static void Configure()
    {
        Scope();
        foreach(string name in new[]{"Click","Pad","Pulse"})
        {
            var i=Importer(name);var s=Defaults(i);i.defaultSampleSettings=s;
            i.forceToMono=false;i.ambisonic=false;i.loadInBackground=false;
            if(name!="Pulse")Check(i.SetOverrideSampleSettings(BuildTargetGroup.Standalone,s),"Standalone override failed: "+name);
            if(name=="Pad")
            {
                s.loadType=AudioClipLoadType.CompressedInMemory;
                s.compressionFormat=AudioCompressionFormat.Vorbis;
                s.sampleRateSetting=AudioSampleRateSetting.OverrideSampleRate;
                s.sampleRateOverride=22050;s.quality=.5f;s.preloadAudioData=false;
                Check(i.SetOverrideSampleSettings(BuildTargetGroup.Android,s),"Android override failed");
            }
            i.SaveAndReimport();
        }
        Debug.Log("HPR_AUDIO_CONFIGURE_PASS");
    }
    static Object Folder()=>AssetDatabase.LoadMainAssetAtPath(Samples);
    static ClipObservation Row(ContractReport r,string n)=>r.clips.Single(x=>x.path.EndsWith("/"+n+".wav",StringComparison.Ordinal));
    public static void Verify(ContractReport r,bool policy)
    {
        Check(!r.incomplete,r.reason);
        Check(r.compared==3&&r.clips.Count==3&&r.explicitnessDiffers==1,"Actual clip/explicitness counts");
        Check(r.targetOverrideMissing==(policy?2:0),"Optional target override policy count");
        Check(r.clips.Select(x=>x.guid+":"+x.localId).Distinct().Count()==3,"Three distinct persistent audio identities");
        var click=Row(r,"Click");var pad=Row(r,"Pad");var pulse=Row(r,"Pulse");
        Check(click.baseline.explicitOverride&&!click.candidate.explicitOverride,"Click explicitness");
        Check(pad.baseline.explicitOverride&&pad.candidate.explicitOverride,"Pad explicitness");
        Check(!pulse.baseline.explicitOverride&&!pulse.candidate.explicitOverride,"Pulse inherited");
        Check(pad.baseline.loadType=="DecompressOnLoad"&&pad.candidate.loadType=="CompressedInMemory"&&
            pad.baseline.compressionFormat=="PCM"&&pad.candidate.compressionFormat=="Vorbis"&&
            pad.baseline.sampleRateSetting=="PreserveSampleRate"&&pad.candidate.sampleRateSetting=="OverrideSampleRate"&&
            pad.candidate.sampleRateOverride==22050&&Math.Abs(pad.candidate.quality-.5f)<.00001f&&
            pad.baseline.preloadAudioData&&!pad.candidate.preloadAudioData,"Pad intended target settings");
        Check(pad.differences.SequenceEqual(new[]{"LOAD_TYPE","COMPRESSION_FORMAT","SAMPLE_RATE_MODE","PRELOAD_AUDIO_DATA"}),"Pad exact findings");
        foreach(var x in r.clips)
        {
            var name=Path.GetFileNameWithoutExtension(x.path);
            var i=Importer(name);
            foreach(var pair in new[]{Tuple.Create(BuildTargetGroup.Standalone,x.baseline),Tuple.Create(BuildTargetGroup.Android,x.candidate)})
            {
                var s=i.GetOverrideSampleSettings(pair.Item1);var y=pair.Item2;
                Check(y.explicitOverride==i.ContainsSampleSettingsOverride(pair.Item1)&&
                    y.loadType==s.loadType.ToString()&&y.compressionFormat==s.compressionFormat.ToString()&&
                    y.sampleRateSetting==s.sampleRateSetting.ToString()&&y.sampleRateOverride==s.sampleRateOverride&&
                    y.quality==s.quality&&y.preloadAudioData==s.preloadAudioData,"Actual target API observations");
            }
        }
        Check(r.settingsDiffer==r.clips.Count(x=>x.differences.Count!=0),"Actual settings-differ aggregate");
    }
    static void Write(string file,ContractReport r)
    {using(var f=new FileStream(Path.Combine(Output,file),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(JsonUtility.ToJson(r,true));}
    public static void Run()
    {
        Scope();var folder=Folder();var active=EditorUserBuildSettings.activeBuildTarget;
        var r=AudioContractReview.Review(folder,"Standalone","Android",true);
        Verify(r,true);Write("policy-report.json",r);
        var off=AudioContractReview.Review(folder,"Standalone","Android",false);
        Verify(off,false);Write("default-report.json",off);
        Check(AudioContractReview.Review(folder,"Standalone","Standalone").incomplete,"Same platform refused");
        Check(AudioContractReview.Review(folder,"Standalone","Unknown").incomplete,"Unknown platform refused");
        Check(AudioContractReview.Review(null,"Standalone","Android").incomplete,"Missing scope refused");
        Check(AudioContractReview.Review(folder,"Standalone","Android",false,()=>true).incomplete,"Cancellation incomplete");
        Check(AudioContractReview.Review(AssetDatabase.LoadMainAssetAtPath(Root+"/Editor"),"Standalone","Android").incomplete,"Empty scope incomplete");
        foreach(string target in new[]{"iOS","WebGL"})
        {
            var other=AudioContractReview.Review(folder,"Standalone",target);
            Check(!other.incomplete&&other.compared==3,target+" configured settings readable: "+other.reason);
            Write(target+"-report.json",other);
        }
        var file=Path.Combine(Output,"policy-export.json");
        AudioContractReview.ExportNew(r,folder,"Standalone","Android",true,file);
        bool refused=false;try{AudioContractReview.ExportNew(r,folder,"Standalone","Android",true,file);}catch(IOException){refused=true;}
        Check(refused,"Overwrite refused");
        refused=false;try{AudioContractReview.ExportNew(r,folder,"Standalone","Android",true,Path.Combine(Directory.GetParent(Application.dataPath).FullName,"forbidden.json"));}catch(IOException){refused=true;}
        Check(refused,"In-project export refused");
        refused=false;try{AudioContractReview.ExportNew(r,folder,"Standalone","Android",false,Path.Combine(Output,"stale.json"));}catch(InvalidOperationException){refused=true;}
        Check(refused&&!File.Exists(Path.Combine(Output,"stale.json")),"Changed policy stale refusal");
        Check(active==EditorUserBuildSettings.activeBuildTarget,"No target switch");
        using(var f=new FileStream(Path.Combine(Output,"result.txt"),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine("HPR_AUDIO_NATIVE_PASS "+Application.unityVersion);
        Debug.Log("HPR_AUDIO_NATIVE_PASS "+Application.unityVersion);
    }
    public static void Export()
    {
        Scope();var p=Environment.GetEnvironmentVariable("HPR_AUDIO_EXPORT");
        Check(Path.IsPathRooted(p)&&!File.Exists(p),"New private archive only.");
#pragma warning disable 0618
        AssetDatabase.ExportPackage(Root,p,ExportPackageOptions.Recurse);
#pragma warning restore 0618
        Check(File.Exists(p),"Native export missing.");Debug.Log("HPR_AUDIO_EXPORT_PASS");
    }
}
#endif
