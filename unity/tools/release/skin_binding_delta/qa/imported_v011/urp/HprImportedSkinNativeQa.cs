#if UNITY_EDITOR
// Private original FBX and actual prefab-instance workflow. Not vendor code.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HPR.SkinBindingDelta;
using Object=UnityEngine.Object;

public static class HprImportedSkinNativeQa
{
    const string Custom="Assets/HprPrivateGarmentCustom.fbx", Standard="Assets/HprPrivateGarmentStandard.fbx";
    const string ScenePath="Assets/HprPrivateImportedSkin.unity";
    static string Out=>Environment.GetEnvironmentVariable("HPR_SKIN_QA_OUT");
    static SkinBindingWindow window;
    static SkinnedMeshRenderer a,b;
    static Transform[] before,after;
    static int slot,stage;
    static double phase,deadline;
    static string[] immutable;
    static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool v,string why){if(!v)throw new InvalidOperationException(why);}
    static void Scope()
    {
        Check(Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-skin-6374633d-",StringComparison.Ordinal)
            &&Directory.Exists(Out)&&Out.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/wave218-CALTASK_b008b59b296d13e49213/",StringComparison.Ordinal),"private fixture only");
    }
    static void Mark(string v){File.AppendAllText(Path.Combine(Out,"imported-cases.txt"),v+"\n");Debug.Log("HPR_IMPORTED_SKIN "+v);}
    static void Write(string name,string text)
    {using(var f=new FileStream(Path.Combine(Out,name),FileMode.CreateNew))using(var w=new StreamWriter(f))w.WriteLine(text);}
    static bool UrpExpected=>Environment.GetEnvironmentVariable("HPR_SKIN_EXPECT_URP")=="1";
    static void Pipeline()
    {
        var p=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        Check(UrpExpected?(p!=null&&p.GetType().FullName=="UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset"):p==null,
            "actual expected pipeline");
    }
    static string[] Hashes()
    {
        string[] paths={Custom,Custom+".meta",Standard,Standard+".meta",ScenePath,ScenePath+".meta","Packages/manifest.json","ProjectSettings/QualitySettings.asset","ProjectSettings/GraphicsSettings.asset"};
        return paths.Where(File.Exists).Select(p=>{
            using(var f=File.OpenRead(p))using(var h=SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant()+"  "+p;
        }).ToArray();
    }
    static void SameFiles(string why){Check(immutable.SequenceEqual(Hashes()),why);}
    static void Configure(string path,bool custom)
    {
        var i=AssetImporter.GetAtPath(path) as ModelImporter;Check(i!=null,"native FBX importer");
        i.animationType=ModelImporterAnimationType.Generic;i.importAnimation=false;i.optimizeGameObjects=false;
        i.isReadable=false;i.skinWeights=custom?ModelImporterSkinWeights.Custom:ModelImporterSkinWeights.Standard;
        if(custom){i.maxBonesPerVertex=8;i.minBoneWeight=.0001f;}
        i.SaveAndReimport();
        i=AssetImporter.GetAtPath(path) as ModelImporter;
        Check(i!=null&&!i.isReadable&&i.skinWeights==(custom?ModelImporterSkinWeights.Custom:ModelImporterSkinWeights.Standard),"native importer settings");
    }
    static SkinnedMeshRenderer Instantiate(string path,string name,Vector3 position)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);Check(prefab!=null,"actual model asset");
        var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name=name;go.transform.position=position;
        var rs=go.GetComponentsInChildren<SkinnedMeshRenderer>(true);Check(rs.Length==1,"one actual imported renderer");
        var r=rs[0];Check(r.sharedMesh!=null&&!r.sharedMesh.isReadable&&r.bones.Length>=5,"non-readable native skinned mesh and bone refs");
        return r;
    }
    static SkinnedMeshRenderer Find(string name)
    {
        var go=GameObject.Find(name);Check(go!=null,"saved instance "+name);
        var rs=go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        Check(rs.Length==1&&PrefabUtility.IsPartOfPrefabInstance(rs[0]),"actual saved model instance");
        return rs[0];
    }
    static Capture Read(SkinnedMeshRenderer r)
    {var c=SkinBindingProbe.Read(r);Check(c.complete&&c.applicable,"complete actual weight capture: "+c.reason);return c;}
    static void CompareQuality(Capture x,Capture y,bool changed)
    {
        var d=SkinBindingProbe.Compare(x,y);
        Check(d.comparable&&d.rows.Count==5,"same exact stored native mesh data");
        Check(d.qualityState==(changed?"Rendering-quality settings changed":"Same observed rendering-quality settings"),"actual independent quality comparison: "+d.qualityState);
    }
    public static void Prepare()
    {
        try {
            Scope();Pipeline();Check(Application.isBatchMode,"private batch");
            Check(!File.Exists(Path.Combine(Out,"imported-cases.txt")),"fresh result");
            Configure(Custom,true);Configure(Standard,false);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            a=Instantiate(Custom,"QA garment A",Vector3.zero);
            b=Instantiate(Custom,"QA garment B",Vector3.right*2);
            var standard=Instantiate(Standard,"QA garment standard",Vector3.left*2);
            var x=Read(a);var y=Read(standard);
            Check(a.sharedMesh==b.sharedMesh&&a.bones.Zip(b.bones,(u,v)=>u!=null&&v!=null&&u!=v).All(z=>z),"same native mesh, distinct live skeleton instances");
            Check(x.maxStoredInfluences==5&&y.maxStoredInfluences==4&&!x.meshReadable&&!y.meshReadable,"actual stored import maxima, Read/Write disabled");
            Check(x.importer.StartsWith("Custom (max 8")&&x.importer.EndsWith("Read/Write off")&&y.importer=="Standard; Read/Write off","actual importer settings displayed");
            Check(x.used.Count==5&&y.used.Count==5&&x.weights>y.weights,"actual discarded influence count in controlled identical FBX import");
            Check(!SkinBindingProbe.Compare(x,y).comparable,"different native mesh data never falsely equivalent");
            Mark("identical original FBX bytes: custom max "+x.maxStoredInfluences+" stored weights "+x.weights+"; standard max "+y.maxStoredInfluences+" stored weights "+y.weights+"; both non-readable");
            Mark("actual separate model import settings observed without reimport by vendor");
            a.quality=SkinQuality.Bone1;PrefabUtility.RecordPrefabInstancePropertyModifications(a);
            var one=Read(a);a.quality=SkinQuality.Bone4;var four=Read(a);
            CompareQuality(one,four,true);
            Check(one.rendererQuality=="Bone1"&&four.rendererQuality=="Bone4"&&one.weights==four.weights&&SkinBindingProbe.Compare(one,four).rows.All(z=>z.state=="Same live reference"),"quality changed with identical stored slots");
            Mark("actual renderer Bone1 to Bone4: stored references unchanged, quality change reported");
            a.quality=SkinQuality.Auto;
            var old=QualitySettings.skinWeights;
            try {
                QualitySettings.skinWeights=SkinWeights.OneBone;var q1=Read(a);
                QualitySettings.skinWeights=SkinWeights.FourBones;var q4=Read(a);
                CompareQuality(q1,q4,true);
                Check(q1.projectQuality!=q4.projectQuality&&q1.rendererQuality==q4.rendererQuality&&q1.weights==q4.weights,"actual project quality independently reported");
                Mark("actual project skin-weight quality change, stored assignments unchanged");
            }finally{QualitySettings.skinWeights=old;}
            a.quality=SkinQuality.Bone1;PrefabUtility.RecordPrefabInstancePropertyModifications(a);
            Check(EditorSceneManager.SaveScene(scene,ScenePath),"saved private native prefab workflow");
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            a=Find("QA garment A");b=Find("QA garment B");
            Check(a.quality==SkinQuality.Bone1&&a.sharedMesh==b.sharedMesh,"actual saved quality override and shared native mesh reopened");
            x=Read(a);CompareQuality(x,Read(a),false);
            var chosen=x.used.First(z=>z.State=="Assigned").index;
            var initial=a.bones;var swap=(Transform[])initial.Clone();swap[chosen]=b.bones[chosen];
            Check(swap[chosen]!=initial[chosen],"distinct live bone reference");
            a.bones=swap;var change=Read(a);var delta=SkinBindingProbe.Compare(x,change);
            Check(delta.comparable&&delta.rows.Count(z=>z.state=="Different live reference")==1&&delta.rows.Single(z=>z.before.index==chosen).state=="Different live reference","actual controlled reassignment of imported weighted slot");
            a.bones=initial;
            Check(SkinBindingProbe.Compare(x,Read(a)).rows.All(z=>z.state=="Same live reference"),"restored imported references");
            // Restore and save all private fixture changes before the GUI check.
            Check(EditorSceneManager.SaveScene(a.gameObject.scene),"restore private fixture");
            AssetDatabase.SaveAssets();Mark("actual saved prefab instances and controlled weighted-reference reassignment");
            Mark("HPR_IMPORTED_SKIN_PREPARE_PASS");
            Write("PREPARED.txt",Application.unityVersion);
        }catch(Exception e){Fail(e);}
    }
    static Capture Captured(string name)=>(Capture)typeof(SkinBindingWindow).GetField(name,Flags).GetValue(window);
    static void Call(string name)=>typeof(SkinBindingWindow).GetMethod(name,Flags).Invoke(window,null);
    public static void Start()
    {
        try {
            Scope();Pipeline();Check(!Application.isBatchMode&&File.Exists(Path.Combine(Out,"PREPARED.txt")),"prepared actual graphical fixture");
            EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            a=Find("QA garment A");b=Find("QA garment B");
            var c=Read(a);Check(a.quality==SkinQuality.Bone1&&c.maxStoredInfluences==5&&!a.gameObject.scene.isDirty,"saved original imported fixture");
            before=a.bones;after=(Transform[])before.Clone();slot=c.used.First(z=>z.State=="Assigned").index;
            after[slot]=b.bones[slot];Check(after[slot]!=before[slot],"distinct target live reference");
            window=SkinBindingWindow.Open();window.position=new Rect(40,40,1040,850);window.Focus();
            stage=0;phase=EditorApplication.timeSinceStartup;deadline=phase+150;
            EditorApplication.update+=Tick;
        }catch(Exception e){Fail(e);}
    }
    static void Tick()
    {
        try {
            Pipeline();Check(window!=null&&EditorApplication.timeSinceStartup<deadline,"native GUI timeout stage "+stage);
            if(stage==0&&EditorApplication.timeSinceStartup-phase>6&&!EditorApplication.isUpdating&&!EditorApplication.isCompiling)
            {
                typeof(SkinBindingWindow).GetField("target",Flags).SetValue(window,a);
                Check(Captured("baseline")==null,"fresh graphical window");
                window.Repaint();phase=EditorApplication.timeSinceStartup;stage=1;
            }
            else if(stage==1&&EditorApplication.timeSinceStartup-phase>2&&!EditorApplication.isUpdating)
            {
                immutable=Hashes();Write("click-before.sha256",string.Join("\n",immutable));
                Write("READY.txt",Application.unityVersion);stage=2;
            }
            else if(stage==2&&Captured("baseline")!=null)
            {
                var x=Captured("baseline");Check(x.complete&&x.maxStoredInfluences==5&&x.rendererQuality=="Bone1"&&!x.meshReadable,"actual first GUI imported capture");
                Check(x.used.All(z=>z.State=="Assigned")&&a.bones.SequenceEqual(before),"no product mutation");
                SameFiles("baseline capture modified immutable saved fixture");
                Mark("actual imported baseline GUI click: custom five stored weights, Bone1");
                // Intentional simulated developer edit, not product effect.
                a.bones=after;a.quality=SkinQuality.Bone4;
                Write("BASELINE_PASS.txt","Actual imported baseline");stage=3;
            }
            else if(stage==3&&Captured("current")!=null)
            {
                var x=Captured("baseline");var y=Captured("current");CompareQuality(x,y,true);
                var d=SkinBindingProbe.Compare(x,y);
                Check(y.rendererQuality=="Bone4"&&y.maxStoredInfluences==5&&d.rows.Count(z=>z.state=="Different live reference")==1&&d.rows.Single(z=>z.before.index==slot).state=="Different live reference","actual comparison GUI quality and weighted reference change");
                Check(a.bones.SequenceEqual(after)&&a.quality==SkinQuality.Bone4,"actual post-edit state unchanged by product");
                SameFiles("comparison modified saved scene/importer/settings");
                Call("Copy");string clip=EditorGUIUtility.systemCopyBuffer;
                Check(clip.Contains("Rendering-quality settings changed")&&clip.Contains("Bone1")&&clip.Contains("Bone4")&&clip.Contains("vertices with stored weights")&&clip.Contains("Custom (max 8")&&!clip.Contains("affected vertices"),"buyer clipboard includes exact quality and stored-weight distinction");
                Write("clipboard-observations.txt",clip);
                Mark("actual imported comparison GUI click: one different weighted bone and quality change; private direct clipboard action verified");
                window.Repaint();Write("COMPARE_PASS.txt","Imported bone and quality change");stage=4;
            }
            else if(stage==4&&File.Exists(Path.Combine(Out,"FINISH.go")))
            {
                SameFiles("final click-boundary saved scope changed");
                Write("click-after.sha256",string.Join("\n",Hashes()));
                a.bones=before;a.quality=SkinQuality.Bone1;
                // Do not save an intentional transient comparison mutation.
                EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
                a=Find("QA garment A");Check(a.quality==SkinQuality.Bone1&&Read(a).maxStoredInfluences==5,"reopened original scene retained");
                SameFiles("original saved fixture changed");
                Mark("actual pipeline "+(UrpExpected?"URP":"Built-in"));
                Mark("HPR_IMPORTED_SKIN_NATIVE_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);
            }
        }catch(Exception e){Fail(e);}
    }
    static void Fail(Exception e)
    {
        EditorApplication.update-=Tick;Debug.LogError("HPR_IMPORTED_SKIN_FAIL "+e);
        if(Directory.Exists(Out))File.WriteAllText(Path.Combine(Out,"FAIL.txt"),e.ToString());
        EditorApplication.Exit(9);
    }
}
#endif
