using System;
using System.Linq;
using HPR.AvatarMaskPathReview;
static class MaskPathContracts
{
    static int checks;
    static void Check(bool v,string m){if(!v)throw new Exception(m);checks++;}
    static MaskPath Row(string p,bool active)=>new MaskPath{path=p,active=active};
    static void Main()
    {
        string[] hierarchy={"","Spine","Spine/Hand","Off","Dup","Dup","Gear","Hat"};
        MaskPath[] mask={Row("",true),Row("Spine",true),Row("Spine/Hand",false),Row("Missing",true),Row("MissingInactive",false),Row("Dup",true),Row("Gear",true),Row("Gear",false)};
        string[] clip={"","Spine","Spine/Hand","Spine/Hand","Missing","Dup","Gear","Hat","Off"};
        var r=MaskPathCore.Compare(hierarchy,mask,clip,true);
        Check(!r.incomplete,"complete");
        Check(r.hierarchyTransforms==8 && r.maskRows==8 && r.activeRows==5&&r.inactiveRows==3,"row counts");
        Check(r.exactActive==2&&r.exactInactive==1,"exact paths");
        Check(r.missingActive==1&&r.missingInactive==1,"active/inactive missing distinct");
        Check(r.ambiguousPaths==1&&r.duplicateMaskPaths==1,"duplicate hierarchy and mask");
        Check(r.maskFindings.Single(x=>x.path=="").status=="EXACT_ACTIVE","root exact");
        Check(r.maskFindings.Single(x=>x.path=="Dup").hierarchyMatches==2,"ambiguous hierarchy count");
        Check(r.maskFindings.Single(x=>x.path=="Gear").activeEntries==1,"conflicting mask entries retained");
        Check(r.clipActive==2&&r.clipInactive==1&&r.clipUnlisted==2&&r.clipUnresolved==3,"clip exact and unlisted/unresolved counts");
        Check(r.clipFindings.Single(x=>x.path=="Spine/Hand").clipBindings==2,"multiple curve bindings counted");
        Check(r.clipFindings.Single(x=>x.path=="Missing").status=="CLIP_PATH_NOT_VISIBLE","missing path");
        Check(r.clipFindings.Single(x=>x.path=="Dup").status=="CLIP_PATH_AMBIGUOUS","clip ambiguous");
        Check(r.clipFindings.Single(x=>x.path=="Gear").status=="CLIP_MASK_DUPLICATE","clip duplicate mask");
        Check(r.clipFindings.Single(x=>x.path=="Hat").status=="CLIP_PATH_UNLISTED","clip unlisted not inactive");
        Check(r.maskFindings.Select(x=>x.path).SequenceEqual(r.maskFindings.Select(x=>x.path).OrderBy(x=>x,StringComparer.Ordinal)),"deterministic order");
        Check(MaskPathCore.Compare(new[]{"","arm"},new[]{Row("Arm",true)},null,false).missingActive==1,"case exact");
        Check(MaskPathCore.Compare(new[]{"","Off"},new[]{Row("Off",false)},null,false).exactInactive==1,"inactive exact");
        Check(!MaskPathCore.Compare(new[]{""},Array.Empty<MaskPath>(),null,false).incomplete,"empty mask is an observation");
        Check(MaskPathCore.Compare(new[]{"A"},mask,clip,true).incomplete,"missing root");
        Check(MaskPathCore.Compare(new[]{"",""},mask,clip,true).incomplete,"duplicate root");
        Check(MaskPathCore.Compare(hierarchy,mask,null,true).incomplete,"requested clip absent");
        Check(MaskPathCore.Compare(hierarchy,mask,clip,true,()=>true).incomplete,"cancel incomplete");
        Check(MaskPathCore.Compare(hierarchy,new[]{Row("a//b",true)},null,false).incomplete,"invalid mask path");
        Check(MaskPathCore.Compare(hierarchy,new[]{Row("a/../b",true)},null,false).incomplete,"ambiguous path");
        Check(MaskPathCore.Compare(hierarchy,new[]{Row(null,true)},null,false).incomplete,"null path");
        Check(MaskPathCore.ValidPath("")&&!MaskPathCore.ValidPath("/")&&!MaskPathCore.ValidPath(new string('x',1025)),"path limits");
        Check(MaskPathCore.Compare(new[]{""}.Concat(Enumerable.Repeat("x",8192)),mask,null,false).incomplete,"hierarchy bound");
        Check(MaskPathCore.Compare(hierarchy,Enumerable.Range(0,8193).Select(i=>Row("x",true)),null,false).incomplete,"mask bound");
        Check(MaskPathCore.Compare(hierarchy,mask,Enumerable.Repeat("x",20001),true).incomplete,"curve bound");
        Check(MaskPathCore.Compare(hierarchy,Enumerable.Range(0,6001).Select(i=>Row("x"+i,true)),null,false).incomplete,"finding bound");
        Console.WriteLine("AVATAR_MASK_PATH_CONTRACTS_PASS "+checks);
    }
}
