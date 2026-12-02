// Private real physics test. The buyer tool never simulates or writes a scene.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using HPR.ColliderPairLab;
public static class HprColliderPairNativeQa
{
    const string Root="Assets/HPRColliderPairLab";
    const string Fixture="Assets/HprPrivateColliderPairQA.unity";
    const int LA=8,LB=9,Irrelevant=10;
    static string Out=>Environment.GetEnvironmentVariable("HPR_COLLIDER_PAIR_QA_OUT");
    static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException("HPR_COLLIDER_PAIR_QA: "+why);}
    static void Scope()
    {
        Check(Application.isBatchMode&&Directory.Exists(Out)&&
            Path.GetFullPath(Out).StartsWith("/data/var/marketplace-account-setup/unity-producer-current/",StringComparison.Ordinal)
            &&Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-collider-pair-",StringComparison.Ordinal),
            "private fresh author or buyer only");
    }
    public static void Export()
    {
        Scope();string archive=Path.Combine(Out,"HPR_Collider_Pair_Lab_PRIVATE.unitypackage");
        Check(AssetDatabase.IsValidFolder(Root)&&!File.Exists(archive),"fresh archive");
        AssetDatabase.ExportPackage(Root,archive,ExportPackageOptions.Recurse);
        Check(new FileInfo(archive).Length>1000,"genuine export");
        Debug.Log("HPR_COLLIDER_PAIR_AUTHOR_PASS");
    }
    static void Masks(Collider c,PairOverride choice,int other,int priority,bool irrelevant)
    {
        int mask=1<<other,extra=irrelevant||choice==PairOverride.Unrelated?1<<Irrelevant:0;
        // Exercise unrelated include on one side and unrelated exclude on the other.
        c.includeLayers=(other==LB?extra:0)|((choice==PairOverride.Include||choice==PairOverride.Both)?mask:0);
        c.excludeLayers=(other==LA?extra:0)|((choice==PairOverride.Exclude||choice==PairOverride.Both)?mask:0);
        c.layerOverridePriority=priority;
    }
    static GameObject Make(Scene s,string name,int layer,Vector3 position)
    {
        var g=new GameObject(name);SceneManager.MoveGameObjectToScene(g,s);g.layer=layer;g.transform.position=position;return g;
    }
    [Serializable] public sealed class Case
    {
        public string id;
        public bool matrix,predicted,physicalContact,irrelevantA,irrelevantB;
        public string a,b,reason;
        public int ap,bp;
        public float finalX;
    }
    [Serializable] public sealed class Evidence {public string unity;public List<Case> cases=new List<Case>();}
    static Case Simulate(Scene scene,bool matrix,PairOverride a,PairOverride b,int ap,int bp,bool ia,bool ib)
    {
        GameObject ga=null,gb=null;
        try
        {
            Physics.IgnoreLayerCollision(LA,LB,!matrix);
            ga=Make(scene,"Moving body",LA,new Vector3(-2,0,0));
            gb=Make(scene,"Wall",LB,Vector3.zero);
            var ca=ga.AddComponent<BoxCollider>();ca.size=Vector3.one*0.5f;
            var cb=gb.AddComponent<BoxCollider>();cb.size=new Vector3(0.5f,5,5);
            var rb=ga.AddComponent<Rigidbody>();rb.useGravity=false;rb.constraints=RigidbodyConstraints.FreezeRotation;
            Masks(ca,a,LB,ap,ia);Masks(cb,b,LA,bp,ib);
            Physics.SyncTransforms();
            var before=PairReader.Read(ca,cb);
            Check(before.known&&before.matrixAllows==matrix,"real pair observation");
            var expectedA=a==PairOverride.Inherit&&ia?PairOverride.Unrelated:a;
            var expectedB=b==PairOverride.Inherit&&ib?PairOverride.Unrelated:b;
            Check(before.a.choice==expectedA&&before.b.choice==expectedB&&before.a.priority==ap&&before.b.priority==bp,"typed actual settings read");
            Check(ga.transform.position.x==-2f&&gb.transform.position==Vector3.zero,"read does not move objects");
            rb.AddForce(Vector3.right*5f,ForceMode.VelocityChange);
            var physics=scene.GetPhysicsScene();
            for(int i=0;i<60;i++)physics.Simulate(0.02f);
            float x=rb.position.x;
            Check(!float.IsNaN(x)&&!float.IsInfinity(x)&&(x<-.2f||x>1f),"clear native wall stop or pass");
            bool contact=x<-.2f;
            return new Case{id=matrix+":"+a+":"+b+":"+ap+":"+bp+":"+ia+":"+ib,
              matrix=matrix,a=a.ToString(),b=b.ToString(),ap=ap,bp=bp,irrelevantA=ia,irrelevantB=ib,
              predicted=before.decision.allows,physicalContact=contact,finalX=x,reason=before.decision.reason.ToString()};
        }
        finally{if(ga!=null)UnityEngine.Object.DestroyImmediate(ga);if(gb!=null)UnityEngine.Object.DestroyImmediate(gb);}
    }
    public static void Verify()
    {
        Scope();
        var ev=new Evidence{unity=Application.unityVersion};
        bool prior=Physics.GetIgnoreLayerCollision(LA,LB);
        var priorSimulation=Physics.simulationMode;
        // CreateScene with LocalPhysicsMode is Play Mode only in the actual
        // installed editor. This is a fresh independent buyer, never a user's
        // scene. Use an empty default scene in that disposable project.
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Check(scene.IsValid()&&scene.rootCount==0&&scene.GetPhysicsScene().Equals(Physics.defaultPhysicsScene),"empty private default physics scene");
        try
        {
            Physics.simulationMode=SimulationMode.Script;
            // Full small matrix: real wall response for each pair-specific rule
            // and representative conflict priorities. Unrelated-layer cases
            // distinguish a global override from an override on this pair.
            foreach(bool m in new[]{false,true})
            foreach(PairOverride a in Enum.GetValues(typeof(PairOverride)))
            foreach(PairOverride b in Enum.GetValues(typeof(PairOverride)))
            foreach(int p in new[]{-1,0,1})
                ev.cases.Add(Simulate(scene,m,a,b,p,0,false,false));
            foreach(bool m in new[]{false,true})
            foreach(var pair in new[]{new[]{PairOverride.Inherit,PairOverride.Include},new[]{PairOverride.Inherit,PairOverride.Exclude},new[]{PairOverride.Include,PairOverride.Inherit},new[]{PairOverride.Exclude,PairOverride.Inherit}})
            foreach(int p in new[]{-1,0,1})
                ev.cases.Add(Simulate(scene,m,pair[0],pair[1],p,0,true,true));
            var a1=Make(scene,"Probe A",LA,new Vector3(-2,0,0));
            var b1=Make(scene,"Probe B",LB,Vector3.zero);
            var c1=a1.AddComponent<BoxCollider>();var c2=b1.AddComponent<BoxCollider>();
            var body=a1.AddComponent<Rigidbody>();body.useGravity=false;
            body.includeLayers=1<<LB;
            Check(!PairReader.Read(c1,c2).known,"mixed body mask fails closed");
            body.includeLayers=0;c2.enabled=false;
            Check(PairReader.Read(c1,c2).otherConditions.Contains("disabled"),"disabled condition");
            c2.enabled=true;c2.isTrigger=true;
            Check(PairReader.Read(c1,c2).otherConditions.Contains("trigger"),"trigger condition");
            c2.isTrigger=false;Physics.IgnoreCollision(c1,c2,true);
            Check(PairReader.Read(c1,c2).otherConditions.Contains("explicitly ignored"),"specific ignored pair observed");
            Check(!PairReader.Read(c1,c1).known&&!PairReader.Read(null,c2).known,"invalid pair unknown");
            var child=new GameObject("Compound child");SceneManager.MoveGameObjectToScene(child,scene);child.transform.SetParent(a1.transform);
            var c3=child.AddComponent<BoxCollider>();
            Check(PairReader.Read(c1,c3).otherConditions.Contains("same Rigidbody"),"same body condition");
        }
        finally
        {
            foreach(var root in scene.GetRootGameObjects())UnityEngine.Object.DestroyImmediate(root);
            Physics.IgnoreLayerCollision(LA,LB,prior);
            Physics.simulationMode=priorSimulation;
        }
        string outFile=Path.Combine(Out,"physics-cases.json");
        using(var f=new FileStream(outFile,FileMode.CreateNew,FileAccess.Write))
        using(var w=new StreamWriter(f))w.WriteLine(JsonUtility.ToJson(ev,true));
        var differences=ev.cases.Where(c=>c.predicted!=c.physicalContact).Select(c=>c.id).ToArray();
        Check(differences.Length==0,"actual native disagreement: "+string.Join(";",differences));
        Check(ev.cases.Any(x=>x.physicalContact)&&ev.cases.Any(x=>!x.physicalContact),"positive and negative controls");
        // Prepare a saved scene for the independent GUI witness, not buyer content.
        var fixture=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var fa=new GameObject("Moving collider A");fa.layer=LA;var fca=fa.AddComponent<BoxCollider>();
        var fr=fa.AddComponent<Rigidbody>();fr.useGravity=false;
        var fb=new GameObject("Wall collider B");fb.layer=LB;fb.transform.position=Vector3.right;var fcb=fb.AddComponent<BoxCollider>();
        Masks(fca,PairOverride.Include,LB,5,false);Masks(fcb,PairOverride.Exclude,LA,5,false);
        Check(!PairReader.Read(fca,fcb).decision.allows,"GUI fixture tie excludes");
        Check(EditorSceneManager.SaveScene(fixture,Fixture),"save private GUI fixture");
        Debug.Log("HPR_COLLIDER_PAIR_NATIVE_PASS cases="+ev.cases.Count);
    }
}
#endif
