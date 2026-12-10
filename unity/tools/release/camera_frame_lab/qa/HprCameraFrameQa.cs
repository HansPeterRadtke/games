// Private isolated native acceptance fixture. Never included in buyer Assets.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using HPR.CameraFrameLab;
public static class HprCameraFrameQa
{
    static int checks;
    static string Output=>Environment.GetEnvironmentVariable("HPR_FRAME_OUT")??"";
    static string Project=>Environment.GetEnvironmentVariable("HPR_FRAME_PROJECT")??"";
    static void Check(bool v,string m){checks++;if(!v)throw new InvalidOperationException(m);}
    static void Scope()
    {Check(Application.isBatchMode&&Directory.Exists(Output)&&Directory.GetParent(Application.dataPath).FullName==Project,"Exact isolated batch project required.");}
    static void Write(string name,string value)
    {using(var w=new StreamWriter(new FileStream(Path.Combine(Output,name),FileMode.CreateNew,FileAccess.Write)))w.WriteLine(value);}
    static void Refuse(Action a,string label)
    {try{a();}catch(InvalidOperationException){Check(true,label);return;}throw new Exception("Expected refusal: "+label);}
    static void BadMath(Action a,string label)
    {try{a();}catch(ArgumentException){Check(true,label);return;}throw new Exception("Expected math refusal: "+label);}
    static bool Near(double a,double b,double tol=4e-5)=>Math.Abs(a-b)<=tol*(1+Math.Max(Math.Abs(a),Math.Abs(b)));
    static void Match(FrameRect a,FrameRect b,string label)
    {Check(Near(a.left,b.left)&&Near(a.right,b.right)&&Near(a.bottom,b.bottom)&&Near(a.top,b.top),label+" got "+a.left+","+a.bottom+","+a.right+","+a.top);}
    static Vector3[] Corners(MeshRenderer[] rs)
    {
        // Independent Unity Transform and actual viewport oracle, no product projection function.
        var points=new List<Vector3>();
        foreach(var r in rs)
        {
            var b=r.GetComponent<MeshFilter>().sharedMesh.bounds;
            for(int i=0;i<8;i++)
            {
                var sign=new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
                points.Add(r.transform.TransformPoint(b.center+Vector3.Scale(sign,b.extents)));
            }
        }
        return points.ToArray();
    }
    static FrameRect Native(Camera c,Vector3[] points,double aspect,double lens)
    {
        float oldAspect=c.aspect,oldLens=c.orthographic?c.orthographicSize:c.fieldOfView;
        try{
            c.aspect=(float)aspect;
            if(c.orthographic)c.orthographicSize=(float)lens;else c.fieldOfView=(float)lens;
            var v=points.Select(x=>c.WorldToViewportPoint(x)).ToArray();
            return new FrameRect(v.Min(x=>x.x),v.Min(x=>x.y),v.Max(x=>x.x),v.Max(x=>x.y));
        }finally{
            c.aspect=oldAspect;
            if(c.orthographic)c.orthographicSize=oldLens;else c.fieldOfView=oldLens;
        }
    }
    static Camera Cam()
    {
        var c=new GameObject("Frame test camera",typeof(Camera)).GetComponent<Camera>();
        c.transform.position=new Vector3(3,-2,-12);c.transform.rotation=Quaternion.Euler(12,21,5);
        c.nearClipPlane=.3f;c.farClipPlane=100;c.aspect=16f/9;c.fieldOfView=40;c.orthographicSize=3;
        c.stereoTargetEye=StereoTargetEyeMask.None;
        return c;
    }
    static MeshRenderer Cube(string name,Camera c,Vector3 cameraLocal,Vector3 scale,Quaternion relative)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;
        g.transform.position=c.transform.TransformPoint(cameraLocal);
        g.transform.rotation=c.transform.rotation*relative;g.transform.localScale=scale;
        return g.GetComponent<MeshRenderer>();
    }
    static void Geometry(Camera c,MeshRenderer[] rs,double margin,double custom)
    {
        var s=CameraFrameScene.Capture(c,rs);
        var r=s.Preview(margin,custom);Check(r.depthValid,"expected valid depth");
        Check(r.cases.Length==4&&r.cornerCount==8*rs.Length,"four actual aspect cases and all corners");
        var p=Corners(rs);
        foreach(var q in r.cases)
        {
            Match(Native(c,p,q.aspect,r.currentLens),q.current,"native before "+q.name);
            Match(Native(c,p,q.aspect,r.proposedLens),q.proposed,"native proposed "+q.name);
        }
        Check(CameraFrameScene.IsCurrent(s,out _),"native comparison restored original camera");
        if(r.canFit)Check(r.cases.All(x=>x.proposedFits),"all proposed aspect margins");
    }
    static void VerifyMath()
    {
        var points=FrameMath.TeachingPoints();
        var r=FrameMath.Solve(points,false,40,.3,100,.05,16d/9,4d/3);
        double expected=2*Math.Atan(4.0/(8*(9d/16)*.9))*180/Math.PI;
        Check(r.canFit&&Near(r.cases[2].requiredLens,expected,1e-10)&&!r.cases[2].currentFits&&r.cases[2].proposedFits,"closed-form perspective witness");
        var o=FrameMath.Solve(points,true,3,.3,100,.05,16d/9,4d/3);
        Check(o.canFit&&Near(o.cases[2].requiredLens,4/(.9*(9d/16)),1e-10),"closed-form ortho witness");
        Check(!FrameMath.Solve(new[]{new FramePoint(1,1,-1)},false,40,.3,100,0,1,1).depthValid,"negative depth refuses");
        Check(!FrameMath.Solve(new[]{new FramePoint(1,1,101)},true,3,.3,100,0,1,1).depthValid,"far clipping refuses");
        Check(!FrameMath.Solve(new[]{new FramePoint(1000000,1,1)},false,40,.3,100,.4,1,.1).canFit,"impossible lens refuses");
        Check(FrameMath.Solve(new[]{new FramePoint(0,0,5)},true,3,.3,100,.05,1,1).proposedLens==3,"does not narrow or change already fitting lens");
        BadMath(()=>FrameMath.Solve(new[]{new FramePoint(double.NaN,0,1)},true,3,.3,100,.05,1,1),"nonfinite input");
        BadMath(()=>FrameMath.Solve(points,true,3,.3,100,.41,1,1),"bad margin");
        BadMath(()=>FrameMath.Solve(points,true,3,.3,100,.05,1,0),"bad aspect");
        var random=new System.Random(389100);
        for(int i=0;i<1000;i++)
        {
            bool ortho=i%2==0;double margin=random.NextDouble()*.35,aspect=.2+random.NextDouble()*4;
            var p=Enumerable.Range(0,8).Select(j=>new FramePoint(random.NextDouble()*80-40,random.NextDouble()*40-20,.31+random.NextDouble()*90)).ToArray();
            var q=FrameMath.Solve(p,ortho,ortho?2:30,.3,100,margin,aspect,1.2);
            foreach(var k in q.cases)
            {
                // Invert the viewport relation independently to verify each corner.
                double half=ortho?q.proposedLens:Math.Tan(q.proposedLens*Math.PI/360);
                bool feasible=true;
                foreach(var point in p)
                {
                    double scale=half*(ortho?1:point.z)*(1-2*margin);
                    feasible&=Math.Abs(point.x)<=scale*k.aspect+1e-8&&Math.Abs(point.y)<=scale+1e-8;
                }
                Check(k.proposedFits==feasible,"random independent margin inequality");
            }
        }
    }
    const string PracticeRoot="Assets/HPRCameraFrameLab/Examples";
    const string PracticeScene=PracticeRoot+"/FramingPractice.unity";
    static Camera PracticeCamera()=>GameObject.Find("Frame practice camera").GetComponent<Camera>();
    static MeshRenderer[] PracticeTargets()=>new[]{GameObject.Find("Practice subject A").GetComponent<MeshRenderer>(),GameObject.Find("Practice subject B").GetComponent<MeshRenderer>()};
    public static void BuildSample()
    {
        Scope();Check(!File.Exists(PracticeScene),"Create-only native practice scene.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(PracticeRoot+"/PracticeUnlit.shader");
        Check(shader!=null,"Original included teaching shader imported");
        var c=Cam();c.name="Frame practice camera";c.transform.position=Vector3.zero;c.transform.rotation=Quaternion.identity;
        c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.065f,.10f,.15f,1);
        c.fieldOfView=40;c.aspect=16f/9;c.nearClipPlane=.3f;c.farClipPlane=100;c.allowHDR=false;c.allowMSAA=false;
        var a=Cube("Practice subject A",c,new Vector3(-2.2f,0,9),new Vector3(3,2,2),Quaternion.identity);
        var b=Cube("Practice subject B",c,new Vector3(2.2f,.3f,9.5f),new Vector3(3,2,1.5f),Quaternion.Euler(9,17,22));
        var rs=new[]{a,b};
        var names=new[]{"PracticeTeal","PracticeAmber"};var colors=new[]{new Color(.12f,.72f,.66f,1),new Color(.95f,.48f,.12f,1)};
        for(int i=0;i<rs.Length;i++)
        {
            string path=PracticeRoot+"/"+names[i]+".mat";Check(!File.Exists(path),"Create-only material");
            var mat=new Material(shader);mat.SetColor("_Color",colors[i]);
            AssetDatabase.CreateAsset(mat,path);rs[i].sharedMaterial=mat;
            var col=rs[i].GetComponent<Collider>();if(col!=null)UnityEngine.Object.DestroyImmediate(col);
        }
        Geometry(c,rs,.05,4d/3);
        Check(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(),PracticeScene),"Saved reusable sample");
        AssetDatabase.SaveAssets();
        Write("sample-build.txt","HPR_CAMERA_FRAME_SAMPLE_BUILD_PASS "+Application.unityVersion);
    }
    public static void VerifySample()
    {
        Scope();EditorSceneManager.OpenScene(PracticeScene,OpenSceneMode.Single);
        var c=PracticeCamera();var rs=PracticeTargets();c.aspect=16f/9;
        var scene=SceneManager.GetActiveScene();
        Check(scene.rootCount==3&&rs.All(x=>x.sharedMaterial!=null&&x.sharedMaterial.shader.name=="HPR/CameraFrameLab/PracticeUnlit"),"exact native sample objects and teaching material references");
        Check(rs.All(x=>x.GetComponent<MeshFilter>().sharedMesh!=null),"actual built-in cube mesh references resolved");
        var s=CameraFrameScene.Capture(c,rs);var r=s.Preview(.05,4d/3);
        Check(r.currentLens==40&&r.cases[1].currentFits&&!r.cases[2].currentFits&&r.canFit,"actual saved guided example");
        Geometry(c,rs,.05,4d/3);
        var applied=CameraFrameScene.Apply(s,.05,4d/3);
        Check(applied.Preview(.05,4d/3).cases.All(k=>k.currentFits),"sample actual apply fits modeled cases");
        Undo.PerformUndo();Check(CameraFrameScene.IsCurrent(s,out _),"sample actual Undo");
        Write("sample-verification.txt","HPR_CAMERA_FRAME_SAMPLE_PASS "+Application.unityVersion+" checks="+checks);
        Debug.Log("HPR_CAMERA_FRAME_SAMPLE_PASS");
    }
    public static void Verify()
    {
        Scope();VerifyMath();EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var c=Cam();
        var a=Cube("Wide subject A",c,new Vector3(-2,0,9),new Vector3(3,2,2),Quaternion.identity);
        var b=Cube("Wide subject B",c,new Vector3(2,.3f,9.5f),new Vector3(3,2,1.5f),Quaternion.Euler(9,17,22));
        var rs=new[]{a,b};
        var order=CameraFrameScene.Capture(c,rs);
        Check(CameraFrameScene.SameTargets(order,new[]{b,a}),"selection membership independent of enumeration order");
        Check(!CameraFrameScene.SameTargets(order,new[]{a,a}),"duplicate target is not the same selection");
        Check(!CameraFrameScene.SameTargets(order,new[]{a}),"missing target is not the same selection");
        Check(!CameraFrameScene.SameTargets(order,new MeshRenderer[]{a,null}),"null target is not the same selection");
        var reordered=CameraFrameScene.Capture(c,new[]{b,a});
        Check(JsonUtility.ToJson(order.Preview(.05,4d/3))==JsonUtility.ToJson(reordered.Preview(.05,4d/3)),"order-independent geometry union");
        foreach(bool orthographic in new[]{false,true})
        {
            c.orthographic=orthographic;c.fieldOfView=40;c.orthographicSize=3;
            Geometry(c,rs,.05,4d/3);
            var s=CameraFrameScene.Capture(c,rs);var r=s.Preview(.05,4d/3);
            Check(r.canFit&&r.proposedLens>r.currentLens,"required wider lens");
            var oldPos=c.transform.position;var oldRot=c.transform.rotation;var oldClip=c.nearClipPlane;var oldFar=c.farClipPlane;
            var n=CameraFrameScene.Apply(s,.05,4d/3);
            Check(c.transform.position.Equals(oldPos)&&c.transform.rotation.Equals(oldRot)&&c.nearClipPlane==oldClip&&c.farClipPlane==oldFar,"lens-only edit");
            Check(n.Preview(.05,4d/3).cases.All(k=>k.currentFits),"applied camera all cases fit");
            Undo.PerformUndo();Check(CameraFrameScene.IsCurrent(s,out _),"actual Undo restores captured state");
        }
        c.orthographic=false;c.fieldOfView=40;
        var stale=CameraFrameScene.Capture(c,rs);
        b.transform.position+=Vector3.one;
        Refuse(()=>CameraFrameScene.Apply(stale,.05,4d/3),"stale mesh");
        b.transform.position-=Vector3.one;
        stale=CameraFrameScene.Capture(c,rs);c.fieldOfView=45;
        Refuse(()=>CameraFrameScene.Apply(stale,.05,4d/3),"stale lens");c.fieldOfView=40;
        c.rect=new Rect(0,0,.5f,1);Refuse(()=>CameraFrameScene.Capture(c,rs),"partial viewport");c.rect=new Rect(0,0,1,1);
        c.usePhysicalProperties=true;Refuse(()=>CameraFrameScene.Capture(c,rs),"physical camera");c.usePhysicalProperties=false;
        var matrix=c.projectionMatrix;matrix[0,2]=.35f;c.projectionMatrix=matrix;
        Refuse(()=>CameraFrameScene.Capture(c,rs),"custom projection");c.ResetProjectionMatrix();
        var view=c.worldToCameraMatrix;view[0,3]+=1;c.worldToCameraMatrix=view;
        Refuse(()=>CameraFrameScene.Capture(c,rs),"custom view");c.ResetWorldToCameraMatrix();
        c.cullingMask=0;Refuse(()=>CameraFrameScene.Capture(c,rs),"masked mesh");c.cullingMask=-1;
        a.enabled=false;Refuse(()=>CameraFrameScene.Capture(c,rs),"disabled mesh");a.enabled=true;
        var oldB=b.transform.position;b.transform.position=c.transform.TransformPoint(new Vector3(0,0,-2));
        var behind=CameraFrameScene.Capture(c,rs);
        Check(!behind.Preview(.05,1).depthValid,"actual behind camera clipping");
        Refuse(()=>CameraFrameScene.Apply(behind,.05,1),"behind camera no lens edit");b.transform.position=oldB;
        // Real different rotated/scaled meshes and camera poses.
        var rnd=new System.Random(318);
        for(int i=0;i<50;i++)
        {
            c.orthographic=i%2==0;c.fieldOfView=45;c.orthographicSize=4;
            c.transform.position=new Vector3(i*.07f,-1,2);c.transform.rotation=Quaternion.Euler(i*.7f,-i*.4f,11);
            a.transform.position=c.transform.TransformPoint(new Vector3((float)(rnd.NextDouble()*7-3.5),-.7f,9));
            b.transform.position=c.transform.TransformPoint(new Vector3((float)(rnd.NextDouble()*7-3.5),1.2f,11));
            a.transform.rotation=c.transform.rotation*Quaternion.Euler(i*4,13,i*7);b.transform.rotation=c.transform.rotation*Quaternion.Euler(12,i*5,3);
            Geometry(c,rs,.08,.8+rnd.NextDouble()*2);
        }
        // Persist actual original scene and separately verify in fresh process.
        c.transform.position=Vector3.zero;c.transform.rotation=Quaternion.identity;c.orthographic=false;c.fieldOfView=40;c.aspect=16f/9;
        a.transform.position=new Vector3(-2.2f,0,9);a.transform.rotation=Quaternion.identity;
        b.transform.position=new Vector3(2.2f,.3f,9.5f);b.transform.rotation=Quaternion.Euler(9,17,22);
        var final=CameraFrameScene.Capture(c,rs).Preview(.05,4d/3);
        Write("saved-comparison.json",JsonUtility.ToJson(final,true));
        Check(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(),"Assets/PrivateFrameExample.unity"),"saved actual private example");
        Write("result.txt","HPR_CAMERA_FRAME_NATIVE_PASS "+Application.unityVersion+" checks="+checks);
        Debug.Log("HPR_CAMERA_FRAME_NATIVE_PASS "+checks);
    }
    public static void Reopen()
    {
        Scope();EditorSceneManager.OpenScene("Assets/PrivateFrameExample.unity",OpenSceneMode.Single);
        var c=GameObject.Find("Frame test camera").GetComponent<Camera>();
        var rs=new[]{GameObject.Find("Wide subject A").GetComponent<MeshRenderer>(),GameObject.Find("Wide subject B").GetComponent<MeshRenderer>()};
        // Camera aspect is not serialized by Unity. Compare the documented aspect explicitly in this private QA.
        c.aspect=16f/9;
        var fresh=CameraFrameScene.Capture(c,rs);
        var before=File.ReadAllText(Path.Combine(Output,"saved-comparison.json")).Trim();
        Check(JsonUtility.ToJson(fresh.Preview(.05,4d/3),true).Trim()==before,"fresh reopened exact comparison");
        Geometry(c,rs,.05,4d/3);
        Write("reopen-result.txt","HPR_CAMERA_FRAME_REOPEN_PASS "+Application.unityVersion+" checks="+checks);
        Debug.Log("HPR_CAMERA_FRAME_REOPEN_PASS");
    }
    public static void Export()
    {
        Scope();string archive=Environment.GetEnvironmentVariable("HPR_FRAME_ARCHIVE");
        Check(!File.Exists(archive),"fresh archive required");
        AssetDatabase.ExportPackage("Assets/HPRCameraFrameLab",archive,ExportPackageOptions.Recurse);
        Check(File.Exists(archive)&&new FileInfo(archive).Length>1000,"actual native archive");
        Debug.Log("HPR_CAMERA_FRAME_EXPORT_PASS");
    }
}
#endif
