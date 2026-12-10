#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using HPR.AudioPlatformContract;
using Object=UnityEngine.Object;

public static class AudioContractGuiQa
{
    static string output;
    static AudioPlatformContractWindow window;
    static int stage;static double next,deadline;
    const string Dir="Assets/HPRAudioPlatformContract/Samples";
    static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool v,string m){if(!v)throw new Exception(m);}
    static void Write(string file,string body)
    {using(var f=new FileStream(Path.Combine(output,file),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(body);}
    static bool Exists(string n)=>File.Exists(Path.Combine(output,n));
    static void Set(string n,object v)=>typeof(AudioPlatformContractWindow).GetField(n,Flags).SetValue(window,v);
    static T Get<T>(string n)=>(T)typeof(AudioPlatformContractWindow).GetField(n,Flags).GetValue(window);
    static void Delay(int s){stage=s;next=EditorApplication.timeSinceStartup+2;window.Repaint();}
    static void Verify(ContractReport r,bool policy)
    {
        Check(r!=null&&!r.incomplete&&r.requireExplicitTarget==policy&&r.compared==3&&
              r.settingsDiffer==1&&r.explicitnessDiffers==1&&r.targetOverrideMissing==(policy?2:0),"native configured findings");
    }
    public static void Open()
    {
        output=Environment.GetEnvironmentVariable("HPR_AUDIO_GUI_OUT")??"";
        var project=Directory.GetParent(Application.dataPath).FullName;
        Check(!Application.isBatchMode&&Directory.Exists(output)&&project==Environment.GetEnvironmentVariable("HPR_AUDIO_GUI_PROJECT"),"exact private buyer only");
        AudioPlatformContractWindow.Open();window=EditorWindow.GetWindow<AudioPlatformContractWindow>();
        window.position=new Rect(60,55,1560,850);window.Focus();
        var asset=AssetDatabase.LoadMainAssetAtPath(Dir);Check(asset!=null,"saved sample folder");
        Set("folder",asset);Set("baseline",0);Set("candidate",1);Set("report",null);Set("requireExplicitTarget",true);
        Set("onlyDifferences",true);Set("search","");Set("scroll",Vector2.zero);
        deadline=EditorApplication.timeSinceStartup+300;Delay(0);
        EditorApplication.update+=Tick;
    }
    static void Tick()
    {
        try{
            Check(window!=null&&EditorApplication.timeSinceStartup<deadline,"native GUI timeout");
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
            var r=Get<ContractReport>("report");
            if(stage==0){Write("ready.txt","Actual saved sample folder and Standalone/Android selected; policy on.");stage=1;return;}
            if(stage==1&&r!=null){Verify(r,true);Delay(2);return;}
            if(stage==2){Write("report.json",JsonUtility.ToJson(r,true));stage=3;return;}
            if(stage==3&&Get<string>("search")=="Pad"){Verify(r,true);Check(r.clips.Count(x=>x.path.Contains("/Pad.wav"))==1,"one Pad row");Delay(4);return;}
            if(stage==4){Write("filter-ready.txt","Actual typed Pad, one matching clip.");stage=5;return;}
            if(stage==5&&Get<string>("search")==""){Verify(r,true);Delay(6);return;}
            if(stage==6){Write("clear-ready.txt","Actual filter cleared, three policy rows.");stage=7;return;}
            if(stage==7&&!Get<bool>("requireExplicitTarget")&&r==null){Delay(8);return;}
            if(stage==8){Write("policy-off-ready.txt","Actual unchecked policy invalidated old report.");stage=9;return;}
            if(stage==9&&r!=null){Verify(r,false);Delay(10);return;}
            if(stage==10){Write("policy-off-report.json",JsonUtility.ToJson(r,true));stage=11;return;}
            if(stage==11&&Exists("finish"))
            {Write("result.txt","HPR_AUDIO_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}
        }catch(Exception e){Debug.LogError("HPR_AUDIO_GUI_FAIL "+e.Message);EditorApplication.update-=Tick;EditorApplication.Exit(7);}
    }
}
#endif
