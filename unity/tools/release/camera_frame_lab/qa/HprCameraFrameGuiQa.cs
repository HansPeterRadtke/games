// Private GUI acceptance fixture only; not part of the buyer archive.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HPR.CameraFrameLab;
public static class HprCameraFrameGuiQa
{
    static HprCameraFrameWindow window;
    static Camera camera;
    static MeshRenderer[] meshes;
    static CameraFrameSnapshot original;
    static string urpState;
    static string output;
    static double deadline, next;
    static int stage;
    static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
    static T Get<T>(string name)=>(T)typeof(HprCameraFrameWindow).GetField(name,Private).GetValue(window);
    static void Write(string name,string body)
    {using(var w=new StreamWriter(new FileStream(Path.Combine(output,name),FileMode.CreateNew,FileAccess.Write)))w.WriteLine(body);}
    static void Delay(int s){stage=s;next=EditorApplication.timeSinceStartup+1.25;window.Repaint();}
    static string Config()=>EditorJsonUtility.ToJson(camera.GetComponent<UniversalAdditionalCameraData>());
    static bool IsOriginal()=>CameraFrameScene.IsCurrent(original,out _)&&Config()==urpState;
    static void RenderWitness(string name,int width,int height)
    {
        var before=CameraFrameScene.Capture(camera,meshes);
        var originalAspect=camera.aspect;
        var active=RenderTexture.active;
        var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);
        var pixels=new Texture2D(width,height,TextureFormat.RGB24,false);
        try{
            target.Create();
            camera.aspect=(float)width/height;
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};
            Check(RenderPipeline.SupportsRenderRequest(camera,request),"public URP camera render request supported");
            RenderPipeline.SubmitRenderRequest(camera,request);
            RenderTexture.active=target;
            pixels.ReadPixels(new Rect(0,0,width,height),0,0);pixels.Apply(false);
            using(var f=new FileStream(Path.Combine(output,name+".png"),FileMode.CreateNew,FileAccess.Write))
            {var bytes=pixels.EncodeToPNG();f.Write(bytes,0,bytes.Length);}
        }finally{
            RenderTexture.active=active;camera.aspect=originalAspect;
            target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(pixels);
        }
        Check(CameraFrameScene.IsCurrent(before,out _)&&Config()==urpState,"render witness did not alter camera or pipeline state");
    }
    public static void Open()
    {
        output=Environment.GetEnvironmentVariable("HPR_FRAME_GUI_OUT")??"";
        Check(!Application.isBatchMode&&Directory.Exists(output)&&Directory.GetParent(Application.dataPath).FullName==
              Environment.GetEnvironmentVariable("HPR_FRAME_GUI_PROJECT"),"Exact isolated graphical project.");
        EditorSceneManager.OpenScene("Assets/PrivateConfiguredPractice.unity",OpenSceneMode.Single);
        camera=GameObject.Find("Frame practice camera").GetComponent<Camera>();camera.aspect=16f/9;
        meshes=new[]{GameObject.Find("Practice subject A").GetComponent<MeshRenderer>(),GameObject.Find("Practice subject B").GetComponent<MeshRenderer>()};
        Check(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset,"actual URP active");
        var extra=camera.GetComponent<UniversalAdditionalCameraData>();
        Check(extra!=null&&extra.renderType==CameraRenderType.Base&&extra.cameraStack.Count==0,"actual configured Base camera");
        urpState=Config();original=CameraFrameScene.Capture(camera,meshes);
        Selection.objects=meshes.Select(x=>(UnityEngine.Object)x.gameObject).ToArray();
        HprCameraFrameWindow.Open();window=EditorWindow.GetWindow<HprCameraFrameWindow>();
        typeof(HprCameraFrameWindow).GetField("camera",Private).SetValue(window,camera);
        window.position=new Rect(60,55,1320,1060);window.Focus();
        EditorGUIUtility.systemCopyBuffer="HPR_CAMERA_PRIVATE_COPY_SENTINEL";
        deadline=EditorApplication.timeSinceStartup+420;Delay(0);
        EditorApplication.update+=Tick;
    }
    static void Tick()
    {
        try{
            Check(EditorApplication.timeSinceStartup<deadline,"GUI timeout");
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
            if(stage==0)
            {
                Check(Get<CameraFrameSnapshot>("captured")==null&&IsOriginal(),"teaching example read-only");
                // Editor startup may restore a saved selection after Open(). Prepare the
                // private QA selection only after initialization and verify before clicks.
                Selection.objects=meshes.Select(x=>(UnityEngine.Object)x.gameObject).ToArray();
                window.Focus();
                Delay(14);return;
            }
            if(stage==14)
            {
                Check(Selection.gameObjects.Length==2&&CameraFrameScene.SameTargets(original,
                    Selection.gameObjects.Select(x=>x.GetComponent<MeshRenderer>())),"exact multi-selection after editor initialization");
                RenderWitness("sample-current-landscape",640,360);
                RenderWitness("sample-current-portrait",360,640);
                Write("ready.txt","Exact configured URP camera and two selected sample mesh GameObjects; actual window opened.");
                stage=1;return;
            }
            if(stage==1&&Get<CameraFrameSnapshot>("captured")==null)
            {
                // In this isolated QA, preserve the explicitly prepared selection if
                // first focus causes the Editor to restore another selection.
                if(!CameraFrameScene.SameTargets(original,Selection.gameObjects.Select(x=>x.GetComponent<MeshRenderer>())))
                {
                    File.AppendAllText(Path.Combine(output,"selection-diagnostic.txt"),"Selection changed during focus; restored exact private QA setup.\n");
                    Selection.objects=meshes.Select(x=>(UnityEngine.Object)x.gameObject).ToArray();
                    window.Repaint();
                }
            }
            if(stage==1&&Get<CameraFrameSnapshot>("captured")!=null)
            {
                Check(IsOriginal()&&CameraFrameScene.IsCurrent(Get<CameraFrameSnapshot>("captured"),out _),"capture did not edit camera");
                var report=Get<FrameReport>("report");Check(report.canFit&&report.proposedLens>report.currentLens&&report.cases[2].currentFits==false,"actual portrait comparison");
                Write("captured.json",JsonUtility.ToJson(report,true));Delay(2);return;
            }
            if(stage==2){Write("captured-ready.txt","Actual capture click verified.");stage=3;return;}
            if(stage==3&&EditorGUIUtility.systemCopyBuffer!="HPR_CAMERA_PRIVATE_COPY_SENTINEL")
            {
                var j=EditorGUIUtility.systemCopyBuffer;
                Check(j==JsonUtility.ToJson(Get<FrameReport>("report"),true),"actual copy matches complete report");
                Write("copied.json",j);Delay(4);return;
            }
            if(stage==4){Write("copied-ready.txt","Actual clipboard copy verified.");stage=5;return;}
            if(stage==5&&camera.fieldOfView>40)
            {
                var n=CameraFrameScene.Capture(camera,meshes);
                Check(n.Preview(.05,4d/3).cases.All(c=>c.currentFits),"applied lens fits all actual captured cases");
                Check(camera.transform.position==Vector3.zero&&camera.transform.rotation==Quaternion.identity&&Config()==urpState,"pose and URP data unchanged");
                RenderWitness("sample-applied-landscape",640,360);
                RenderWitness("sample-applied-portrait",360,640);
                Write("applied.json",JsonUtility.ToJson(n.Preview(.05,4d/3),true));Delay(6);return;
            }
            if(stage==6){Write("applied-ready.txt","Actual confirmation and native lens edit verified.");stage=7;return;}
            if(stage==7&&IsOriginal())
            {
                Check(!CameraFrameScene.IsCurrent(Get<CameraFrameSnapshot>("captured"),out _),"Undo invalidates captured applied state");
                Write("undo.txt","Actual keyboard Undo restored original captured camera.");
                window.position=new Rect(60,55,660,820);window.Focus();Delay(8);return;
            }
            if(stage==8)
            {
                Check(window.position.width>=650&&window.position.width<=670,"actual narrow window");
                Write("narrow-ready.txt","Narrow window with stale source guard.");stage=9;return;
            }
            if(stage==9&&CameraFrameScene.IsCurrent(Get<CameraFrameSnapshot>("captured"),out _))
            {Check(IsOriginal(),"recapture remained read-only");Delay(10);return;}
            if(stage==10){Write("recaptured-ready.txt","Actual recapture after Undo.");stage=11;return;}
            if(stage==11&&Get<Vector2>("scroll").y>150)
            {Check(IsOriginal(),"scroll read-only");Delay(12);return;}
            if(stage==12){Write("scroll-ready.txt","Actual narrow scrolling.");stage=13;return;}
            if(stage==13&&File.Exists(Path.Combine(output,"finish")))
            {Write("result.txt","HPR_CAMERA_FRAME_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}
        }catch(Exception e){Debug.LogError("HPR_CAMERA_FRAME_GUI_FAIL "+e);EditorApplication.update-=Tick;EditorApplication.Exit(7);}
    }
}
#endif
