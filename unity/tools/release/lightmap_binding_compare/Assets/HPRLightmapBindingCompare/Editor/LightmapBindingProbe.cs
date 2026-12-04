#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HPR.LightmapBindingCompare
{
    [Serializable]
    public sealed class Binding
    {
        public string id, label, scene, state, detail;
        public int index;
        public string color, direction, mask, mode;
        public Vector4 scaleOffset;
    }
    [Serializable]
    public sealed class Snapshot
    {
        public string editor, capturedUtc, scope, limitation;
        public bool playing, partial;
        public List<Binding> rows=new List<Binding>();
    }
    public sealed class Difference
    {
        public Binding before, after;
        public string state, explanation;
    }

    // Public, read-only observation. No texture reads, scene changes or lighting API setters.
    public static class LightmapBindingProbe
    {
        public const int Limit=256;
        const string Unresolved="Unresolved";
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        static bool Finite(Vector4 v)=>Finite(v.x)&&Finite(v.y)&&Finite(v.z)&&Finite(v.w);
        static string Name(Renderer r)=>r.gameObject.name+" ("+r.GetType().Name+")";
        static bool SavedIdentity(Renderer r,out string id,out string scene,out string why)
        {
            id="";scene="";why="";
            if(r==null||EditorUtility.IsPersistent(r)){why="Not a loaded scene renderer.";return false;}
            Scene s=r.gameObject.scene;
            scene=s.path;
            if(!s.IsValid()||!s.isLoaded||string.IsNullOrEmpty(scene)||s.isDirty)
            {why="Scene must be saved, loaded and unchanged. Unsaved identities are not compared.";return false;}
            int copies=0;
            for(int i=0;i<SceneManager.sceneCount;i++)
            {
                var other=SceneManager.GetSceneAt(i);
                if(other.isLoaded&&string.Equals(other.path,scene,StringComparison.Ordinal))copies++;
            }
            if(copies!=1){why="The scene asset is loaded more than once or is outside the loaded scene set.";return false;}
            var key=GlobalObjectId.GetGlobalObjectIdSlow(r);
            string guid=AssetDatabase.AssetPathToGUID(scene);
            if(string.IsNullOrEmpty(guid)||key.identifierType!=2||key.targetObjectId==0||
               !string.Equals(key.assetGUID.ToString(),guid,StringComparison.OrdinalIgnoreCase))
            {why="Unity did not provide a verified saved scene object identity.";return false;}
            id=key.ToString();return true;
        }
        // Asset identity, NOT texture content or a pixel comparison.
        static string TextureKey(Texture t,out bool known)
        {
            known=true;
            if(t==null)return "(none)";
            if(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(t,out string guid,out long local)&&
               !string.IsNullOrEmpty(guid)&&local!=0)
                return guid+":"+local.ToString(CultureInfo.InvariantCulture)+" | "+AssetDatabase.GetAssetPath(t);
            known=false;return "(transient texture: "+t.name+")";
        }
        static string IdentityPart(string token)
        {
            int n=token.IndexOf(" | ",StringComparison.Ordinal);
            return n<0?token:token.Substring(0,n);
        }
        static Binding Read(Renderer r,LightmapData[] maps,LightmapsMode mode)
        {
            var b=new Binding{label=r==null?"(missing renderer)":Name(r),state=Unresolved,
                color="(not observed)",direction="(not observed)",mask="(not observed)",mode=mode.ToString(),index=-1};
            if(!SavedIdentity(r,out b.id,out b.scene,out b.detail))return b;
            b.index=r.lightmapIndex;b.scaleOffset=r.lightmapScaleOffset;
            if(b.index==-1||b.index==65535){b.state="Unassigned";b.detail="No baked lightmap assignment.";return b;}
            if(b.index==65534){b.state="Contributor only";b.detail="Unity reserved contributor index; no assigned map.";return b;}
            if(b.index<0||b.index>=maps.Length||maps[b.index]==null)
            {b.state="Invalid index";b.detail="Index does not resolve in the currently loaded lightmap array.";return b;}
            var m=maps[b.index];
            b.color=TextureKey(m.lightmapColor,out bool c);
            b.direction=TextureKey(m.lightmapDir,out bool d);
            b.mask=TextureKey(m.shadowMask,out bool k);
            if(m.lightmapColor==null)
            {b.state="Missing color";b.detail="Assigned index has no color texture.";return b;}
            if(mode==LightmapsMode.CombinedDirectional&&m.lightmapDir==null)
            {b.state="Missing direction";b.detail="Directional mode requires a direction texture.";return b;}
            if(!c||!d||!k||!Finite(b.scaleOffset))
            {b.state=Unresolved;b.detail="A texture is transient or the atlas transform is not finite.";return b;}
            b.state="Bound";b.detail="Saved texture identities and atlas transform resolved.";return b;
        }
        public static Snapshot Capture(IEnumerable<Renderer> renderers,string scope)
        {
            var s=new Snapshot{editor=Application.unityVersion,playing=EditorApplication.isPlaying,
                capturedUtc=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture),scope=scope??"",
                limitation="Observed loaded bindings only. Does not certify baked lighting, shaders, probes, texture contents or build output."};
            var maps=LightmapSettings.lightmaps??Array.Empty<LightmapData>();
            var mode=LightmapSettings.lightmapsMode;
            var seen=new HashSet<Renderer>();
            foreach(var r in renderers)
            {
                if(r==null||!seen.Add(r))continue;
                if(s.rows.Count==Limit){s.partial=true;break;}
                s.rows.Add(Read(r,maps,mode));
            }
            var ids=new Dictionary<string,int>(StringComparer.Ordinal);
            foreach(var b in s.rows)if(!string.IsNullOrEmpty(b.id))
            {ids.TryGetValue(b.id,out int count);ids[b.id]=count+1;}
            foreach(var b in s.rows)if(!string.IsNullOrEmpty(b.id)&&ids[b.id]!=1)
            {b.id="";b.state=Unresolved;b.detail="Duplicate saved renderer identity; correspondence unavailable.";}
            s.rows.Sort((a,b)=>string.CompareOrdinal(a.scene+"\u001f"+a.label+"\u001f"+a.id,b.scene+"\u001f"+b.label+"\u001f"+b.id));
            return s;
        }
        static Difference Diff(Binding a,Binding b,string state,string why)
            =>new Difference{before=a,after=b,state=state,explanation=why};
        static bool SameOffset(Vector4 a,Vector4 b)=>a.x.Equals(b.x)&&a.y.Equals(b.y)&&a.z.Equals(b.z)&&a.w.Equals(b.w);
        static bool SameMap(Binding a,Binding b)=>IdentityPart(a.color)==IdentityPart(b.color)&&
            IdentityPart(a.direction)==IdentityPart(b.direction)&&IdentityPart(a.mask)==IdentityPart(b.mask)&&
            a.mode==b.mode&&SameOffset(a.scaleOffset,b.scaleOffset);
        public static List<Difference> Compare(Snapshot baseline,Snapshot current)
        {
            if(baseline==null||current==null)throw new ArgumentNullException("Both snapshots are required");
            var list=new List<Difference>();
            if(baseline.partial||current.partial||baseline.editor!=current.editor)
            {list.Add(Diff(null,null,"Not comparable","Capture incomplete or Editor versions differ. Narrow the selection."));return list;}
            if(baseline.rows.Count==0||current.rows.Count==0)
            {list.Add(Diff(null,null,"Not comparable","One capture has no selected scene renderers. Select the corresponding saved objects."));return list;}
            var now=new Dictionary<string,Binding>(StringComparer.Ordinal);
            foreach(var b in current.rows)if(!string.IsNullOrEmpty(b.id))now.Add(b.id,b);
            var prior=new HashSet<string>(StringComparer.Ordinal);
            foreach(var a in baseline.rows)
            {
                if(string.IsNullOrEmpty(a.id)){list.Add(Diff(a,null,Unresolved,a.detail));continue;}
                prior.Add(a.id);
                if(!now.TryGetValue(a.id,out Binding b))
                {list.Add(Diff(a,null,"Not selected now","Original identity absent from current selected loaded renderers. No inference of deletion."));continue;}
                if(a.scene!=b.scene){list.Add(Diff(a,b,Unresolved,"Saved scene path changed; correspondence requires review."));continue;}
                if(a.state=="Bound"&&b.state=="Bound")
                {
                    bool same=SameMap(a,b);
                    list.Add(Diff(a,b,same?(a.index==b.index?"Same binding":"Index remapped"):"Binding changed",
                        same?"Texture asset identities, mode and atlas transform agree; pixel content is not checked.":"Texture identity, lightmap mode or atlas transform differs."));
                }
                else if(a.state==Unresolved||b.state==Unresolved)
                    list.Add(Diff(a,b,Unresolved,"At least one binding cannot be resolved; equality is not established."));
                else if(a.state==b.state&&(a.state=="Unassigned"||a.state=="Contributor only"))
                    list.Add(Diff(a,b,"Same assignment state","No assigned baked texture in either capture."));
                else if(a.state==b.state)
                    list.Add(Diff(a,b,"Review required","Both captures report "+a.state+"; equality is not established."));
                else
                    list.Add(Diff(a,b,"Assignment state changed",a.state+" → "+b.state));
            }
            foreach(var b in current.rows)
            {
                if(string.IsNullOrEmpty(b.id))list.Add(Diff(null,b,Unresolved,b.detail));
                else if(!prior.Contains(b.id))list.Add(Diff(null,b,"Newly selected","Identity not present in the baseline selection."));
            }
            return list;
        }
    }
}
#endif
