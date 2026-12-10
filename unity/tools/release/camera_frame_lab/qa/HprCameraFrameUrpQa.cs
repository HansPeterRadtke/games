// Private native URP and Fast Play witness; not buyer Assets.
#if UNITY_EDITOR && UNITY_6000_6_OR_NEWER
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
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
    static Camera Cam()=>GameObject.Find("Frame practice camera").GetComponent<Camera>();
    static MeshRenderer[] Targets()=>new[]{GameObject.Find("Practice subject A").GetComponent<MeshRenderer>(),GameObject.Find("Practice subject B").GetComponent<MeshRenderer>()};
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
        EditorSceneManager.OpenScene("Assets/PrivateConfiguredPractice.unity",OpenSceneMode.Single);
        Cam().aspect=16f/9;Active();
    }
    static UniversalAdditionalCameraData Data(Camera c)=>c.GetComponent<UniversalAdditionalCameraData>();
    static string Config(Camera c)=>EditorJsonUtility.ToJson(Data(c));
    static bool Near(double a,double b)=>Math.Abs(a-b)<.00015*(1+Math.Max(Math.Abs(a),Math.Abs(b)));
    static void NativeGeometry(Camera c,MeshRenderer[] rs)
    {
        var before=Config(c);var snapshot=CameraFrameScene.Capture(c,rs);var report=snapshot.Preview(.05,4d/3);
        var points=new List<Vector3>();
        foreach(var r in rs)
        {
            var b=r.GetComponent<MeshFilter>().sharedMesh.bounds;
            for(int i=0;i<8;i++)
                points.Add(r.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
        }
        float oldAspect=c.aspect,oldLens=c.orthographic?c.orthographicSize:c.fieldOfView;
        try{
            foreach(var k in report.cases)foreach(bool proposed in new[]{false,true})
            {
                var wanted=proposed?k.proposed:k.current;
                c.aspect=(float)k.aspect;float lens=(float)(proposed?report.proposedLens:report.currentLens);
                if(c.orthographic)c.orthographicSize=lens;else c.fieldOfView=lens;
                var projected=points.Select(x=>c.WorldToViewportPoint(x)).ToArray();
                Check(Near(wanted.left,projected.Min(x=>x.x))&&Near(wanted.right,projected.Max(x=>x.x))&&
                    Near(wanted.bottom,projected.Min(x=>x.y))&&Near(wanted.top,projected.Max(x=>x.y)),"configured camera independent native geometry "+k.name);
            }
        }finally{
            c.aspect=oldAspect;if(c.orthographic)c.orthographicSize=oldLens;else c.fieldOfView=oldLens;
        }
        Check(CameraFrameScene.IsCurrent(snapshot,out _)&&Config(c)==before,"native projection comparison restores settings");
    }
    public static void ConfigurePractice()
    {
        Scope();Active();
        Check(!File.Exists("Assets/PrivateConfiguredPractice.unity"),"Create-only configured sample copy.");
        EditorSceneManager.OpenScene("Assets/HPRCameraFrameLab/Examples/FramingPractice.unity",OpenSceneMode.Single);
        var c=Cam();c.aspect=16f/9;var rs=Targets();
        var extra=Data(c);if(extra==null)extra=c.gameObject.AddComponent<UniversalAdditionalCameraData>();
        Check(extra.enabled&&extra.renderType==CameraRenderType.Base&&extra.cameraStack!=null&&extra.cameraStack.Count==0&&
            !extra.useScreenCoordOverride&&extra.antialiasing==AntialiasingMode.None,"ordinary actual Base default camera");
        var before=Config(c);var scene=SceneManager.GetActiveScene();
        Check(EditorSceneManager.SaveScene(scene,"Assets/PrivateConfiguredPractice.unity"),"saved separate configured scene");
        c.aspect=16f/9;var snap=CameraFrameScene.Capture(c,rs);
        Check(Config(c)==before&&!scene.isDirty,"read-only configured capture leaves scene clean");
        NativeGeometry(c,rs);
        var r=snap.Preview(.05,4d/3);Check(r.canFit&&!r.cases[2].currentFits&&r.proposedLens>r.currentLens,"normal configured portrait problem");
        var pose=c.transform.position;var rot=c.transform.rotation;
        var applied=CameraFrameScene.Apply(snap,.05,4d/3);
        Check(Config(c)==before&&c.transform.position==pose&&c.transform.rotation==rot&&applied.Preview(.05,4d/3).cases.All(k=>k.currentFits),"configured apply changes only lens");
        Undo.PerformUndo();Check(CameraFrameScene.IsCurrent(snap,out _)&&Config(c)==before,"actual configured Undo restores exact captured state");
        c.orthographic=true;c.orthographicSize=3;NativeGeometry(c,rs);
        var ortho=CameraFrameScene.Capture(c,rs);var after=CameraFrameScene.Apply(ortho,.05,4d/3);
        Check(Config(c)==before&&after.Preview(.05,4d/3).cases.All(k=>k.currentFits),"actual configured orthographic apply");
        Undo.PerformUndo();Check(CameraFrameScene.IsCurrent(ortho,out _)&&Config(c)==before,"orthographic actual Undo");
        c.orthographic=false;c.fieldOfView=40;
        snap=CameraFrameScene.Capture(c,rs);extra.renderShadows=!extra.renderShadows;
        Check(!CameraFrameScene.IsCurrent(snap,out _),"changed additional settings invalidate capture");
        Refuse(()=>CameraFrameScene.Apply(snap,.05,4d/3),"stale URP settings refuse Apply");
        extra.renderShadows=!extra.renderShadows;
        extra.renderType=CameraRenderType.Overlay;
        Refuse(()=>CameraFrameScene.Capture(c,rs),"Overlay refused");extra.renderType=CameraRenderType.Base;
        var overlay=new GameObject("Private overlay",typeof(Camera)).GetComponent<Camera>();
        var overlayData=overlay.gameObject.AddComponent<UniversalAdditionalCameraData>();overlayData.renderType=CameraRenderType.Overlay;
        extra.cameraStack.Add(overlay);
        Refuse(()=>CameraFrameScene.Capture(c,rs),"nonempty stack refused");
        extra.cameraStack.Clear();UnityEngine.Object.DestroyImmediate(overlay.gameObject);
        extra.useScreenCoordOverride=true;Refuse(()=>CameraFrameScene.Capture(c,rs),"screen override refused");extra.useScreenCoordOverride=false;
        extra.antialiasing=AntialiasingMode.TemporalAntiAliasing;Refuse(()=>CameraFrameScene.Capture(c,rs),"temporal jitter refused");extra.antialiasing=AntialiasingMode.None;
        extra.enabled=false;Refuse(()=>CameraFrameScene.Capture(c,rs),"disabled data refused");extra.enabled=true;
        var pipeline=(UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        var state=EditorJsonUtility.ToJson(pipeline);snap=CameraFrameScene.Capture(c,rs);
        float scale=pipeline.renderScale;
        try{pipeline.renderScale=scale==1?.8f:1f;Check(!CameraFrameScene.IsCurrent(snap,out _),"changed active pipeline state invalidates capture");}
        finally{pipeline.renderScale=scale;}
        Check(EditorJsonUtility.ToJson(pipeline)==state,"pipeline setting restored");
        OpenSaved();Check(Data(Cam())!=null&&CameraFrameScene.Capture(Cam(),Targets()).Preview(.05,4d/3).canFit,"configured sample reopened");
        Write("configured-practice-result.txt","HPR_CAMERA_FRAME_CONFIGURED_URP_PASS "+Application.unityVersion+" checks="+checks);
        Debug.Log("HPR_CAMERA_FRAME_CONFIGURED_URP_PASS");
    }
    public static void FastPlay()
    {
        Scope();OpenSaved();
        var c=Cam();var rs=Targets();
        Check(Data(c)!=null&&CameraFrameScene.Capture(c,rs).Preview(.05,4d/3).canFit,"ordinary configured Base camera works with active URP");
        paths=Directory.GetFiles("Assets/HPRCameraFrameLab","*",SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(Root,"*",SearchOption.AllDirectories))
            .Concat(new[]{Root+".meta","Assets/HPRCameraFrameLab.meta","Assets/PrivateConfiguredPractice.unity","Assets/PrivateConfiguredPractice.unity.meta","Packages/manifest.json","Packages/packages-lock.json"}).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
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
                var p=c.transform.position;var r=c.transform.rotation;var config=Config(c);
                var n=CameraFrameScene.Apply(original,.05,4d/3);
                Check(n.Preview(.05,4d/3).cases.All(k=>k.currentFits)&&c.transform.position==p&&c.transform.rotation==r&&Config(c)==config,"post-Play lens-only fit and unchanged URP data");
                Undo.PerformUndo();Check(CameraFrameScene.IsCurrent(original,out _)&&Config(c)==config,"post-Play actual Undo restored");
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
                Write("fast-play-result.txt","HPR_CAMERA_FRAME_URP_FAST_PLAY_PASS "+Application.unityVersion+" checks="+checks+" domain-reload-off=2 scene-reload-off=1; ordinary configured Base URP camera, empty stack.");
                Debug.Log("HPR_CAMERA_FRAME_URP_FAST_PLAY_PASS");}
            else Debug.LogError(reason);
        }catch(Exception e){Debug.LogError(e);code=7;}
        EditorApplication.Exit(code);
    }
}
#endif
