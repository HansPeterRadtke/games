// Private graphical acceptance fixture only; not shipped.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using HPR.TerrainBorders;

public static class TerrainBorderGuiQa
{
    static TerrainBorderWindow window;
    static Terrain a,b,c;
    static string output;
    static int stage;
    static double deadline,next;
    static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static T Get<T>(string name)=>(T)typeof(TerrainBorderWindow).GetField(name,Private).GetValue(window);
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
    static void Write(string name,string value)
    {using(var w=new StreamWriter(new FileStream(Path.Combine(output,name),FileMode.CreateNew,FileAccess.Write)))w.WriteLine(value);}
    static void Delay(int s){stage=s;next=EditorApplication.timeSinceStartup+1.25;window.Repaint();}
    static bool Clean()=>!SceneManager.GetActiveScene().isDirty&&!EditorUtility.IsDirty(a.terrainData)&&!EditorUtility.IsDirty(b.terrainData)&&!EditorUtility.IsDirty(c.terrainData);
    static void Select(Terrain first,Terrain second)
    {
        Selection.objects=new UnityEngine.Object[]{first.gameObject,second.gameObject};
        if(Selection.activeGameObject!=first.gameObject)
            Selection.objects=new UnityEngine.Object[]{second.gameObject,first.gameObject};
        Check(Selection.gameObjects.Length==2&&Selection.activeGameObject==first.gameObject,"Exact private two-object selection with active A.");
    }
    public static void Open()
    {
        output=Environment.GetEnvironmentVariable("HPR_TERRAIN_GUI_OUT")??"";
        Check(!Application.isBatchMode&&Directory.Exists(output)&&Directory.GetParent(Application.dataPath).FullName==
              Environment.GetEnvironmentVariable("HPR_TERRAIN_GUI_PROJECT"),"Exact isolated graphical project.");
        EditorSceneManager.OpenScene("Assets/HPRTerrainBorderInspector/Examples/BorderPractice.unity",OpenSceneMode.Single);
        a=GameObject.Find("Practice A").GetComponent<Terrain>();b=GameObject.Find("Practice B").GetComponent<Terrain>();c=GameObject.Find("Practice C").GetComponent<Terrain>();
        Check(Clean(),"Native sample is clean before GUI.");
        TerrainBorderWindow.Open();window=EditorWindow.GetWindow<TerrainBorderWindow>();
        window.position=new Rect(60,55,1320,1060);window.Focus();
        EditorGUIUtility.systemCopyBuffer="HPR_TERRAIN_PRIVATE_COPY_SENTINEL";
        deadline=EditorApplication.timeSinceStartup+480;Delay(0);
        EditorApplication.update+=Tick;
    }
    static void Tick()
    {
        try{
            Check(EditorApplication.timeSinceStartup<deadline,"GUI timeout");
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
            if(stage==0){Select(a,b);window.Focus();Delay(1);return;}
            if(stage==1)
            {
                Select(a,b);Check(Get<TerrainBorderReport>("report")==null&&Clean(),"No initial edits.");
                Write("ready.txt","Two actual scene objects selected; active A; no initial report.");stage=2;return;
            }
            if(stage==2&&Get<Terrain>("a")==a&&Get<Terrain>("b")==b)
            {Check(Clean()&&Get<TerrainBorderReport>("report")==null,"Use selection did not edit.");Delay(3);return;}
            if(stage==3){Write("selection-ready.txt","Actual Use selection assigned A and B.");stage=4;return;}
            if(stage==4&&Get<TerrainBorderReport>("report")!=null)
            {
                var r=Get<TerrainBorderReport>("report");
                Check(Clean()&&r.geometry.status=="FULL_EDGE_WITHIN_TOLERANCE"&&r.mixedResolution&&r.b.borderHoleCells==1,"Actual GUI mismatch diagnostics.");
                Check(r.heights!=null&&!r.heights.withinTolerance&&Math.Abs(r.heights.maxAbsolute-1.25)<.004&&Math.Abs(r.heights.maxAt-48.4375)<1e-7,"Actual GUI fine-grid peak.");
                Write("mismatch.json",JsonUtility.ToJson(r,true));Delay(5);return;
            }
            if(stage==5){Write("mismatch-ready.txt","Actual inspect click verified.");stage=6;return;}
            if(stage==6&&EditorGUIUtility.systemCopyBuffer!="HPR_TERRAIN_PRIVATE_COPY_SENTINEL")
            {
                Check(Clean()&&EditorGUIUtility.systemCopyBuffer==JsonUtility.ToJson(Get<TerrainBorderReport>("report"),true),"Actual copy exact JSON.");
                Write("copied.json",EditorGUIUtility.systemCopyBuffer);Delay(7);return;
            }
            if(stage==7)
            {
                Write("copy-ready.txt","Actual clipboard copy verified.");
                Selection.objects=new UnityEngine.Object[]{a.gameObject};window.Focus();Delay(20);return;
            }
            if(stage==20)
            {
                Check(Selection.gameObjects.Length==1&&Get<TerrainBorderReport>("report")!=null,"Old snapshot remains until explicit selection action.");
                Write("invalid-selection-ready.txt","One actual terrain selected; click Use selection to invalidate.");stage=21;return;
            }
            if(stage==21&&Get<TerrainBorderReport>("report")==null)
            {
                Check(Get<Terrain>("a")==null&&Get<Terrain>("b")==null&&!string.IsNullOrEmpty(Get<string>("error"))&&Clean(),"Invalid actual selection clears old inputs and report, no scene edits.");
                Delay(22);return;
            }
            if(stage==22){Write("invalid-view-ready.txt","Old report absent, both fields empty, explicit warning.");stage=23;return;}
            if(stage==23&&File.Exists(Path.Combine(output,"recover")))
            {Select(a,b);window.Focus();Delay(24);return;}
            if(stage==24){Write("recovery-selection-ready.txt","Two actual valid objects selected again.");stage=25;return;}
            if(stage==25&&Get<Terrain>("a")==a&&Get<Terrain>("b")==b)
            {
                Check(Get<TerrainBorderReport>("report")==null&&string.IsNullOrEmpty(Get<string>("error"))&&Clean(),"Valid selection clears warning but does not restore stale snapshot.");
                Write("recovery-ready.txt","Valid selection applied without stale report.");stage=26;return;
            }
            if(stage==26&&Get<TerrainBorderReport>("report")!=null)
            {
                var r=Get<TerrainBorderReport>("report");
                Check(r.heights!=null&&Math.Abs(r.heights.maxAbsolute-1.25)<.004&&Clean(),"Fresh inspect after invalid selection.");
                Check(JsonUtility.ToJson(r,true)!=File.ReadAllText(Path.Combine(output,"copied.json")).TrimEnd(),"New snapshot differs from prior copied report.");
                Write("recovered.json",JsonUtility.ToJson(r,true));Delay(27);return;
            }
            if(stage==27){Write("recovery-inspect-ready.txt","Fresh actual inspect verified after recovery.");stage=8;return;}
            if(stage==8&&Get<Terrain>("a")==b&&Get<Terrain>("b")==a)
            {
                Check(Get<Facing>("direction")==Facing.NegativeX&&Get<TerrainBorderReport>("report")==null&&Clean(),"Swap reverses facing and invalidates snapshot.");
                Delay(9);return;
            }
            if(stage==9){Write("swap-ready.txt","Actual swap changed only window state.");stage=10;return;}
            if(stage==10&&Get<TerrainBorderReport>("report")!=null)
            {
                var r=Get<TerrainBorderReport>("report");
                Check(Clean()&&r.heights!=null&&r.heights.signedAtMax< -1.24&&Math.Abs(r.heights.maxAbsolute-1.25)<.004,"Actual reverse compare.");
                Write("reversed.json",JsonUtility.ToJson(r,true));Delay(11);return;
            }
            if(stage==11)
            {
                Write("reverse-ready.txt","Actual reverse inspect verified.");
                window.position=new Rect(60,55,660,820);window.Focus();Delay(12);return;
            }
            if(stage==12){Write("narrow-ready.txt","Actual narrow window.");stage=13;return;}
            if(stage==13&&Get<Vector2>("scroll").y>120)
            {Check(Clean(),"Actual narrow scrolling is read-only.");Delay(14);return;}
            if(stage==14){Write("scroll-ready.txt","Actual narrow scrolling.");stage=15;return;}
            if(stage==15&&File.Exists(Path.Combine(output,"finish")))
            {Check(Clean(),"Final scene and data clean.");Write("result.txt","HPR_TERRAIN_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}
        }catch(Exception e){Debug.LogError("HPR_TERRAIN_GUI_FAIL "+e);EditorApplication.update-=Tick;EditorApplication.Exit(7);}
    }
}
#endif
