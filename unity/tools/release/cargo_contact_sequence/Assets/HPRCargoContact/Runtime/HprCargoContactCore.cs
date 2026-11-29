// Copyright (c) Multiverse. Original first-party private evaluation source.
// Explicit six-phase kinematic cargo transfer for game scenes and previews.
// Not physical collision avoidance, robotic safety or a machine controller.
using System;

namespace HPR.CargoContact
{
    [Serializable]
    public struct HprCargoPoint
    {
        public float x,y,z;
        public HprCargoPoint(float x,float y,float z)
        {this.x=x;this.y=y;this.z=z;}
        public static HprCargoPoint operator +(HprCargoPoint a,HprCargoPoint b)=>
            new HprCargoPoint(a.x+b.x,a.y+b.y,a.z+b.z);
        public static HprCargoPoint operator -(HprCargoPoint a,HprCargoPoint b)=>
            new HprCargoPoint(a.x-b.x,a.y-b.y,a.z-b.z);
        public static HprCargoPoint operator *(HprCargoPoint a,float b)=>
            new HprCargoPoint(a.x*b,a.y*b,a.z*b);
        public static float Distance(HprCargoPoint a,HprCargoPoint b)
        {
            double dx=(double)a.x-b.x,dy=(double)a.y-b.y,
                dz=(double)a.z-b.z;
            return (float)Math.Sqrt(dx*dx+dy*dy+dz*dz);
        }
        public static HprCargoPoint Lerp(HprCargoPoint a,HprCargoPoint b,float t)=>
            a+(b-a)*t;
    }
    [Serializable]
    public sealed class HprCargoContactPlan
    {
        // Explicit WORLD positions; no automatic snapping or model dimensions.
        public HprCargoPoint carrierStart=new HprCargoPoint(-3,0,0);
        public HprCargoPoint carrierAtPickup=new HprCargoPoint(0,0,0);
        public HprCargoPoint carrierAtDock=new HprCargoPoint(6,0,0);
        public HprCargoPoint idleForkLocal=new HprCargoPoint(0,0.05f,0);
        public HprCargoPoint engagedForkLocal=new HprCargoPoint(0,0.20f,0.50f);
        public HprCargoPoint cargoContactOffset=new HprCargoPoint(0,0.25f,0);
        public HprCargoPoint cargoPickupContact=new HprCargoPoint(0,0.45f,0.50f);
        public HprCargoPoint cargoDockContact=new HprCargoPoint(6,0.45f,0.50f);
        public float liftHeight=1.0f;
        public float approachSeconds=4.0f;
        public float engageSeconds=1.0f;
        public float liftSeconds=2.0f;
        public float travelSeconds=7.0f;
        public float lowerSeconds=2.0f;
        public float retractSeconds=1.0f;
        public float maxCarrierSpeed=2.0f;
        public float maxForkSpeed=1.5f;
        public float contactTolerance=0.03f;
        // All properties and points are value-only. Clone for a fixed playback
        // snapshot so external configuration edits cannot change a live take.
        public HprCargoContactPlan Copy()=>
            (HprCargoContactPlan)MemberwiseClone();
    }
    [Serializable]
    public sealed class HprCargoContactFrame
    {
        public string status="INCOMPLETE";
        public string phase="NONE";
        public string reason="Not evaluated.";
        public float sampleSeconds;
        public float totalSeconds;
        public HprCargoPoint carrier;
        public HprCargoPoint fork;
        public HprCargoPoint cargo;
        public bool cargoAttached;
        public bool cargoOnSupport;
        public float stageFraction;
        public string limitations="Author-controlled WORLD-coordinate kinematic game motion only. Does not validate mesh contact, forks passing through colliders, cargo dimensions, ground geometry, physics, vehicle steering/rotation, obstacles, acceleration, Rigidbody constraints, real robot safety or runtime build compatibility. A registered pickup/dock contact position is required; no auto-snap.";
    }
    public static class HprCargoContactPlanner
    {
        public const float MaximumCoordinate=10000;
        public const float MaximumDuration=360;
        private static bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
        private static bool Finite(HprCargoPoint a)=>
            Finite(a.x)&&Finite(a.y)&&Finite(a.z)&&
            Math.Abs(a.x)<=MaximumCoordinate&&
            Math.Abs(a.y)<=MaximumCoordinate&&
            Math.Abs(a.z)<=MaximumCoordinate;
        private static bool Range(float x,float lower,float upper)=>
            Finite(x)&&x>=lower&&x<=upper;
        private static bool Match(HprCargoPoint a,HprCargoPoint b,float tolerance)=>
            HprCargoPoint.Distance(a,b)<=tolerance;
        private static HprCargoPoint Lift(float y)=>
            new HprCargoPoint(0,y,0);
        public static bool Validate(HprCargoContactPlan p,out string why)
        {
            why="Unspecified invalid contact profile.";
            if(p==null){why="Missing definition.";return false;}
            if(!Finite(p.carrierStart)||!Finite(p.carrierAtPickup)||
               !Finite(p.carrierAtDock)||!Finite(p.idleForkLocal)||
               !Finite(p.engagedForkLocal)||!Finite(p.cargoContactOffset)||
               !Finite(p.cargoPickupContact)||!Finite(p.cargoDockContact))
            {
                why="Nonfinite or out-of-range model coordinates.";return false;
            }
            if(!Range(p.liftHeight,0.01f,20.0f) ||
               !Range(p.approachSeconds,0.05f,120.0f) ||
               !Range(p.engageSeconds,0.05f,120.0f) ||
               !Range(p.liftSeconds,0.05f,120.0f) ||
               !Range(p.travelSeconds,0.05f,120.0f) ||
               !Range(p.lowerSeconds,0.05f,120.0f) ||
               !Range(p.retractSeconds,0.05f,120.0f) ||
               !Range(p.maxCarrierSpeed,0.01f,50.0f) ||
               !Range(p.maxForkSpeed,0.01f,30.0f) ||
               !Range(p.contactTolerance,0.001f,0.15f))
            {
                why="Duration, lift, velocity or contact tolerance invalid.";return false;
            }
            var total=TotalSeconds(p);
            if(!Finite(total)||total>MaximumDuration)
            {
                why="Combined phase durations exceed bounded source playback.";return false;
            }
            var sourceFork=p.carrierAtPickup+p.engagedForkLocal;
            var destinationFork=p.carrierAtDock+p.engagedForkLocal;
            if(!Finite(sourceFork) || !Finite(destinationFork) ||
               !Finite(sourceFork+Lift(p.liftHeight)) ||
               !Finite(destinationFork+Lift(p.liftHeight)) ||
               !Finite(p.cargoPickupContact+Lift(p.liftHeight)) ||
               !Finite(p.cargoDockContact+Lift(p.liftHeight)))
            {
                why="Calculated fork/cargo poses exceed finite bounded world coordinates.";
                return false;
            }
            // Both source and final target are explicit. Refuse to move the
            // load if model anchors cannot reach each without teleporting.
            if(!Match(sourceFork+p.cargoContactOffset,
                      p.cargoPickupContact,p.contactTolerance))
            {
                why="Pickup cargo-to-fork anchor misses the configured contact point; no auto-snap.";return false;
            }
            if(!Match(destinationFork+p.cargoContactOffset,
                      p.cargoDockContact,p.contactTolerance))
            {
                why="Drop cargo-to-fork anchor misses the configured support point; no auto-snap.";return false;
            }
            if(HprCargoPoint.Distance(p.carrierStart,p.carrierAtPickup)>
                 p.maxCarrierSpeed*p.approachSeconds+p.contactTolerance ||
               HprCargoPoint.Distance(p.carrierAtPickup,p.carrierAtDock)>
                 p.maxCarrierSpeed*p.travelSeconds+p.contactTolerance)
            {
                why="Vehicle path exceeds configured maximum visual travel speed.";return false;
            }
            var forkStroke=HprCargoPoint.Distance(p.idleForkLocal,
                                                  p.engagedForkLocal);
            if(forkStroke>p.maxForkSpeed*p.engageSeconds+p.contactTolerance ||
               forkStroke>p.maxForkSpeed*p.retractSeconds+p.contactTolerance ||
               p.liftHeight>p.maxForkSpeed*p.liftSeconds+p.contactTolerance ||
               p.liftHeight>p.maxForkSpeed*p.lowerSeconds+p.contactTolerance)
            {
                why="Fork stroke or vertical motion exceeds configured maximum visual speed.";return false;
            }
            why="Finite, aligned, bounded contact choreography only. No collision or physical safety validation.";
            return true;
        }
        public static float TotalSeconds(HprCargoContactPlan p)=>
            p==null?0:p.approachSeconds+p.engageSeconds+p.liftSeconds+
                p.travelSeconds+p.lowerSeconds+p.retractSeconds;
        private static float Fraction(float x,float duration)
        {
            if(x<=0)return 0;
            if(x>=duration)return 1;
            return x/duration;
        }
        private static HprCargoContactFrame Frame(HprCargoContactPlan p,
            string phase,float sample,float stageFraction,
            HprCargoPoint carrier,HprCargoPoint fork,HprCargoPoint cargo,
            bool attached,bool onSupport)
        {
            return new HprCargoContactFrame{
                status="SAMPLED_WITH_LIMITS",phase=phase,
                reason="Explicit anchor contact choreography; mesh clearance and physics not inspected.",
                sampleSeconds=sample,totalSeconds=TotalSeconds(p),
                stageFraction=stageFraction,carrier=carrier,fork=fork,
                cargo=cargo,cargoAttached=attached,cargoOnSupport=onSupport};
        }
        public static HprCargoContactFrame Sample(HprCargoContactPlan p,float seconds)
        {
            var failed=new HprCargoContactFrame{sampleSeconds=seconds};
            if(!Validate(p,out string why))
            {
                failed.reason=why;
                return failed;
            }
            if(!Finite(seconds)||seconds<0)
            {
                failed.reason="Nonfinite or negative sample time.";return failed;
            }
            float total=TotalSeconds(p);
            float time=Math.Min(seconds,total);
            float stage=time;
            if(stage<p.approachSeconds)
            {
                float a=Fraction(stage,p.approachSeconds);
                var c=HprCargoPoint.Lerp(p.carrierStart,p.carrierAtPickup,a);
                return Frame(p,"APPROACH",time,a,c,c+p.idleForkLocal,
                    p.cargoPickupContact,false,true);
            }
            stage-=p.approachSeconds;
            if(stage<p.engageSeconds)
            {
                float a=Fraction(stage,p.engageSeconds);
                var f=p.carrierAtPickup+
                    HprCargoPoint.Lerp(p.idleForkLocal,p.engagedForkLocal,a);
                return Frame(p,"ENGAGE",time,a,p.carrierAtPickup,f,
                    p.cargoPickupContact,false,true);
            }
            stage-=p.engageSeconds;
            if(stage<p.liftSeconds)
            {
                float a=Fraction(stage,p.liftSeconds);
                var up=Lift(p.liftHeight*a);
                return Frame(p,"LIFT",time,a,p.carrierAtPickup,
                    p.carrierAtPickup+p.engagedForkLocal+up,
                    p.cargoPickupContact+up,true,false);
            }
            stage-=p.liftSeconds;
            if(stage<p.travelSeconds)
            {
                float a=Fraction(stage,p.travelSeconds);
                var vehicle=HprCargoPoint.Lerp(
                    p.carrierAtPickup,p.carrierAtDock,a);
                return Frame(p,"CARRY_TRAVEL",time,a,vehicle,
                    vehicle+p.engagedForkLocal+Lift(p.liftHeight),
                    p.cargoPickupContact+(vehicle-p.carrierAtPickup)+
                        Lift(p.liftHeight),true,false);
            }
            stage-=p.travelSeconds;
            if(stage<p.lowerSeconds)
            {
                float a=Fraction(stage,p.lowerSeconds);
                var up=Lift(p.liftHeight*(1-a));
                return Frame(p,"LOWER",time,a,p.carrierAtDock,
                    p.carrierAtDock+p.engagedForkLocal+up,
                    p.cargoDockContact+up,true,false);
            }
            stage-=p.lowerSeconds;
            if(stage<p.retractSeconds)
            {
                float a=Fraction(stage,p.retractSeconds);
                return Frame(p,"RETRACT",time,a,p.carrierAtDock,
                    p.carrierAtDock+HprCargoPoint.Lerp(
                        p.engagedForkLocal,p.idleForkLocal,a),
                    p.cargoDockContact,false,true);
            }
            return Frame(p,"COMPLETE",time,1,p.carrierAtDock,
                p.carrierAtDock+p.idleForkLocal,p.cargoDockContact,
                false,true);
        }
    }
    public static class HprCargoContactExamples
    {
        public static HprCargoContactPlan DefaultPickupAndDock()=>
            new HprCargoContactPlan();
        public static HprCargoContactFrame AtDropContact()=>
            HprCargoContactPlanner.Sample(DefaultPickupAndDock(),16);
    }
}
