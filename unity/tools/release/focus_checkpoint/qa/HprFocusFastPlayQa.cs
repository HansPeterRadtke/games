#if UNITY_EDITOR
// PRIVATE fixture only. Tests the actual product in two native Play Mode cycles.
// Product action calls via reflection here are lifecycle probes, not GUI clicks.
using System;
using System.IO;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using HPR.FocusCheckpoint;

public static class HprFocusFastPlayQa
{
    const string ScenePath="Assets/HprPrivateFocusQa.unity";
    static string output;
    static FocusCheckpointWindow window;
    static UIDocument doc;
    static Button target,other;
    static int stage,cycle;
    static double deadline,phase;
    static bool oldEnabled;
    static EnterPlayModeOptions oldOptions;
    static object identity=new object(),originalIdentity;
    static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool v,string why){if(!v)throw new InvalidOperationException(why);}
    static T Field<T>(string n)=>(T)typeof(FocusCheckpointWindow).GetField(n,Flags).GetValue(window);
    static void Set(string n,object v)=>typeof(FocusCheckpointWindow).GetField(n,Flags).SetValue(window,v);
    static void Call(string n,params object[] args)=>typeof(FocusCheckpointWindow).GetMethod(n,Flags).Invoke(window,args);
    static IList Rows()=>Field<IList>("rows");
    static bool Armed()=>Field<bool>("armed");
    static void Mark(string s){File.AppendAllText(Path.Combine(output,"fast-play-cases.txt"),s+"\n");Debug.Log("HPR_FOCUS_FAST "+s);}
    static void Next(int n){stage=n;phase=EditorApplication.timeSinceStartup;}
    static bool Waited(double x=.5)=>EditorApplication.timeSinceStartup-phase>=x;
    static void FocusGame()
    {
        var t=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        Check(t!=null,"native GameView unavailable");
        EditorWindow.GetWindow(t).Focus();
    }
    static void SetUpCapture(string expected)
    {
        Set("document",doc);Set("scenario","Private fast play cycle "+cycle);
        Set("expected",expected);Set("none",false);Set("descendants",false);Set("delay",3);
    }
    static void CheckRow(Verdict v)
    {
        Check(Rows().Count==1,"one result in current play session");
        var row=Rows()[0];var actual=(Observation)row.GetType().GetField("result").GetValue(row);
        Check(actual.verdict==v,"actual lifecycle checkpoint result "+actual.verdict+" vs "+v);
        Mark("cycle "+cycle+" actual "+actual.verdict+" "+actual.actual);
    }
    public static void Start()
    {
        output=Environment.GetEnvironmentVariable("HPR_FOCUS_FAST_OUT");
        Check(Application.unityVersion=="6000.6.8f1"&&!Application.isBatchMode&&!EditorApplication.isPlayingOrWillChangePlaymode,"native Unity6 edit mode");
        Check(Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-focus-checkpoint-3538f5a2-6000-v3/",StringComparison.Ordinal)
          &&Directory.Exists(output)&&output.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/wave211-CALTASK_9c49758d7edf3081a390/",StringComparison.Ordinal),"private scope");
        Check(!File.Exists(Path.Combine(output,"fast-play-cases.txt")),"fresh result");
        oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;
        originalIdentity=identity;
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        window=FocusCheckpointWindow.Open();window.position=new Rect(40,40,1040,850);window.Focus();
        Check(Rows().Count==0&&!Armed(),"clean initial window");
        cycle=1;deadline=EditorApplication.timeSinceStartup+100;
        EditorApplication.update+=Tick;Next(0);EditorApplication.isPlaying=true;
    }
    static void Tick()
    {
        try
        {
            Check(EditorApplication.timeSinceStartup<deadline,"timeout stage "+stage+" cycle "+cycle);
            Check(ReferenceEquals(identity,originalIdentity),"same managed domain");
            Check(EditorSettings.enterPlayModeOptionsEnabled&&EditorSettings.enterPlayModeOptions==EnterPlayModeOptions.DisableDomainReload,"fast play settings");
            if(stage==0)
            {
                if(!EditorApplication.isPlaying)return;
                doc=GameObject.Find("Focus checkpoint QA document")?.GetComponent<UIDocument>();
                if(doc==null||doc.rootVisualElement?.panel==null)return;
                Check(Rows().Count==0&&!Armed(),"new session resets prior results and armed state");
                Mark("cycle "+cycle+" session starts empty in same managed domain");
                target=new Button{name="continue",text="Continue",focusable=true};target.style.width=220;target.style.height=44;
                other=new Button{name="other",text="Other",focusable=true};other.style.width=220;other.style.height=44;
                doc.rootVisualElement.Add(target);doc.rootVisualElement.Add(other);FocusGame();Next(1);
            }
            else if(stage==1&&Waited())
            {
                if(target.worldBound.width<=0||float.IsNaN(target.worldBound.width))return;
                target.Focus();Next(2);
            }
            else if(stage==2&&Waited())
            {
                Check(ReferenceEquals(doc.rootVisualElement.panel.focusController.focusedElement,target),"real runtime focus");
                SetUpCapture(cycle==1?"continue":"other");
                if(cycle==2)
                {
                    Call("Arm");Check(Armed(),"second-session arm");
                    Call("Cancel","Private cancel test");
                    Check(!Armed()&&Rows().Count==0,"explicit cancel has no result");
                    Mark("cycle 2 explicit cancel produces no observation");
                }
                Call("Arm");Check(Armed(),"armed capture");Next(3);
            }
            else if(stage==3&&!Armed())
            {
                CheckRow(cycle==1?Verdict.Match:Verdict.Mismatch);
                Call("Arm");Check(Armed(),"armed before leaving play");
                EditorApplication.isPlaying=false;Next(4);
            }
            else if(stage==4&&!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Check(!Armed()&&Rows().Count==1,"leaving play cancels outstanding capture and retains earlier result");
                Mark("cycle "+cycle+" leaving play cancels armed capture");
                if(cycle==1){cycle=2;Next(0);EditorApplication.isPlaying=true;}
                else
                {
                    EditorApplication.update-=Tick;
                    EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;
                    AssetDatabase.SaveAssets();Mark("HPR_FOCUS_FAST_PLAY_TWO_CYCLES_PASS");
                    File.WriteAllText(Path.Combine(output,"native-result.txt"),"HPR_FOCUS_FAST_PLAY_TWO_CYCLES_PASS\n");
                    EditorApplication.Exit(0);
                }
            }
        }
        catch(Exception ex)
        {
            EditorApplication.update-=Tick;Debug.LogError("HPR_FOCUS_FAST_FAIL "+ex);
            if(Directory.Exists(output))File.WriteAllText(Path.Combine(output,"FAIL.txt"),ex.ToString());
            EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;
            EditorApplication.Exit(9);
        }
    }
}
#endif
