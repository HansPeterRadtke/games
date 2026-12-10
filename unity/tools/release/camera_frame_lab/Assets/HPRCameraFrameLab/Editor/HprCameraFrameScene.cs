// Copyright (c) Multiverse. Original private evaluation source.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace HPR.CameraFrameLab
{
    public sealed class CameraFrameSnapshot
    {
        public readonly Camera camera;
        public readonly MeshRenderer[] renderers;
        internal readonly Mesh[] meshes;
        internal readonly Bounds[] bounds;
        internal readonly Matrix4x4[] matrices;
        internal readonly Matrix4x4 view,projection;
        internal readonly Vector3 position;
        internal readonly Quaternion rotation;
        internal readonly bool ortho;
        internal readonly float lens,aspect,near,far;
        internal readonly int mask;
        internal readonly RenderPipelineAsset pipeline;
        internal readonly Component urpData;
        internal readonly string urpState,pipelineState;
        internal readonly FramePoint[] points;
        internal CameraFrameSnapshot(Camera camera,MeshRenderer[] renderers,Mesh[] meshes,Bounds[] bounds,Matrix4x4[] matrices,FramePoint[] points,RenderPipelineAsset pipeline,Component urpData,string urpState,string pipelineState)
        {
            this.camera=camera;this.renderers=renderers;this.meshes=meshes;this.bounds=bounds;this.matrices=matrices;this.points=points;
            this.pipeline=pipeline;this.urpData=urpData;this.urpState=urpState;this.pipelineState=pipelineState;
            view=camera.worldToCameraMatrix;projection=camera.projectionMatrix;position=camera.transform.position;rotation=camera.transform.rotation;
            ortho=camera.orthographic;lens=ortho?camera.orthographicSize:camera.fieldOfView;aspect=camera.aspect;near=camera.nearClipPlane;far=camera.farClipPlane;mask=camera.cullingMask;
        }
        public FrameReport Preview(double margin,double customAspect)=>FrameMath.Solve(points,ortho,lens,near,far,margin,aspect,customAspect);
    }
    public static class CameraFrameScene
    {
        static void Require(bool v,string m){if(!v)throw new InvalidOperationException(m);}
        static bool NearMatrix(Matrix4x4 a,Matrix4x4 b)
        {
            for(int i=0;i<16;i++)
                if(!FrameMath.Finite(a[i])||!FrameMath.Finite(b[i])||Math.Abs(a[i]-b[i])>2e-5*(1+Math.Max(Math.Abs(a[i]),Math.Abs(b[i]))))return false;
            return true;
        }
        static bool Ordinary(Component c)
        {
            if(c==null)return false;
            var g=c.gameObject;var s=g.scene;
            if(!s.IsValid()||!s.isLoaded||s!=SceneManager.GetActiveScene()||EditorSceneManager.IsPreviewScene(s)||
               PrefabStageUtility.GetCurrentPrefabStage()!=null||EditorUtility.IsPersistent(c)||!g.activeInHierarchy)return false;
            for(Transform t=c.transform;t!=null;t=t.parent)
                if(PrefabUtility.IsPartOfPrefabInstance(t)||EditorUtility.IsPersistent(t)||
                    ((t.hideFlags|t.gameObject.hideFlags)&(HideFlags.NotEditable|HideFlags.DontSave))!=0)return false;
            return true;
        }
        // The optional URP bridge uses only documented public instance getters
        // on exact known Unity URP types. No internal editor APIs, private
        // serialized field names, package install, or arbitrary script invocation.
        const string UrpAssembly="Unity.RenderPipelines.Universal.Runtime";
        const string UrpDataType="UnityEngine.Rendering.Universal.UniversalAdditionalCameraData";
        const string UrpPipelineType="UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset";
        static bool ExactUrp(UnityEngine.Object o,string type)
        {
            return o!=null&&o.GetType().FullName==type&&
                o.GetType().Assembly.GetName().Name==UrpAssembly;
        }
        static object PublicGet(Component component,string name)
        {
            var property=component.GetType().GetProperty(name,BindingFlags.Instance|BindingFlags.Public);
            Require(property!=null&&property.GetIndexParameters().Length==0&&
                property.GetGetMethod(false)!=null&&!property.GetGetMethod(false).IsStatic,
                "This URP version does not expose the required public camera property: "+name+".");
            try{return property.GetValue(component,null);}
            catch(TargetInvocationException ex){throw new InvalidOperationException("URP camera state could not be read: "+name+".",ex.InnerException??ex);}
        }
        static string Fingerprint(UnityEngine.Object o)
        {
            if(o==null)return "";
            string state=EditorJsonUtility.ToJson(o);
            Require(state!=null&&state.Length<=262144,"Camera or pipeline state is too large to verify safely.");
            return state;
        }
        static void Eligibility(Camera c,out RenderPipelineAsset pipeline,out Component urpData,out string urpState,out string pipelineState)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode,"Edit Mode only.");
            Require(Ordinary(c)&&c.enabled&&c.transform.parent==null&&c.transform.localScale.Equals(Vector3.one),"Choose an active enabled root camera in the ordinary active scene with unit scale.");
            Require(!c.usePhysicalProperties&&!c.stereoEnabled&&c.targetTexture==null&&c.rect.Equals(new Rect(0,0,1,1)),"Physical, stereo, target-texture and partial-viewport cameras are excluded.");
            pipeline=GraphicsSettings.currentRenderPipeline;
            urpData=null;
            foreach(var component in c.GetComponents<Component>())
            {
                if(component is Transform||component is Camera||component is AudioListener)continue;
                Require(urpData==null&&ExactUrp(component,UrpDataType)&&ExactUrp(pipeline,UrpPipelineType)&&
                    component is Behaviour b&&b.enabled,"Only ordinary camera components and one enabled URP Base camera data component under active URP are supported.");
                urpData=component;
            }
            if(urpData!=null)
            {
                Require(PublicGet(urpData,"renderType")?.ToString()=="Base","URP Overlay cameras are excluded.");
                // Public cameraStack returns null for renderers with unsupported
                // stacking semantics. Do not initialize, repair or change a stack.
                var stack=PublicGet(urpData,"cameraStack") as IList;
                Require(stack!=null&&stack.Count==0,"URP camera stacking or an unavailable stack is excluded.");
                Require(PublicGet(urpData,"useScreenCoordOverride") is bool overridden&&!overridden,"URP screen coordinate override is excluded.");
                var aa=PublicGet(urpData,"antialiasing");
                Require(aa!=null&&aa.ToString()!="TemporalAntiAliasing","URP temporal projection jitter is excluded.");
            }
            urpState=Fingerprint(urpData);pipelineState=Fingerprint(pipeline);
            Require(FrameMath.Finite(c.aspect)&&c.aspect>=.1&&c.aspect<=10&&c.nearClipPlane>0&&c.farClipPlane>c.nearClipPlane,"Unsupported camera dimensions.");
            Matrix4x4 v=Matrix4x4.Scale(new Vector3(1,1,-1))*Matrix4x4.TRS(c.transform.position,c.transform.rotation,Vector3.one).inverse;
            float h=c.orthographicSize,w=h*c.aspect;
            Matrix4x4 p=c.orthographic?Matrix4x4.Ortho(-w,w,-h,h,c.nearClipPlane,c.farClipPlane):Matrix4x4.Perspective(c.fieldOfView,c.aspect,c.nearClipPlane,c.farClipPlane);
            Require(NearMatrix(v,c.worldToCameraMatrix)&&NearMatrix(p,c.projectionMatrix),"Custom camera view or projection matrix is excluded.");
        }
        public static CameraFrameSnapshot Capture(Camera camera,IEnumerable<MeshRenderer> targets)
        {
            Eligibility(camera,out var pipeline,out var urpData,out var urpState,out var pipelineState);
            Require(targets!=null,"Select one to sixty-four static mesh renderers.");
            var rs=targets.Take(65).ToArray();
            Require(rs.Length>0&&rs.Length<=64&&rs.All(x=>x!=null)&&rs.Distinct().Count()==rs.Length,"Select one to sixty-four distinct static mesh renderers.");
            // Preserve explicit captured order; geometry union is order independent.
            var meshes=new Mesh[rs.Length];var bounds=new Bounds[rs.Length];var matrices=new Matrix4x4[rs.Length];
            var points=new List<FramePoint>(rs.Length*8);
            for(int i=0;i<rs.Length;i++)
            {
                var r=rs[i];Require(Ordinary(r)&&r.enabled&&!r.forceRenderingOff,"Use active enabled ordinary scene mesh renderers.");
                Require((camera.cullingMask&(1<<r.gameObject.layer))!=0,"A selected renderer is excluded by the camera culling mask.");
                var f=r.GetComponent<MeshFilter>();Require(f!=null&&f.sharedMesh!=null,"A static MeshFilter and shared mesh are required.");
                meshes[i]=f.sharedMesh;bounds[i]=meshes[i].bounds;matrices[i]=r.localToWorldMatrix;
                var b=bounds[i];var m=matrices[i];
                // Oriented local mesh bounds, not the larger combined world AABB.
                foreach(float x in new[]{b.min.x,b.max.x})foreach(float y in new[]{b.min.y,b.max.y})foreach(float z in new[]{b.min.z,b.max.z})
                {
                    Vector3 world=m.MultiplyPoint3x4(new Vector3(x,y,z));
                    Vector3 p=camera.worldToCameraMatrix.MultiplyPoint3x4(world);
                    points.Add(new FramePoint(p.x,p.y,-p.z));
                }
            }
            var s=new CameraFrameSnapshot(camera,rs,meshes,bounds,matrices,points.ToArray(),pipeline,urpData,urpState,pipelineState);
            // Validate even when no preview options have yet been entered.
            s.Preview(.05,4d/3);
            return s;
        }
        static CameraFrameSnapshot Fresh(CameraFrameSnapshot s)
        {
            Require(s!=null,"Capture the camera and selected static meshes first.");
            var n=Capture(s.camera,s.renderers);
            Require(n.position.Equals(s.position)&&n.rotation.Equals(s.rotation)&&n.ortho==s.ortho&&n.lens.Equals(s.lens)&&
                n.aspect.Equals(s.aspect)&&n.near.Equals(s.near)&&n.far.Equals(s.far)&&n.mask==s.mask&&SamePipeline(n,s)&&n.view.Equals(s.view)&&n.projection.Equals(s.projection)&&
                n.renderers.SequenceEqual(s.renderers)&&n.meshes.SequenceEqual(s.meshes)&&n.bounds.SequenceEqual(s.bounds)&&n.matrices.SequenceEqual(s.matrices),
                "Captured camera or mesh bounds changed. Capture again.");
            return n;
        }
        static bool SamePipeline(CameraFrameSnapshot a,CameraFrameSnapshot b)
        {
            return a.pipeline==b.pipeline&&a.urpData==b.urpData&&
                a.urpState==b.urpState&&a.pipelineState==b.pipelineState;
        }
        public static bool SameTargets(CameraFrameSnapshot s,IEnumerable<MeshRenderer> targets)
        {
            if(s==null||targets==null)return false;
            var selected=targets.Take(65).ToArray();
            return selected.Length==s.renderers.Length&&selected.All(x=>x!=null)&&
                new HashSet<MeshRenderer>(selected).SetEquals(s.renderers);
        }
        public static bool IsCurrent(CameraFrameSnapshot s,out string reason)
        {try{Fresh(s);reason=null;return true;}catch(Exception e){reason=e.Message;return false;}}
        public static CameraFrameSnapshot Apply(CameraFrameSnapshot s,double margin,double customAspect)
        {
            var n=Fresh(s);var report=n.Preview(margin,customAspect);
            Require(report.canFit,"No supported lens-only solution.");
            float proposed=(float)report.proposedLens;
            if(proposed.Equals(n.lens))return n;
            var camera=n.camera;
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Apply Camera Frame Lab lens");
            Undo.RegisterCompleteObjectUndo(camera,"Apply Camera Frame Lab lens");
            try
            {
                if(n.ortho)camera.orthographicSize=proposed;else camera.fieldOfView=proposed;
                var actual=Capture(camera,n.renderers);
                var check=actual.Preview(margin,customAspect);
                Require(actual.position.Equals(n.position)&&actual.rotation.Equals(n.rotation)&&actual.ortho==n.ortho&&actual.aspect.Equals(n.aspect)&&
                    actual.near.Equals(n.near)&&actual.far.Equals(n.far)&&actual.mask==n.mask&&SamePipeline(actual,n)&&actual.bounds.SequenceEqual(n.bounds)&&actual.matrices.SequenceEqual(n.matrices)&&
                    actual.lens.Equals(proposed)&&check.depthValid&&check.cases.All(c=>c.currentFits),"Native post-apply check failed.");
                Undo.CollapseUndoOperations(group);return actual;
            }
            catch(Exception e)
            {
                Undo.RevertAllDownToGroup(group);
                try{Fresh(n);}catch(Exception rollback){throw new InvalidOperationException("Lens change failed and rollback could not be verified.",new AggregateException(e,rollback));}
                throw new InvalidOperationException("Lens change refused; original camera restored. "+e.Message,e);
            }
        }
    }
}
#endif
