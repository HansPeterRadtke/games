// Private native QA only, excluded from buyer archive.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using HPR.TerrainBorders;

public static class TerrainBorderNativeQa
{
    const string Vendor="Assets/HPRTerrainBorderInspector";
    const string Example=Vendor+"/Examples";
    const string ScenePath=Example+"/BorderPractice.unity";
    const string Scratch="Assets/PrivateTerrainBorderQA";
    static int checks;
    static string Output,Project,Archive;
    static void Check(bool ok,string m){checks++;if(!ok)throw new InvalidOperationException(m);}
    static void Close(double a,double b,double tol,string m)
    {Check(Math.Abs(a-b)<=tol,m+" actual="+a+" expected="+b);}
    static void Scope()
    {
        Output=Environment.GetEnvironmentVariable("HPR_TERRAIN_OUT")??"";
        Project=Environment.GetEnvironmentVariable("HPR_TERRAIN_PROJECT")??"";
        Archive=Environment.GetEnvironmentVariable("HPR_TERRAIN_ARCHIVE")??"";
        Check(Application.isBatchMode&&Directory.Exists(Output)&&
            Directory.GetParent(Application.dataPath).FullName==Project,
            "Only exact isolated private native project.");
        Check(Project.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_bbe6710bf56099bf780c/",StringComparison.Ordinal),"Exact authorized receipt root.");
    }
    static void Write(string name,string body)
    {
        using(var f=new StreamWriter(new FileStream(Path.Combine(Output,name),FileMode.CreateNew,FileAccess.Write)))
            f.WriteLine(body);
    }
    static void Fail(Action a,string expected)
    {
        try{a();}catch(Exception e){Check(e.Message.Contains(expected),"Expected refusal "+expected+" got "+e.Message);return;}
        throw new InvalidOperationException("Expected refusal: "+expected);
    }
    static Terrain MakeTile(string root,string name,string filename,Vector3 position,Vector3 size,int n,Func<double,double,double> height,bool hole)
    {
        var path=root+"/"+filename+".asset";Check(!File.Exists(path),"Create-only TerrainData");
        var d=new TerrainData();d.heightmapResolution=n;d.size=size;
        d.name=filename;var h=new float[n,n];
        for(int z=0;z<n;z++)for(int x=0;x<n;x++)
        {
            double world=height((double)x/(n-1),(double)z/(n-1));
            h[z,x]=(float)((world-position.y)/size.y);
            Check(h[z,x]>=0&&h[z,x]<=1,"Fixture normalized height");
        }
        d.SetHeights(0,0,h);
        var holes=new bool[n-1,n-1];
        for(int z=0;z<n-1;z++)for(int x=0;x<n-1;x++)holes[z,x]=true;
        if(hole)holes[15,0]=false;
        d.SetHoles(0,0,holes);
        AssetDatabase.CreateAsset(d,path);
        var go=Terrain.CreateTerrainGameObject(d);go.name=name;go.transform.position=position;
        var t=go.GetComponent<Terrain>();t.allowAutoConnect=false;t.groupingID=3;
        return t;
    }
    static void Save(string path)
    {
        AssetDatabase.SaveAssets();
        Check(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(),path),"Saved native scene.");
    }
    static Terrain Find(string name)
    {var g=GameObject.Find(name);Check(g!=null,"Missing terrain "+name);var t=g.GetComponent<Terrain>();Check(t!=null,"Missing Terrain component");return t;}
    public static void BuildSample()
    {
        Scope();Check(!Directory.Exists(Example),"Create-only example root.");
        Check(!string.IsNullOrEmpty(AssetDatabase.CreateFolder(Vendor,"Examples")),"Create sample folder.");
        EditorSettings.serializationMode=SerializationMode.ForceText;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        MakeTile(Example,"Practice A","TileA",Vector3.zero,new Vector3(100,20,100),33,(x,z)=>10+3*z,false);
        MakeTile(Example,"Practice B","TileB",new Vector3(100,5,0),new Vector3(100,30,100),65,
            (x,z)=>10+3*z+Math.Max(0,1-Math.Abs(z*64-31))*Math.Max(0,1-x*16)*1.25,true);
        MakeTile(Example,"Practice C","TileC",new Vector3(0,-5,100),new Vector3(100,40,100),33,(x,z)=>13+2*z,false);
        Save(ScenePath);
        Write("sample-build.txt","HPR_TERRAIN_SAMPLE_BUILD_PASS "+Application.unityVersion+" checks="+checks);
    }
    static void Pure()
    {
        var a=new Footprint(0,0,10,20);var b=new Footprint(10,0,12,20);
        var g=TerrainBorderMath.Geometry(a,b,Facing.PositiveX,.01);
        Check(g.status=="FULL_EDGE_WITHIN_TOLERANCE"&&g.axis=="Z","Positive X full");
        Close(g.separation,0,0,"Exact contact");
        var rev=TerrainBorderMath.Geometry(b,a,Facing.NegativeX,.01);
        Check(rev.status==g.status&&rev.separation==g.separation,"Swap symmetry");
        Check(TerrainBorderMath.Geometry(a,new Footprint(10.5,0,10,20),Facing.PositiveX,.01).status=="HORIZONTAL_GAP","Gap");
        Check(TerrainBorderMath.Geometry(a,new Footprint(9.5,0,10,20),Facing.PositiveX,.01).status=="HORIZONTAL_OVERLAP","Overlap");
        Check(TerrainBorderMath.Geometry(a,new Footprint(10,3,10,15),Facing.PositiveX,.01).status=="PARTIAL_EDGE","Partial");
        Check(TerrainBorderMath.Geometry(a,new Footprint(10,20,10,20),Facing.PositiveX,.01).status=="NO_COMMON_SPAN","Corner is not edge");
        foreach(double offset in new[]{20d,21d})
        {
            var apart=TerrainBorderMath.Geometry(a,new Footprint(10,offset,10,20),Facing.PositiveX,25);
            Check(apart.status=="NO_COMMON_SPAN"&&!apart.hasCommonSpan&&!apart.fullSpan,"No full span for corner or disjoint tiles despite tolerance");
        }
        var tiny=TerrainBorderMath.Geometry(a,new Footprint(10,19,10,20),Facing.PositiveX,25);
        Check(tiny.hasCommonSpan&&tiny.fullSpan&&tiny.status=="FULL_EDGE_WITHIN_TOLERANCE","Positive overlap with endpoints inside explicit tolerance");
        Check(TerrainBorderMath.Geometry(a,b,Facing.NegativeX,.01).status=="WRONG_SIDE","Incorrect direction");
        Check(TerrainBorderMath.Geometry(a,new Footprint(0,20,10,20),Facing.PositiveZ,.01).status=="FULL_EDGE_WITHIN_TOLERANCE","Positive Z");
        Check(TerrainBorderMath.Geometry(a,new Footprint(0,-20,10,20),Facing.NegativeZ,.01).status=="FULL_EDGE_WITHIN_TOLERANCE","Negative Z");
        var h=TerrainBorderMath.Compare(0,2,new[]{0d,0d},0,2,new[]{0d,1d,0d},.01);
        Close(h.maxAbsolute,1,1e-12,"Fine-grid missed peak");
        Close(h.maxAt,1,1e-12,"Peak location");
        Close(h.rms,Math.Sqrt(1d/3),1e-12,"Exact triangular RMS");
        Check(h.knotCount==3&&!h.withinTolerance,"Union count and threshold");
        h=TerrainBorderMath.Compare(0,2,new[]{0d,2d},1,3,new[]{1d,3d},0);
        Close(h.maxAbsolute,0,1e-12,"Partial interval interpolation");
        Close(h.start,1,0,"Common start");Close(h.end,2,0,"Common end");
        h=TerrainBorderMath.Compare(0,2,new[]{2d,2d},0,2,new[]{-1d,-1d},3);
        Close(h.signedAtMax,-3,0,"Signed difference");Close(h.rms,3,1e-12,"Constant RMS");
        Check(h.withinTolerance,"Inclusive threshold");
        Fail(()=>TerrainBorderMath.Compare(0,1,new[]{0d,1d},1,2,new[]{0d,1d},0),"No common");
        Fail(()=>TerrainBorderMath.Compare(0,1,new[]{0d,double.NaN},0,1,new[]{0d,1d},0),"Nonfinite");
        Fail(()=>TerrainBorderMath.Compare(0,1,new double[4098],0,1,new[]{0d,1d},0),"sample count");
        Fail(()=>TerrainBorderMath.Geometry(a,b,Facing.PositiveX,double.NaN),"Tolerance");
        Fail(()=>TerrainBorderMath.Geometry(a,b,(Facing)99,.01),"Unknown");
        // Deterministic independent grid witness: every maximum must agree with
        // evaluating all native vertices from both independent grids.
        var random=new System.Random(2718);
        for(int k=0;k<200;k++)
        {
            int na=random.Next(2,30),nb=random.Next(2,30);
            var aa=Enumerable.Range(0,na).Select(i=>random.NextDouble()*4-2).ToArray();
            var bb=Enumerable.Range(0,nb).Select(i=>random.NextDouble()*4-2).ToArray();
            double off=random.NextDouble()*.8-.4, end=off+1.1;
            var rr=TerrainBorderMath.Compare(0,1,aa,off,end,bb,0);
            double Eval(double[] v,double s,double e,double x)
            {double u=Math.Max(0,Math.Min(1,(x-s)/(e-s)))*(v.Length-1);int i=Math.Min(v.Length-2,(int)u);return v[i]*(i+1-u)+v[i+1]*(u-i);}
            var pts=Enumerable.Range(0,na).Select(i=>(double)i/(na-1)).Concat(Enumerable.Range(0,nb).Select(i=>off+(end-off)*i/(nb-1)))
                .Where(x=>x>=rr.start&&x<=rr.end).Concat(new[]{rr.start,rr.end});
            var expected=pts.Max(x=>Math.Abs(Eval(bb,off,end,x)-Eval(aa,0,1,x)));
            Close(rr.maxAbsolute,expected,1e-11,"Independent exact vertex union");
        }
    }

    static void VerifySampleInternal(string prefix)
    {
        EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var a=Find("Practice A");var b=Find("Practice B");var c=Find("Practice C");
        var r=TerrainBorderScene.Inspect(a,b,Facing.PositiveX,.01,.01);
        Check(r.geometry.status=="FULL_EDGE_WITHIN_TOLERANCE"&&r.mixedResolution&&r.heights!=null,"Real mixed resolution full border");
        Close(r.geometry.separation,0,0,"Native X contact");
        Close(r.heights.maxAbsolute,1.25,.004,"Actual native mixed-grid peak");
        Close(r.heights.maxAt,48.4375,1e-7,"Fine-grid peak location");
        Check(r.heights.knotCount==65&&!r.heights.withinTolerance,"All 65 unique knots; not within threshold");
        Check(r.a.borderHoleCells==0&&r.b.borderHoleCells==1,"Actual hole strip orientation");
        Check(r.a.baseY==0&&r.b.baseY==5&&r.a.heightRange==20&&r.b.heightRange==30,"Actual vertical ranges");
        Check(!r.sharedTerrainData&&r.groupIdsMatch&&r.a.dataGuid!=r.b.dataGuid&&r.a.objectId!=r.b.objectId,"Exact asset and object identities");
        Check(r.reciprocalA==(a.rightNeighbor==b)&&r.reciprocalB==(b.leftNeighbor==a),"Actual neighbor flags");
        double max=0;int index=0;
        for(int i=0;i<65;i++)
        {
            double expected=(double)b.transform.position.y+b.terrainData.GetHeight(0,i)
                -((double)a.transform.position.y+a.terrainData.GetInterpolatedHeight(1,i/64f));
            if(Math.Abs(expected)>max){max=Math.Abs(expected);index=i;}
        }
        Close(r.heights.maxAbsolute,max,.004,"Independent native GetHeight/GetInterpolatedHeight peak");
        Check(index==31,"Independent peak index");
        var reverse=TerrainBorderScene.Inspect(b,a,Facing.NegativeX,.01,.01);
        Close(reverse.heights.maxAbsolute,r.heights.maxAbsolute,1e-12,"Actual reverse maximum");
        Close(reverse.heights.signedAtMax,-r.heights.signedAtMax,1e-12,"Actual reverse sign");
        var aligned=TerrainBorderScene.Inspect(a,c,Facing.PositiveZ,.01,.01);
        Check(aligned.geometry.status=="FULL_EDGE_WITHIN_TOLERANCE"&&aligned.heights.withinTolerance,"Actual aligned different Y/range");
        Check(aligned.heights.maxAbsolute<.004,"Actual aligned height match");
        Check(aligned.a.borderHoleCells==0&&aligned.b.borderHoleCells==0,"Actual Z hole strip");
        Check(!SceneManager.GetActiveScene().isDirty&&!EditorUtility.IsDirty(a.terrainData)&&!EditorUtility.IsDirty(b.terrainData)&&!EditorUtility.IsDirty(c.terrainData),"Read-only native saved sample");
        Write(prefix+"mismatch.json",JsonUtility.ToJson(r,true));
        Write(prefix+"matched.json",JsonUtility.ToJson(aligned,true));
    }

    static void PrivateNegativeCases()
    {
        Check(!Directory.Exists(Scratch),"Create-only private fixture.");
        Check(!string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets","PrivateTerrainBorderQA")),"Create private root");
        var a0=Find("Practice A");var b0=Find("Practice B");
        var da=UnityEngine.Object.Instantiate(a0.terrainData);var db=UnityEngine.Object.Instantiate(b0.terrainData);
        AssetDatabase.CreateAsset(da,Scratch+"/A.asset");AssetDatabase.CreateAsset(db,Scratch+"/B.asset");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var a=Terrain.CreateTerrainGameObject(da).GetComponent<Terrain>();a.name="Private A";a.allowAutoConnect=false;
        var b=Terrain.CreateTerrainGameObject(db).GetComponent<Terrain>();b.name="Private B";b.allowAutoConnect=false;b.transform.position=new Vector3(100.5f,5,0);
        string scene=Scratch+"/Cases.unity";Save(scene);
        var r=TerrainBorderScene.Inspect(a,b,Facing.PositiveX,.01,.01);
        Check(r.geometry.status=="HORIZONTAL_GAP"&&r.heights!=null,"Actual gap with projected height comparison");Close(r.geometry.separation,.5,1e-6,"Gap distance");
        b.transform.position=new Vector3(99.5f,5,0);Save(scene);
        r=TerrainBorderScene.Inspect(a,b,Facing.PositiveX,.01,.01);
        Check(r.geometry.status=="HORIZONTAL_OVERLAP","Actual overlap");Close(r.geometry.separation,-.5,1e-6,"Overlap distance");
        b.transform.position=new Vector3(100,5,25);Save(scene);
        r=TerrainBorderScene.Inspect(a,b,Facing.PositiveX,.01,.01);
        Check(r.geometry.status=="PARTIAL_EDGE"&&r.heights!=null,"Actual partial span");Close(r.heights.start,25,1e-6,"Partial start");Close(r.heights.end,100,1e-6,"Partial end");
        b.transform.position=new Vector3(100,5,100);Save(scene);
        Check(TerrainBorderScene.Inspect(a,b,Facing.PositiveX,.01,.01).heights==null,"Actual corner has no comparison");
        var corner=TerrainBorderScene.Inspect(a,b,Facing.PositiveX,100,.01);
        Check(corner.geometry.status=="NO_COMMON_SPAN"&&!corner.geometry.hasCommonSpan&&!corner.geometry.fullSpan&&corner.heights==null,"Actual corner never full span at maximum tolerance");
        b.transform.position=new Vector3(100,5,0);Save(scene);
        Check(TerrainBorderScene.Inspect(a,b,Facing.NegativeX,.01,.01).heights==null,"Wrong direction has no comparison");
        // Links are observed, never changed by the vendor. Fixture uses explicit public link APIs.
        a.SetNeighbors(null,null,b,null);b.SetNeighbors(null,null,null,null);
        var links=TerrainBorderScene.Inspect(a,b,Facing.PositiveX,.01,.01);
        Check(links.reciprocalA&&!links.reciprocalB,"One-way native neighbor witness");
        b.SetNeighbors(a,null,null,null);
        links=TerrainBorderScene.Inspect(a,b,Facing.PositiveX,.01,.01);
        Check(links.reciprocalA&&links.reciprocalB,"Actual reciprocal neighbor witness");
        Check(a.rightNeighbor==b&&b.leftNeighbor==a,"Inspection preserves links");
        b.terrainData=da;Save(scene);
        Check(TerrainBorderScene.Inspect(a,b,Facing.PositiveX,.01,.01).sharedTerrainData,"Actual shared asset identity");
        b.terrainData=db;Save(scene);
        Fail(()=>TerrainBorderScene.Inspect(a,a,Facing.PositiveX,.01,.01),"distinct");
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Fail(()=>TerrainBorderScene.Inspect(a,b,Facing.PositiveX,.01,.01),"Save the active");
        Save(scene);
        b.transform.localScale=new Vector3(2,1,1);Save(scene);
        Fail(()=>TerrainBorderScene.Inspect(a,b,Facing.PositiveX,.01,.01),"unscaled");
        b.transform.localScale=Vector3.one;b.transform.rotation=Quaternion.Euler(0,90,0);Save(scene);
        Fail(()=>TerrainBorderScene.Inspect(a,b,Facing.PositiveX,.01,.01),"unrotated");
        b.transform.rotation=Quaternion.identity;Save(scene);
        EditorUtility.SetDirty(db);
        Fail(()=>TerrainBorderScene.Inspect(a,b,Facing.PositiveX,.01,.01),"saved clean TerrainData");
        Save(scene);
        Check(!SceneManager.GetActiveScene().isDirty,"Private fixture saved");
    }
    static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static T Field<T>(TerrainBorderWindow w,string name)=>(T)typeof(TerrainBorderWindow).GetField(name,Private).GetValue(w);
    static void Invoke(TerrainBorderWindow w,string name)=>typeof(TerrainBorderWindow).GetMethod(name,Private).Invoke(w,null);
    static void SelectTwo(Terrain a,Terrain b)
    {
        Selection.objects=new UnityEngine.Object[]{a.gameObject,b.gameObject};
        Check(Selection.gameObjects.Length==2&&Selection.activeGameObject!=null,"Native two-object selection");
    }
    static void SelectionWorkflow(bool old)
    {
        EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var a=Find("Practice A");var b=Find("Practice B");
        var w=ScriptableObject.CreateInstance<TerrainBorderWindow>();
        try
        {
            SelectTwo(a,b);Invoke(w,"FromSelection");
            Check(Field<Terrain>(w,"a")!=null&&Field<Terrain>(w,"b")!=null,"Valid selection assigned both objects");
            // Force the known valid facing on a pair with the active A chosen by the editor.
            var side=Field<Terrain>(w,"a")==a?Facing.PositiveX:Facing.NegativeX;
            typeof(TerrainBorderWindow).GetField("direction",Private).SetValue(w,side);
            Invoke(w,"Inspect");Check(Field<TerrainBorderReport>(w,"report")!=null,"Valid selection has a report");
            Selection.objects=new UnityEngine.Object[]{a.gameObject};Invoke(w,"FromSelection");
            Check(!string.IsNullOrEmpty(Field<string>(w,"error")),"Invalid single-object selection warning");
            if(old)
            {
                Check(Field<TerrainBorderReport>(w,"report")!=null&&Field<Terrain>(w,"a")!=null&&Field<Terrain>(w,"b")!=null,"Reproduced old stale snapshot and old inputs");
                return;
            }
            Check(Field<TerrainBorderReport>(w,"report")==null&&Field<Terrain>(w,"a")==null&&Field<Terrain>(w,"b")==null,"Invalid selection removes stale snapshot and old inputs");
            var empty=new GameObject("Private non-terrain");
            try
            {
                Selection.objects=new UnityEngine.Object[]{a.gameObject,empty};Invoke(w,"FromSelection");
                Check(Field<TerrainBorderReport>(w,"report")==null&&Field<Terrain>(w,"a")==null&&Field<Terrain>(w,"b")==null&&!string.IsNullOrEmpty(Field<string>(w,"error")),"Two objects with one non-terrain cannot reuse old snapshot");
            }
            finally{UnityEngine.Object.DestroyImmediate(empty);}
            EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);a=Find("Practice A");b=Find("Practice B");
            SelectTwo(a,b);Invoke(w,"FromSelection");
            Check(Field<TerrainBorderReport>(w,"report")==null&&string.IsNullOrEmpty(Field<string>(w,"error")),"Valid recovery clears warning without auto-inspection");
            side=Field<Terrain>(w,"a")==a?Facing.PositiveX:Facing.NegativeX;
            typeof(TerrainBorderWindow).GetField("direction",Private).SetValue(w,side);
            Invoke(w,"Inspect");Check(Field<TerrainBorderReport>(w,"report")!=null&&Field<TerrainBorderReport>(w,"report").heights!=null,"Valid recovery inspects fresh geometry");
            Check(!SceneManager.GetActiveScene().isDirty,"Recovery leaves saved scene clean");
        }
        finally{Selection.objects=Array.Empty<UnityEngine.Object>();UnityEngine.Object.DestroyImmediate(w);}
    }
    public static void ReproduceOld()
    {
        Scope();var a=new Footprint(0,0,10,20);var b=new Footprint(10,20,10,20);
        var g=TerrainBorderMath.Geometry(a,b,Facing.PositiveX,25);
        Check(g.status=="NO_COMMON_SPAN"&&!g.hasCommonSpan&&g.fullSpan,"Reproduced old contradictory full-span flag");
        SelectionWorkflow(true);
        Write("old-defects.txt","HPR_TERRAIN_010_DEFECTS_REPRODUCED "+Application.unityVersion+" checks="+checks);
    }
    public static void Verify()
    {
        Scope();Pure();VerifySampleInternal("");SelectionWorkflow(false);PrivateNegativeCases();
        Write("result.txt","HPR_TERRAIN_NATIVE_PASS "+Application.unityVersion+" checks="+checks);
    }
    public static void Reopen()
    {
        Scope();VerifySampleInternal("reopen-");Write("reopen.txt","HPR_TERRAIN_REOPEN_PASS "+Application.unityVersion+" checks="+checks);
    }
    public static void Export()
    {
        Scope();Check(!File.Exists(Archive)&&Path.GetDirectoryName(Archive)==Directory.GetParent(Output).FullName,"Create-only exact archive");
#if UNITY_6000_0_OR_NEWER
        throw new InvalidOperationException("Author export restricted to Unity 2022 for this receipt.");
#else
        AssetDatabase.ExportPackage(Vendor,Archive,ExportPackageOptions.Recurse);
        Check(File.Exists(Archive),"Native archive exists");
        Debug.Log("HPR_TERRAIN_EXPORT_PASS");
#endif
    }
}
#endif
