using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEditor;
using HPR.CueClock;
public static class InspectorContractTests
{
    static int checks;
    static void Check(bool value,string why)
    {
        if(!value)throw new Exception("ORIGINAL_PRIVATE_CUE_INSPECTOR_SOURCE_QA_FAIL "+why);
        checks++;
    }
    static void Set<T>(HprCueClockRunner runner,string field,T value)
    {
        var f=typeof(HprCueClockRunner).GetField(field,
            BindingFlags.NonPublic|BindingFlags.Instance);
        Check(f!=null,"source Unity field exists "+field);
        f.SetValue(runner,value);
    }
    static HprCueClockRunner Valid(List<string> effects)
    {
        var cues=new List<HprUnityCue>{
            new HprUnityCue{id="door",atSeconds=.2f},
            new HprUnityCue{id="light",atSeconds=.3f},
        };
        cues[0].onDue.AddListener(()=>effects.Add("door"));
        cues[1].onDue.AddListener(()=>effects.Add("light"));
        var runner=new HprCueClockRunner();
        Set(runner,"cues",cues);
        Set(runner,"durationSeconds",1f);
        return runner;
    }
    public static void Main()
    {
        var effects=new List<string>();
        var runner=new HprCueClockRunner();
        var inspector=new HprCueClockInspector{target=runner};
        EditorGUILayout.Clear();
        inspector.OnInspectorGUI();
        Check(inspector.defaultInspectorDrawn==1 &&
              EditorGUILayout.Types.Any(x=>x==MessageType.Warning)&&
              EditorGUILayout.Boxes.Any(x=>x.Contains("NOT synchronized to Animator")),
              "buyer Inspector warns no coupling to Animator");
        Check(EditorGUILayout.Types.Any(x=>x==MessageType.Error)&&
              EditorGUILayout.Boxes.Any(x=>x.Contains("INCOMPLETE")),
              "empty original source configuration visually fails closed in Editor");
        Check(!runner.Running && runner.LastReport==null,
              "Inspector creation never auto-starts gameplay");
        runner=Valid(effects);
        inspector=new HprCueClockInspector{target=runner};
        EditorGUILayout.Clear();
        inspector.OnInspectorGUI();
        Check(EditorGUILayout.Types.Any(x=>x==MessageType.Info) &&
              EditorGUILayout.Boxes.Any(x=>x.Contains("does not start, dispatch")),
              "valid source Inspector says read-only and does not dispatch events");
        Check(effects.Count==0 && runner.AttemptedCues==0 && !runner.Running,
              "Inspector never invokes UnityEvent even with valid serialized plan");
        Check(runner.TryBegin(),"explicit engine begin independent of Inspector");
        var report=runner.Advance(1);
        Check(report.status=="COMPLETE"&&effects.SequenceEqual(new[]{"door","light"}),
              "actual first-party runtime source catches both due events");
        EditorGUILayout.Clear();
        inspector.OnInspectorGUI();
        Check(EditorGUILayout.Labels.Any(x=>x.Contains("Attempted total: 2 / 2")) &&
              EditorGUILayout.Labels.Any(x=>x.Contains("Last result: COMPLETE")),
              "read-only runtime diagnostics show actual attempted cue count");
        int before=effects.Count;
        inspector.OnInspectorGUI();
        Check(effects.Count==before,
              "Inspector repaint never replays already committed callback side effects");
        Console.WriteLine("ORIGINAL_PRIVATE_DETERMINISTIC_CUE_INSPECTOR_SYNTHETIC_GUI_QA_PASS assertions="+checks);
        Console.WriteLine("NO_NATIVE_UNITY_EDITOR_GUI_SCREENSHOT_OR_REAL_BUYER_INSTALL");
    }
}
