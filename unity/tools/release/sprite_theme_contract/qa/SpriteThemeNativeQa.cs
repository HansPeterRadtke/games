#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using HPR.SpriteThemeContract;
using Object=UnityEngine.Object;

namespace HPR.SpriteThemeContract.PrivateQA
{
    public static class SpriteThemeNativeQa
    {
        const string Dir="Assets/HprPrivateThemeFixture";
        static string Output=>Environment.GetEnvironmentVariable("HPR_THEME_QA_OUT")??"";
        static string Project=>Directory.GetParent(Application.dataPath).FullName;
        static void Check(bool v,string m){if(!v)throw new InvalidOperationException("HPR_THEME_NATIVE: "+m);}
        static void Scope(){Check(Application.isBatchMode&&Directory.Exists(Output)&&Project==Output+"/project","exact disposable fixture only");}
        static void Write(string file,string body)
        {using(var f=new FileStream(Path.Combine(Output,file),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(body);}
        static void Folder(string parent,string name){Check(!AssetDatabase.IsValidFolder(parent+"/"+name),"fresh folder required");AssetDatabase.CreateFolder(parent,name);}
        static Sprite Image(string folder,string name,int size,float ppu,Vector4 border,Color32 color)
        {
            string path=folder+"/"+name+".png";
            Check(!File.Exists(path),"fresh PNG only");
            var t=new Texture2D(size,size,TextureFormat.RGBA32,false);
            try
            {
                var pixels=Enumerable.Repeat(color,size*size).ToArray();
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)if(x==0||y==0||x==size-1||y==size-1)pixels[y*size+x]=new Color32(255,255,255,255);
                t.SetPixels32(pixels);t.Apply();File.WriteAllBytes(path,t.EncodeToPNG());
            }finally{Object.DestroyImmediate(t);}
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var i=AssetImporter.GetAtPath(path) as TextureImporter;
            Check(i!=null,"native texture importer");i.textureType=TextureImporterType.Sprite;i.spriteImportMode=SpriteImportMode.Single;
            i.spritePixelsPerUnit=ppu;i.spriteBorder=border;i.mipmapEnabled=false;i.textureCompression=TextureImporterCompression.Uncompressed;
            i.SaveAndReimport();
            var s=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single();
            Check(s.name==name&&s.rect.width==size&&s.rect.height==size&&s.pixelsPerUnit==ppu&&s.border==border,"saved imported sprite values");
            return s;
        }
        static Object Asset(string path)
        {
            var a=AssetDatabase.LoadMainAssetAtPath(path);Check(a!=null,"native asset "+path);return a;
        }
        static SpriteAtlas Atlas(string path,Object[] packables)
        {
            var a=new SpriteAtlasAsset();
            try{a.Add(packables);SpriteAtlasAsset.Save(a,path);}finally{Object.DestroyImmediate(a);}
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var atlas=AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path);
            if(atlas==null)atlas=AssetDatabase.LoadAllAssetsAtPath(path).OfType<SpriteAtlas>().SingleOrDefault();
            Check(atlas!=null,"imported native V2 SpriteAtlas");
            return atlas;
        }
        public static void Build()
        {
            Scope();Folder("Assets","HprPrivateThemeFixture");Folder(Dir,"Before");Folder(Dir,"After");Folder(Dir+"/Before","Nested");Folder(Dir,"Empty");
            string a=Dir+"/Before",b=Dir+"/After";
            var blue=new Color32(50,90,200,255);var orange=new Color32(220,100,35,255);
            Image(a,"Save",32,100,Vector4.zero,blue);Image(a,"Case",32,100,Vector4.zero,blue);
            Image(a,"OnlyBefore",32,100,Vector4.zero,blue);var dup=Image(a,"Duplicate",32,100,Vector4.zero,blue);
            Image(a+"/Nested","Duplicate",32,100,Vector4.zero,orange);
            Image(a,"Icon",32,100,Vector4.zero,blue);Image(a,"Border",32,100,new Vector4(2,2,2,2),blue);
            Image(b,"Save",32,100,Vector4.zero,orange);Image(b,"case",32,100,Vector4.zero,orange);
            Image(b,"OnlyAfter",32,100,Vector4.zero,orange);Image(b,"Duplicate",32,100,Vector4.zero,orange);
            Image(b,"Icon",64,200,Vector4.zero,orange);Image(b,"Border",32,100,new Vector4(4,4,4,4),orange);
            Atlas(Dir+"/Before.spriteatlasv2",new Object[]{Asset(a),dup,Asset(a+"/Save.png")});
            Atlas(Dir+"/After.spriteatlasv2",new Object[]{Asset(b)});
            AssetDatabase.SaveAssets();Debug.Log("HPR_THEME_FIXTURE_BUILD_PASS");
        }
        static void Verify(ThemeReport r,string kind)
        {
            Check(!r.incomplete,r.reason);Check(r.baseline.kind==kind&&r.candidate.kind==kind,"correct source kind");
            Check(r.baseline.sprites.Count==7&&r.candidate.sprites.Count==6,"actual imported unique sprite identities");
            Check(r.commonUniqueNames==3&&r.equalObserved==1&&r.layoutDifferences==2,"unique name/layout counts");
            Check(r.missingNames==2&&r.addedNames==2&&r.ambiguousNames==1&&r.caseOnlyHints==1,"name contract counts");
            var d=r.findings.Single(x=>x.code=="AMBIGUOUS_NAME");
            Check(d.name=="Duplicate"&&d.baseline.Count==2&&d.candidate.Count==1&&d.baseline.Select(x=>x.guid+":"+x.localId).Distinct().Count()==2,"distinct same-name source identities");
            Check(r.findings.Any(x=>x.code=="CASE_ONLY_HINT"&&x.name=="Case"),"case-only hint");
            Check(r.findings.Where(x=>x.code=="LAYOUT_METADATA_DIFFERS").Select(x=>x.name).OrderBy(x=>x).SequenceEqual(new[]{"Border","Icon"}),"actual layout mismatches");
        }
        public static void Run()
        {
            Scope();
            var a=Asset(Dir+"/Before");var b=Asset(Dir+"/After");
            var r=SpriteThemeReview.Compare(a,b);Write("folder-report.json",JsonUtility.ToJson(r,true));Verify(r,"source-folder");
            Check(SpriteThemeReview.Compare(a,a).incomplete,"same source refused");
            Check(SpriteThemeReview.Compare(a,Asset(Dir+"/Before/Nested")).incomplete,"overlapping folders refused");
            Check(SpriteThemeReview.Compare(a,Asset(Dir+"/Empty")).incomplete,"empty source incomplete");
            Check(SpriteThemeReview.Compare(a,b,()=>true).incomplete,"cancellation incomplete");
            SpriteThemeReview.ExportNew(r,a,b,Path.Combine(Output,"folder-export.json"));
            bool refused=false;try{SpriteThemeReview.ExportNew(r,a,b,Path.Combine(Output,"folder-export.json"));}catch(IOException){refused=true;}Check(refused,"overwrite refused");
            refused=false;try{SpriteThemeReview.ExportNew(r,a,b,Path.Combine(Project,"refused.json"));}catch(IOException){refused=true;}Check(refused&&!File.Exists(Path.Combine(Project,"refused.json")),"in-project output refused");
            refused=false;try{SpriteThemeReview.ExportNew(r,b,a,Path.Combine(Output,"wrong-source.json"));}catch(InvalidOperationException){refused=true;}Check(refused&&!File.Exists(Path.Combine(Output,"wrong-source.json")),"wrong selected sources refused");
            var at=AssetDatabase.LoadAssetAtPath<SpriteAtlas>(Dir+"/Before.spriteatlasv2");
            var bt=AssetDatabase.LoadAssetAtPath<SpriteAtlas>(Dir+"/After.spriteatlasv2");
            Check(at!=null&&bt!=null,"reopen actual saved native V2 atlases");
            var ar=SpriteThemeReview.Compare(at,bt);Write("atlas-report.json",JsonUtility.ToJson(ar,true));Verify(ar,"master-atlas-source");
            Check(ar.baseline.packableCount>=2&&ar.baseline.repeatedReferences>=1,"overlap handled without false ambiguity");
            Check(ar.baseline.sprites.Select(x=>x.guid+":"+x.localId).SequenceEqual(r.baseline.sprites.Select(x=>x.guid+":"+x.localId)),"atlas source identities match folder");
            Check(ar.candidate.sprites.Select(x=>x.guid+":"+x.localId).SequenceEqual(r.candidate.sprites.Select(x=>x.guid+":"+x.localId)),"candidate identities match folder");
            Check(SpriteThemeReview.Compare(a,bt).incomplete,"mixed scopes refused");
            SpriteThemeReview.ExportNew(ar,at,bt,Path.Combine(Output,"atlas-export.json"));
            Write("result.txt","HPR_THEME_NATIVE_PASS "+Application.unityVersion);
            Debug.Log("HPR_THEME_NATIVE_PASS "+Application.unityVersion);
        }
    }
}
#endif
