using System;
using System.Collections.Generic;
using System.Reflection;
using HPR.CargoContact;
using UnityEngine;
public static class PlayerContractTests
{
    static int checks;
    static void Check(bool ok,string why)
    {if(!ok)throw new Exception("PRIVATE_CARGO_PLAYER_SOURCE_QA_FAILED "+why);checks++;}
    static void Field<T>(HprCargoContactPlayer script,string name,T value)
    {
        var info=typeof(HprCargoContactPlayer).GetField(name,
            BindingFlags.NonPublic|BindingFlags.Instance);
        Check(info!=null,"serialized author field exists "+name);
        info.SetValue(script,value);
    }
    static bool Near(Vector3 a,HprCargoPoint b,float max=0.0005f)=>
        HprCargoPoint.Distance(new HprCargoPoint(a.x,a.y,a.z),b)<=max;
    // Drive actual original buyer source across many visible frames; no test
    // may fake a perfect animation by invoking Advance(17) once.
    static bool VisibleFrames(HprCargoContactPlayer script,float seconds)
    {
        // A scripted test's requested whole-second stage boundary must not
        // be rounded to 3.999997f by preceding fractional frame additions.
        float target=(float)Math.Round(script.ElapsedSeconds+seconds,3);
        int loops=0;
        while(script.Running && script.ElapsedSeconds<target)
        {
            float delta=Math.Min(.1f,target-script.ElapsedSeconds);
            if(!script.Advance(delta))return false;
            if(++loops>5000)throw new Exception("Unbounded Unity visual frames.");
        }
        return script.ElapsedSeconds>=target-.00002f;
    }
    static (HprCargoContactPlayer script,Transform vehicle,Transform forks,
            Transform cargo,HprCargoContactPlan source) Fixture(bool childFork=true)
    {
        var source=new HprCargoContactPlan();
        var vehicle=new Transform("CARRIER",new Vector3(-3,0,0));
        var forks=new Transform("FORKS",new Vector3(-3,.05f,0));
        var cargo=new Transform("PALLET",new Vector3(0,.45f,.50f));
        if(childFork)vehicle.AttachChild(forks);
        var script=new HprCargoContactPlayer();
        Field(script,"carrier",vehicle);
        Field(script,"fork",forks);
        Field(script,"cargo",cargo);
        Field(script,"profile",source);
        return (script,vehicle,forks,cargo,source);
    }
    static void Playback()
    {
        var f=Fixture();
        Check(f.script.InspectAt(5).status=="SAMPLED_WITH_LIMITS" &&
            Near(f.vehicle.position,f.source.carrierStart),
            "preview inspection is purely read-only");
        Check(f.script.TryBegin() && f.script.Running &&
            f.script.LastFrame.phase=="APPROACH",
            "ready exact source transforms accept explicit runtime begin");
        Check(VisibleFrames(f.script,4)&&f.script.LastFrame.phase=="ENGAGE" &&
            Near(f.cargo.position,f.source.cargoPickupContact),
            "approach does not move originally supported cargo");
        Check(VisibleFrames(f.script,1)&&f.script.LastFrame.phase=="LIFT" &&
            f.script.LastFrame.cargoAttached,
            "fork engaged before cargo switches to carried");
        Check(VisibleFrames(f.script,1)&&f.script.LastFrame.phase=="LIFT" &&
            Near(f.cargo.position,f.source.cargoPickupContact+
                new HprCargoPoint(0,.5f,0)),
            "real fake Transform carrier/fork/cargo render correct half-lift");
        f.script.Pause();
        float elapsed=f.script.ElapsedSeconds;
        var oldCargo=f.cargo.position;
        Check(!VisibleFrames(f.script,1)&&Near(f.cargo.position,
            new HprCargoPoint(oldCargo.x,oldCargo.y,oldCargo.z))&&
            f.script.ElapsedSeconds==elapsed,
            "pause does not advance the process nor mutate any scene transform");
        Check(f.script.Resume() && VisibleFrames(f.script,1) &&
            f.script.LastFrame.phase=="CARRY_TRAVEL",
            "pause/resume preserves state and reaches carry without restart");
        var preview=f.script.InspectAt(16);
        Check(preview.phase=="RETRACT" &&
            f.script.LastFrame.phase=="CARRY_TRAVEL",
            "Inspector preview cannot mutate live playback frame");
        Check(VisibleFrames(f.script,7)&&f.script.LastFrame.phase=="LOWER",
            "loaded travel ends exactly above destination");
        Check(VisibleFrames(f.script,2)&&f.script.LastFrame.phase=="RETRACT"&&
            !f.script.LastFrame.cargoAttached &&
            Near(f.cargo.position,f.source.cargoDockContact),
            "load lands before forks detach at requested dock");
        Check(VisibleFrames(f.script,1)&&f.script.LastFrame.phase=="COMPLETE"&&
            !f.script.Running &&
            Near(f.forks.position,f.source.carrierAtDock+f.source.idleForkLocal),
            "complete retracts forks and ends playback");
        Check(Near(f.cargo.position,f.source.cargoDockContact) &&
            f.cargo.parent==null && f.forks.parent==f.vehicle,
            "runtime tool does not alter object hierarchy or create hovering cargo");
    }
    static void FailedStartsAndInterference()
    {
        var f=Fixture();
        f.cargo.position=new Vector3(0,5,.5f);
        var original=f.cargo.position;
        Check(!f.script.TryBegin() &&
            Near(f.cargo.position,new HprCargoPoint(original.x,original.y,original.z)) &&
            f.script.Status.Contains("Refused to teleport"),
            "misaligned source load fails BEFORE any scene object mutation");
        f=Fixture();f.vehicle.body=new Rigidbody();
        Check(!f.script.TryBegin() &&
            Near(f.vehicle.position,f.source.carrierStart) &&
            f.script.Status.Contains("Rigidbody"),
            "physics-bearing hierarchy refused without disabling Rigidbody");
        f=Fixture();f.cargo.body=new Rigidbody();
        Check(!f.script.TryBegin()&&f.script.Status.Contains("Rigidbody"),
            "existing cargo physics refused, never silently made kinematic");
        f=Fixture();f.vehicle.rotation=new Quaternion(0,.7071068f,0,.7071068f);
        Check(!f.script.TryBegin()&&f.script.Status.Contains("Rotated or scaled") &&
              Near(f.cargo.position,f.source.cargoPickupContact),
            "rotated world-space controller root fails before moving supported cargo");
        f=Fixture();f.forks.lossyScale=new Vector3(2,1,1);
        Check(!f.script.TryBegin()&&f.script.Status.Contains("Rotated or scaled"),
            "non-unit fork control root cannot silently skew or clip source cargo");
        f=Fixture();f.vehicle.AttachChild(f.cargo);
        Check(!f.script.TryBegin()&&
            f.script.Status.Contains("Unsupported nested hierarchy"),
            "supported cargo must start independent of carrier/fork parent");
        f=Fixture();Field(f.script,"cargo",f.forks);
        Check(!f.script.TryBegin()&&
            f.script.Status.Contains("DISTINCT"),
            "same target Transform cannot be used for cargo/forks");
        f=Fixture();Check(f.script.TryBegin(),"ready to start for drift regression");
        f.cargo.position=f.cargo.position+new Vector3(0,1.0f,0);
        var changed=f.cargo.position;
        Check(!f.script.Advance(.2f) && !f.script.Running &&
            Near(f.cargo.position,new HprCargoPoint(changed.x,changed.y,changed.z)) &&
            f.script.Status.Contains("externally"),
            "external source movement fails without fighting another scene controller");
        f=Fixture();Check(f.script.TryBegin(),"ready for nonfinite delta");
        Check(!f.script.Advance(float.PositiveInfinity)&&!f.script.Running&&
            Near(f.cargo.position,f.source.cargoPickupContact),
            "infinite delta is rejected without moving cargo");
        f=Fixture();Check(f.script.TryBegin(),"ready for long-frame teleport regression");
        var originalCarrier=f.vehicle.position;
        var originalFork=f.forks.position;
        var originalCargo=f.cargo.position;
        Check(!f.script.Advance(17f)&&!f.script.Running&&
            f.script.ElapsedSeconds==0f &&
            Near(f.vehicle.position,new HprCargoPoint(
                originalCarrier.x,originalCarrier.y,originalCarrier.z)) &&
            Near(f.forks.position,new HprCargoPoint(
                originalFork.x,originalFork.y,originalFork.z)) &&
            Near(f.cargo.position,new HprCargoPoint(
                originalCargo.x,originalCargo.y,originalCargo.z)) &&
            f.script.Status.Contains("without teleporting cargo"),
            "one huge frame cannot teleport source forklift through full six-stage pickup and dock");
        f=Fixture();Check(f.script.TryBegin(),"ready for maximum-frame threshold regression");
        Check(f.script.Advance(HprCargoContactPlayer.MaxVisibleFrameSeconds) &&
              f.script.Running && f.script.ElapsedSeconds>0,
              "legal bounded frame remains usable at exact threshold");
        var hold=f.cargo.position;
        float savedTime=f.script.ElapsedSeconds;
        Check(!f.script.Advance(HprCargoContactPlayer.MaxVisibleFrameSeconds+.001f) &&
              !f.script.Running && f.script.ElapsedSeconds==savedTime &&
              Near(f.cargo.position,new HprCargoPoint(hold.x,hold.y,hold.z)),
              "out-of-range frame after previous motion leaves last known pose intact");
        f=Fixture();Check(f.script.TryBegin(),"ready for max float frame");
        Check(!f.script.Advance(float.MaxValue) && !f.script.Running,
              "very large but finite frame time cannot skip all stages");
        f=Fixture();Check(f.script.TryBegin(),"ready for profile mutation snapshot");
        f.source.cargoDockContact.y+=30;
        Check(VisibleFrames(f.script,17)&&f.script.LastFrame.phase=="COMPLETE" &&
            Near(f.cargo.position,new HprCargoPoint(6,.45f,.5f)),
            "live playback makes immutable value-only profile snapshot and ignores external editing");
        f=Fixture();Check(f.script.TryBegin(),"ready for explicit no-reset stop");
        Check(VisibleFrames(f.script,8),"load is carried before explicit no-reset stop");
        var inAir=f.cargo.position;
        f.script.StopWithoutReset();
        Check(!f.script.Running &&
            Near(f.cargo.position,new HprCargoPoint(inAir.x,inAir.y,inAir.z)) &&
            !f.script.Resume(),
            "explicit stop does not teleport or silently drop a carried load");
    }
    public static void Main()
    {
        Playback();FailedStartsAndInterference();
        Console.WriteLine("HPR_PRIVATE_CARGO_CONTACT_ACTUAL_PLAYER_SOURCE_SYNTHETIC_UNITY_QA_PASS assertions="+checks);
        Console.WriteLine("NO_REAL_UNITY_EDITOR_PLAYER_PHYSICS_OR_NATIVE_SCREENSHOT_ACCEPTANCE");
    }
}
