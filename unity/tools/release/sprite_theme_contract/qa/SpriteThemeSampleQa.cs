#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using HPR.SpriteThemeContract;
using Object=UnityEngine.Object;

public static class SpriteThemeSampleQa
{
    const string Root="Assets/HPRSpriteThemeContract/Samples";
    static string Output=>Environment.GetEnvironmentVariable("HPR_THEME_SAMPLE_OUT");
    static void Check(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
    static Object Folder(string path)
    {
        Check(AssetDatabase.IsValidFolder(path),"Actual imported sample folder "+path);
        var obj=AssetDatabase.LoadMainAssetAtPath(path);Check(obj!=null,"Missing folder object "+path);return obj;
    }
    public static void Run()
    {
        Check(Application.isBatchMode&&Directory.Exists(Output)&&
              Directory.GetParent(Application.dataPath).FullName==Output+"/project","Exact new buyer only.");
        var a=Folder(Root+"/Baseline");var b=Folder(Root+"/Candidate");
        var r=SpriteThemeReview.Compare(a,b);
        Check(!r.incomplete,"Actual sample review incomplete: "+r.reason);
        Check(r.baseline.sprites.Count==7&&r.candidate.sprites.Count==6&&r.commonUniqueNames==3&&
              r.equalObserved==1&&r.missingNames==2&&r.addedNames==2&&r.ambiguousNames==1&&
              r.layoutDifferences==2&&r.caseOnlyHints==1&&r.findings.Count==8,"Unexpected sample counts.");
        var expected=new[]{
            "ADDED_NAME:Help","ADDED_NAME:close","AMBIGUOUS_NAME:Shop","CASE_ONLY_HINT:Close",
            "LAYOUT_METADATA_DIFFERS:Panel","LAYOUT_METADATA_DIFFERS:Settings","MISSING_NAME:Close","MISSING_NAME:Inventory"};
        Check(r.findings.Select(x=>x.code+":"+x.name).OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(expected),
              "Actual sample findings differ from the shipped tutorial.");
        var shop=r.findings.Single(x=>x.code=="AMBIGUOUS_NAME");
        Check(shop.baseline.Count==2&&shop.baseline.Select(x=>x.guid+":"+x.localId).Distinct().Count()==2&&
              shop.candidate.Count==1,"Actual duplicate identity distinction.");
        var ids=r.baseline.sprites.Concat(r.candidate.sprites).ToArray();
        Check(ids.Length==13&&ids.Select(x=>x.guid+":"+x.localId).Distinct().Count()==13,
              "Exactly thirteen distinct actual imported sprites.");
        foreach(var x in ids)
        {
            var sprite=AssetDatabase.LoadAllAssetsAtPath(x.path).OfType<Sprite>().Single();
            Check(sprite.name==x.name&&sprite.rect.width==x.width&&sprite.rect.height==x.height&&
                  sprite.pixelsPerUnit==x.pixelsPerUnit&&sprite.pivot.x==x.pivotX&&sprite.pivot.y==x.pivotY,
                  "Actual imported metadata differs.");
        }
        SpriteThemeReview.ExportNew(r,a,b,Path.Combine(Output,"sample-report.json"));
        using(var f=new FileStream(Path.Combine(Output,"sample-result.txt"),FileMode.CreateNew,FileAccess.Write))
        using(var w=new StreamWriter(f))
            w.WriteLine("HPR_THEME_SHIPPED_SAMPLE_PASS "+Application.unityVersion);
        Debug.Log("HPR_THEME_SHIPPED_SAMPLE_PASS "+Application.unityVersion);
    }
}
#endif
