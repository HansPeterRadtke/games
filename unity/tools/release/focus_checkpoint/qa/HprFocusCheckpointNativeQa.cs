#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using HPR.FocusCheckpoint;

[InitializeOnLoad]
public static class HprFocusCheckpointNativeQa
{
    const string Flag="HprFocusCheckpointQa.Running";
    const string Out="HprFocusCheckpointQa.Out";
    const string ExitCode="HprFocusCheckpointQa.ExitCode";
    const string Root="Assets/HPRFocusCheckpoint";
    static double deadline,phaseStart;
    static int stage;
    static UIDocument doc,otherDoc;
    static Button a,b,duplicate,replacement,other;
    static VisualElement hide,zero;
    static int focusIn;
    static FocusCheckpointWindow window;
    static string Output=>SessionState.GetString(Out,"");
    static void Check(bool v,string why){if(!v)throw new InvalidOperationException(why);}
    static void Scope()
    {
        Check(Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-focus-checkpoint-3538f5a2-",StringComparison.Ordinal)
            &&Directory.Exists(Output)&&Output.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/wave207-CALTASK_3538f5a25c0644a715bb/",StringComparison.Ordinal),"private fixture only");
    }
    static void Mark(string name,string text="")
    {File.AppendAllText(Path.Combine(Output,"focus-cases.txt"),name+" | "+text+"\n");Debug.Log("HPR_FOCUS_QA "+name+" "+text);}
    static void Expect(string name,Observation r,Verdict v)
    {Check(r.verdict==v,name+": expected "+v+", actual "+r.verdict+" "+r.detail+" "+r.actual);Mark(name,r.verdict+" | "+r.actual+" | "+r.detail);}
    public static void Export()
    {
        SessionState.SetString(Out,Environment.GetEnvironmentVariable("HPR_FOCUS_QA_OUT"));
        Scope();string p=Path.Combine(Output,"HPR_Focus_Checkpoints_PRIVATE.unitypackage");
        Check(!File.Exists(p),"create-only export");
        AssetDatabase.ExportPackage(Root,p,ExportPackageOptions.Recurse);
        Check(new FileInfo(p).Length>1000,"native package");Debug.Log("HPR_FOCUS_AUTHOR_PASS");
    }
    static HprFocusCheckpointNativeQa()
    {
        if(SessionState.GetInt(ExitCode,-1)>=0)EditorApplication.update+=ExitWhenReady;
        else if(SessionState.GetBool(Flag,false))
        {EditorApplication.update-=Tick;EditorApplication.update+=Tick;deadline=EditorApplication.timeSinceStartup+120;}
    }
    public static void Start()
    {
        SessionState.SetString(Out,Environment.GetEnvironmentVariable("HPR_FOCUS_QA_OUT"));
        Scope();Check(!Application.isBatchMode,"real graphical editor required");
        Check(!File.Exists(Path.Combine(Output,"focus-cases.txt")),"fresh fixture");
        Expect("detached root",FocusCheckpointProbe.InspectRoot(new VisualElement(),"button"),Verdict.NotReady);
        Expect("invalid name",FocusCheckpointProbe.InspectRoot(new VisualElement(),""),Verdict.Invalid);
        Expect("missing document",FocusCheckpointProbe.Inspect(null,"button"),Verdict.NotReady);
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        new GameObject("QA Camera").AddComponent<Camera>();
        var panel=ScriptableObject.CreateInstance<PanelSettings>();
        AssetDatabase.CreateAsset(panel,"Assets/HprPrivateFocusPanel.asset");
        var first=new GameObject("Focus checkpoint QA document").AddComponent<UIDocument>();first.panelSettings=panel;
        var second=new GameObject("Other document QA").AddComponent<UIDocument>();second.panelSettings=panel;
        Check(EditorSceneManager.SaveScene(scene,"Assets/HprPrivateFocusQa.unity"),"saved private fixture scene");
        AssetDatabase.SaveAssets();
        SessionState.SetInt(ExitCode,-1);
        SessionState.SetBool(Flag,true);
        EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        deadline=EditorApplication.timeSinceStartup+100;
        EditorApplication.isPlaying=true;
    }
    static Button Button(string name,string label)
    {
        var b=new Button{ name=name,text=label,focusable=true };
        b.style.width=220;b.style.height=44;b.style.marginTop=8;
        b.style.backgroundColor=new Color(.18f,.31f,.42f,1);b.style.color=Color.white;
        return b;
    }
    static void Next()
    {stage++;phaseStart=EditorApplication.timeSinceStartup;}
    static bool Waited(double seconds=.45)=>EditorApplication.timeSinceStartup-phaseStart>seconds;
    static VisualElement Focused()=>doc.rootVisualElement.panel.focusController.focusedElement as VisualElement;
    static Observation Sample(string expected,bool none=false,bool descendants=false)
        =>FocusCheckpointProbe.Inspect(doc,expected,none,descendants);
    static void FocusGameView()
    {
        var type=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        Check(type!=null,"native GameView unavailable");
        EditorWindow.GetWindow(type).Focus();
    }
    static void Finish(int code)
    {
        SessionState.SetBool(Flag,false);SessionState.SetInt(ExitCode,code);EditorApplication.update-=Tick;
        EditorApplication.update-=ExitWhenReady;EditorApplication.update+=ExitWhenReady;
        if(EditorApplication.isPlaying)EditorApplication.isPlaying=false;
    }
    static void ExitWhenReady()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        int code=SessionState.GetInt(ExitCode,-1);if(code<0)return;
        SessionState.SetInt(ExitCode,-1);EditorApplication.update-=ExitWhenReady;
        EditorApplication.delayCall+=()=>EditorApplication.Exit(code);
    }
    static void Tick()
    {
        try
        {
            if(!SessionState.GetBool(Flag,false)){EditorApplication.update-=Tick;return;}
            Check(EditorApplication.timeSinceStartup<deadline,"native play mode test timeout stage "+stage);
            if(!EditorApplication.isPlaying)return;
            if(stage==0)
            {
                doc=GameObject.Find("Focus checkpoint QA document")?.GetComponent<UIDocument>();
                otherDoc=GameObject.Find("Other document QA")?.GetComponent<UIDocument>();
                if(doc==null||otherDoc==null||doc.rootVisualElement?.panel==null||otherDoc.rootVisualElement?.panel==null)return;
                FocusGameView();
                var root=doc.rootVisualElement;
                root.style.paddingLeft=40;root.style.paddingTop=40;
                a=Button("continue","Continue");b=Button("settings","Settings");
                hide=new VisualElement{name="hidden-container"};hide.style.height=60;
                hide.Add(Button("hidden","Hidden"));hide.style.display=DisplayStyle.None;
                root.Add(a);root.Add(b);root.Add(hide);
                duplicate=Button("duplicate","First duplicate");root.Add(duplicate);root.Add(Button("duplicate","Second duplicate"));
                other=Button("other","Other panel document");otherDoc.rootVisualElement.Add(other);
                a.RegisterCallback<FocusInEvent>(_=>focusIn++);
                Next();
            }
            else if(stage==1&&Waited())
            {
                if(a.worldBound.width<=0||float.IsNaN(a.worldBound.width))return;
                Expect("duplicate exact name",Sample("duplicate"),Verdict.Ambiguous);
                Expect("missing named control",Sample("absent"),Verdict.Unavailable);
                Expect("hidden ancestor",Sample("hidden"),Verdict.Unavailable);
                a.Focus();Next();
            }
            else if(stage==2&&Waited())
            {
                Check(ReferenceEquals(Focused(),a)&&focusIn>0,"real FocusIn and panel focus");
                Expect("actual matching focus",Sample("continue"),Verdict.Match);
                Expect("different focus",Sample("settings"),Verdict.Mismatch);
                Expect("expected no focus negative",Sample("",true),Verdict.Mismatch);
                b.SetEnabled(false);Next();
            }
            else if(stage==3&&Waited())
            {
                Expect("disabled control",Sample("settings"),Verdict.Unavailable);
                b.SetEnabled(true);other.Focus();Next();
            }
            else if(stage==4&&Waited())
            {
                Check(ReferenceEquals(Focused(),other),"focus in separate document sharing panel");
                var r=Sample("continue");Expect("focus outside selected document",r,Verdict.Mismatch);
                Check(r.actual=="(focus outside selected document)","outside scope label");
                a.RemoveFromHierarchy();replacement=Button("continue","Continue rebuilt");doc.rootVisualElement.Add(replacement);Next();
            }
            else if(stage==5&&Waited())
            {replacement.Focus();Next();}
            else if(stage==6&&Waited())
            {
                Check(!ReferenceEquals(replacement,a)&&ReferenceEquals(Focused(),replacement),"actual rebuilt control focus");
                Expect("recreated named control",Sample("continue"),Verdict.Match);
                replacement.Blur();Next();
            }
            else if(stage==7&&Waited())
            {
                Check(Focused()==null,"real no panel focus");Expect("no panel focus",Sample("",true),Verdict.Match);
                zero=new VisualElement{name="zero",focusable=true};
                zero.style.width=0;zero.style.height=0;zero.style.minWidth=0;zero.style.minHeight=0;zero.style.maxWidth=0;zero.style.maxHeight=0;zero.style.flexGrow=0;zero.style.flexShrink=0;zero.style.alignSelf=Align.FlexStart;
                doc.rootVisualElement.Add(zero);
                Next();
            }
            else if(stage==8&&Waited())
            {
                Mark("zero fixture actual layout",zero.worldBound.ToString()+" / layout "+zero.layout.ToString());
                Check(zero.worldBound.width<=0||zero.worldBound.height<=0||float.IsNaN(zero.worldBound.width)||float.IsNaN(zero.worldBound.height),"zero fixture has positive layout; no negative conclusion");
                Expect("zero layout",Sample("zero"),Verdict.NotReady);
                // Open the actual product window in real Play Mode. Driver captures actual
                // visible window; private fixture sets only its initial selected inputs.
                window=FocusCheckpointWindow.Open();window.position=new Rect(40,40,1040,850);window.Focus();
                var f=typeof(FocusCheckpointWindow);
                f.GetField("document",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(window,doc);
                f.GetField("expected",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(window,"continue");
                f.GetField("scenario",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(window,"Return to rebuilt menu");
                window.Repaint();Next();
            }
            else if(stage==9&&Waited(1.0))
            {
                File.WriteAllText(Path.Combine(Output,"GUI_READY.txt"),Application.unityVersion+"\n");Next();
            }
            else if(stage==10)
            {
                // Real GUI driver clicks the product's Arm button. No method call from QA.
                var f=typeof(FocusCheckpointWindow);
                bool armed=(bool)f.GetField("armed",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(window);
                if(!armed)return;
                FocusGameView();replacement.Focus();Next();
            }
            else if(stage==11)
            {
                var f=typeof(FocusCheckpointWindow);
                bool armed=(bool)f.GetField("armed",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(window);
                if(armed)return;
                var list=(System.Collections.IList)f.GetField("rows",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(window);
                Check(list.Count==1,"one actual armed checkpoint");
                object row=list[0];var result=(Observation)row.GetType().GetField("result").GetValue(row);
                Expect("actual armed UI checkpoint",result,Verdict.Match);
                window.Focus();window.Repaint();Next();
            }
            else if(stage==12&&Waited(1))
            {File.WriteAllText(Path.Combine(Output,"GUI_RESULT_READY.txt"),"MATCH\n");Next();}
            else if(stage==13&&File.Exists(Path.Combine(Output,"FINISH.go")))
            {
                Mark("HPR_FOCUS_NATIVE_GUI_PASS","real runtime panel and actual Arm click");
                Finish(0);
            }
        }
        catch(Exception ex)
        {
            Debug.LogError("HPR_FOCUS_QA_FAIL "+ex);
            if(Directory.Exists(Output))File.WriteAllText(Path.Combine(Output,"FAIL.txt"),ex.ToString());
            Finish(9);
        }
    }
}
#endif
