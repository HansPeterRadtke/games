// Original first-party layer-rule calculation. No Unity dependencies.
using System;
namespace HPR.ColliderPairLab
{
    public enum PairOverride { Inherit, Include, Exclude, Both, Unrelated }
    public struct SideRule
    {
        public readonly PairOverride choice;
        public readonly int priority;
        public SideRule(PairOverride choice,int priority)
        {
            if(!Enum.IsDefined(typeof(PairOverride),choice))
                throw new ArgumentOutOfRangeException(nameof(choice));
            this.choice=choice;this.priority=priority;
        }
        public bool IsOverride=>choice!=PairOverride.Inherit;
        public bool Allows(bool matrix)=>(choice==PairOverride.Inherit||choice==PairOverride.Unrelated)?matrix:choice==PairOverride.Include;
        public static SideRule ForLayer(int include,int exclude,int otherLayer,int priority)
        {
            if(otherLayer<0||otherLayer>31)throw new ArgumentOutOfRangeException(nameof(otherLayer));
            uint bit=1u<<otherLayer;
            bool i=((uint)include&bit)!=0,e=((uint)exclude&bit)!=0;
            return new SideRule(i?(e?PairOverride.Both:PairOverride.Include):(e?PairOverride.Exclude:(include!=0||exclude!=0?PairOverride.Unrelated:PairOverride.Inherit)),priority);
        }
        public string Describe(bool matrix)
        {
            switch(choice)
            {
                case PairOverride.Inherit:return "No layer overrides; uses matrix.";
                case PairOverride.Unrelated:return "Overrides another layer only; uses matrix here, but participates in priority conflicts.";
                case PairOverride.Include:return "Includes the other layer.";
                case PairOverride.Exclude:return "Excludes the other layer.";
                case PairOverride.Both:return "Both include and exclude; exclusion wins.";
                default:throw new InvalidOperationException("Unknown override");
            }
        }
    }
    public enum DecisionReason { Agree, OnlyA, OnlyB, HigherA, HigherB, TieBlocks }
    public struct LayerDecision
    {
        public readonly bool allows,aAllows,bAllows;
        public readonly DecisionReason reason;
        public LayerDecision(bool allows,bool aAllows,bool bAllows,DecisionReason reason)
        {this.allows=allows;this.aAllows=aAllows;this.bAllows=bAllows;this.reason=reason;}
        public string Explanation
        {
            get
            {
                switch(reason)
                {
                    case DecisionReason.Agree:return "Both sides agree.";
                    case DecisionReason.OnlyA:return "Only collider A has layer overrides.";
                    case DecisionReason.OnlyB:return "Only collider B has layer overrides.";
                    case DecisionReason.HigherA:return "Collider A has the higher override priority.";
                    case DecisionReason.HigherB:return "Collider B has the higher override priority.";
                    case DecisionReason.TieBlocks:return "Conflicting overrides have equal priority; contact is excluded.";
                    default:throw new InvalidOperationException("Unknown decision");
                }
            }
        }
    }
    public static class LayerRule
    {
        // Relevant bits decide the local allowance. Any nonzero override mask,
        // even on unrelated layers, participates in conflict arbitration.
        // This was verified against actual Unity6 physical wall tests.
        public static LayerDecision Evaluate(bool matrixAllows,SideRule a,SideRule b)
        {
            bool x=a.Allows(matrixAllows),y=b.Allows(matrixAllows);
            if(x==y)return new LayerDecision(x,x,y,DecisionReason.Agree);
            if(a.IsOverride&&!b.IsOverride)return new LayerDecision(x,x,y,DecisionReason.OnlyA);
            if(!a.IsOverride&&b.IsOverride)return new LayerDecision(y,x,y,DecisionReason.OnlyB);
            if(a.priority>b.priority)return new LayerDecision(x,x,y,DecisionReason.HigherA);
            if(b.priority>a.priority)return new LayerDecision(y,x,y,DecisionReason.HigherB);
            return new LayerDecision(false,x,y,DecisionReason.TieBlocks);
        }
    }
}
