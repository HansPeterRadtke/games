#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.AI;
namespace HPR.NavMeshRouteCompare
{
    public enum RouteState { Complete, Partial, Invalid, StartUnavailable, TargetUnavailable, InvalidInput, Error, Limit }
    public sealed class RouteResult
    {
        public RouteState state;
        public string detail="";
        public Vector3 requestedStart,requestedTarget,start,target;
        public bool startFound,targetFound;
        public Vector3[] corners=Array.Empty<Vector3>();
        public double length;
        public float StartSnap=>Vector3.Distance(requestedStart,start);
        public float TargetSnap=>Vector3.Distance(requestedTarget,target);
        public bool HasPath=>state==RouteState.Complete||state==RouteState.Partial;
    }
    public static class RouteQuery
    {
        public const int MaxCorners=4096;
        public static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        static bool Position(Vector3 p)=>Finite(p.x)&&Finite(p.y)&&Finite(p.z)&&Mathf.Abs(p.x)<=1000000&&Mathf.Abs(p.y)<=1000000&&Mathf.Abs(p.z)<=1000000;
        public static bool RegisteredType(int type)
        {
            for(int i=0;i<NavMesh.GetSettingsCount();i++)
                if(NavMesh.GetSettingsByIndex(i).agentTypeID==type)return true;
            return false;
        }
        public static float[] ReadGlobalCosts()
        {
            var costs=new float[32];
            for(int i=0;i<costs.Length;i++)costs[i]=NavMesh.GetAreaCost(i);
            return costs;
        }
        public static float[] ChangeCost(float[] source,int area,float value)
        {
            if(source==null||source.Length!=32||area<0||area>31||!Finite(value)||value<1||value>10000)
                throw new ArgumentException("Expected 32 valid costs, area 0–31, multiplier 1–10000.");
            var copy=(float[])source.Clone();copy[area]=value;return copy;
        }
        public static int ChangeMask(int mask,int area,bool allow)
        {
            if(area<0||area>31)throw new ArgumentOutOfRangeException(nameof(area));
            int bit=unchecked((int)(1u<<area));return allow?mask|bit:mask&~bit;
        }
        public static RouteResult Measure(Vector3 from,Vector3 to,int type,int mask,float[] costs,float radius)
        {
            var r=new RouteResult{requestedStart=from,requestedTarget=to,state=RouteState.InvalidInput};
            try
            {
                if(!Position(from)||!Position(to)||!Finite(radius)||radius<0.01f||radius>10f||
                    !RegisteredType(type)||mask==0||costs==null||costs.Length!=32)
                {r.detail="Choose a registered agent type, nonempty area mask, finite endpoints, and a radius from 0.01 to 10.";return r;}
                for(int i=0;i<32;i++)
                    if(!Finite(costs[i])||costs[i]<1||costs[i]>10000)
                    {r.detail="Area costs must be finite values from 1 to 10000.";return r;}
                // New independent filter per call: no shared mutable costs and no
                // SetAreaCost on NavMesh or NavMeshAgent.
                var filter=new NavMeshQueryFilter{agentTypeID=type,areaMask=mask};
                for(int i=0;i<32;i++)filter.SetAreaCost(i,costs[i]);
                NavMeshHit hit;
                r.startFound=NavMesh.SamplePosition(from,out hit,radius,filter);
                if(r.startFound)r.start=hit.position;
                r.targetFound=NavMesh.SamplePosition(to,out hit,radius,filter);
                if(r.targetFound)r.target=hit.position;
                if(r.startFound&&!Position(r.start)||r.targetFound&&!Position(r.target))
                {r.state=RouteState.Error;r.detail="The engine returned an invalid sampled position.";return r;}
                if(!r.startFound){r.state=RouteState.StartUnavailable;r.detail="No allowed mesh found near the start for this type and radius.";return r;}
                if(!r.targetFound){r.state=RouteState.TargetUnavailable;r.detail="No allowed mesh found near the destination for this type and radius.";return r;}
                var path=new NavMeshPath();
                bool found=NavMesh.CalculatePath(r.start,r.target,filter,path);
                if(!found||path.status==NavMeshPathStatus.PathInvalid)
                {r.state=RouteState.Invalid;r.detail="No usable route returned by the typed query.";return r;}
                if(path.status!=NavMeshPathStatus.PathComplete&&path.status!=NavMeshPathStatus.PathPartial)
                {r.state=RouteState.Error;r.detail="Unknown engine path status.";return r;}
                var corners=path.corners;
                if(corners==null||corners.Length>MaxCorners)
                {r.state=RouteState.Limit;r.detail="Returned route exceeds the bounded display limit.";return r;}
                if(corners.Length==0){r.state=RouteState.Error;r.detail="The engine returned a route without corners.";return r;}
                foreach(var c in corners)if(!Position(c)){r.state=RouteState.Error;r.detail="Nonfinite or out-of-range route corner.";return r;}
                double length=0;
                for(int i=1;i<corners.Length;i++)length+=Vector3.Distance(corners[i-1],corners[i]);
                r.corners=corners;r.length=length;
                r.state=path.status==NavMeshPathStatus.PathComplete?RouteState.Complete:RouteState.Partial;
                r.detail=r.state==RouteState.Complete?"Complete route to the sampled destination.":"Partial route only; destination is not reached.";
                return r;
            }
            catch(Exception){r.state=RouteState.Error;r.detail="The native navigation query failed. No reachable result is claimed.";r.corners=Array.Empty<Vector3>();return r;}
        }
        public static bool SameEndpoints(RouteResult a,RouteResult b)
        {
            return a!=null&&b!=null&&a.startFound&&a.targetFound&&b.startFound&&b.targetFound
                &&(a.start-b.start).sqrMagnitude<0.000001f&&(a.target-b.target).sqrMagnitude<0.000001f;
        }
    }
}
#endif
