#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using HPR.MechanicalPreview;
public static class HprMechanicalPreviewAuthor
{
    const string Root="Assets/HPRLiftpodUnityReview", Model=Root+"/Liftpod.glb", ScenePath=Root+"/LiftpodReview.unity";
    static string Out=>Environment.GetEnvironmentVariable("HPR_GLB_QA_OUT");
    static readonly string[] Names={"Approach rack, lift, transport, deposit and dock","Developer - chassis travel","Developer - vertical lift","Developer - load rack motion","Developer - four drive wheels"};
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
    public static void Build(){
        Check(Application.isBatchMode&&Application.dataPath==Out+"/project/Assets","isolated author project");
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Model);Check(prefab!=null,"native imported model");
        var clips=AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().ToArray();Check(clips.Length==5,"five imported clips");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var control=new GameObject("Mechanical clip controls").AddComponent<HprMechanicalClipPreview>();
        control.modelPrefab=prefab;control.clips=Names.Select(n=>clips.Single(c=>c.name==n)).ToArray();
        control.editorPreview=(GameObject)PrefabUtility.InstantiatePrefab(prefab,control.transform);
        Check(control.editorPreview!=null,"native editor preview instance");
        var cam=new GameObject("Review Camera").AddComponent<Camera>();cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.065f,.09f,.13f);cam.orthographic=true;cam.orthographicSize=3.0f;
        // Put model to the right of the teaching panel. The fixed camera includes the whole rack/dock.
        var target=new Vector3(.35f,.48f,0f);cam.transform.position=target+new Vector3(6f,4.2f,7.8f);cam.transform.rotation=Quaternion.LookRotation(target-cam.transform.position);
        cam.rect=new Rect(.30f,0f,.70f,1f);cam.nearClipPlane=.1f;cam.farClipPlane=50f;cam.tag="MainCamera";
        var key=new GameObject("Key light").AddComponent<Light>();key.type=LightType.Directional;key.intensity=2.2f;key.color=new Color(1f,.96f,.89f);key.transform.rotation=Quaternion.Euler(50f,-35f,0);key.shadows=LightShadows.Soft;
        var fill=new GameObject("Fill light").AddComponent<Light>();fill.type=LightType.Directional;fill.intensity=.7f;fill.color=new Color(.74f,.85f,1f);fill.transform.rotation=Quaternion.Euler(35f,145f,0);
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.43f,.46f,.52f);
        Check(EditorSceneManager.SaveScene(scene,ScenePath),"save original native demonstration scene");AssetDatabase.SaveAssets();
        var archive=Path.Combine(Out,"HPR_Liftpod_Unity_Review_PRIVATE.unitypackage");Check(!File.Exists(archive),"fresh exact export");
        AssetDatabase.ExportPackage(Root,archive,ExportPackageOptions.Recurse);Check(File.Exists(archive)&&new FileInfo(archive).Length>1000,"native private export");
        File.WriteAllText(Path.Combine(Out,"author.txt"),"HPR_LIFTPOD_NATIVE_DEMO_EXPORTED\n");
    }
}
#endif
