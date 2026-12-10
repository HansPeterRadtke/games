// Copyright (c) Multiverse. Original private evaluation implementation.
#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HPR.TerrainBorders
{
    [Serializable] public sealed class TileSnapshot
    {
        public string name,scenePath,objectId,dataPath,dataGuid;
        public Footprint footprint;
        public double baseY,heightRange;
        public int resolution,groupId,borderHoleCells;
        public bool autoConnect,drawHeightmap;
    }

    [Serializable] public sealed class TerrainBorderReport
    {
        public string schema="hpr-terrain-border-v1",capturedUtc,editorVersion,direction;
        public string scope="Saved scene, CPU heightmap edge profiles; not runtime, rendered LOD, normal, texture, collider, or GPU synchronization proof.";
        public double horizontalTolerance,verticalTolerance;
        public TileSnapshot a,b;
        public BorderGeometry geometry;
        public BorderHeights heights;
        public bool reciprocalA,reciprocalB,sharedTerrainData,mixedResolution,groupIdsMatch;
    }

    public static class TerrainBorderScene
    {
        static void Check(bool ok,string m)
        { if(!ok)throw new InvalidOperationException(m); }

        static void Eligible(Terrain t)
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode,"Inspect in Edit Mode only.");
            Check(t!=null,"Select two Terrain components.");
            var g=t.gameObject;var s=g.scene;var p=t.transform;
            Check(s.IsValid()&&s.isLoaded&&s==SceneManager.GetActiveScene()&&!EditorSceneManager.IsPreviewScene(s)&&
                !string.IsNullOrEmpty(s.path)&&!s.isDirty&&PrefabStageUtility.GetCurrentPrefabStage()==null,
                "Save the active ordinary scene before inspecting; no preview or Prefab Mode.");
            Check(t.enabled&&g.activeInHierarchy&&p.parent==null&&p.localScale.Equals(Vector3.one)&&
                p.rotation.Equals(Quaternion.identity)&&!PrefabUtility.IsPartOfPrefabInstance(g)&&
                !EditorUtility.IsPersistent(t)&&((t.hideFlags|g.hideFlags)&(HideFlags.DontSave|HideFlags.NotEditable))==0,
                "Use enabled, unscaled, unrotated root Terrain objects outside prefab instances.");
            var d=t.terrainData;
            Check(d!=null&&EditorUtility.IsPersistent(d)&&!EditorUtility.IsDirty(d)&&
                AssetDatabase.GetAssetPath(d).StartsWith("Assets/",StringComparison.Ordinal),
                "Use saved clean TerrainData under Assets. Finish terrain painting and save first.");
            Check(d.heightmapResolution>=33&&d.heightmapResolution<=TerrainBorderMath.MaxResolution&&
                d.holesResolution==d.heightmapResolution-1,"Unsupported height or hole grid.");
            var pos=p.position;var size=d.size;
            Check(TerrainBorderMath.Finite(pos.y)&&TerrainBorderMath.Finite(size.y)&&
                size.y>0&&size.y<=TerrainBorderMath.MaxMagnitude&&Math.Abs(pos.y)<=TerrainBorderMath.MaxMagnitude&&
                Math.Abs((double)pos.y+size.y)<=TerrainBorderMath.MaxMagnitude,"Unsupported height range.");
        }

        static Terrain Neighbor(Terrain t,Facing side)
        {
            switch(side)
            {
                case Facing.PositiveX:return t.rightNeighbor;
                case Facing.NegativeX:return t.leftNeighbor;
                case Facing.PositiveZ:return t.topNeighbor;
                case Facing.NegativeZ:return t.bottomNeighbor;
                default:throw new ArgumentException("Unknown edge direction.");
            }
        }

        static bool XEdge(Facing f)=>f==Facing.PositiveX||f==Facing.NegativeX;
        static bool Positive(Facing f)=>f==Facing.PositiveX||f==Facing.PositiveZ;

        static double[] ReadEdge(Terrain t,Facing side)
        {
            var d=t.terrainData;int n=d.heightmapResolution;
            bool x=XEdge(side);int index=Positive(side)?n-1:0;
            float[,] values=x?d.GetHeights(index,0,1,n):d.GetHeights(0,index,n,1);
            Check(values.GetLength(0)==(x?n:1)&&values.GetLength(1)==(x?1:n),"Unexpected native edge shape.");
            var result=new double[n];
            for(int i=0;i<n;i++)
            {
                double h=x?values[i,0]:values[0,i];
                Check(TerrainBorderMath.Finite(h)&&h>=0&&h<=1,"Invalid native normalized height.");
                result[i]=(double)t.transform.position.y+h*d.size.y;
            }
            return result;
        }

        static int ReadBorderHoles(TerrainData d,Facing side)
        {
            int n=d.holesResolution,index=Positive(side)?n-1:0;bool x=XEdge(side);
            bool[,] values=x?d.GetHoles(index,0,1,n):d.GetHoles(0,index,n,1);
            Check(values.GetLength(0)==(x?n:1)&&values.GetLength(1)==(x?1:n),"Unexpected native hole strip.");
            int count=0;foreach(bool solid in values)if(!solid)count++;
            return count;
        }

        static TileSnapshot Tile(Terrain t,Facing side)
        {
            var p=t.transform.position;var d=t.terrainData;var size=d.size;
            string path=AssetDatabase.GetAssetPath(d),guid=AssetDatabase.AssetPathToGUID(path);
            Check(!string.IsNullOrEmpty(guid),"TerrainData asset identity unavailable.");
            return new TileSnapshot{name=t.name,scenePath=t.gameObject.scene.path,
                objectId=GlobalObjectId.GetGlobalObjectIdSlow(t).ToString(),
                dataPath=path,dataGuid=guid,footprint=new Footprint(p.x,p.z,size.x,size.z),baseY=p.y,
                heightRange=size.y,resolution=d.heightmapResolution,groupId=t.groupingID,
                autoConnect=t.allowAutoConnect,drawHeightmap=t.drawHeightmap,borderHoleCells=ReadBorderHoles(d,side)};
        }

        public static TerrainBorderReport Inspect(Terrain a,Terrain b,Facing side,double horizontalTolerance,double verticalTolerance)
        {
            TerrainBorderMath.ValidateTolerance(horizontalTolerance);TerrainBorderMath.ValidateTolerance(verticalTolerance);
            Check(a!=b,"Choose two distinct Terrain objects.");Eligible(a);Eligible(b);
            var reverse=TerrainBorderMath.Opposite(side);
            var ta=Tile(a,side);var tb=Tile(b,reverse);
            var g=TerrainBorderMath.Geometry(ta.footprint,tb.footprint,side,horizontalTolerance);
            var r=new TerrainBorderReport{capturedUtc=DateTime.UtcNow.ToString("o"),editorVersion=Application.unityVersion,
                direction=side.ToString(),horizontalTolerance=horizontalTolerance,verticalTolerance=verticalTolerance,
                a=ta,b=tb,geometry=g,reciprocalA=Neighbor(a,side)==b,reciprocalB=Neighbor(b,reverse)==a,
                sharedTerrainData=a.terrainData==b.terrainData,mixedResolution=ta.resolution!=tb.resolution,
                groupIdsMatch=ta.groupId==tb.groupId};
            if(g.correctSide&&g.hasCommonSpan)
                r.heights=TerrainBorderMath.Compare(g.startA,g.endA,ReadEdge(a,side),g.startB,g.endB,ReadEdge(b,reverse),verticalTolerance);
            return r;
        }
    }
}
#endif
