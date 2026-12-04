#if UNITY_EDITOR
// Private QA only. Synthetic assignments on actual engine properties,
// NOT a baked scene, a rendering comparison or physical lighting test.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HPR.LightmapBindingCompare;
using Object=UnityEngine.Object;

public static class HprLightmapBindingNativeQa
{
    const string Root="Assets/HPRLightmapBindingCompare";
    static string Output=>Environment.GetEnvironmentVariable("HPR_LIGHTMAP_QA_OUT");
    static Renderer a,b;
    static Texture2D texA,texB,transient;
    static Snapshot baseline;
    static LightmapBindingWindow window;
    static double deadline,phase;
    static int stage;
    static int selectionChanges,selectionAttempts;
    static Dictionary<string,string> clickStart;
    static readonly Vector4 Offset=new Vector4(.5f,.5f,.125f,.25f);
    static void Check(bool v,string why){if(!v)throw new InvalidOperationException(why);}
    static void Scope()
    {
        Check(Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-lightmap-beee77b8-urp/",StringComparison.Ordinal)
            &&Directory.Exists(Output)&&Output.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/wave216-CALTASK_beee77b87c1da878ec75/",StringComparison.Ordinal),"private fixture only");
    }
    static void Mark(string name,string detail="")
    {
        File.AppendAllText(Path.Combine(Output,"lightmap-cases.txt"),name+" | "+detail+"\n");
        Debug.Log("HPR_LIGHTMAP_QA "+name+" "+detail);
    }
    static void Active()
    {
        Check(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset,
            "actual active URP asset required");
    }
    public static void PreparePipeline()
    {
        Scope();Check(Application.isBatchMode,"private batch setup only");
        const string folder="Assets/HprPrivateUrpLightmapQA";
        Check(!AssetDatabase.IsValidFolder(folder),"fresh pipeline fixture");
        AssetDatabase.CreateFolder("Assets","HprPrivateUrpLightmapQA");
        var data=ScriptableObject.CreateInstance<UniversalRendererData>();
        AssetDatabase.CreateAsset(data,folder+"/Renderer.asset");
        var pipeline=UniversalRenderPipelineAsset.Create(data);
        AssetDatabase.CreateAsset(pipeline,folder+"/Pipeline.asset");
        AssetDatabase.SaveAssets();
        GraphicsSettings.defaultRenderPipeline=pipeline;
        QualitySettings.renderPipeline=null;
        Active();AssetDatabase.SaveAssets();
        Write("PIPELINE_PREPARED.txt",GraphicsSettings.currentRenderPipeline.GetType().FullName);
    }
    static Texture2D Texture(string name,Color color)
    {
        var t=new Texture2D(4,4,TextureFormat.RGBA32,false,true);
        t.SetPixels(Enumerable.Repeat(color,16).ToArray());t.Apply();
        t.name=name;AssetDatabase.CreateAsset(t,"Assets/"+name+".asset");
        return t;
    }
    static LightmapData Map(Texture2D t)=>new LightmapData{lightmapColor=t};
    static void Assign(LightmapData[] maps,int ai,int bi,Vector4 offset)
    {
        Active();LightmapSettings.lightmapsMode=LightmapsMode.NonDirectional;
        LightmapSettings.lightmaps=maps;
        a.lightmapIndex=ai;b.lightmapIndex=bi;
        a.lightmapScaleOffset=offset;b.lightmapScaleOffset=Offset;
        Check(a.lightmapIndex==ai||ai==-1&&a.lightmapIndex==65535,"actual renderer index expected "+ai+" got "+a.lightmapIndex);
        Check(a.lightmapScaleOffset==offset,"actual renderer atlas transform");
        Check(LightmapSettings.lightmaps.Length==maps.Length,"actual loaded array count");
        Check(!a.gameObject.scene.isDirty,"fixture assignment dirtied scene; no saved-identity inference");
    }
    static Snapshot Take(params Renderer[] r)=>LightmapBindingProbe.Capture(r,"Private selected renderers");
    static Binding One(Snapshot s)
    {Check(s.rows.Count==1&&!s.partial,"exact single capture; rows="+s.rows.Count+" partial="+s.partial+" current selection="+SelectionDescription());return s.rows[0];}
    static void State(string name,Snapshot s,string expected)
    {
        var x=One(s);Check(x.state==expected,name+": "+x.state+" "+x.detail);
        Mark(name,x.state+" index "+x.index+" | "+x.detail);
    }
    static void Difference(string name,Snapshot left,Snapshot right,string expected)
    {
        var rows=LightmapBindingProbe.Compare(left,right);
        Check(rows.Count==1&&rows[0].state==expected,name+": "+string.Join(",",rows.Select(r=>r.state)));
        Mark(name,rows[0].state+" | "+rows[0].explanation);
    }
    static string SelectionDescription()=>string.Join(",",Selection.gameObjects.Select(g=>g==null?"null":g.name+"#"+GlobalObjectId.GetGlobalObjectIdSlow(g).ToString()+" renderers="+g.GetComponents<Renderer>().Length));
    static bool CorrectSelection()=>Selection.gameObjects.Length==1&&Selection.gameObjects[0]==a.gameObject;
    static void SelectionChanged(){selectionChanges++;Mark("native selection event",SelectionDescription());}
    static void Prepare()
    {
        Scope();Active();Check(!File.Exists(Path.Combine(Output,"lightmap-cases.txt")),"fresh fixture");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var first=new GameObject("QA wall A");a=first.AddComponent<MeshRenderer>();
        var second=new GameObject("QA wall B");b=second.AddComponent<MeshRenderer>();
        texA=Texture("HprPrivateLightA",Color.red);
        texB=Texture("HprPrivateLightB",Color.blue);
        Check(EditorSceneManager.SaveScene(scene,"Assets/HprPrivateLightmapQa.unity"),"saved private scene");
        AssetDatabase.SaveAssets();
        Check(!scene.isDirty,"saved scene clean");
        var key=GlobalObjectId.GetGlobalObjectIdSlow(a);
        Check(key.identifierType==2&&key.targetObjectId!=0,"actual saved identity "+key);
        Assign(new[]{Map(texA),Map(texB)},0,1,Offset);
        baseline=Take(a);State("persistent texture baseline",baseline,"Bound");
        Check(One(baseline).id==key.ToString(),"exact saved object identity");
        Check(One(baseline).color.Contains("Assets/HprPrivateLightA.asset"),"exact persistent color identity");
        State("duplicate selected component deduplicated",Take(a,a),"Bound");
        Difference("unchanged",baseline,Take(a),"Same binding");
        Assign(new[]{Map(texB),Map(texA)},1,0,Offset);
        var remap=Take(a);State("real remapped index",remap,"Bound");
        Check(One(remap).index==1&&One(baseline).color==One(remap).color,"actual persistent texture held across reordering");
        Difference("index changed but binding same",baseline,remap,"Index remapped");
        Assign(new[]{Map(texA),Map(texB)},1,0,Offset);
        Difference("different saved color at same index",baseline,Take(a),"Binding changed");
        Assign(new[]{Map(texA),Map(texB)},0,1,new Vector4(.5f,.5f,.25f,.25f));
        Difference("different atlas transform",baseline,Take(a),"Binding changed");
        Assign(new[]{Map(texA),Map(texB)},-1,1,Offset);
        State("unassigned renderer",Take(a),"Unassigned");
        Difference("assignment removed",baseline,Take(a),"Assignment state changed");
        Assign(new[]{Map(texA),Map(texB)},0,1,Offset);
        Difference("empty capture not comparable",baseline,Take(),"Not comparable");
        var distinct=LightmapBindingProbe.Compare(baseline,Take(b));
        Check(distinct.Count==2&&distinct[0].state=="Not selected now"&&distinct[1].state=="Newly selected","distinct saved renderer correspondence");
        Mark("selection identity", "Not selected now / Newly selected");
        transient=new Texture2D(4,4);
        Assign(new[]{Map(transient),Map(texB)},0,1,Offset);
        State("transient color",Take(a),"Unresolved");
        Difference("transient cannot establish equality",baseline,Take(a),"Unresolved");
        Assign(new[]{Map(texA),Map(texB)},0,1,Offset);
        EditorSceneManager.MarkSceneDirty(scene);
        State("dirty scene refusal",Take(a),"Unresolved");
        Check(EditorSceneManager.SaveScene(scene),"save private fixture");
        Assign(new[]{Map(texA),Map(texB)},0,1,Offset);
        baseline=Take(a);State("clean scene after save",baseline,"Bound");
        // Preserve actual saved scene and both asset files. The GUI uses the same
        // live engine objects, not a fabricated report or direct product method call.
        window=LightmapBindingWindow.Open();
        window.position=new Rect(40,40,1040,850);window.Focus();window.Repaint();
        stage=-1;phase=EditorApplication.timeSinceStartup;deadline=phase+100;
        Selection.selectionChanged+=SelectionChanged;
        EditorApplication.update+=Tick;
    }
    static Dictionary<string,string> ScopeHashes()
    {
        string[] paths={"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/GraphicsSettings.asset",
            "ProjectSettings/QualitySettings.asset","Assets/HprPrivateUrpLightmapQA/Pipeline.asset",
            "Assets/HprPrivateUrpLightmapQA/Renderer.asset","Assets/HprPrivateLightA.asset","Assets/HprPrivateLightB.asset",
            "Assets/HprPrivateLightmapQa.unity","Assets/HprPrivateLightmapQa.unity.meta"};
        var d=new Dictionary<string,string>();
        foreach(var path in paths)
            using(var f=File.OpenRead(path))using(var h=SHA256.Create())
                d.Add(path,BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant());
        return d;
    }
    static void WriteHashes(string name,Dictionary<string,string> d)
    {Write(name,string.Join("\n",d.Select(x=>x.Value+"  "+x.Key)));}
    public static void Resume()
    {
        try {
            Scope();Active();Check(!Application.isBatchMode,"actual graphical editor");
            Check(!File.Exists(Path.Combine(Output,"lightmap-cases.txt")),"fresh result folder");
            EditorSceneManager.OpenScene("Assets/HprPrivateLightmapQa.unity",OpenSceneMode.Single);
            a=GameObject.Find("QA wall A")?.GetComponent<MeshRenderer>();
            b=GameObject.Find("QA wall B")?.GetComponent<MeshRenderer>();
            texA=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/HprPrivateLightA.asset");
            texB=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/HprPrivateLightB.asset");
            Check(a!=null&&b!=null&&texA!=null&&texB!=null&&!a.gameObject.scene.isDirty,"exact saved fixture reopened");
            Assign(new[]{Map(texA),Map(texB)},0,1,Offset);
            baseline=Take(a);State("reopened saved URP fixture",baseline,"Bound");
            Assign(new[]{Map(texB),Map(texA)},1,0,Offset);
            Difference("reopened actual remap",baseline,Take(a),"Index remapped");
            Assign(new[]{Map(texA),Map(texB)},0,1,Offset);
            window=LightmapBindingWindow.Open();window.position=new Rect(40,40,1040,850);window.Focus();
            stage=-1;phase=EditorApplication.timeSinceStartup;deadline=phase+160;
            Selection.selectionChanged+=SelectionChanged;EditorApplication.update+=Tick;
        }catch(Exception e){Fail(e);}
    }
    public static void Start()
    {
        try{Check(!Application.isBatchMode,"actual graphical editor");Prepare();}
        catch(Exception ex){Fail(ex);}
    }
    static Snapshot Captured(string name)=>(Snapshot)typeof(LightmapBindingWindow).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(window);
    static void Write(string name,string text)
    {using(var f=new FileStream(Path.Combine(Output,name),FileMode.CreateNew))using(var w=new StreamWriter(f))w.WriteLine(text);}
    static void Tick()
    {
        try
        {
            Active();Check((window!=null||stage==4)&&EditorApplication.timeSinceStartup<deadline,"native GUI timeout stage "+stage);
            if(stage==-1&&EditorApplication.timeSinceStartup-phase>12&&!EditorApplication.isUpdating&&!EditorApplication.isCompiling)
            {
                Mark("native selection after settled layout",SelectionDescription());
                Check(window!=null&&a!=null&&Captured("baseline")==null,"live fresh window and fixture");
                Check(++selectionAttempts<=3,"layout repeatedly clears selection");
                Selection.objects=new Object[]{a.gameObject};
                Check(CorrectSelection(),"explicit native selection not retained immediately");
                Mark("explicit native selection before readiness",SelectionDescription());
                phase=EditorApplication.timeSinceStartup;stage=0;
            }
            else if(stage==0)
            {
                if(!CorrectSelection())
                {
                    Mark("selection cleared during startup; no click attempted",SelectionDescription());
                    phase=EditorApplication.timeSinceStartup;stage=-1;
                }
                else if(EditorApplication.timeSinceStartup-phase>3&&!EditorApplication.isUpdating&&!EditorApplication.isCompiling)
                {
                    Check(Captured("baseline")==null,"no stale capture");
                    Mark("stable selection before click",SelectionDescription());
                    clickStart=ScopeHashes();WriteHashes("click-scope-before.sha256",clickStart);
                    Write("READY.txt",Application.unityVersion);stage=1;
                }
            }
            else if(stage==1&&Captured("baseline")!=null)
            {
                Mark("selection at actual baseline capture",SelectionDescription());
                Check(CorrectSelection(),"selection changed during baseline click: "+SelectionDescription());
                var captured=Captured("baseline");Check(One(captured).state=="Bound"&&One(captured).id==One(baseline).id,"real baseline click");
                Mark("actual baseline GUI click","Bound");
                Assign(new[]{Map(texB),Map(texA)},1,0,Offset);
                Write("BASELINE_PASS.txt","Actual GUI baseline captured");stage=2;
            }
            else if(stage==2&&Captured("current")!=null)
            {
                Mark("selection at actual comparison capture",SelectionDescription());
                Check(CorrectSelection(),"selection changed during comparison click: "+SelectionDescription());
                Difference("actual comparison GUI click",Captured("baseline"),Captured("current"),"Index remapped");
                Check(One(Captured("current")).index==1,"actual current index");
                window.Repaint();Write("COMPARE_PASS.txt","Index remapped");stage=3;
            }
            else if(stage==3&&File.Exists(Path.Combine(Output,"FINISH.go")))
            {
                // Both actual clicked snapshots must disappear when this
                // window is closed and another instance is created.
                Check(Captured("baseline")!=null&&Captured("current")!=null,"captures exist before close");
                var after=ScopeHashes();WriteHashes("click-scope-after.sha256",after);
                Check(clickStart!=null&&clickStart.Count==after.Count&&clickStart.All(x=>after[x.Key]==x.Value),"actual captured fixture/settings changed during GUI observation");
                Mark("exact click-boundary scene, texture, pipeline and settings bytes preserved");
                window.Close();window=null;phase=EditorApplication.timeSinceStartup;stage=4;
            }
            else if(stage==4&&EditorApplication.timeSinceStartup-phase>.5)
            {
                window=LightmapBindingWindow.Open();window.Repaint();
                Check(Captured("baseline")==null&&Captured("current")==null,"reopened window does not inherit snapshots");
                Mark("window close and reopen","both captures cleared");
                Mark("active native pipeline",GraphicsSettings.currentRenderPipeline.GetType().FullName);
                Mark("HPR_LIGHTMAP_NATIVE_GUI_PASS","real saved renderer and two actual GUI clicks; fresh reopened window");
                EditorApplication.update-=Tick;Selection.selectionChanged-=SelectionChanged;
                LightmapSettings.lightmaps=Array.Empty<LightmapData>();if(transient!=null)Object.DestroyImmediate(transient);
                EditorApplication.Exit(0);
            }
        }
        catch(Exception ex){Fail(ex);}
    }
    static void Fail(Exception ex)
    {
        EditorApplication.update-=Tick;Selection.selectionChanged-=SelectionChanged;Debug.LogError("HPR_LIGHTMAP_QA_FAIL "+ex);
        if(Directory.Exists(Output))File.WriteAllText(Path.Combine(Output,"FAIL.txt"),ex.ToString());
        EditorApplication.Exit(9);
    }
}
#endif
