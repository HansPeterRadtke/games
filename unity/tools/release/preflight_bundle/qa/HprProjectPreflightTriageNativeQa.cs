// Private real Editor user-interaction QA. Never included in a buyer package.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using HPR.ProjectPreflight;
public static class HprProjectPreflightTriageNativeQa
{
    private static HprProjectPreflightWindow active;
    private static int step;
    private static string output;
    private const string Material="Assets/HPRPrivateRenderQA/TemporaryShader.mat";
    private const string Query="TemporaryShader.mat";
    private const string NoMatch="HPR-Private-no-such-asset-177";
    private static double started;
    private static bool failed;
    private static T Field<T>(string name)
    {
        var f=typeof(HprProjectPreflightWindow).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic);
        if(f==null)throw new Exception("Missing triage field "+name);
        return (T)f.GetValue(active);
    }
    private static void Need(bool value,string reason){if(!value)throw new Exception(reason);}
    private static void Receipt(string name)
    {
        using(var f=new FileStream(Path.Combine(output,name+".txt"),FileMode.CreateNew,FileAccess.Write,FileShare.Read))
        using(var w=new StreamWriter(f))w.WriteLine(name+"\n"+Application.unityVersion);
        Debug.Log("HPR_TRIAGE_NATIVE_"+name);
    }
    private static void Error(string text,string trace,LogType type)
    {
        if(type!=LogType.Exception&&type!=LogType.Error)return;
        if(text.IndexOf("GUILayout",StringComparison.OrdinalIgnoreCase)>=0||
           text.IndexOf("Getting control",StringComparison.OrdinalIgnoreCase)>=0||
           text.IndexOf("Mismatched LayoutGroup",StringComparison.OrdinalIgnoreCase)>=0)
            failed=true;
    }
    public static void Open()
    {
        output=Environment.GetEnvironmentVariable("HPR_TRIAGE_GUI_OUT");
        Need(!string.IsNullOrEmpty(output)&&Directory.Exists(output),"Missing private evidence folder");
        HprProjectPreflightWindow.Open();
        active=EditorWindow.GetWindow<HprProjectPreflightWindow>("HPR Project Preflight");
        active.position=new Rect(90,65,1240,940);
        active.Focus();active.Repaint();
        Need(Field<HprProjectPreflightReport>("last")==null,"Expected a fresh unscanned window");
        started=EditorApplication.timeSinceStartup;
        Application.logMessageReceived+=Error;
        EditorApplication.update+=Observe;
        Receipt("READY");
    }
    private static void Observe()
    {
        try
        {
            Need(active!=null&&!failed,"Real GUI failed or closed");
            Need(EditorApplication.timeSinceStartup-started<300,"Actual GUI interaction timed out");
            var report=Field<HprProjectPreflightReport>("last");
            if(report==null)return;
            var groups=Field<List<HprProjectPreflightWindow.TriageGroup>>("groups");
            var filtered=Field<List<HprProjectPreflightWindow.TriageGroup>>("filteredGroups");
            var search=Field<string>("searchText");
            var detail=Field<HprProjectPreflightWindow.TriageGroup>("selectedGroup");
            if(step==0&&groups.Count>0)
            {
                Need(report.status=="ISSUES_FOUND"&&report.rendering.definiteFailures==1&&report.rendering.reviews==1,"Native scan did not report original real fixtures");
                var repeated=groups.Single(g=>g.Rule=="UNSATISFIABLE_TRANSITION_CONDITIONS");
                Need(repeated.Items.Count==6,"Six actual transition failures were not grouped into one asset/rule group");
                Need(groups.Sum(g=>g.Items.Count)==report.input.findings.Count+report.animator.findings.Count+report.rendering.findings.Count,"Grouped view lost original records");
                Need(filtered.Count==groups.Count,"Initial unfiltered view must retain all groups");
                Receipt("SCAN_PASS");step++;
            }
            else if(step==1&&search==Query)
            {
                Need(filtered.Count==1&&filtered[0].Asset==Material&&filtered[0].Rule=="BROKEN_SHADER_REFERENCE","Actual text filter did not locate real missing shader");
                Receipt("SEARCH_PASS");step++;
            }
            else if(step==2&&detail!=null)
            {
                Need(detail.Asset==Material&&detail.Items.Count==1,"Actual detail opened wrong asset");
                Receipt("DETAIL_PASS");step++;
            }
            else if(step==3&&Selection.activeObject!=null&&AssetDatabase.GetAssetPath(Selection.activeObject)==Material)
            { Receipt("SOURCE_SELECTION_PASS");step++; }
            else if(step==4&&detail==null)
            { Need(filtered.Count==1,"Back must retain the actual search");Receipt("BACK_PASS");step++; }
            else if(step==5&&search==NoMatch)
            { Need(filtered.Count==0&&report.status=="ISSUES_FOUND","No filtered hits must not change actual outcome");Receipt("NO_MATCH_PASS");step++; }
            else if(step==6&&search==""&&filtered.Count==groups.Count)
            {
                Receipt("CLEAR_PASS");step++;
            }
            else if(step==7&&search==Query)
            {
                Need(filtered.Count==1&&filtered[0].Asset==Material,
                    "Typing a fresh query after clear without select-all must not append stale text");
                Receipt("RETYPE_AFTER_CLEAR_PASS");step++;
            }
            else if(step==8&&search==""&&filtered.Count==groups.Count)
            {
                Receipt("SECOND_CLEAR_PASS");Receipt("ACTUAL_MOUSE_KEYBOARD_TRIAGE_PASS");
                EditorApplication.update-=Observe;Application.logMessageReceived-=Error;step++;
            }
        }
        catch(Exception e)
        {
            failed=true;EditorApplication.update-=Observe;Application.logMessageReceived-=Error;
            Debug.LogError("HPR_TRIAGE_NATIVE_FAILED "+e);
            EditorApplication.Exit(7);
        }
    }
}
#endif
