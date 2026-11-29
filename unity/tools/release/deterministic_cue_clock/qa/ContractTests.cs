using System;
using System.Collections.Generic;
using System.Linq;
using HPR.CueClock;

public static class CoreContractTests
{
    private static int checks;
    private static void Check(bool ok,string why)
    {
        if(!ok)throw new Exception("ORIGINAL_PRIVATE_CUE_CLOCK_SOURCE_FAILED "+why);
        checks++;
    }
    private static HprCueClock Begin(IList<HprCueDefinition> plan,float length=12f)
    {
        var clock=new HprCueClock();
        Check(clock.TryBegin(plan,length,out var reason),"valid cue source begin "+reason);
        return clock;
    }
    private static void Reject(IList<HprCueDefinition> plan,float length,string reason)
    {
        Check(!HprCueClock.Validate(plan,length,out var explanation)&&
              explanation.Length>8,"fail closed invalid source "+reason);
        var clock=new HprCueClock();
        Check(!clock.TryBegin(plan,length,out var why) && !clock.Running &&
              clock.AttemptedTotal==0,"no callback or partial run on bad source "+reason);
    }
    private static void FixedScenarios()
    {
        var source=new List<HprCueDefinition>{
            new HprCueDefinition("z_end",9.5f),
            new HprCueDefinition("b_same",1),
            new HprCueDefinition("a_same",1),
            new HprCueDefinition("zero",0),
            new HprCueDefinition("mid",4.5f)};
        var clock=Begin(source,10f);
        source[0].atSeconds=0;
        source.Clear();
        var order=new List<string>();
        var zero=clock.Advance(0,c=>order.Add(c.id));
        Check(zero.status=="ADVANCED"&&zero.attemptedThisStep==1 &&
              order.SequenceEqual(new[]{"zero"}),
            "explicit time-zero callback attempted once");
        var duplicate=clock.Advance(0,c=>order.Add(c.id));
        Check(duplicate.attemptedThisStep==0 && order.Count==1,
            "repeated same-time frame never redelivers zero-time callback");
        var skipped=clock.Advance(6,c=>order.Add(c.id));
        Check(skipped.status=="ADVANCED" && skipped.attemptedThisStep==3 &&
              order.SequenceEqual(new[]{"zero","a_same","b_same","mid"}),
              "one laggy frame catches ALL missed cues including same-time deterministic ordering");
        Check(skipped.attemptedCues.Count==3 &&
              skipped.attemptedCues[0].sourceIndex==2 &&
              skipped.attemptedCues[1].sourceIndex==1,
              "equal timestamp source order explicitly sorted by stable ordinal ID");
        var full=clock.Advance(4,c=>order.Add(c.id));
        Check(full.status=="COMPLETE" && full.attemptedThisStep==1 &&
              order.SequenceEqual(new[]{"zero","a_same","b_same","mid","z_end"}) &&
              !clock.Running && clock.Remaining==0,
              "all source cues attempted exactly once by completed duration");
        var noReplay=clock.Advance(0,c=>order.Add(c.id));
        Check(noReplay.status=="INCOMPLETE"&&
              noReplay.attemptedThisStep==0&&order.Count==5,
              "completed run refuses automatic replay even after empty update");
        Check(!clock.TryBegin(new[]{new HprCueDefinition("restart",0)},1,
              out var restartWhy)&&restartWhy.Contains("already"),
              "used clock instance cannot start a second effectful take silently");
        var pausedClock=Begin(new[]{new HprCueDefinition("p",.5f)});
        pausedClock.Pause();
        var paused=pausedClock.Advance(10,c=>throw new Exception("bad side effect"));
        Check(paused.status=="PAUSED"&&pausedClock.AttemptedTotal==0 &&
              pausedClock.Running&&pausedClock.Paused,
              "paused clock neither delivers nor advances or triggers side effects");
        Check(pausedClock.Resume(),"pause/resume on active clock");
        Check(pausedClock.Advance(.6f,c=>order.Add(c.id)).attemptedThisStep==1,
              "resumed source catches exactly one previously due cue");
        pausedClock.StopWithoutReplay();
        Check(!pausedClock.Running && !pausedClock.Resume() &&
              pausedClock.Advance(10,c=>order.Add(c.id)).attemptedThisStep==0,
              "manual stop never recreates or replays missed cues");
        var invalidClock=Begin(new[]{new HprCueDefinition("x",1)});
        var invalid=invalidClock.Advance(-1,c=>order.Add(c.id));
        Check(invalid.status=="INCOMPLETE" && !invalidClock.Running &&
              invalidClock.AttemptedTotal==0,
              "negative time rejects and stops before effect");
        var absent=Begin(new[]{new HprCueDefinition("x",1)});
        Check(absent.Advance(1,null).status=="INCOMPLETE" &&
              absent.AttemptedTotal==0 &&
              !absent.Running,"null delivery callback not silently committed");
        var infinity=Begin(new[]{new HprCueDefinition("x",1)});
        Check(infinity.Advance(float.PositiveInfinity,c=>order.Add(c.id))
              .status=="INCOMPLETE" && infinity.AttemptedTotal==0,
              "infinite clock advance rejected without external effect");
        var empty=Begin(new[]{new HprCueDefinition("x",1)});
        Check(empty.Advance(float.MaxValue,c=>order.Add(c.id))
              .status=="INCOMPLETE" && empty.AttemptedTotal==0,
              "oversize finite time cannot overflow or trigger all cues");
        var uncertain=Begin(new[]{
            new HprCueDefinition("first",.1f),
            new HprCueDefinition("throws",.2f),
            new HprCueDefinition("never",.3f)});
        var sideEffects=new List<string>();
        var failure=uncertain.Advance(1,c=>
        {
            sideEffects.Add(c.id);
            if(c.id=="throws")throw new InvalidOperationException("side effect may have happened");
        });
        Check(failure.status=="UNCERTAIN"&&failure.uncertainCallbackEffect &&
              failure.attemptedThisStep==2 &&
              sideEffects.SequenceEqual(new[]{"first","throws"}) &&
              !uncertain.Running && uncertain.Uncertain &&
              uncertain.AttemptedTotal==2 && uncertain.Remaining==1,
              "callback exception is UNCERTAIN and later cue omitted without replay");
        Check(uncertain.Advance(1,c=>sideEffects.Add(c.id)).attemptedThisStep==0 &&
              !uncertain.TryBegin(new[]{new HprCueDefinition("restart",0)},1,
                  out var uncertainWhy) &&
              sideEffects.SequenceEqual(new[]{"first","throws"}),
              "uncertain callback after possible effect NEVER auto-retried");
        var recursive=Begin(new[]{new HprCueDefinition("outer",0),
                                  new HprCueDefinition("later",.2f)});
        int recursiveCalls=0;
        var outer=recursive.Advance(1,c=>
        {
            recursiveCalls++;
            if(c.id=="outer")
            {
                var nested=recursive.Advance(1,cc=>recursiveCalls+=100);
                Check(nested.status=="INCOMPLETE"&&nested.attemptedThisStep==0,
                      "callback reentrancy never commits nested duplicate effects");
            }
        });
        Check(outer.status=="ADVANCED"&&recursiveCalls==2,
              "outer source scheduler safely continues after denied reentrancy");
        var zeroToEnd=Begin(new[]{new HprCueDefinition("last",5)},5);
        var last=zeroToEnd.Advance(5,c=>order.Add(c.id));
        Check(last.status=="COMPLETE"&&last.attemptedThisStep==1 &&
              last.attemptedCues[0].id=="last",
              "exact final-duration cue included before terminal completion");
    }
    private static void CancellationBoundaries()
    {
        var source=new[]{new HprCueDefinition("first",1),
                         new HprCueDefinition("second",2),
                         new HprCueDefinition("third",3)};
        var clock=Begin(source,5);
        var seen=new List<string>();
        var result=clock.Advance(5,c=>{
            seen.Add(c.id);
            clock.StopWithoutReplay();
        });
        Check(result.status=="STOPPED" && !clock.Running &&
              result.attemptedThisStep==1 && clock.Remaining==2 &&
              seen.SequenceEqual(new[]{"first"}) && clock.ElapsedSeconds==1,
              "callback stop must prevent later due cues in SAME catch-up frame");
        Check(!clock.Resume() && clock.Advance(5,c=>seen.Add(c.id)).attemptedThisStep==0,
              "cancelled run cannot resume or replay");
        clock=Begin(source,5);
        var failed=clock.Advance(5,c=>{
            clock.StopWithoutReplay();
            throw new InvalidOperationException("effect may have happened");
        });
        Check(failed.status=="UNCERTAIN" && clock.Uncertain && !clock.Running &&
              clock.ElapsedSeconds==1 && clock.Remaining==2,
              "callback exception outranks cancellation and records attempted cue time");
        clock.StopWithoutReplay();
        Check(clock.Advance(1,c=>{}).status=="UNCERTAIN",
              "subsequent polling must preserve uncertainty");
        clock=Begin(source,5);
        var immutable=clock.Advance(1,c=>{c.id="forged";c.atSeconds=99;c.sourceIndex=-1;});
        Check(immutable.attemptedCues.Count==1 && immutable.attemptedCues[0].id=="first" &&
              immutable.attemptedCues[0].atSeconds==1 && immutable.attemptedCues[0].sourceIndex==0,
              "mutable listener payload cannot corrupt attempted-cue evidence");
        clock=Begin(source,5);
        var done=clock.Advance(5,c=>{});
        string message=clock.Message;
        clock.StopWithoutReplay();
        Check(done.status=="COMPLETE" && clock.Message==message,
              "stop after completion must not overwrite genuine completion");
    }
    private static void RandomizedStopBoundaries()
    {
        var random=new Random(271209);
        for(int n=0;n<120;n++)
        {
            int count=random.Next(2,256);
            var plan=Enumerable.Range(0,count)
                .Select(i=>new HprCueDefinition("cue_"+i,random.Next(0,21)/4f))
                .ToArray();
            var ordered=plan.OrderBy(x=>x.atSeconds).ThenBy(x=>x.id,StringComparer.Ordinal).ToArray();
            int limit=random.Next(1,count);
            var clock=Begin(plan,5);
            var seen=new List<string>();
            var report=clock.Advance(5,c=>{
                seen.Add(c.id);
                if(seen.Count==limit)clock.StopWithoutReplay();
            });
            Check(report.status=="STOPPED" && report.attemptedTotal==limit &&
                  clock.Remaining==count-limit && seen.SequenceEqual(ordered.Take(limit).Select(x=>x.id)) &&
                  report.elapsedSeconds==ordered[limit-1].atSeconds,
                  "randomized cancellation fences exact prefix even at tied timestamps");
            Check(clock.Advance(0,c=>seen.Add(c.id)).attemptedThisStep==0 && seen.Count==limit,
                  "cancelled random plan cannot deliver a tied or later cue");
        }
    }
    private static void InvalidPlans()
    {
        Reject(null,10,"null cues");
        Reject(new List<HprCueDefinition>(),10,"zero events");
        Reject(new[]{new HprCueDefinition("a",1)},0,"zero duration");
        Reject(new[]{new HprCueDefinition("a",1)},601,"excessive duration");
        Reject(new[]{new HprCueDefinition("a",1)},float.NaN,"nan duration");
        Reject(new[]{new HprCueDefinition("a",1)},float.PositiveInfinity,"infinite duration");
        Reject(new[]{new HprCueDefinition("",1)},10,"empty cue id");
        Reject(new[]{new HprCueDefinition("b bad",1)},10,"space cue id");
        Reject(new[]{new HprCueDefinition("x\ninjection",1)},10,"newline cue id");
        Reject(new[]{new HprCueDefinition(new string('a',65),1)},10,"oversize ID");
        Reject(new[]{new HprCueDefinition("x",-1)},10,"negative cue timestamp");
        Reject(new[]{new HprCueDefinition("x",11)},10,"cue after duration");
        Reject(new[]{new HprCueDefinition("x",float.PositiveInfinity)},10,"infinite cue time");
        Reject(new[]{new HprCueDefinition("x",float.NaN)},10,"nan cue time");
        Reject(new[]{new HprCueDefinition("a",1),new HprCueDefinition("a",2)},10,"duplicate event IDs");
        Reject(new HprCueDefinition[]{null},10,"null cue entry");
        var many=Enumerable.Range(0,HprCueClock.MaxCues+1)
            .Select(i=>new HprCueDefinition("item"+i,i%8)).ToArray();
        Reject(many,10,"bounded max entries");
    }
    private static void RandomizedCatchup()
    {
        var random=new Random(110729);
        int configurations=0;
        for(int caseNumber=0;caseNumber<260;caseNumber++)
        {
            var plan=new List<HprCueDefinition>();
            int amount=random.Next(1,180);
            float duration=10+random.Next(15);
            for(int i=0;i<amount;i++)
            {
                int tick=random.Next(0,(int)duration*20+1);
                plan.Add(new HprCueDefinition("cue_"+caseNumber+"_"+i,tick/20f));
            }
            var expected=plan.OrderBy(x=>x.atSeconds)
                .ThenBy(x=>x.id,StringComparer.Ordinal).Select(x=>x.id).ToArray();
            var slow=Begin(plan,duration);
            var fast=Begin(plan,duration);
            var slowOrder=new List<string>();
            var fastOrder=new List<string>();
            var oneJump=fast.Advance(duration,c=>fastOrder.Add(c.id));
            Check(oneJump.status=="COMPLETE"&&fastOrder.SequenceEqual(expected),
                  "lag jump attempts ALL planned cues in stable order");
            var elapsed=0f;
            while(slow.Running)
            {
                float step=Math.Min(.05f,duration-elapsed);
                if(step<.001f)step=1f;
                var report=slow.Advance(step,c=>slowOrder.Add(c.id));
                Check(report.status!="UNCERTAIN"&&
                      report.attemptedThisStep<=amount,
                      "small-frame source callback run bounded and nonexceptional");
                elapsed+=step;
                if(elapsed>duration+2)
                    throw new Exception("Random plan loops past bounded time.");
            }
            Check(slowOrder.SequenceEqual(fastOrder)&&
                  fastOrder.Distinct(StringComparer.Ordinal).Count()==amount,
                  "tiny-frame and huge-frame cue delivery same exactly-once ordered IDs");
            Check(slow.AttemptedTotal==amount&&fast.AttemptedTotal==amount &&
                  slow.Remaining==0&&fast.Remaining==0,
                  "both timelines commit exactly one callback attempt per source cue");
            configurations++;
        }
        Console.WriteLine("ORIGINAL_CUE_CLOCK_RANDOM_FRAME_CATCHUP_PROFILES="+configurations);
    }
    public static void Main()
    {
        FixedScenarios();CancellationBoundaries();RandomizedStopBoundaries();InvalidPlans();RandomizedCatchup();
        Console.WriteLine("ORIGINAL_PRIVATE_DETERMINISTIC_CUE_CLOCK_CSHARP_QA_PASS assertions="+checks);
        Console.WriteLine("AT_MOST_ONCE_LOCAL_ATTEMPT_NOT_NETWORK_EFFECT_OR_ANIMATOR_TIMELINE_CORRECTNESS");
    }
}
