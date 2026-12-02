using System;
using HPR.ColliderPairLab;
public static class CoreTests
{
    static int checks;
    static void Check(bool v,string why){checks++;if(!v)throw new Exception(why);}
    public static void Main()
    {
        foreach(bool m in new[]{false,true})
        foreach(PairOverride a in Enum.GetValues(typeof(PairOverride)))
        foreach(PairOverride b in Enum.GetValues(typeof(PairOverride)))
        foreach(int pa in new[]{int.MinValue,-1,0,1,int.MaxValue})
        foreach(int pb in new[]{int.MinValue,-1,0,1,int.MaxValue})
        {
            // Independent truth table: if any explicit exclusions, a single
            // relevant inclusion can win only by an applicable arbitration.
            int va=(a==PairOverride.Inherit||a==PairOverride.Unrelated)?(m?1:0):a==PairOverride.Include?1:0;
            int vb=(b==PairOverride.Inherit||b==PairOverride.Unrelated)?(m?1:0):b==PairOverride.Include?1:0;
            bool expected;
            if(va==vb)expected=va==1;
            else if(a==PairOverride.Inherit)expected=vb==1;
            else if(b==PairOverride.Inherit)expected=va==1;
            else expected=(va==1&&pa>pb)||(vb==1&&pb>pa);
            var x=LayerRule.Evaluate(m,new SideRule(a,pa),new SideRule(b,pb));
            var y=LayerRule.Evaluate(m,new SideRule(b,pb),new SideRule(a,pa));
            Check(x.allows==expected&&y.allows==expected,"arbitration truth and symmetry");
            Check(x.aAllows==(va==1)&&x.bAllows==(vb==1)&&!string.IsNullOrEmpty(x.Explanation),"local decisions");
        }
        for(int layer=0;layer<32;layer++)
        {
            int bit=unchecked((int)(1u<<layer)),other=unchecked((int)(1u<<((layer+1)%32)));
            Check(SideRule.ForLayer(bit,0,layer,5).choice==PairOverride.Include,"include all layers incl 31");
            Check(SideRule.ForLayer(0,bit,layer,5).choice==PairOverride.Exclude,"exclude all layers");
            Check(SideRule.ForLayer(bit,bit,layer,5).choice==PairOverride.Both,"exclude wins");
            Check(SideRule.ForLayer(other,other,layer,5).choice==PairOverride.Unrelated,"unrelated mask participates");
        }
        // The rejected v0.1.0 predicted allow for these actual physical
        // counterexamples. Corrected result must preserve native outcomes.
        Check(!LayerRule.Evaluate(false,new SideRule(PairOverride.Unrelated,1),new SideRule(PairOverride.Include,0)).allows,"native unrelated higher priority block");
        Check(LayerRule.Evaluate(true,new SideRule(PairOverride.Unrelated,1),new SideRule(PairOverride.Exclude,0)).allows,"native unrelated higher priority allow");
        bool invalid=false;try{SideRule.ForLayer(0,0,32,0);}catch(ArgumentOutOfRangeException){invalid=true;}
        Check(invalid,"invalid layer rejected");
        invalid=false;try{new SideRule((PairOverride)99,0);}catch(ArgumentOutOfRangeException){invalid=true;}
        Check(invalid,"invalid enum rejected");
        Console.WriteLine("COLLIDER_PAIR_CORE_PASS assertions="+checks);
    }
}
