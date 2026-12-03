#if UNITY_EDITOR
// Native fixtures only, never included in the private buyer export.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using HPR.NavMeshRouteCompare;
public static class HprNavMeshRouteNativeQa
{
    const string Root="Assets/HPRNavMeshRouteCompare";
    const string ScenePath="Assets/HprPrivateRouteQa.unity";
    static string Out=>Environment.GetEnvironmentVariable("HPR_NAVMESH_QA_OUT");
    static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException("HPR_NAVMESH_QA: "+why);}
    static void Scope()
    {
        Check(Application.isBatchMode&&Directory.Exists(Out)&&
            Path.GetFullPath(Out).StartsWith("/data/var/marketplace-account-setup/unity-producer-current/",StringComparison.Ordinal)
            &&Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-navmesh-route-",StringComparison.Ordinal),
            "fresh private project only");
    }
    public static void Export()
    {
        Scope();string archive=Path.Combine(Out,"HPR_NavMesh_Route_Compare_PRIVATE.unitypackage");
        Check(AssetDatabase.IsValidFolder(Root)&&!File.Exists(archive),"fresh archive");
        AssetDatabase.ExportPackage(Root,archive,ExportPackageOptions.Recurse);
        Check(new FileInfo(archive).Length>1000,"genuine export");
        Debug.Log("HPR_NAVMESH_AUTHOR_PASS");
    }
    public static NavMeshBuildSource Floor(float x,float z,float width,float depth,int area=0)
    {
        return new NavMeshBuildSource{
            shape=NavMeshBuildSourceShape.Box,transform=Matrix4x4.TRS(new Vector3(x,-.1f,z),Quaternion.identity,Vector3.one),
            size=new Vector3(width,.2f,depth),area=area};
    }
    public static NavMeshBuildSource Modifier(float x,float z,float width,float depth,int area)
    {
        return new NavMeshBuildSource{
            shape=NavMeshBuildSourceShape.ModifierBox,transform=Matrix4x4.TRS(new Vector3(x,0,z),Quaternion.identity,Vector3.one),
            size=new Vector3(width,2,depth),area=area};
    }
    public static NavMeshData Build(NavMeshBuildSettings settings,List<NavMeshBuildSource> sources)
    {
        settings.agentRadius=.2f;settings.agentHeight=1.5f;settings.agentClimb=.3f;settings.agentSlope=45;
        var data=NavMeshBuilder.BuildNavMeshData(settings,sources,new Bounds(Vector3.zero,new Vector3(30,8,24)),Vector3.zero,Quaternion.identity);
        Check(data!=null,"real baked fixture");return data;
    }
    [Serializable] public sealed class Case
    {
        public string id,state;
        public float startSnap,targetSnap;
        public double length;
        public int corners;
        public bool startFound,targetFound;
    }
    [Serializable] public sealed class Evidence {public string unity;public List<Case> cases=new List<Case>();}
    static void Record(Evidence ev,string name,RouteResult r,RouteState expected)
    {
        ev.cases.Add(new Case{id=name,state=r.state.ToString(),startFound=r.startFound,targetFound=r.targetFound,
            startSnap=r.startFound?r.StartSnap:-1,targetSnap=r.targetFound?r.TargetSnap:-1,length=r.length,corners=r.corners.Length});
        Check(r.state==expected,name+" expected "+expected+" got "+r.state+" "+r.detail);
        if(r.HasPath)Check(r.corners.Length>0&&r.length>=0,"route evidence "+name);
    }
    public static void Verify()
    {
        Scope();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Check(scene.rootCount==0&&NavMesh.GetSettingsCount()>0,"empty fixture");
        var typeA=NavMesh.GetSettingsByIndex(0);
        var typeB=NavMesh.CreateSettings();
        Check(typeA.agentTypeID!=typeB.agentTypeID,"distinct typed filters");
        NavMeshData a=null,b=null;NavMeshDataInstance ai=default,bi=default;
        var ev=new Evidence{unity=Application.unityVersion};
        var costs=RouteQuery.ReadGlobalCosts();var before=(float[])costs.Clone();
        var from=new Vector3(-5,0,0);var to=new Vector3(5,0,0);
        try
        {
            // A continuous floor with an expensive strip and bypass on both sides.
            // B overlapping start/end islands, with no central connection.
            a=Build(typeA,new List<NavMeshBuildSource>{Floor(0,0,20,12),Modifier(0,0,3,7,2)});
            b=Build(typeB,new List<NavMeshBuildSource>{Floor(-5,0,6,6),Floor(5,0,6,6)});
            bi=NavMesh.AddNavMeshData(b);ai=NavMesh.AddNavMeshData(a);
            Check(ai.valid&&bi.valid,"registered actual different type geometry");
            var all=NavMesh.AllAreas;
            var cheap=RouteQuery.ChangeCost(costs,2,1);
            var expensive=RouteQuery.ChangeCost(costs,2,100);
            var direct=RouteQuery.Measure(from,to,typeA.agentTypeID,all,cheap,.4f);
            Record(ev,"typed_A_continuous",direct,RouteState.Complete);
            Record(ev,"typed_B_disconnected",RouteQuery.Measure(from,to,typeB.agentTypeID,all,cheap,.4f),RouteState.Partial);
            var avoid=RouteQuery.Measure(from,to,typeA.agentTypeID,RouteQuery.ChangeMask(all,2,false),cheap,.4f);
            Record(ev,"exclude_strip_bypass",avoid,RouteState.Complete);
            Check(RouteQuery.SameEndpoints(direct,avoid)&&avoid.length>direct.length+1,"same endpoints, actual longer bypass");
            var high=RouteQuery.Measure(from,to,typeA.agentTypeID,all,expensive,.4f);
            Record(ev,"high_cost_strip_bypass",high,RouteState.Complete);
            Check(RouteQuery.SameEndpoints(direct,high)&&high.length>direct.length+1,"real per-filter cost changes path");
            Record(ev,"endpoint_outside_radius",RouteQuery.Measure(from,new Vector3(5,5,0),typeA.agentTypeID,all,cheap,.2f),RouteState.TargetUnavailable);
            Record(ev,"start_outside_radius",RouteQuery.Measure(new Vector3(-5,5,0),to,typeA.agentTypeID,all,cheap,.2f),RouteState.StartUnavailable);
            var snap=RouteQuery.Measure(from+Vector3.up*.15f,to,typeA.agentTypeID,all,cheap,.5f);
            Record(ev,"bounded_projected_start",snap,RouteState.Complete);
            Check(snap.StartSnap>.1f&&snap.StartSnap<.5f,"snap distance exposed");
            Record(ev,"invalid_type",RouteQuery.Measure(from,to,int.MinValue,all,cheap,.4f),RouteState.InvalidInput);
            Record(ev,"empty_mask",RouteQuery.Measure(from,to,typeA.agentTypeID,0,cheap,.4f),RouteState.InvalidInput);
            Record(ev,"invalid_radius",RouteQuery.Measure(from,to,typeA.agentTypeID,all,cheap,100),RouteState.InvalidInput);
            Record(ev,"invalid_coordinate",RouteQuery.Measure(new Vector3(float.NaN,0,0),to,typeA.agentTypeID,all,cheap,.4f),RouteState.InvalidInput);
            var invalid=(float[])cheap.Clone();invalid[2]=float.NaN;
            Record(ev,"invalid_cost",RouteQuery.Measure(from,to,typeA.agentTypeID,all,invalid,.4f),RouteState.InvalidInput);
            Check(RouteQuery.ReadGlobalCosts().SequenceEqual(before)&&costs.SequenceEqual(before),"global and original costs unchanged");
            // Reversed registration order for genuinely independent filter identity.
            ai.Remove();bi.Remove();ai=NavMesh.AddNavMeshData(a);bi=NavMesh.AddNavMeshData(b);
            Record(ev,"reversed_A",RouteQuery.Measure(from,to,typeA.agentTypeID,all,cheap,.4f),RouteState.Complete);
            Record(ev,"reversed_B",RouteQuery.Measure(from,to,typeB.agentTypeID,all,cheap,.4f),RouteState.Partial);
            // The real v0.1.0 failure established that GetAreaCost is
            // unavailable on an inactive agent in Edit Mode. Read only the
            // serialized type and mask, and use explicitly global costs.
            var g=new GameObject("QA agent settings");g.SetActive(false);
            var agent=g.AddComponent<NavMeshAgent>();agent.agentTypeID=typeA.agentTypeID;agent.areaMask=RouteQuery.ChangeMask(all,2,false);
            var agentBefore=EditorJsonUtility.ToJson(agent);
            var ac=RouteQuery.ReadGlobalCosts();
            Check(agent.agentTypeID==typeA.agentTypeID&&agent.areaMask==RouteQuery.ChangeMask(all,2,false),"read actual inactive agent type/mask");
            var altered=RouteQuery.ChangeCost(ac,2,30);
            Record(ev,"inactive_agent_type_mask_global_cost",RouteQuery.Measure(from,to,agent.agentTypeID,agent.areaMask,altered,.4f),RouteState.Complete);
            Check(EditorJsonUtility.ToJson(agent)==agentBefore&&ac.SequenceEqual(before)&&RouteQuery.ReadGlobalCosts().SequenceEqual(before),"no agent/global change");
            UnityEngine.Object.DestroyImmediate(g);
            // Retain original authored QA mesh for the next private GUI test only.
            AssetDatabase.CreateAsset(a,"Assets/HprPrivateRouteMesh.asset");
            var s=new GameObject("QA start");s.transform.position=from;
            var t=new GameObject("QA destination");t.transform.position=to;
            EditorSceneManager.SaveScene(scene,ScenePath);
        }
        finally
        {
            if(ai.valid)ai.Remove();if(bi.valid)bi.Remove();
            if(b!=null)UnityEngine.Object.DestroyImmediate(b);
            if(a!=null&&!EditorUtility.IsPersistent(a))UnityEngine.Object.DestroyImmediate(a);
            NavMesh.RemoveSettings(typeB.agentTypeID);
            using(var f=new FileStream(Path.Combine(Out,"navigation-cases.json"),FileMode.CreateNew,FileAccess.Write))
            using(var w=new StreamWriter(f))w.WriteLine(JsonUtility.ToJson(ev,true));
        }
        Debug.Log("HPR_NAVMESH_NATIVE_PASS cases="+ev.cases.Count);
    }
}
#endif
