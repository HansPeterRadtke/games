#if UNITY_EDITOR
// Private QA only. Synthetic assignments on actual engine properties,
// NOT a baked scene, a rendering comparison or physical lighting test.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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
    static int selectionChanges;
    static readonly Vector4 Offset=new Vector4(.5f,.5f,.125f,.25f);
    static void Check(bool v,string why){if(!v)throw new InvalidOperationException(why);}
    static void Scope()
    {
        Check(Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-lightmap-ec736988-",StringComparison.Ordinal)
            &&Directory.Exists(Output)&&Output.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/wave215-CALTASK_5d88d2f9d007f96db920/",StringComparison.Ordinal),"private fixture only");
    }
    static void Mark(string name,string detail="")
    {
        File.AppendAllText(Path.Combine(Output,"lightmap-cases.txt"),name+" | "+detail+"\n");
        Debug.Log("HPR_LIGHTMAP_QA "+name+" "+detail);
    }
    public static void Export()
    {
        Scope();string p=Path.Combine(Output,"HPR_Lightmap_Binding_Compare_PRIVATE.unitypackage");
        Check(!File.Exists(p),"create-only export");
        AssetDatabase.ExportPackage(Root,p,ExportPackageOptions.Recurse);
        Check(new FileInfo(p).Length>1000,"native package");
        Debug.Log("HPR_LIGHTMAP_AUTHOR_PASS");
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
        LightmapSettings.lightmapsMode=LightmapsMode.NonDirectional;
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
        Scope();Check(!File.Exists(Path.Combine(Output,"lightmap-cases.txt")),"fresh fixture");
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
            Check((window!=null||stage==4)&&EditorApplication.timeSinceStartup<deadline,"native GUI timeout stage "+stage);
            if(stage==-1&&EditorApplication.timeSinceStartup-phase>4)
            {
                Mark("selection after native layout startup",SelectionDescription());
                Check(window!=null&&a!=null,"live window and fixture");
                Check(Captured("baseline")==null,"fresh editor window");
                // Select once after the editor has completed its startup layout.
                // No reassignment after readiness or during the actual clicks.
                Selection.objects=new Object[]{a.gameObject};
                Check(CorrectSelection(),"explicit native selection not retained immediately");
                Mark("explicit native selection",SelectionDescription());
                phase=EditorApplication.timeSinceStartup;stage=0;
            }
            else if(stage==0&&EditorApplication.timeSinceStartup-phase>2)
            {
                Check(Captured("baseline")==null&&CorrectSelection(),"selection changed before ready: "+SelectionDescription());
                Mark("stable selection before click",SelectionDescription());
                Write("READY.txt",Application.unityVersion);stage=1;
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
                window.Close();window=null;phase=EditorApplication.timeSinceStartup;stage=4;
            }
            else if(stage==4&&EditorApplication.timeSinceStartup-phase>.5)
            {
                window=LightmapBindingWindow.Open();window.Repaint();
                Check(Captured("baseline")==null&&Captured("current")==null,"reopened window does not inherit snapshots");
                Mark("window close and reopen","both captures cleared");
                Mark("HPR_LIGHTMAP_NATIVE_GUI_PASS","real saved renderer and two actual GUI clicks; fresh reopened window");
                EditorApplication.update-=Tick;Selection.selectionChanged-=SelectionChanged;
                LightmapSettings.lightmaps=Array.Empty<LightmapData>();Object.DestroyImmediate(transient);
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
