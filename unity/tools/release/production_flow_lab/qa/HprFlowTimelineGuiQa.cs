// Actual private GUI witness. No QA code is shipped.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using HPR.ProductionFlowLab;

public static class HprFlowTimelineGuiQa
{
    static string output;
    static HprProductionFlowWindow main;
    static HprProductionFlowTimelineWindow window;
    static int stage;static double next,deadline;
    static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
    static void Write(string file,string body)
    {using(var f=new FileStream(Path.Combine(output,file),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(body);}
    static T Get<T>(string n)=>(T)typeof(HprProductionFlowTimelineWindow).GetField(n,Flags).GetValue(window);
    static void Delay(int s){stage=s;next=EditorApplication.timeSinceStartup+1.5;if(window!=null)window.Repaint();}
    static void Verify()
    {
        var study=Get<FlowTimelineComparison>("study");
        Check(study!=null&&study.changedStationId=="Inspect"&&study.baseline.intervals.Length==24,"Exact teaching snapshot");
        var expected=FlowSimulator.CompareTimeline(FlowSimulator.Example(),1,7,2,2);
        Check(JsonUtility.ToJson(study,true)==JsonUtility.ToJson(expected,true),"Unchanged source model");
    }
    public static void Open()
    {
        output=Environment.GetEnvironmentVariable("HPR_FLOW_GUI_OUT")??"";
        Check(!Application.isBatchMode&&Directory.Exists(output)&&Directory.GetParent(Application.dataPath).FullName==Environment.GetEnvironmentVariable("HPR_FLOW_GUI_PROJECT"),"Exact private graphical buyer only.");
        HprProductionFlowWindow.Open();main=EditorWindow.GetWindow<HprProductionFlowWindow>();
        typeof(HprProductionFlowWindow).GetMethod("LoadExample",Flags).Invoke(main,null);
        main.position=new Rect(60,55,1320,1060);main.Focus();main.Repaint();
        // Private X display, no user clipboard. Real button must replace it.
        EditorGUIUtility.systemCopyBuffer="FLOW_PRIVATE_QA_SENTINEL";
        deadline=EditorApplication.timeSinceStartup+420;Delay(0);
        EditorApplication.update+=Tick;
    }
    static void Tick()
    {
        try{
            Check(EditorApplication.timeSinceStartup<deadline,"Native graphical timeout.");
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
            if(stage==0){Write("main-ready.txt","Actual main editor window with example.");stage=1;return;}
            if(stage==1){
                window=Resources.FindObjectsOfTypeAll<HprProductionFlowTimelineWindow>().SingleOrDefault();
                if(window!=null&&Get<FlowTimelineComparison>("study")!=null){
                    Verify();Check(Get<int>("selected")==0&&Get<int>("station")==1,"Initial selected station/interval.");
                    window.position=new Rect(60,55,1320,980);window.Focus();Delay(2);
                }return;
            }
            if(stage==2){Write("timeline-ready.json",JsonUtility.ToJson(Get<FlowTimelineComparison>("study"),true));stage=3;return;}
            if(stage==3&&Get<int>("selected")==1){Verify();Delay(4);return;}
            if(stage==4){Write("next-ready.txt","Actual next button selected interval 2.");stage=5;return;}
            if(stage==5&&Get<int>("station")==0){Verify();Delay(6);return;}
            if(stage==6){Write("station-ready.txt","Actual station picker selected Unload.");stage=7;return;}
            if(stage==7&&EditorGUIUtility.systemCopyBuffer!="FLOW_PRIVATE_QA_SENTINEL"){
                Verify();Check(EditorGUIUtility.systemCopyBuffer==JsonUtility.ToJson(Get<FlowTimelineComparison>("study"),true),"Actual copy action exports exact report.");
                Write("copied-timeline.json",EditorGUIUtility.systemCopyBuffer);
                window.position=new Rect(60,55,560,780);window.Focus();Delay(8);return;
            }
            if(stage==8){Check(window.position.width>=560&&window.position.width<=565,"Actual narrow window geometry.");Write("narrow-ready.txt","560-wide actual timeline.");stage=9;return;}
            if(stage==9&&Get<int>("selected")==2){Verify();Delay(10);return;}
            if(stage==10){Write("narrow-next-ready.txt","Actual narrow next control selected interval 3.");stage=11;return;}
            if(stage==11&&File.Exists(Path.Combine(output,"finish"))){Write("result.txt","HPR_FLOW_TIMELINE_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}
        }catch(Exception e){Debug.LogError("HPR_FLOW_TIMELINE_GUI_FAIL "+e);EditorApplication.update-=Tick;EditorApplication.Exit(7);}
    }
}
#endif
