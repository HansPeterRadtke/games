// Copyright (c) Multiverse. ORIGINAL private evaluation-only source.
// Bounded deterministic gameplay cue delivery, not Animator/Timeline binding.
// At-most-once callback *attempt* per run. No durability or network exactly-once.
using System;
using System.Collections.Generic;

namespace HPR.CueClock
{
    [Serializable]
    public sealed class HprCueDefinition
    {
        public string id;
        public float atSeconds;
        public HprCueDefinition(){}
        public HprCueDefinition(string id,float atSeconds)
        {this.id=id;this.atSeconds=atSeconds;}
    }
    [Serializable]
    public sealed class HprCueFire
    {
        public string id;
        public float atSeconds;
        public int sourceIndex;
    }
    [Serializable]
    public sealed class HprCueClockReport
    {
        public string schema="hpr-cue-clock-catchup-v1";
        public string status="INCOMPLETE";
        public string reason="Not started.";
        public double elapsedSeconds;
        public float plannedDurationSeconds;
        public int totalCues;
        public int attemptedTotal;
        public int attemptedThisStep;
        public bool active;
        public bool paused;
        public bool uncertainCallbackEffect;
        public List<HprCueFire> attemptedCues=new List<HprCueFire>();
        public string limitations=
            "Explicit caller-controlled gameplay wall-clock time, not Animator state normalized time, " +
            "Timeline binding, presentation frame visibility, physics, networking, durable storage, " +
            "cross-session exactly-once effects or automatic replay. All missed elapsed-time cues " +
            "are attempted in deterministic order in ONE catch-up frame unless stopped at a callback boundary. UnityEvent " +
            "callbacks may have external side effects and may throw after partial effects: those " +
            "are UNCERTAIN and are never retried automatically.";
    }
    public sealed class HprCueClock
    {
        public const int MaxCues=256;
        public const float MaxDurationSeconds=600f;
        public const int MaxIdLength=64;
        private sealed class PlanEntry
        {
            public string id;
            public float time;
            public int index;
        }
        private List<PlanEntry> entries;
        private double elapsed;
        private float duration;
        private int cursor;
        private bool started;
        private bool running;
        private bool paused;
        private bool uncertain;
        private bool dispatching;
        private bool stopRequested;
        private int attempted;
        private string message="Not started.";

        private static bool Finite(float value)=>
            !float.IsNaN(value)&&!float.IsInfinity(value);
        private static bool ValidId(string id)
        {
            if(string.IsNullOrEmpty(id) || id.Length>MaxIdLength)return false;
            for(int i=0;i<id.Length;i++)
            {
                char c=id[i];
                if(!((c>='A'&&c<='Z')||(c>='a'&&c<='z')||
                     (c>='0'&&c<='9')||c=='_'||c=='-'||c=='.'))
                    return false;
            }
            return true;
        }
        public static bool Validate(IList<HprCueDefinition> cues,float seconds,
            out string reason)
        {
            List<PlanEntry> unused;
            return TryBuild(cues,seconds,out unused,out reason);
        }
        private static bool TryBuild(IList<HprCueDefinition> cues,float seconds,
            out List<PlanEntry> built,out string reason)
        {
            built=null;
            reason="Unusable cue definition.";
            if(!Finite(seconds)||seconds<=0||seconds>MaxDurationSeconds ||
               cues==null || cues.Count<1 || cues.Count>MaxCues)
            {
                reason="Duration or cue count missing, nonfinite or out of bounded range.";
                return false;
            }
            var seen=new HashSet<string>(StringComparer.Ordinal);
            var plan=new List<PlanEntry>(cues.Count);
            for(int i=0;i<cues.Count;i++)
            {
                var cue=cues[i];
                if(cue==null || !ValidId(cue.id) || !Finite(cue.atSeconds) ||
                   cue.atSeconds<0||cue.atSeconds>seconds ||
                   !seen.Add(cue.id))
                {
                    reason="Invalid, duplicate, nonfinite or out-of-duration cue ID/time.";
                    return false;
                }
                plan.Add(new PlanEntry{
                    id=cue.id,time=cue.atSeconds,index=i});
            }
            // Stable total order across machine and scene frame cadence:
            // time, ordinal ID, then original source entry index.
            plan.Sort((a,b)=>
            {
                int diff=a.time.CompareTo(b.time);
                if(diff!=0)return diff;
                diff=string.CompareOrdinal(a.id,b.id);
                return diff!=0?diff:a.index.CompareTo(b.index);
            });
            built=plan;
            reason="Validated explicit finite bounded cue timeline.";
            return true;
        }
        public bool Running {get{return running;}}
        public bool Paused {get{return paused;}}
        public bool Uncertain {get{return uncertain;}}
        public double ElapsedSeconds {get{return elapsed;}}
        public int AttemptedTotal {get{return attempted;}}
        public int Remaining {get{return entries==null?0:entries.Count-cursor;}}
        public string Message {get{return message;}}

        // A used or uncertain instance cannot silently start over. To run a
        // deliberate second take, the author must make a NEW HprCueClock.
        public bool TryBegin(IList<HprCueDefinition> cues,
            float durationSeconds,out string reason)
        {
            if(started)
            {
                reason="This cue clock was already started. Create a new instance for an intentional new take.";
                return false;
            }
            if(!TryBuild(cues,durationSeconds,out var validated,out reason))
                return false;
            entries=validated;
            duration=durationSeconds;
            elapsed=0;
            cursor=0;
            attempted=0;
            running=true;
            paused=false;
            uncertain=false;
            dispatching=false;
            stopRequested=false;
            started=true;
            message="Started with explicit source clock; zero-time cues require Advance(0).";
            return true;
        }
        public void Pause()
        {
            if(running&&!dispatching)paused=true;
        }
        public bool Resume()
        {
            if(!running||dispatching)return false;
            paused=false;
            return true;
        }
        public void StopWithoutReplay()
        {
            if(!running)return;
            if(dispatching)
            {
                // A callback may end its own sequence. Defer mutation until
                // the current invocation returns, but never start another cue.
                stopRequested=true;
                message="Stop requested; current callback may finish. Remaining cues will be omitted.";
                return;
            }
            running=false;
            paused=false;
            message="Stopped without replay. Unattempted cues remain omitted.";
        }
        private HprCueClockReport Snapshot(string status,string reason,
            List<HprCueFire> due)
        {
            return new HprCueClockReport {
                status=status,reason=reason,
                elapsedSeconds=elapsed,plannedDurationSeconds=duration,
                totalCues=entries==null?0:entries.Count,
                attemptedTotal=attempted,attemptedThisStep=due.Count,
                active=running,paused=paused,
                uncertainCallbackEffect=uncertain,attemptedCues=due};
        }
        // Delivers all cues whose explicit time is <= NEW elapsed time.
        // Processing a long frame cannot silently skip an earlier cue.
        // Attempt cursor increments BEFORE invoking a callback: if callback
        // throws after an irreversible effect, never automatically repeat it.
        // Caller only knows it was ATTEMPTED, not that external effects took.
        public HprCueClockReport Advance(float deltaSeconds,
            Action<HprCueFire> callback)
        {
            var due=new List<HprCueFire>();
            if(!running || dispatching)
                return Snapshot(uncertain?"UNCERTAIN":"INCOMPLETE",
                    dispatching?"Recursive callback dispatch is forbidden.":
                    uncertain?message:
                    "Clock not active; explicit new instance required.",due);
            if(paused)
                return Snapshot("PAUSED","Clock intentionally paused.",due);
            if(callback==null || !Finite(deltaSeconds)||deltaSeconds<0 ||
               deltaSeconds>MaxDurationSeconds)
            {
                running=false;
                message="Invalid callback or nonfinite, negative or excessive advance. No cue sent.";
                return Snapshot("INCOMPLETE",message,due);
            }
            double next=Math.Min((double)duration,elapsed+(double)deltaSeconds);
            if(double.IsInfinity(next)||double.IsNaN(next)||next<elapsed)
            {
                running=false;
                message="Unsafe time arithmetic. No callback attempted.";
                return Snapshot("INCOMPLETE",message,due);
            }
            dispatching=true;
            try
            {
                while(cursor<entries.Count && entries[cursor].time<=next)
                {
                    PlanEntry entry=entries[cursor++];
                    var fired=new HprCueFire{
                        id=entry.id,atSeconds=entry.time,
                        sourceIndex=entry.index};
                    // Even an exception that happens AFTER external effects
                    // must never cause an implicit second invocation.
                    due.Add(fired);
                    attempted++;
                    // Keep the report independent from mutable callback input.
                    // Only this source entry determines the recorded progress.
                    elapsed=Math.Max(elapsed,(double)entry.time);
                    try{callback(new HprCueFire{
                        id=entry.id,atSeconds=entry.time,sourceIndex=entry.index});}
                    catch(Exception e)
                    {
                        uncertain=true;
                        running=false;
                        paused=false;
                        message="Callback "+entry.id+
                            " threw "+e.GetType().Name+
                            "; external side effects uncertain; no automatic retry.";
                        return Snapshot("UNCERTAIN",message,due);
                    }
                    if(stopRequested)
                    {
                        running=false;
                        paused=false;
                        message="Stopped at callback boundary. Remaining cues omitted without replay.";
                        return Snapshot("STOPPED",message,due);
                    }
                }
                elapsed=next;
                if(next>=duration)
                {
                    running=false;
                    message="Explicit cue run completed. Each scheduled callback was attempted at most once.";
                    return Snapshot("COMPLETE",message,due);
                }
                message=due.Count==0?
                    "Advanced without a due cue.":
                    "Caught up all due cues in deterministic source order; external effects unverified.";
                return Snapshot("ADVANCED",message,due);
            }
            finally{dispatching=false;}
        }
    }
}
