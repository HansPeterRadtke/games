#if UNITY_EDITOR
// Observe genuine GUI controls without changing the saved scene. Fixture setup only.
using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HPR.ColliderPairLab;
public static class HprColliderPairGuiQa
{
    static ColliderPairLabWindow w;static Collider a,b;static string output,hash;static int stage;static double start;
    const string Fixture="Assets/HprPrivateColliderPairQA.unity";
    static string Sha(){using(var h=SHA256.Create())using(var f=File.OpenRead(Fixture))return BitConverter.ToString(h.ComputeHash(f));}
    static T Read<T>(string field)=>(T)typeof(ColliderPairLabWindow).GetField(field,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(w);
    static void Check(bool v,string why){if(!v)throw new InvalidOperationException(why);}
    static void Mark(string s){using(var f=new FileStream(Path.Combine(output,s+".txt"),FileMode.CreateNew))using(var t=new StreamWriter(f))t.WriteLine(s+"\n"+Application.unityVersion);Debug.Log("HPR_COLLIDER_PAIR_GUI_"+s);}
    public static void Open()
    {
        output=Environment.GetEnvironmentVariable("HPR_COLLIDER_PAIR_GUI_OUT");
        Check(Directory.Exists(output)&&Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-collider-pair-",StringComparison.Ordinal),"private GUI");
        EditorSceneManager.OpenScene(Fixture);
        a=GameObject.Find("Moving collider A").GetComponent<Collider>();
        b=GameObject.Find("Wall collider B").GetComponent<Collider>();
        Check(a!=null&&b!=null,"real saved fixture");
        hash=Sha();
        w=ColliderPairLabWindow.Open();w.position=new Rect(70,50,1000,820);w.Focus();
        Selection.objects=new UnityEngine.Object[0];
        start=EditorApplication.timeSinceStartup;EditorApplication.update+=Observe;Mark("READY");
    }
    static void Observe()
    {
        try
        {
            Check(w!=null&&EditorApplication.timeSinceStartup-start<360,"window and time");
            Check(Sha()==hash&&a.layerOverridePriority==5&&b.layerOverridePriority==5,"original saved scene and priorities unchanged");
            Check(!EditorSceneManager.GetActiveScene().isDirty,"no scene edit");
            var ca=Read<Collider>("a");var cb=Read<Collider>("b");
            if(stage==0)
            {
                if(Read<string>("selectionMessage").StartsWith("Pair unchanged.",StringComparison.Ordinal))
                {Check(ca==null&&cb==null,"invalid selection preserves pair");Mark("INVALID_SELECTION_PASS");stage=1;}
            }
            else if(stage==1&&ca!=null&&cb!=null)
            {
                Check(Read<string>("selectionMessage")=="","manual selection cleared stale status");
                Check((ca==a&&cb==b)||(ca==b&&cb==a),"exact selected pair loaded");
                Check(PairReader.Read(ca,cb).known&&!PairReader.Read(ca,cb).decision.allows,"observed tie");
                Mark("PAIR_PASS");stage++;
            }
            else if(stage==2&&Read<int>("ap")==5&&Read<int>("bp")==5)
            {
                Check(Read<int>("ac")==(int)PairReader.Read(ca,cb).a.choice&&Read<int>("bc")==(int)PairReader.Read(ca,cb).b.choice,"copied actual pair choices");
                Mark("COPY_PASS");stage++;
            }
            else if(stage==3&&(Read<int>("ap")!=5||Read<int>("bp")!=5))
            {
                var result=LayerRule.Evaluate(Read<bool>("matrix"),new SideRule((PairOverride)Read<int>("ac"),Read<int>("ap")),new SideRule((PairOverride)Read<int>("bc"),Read<int>("bp")));
                if(result.allows){Mark("WHAT_IF_PASS");stage++;}
            }
            else if(stage==4&&File.Exists(Path.Combine(output,"RESIZE.txt")))
            {w.position=new Rect(70,50,560,780);w.Repaint();Mark("NARROW_REQUESTED");stage++;}
            else if(stage==5&&w.position.width<=580)
            {Mark("NARROW_READY");stage++;}
            else if(stage==6&&File.Exists(Path.Combine(output,"FINISH.txt")))
            {Mark("ACTUAL_GUI_PASS");EditorApplication.update-=Observe;EditorApplication.Exit(0);}
        }
        catch(Exception ex){EditorApplication.update-=Observe;Debug.LogError("HPR_COLLIDER_PAIR_GUI_FAIL "+ex);EditorApplication.Exit(7);}
    }
}
#endif
