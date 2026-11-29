using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HPR.CueClock;
using UnityEngine;
using UnityEngine.Events;
public static class RunnerContractTests
{
    private static int checks;
    private static void Check(bool ok,string name)
    {
        if(!ok)throw new Exception("ORIGINAL_PRIVATE_CUE_RUNNER_SOURCE_TEST_FAIL "+name);
        checks++;
    }
    private static void Set<T>(HprCueClockRunner runner,string name,T value)
    {
        var field=typeof(HprCueClockRunner).GetField(
            name,BindingFlags.Instance|BindingFlags.NonPublic);
        Check(field!=null,"serialized field "+name+" exists");
        field.SetValue(runner,value);
    }
    private static HprCueClockRunner Fixture(List<HprUnityCue> source,float seconds=5f)
    {
        var runner=new HprCueClockRunner();
        Set(runner,"cues",source);
        Set(runner,"durationSeconds",seconds);
        return runner;
    }
    private static HprUnityCue Cue(string id,float time,Action listener=null)
    {
        var cue=new HprUnityCue{id=id,atSeconds=time};
        if(listener!=null)cue.onDue.AddListener(listener);
        return cue;
    }
    private static void Normal()
    {
        var effects=new List<string>();
        var plan=new List<HprUnityCue>{
            Cue("c_three",4,()=>effects.Add("c_three")),
            Cue("a_zero",0,()=>effects.Add("a_zero")),
            Cue("b_same",1,()=>effects.Add("b_same")),
            Cue("a_same",1,()=>effects.Add("a_same"))
        };
        var runner=Fixture(plan,5);
        Check(runner.Advance(1).status=="INCOMPLETE" &&
              runner.AttemptedCues==0,
              "actual Unity runner rejects implicit playback before TryBegin");
        Check(runner.TryBegin()&&runner.Running&&
              runner.AttemptedCues==0,
              "original Unity runner explicitly validates and freezes source");
        Check(!runner.TryBegin() && runner.Running,
              "duplicate TryBegin during active run never restarts clock");
        var atZero=runner.Advance(0);
        Check(atZero.status=="ADVANCED"&&
              effects.SequenceEqual(new[]{"a_zero"}),
              "serialized UnityEvent at time zero exactly once");
        Check(runner.Advance(0).attemptedThisStep==0 &&
              effects.Count==1,
              "Unity event at zero never re-fired on a paused exact timestamp");
        plan[0].atSeconds=0;plan.Clear();
        var lag=runner.Advance(4);
        Check(lag.status=="ADVANCED"&&
              effects.SequenceEqual(new[]{"a_zero","a_same","b_same","c_three"}),
              "actual UnityEvent Invoke source catches up ALL due events after skipped frames");
        Check(lag.attemptedThisStep==3 && lag.attemptedTotal==4 &&
              runner.AttemptedCues==4,
              "actual runtime source reports attempted callbacks without claiming durable external effects");
        var done=runner.Advance(1);
        Check(done.status=="COMPLETE" && !runner.Running &&
              done.totalCues==4 && runner.AttemptedCues==4,
              "nonduplicating Unity runner finishes explicit take");
        var after=runner.Advance(1);
        Check(after.status=="INCOMPLETE" && after.attemptedThisStep==0 &&
              effects.Count==4 && !runner.TryBegin(),
              "completed Unity runner cannot silently replay already fired UnityEvents");
    }
    private static void InvalidSourceAndPauses()
    {
        var runner=Fixture(new List<HprUnityCue>{
            Cue("dup",1),Cue("dup",2)});
        Check(!runner.TryBegin() && !runner.Running &&
              runner.Status.Contains("INCOMPLETE"),
              "duplicate cue key rejected before constructing runtime source clock");
        runner=Fixture(new List<HprUnityCue>{Cue("x",float.NaN)});
        Check(!runner.TryBegin() && !runner.Running,
              "nonfinite Unity serialized cue time rejected");
        var effects=new List<string>();
        runner=Fixture(new List<HprUnityCue>{
            Cue("first",1,()=>effects.Add("first")),
            Cue("second",2,()=>effects.Add("second"))});
        Check(runner.TryBegin(),"valid pause/resume source");
        runner.Pause();
        Check(runner.Advance(3).status=="PAUSED" &&
              runner.AttemptedCues==0 && effects.Count==0,
              "pause never delivers UnityEvent under long frame");
        Check(runner.Resume() && runner.Advance(1.5f).attemptedThisStep==1 &&
              effects.SequenceEqual(new[]{"first"}),
              "explicit resume catches due event");
        runner.StopWithoutReplay();
        Check(!runner.Running && runner.Advance(5).attemptedThisStep==0 &&
              effects.Count==1,
              "explicit stop refuses second unattempted UnityEvent without silent replay");
        runner=Fixture(new List<HprUnityCue>{Cue("x",1)});
        Check(runner.TryBegin(),"valid callback source before malformed delta");
        Check(runner.Advance(float.NegativeInfinity).status=="INCOMPLETE" &&
              !runner.Running && runner.AttemptedCues==0,
              "nonfinite Unity Time delta causes safe stop no callback");
    }
    private static void Uncertain()
    {
        UnityEngine.Debug.Errors.Clear();
        int effects=0;
        var runner=Fixture(new List<HprUnityCue>{
            Cue("impact",1,()=>{
                effects++;
                throw new InvalidOperationException("sound may already have played");
            }),
            Cue("damage",2,()=>effects+=10)
        });
        Check(runner.TryBegin(),"original UnityEvent throwing setup");
        var uncertain=runner.Advance(3);
        Check(uncertain.status=="UNCERTAIN" && uncertain.uncertainCallbackEffect &&
              effects==1&&runner.Uncertain && !runner.Running &&
              runner.AttemptedCues==1 && uncertain.attemptedThisStep==1,
              "throwing UnityEvent never reattempted even if irreversible effect happened");
        Check(UnityEngine.Debug.Errors.Count==1 &&
              UnityEngine.Debug.Errors[0].Contains("No automatic retry"),
              "runtime reports uncertain side effect to Editor log without pretending success");
        Check(runner.Advance(3).attemptedThisStep==0&&
              !runner.TryBegin()&&runner.Status.StartsWith("UNCERTAIN")&&effects==1&&
              UnityEngine.Debug.Errors.Count==1,
              "UNCERTAIN side effect can't be replayed or repeatedly logged by accidental update");
        runner.StopWithoutReplay();
        Check(runner.Uncertain && runner.Status.StartsWith("UNCERTAIN") &&
              UnityEngine.Debug.Errors.Count==1 && effects==1,
              "explicit stop after possible callback effect preserves UNCERTAIN diagnostics");
    }
    private static void DisableAndStop()
    {
        int effects=0;
        HprCueClockRunner runner=null;
        runner=Fixture(new List<HprUnityCue>{
            Cue("stop",1,()=>{effects++;runner.StopWithoutReplay();}),
            Cue("later",2,()=>effects+=10)});
        Check(runner.TryBegin(),"explicit callback cancellation source begins");
        var stopped=runner.Advance(5);
        Check(stopped.status=="STOPPED" && effects==1 &&
              stopped.attemptedTotal==1 && !runner.Running,
              "stop invoked by UnityEvent must fence subsequent cues");
        Check(runner.Advance(5).attemptedThisStep==0 && effects==1,
              "stopped callback batch cannot replay");
        effects=0;
        runner=Fixture(new List<HprUnityCue>{
            Cue("disable",1,()=>{effects++;runner.isActiveAndEnabled=false;
                typeof(HprCueClockRunner).GetMethod("OnDisable",
                    BindingFlags.Instance|BindingFlags.NonPublic).Invoke(runner,null);}),
            Cue("later",2,()=>effects+=10)});
        Check(runner.TryBegin(),"active component starts");
        stopped=runner.Advance(5);
        Check(stopped.status=="STOPPED" && effects==1 && !runner.Running,
              "synchronous OnDisable within event cancels remaining catch-up callbacks");
        runner.isActiveAndEnabled=true;
        Check(!runner.TryBegin() && runner.Advance(5).attemptedThisStep==0 && effects==1,
              "reenabling component cannot implicitly replay a cancelled run");
        runner=Fixture(new List<HprUnityCue>{Cue("unsafe",0,()=>effects+=100)});
        runner.isActiveAndEnabled=false;
        Check(!runner.TryBegin() && runner.Advance(5).attemptedThisStep==0 && effects==1,
              "inactive runner cannot begin or explicitly dispatch");
        runner.isActiveAndEnabled=true;
        Check(runner.TryBegin(),"first explicit begin after pre-start disabled state");
        runner.isActiveAndEnabled=false;
        Check(runner.Advance(5).attemptedThisStep==0 && effects==1 && !runner.Running,
              "manual Advance on inactive runner cannot dispatch even before OnDisable");
    }
    public static void Main()
    {
        Normal();InvalidSourceAndPauses();Uncertain();DisableAndStop();
        Console.WriteLine("ORIGINAL_PRIVATE_CUE_RUNNER_SIMULATED_UNITYEVENT_BEHAVIOR_PASS assertions="+checks);
        Console.WriteLine("SIMULATED_UNITYEVENTS_NOT_NATIVE_UNITY_PLAYMODE_OR_REAL_BUYER");
    }
}
