#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using HPR.AudioPlatformContract;
using Object=UnityEngine.Object;

public static class AudioContractMutationQa
{
    const string Source="Assets/HPRAudioPlatformContract/Samples/Pad.wav";
    const string Root="Assets/HprAudioPrivateQA";
    const string Clip=Root+"/Witness.wav";
    static string Output=>Environment.GetEnvironmentVariable("HPR_AUDIO_MUTATION_OUT");
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
    static void Write(string file,ContractReport report)
    {using(var f=new FileStream(Path.Combine(Output,file),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(JsonUtility.ToJson(report,true));}
    static AudioImporter Importer()
    {
        var i=AssetImporter.GetAtPath(Clip) as AudioImporter;
        Check(i!=null,"Missing private native importer");return i;
    }
    static void Set(AudioImporter i,BuildTargetGroup target,uint rate,float quality)
    {
        var s=i.GetOverrideSampleSettings(target);
        s.loadType=AudioClipLoadType.CompressedInMemory;
        s.compressionFormat=AudioCompressionFormat.Vorbis;
        s.sampleRateSetting=AudioSampleRateSetting.OverrideSampleRate;
        s.sampleRateOverride=rate;s.quality=quality;s.preloadAudioData=false;
        Check(i.SetOverrideSampleSettings(target,s),"Private target override rejected.");
    }
    public static void Build()
    {
        Check(Application.isBatchMode&&Directory.Exists(Output)&&
              Directory.GetParent(Application.dataPath).FullName==Environment.GetEnvironmentVariable("HPR_AUDIO_MUTATION_PROJECT"),"Exact private buyer only.");
        Check(!AssetDatabase.IsValidFolder(Root),"Fresh private witness required.");
        AssetDatabase.CreateFolder("Assets","HprAudioPrivateQA");
        Check(AssetDatabase.CopyAsset(Source,Clip),"Copy into isolated private test fixture.");
        var i=Importer();
        Set(i,BuildTargetGroup.Standalone,22050,.25f);
        Set(i,BuildTargetGroup.Android,32000,.75f);
        i.SaveAndReimport();
        Debug.Log("HPR_AUDIO_MUTATION_FIXTURE_PASS");
    }
    public static void Run()
    {
        Check(Application.isBatchMode&&Directory.Exists(Output)&&
              Directory.GetParent(Application.dataPath).FullName==Environment.GetEnvironmentVariable("HPR_AUDIO_MUTATION_PROJECT"),"Exact private buyer only.");
        var folder=AssetDatabase.LoadMainAssetAtPath(Root);
        var r=AudioContractReview.Review(folder,"Standalone","Android",true);
        Check(!r.incomplete&&r.compared==1&&r.settingsDiffer==1,r.reason);
        var row=r.clips.Single();
        Check(row.differences.SequenceEqual(new[]{"OVERRIDE_SAMPLE_RATE","COMPRESSION_QUALITY"}),"Two specific differing configured rate and quality fields.");
        Check(row.baseline.sampleRateOverride==22050&&row.candidate.sampleRateOverride==32000&&
              row.baseline.quality==.25f&&row.candidate.quality==.75f,"Native override values.");
        Write("before.json",r);
        var importer=Importer();
        Set(importer,BuildTargetGroup.Android,22050,.25f);
        importer.SaveAndReimport();
        bool refused=false;
        try{AudioContractReview.ExportNew(r,folder,"Standalone","Android",true,Path.Combine(Output,"stale-refused.json"));}
        catch(InvalidOperationException){refused=true;}
        Check(refused&&!File.Exists(Path.Combine(Output,"stale-refused.json")),"Actual changed importer refused stale export.");
        var fresh=AudioContractReview.Review(folder,"Standalone","Android",true);
        Check(!fresh.incomplete&&fresh.compared==1&&fresh.settingsDiffer==0&&fresh.targetOverrideMissing==0&&
            fresh.clips.Single().guid==row.guid&&fresh.clips.Single().localId==row.localId,"Actual identity preserved and refreshed equal settings.");
        Write("after.json",fresh);
        AudioContractReview.ExportNew(fresh,folder,"Standalone","Android",true,Path.Combine(Output,"after-export.json"));
        using(var f=new FileStream(Path.Combine(Output,"result.txt"),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))
            w.WriteLine("HPR_AUDIO_MUTATION_PASS "+Application.unityVersion);
        Debug.Log("HPR_AUDIO_MUTATION_PASS "+Application.unityVersion);
    }
}
#endif
