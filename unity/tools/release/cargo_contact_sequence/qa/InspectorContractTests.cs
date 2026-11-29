using System;
using System.Linq;
using System.Reflection;
using HPR.CargoContact;
using UnityEngine;
using UnityEditor;
public static class InspectorContractTests
{
    static int assertions;
    static void Check(bool value,string reason)
    {if(!value)throw new Exception("PRIVATE_CARGO_INSPECTOR_SOURCE_TEST_FAIL "+reason);assertions++;}
    static void ChangeProfile(HprCargoContactPlayer target,HprCargoContactPlan profile)
    {
        var f=typeof(HprCargoContactPlayer).GetField("profile",
            BindingFlags.NonPublic|BindingFlags.Instance);
        Check(f!=null,"Original serialized profile source field exists");
        f.SetValue(target,profile);
    }
    public static void Main()
    {
        var driver=new HprCargoContactPlayer();
        var editor=new HprCargoContactInspector{target=driver};
        EditorGUILayout.Clear();
        EditorGUILayout.DesiredTime=7.5f;
        editor.OnInspectorGUI();
        Check(Math.Abs(EditorGUILayout.LastSliderMax-17.0f)<0.00001f,
              "Inspector source sample slider fits this actual seventeen-second authored sequence");
        Check(editor.DefaultInspectorCount==1 &&
              EditorGUILayout.Warnings.Any(s=>s.Contains("collision tests")),
              "buyer sees explicit geometry safety warning and serialized profile controls");
        Check(EditorGUILayout.Warnings.Any(s=>s.Contains("NEVER moves scene objects")),
              "original Editor inspection requires explicit button and never moves objects");
        Check(!driver.Running && driver.LastFrame==null,
              "first Inspector draw does not create or alter runtime playback");
        GUILayout.NextClicked="Inspect source contact frame (read only)";
        editor.OnInspectorGUI();
        Check(EditorGUILayout.Labels.Any(s=>s.Contains("Status: SAMPLED_WITH_LIMITS")) &&
              EditorGUILayout.Labels.Any(s=>s.Contains("Phase: CARRY_TRAVEL")),
              "buyer sees actual source contact frame for chosen time");
        Check(EditorGUILayout.Labels.Any(s=>s.Contains("Cargo attached to source fork: True")),
              "buyer sees explicit load support state, not a color-only status");
        Check(!driver.Running && driver.LastFrame==null,
              "read-only preview cannot start or move live scene playback");
        editor.InspectorWasEdited=true;
        EditorGUILayout.Clear();
        editor.OnInspectorGUI();
        Check(EditorGUILayout.Warnings.Any(s=>s.Contains("NEVER moves scene objects")) &&
              !EditorGUILayout.Labels.Any(s=>s.Contains("Status:")),
              "editing source profile invalidates a stale successful preview");
        ChangeProfile(driver,new HprCargoContactPlan{
            cargoDockContact=new HprCargoPoint(200,.45f,.5f)});
        GUILayout.NextClicked="Inspect source contact frame (read only)";
        editor.OnInspectorGUI();
        Check(Math.Abs(EditorGUILayout.LastSliderMax-360.0f)<0.00001f,
              "Invalid source profile falls back to bounded explicit diagnostic slider");
        Check(EditorGUILayout.Labels.Any(s=>s.Contains("Status: INCOMPLETE")) &&
              EditorGUILayout.Levels.Any(x=>x==MessageType.Error),
              "incorrect dock contact visually fails closed");
        Check(!driver.Running && driver.LastFrame==null,
              "invalid preview leaves real scene runtime untouched");
        Console.WriteLine("ORIGINAL_PRIVATE_CARGO_INSPECTOR_SYNTHETIC_UNITY_GUI_PASS assertions="+assertions);
        Console.WriteLine("NO_REAL_NATIVE_EDITOR_OR_VISUAL_SCREENSHOT_ACCEPTANCE");
    }
}
