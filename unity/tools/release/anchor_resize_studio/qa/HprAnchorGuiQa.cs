// Private real graphical acceptance fixture. Never include in buyer Assets.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using HPR.AnchorResizeStudio;

public static class HprAnchorGuiQa
{
    static string output;
    static HprAnchorResizeWindow window;
    static RectTransform parent,child;
    static SceneSnapshot source;
    static int stage;static double next,deadline;
    static string lastDiagnostic;
    static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    const string Sentinel="HPR_ANCHOR_PRIVATE_CLIPBOARD_SENTINEL";
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
    static void Write(string file,string body)
    {using(var w=new StreamWriter(new FileStream(Path.Combine(output,file),FileMode.CreateNew,FileAccess.Write)))w.WriteLine(body);}
    static T Get<T>(string n)=>(T)typeof(HprAnchorResizeWindow).GetField(n,Flags).GetValue(window);
    static void Delay(int s){stage=s;next=EditorApplication.timeSinceStartup+1.5;window.Repaint();}
    static void Preview(AnchorComparison a)
    {
        Check(a!=null&&a.cases.Length==3,"Actual preview exists.");
        Check(a.cases[0].before.min.Same(new Pair(720,440))&&a.cases[0].before.max.Same(new Pair(950,560))&&
              a.cases[0].proposed.min.Same(a.cases[0].before.min)&&a.cases[0].proposed.max.Same(a.cases[0].before.max),"Reference geometry exact.");
        Check(a.cases[1].beforeStatus=="Outside parent"&&a.cases[1].proposedStatus=="Within parent","Actual compact preview statuses.");
    }
    public static void Open()
    {
        output=Environment.GetEnvironmentVariable("HPR_ANCHOR_GUI_OUT")??"";
        Check(!Application.isBatchMode&&Directory.Exists(output)&&Directory.GetParent(Application.dataPath).FullName==Environment.GetEnvironmentVariable("HPR_ANCHOR_GUI_PROJECT"),"Exact private graphical buyer only.");
        parent=new GameObject("Private teaching parent",typeof(RectTransform)).GetComponent<RectTransform>();
        parent.sizeDelta=new Vector2(1000,600);
        child=new GameObject("Teaching rectangle",typeof(RectTransform)).GetComponent<RectTransform>();
        child.SetParent(parent,false);child.anchorMin=child.anchorMax=new Vector2(.5f,.5f);child.pivot=new Vector2(.5f,.5f);
        child.sizeDelta=new Vector2(230,120);child.anchoredPosition=new Vector2(335,200);
        parent.ForceUpdateRectTransforms();child.ForceUpdateRectTransforms();
        source=AnchorScene.Capture(child);Selection.activeGameObject=child.gameObject;
        HprAnchorResizeWindow.Open();window=EditorWindow.GetWindow<HprAnchorResizeWindow>();
        window.position=new Rect(60,55,1320,1060);window.Focus();
        EditorGUIUtility.systemCopyBuffer=Sentinel;
        deadline=EditorApplication.timeSinceStartup+720;Delay(0);
        EditorApplication.update+=Tick;
    }
    static void Tick()
    {
        try
        {
            Check(EditorApplication.timeSinceStartup<deadline,"Native graphical timeout.");
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
            if(stage==0)
            {
                Check(Get<SceneSnapshot>("captured")==null,"Teaching preview never captures automatically.");Preview(Get<AnchorComparison>("report"));
                Selection.activeGameObject=child.gameObject;window.Focus();
                Check(Selection.objects.Length==1&&Selection.activeTransform==child,"Exact private source selection.");
                Write("example-ready.txt","Actual teaching example window with exact source selected.");stage=1;return;
            }
            if(stage==1)
            {
                string diagnostic="selection="+Selection.objects.Length+" target="+(Selection.activeTransform==child)+
                    " windowFocus="+(EditorWindow.focusedWindow==window)+" error="+Get<string>("error")+" notice="+Get<string>("notice");
                if(diagnostic!=lastDiagnostic){File.AppendAllText(Path.Combine(output,"capture-diagnostic.txt"),diagnostic+Environment.NewLine);lastDiagnostic=diagnostic;}
            }
            if(stage==1&&Get<SceneSnapshot>("captured")!=null)
            {
                Check(Get<SceneSnapshot>("captured").target==child&&AnchorScene.Capture(child).state.Same(source.state),"Actual capture is read-only.");
                Delay(2);return;
            }
            if(stage==2)
            {
                Preview(Get<AnchorComparison>("report"));
                Write("captured-report.json",JsonUtility.ToJson(Get<AnchorComparison>("report"),true));stage=3;return;
            }
            if(stage==3&&EditorGUIUtility.systemCopyBuffer!=Sentinel)
            {
                string text=EditorGUIUtility.systemCopyBuffer;
                Check(text==JsonUtility.ToJson(Get<AnchorComparison>("report"),true),"Actual copy exports complete comparison.");
                Write("copied-report.json",text);Delay(4);return;
            }
            if(stage==4){Write("copy-ready.txt","Explicit clipboard copy exact.");stage=5;return;}
            if(stage==5&&child.anchorMin.x==1&&child.anchorMax.y==1)
            {
                var current=AnchorScene.Capture(child);
                Check(current.state.anchorMin.Same(new Pair(1,1))&&current.state.anchorMax.Same(new Pair(1,1))&&
                      AnchorScene.NearBox(current.observed,source.observed),"Actual click and confirmation preserve reference geometry.");
                Write("applied-state.json",JsonUtility.ToJson(current.state,true));Delay(6);return;
            }
            if(stage==6){Write("applied-ready.txt","Actual explicit anchor edit verified.");stage=7;return;}
            if(stage==7&&AnchorScene.Capture(child).state.Same(source.state))
            {
                Check(AnchorScene.NearBox(AnchorScene.Capture(child).observed,source.observed),"Actual keyboard Undo preserves geometry.");
                Write("undo-state.json",JsonUtility.ToJson(AnchorScene.Capture(child).state,true));
                window.position=new Rect(60,55,660,820);window.Focus();Delay(8);return;
            }
            if(stage==8)
            {
                Check(window.position.width>=660&&window.position.width<=665&&!AnchorScene.IsCurrent(Get<SceneSnapshot>("captured"),out _),"Actual narrow window and stale capture after Undo.");
                Write("narrow-ready.txt","660-wide actual window, stale capture refused.");stage=9;return;
            }
            if(stage==9&&AnchorScene.IsCurrent(Get<SceneSnapshot>("captured"),out _))
            {Preview(Get<AnchorComparison>("report"));Delay(10);return;}
            if(stage==10){Write("recapture-ready.txt","Actual recapture after Undo.");stage=11;return;}
            if(stage==11&&Get<Vector2>("scroll").y>120)
            {Check(AnchorScene.Capture(child).state.Same(source.state),"Scrolling is read-only.");Delay(12);return;}
            if(stage==12){Write("scroll-ready.txt","Actual narrow scrolling.");stage=13;return;}
            if(stage==13&&File.Exists(Path.Combine(output,"finish")))
            {Write("result.txt","HPR_ANCHOR_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}
        }
        catch(Exception e){Debug.LogError("HPR_ANCHOR_GUI_FAIL "+e);EditorApplication.update-=Tick;EditorApplication.Exit(7);}
    }
}
#endif
