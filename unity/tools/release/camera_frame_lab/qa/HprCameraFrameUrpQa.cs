// Private native URP and Fast Play witness; not buyer Assets.
#if UNITY_EDITOR && UNITY_6000_6_OR_NEWER
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HPR.CameraFrameLab;
public static class HprCameraFrameUrpQa
{
    const string Root="Assets/PrivateFrameUrp";
    static string output;
    static int checks,entered,returned,cycle;
    static double deadline;
    static bool oldEnabled,done;
    static EnterPlayModeOptions oldOptions;
    static string[] paths,hashes;
    static CameraFrameSnapshot prePlay;
    static string Output=>Environment.GetEnvironmentVariable("HPR_FRAME_OUT")??"";
    static void Check(bool v,string m){checks++;if(!v)throw new InvalidOperationException(m);}
    static void Scope()
    {output=Output;Check(Application.isBatchMode&&Directory.Exists(output)&&Directory.GetParent(Application.dataPath).FullName==output+"/project","Exact isolated batch project.");}
    static void Active()
    {Check(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset,"Actual active URP required.");}
    static void Write(string name,string body)
    {using(var w=new StreamWriter(new FileStream(Path.Combine(output,name),FileMode.CreateNew,FileAccess.Write)))w.WriteLine(body);}
    static void Refuse(Action a,string label)
    {try{a();}catch(InvalidOperationException){Check(true,label);return;}throw new Exception("Expected refusal: "+label);}
    static Camera Cam()=>GameObject.Find("Frame test camera").GetComponent<Camera>();
    static MeshRenderer[] Targets()=>new[]{GameObject.Find("Wide subject A").GetComponent<MeshRenderer>(),GameObject.Find("Wide subject B").GetComponent<MeshRenderer>()};
    static string Hash(string p){using(var f=File.OpenRead(p))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");}
    static void Preserve(){Check(paths.All(File.Exists)&&hashes.SequenceEqual(paths.Select(Hash)),"saved source and pipeline bytes unchanged");}
    public static void Setup()
    {
        Scope();Check(!AssetDatabase.IsValidFolder(Root),"Fresh private pipeline only.");
        AssetDatabase.CreateFolder("Assets","PrivateFrameUrp");
        var renderer=ScriptableObject.CreateInstance<UniversalRendererData>();
        AssetDatabase.CreateAsset(renderer,Root+"/Renderer.asset");
        var pipeline=UniversalRenderPipelineAsset.Create(renderer);
        AssetDatabase.CreateAsset(pipeline,Root+"/Pipeline.asset");
        AssetDatabase.SaveAssetIfDirty(renderer);AssetDatabase.SaveAssetIfDirty(pipeline);
        GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=null;Active();
        Write("pipeline-setup.txt","HPR_CAMERA_FRAME_ACTIVE_URP_SETUP_PASS");
    }
    static void OpenSaved()
    {
        EditorSceneManager.OpenScene("Assets/PrivateFrameExample.unity",OpenSceneMode.Single);
        Cam().aspect=16f/9;Active();
    }
    public static void FastPlay()
    {
        Scope();OpenSaved();
        var c=Cam();var rs=Targets();
        Check(CameraFrameScene.Capture(c,rs).Preview(.05,4d/3).canFit,"plain root camera works with active URP");
        // Current product deliberately excludes additional pipeline camera components.
        var extra=c.gameObject.AddComponent<UniversalAdditionalCameraData>();
        Refuse(()=>CameraFrameScene.Capture(c,rs),"URP additional camera data outside declared scope");
        UnityEngine.Object.DestroyImmediate(extra);
        Check(CameraFrameScene.Capture(c,rs).Preview(.05,4d/3).canFit,"plain root recapture after private exclusion fixture");
        // Reload the exact saved scene; do not persist exclusion fixture or other changes.
        OpenSaved();
        paths=Directory.GetFiles("Assets/HPRCameraFrameLab","*",SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(Root,"*",SearchOption.AllDirectories))
            .Concat(new[]{Root+".meta","Assets/HPRCameraFrameLab.meta","Assets/PrivateFrameExample.unity","Assets/PrivateFrameExample.unity.meta","Packages/manifest.json","Packages/packages-lock.json"}).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        hashes=paths.Select(Hash).ToArray();
        oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;
        cycle=0;entered=returned=0;done=false;deadline=EditorApplication.timeSinceStartup+180;
        EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;StartCycle();
    }
    static void StartCycle()
    {
        try{
            OpenSaved();var c=Cam();prePlay=CameraFrameScene.Capture(c,Targets());
            EditorSettings.enterPlayModeOptionsEnabled=true;
            EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload|(cycle==1?EnterPlayModeOptions.DisableSceneReload:EnterPlayModeOptions.None);
            EditorApplication.EnterPlaymode();
        }catch(Exception e){Finish(6,e.ToString());}
    }
    static void Changed(PlayModeStateChange state)
    {
        try{
            if(state==PlayModeStateChange.EnteredPlayMode)
            {
                entered++;Active();
                Check(EditorApplication.isPlaying&&(EditorSettings.enterPlayModeOptions&EnterPlayModeOptions.DisableDomainReload)!=0,"actual Fast Play");
                Check(((EditorSettings.enterPlayModeOptions&EnterPlayModeOptions.DisableSceneReload)!=0)==(cycle==1),"requested Scene Reload setting observed");
                var live=Cam();float lens=live.fieldOfView;var pose=live.transform.position;
                Refuse(()=>CameraFrameScene.Capture(live,Targets()),"capture refused in Play Mode");
                Refuse(()=>CameraFrameScene.Apply(prePlay,.05,4d/3),"apply refused in Play Mode");
                Check(!CameraFrameScene.IsCurrent(prePlay,out _),"Play snapshot not eligible");
                Check(live.fieldOfView==lens&&live.transform.position==pose,"Play refusal does not edit");
                EditorApplication.ExitPlaymode();
            }
            if(state==PlayModeStateChange.EnteredEditMode&&entered>returned)
            {
                returned++;Active();var c=Cam();c.aspect=16f/9;
                var original=CameraFrameScene.Capture(c,Targets());
                Check(Math.Abs(c.fieldOfView-40)<.001f&&original.Preview(.05,4d/3).canFit,"actual edit-mode recapture restored");
                var p=c.transform.position;var r=c.transform.rotation;
                var n=CameraFrameScene.Apply(original,.05,4d/3);
                Check(n.Preview(.05,4d/3).cases.All(k=>k.currentFits)&&c.transform.position==p&&c.transform.rotation==r,"post-Play lens-only fit");
                Undo.PerformUndo();Check(CameraFrameScene.IsCurrent(original,out _),"post-Play actual Undo restored");
                OpenSaved();Preserve();
                if(cycle==0){cycle=1;EditorApplication.delayCall+=StartCycle;}else Finish(0,"ok");
            }
        }catch(Exception e){Finish(6,e.ToString());}
    }
    static void Tick(){if(EditorApplication.timeSinceStartup>deadline)Finish(8,"Fast Play timeout");}
    static void Finish(int code,string reason)
    {
        if(done)return;done=true;
        EditorApplication.playModeStateChanged-=Changed;EditorApplication.update-=Tick;
        try{
            EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;
            if(code==0){Check(entered==2&&returned==2,"two actual Edit-Play-Edit cycles");Preserve();
                Write("fast-play-result.txt","HPR_CAMERA_FRAME_URP_FAST_PLAY_PASS "+Application.unityVersion+" checks="+checks+" domain-reload-off=2 scene-reload-off=1; plain root camera only; additional URP data explicitly refused.");
                Debug.Log("HPR_CAMERA_FRAME_URP_FAST_PLAY_PASS");}
            else Debug.LogError(reason);
        }catch(Exception e){Debug.LogError(e);code=7;}
        EditorApplication.Exit(code);
    }
}
#endif
