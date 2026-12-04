#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace HPR.SkinPoseBounds
{
    internal sealed class PoseObservation
    {
        internal string label="",reason="";
        internal bool complete,offscreenUpdates;
        internal int vertices,outside;
        internal float largestExcess,tolerance;
        internal Bounds reportedWorldBounds,sampledWorldBounds;
        internal string State=>!complete?"Not evaluated":outside==0?"Current pose fits reported bounds":"Current pose extends outside reported bounds";
    }

    internal static class PoseBoundsProbe
    {
        internal const int MaxVertices=250000;
        static bool Finite(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f);
        static bool Finite(Vector3 v)=>Finite(v.x)&&Finite(v.y)&&Finite(v.z);
        static bool Valid(Bounds b)=>Finite(b.center)&&Finite(b.extents)&&b.extents.x>=0&&b.extents.y>=0&&b.extents.z>=0&&Finite(b.min)&&Finite(b.max);
        static bool Equal(Vector3 a,Vector3 b)=>a.x==b.x&&a.y==b.y&&a.z==b.z;
        static bool Same(Bounds a,Bounds b)=>Equal(a.center,b.center)&&Equal(a.extents,b.extents);
        static bool Same(Matrix4x4 a,Matrix4x4 b)
        {for(int i=0;i<16;i++)if(a[i]!=b[i])return false;return true;}
        static bool Usable(Matrix4x4 m)
        {
            for(int i=0;i<16;i++)if(!Finite(m[i]))return false;
            float d=m.determinant;return Finite(d)&&Mathf.Abs(d)>1e-10f;
        }
        internal static PoseObservation Read(SkinnedMeshRenderer r,float tolerance)
        {
            var c=new PoseObservation{tolerance=tolerance};
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)
            {c.reason="Inspect in stable Edit Mode only.";return c;}
            if(r==null){c.reason="Choose a Skinned Mesh Renderer.";return c;}
            c.label=r.name;c.offscreenUpdates=r.updateWhenOffscreen;
            if(EditorUtility.IsPersistent(r)||!r.gameObject.scene.IsValid()||!r.gameObject.scene.isLoaded||!r.gameObject.activeInHierarchy||!r.enabled)
            {c.reason="Choose an enabled renderer in a loaded scene or prefab stage.";return c;}
            if(!Finite(tolerance)||tolerance<0||tolerance>1)
            {c.reason="Tolerance must be finite and between zero and one world unit.";return c;}
            var source=r.sharedMesh;
            if(source==null||source.vertexCount<=0||source.vertexCount>MaxVertices)
            {c.reason="No mesh or mesh outside the bounded vertex limit.";return c;}
            if(r.GetComponent<Cloth>()!=null)
            {c.reason="Cloth simulation is outside this CPU snapshot check.";return c;}
            var matrix=r.transform.localToWorldMatrix;var before=r.bounds;
            if(!Usable(matrix)||!Valid(before))
            {c.reason="Nonfinite or singular transform, or invalid reported bounds.";return c;}
            Mesh baked=null;
            try
            {
                baked=new Mesh{hideFlags=HideFlags.HideAndDontSave};
                // Installed native coordinate oracle: request scale compensation
                // before applying the full renderer Transform matrix.
                // false already embeds scaling and would double-apply it.
                r.BakeMesh(baked,true);
                if(baked.vertexCount!=source.vertexCount||baked.vertexCount<=0||baked.vertexCount>MaxVertices)
                {c.reason="Native snapshot vertex coverage differs from the mesh.";return c;}
                var vertices=new List<Vector3>(baked.vertexCount);baked.GetVertices(vertices);
                if(vertices.Count!=source.vertexCount||r.sharedMesh!=source||!Same(matrix,r.transform.localToWorldMatrix)||!Same(before,r.bounds))
                {c.reason="Mesh, transform or reported bounds changed during inspection.";return c;}
                Vector3 low=before.min,high=before.max,min=Vector3.zero,max=Vector3.zero;
                int outside=0;float largest=0;
                for(int i=0;i<vertices.Count;i++)
                {
                    Vector3 p=matrix.MultiplyPoint3x4(vertices[i]);
                    if(!Finite(p)){c.reason="Native snapshot has nonfinite world coordinates.";return c;}
                    if(i==0){min=p;max=p;}else{min=Vector3.Min(min,p);max=Vector3.Max(max,p);}
                    float excess=Mathf.Max(0,Mathf.Max(Mathf.Max(low.x-p.x,p.x-high.x),Mathf.Max(Mathf.Max(low.y-p.y,p.y-high.y),Mathf.Max(low.z-p.z,p.z-high.z))));
                    if(!Finite(excess)){c.reason="Coordinate range exceeds finite inspection.";return c;}
                    if(excess>tolerance)outside++;
                    largest=Mathf.Max(largest,excess);
                }
                var sample=new Bounds();sample.SetMinMax(min,max);
                if(!Valid(sample)){c.reason="Sampled bounds invalid.";return c;}
                c.vertices=vertices.Count;c.outside=outside;c.largestExcess=largest;
                c.reportedWorldBounds=before;c.sampledWorldBounds=sample;c.complete=true;
                c.reason="Current native CPU-baked vertex snapshot compared with the renderer's reported world-axis-aligned bounds. Not proof of camera visibility, GPU deformation or other poses.";
                return c;
            }
            catch(Exception e){c.reason="Native snapshot unavailable: "+e.GetType().Name;return c;}
            finally{if(baked!=null)Object.DestroyImmediate(baked);}
        }
    }
}
#endif
