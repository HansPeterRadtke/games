// Copyright (c) Multiverse. First-party private Unity game-scene preview.
// Source-level only. No physics, real machine, collision or Player certification.
using System;
using UnityEngine;

namespace HPR.CargoContact
{
    [DisallowMultipleComponent]
    [AddComponentMenu("HPR/Cargo Contact Sequence Player")]
    public sealed class HprCargoContactPlayer : MonoBehaviour
    {
        [SerializeField] private Transform carrier=null;
        [SerializeField] private Transform fork=null;
        [SerializeField] private Transform cargo=null;
        [SerializeField] private HprCargoContactPlan profile=
            HprCargoContactExamples.DefaultPickupAndDock();
        [SerializeField] private bool playOnStart=false;
        [SerializeField] private float maximumExternalPoseDrift=0.25f;

        private HprCargoContactPlan playback;
        private HprCargoContactFrame lastFrame;
        private float elapsed;
        private bool running;
        private bool paused;
        private string error="Not playing.";
        // Rendering one jump from approach to completed dock is NOT a
        // six-stage animation. Do not silently skip source contact states
        // after a hitch, time-scale change or a bad caller-supplied delta.
        // Stop unchanged; user can explicitly restart a new valid sequence.
        public const float MaxVisibleFrameSeconds=0.20f;

        public HprCargoContactFrame LastFrame { get { return lastFrame; } }
        public bool Running { get { return running; } }
        public bool Paused { get { return paused; } }
        public string Status { get { return error; } }
        public float ElapsedSeconds { get { return elapsed; } }
        // Source-only, no transform writes; used to scale the Inspector to
        // the actual authored take, rather than an unusable 360-second range.
        public float PlannedTotalSeconds
        {
            get
            {
                string why;
                return HprCargoContactPlanner.Validate(profile,out why)
                    ? HprCargoContactPlanner.TotalSeconds(profile) : 0f;
            }
        }

        private static HprCargoPoint ToPoint(Vector3 v)=>
            new HprCargoPoint(v.x,v.y,v.z);
        private static Vector3 ToVector(HprCargoPoint p)=>
            new Vector3(p.x,p.y,p.z);
        private static bool IsFinite(float v)=>
            !float.IsNaN(v)&&!float.IsInfinity(v);

        public HprCargoContactFrame InspectAt(float seconds)
        {
            // Intentional: inspection is a pure calculation and NEVER moves
            // or creates Scene objects in Edit Mode or Play Mode.
            return HprCargoContactPlanner.Sample(profile,seconds);
        }

        private bool Reject(string why)
        {
            running=false;
            paused=false;
            error=why;
            return false;
        }
        private static bool NeutralWorldPose(Transform node)
        {
            // Simple world-offset choreography cannot account for arbitrary
            // world rotation or non-unit scale of a control root. A customer
            // may keep rotated/scaled visual mesh children under neutral
            // carrier, fork and cargo control roots.
            return Quaternion.Angle(node.rotation,Quaternion.identity)<=0.5f &&
                   Vector3.Distance(node.lossyScale,Vector3.one)<=0.001f;
        }
        private bool CheckObjects(out string why)
        {
            why=null;
            if(!carrier || !fork || !cargo ||
               ReferenceEquals(carrier,fork) ||
               ReferenceEquals(carrier,cargo) ||
               ReferenceEquals(fork,cargo))
            {
                why="Assign three DISTINCT existing carrier, fork and cargo Transforms.";
                return false;
            }
            // A cargo must begin independent of the fork hierarchy. Runtime
            // never reparents it and never synthesizes contact/collider size.
            if(cargo.IsChildOf(carrier) || cargo.IsChildOf(fork) ||
               carrier.IsChildOf(fork) || carrier.IsChildOf(cargo) ||
               fork.IsChildOf(cargo))
            {
                why="Unsupported nested hierarchy would move cargo or carrier before contact.";
                return false;
            }
            if(carrier.GetComponentInParent<Rigidbody>() ||
               fork.GetComponentInParent<Rigidbody>() ||
               cargo.GetComponentInParent<Rigidbody>())
            {
                why="Physics Rigidbody hierarchy detected. This is a Transform-only scripted preview; no automatic physics takeover.";
                return false;
            }
            if(!NeutralWorldPose(carrier) || !NeutralWorldPose(fork) ||
               !NeutralWorldPose(cargo))
            {
                why="Rotated or scaled control Transform root unsupported by this world-offset-only sequence. Use unrotated unit-scale control roots.";
                return false;
            }
            if(!IsFinite(maximumExternalPoseDrift) ||
               maximumExternalPoseDrift<0.001f ||
               maximumExternalPoseDrift>0.5f)
            {
                why="Out-of-range external pose drift limit.";
                return false;
            }
            return true;
        }
        private bool Near(Vector3 actual,HprCargoPoint expected,float max)=>
            HprCargoPoint.Distance(ToPoint(actual),expected)<=max;

        private bool CheckInitialScene(HprCargoContactPlan plan,
            out string why)
        {
            why=null;
            if(!Near(carrier.position,plan.carrierStart,plan.contactTolerance) ||
               !Near(fork.position,plan.carrierStart+plan.idleForkLocal,
                     plan.contactTolerance) ||
               !Near(cargo.position,plan.cargoPickupContact,
                     plan.contactTolerance))
            {
                why="Existing scene source poses are not aligned to the configured pickup/contact anchors. Refused to teleport cargo or fork.";
                return false;
            }
            return true;
        }
        private bool TryApply(HprCargoContactFrame frame)
        {
            if(frame==null || frame.status!="SAMPLED_WITH_LIMITS")
                return Reject("No valid bounded source frame; scene unchanged.");
            if(!CheckObjects(out string why))
                return Reject(why);
            // Never fight another moving authoring script, animation, or
            // desynchronised source hierarchy: fail before any update.
            if(lastFrame!=null &&
               (!Near(carrier.position,lastFrame.carrier,maximumExternalPoseDrift) ||
                !Near(fork.position,lastFrame.fork,maximumExternalPoseDrift) ||
                !Near(cargo.position,lastFrame.cargo,maximumExternalPoseDrift)))
                return Reject("Scene objects moved externally since last frame; refusing conflicting control.");
            // World-space values are evaluated together; fork may be a child
            // of carrier but grounded cargo must remain independent. Never
            // parent or unparent, snap to arbitrary geometry or modify assets.
            carrier.position=ToVector(frame.carrier);
            fork.position=ToVector(frame.fork);
            cargo.position=ToVector(frame.cargo);
            lastFrame=frame;
            error=frame.phase=="COMPLETE"?
                "Sequence complete; cargo at explicit dock support.":
                "Preview playing; collision geometry and physics unchecked.";
            if(frame.phase=="COMPLETE")running=false;
            return true;
        }
        public bool TryBegin()
        {
            if(running)return true;
            if(!CheckObjects(out string why))return Reject(why);
            if(!HprCargoContactPlanner.Validate(profile,out why))
                return Reject(why);
            if(!CheckInitialScene(profile,out why))return Reject(why);
            playback=profile.Copy();
            elapsed=0;
            paused=false;
            running=true;
            lastFrame=null;
            return TryApply(HprCargoContactPlanner.Sample(playback,0));
        }
        public bool Advance(float deltaSeconds)
        {
            if(!running || paused)return false;
            if(!IsFinite(deltaSeconds) || deltaSeconds<0)
                return Reject("Invalid/nonfinite or negative frame delta; no scene update.");
            if(deltaSeconds>MaxVisibleFrameSeconds)
                return Reject("Skipped visual frame exceeds maximum allowed pose step; stopped at previous contact pose without teleporting cargo.");
            float next=Math.Min(HprCargoContactPlanner.TotalSeconds(playback),
                elapsed+deltaSeconds);
            // elapsed only commits after the corresponding pose has applied.
            var frame=HprCargoContactPlanner.Sample(playback,next);
            if(!TryApply(frame))return false;
            elapsed=next;
            return true;
        }
        public void Pause(){if(running)paused=true;}
        public bool Resume()
        {
            if(!running)return false;
            paused=false;
            return true;
        }
        public void StopWithoutReset()
        {
            // Leave current objects exactly where they are; the caller owns
            // further continuation and must resolve any in-air cargo.
            running=false;
            paused=false;
            error="Stopped without moving, resetting, or detaching scene objects.";
        }
        private void Start()
        {
            if(playOnStart)TryBegin();
        }
        private void Update()
        {
            if(running && !paused)Advance(Time.deltaTime);
        }
        [ContextMenu("Inspect Cargo Contact Profile (Read Only)")]
        private void InspectProfile()
        {
            string why;
            if(HprCargoContactPlanner.Validate(profile,out why))
                Debug.Log("HPR Cargo Contact: valid geometry anchors for source choreography only, no collision checks.",this);
            else
                Debug.LogWarning("HPR Cargo Contact source profile invalid: "+why,this);
        }
    }
}
