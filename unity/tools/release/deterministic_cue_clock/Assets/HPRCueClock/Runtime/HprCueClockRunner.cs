// Copyright (c) Multiverse. ORIGINAL private source-only Unity component.
// Uses explicit wall-clock delta, not Animator normalized-time semantics.
// Does not touch scenes, assets, Animator, Timeline, Rigidbody, or files.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace HPR.CueClock
{
    [Serializable]
    public sealed class HprUnityCue
    {
        public string id;
        public float atSeconds;
        public UnityEvent onDue=new UnityEvent();
    }

    [DisallowMultipleComponent]
    [AddComponentMenu("HPR/Deterministic Cue Catchup Runner")]
    public sealed class HprCueClockRunner:MonoBehaviour
    {
        [SerializeField] private bool playOnStart=false;
        [SerializeField] private float durationSeconds=10f;
        [SerializeField] private List<HprUnityCue> cues=
            new List<HprUnityCue>();

        private HprCueClock clock;
        private Dictionary<string,UnityEvent> frozenCallbackRefs;
        private HprCueClockReport last;
        private string status="Not started.";
        private bool uncertainLogged;

        public string Status {get{return status;}}
        public HprCueClockReport LastReport {get{return last;}}
        public bool Running {get{return clock!=null&&clock.Running;}}
        public bool Uncertain {get{return clock!=null&&clock.Uncertain;}}
        public double ElapsedSeconds {get{
            return clock==null?0:clock.ElapsedSeconds;
        }}
        public int AttemptedCues {get{
            return clock==null?0:clock.AttemptedTotal;
        }}

        private bool TrySnapshot(out List<HprCueDefinition> plan,
            out Dictionary<string,UnityEvent> callbacks,out string reason)
        {
            plan=null;callbacks=null;reason="No complete cue definition.";
            if(cues==null || cues.Count==0 || cues.Count>HprCueClock.MaxCues)
            {
                reason="Cue list missing or out of bounded range.";
                return false;
            }
            var entries=new List<HprCueDefinition>(cues.Count);
            var destinations=new Dictionary<string,UnityEvent>(
                StringComparer.Ordinal);
            foreach(var cue in cues)
            {
                if(cue==null || cue.onDue==null)
                {
                    reason="Missing cue or UnityEvent destination.";return false;
                }
                entries.Add(new HprCueDefinition(cue.id,cue.atSeconds));
                if(cue.id==null || destinations.ContainsKey(cue.id))
                {
                    reason="Missing or duplicate cue ID.";return false;
                }
                destinations.Add(cue.id,cue.onDue);
            }
            if(!HprCueClock.Validate(entries,durationSeconds,out reason))
                return false;
            plan=entries;
            callbacks=destinations;
            return true;
        }

        public bool ValidateSourceWithoutEffects(out string reason)
        {
            List<HprCueDefinition> plan;
            Dictionary<string,UnityEvent> callbacks;
            return TrySnapshot(out plan,out callbacks,out reason);
        }

        // Never silently restart a stopped or uncertain clock. Any true
        // re-run requires a separately created new HprCueClockRunner.
        public bool TryBegin()
        {
            if(clock!=null)
            {
                status=clock.Uncertain?"UNCERTAIN: "+clock.Message:
                    "Already ran or running; this component will not replay callbacks.";
                return false;
            }
            if(!isActiveAndEnabled)
            {
                status="INCOMPLETE: activate the component before starting.";
                return false;
            }
            if(!TrySnapshot(out var plan,out var callbacks,out string reason))
            {
                status="INCOMPLETE source: "+reason;
                return false;
            }
            var next=new HprCueClock();
            if(!next.TryBegin(plan,durationSeconds,out reason))
            {
                status="INCOMPLETE start: "+reason;
                return false;
            }
            clock=next;
            frozenCallbackRefs=callbacks;
            status="Cue clock started with explicit relative time zero.";
            return true;
        }

        public HprCueClockReport Advance(float deltaSeconds)
        {
            if(clock==null)
            {
                last=new HprCueClockReport{
                    status="INCOMPLETE",
                    reason="Explicit TryBegin required before advancing.",
                };
                status=last.reason;
                return last;
            }
            // Unity's Update normally stops on disable, but callers can still
            // invoke public methods directly. Fail closed before any callback.
            if(!isActiveAndEnabled)clock.StopWithoutReplay();
            last=clock.Advance(deltaSeconds,cue=>
            {
                // The pending cue IDs are copied at Begin; external changes to
                // original serialized cue list cannot create a NEW cue in
                // this run. UnityEvent delegates themselves are references:
                // external listener mutation is not frozen or certified.
                UnityEvent receiver=frozenCallbackRefs[cue.id];
                receiver.Invoke();
                // OnDisable normally requests this synchronously; also guard
                // a component made inactive by the callback before another cue.
                if(!this || !isActiveAndEnabled)clock.StopWithoutReplay();
            });
            status=last.status+": "+last.reason;
            // Repeated user code polling a failed run must NOT spam one
            // diagnostic per frame for the SAME uncertain external effect.
            if(last.uncertainCallbackEffect && !uncertainLogged)
            {
                uncertainLogged=true;
                Debug.LogError("HPR Cue Clock callback UNCERTAIN: "+
                    "external effect may already have happened. "+
                    "No automatic retry. "+last.reason,this);
            }
            return last;
        }
        public void Pause()
        {
            if(clock!=null)clock.Pause();
        }
        public bool Resume()
        {
            return clock!=null && clock.Resume();
        }
        public void StopWithoutReplay()
        {
            if(clock==null)
            {
                status="Not started. No cues or external effects to stop.";
                return;
            }
            clock.StopWithoutReplay();
            status=clock.Uncertain?"UNCERTAIN: "+clock.Message:clock.Message;
        }
        private void OnDisable()
        {
            if(clock!=null && clock.Running)StopWithoutReplay();
        }
        private void Start()
        {
            if(playOnStart)TryBegin();
        }
        private void Update()
        {
            if(clock!=null && clock.Running && !clock.Paused)
                Advance(Time.deltaTime);
        }
    }
}
