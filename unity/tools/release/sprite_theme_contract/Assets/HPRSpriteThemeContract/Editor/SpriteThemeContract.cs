#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace HPR.SpriteThemeContract
{
    [Serializable] public sealed class SpriteSource
    {
        public string name, path, guid, localId;
        public float width, height, pivotX, pivotY, pixelsPerUnit;
        public float borderLeft, borderBottom, borderRight, borderTop;
    }
    [Serializable] public sealed class ThemeSource
    {
        public string path, guid, localId, kind;
        public int packableCount, repeatedReferences;
        public List<SpriteSource> sprites = new List<SpriteSource>();
    }
    [Serializable] public sealed class ThemeFinding
    {
        public string code, name, detail;
        public List<SpriteSource> baseline = new List<SpriteSource>(), candidate = new List<SpriteSource>();
    }
    [Serializable] public sealed class ThemeReport
    {
        public int schemaVersion = 1, commonUniqueNames, equalObserved, missingNames, addedNames, ambiguousNames, layoutDifferences, caseOnlyHints;
        public bool incomplete = true;
        public string unityVersion, reason;
        public ThemeSource baseline = new ThemeSource(), candidate = new ThemeSource();
        public List<ThemeFinding> findings = new List<ThemeFinding>();
    }
    /// <summary>Read-only comparison of selected imported source sprites; never packs or edits an atlas.</summary>
    public static class SpriteThemeReview
    {
        public const int MaxSources = 4096, MaxSprites = 8192, MaxFindings = 16384, MaxPackables = 4096, MaxText = 1024;
        const string Scope = "Imported source sprite names and layout metadata only. Not a packed atlas, rendered image, memory or runtime lookup guarantee.";
        static void Stable()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the review in stable Edit Mode.");
        }
        static string Checked(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > MaxText || s.IndexOf('\0') >= 0)
                throw new InvalidOperationException("Missing or oversized source identity/name.");
            return s;
        }
        static string AssetPath(Object o)
        {
            if (o == null || !EditorUtility.IsPersistent(o) || EditorUtility.IsDirty(o))
                throw new InvalidOperationException("Select saved persistent source assets, not unsaved objects.");
            string p = Checked(AssetDatabase.GetAssetPath(o));
            if (!p.StartsWith("Assets/", StringComparison.Ordinal) || p.IndexOf('\\') >= 0)
                throw new InvalidOperationException("Only sources under Assets are supported.");
            return p;
        }
        static void Identity(Object o, out string guid, out string localId)
        {
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out guid, out long id) ||
                string.IsNullOrEmpty(guid) || id == 0)
                throw new InvalidOperationException("A persistent source identity is unavailable.");
            localId = id.ToString(CultureInfo.InvariantCulture);
        }
        static void Cancel(Func<bool> cancel)
        { if (cancel != null && cancel()) throw new OperationCanceledException(); }
        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static void Read(Object selected, ThemeSource source, Func<bool> cancel)
        {
            Stable(); source.path = AssetPath(selected); Identity(selected, out source.guid, out source.localId);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var paths = new HashSet<string>(StringComparer.Ordinal);
            var folders = new HashSet<string>(StringComparer.Ordinal);
            void SpriteRow(Sprite sprite)
            {
                Cancel(cancel); string p = AssetPath(sprite); Identity(sprite, out string g, out string id);
                if (!ids.Add(g + ":" + id)) { source.repeatedReferences++; return; }
                if (source.sprites.Count >= MaxSprites) throw new InvalidOperationException("Sprite limit reached; narrow the selected scope.");
                Rect rect = sprite.rect; Vector2 pivot = sprite.pivot; Vector4 border = sprite.border;
                float ppu = sprite.pixelsPerUnit;
                if (!new[]{rect.width,rect.height,pivot.x,pivot.y,border.x,border.y,border.z,border.w,ppu}.All(Finite) ||
                    rect.width <= 0 || rect.height <= 0 || ppu <= 0)
                    throw new InvalidOperationException("Invalid imported sprite layout metadata.");
                source.sprites.Add(new SpriteSource{name=Checked(sprite.name),path=p,guid=g,localId=id,
                    width=rect.width,height=rect.height,pivotX=pivot.x,pivotY=pivot.y,pixelsPerUnit=ppu,
                    borderLeft=border.x,borderBottom=border.y,borderRight=border.z,borderTop=border.w});
            }
            void PathSprites(string path, bool requireSprite)
            {
                Cancel(cancel); path=Checked(path);
                if (!path.StartsWith("Assets/",StringComparison.Ordinal) || AssetDatabase.IsValidFolder(path))
                    throw new InvalidOperationException("Unexpected source path.");
                if (!paths.Add(path)) return;
                if (paths.Count > MaxSources) throw new InvalidOperationException("Source path limit reached.");
                var assets=AssetDatabase.LoadAllAssetsAtPath(path);
                if (assets == null || assets.Length > MaxSprites) throw new InvalidOperationException("Unavailable or oversized source asset.");
                var sprites=assets.OfType<Sprite>().ToArray();
                if (requireSprite && sprites.Length==0) throw new InvalidOperationException("A selected sprite texture has no imported sprites: "+path);
                foreach(var sprite in sprites) SpriteRow(sprite);
            }
            void Folder(string folder)
            {
                if (!folders.Add(folder)) return;
                // Public AssetDatabase type indexes: explicit bounded source discovery.
                var g1=AssetDatabase.FindAssets("t:Sprite",new[]{folder});
                var g2=AssetDatabase.FindAssets("t:Texture2D",new[]{folder});
                if(g1.Length>MaxSources||g2.Length>MaxSources) throw new InvalidOperationException("Folder search limit reached.");
                var guids=g1.Concat(g2).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
                if(guids.Length>MaxSources) throw new InvalidOperationException("Folder source limit reached.");
                foreach(var g in guids)
                {
                    Cancel(cancel);
                    string p=AssetDatabase.GUIDToAssetPath(g);
                    if (string.IsNullOrEmpty(p)||!p.StartsWith(folder+"/",StringComparison.Ordinal))
                        throw new InvalidOperationException("Folder search returned an unresolved or out-of-scope asset.");
                    PathSprites(p,false);
                }
            }
            void Packable(Object value)
            {
                Cancel(cancel);
                string p=AssetPath(value);
                if(value is Sprite sprite) SpriteRow(sprite);
                else if(AssetDatabase.IsValidFolder(p)) Folder(p);
                else if(value is Texture2D)
                {
                    if(!(AssetImporter.GetAtPath(p) is TextureImporter importer)||importer.textureType!=TextureImporterType.Sprite)
                        throw new InvalidOperationException("Unsupported or non-Sprite texture packable: "+p);
                    PathSprites(p,true);
                }
                else throw new InvalidOperationException("Unsupported atlas packable: "+p);
            }
            if (selected is SpriteAtlas atlas)
            {
                source.kind="master-atlas-source";
                if(atlas.isVariant)throw new InvalidOperationException("Variant atlas: select its master instead.");
                var packables=atlas.GetPackables();
                if(packables==null||packables.Length==0||packables.Length>MaxPackables)
                    throw new InvalidOperationException("No verifiable packables, or packable limit reached; use source folders if necessary.");
                source.packableCount=packables.Length;
                foreach(var p in packables) Packable(p);
            }
            else if(AssetDatabase.IsValidFolder(source.path))
            {
                source.kind="source-folder";source.packableCount=1;Folder(source.path);
            }
            else throw new InvalidOperationException("Select a saved source folder or master Sprite Atlas.");
            if(source.sprites.Count==0)throw new InvalidOperationException("No imported source sprites found.");
            source.sprites=source.sprites.OrderBy(x=>x.name,StringComparer.Ordinal).ThenBy(x=>x.guid,StringComparer.Ordinal)
                .ThenBy(x=>x.localId,StringComparer.Ordinal).ToList();
        }
        static bool LayoutEqual(SpriteSource x, SpriteSource y)
        {
            // Compare observed pixel-space metadata, not visual or world-space equality.
            return x.width==y.width&&x.height==y.height&&x.pivotX==y.pivotX&&x.pivotY==y.pivotY&&
                x.pixelsPerUnit==y.pixelsPerUnit&&x.borderLeft==y.borderLeft&&x.borderBottom==y.borderBottom&&
                x.borderRight==y.borderRight&&x.borderTop==y.borderTop;
        }
        static void Add(ThemeReport report,string code,string name,string detail,List<SpriteSource> a,List<SpriteSource> b)
        {
            if(report.findings.Count>=MaxFindings)throw new InvalidOperationException("Finding limit reached.");
            report.findings.Add(new ThemeFinding{code=code,name=name,detail=detail,baseline=a,candidate=b});
        }
        /// <summary>Compare exact ordinal names. An ambiguous name is not treated as a matching pair.</summary>
        public static ThemeReport Compare(Object baseline,Object candidate,Func<bool> cancel=null)
        {
            var r=new ThemeReport{unityVersion=Application.unityVersion};
            try
            {
                Stable();
                if(baseline==null||candidate==null||baseline==candidate)throw new ArgumentException("Select two distinct saved sources.");
                Read(baseline,r.baseline,cancel);Read(candidate,r.candidate,cancel);
                if(r.baseline.guid==r.candidate.guid&&r.baseline.localId==r.candidate.localId)
                    throw new InvalidOperationException("Select two distinct source identities.");
                if(r.baseline.kind!=r.candidate.kind)throw new InvalidOperationException("Compare two folders or two master atlases, not mixed scopes.");
                if(r.baseline.kind=="source-folder"&&(r.baseline.path.StartsWith(r.candidate.path+"/",StringComparison.Ordinal)||
                   r.candidate.path.StartsWith(r.baseline.path+"/",StringComparison.Ordinal)))
                    throw new InvalidOperationException("Select non-overlapping source folders.");
                var a=r.baseline.sprites.GroupBy(x=>x.name,StringComparer.Ordinal).ToDictionary(x=>x.Key,x=>x.ToList(),StringComparer.Ordinal);
                var b=r.candidate.sprites.GroupBy(x=>x.name,StringComparer.Ordinal).ToDictionary(x=>x.Key,x=>x.ToList(),StringComparer.Ordinal);
                var union=a.Keys.Concat(b.Keys).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal);
                foreach(string name in union)
                {
                    Cancel(cancel);
                    var x=a.TryGetValue(name,out var old)?old:new List<SpriteSource>();
                    var y=b.TryGetValue(name,out var now)?now:new List<SpriteSource>();
                    if(x.Count>1||y.Count>1)
                    {
                        r.ambiguousNames++;
                        Add(r,"AMBIGUOUS_NAME",name,"Distinct persistent source sprites share this exact name; no pair inferred.",x,y);
                    }
                    if(x.Count==0){r.addedNames++;Add(r,"ADDED_NAME",name,"No exact baseline name.",x,y);}
                    if(y.Count==0){r.missingNames++;Add(r,"MISSING_NAME",name,"No exact candidate name.",x,y);}
                    if(x.Count!=1||y.Count!=1)continue;
                    r.commonUniqueNames++;
                    if(LayoutEqual(x[0],y[0]))r.equalObserved++;
                    else{r.layoutDifferences++;Add(r,"LAYOUT_METADATA_DIFFERS",name,"Pixel size, pivot, border or pixels-per-unit differ; inspect intended layout.",x,y);}
                }
                var byCase=b.Keys.ToLookup(x=>x,StringComparer.OrdinalIgnoreCase);
                foreach(string name in a.Keys.Where(x=>!b.ContainsKey(x)).OrderBy(x=>x,StringComparer.Ordinal))
                {
                    Cancel(cancel);
                    foreach(var near in byCase[name])
                    {
                        r.caseOnlyHints++;
                        Add(r,"CASE_ONLY_HINT",name,"Candidate spelling differs only by case: "+near+". Not treated as an exact match.",a[name],b[near]);
                    }
                }
                r.incomplete=false;r.reason=Scope;
            }
            catch(OperationCanceledException){r.reason="Canceled; incomplete review.";}
            catch(Exception e){r.reason=e.Message;}
            return r;
        }
        /// <summary>Write a new snapshot only if the exact current observations still match.</summary>
        public static void ExportNew(ThemeReport report,Object baseline,Object candidate,string destination)
        {
            if(report==null||report.incomplete||string.IsNullOrEmpty(destination)||!Path.IsPathRooted(destination))
                throw new ArgumentException("Complete report and absolute new destination required.");
            var fresh=Compare(baseline,candidate);string json=JsonUtility.ToJson(report,true);
            if(fresh.incomplete||JsonUtility.ToJson(fresh,true)!=json)throw new InvalidOperationException("Source observations changed; run a fresh review.");
            string project=Directory.GetParent(Application.dataPath).FullName.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            string full=Path.GetFullPath(destination);
            if(full.Equals(project,StringComparison.OrdinalIgnoreCase)||full.StartsWith(project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Report must be outside the Unity project.");
            foreach(var path in new[]{project,Path.GetDirectoryName(full)})
                for(var p=new DirectoryInfo(path);p!=null;p=p.Parent)
                    if(!p.Exists||(p.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Use existing ordinary directories, not a link.");
            if(Encoding.UTF8.GetByteCount(json)>32*1024*1024)throw new IOException("Report output limit.");
            using(var f=new FileStream(full,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var w=new StreamWriter(f,new UTF8Encoding(false)))w.Write(json);
        }
    }
}
#endif
