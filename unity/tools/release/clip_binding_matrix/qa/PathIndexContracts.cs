using System;
using System.Collections.Generic;
using HPR.ClipBindingMatrix;

static class PathIndexContracts
{
    sealed class Item
    {
        public readonly string name;
        public readonly List<Item> children=new List<Item>();
        public Item(string n,params Item[] c){name=n;children.AddRange(c);}
    }
    static int checks, reads;
    static void Check(bool b,string why){checks++;if(!b)throw new Exception(why);}
    static VisiblePathIndex<Item> Index(Item root,int limit=8192,int maxPath=512)
        =>new VisiblePathIndex<Item>(root,x=>{reads++;return x.children.Count;},(x,i)=>{reads++;return x.children[i];},x=>{reads++;return x.name;},limit,maxPath);
    static void Expect(VisiblePathIndex<Item> x,string p,PathResolution state,Item exact=null)
    {
        Check(x.Resolve(p,out var got)==state,"wrong state for "+p);
        Check(ReferenceEquals(got,exact),"wrong identity for "+p);
    }
    static void Main()
    {
        var tip=new Item("Tip");
        var arm=new Item("Arm",tip);
        var lower=new Item("arm");
        var root=new Item("ignored/root/name",arm,lower);
        var x=Index(root);
        Expect(x,"",PathResolution.Resolved,root);
        Expect(x,"Arm",PathResolution.Resolved,arm);
        Expect(x,"Arm/Tip",PathResolution.Resolved,tip);
        Expect(x,"arm",PathResolution.Resolved,lower);
        Expect(x,"ARM",PathResolution.Missing);
        Expect(x,"Arm/Other",PathResolution.Missing);
        Expect(x,"Missing//Suffix",PathResolution.Invalid);
        Expect(x,"Arm/",PathResolution.Invalid);
        Expect(x,"/Arm",PathResolution.Invalid);
        Expect(x,null,PathResolution.Invalid);
        Expect(x,new string('X',513),PathResolution.Invalid);
        int before=reads;
        for(int i=0;i<256;i++)Expect(x,"Arm/Tip",PathResolution.Resolved,tip);
        Check(reads==before,"resolution should not traverse native hierarchy again");
        var duplicate=Index(new Item("root",arm,new Item("Arm"),lower));
        Expect(duplicate,"Arm",PathResolution.Ambiguous);
        Expect(duplicate,"Arm/Tip",PathResolution.Ambiguous);
        Expect(duplicate,"Arm/Absent",PathResolution.Ambiguous);
        Expect(duplicate,"arm",PathResolution.Resolved,lower);
        var duplicateLeaf=Index(new Item("root",new Item("Arm",tip,new Item("Tip"))));
        Expect(duplicateLeaf,"Arm/Tip",PathResolution.Ambiguous);
        foreach(var bad in new[]{"","Slash/Name"})
        {
            var hold=Index(new Item("root",new Item(bad),arm));
            Check(hold.HoldReason!=null,"ambiguous hierarchy scope");
            Expect(hold,"Arm/Tip",PathResolution.ScopeReview);
        }
        var limited=Index(root,3);
        Check(limited.HoldReason!=null,"full tree budget must hold");
        Expect(limited,"",PathResolution.ScopeReview);
        var exact=Index(root,4,7);
        Expect(exact,"Arm/Tip",PathResolution.Resolved,tip);
        Expect(exact,"Arm/TipX",PathResolution.Invalid);
        var noRoot=Index(null);
        Expect(noRoot,"",PathResolution.ScopeReview);
        var veryWide=new Item("root");
        for(int i=0;i<8192;i++)veryWide.children.Add(new Item("c"+i));
        int b=reads;
        var oversized=Index(veryWide);
        Check(oversized.HoldReason!=null&&reads==b+1,"oversized root refused before allocation");
        Expect(oversized,"c0",PathResolution.ScopeReview);
        Console.WriteLine("HPR_ACTUAL_PURE_PATH_INDEX_CONTRACT_PASS checks="+checks+"; NO UNITY NATIVE CLAIM");
    }
}
