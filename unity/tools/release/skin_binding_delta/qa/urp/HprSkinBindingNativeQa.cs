#if UNITY_EDITOR
// Original private fixture, excluded from all vendor packages.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HPR.SkinBindingDelta;
using Object=UnityEngine.Object;

public static class HprSkinBindingNativeQa
{
    const string Root="Assets/HPRSkinBindingDelta";
    static string Out=>Environment.GetEnvironmentVariable("HPR_SKIN_QA_OUT");
    static SkinnedMeshRenderer renderer;
    static Transform skeleton;
    static Transform[] bones;
    static Mesh mesh;
    static SkinBindingWindow window;
    static int stage;
    static double phase,deadline;
    static readonly byte[] Counts={5,1,1,1};
    static readonly BoneWeight1[] Weights={
        W(0,.4f),W(1,.2f),W(2,.15f),W(3,.15f),W(4,.1f),W(0,1),W(1,1),W(4,1)};
    static BoneWeight1 W(int i,float v)=>new BoneWeight1{boneIndex=i,weight=v};
    static void Check(bool v,string why){if(!v)throw new InvalidOperationException(why);}
    static void Scope()
    {
        Check(Application.dataPath=="/data/tmp/hpr-private-native-candidate-lightmap-beee77b8-urp/buyer/Assets"
            &&Directory.Exists(Out)&&Out.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/wave216-CALTASK_beee77b87c1da878ec75/",StringComparison.Ordinal),"private fixture only");
    }
    static void Active()=>Check(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset,"actual active URP");
    static void Mark(string v){File.AppendAllText(Path.Combine(Out,"skin-cases.txt"),v+"\n");Debug.Log("HPR_SKIN_QA "+v);}
    static void Write(string name,string text)
    {using(var f=new FileStream(Path.Combine(Out,name),FileMode.CreateNew))using(var w=new StreamWriter(f))w.WriteLine(text);}
    public static void Export()
    {
        Scope();string p=Path.Combine(Out,"HPR_Skin_Binding_Delta_PRIVATE.unitypackage");
        Check(!File.Exists(p),"create-only export");
        AssetDatabase.ExportPackage(Root,p,ExportPackageOptions.Recurse);
        Check(new FileInfo(p).Length>1000,"native package");
        Debug.Log("HPR_SKIN_AUTHOR_PASS");
    }
    static void SetWeights(Mesh m,BoneWeight1[] weights)
    {
        using(var c=new NativeArray<byte>(Counts,Allocator.Temp))
        using(var w=new NativeArray<BoneWeight1>(weights,Allocator.Temp))m.SetBoneWeights(c,w);
    }
    static Capture Take()
    {
        var c=SkinBindingProbe.Read(renderer);
        Check(c.complete&&c.applicable,"actual native data available: "+c.reason);
        return c;
    }
    static void SetBones(params Transform[] selected)
    {
        renderer.sharedMesh=mesh;renderer.bones=selected;renderer.rootBone=skeleton;
        Check(renderer.sharedMesh==mesh&&renderer.bones.SequenceEqual(selected),"actual assigned bone array");
    }
    static Transform[] Swapped()
    {var a=(Transform[])bones.Clone();a[0]=bones[1];a[1]=bones[0];return a;}
    static void CheckDelta(Capture a,Capture b,int changes)
    {
        var d=SkinBindingProbe.Compare(a,b);
        Check(d.comparable&&d.rows.Count==5,"same mesh and five exact weighted slots");
        Check(d.rows.Count(x=>x.state=="Different live reference")==changes,"expected live reference changes "+changes);
    }
    static void Prepare()
    {
        Scope();Active();Check(!File.Exists(Path.Combine(Out,"skin-cases.txt")),"fresh fixture");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var rig=new GameObject("QA skeleton");skeleton=rig.transform;
        var child=new GameObject("QA equipment");child.transform.SetParent(skeleton,false);
        renderer=child.AddComponent<SkinnedMeshRenderer>();renderer.enabled=false;
        bones=new Transform[6];
        for(int i=0;i<6;i++)
        {
            // Duplicate names on purpose: labels cannot be used as identities.
            var g=new GameObject(i<2?"Joint":"Joint "+i);
            g.transform.SetParent(skeleton,false);g.transform.localPosition=new Vector3(i*.1f,0,0);
            bones[i]=g.transform;
        }
        mesh=new Mesh{name="Private weighted quad"};
        mesh.vertices=new[]{Vector3.zero,Vector3.right,Vector3.up,Vector3.right+Vector3.up};
        mesh.triangles=new[]{0,2,1,1,2,3};
        mesh.bindposes=bones.Select(b=>b.worldToLocalMatrix*child.transform.localToWorldMatrix).ToArray();
        SetWeights(mesh,Weights);mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,"Assets/HprPrivateWeightedQuad.asset");
        SetBones(bones);
        Check(EditorSceneManager.SaveScene(scene,"Assets/HprPrivateSkinQa.unity"),"saved private fixture");
        AssetDatabase.SaveAssets();
        var original=Take();
        Check(original.vertices==4&&original.weights==8&&original.poseCount==6&&original.boneCount==6&&original.used.Count==5,"native stream includes fifth influence");
        Check(original.used.Single(x=>x.index==0).vertices==2&&original.used.Single(x=>x.index==4).vertices==2,"per-slot affected vertex counts");
        Check(original.used.All(x=>x.State=="Assigned")&&original.invalidInfluences==0,"all actual weighted slots assigned");
        Check(!scene.isDirty&&renderer.bones.SequenceEqual(bones),"read-only probe preserves saved scene");
        CheckDelta(original,Take(),0);Mark("actual five-influence vertex; eight influences total; five used slots; unchanged saved source");
        var unused=(Transform[])bones.Clone();unused[5]=null;SetBones(unused);
        var u=Take();Check(u.used.Count==5&&u.used.All(x=>x.State=="Assigned"),"unused null not false failure");
        CheckDelta(original,u,0);Mark("unused null slot correctly ignored");
        SetBones(Swapped());var swapped=Take();CheckDelta(original,swapped,2);
        Check(original.used[0].label!=swapped.used[0].label,"same-name siblings distinguished in labels");
        Mark("two same-name actual transform references changed");
        var missing=(Transform[])bones.Clone();missing[4]=null;SetBones(missing);
        var m=Take();Check(m.used.Single(x=>x.index==4).State=="Missing weighted bone","weighted missing slot observed");
        Check(SkinBindingProbe.Compare(original,m).rows.Single(x=>x.before.index==4).state=="Binding requires review","missing slot not clear");
        Mark("weighted null slot identified, two affected vertices");
        SetBones(bones.Take(3).ToArray());var shortArray=Take();
        Check(shortArray.used.Single(x=>x.index==4).State=="Missing weighted bone","short actual bone array");
        Mark("short bone array cannot hide weighted references");
        SetBones(bones);renderer.rootBone=null;
        Check(SkinBindingProbe.Compare(original,Take()).rootState=="Assignment changed","root separately observed");
        Mark("root assignment changed independently");
        SetBones(bones);
        var poses=mesh.bindposes;var changed=(Matrix4x4[])poses.Clone();changed[4]=Matrix4x4.Translate(new Vector3(3,0,0));
        mesh.bindposes=changed;Check(!SkinBindingProbe.Compare(original,Take()).comparable,"changed actual bind pose not comparable");
        mesh.bindposes=poses;CheckDelta(original,Take(),0);Mark("changed bind pose rejected, restored exact data comparable");
        var weights=(BoneWeight1[])Weights.Clone();weights[5]=W(2,1);
        SetWeights(mesh,weights);Check(!SkinBindingProbe.Compare(original,Take()).comparable,"changed actual weight stream not comparable");
        SetWeights(mesh,Weights);CheckDelta(original,Take(),0);Mark("changed weight stream rejected");
        var other=Object.Instantiate(mesh);renderer.sharedMesh=other;renderer.bones=bones;
        Check(!SkinBindingProbe.Compare(original,Take()).comparable,"separate live mesh never assumed same");
        SetBones(bones);Object.DestroyImmediate(other);Mark("separate same-data mesh not comparable");
        var temp=new GameObject("Joint temporary");temp.transform.SetParent(skeleton,false);
        var tempBones=(Transform[])bones.Clone();tempBones[0]=temp.transform;SetBones(tempBones);
        var beforeDestroy=Take();Object.DestroyImmediate(temp);SetBones(bones);
        Check(SkinBindingProbe.Compare(beforeDestroy,Take()).rows.Single(x=>x.before.index==0).state=="Reference no longer live","destroyed original reference explicit");
        Mark("destroyed captured reference not falsely unchanged");
        renderer.sharedMesh=null;
        Check(!SkinBindingProbe.Read(renderer).complete,"missing mesh not verified");
        var noWeights=new Mesh{name="Private no skin weights"};noWeights.vertices=new[]{Vector3.zero,Vector3.right,Vector3.up};
        renderer.sharedMesh=noWeights;var empty=SkinBindingProbe.Read(renderer);
        Check(!empty.complete&&!empty.applicable,"no weighted data not clean");SetBones(bones);Object.DestroyImmediate(noWeights);
        Mark("missing and unweighted mesh not certified");
        // Current fixture source now returns to the original valid assignments.
        Check(EditorSceneManager.SaveScene(scene),"save exact restored fixture");AssetDatabase.SaveAssets();
        CheckDelta(original,Take(),0);
        window=SkinBindingWindow.Open();window.position=new Rect(40,40,1040,850);window.Focus();
        stage=0;phase=EditorApplication.timeSinceStartup;deadline=phase+110;
        EditorApplication.update+=Tick;
    }
    static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static Capture Captured(string name)=>(Capture)typeof(SkinBindingWindow).GetField(name,Flags).GetValue(window);
    static void Tick()
    {
        try {
            Active();Check(window!=null&&EditorApplication.timeSinceStartup<deadline,"native GUI timeout stage "+stage);
            if(stage==0&&EditorApplication.timeSinceStartup-phase>4)
            {
                typeof(SkinBindingWindow).GetField("target",Flags).SetValue(window,renderer);
                Check(Captured("baseline")==null,"fresh window");
                window.Repaint();phase=EditorApplication.timeSinceStartup;stage=1;
            }
            else if(stage==1&&EditorApplication.timeSinceStartup-phase>1)
            {Write("READY.txt",Application.unityVersion);stage=2;}
            else if(stage==2&&Captured("baseline")!=null)
            {
                var a=Captured("baseline");Check(a.complete&&a.used.Count==5,"actual GUI baseline with five slots");
                CheckDelta(a,Take(),0);
                Mark("actual baseline GUI click");SetBones(Swapped());
                Write("BASELINE_PASS.txt","Actual GUI baseline");stage=3;
            }
            else if(stage==3&&Captured("current")!=null)
            {
                CheckDelta(Captured("baseline"),Captured("current"),2);
                Mark("actual comparison GUI click — two same-name live bone slots changed");
                window.Repaint();Write("COMPARE_PASS.txt","Two changed weighted slots");stage=4;
            }
            else if(stage==4&&File.Exists(Path.Combine(Out,"FINISH.go")))
            {
                SetBones(bones);Check(EditorSceneManager.SaveScene(renderer.gameObject.scene),"restore private fixture");
                AssetDatabase.SaveAssets();
                Mark("active native pipeline "+GraphicsSettings.currentRenderPipeline.GetType().FullName);Mark("HPR_SKIN_NATIVE_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);
            }
        }catch(Exception e){Fail(e);}
    }
    public static void Start()
    {
        try{Check(!Application.isBatchMode,"actual graphical editor");Prepare();}
        catch(Exception e){Fail(e);}
    }
    static void Fail(Exception e)
    {
        EditorApplication.update-=Tick;Debug.LogError("HPR_SKIN_NATIVE_FAIL "+e);
        if(Directory.Exists(Out))File.WriteAllText(Path.Combine(Out,"FAIL.txt"),e.ToString());
        EditorApplication.Exit(9);
    }
}
#endif
