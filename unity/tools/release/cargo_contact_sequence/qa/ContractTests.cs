using System;
using System.Collections.Generic;
using HPR.CargoContact;
public static class ContractTests
{
    static int checks;
    static void Check(bool ok,string why)
    {
        if(!ok)throw new Exception("ORIGINAL_PRIVATE_CARGO_CONTACT_TEST_FAIL: "+why);
        checks++;
    }
    static bool Close(float a,float b,float epsilon=0.00005f)=>
        Math.Abs(a-b)<=epsilon;
    static bool Near(HprCargoPoint a,HprCargoPoint b,float epsilon=0.00005f)=>
        HprCargoPoint.Distance(a,b)<=epsilon;
    static HprCargoPoint Up(float y)=>new HprCargoPoint(0,y,0);
    static HprCargoContactFrame Get(HprCargoContactPlan p,float t)
    {
        var r=HprCargoContactPlanner.Sample(p,t);
        Check(r.status=="SAMPLED_WITH_LIMITS","valid staged profile samples without error");
        return r;
    }
    static void Scenario()
    {
        var p=HprCargoContactExamples.DefaultPickupAndDock();
        Check(HprCargoContactPlanner.Validate(p,out var why),
            "original first-party sample contact configuration valid");
        Check(Close(HprCargoContactPlanner.TotalSeconds(p),17),
            "first-party example exact duration");
        var a=Get(p,0);
        Check(a.phase=="APPROACH" && !a.cargoAttached && a.cargoOnSupport,
            "before pickup load stays on original support");
        Check(Near(a.carrier,p.carrierStart)&&
              Near(a.fork,p.carrierStart+p.idleForkLocal)&&
              Near(a.cargo,p.cargoPickupContact),
            "starts from actual author-provided anchored coordinates");
        a=Get(p,2);
        Check(Near(a.carrier,new HprCargoPoint(-1.5f,0,0))&&
              Near(a.cargo,p.cargoPickupContact),
              "approach moves carrier only and load cannot float toward vehicle");
        a=Get(p,4.5f);
        Check(a.phase=="ENGAGE"&& !a.cargoAttached &&
              Near(a.cargo,p.cargoPickupContact),
              "fork slides into source anchor before any cargo movement");
        a=Get(p,5);
        Check(a.phase=="LIFT"&&a.cargoAttached&&
              Near(a.cargo,p.cargoPickupContact),
              "engage-to-lift transition has zero cargo teleport");
        a=Get(p,6);
        Check(a.phase=="LIFT"&&a.cargoAttached&&
              Near(a.cargo,p.cargoPickupContact+Up(.5f)),
              "lift cargo stays aligned with half-height fork");
        a=Get(p,7);
        Check(a.phase=="CARRY_TRAVEL"&&a.cargoAttached &&
              Near(a.cargo,p.cargoPickupContact+Up(p.liftHeight)),
              "lift-to-travel transition continuous under load");
        a=Get(p,10.5f);
        Check(a.phase=="CARRY_TRAVEL" && a.cargoAttached &&
              Near(a.carrier,new HprCargoPoint(3,0,0)) &&
              Near(a.cargo,new HprCargoPoint(3,1.45f,.5f)),
              "loaded cargo follows moving carrier/fork without drifting");
        a=Get(p,14);
        Check(a.phase=="LOWER"&&a.cargoAttached &&
              Near(a.cargo,p.cargoDockContact+Up(p.liftHeight)),
              "travel-to-lower transition continuous above dock");
        a=Get(p,16);
        Check(a.phase=="RETRACT"&&!a.cargoAttached&&a.cargoOnSupport&&
              Near(a.cargo,p.cargoDockContact),
              "lower completes at explicit dock contact before fork detaches");
        a=Get(p,16.5f);
        Check(a.phase=="RETRACT"&&!a.cargoAttached &&
              Near(a.cargo,p.cargoDockContact),
              "retract moves forks, not grounded cargo");
        a=Get(p,17);
        Check(a.phase=="COMPLETE"&&!a.cargoAttached&&a.cargoOnSupport&&
              Near(a.cargo,p.cargoDockContact)&&
              Near(a.fork,p.carrierAtDock+p.idleForkLocal),
              "complete parks cargo at real named dock and returns forks to idle");
        var after=Get(p,150f);
        Check(after.phase=="COMPLETE"&&Close(after.sampleSeconds,17)&&
              Near(after.cargo,p.cargoDockContact),
              "large sampled time clamps and cannot shift grounded cargo");
        Check(HprCargoContactExamples.AtDropContact().phase=="RETRACT",
              "public exact sample works without any Unity objects or side effects");
    }
    static void Invalid()
    {
        void Fail(HprCargoContactPlan plan,string why)
        {
            Check(!HprCargoContactPlanner.Validate(plan,out var error) &&
                  !string.IsNullOrEmpty(error),"invalid definition rejected "+why);
            var r=HprCargoContactPlanner.Sample(plan,0);
            Check(r.status=="INCOMPLETE"&&r.phase=="NONE" &&
                  r.reason.Length>15,"invalid definition never yields a partial playable frame "+why);
        }
        Fail(null,"null plan");
        var p=new HprCargoContactPlan();p.cargoPickupContact.x+=.5f;
        Fail(p,"wrong pickup cargo-contact anchor");
        p=new HprCargoContactPlan();p.cargoDockContact.z+=1;
        Fail(p,"wrong dock cargo-contact anchor");
        p=new HprCargoContactPlan();p.liftHeight=-1;
        Fail(p,"negative lift");
        p=new HprCargoContactPlan();p.liftHeight=0;
        Fail(p,"zero lift");
        p=new HprCargoContactPlan();p.carrierAtDock.x=float.NaN;
        Fail(p,"invalid NaN world coordinate");
        p=new HprCargoContactPlan();p.carrierStart.z=float.PositiveInfinity;
        Fail(p,"infinite world coordinate");
        p=new HprCargoContactPlan();p.contactTolerance=.9f;
        Fail(p,"unsafe auto-snap tolerance");
        p=new HprCargoContactPlan();p.engageSeconds=0;
        Fail(p,"instant teleport in fork-engage phase");
        p=new HprCargoContactPlan();p.retractSeconds=120;
        p.approachSeconds=120;p.engageSeconds=120;
        Fail(p,"unbounded total requested time");
        p=new HprCargoContactPlan();p.maxCarrierSpeed=.01f;
        Fail(p,"vehicle motion exceeds speed cap");
        p=new HprCargoContactPlan();p.maxForkSpeed=.01f;
        Fail(p,"fork motion exceeds speed cap");
        p=new HprCargoContactPlan();p.carrierAtDock.y=4;
        Fail(p,"drop geometry unsupported above destination dock");
        p=new HprCargoContactPlan();
        p.carrierAtPickup.y=9999.5f;
        p.cargoPickupContact.y=9999.95f;
        p.carrierAtDock.y=9999.5f;
        p.cargoDockContact.y=9999.95f;
        Fail(p,"raw points within coordinate range but raised cargo exceeds world bounds");
        Check(HprCargoContactPlanner.Sample(new HprCargoContactPlan(),
              float.NaN).status=="INCOMPLETE",
              "NaN sample never renders a frame");
        Check(HprCargoContactPlanner.Sample(new HprCargoContactPlan(),
              float.PositiveInfinity).status=="INCOMPLETE",
              "infinite sample never renders a frame");
        Check(HprCargoContactPlanner.Sample(new HprCargoContactPlan(),
              -0.001f).status=="INCOMPLETE",
              "negative sample time is refused");
    }
    static void Randomized()
    {
        var random=new Random(7301);
        int scenarios=0;
        for(int i=0;i<180;i++)
        {
            float x=random.Next(-20,20);
            float z=random.Next(-20,20);
            var p=new HprCargoContactPlan {
                carrierStart=new HprCargoPoint(x-4,0,z),
                carrierAtPickup=new HprCargoPoint(x,0,z),
                carrierAtDock=new HprCargoPoint(x+5,0,z),
                cargoPickupContact=new HprCargoPoint(x,.45f,z+.5f),
                cargoDockContact=new HprCargoPoint(x+5,.45f,z+.5f),
                liftHeight=0.1f+(float)random.NextDouble()*1.5f,
                maxForkSpeed=2.0f,maxCarrierSpeed=3,
                contactTolerance=0.03f
            };
            Check(HprCargoContactPlanner.Validate(p,out var why),
                  "randomized valid model anchors and durations");
            float total=HprCargoContactPlanner.TotalSeconds(p);
            var oldCargo=p.cargoPickupContact;
            var saved=p.Copy();
            HprCargoContactFrame previous=null;
            for(int tick=0;tick<=200;tick++)
            {
                float seconds=total*tick/200;
                var a=Get(p,seconds);
                Check(a.sampleSeconds<=total &&
                      a.stageFraction>=0 && a.stageFraction<=1,
                      "sample duration and normalized phase progress bounded");
                bool attached=a.cargoAttached;
                if(attached)
                    Check(Near(a.cargo,a.fork+p.cargoContactOffset,.0007f),
                          "cargo physically anchored to engaged supporting fork during carry stages");
                else if(a.phase=="APPROACH"||a.phase=="ENGAGE")
                    Check(Near(a.cargo,p.cargoPickupContact,.0003f),
                          "cargo stays on source support while unrelated fork approaches");
                else
                    Check(Near(a.cargo,p.cargoDockContact,.0003f),
                          "cargo stays on destination support after lowering");
                if(previous!=null)
                {
                    // 200 samples per case are fine-grained enough to detect
                    // discontinuous teleports independent of core stage code.
                    Check(HprCargoPoint.Distance(a.cargo,previous.cargo) <
                          p.maxCarrierSpeed*total/200 + p.liftHeight/200 +
                          p.contactTolerance,
                          "cargo never suddenly teleports across a stage boundary");
                }
                previous=a;
            }
            Check(Near(oldCargo,p.cargoPickupContact)&&
                  Near(saved.cargoDockContact,p.cargoDockContact),
                  "source sampling never edits caller's profile");
            scenarios++;
        }
        Console.WriteLine("ORIGINAL_CARGO_CONTACT_RANDOMIZED_SOURCE_PROFILES="+scenarios);
    }
    public static void Main()
    {
        Scenario();Invalid();Randomized();
        Console.WriteLine("ORIGINAL_PRIVATE_CARGO_CONTACT_CSHARP_QA_PASS assertions="+checks);
        Console.WriteLine("PURE_SOURCE_ONLY_NOT_MESH_CLEARANCE_OR_NATIVE_UNITY_PLAYER_ACCEPTED");
    }
}
