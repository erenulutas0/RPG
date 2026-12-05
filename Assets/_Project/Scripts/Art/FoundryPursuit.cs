using System;

namespace Cryptforge.Art
{
    // Tiny visibility graph around the side loop and passage. No per-frame allocations. The court's pursuit
    // (IFloorMap.NewPursuit on FoundryMap.Court, docs/65 section 3.7): its goal is the hero for a pack, an objective
    // for a pilot.
    public sealed class FoundryPursuit : IPursuit
    {
        private static readonly float[,] Points=
        {
            {(FoundryMap.BridgeStart+4)*.5f,(FoundryMap.BridgeStart+4)*.5f},{-23,-23},{-14,-14},{0,0},{-18,0},{-2,0},{-20,6},
            // Keep the widened loading court connected to both sides of the pit.
            {FoundryMap.West+4,0},{FoundryMap.West+4,12},{FoundryMap.West+4,16},
            {-18,16},{-2,16},{-10,16},{8,6},{16,6},{FoundryMap.GateLandingCentre,6}
        };
        private static readonly int Count=Points.GetLength(0)+FoundryMap.WorkIslandCount*4;
        private static readonly float[] X=new float[Count],Y=new float[Count];
        private static readonly float[,] Distance=new float[Count,Count];
        private readonly float[] _cost=new float[Count];
        private float _heroX=float.PositiveInfinity,_heroY;
        static FoundryPursuit()
        {
            int authored=Points.GetLength(0);
            for(int i=0;i<authored;i++)FoundryMap.ToFloor(Points[i,0],Points[i,1],out X[i],out Y[i]);
            // Relief beyond the graph's .65 clearance avoids numerical tangencies
            // and derives every new turning point from the same blocked footprint.
            for(int island=0;island<FoundryMap.WorkIslandCount;island++)
                for(int corner=0;corner<4;corner++)
                {
                    bool east=(corner&1)!=0,north=(corner&2)!=0;
                    float u=FoundryMap.WorkIslandBound(island,east?2:0)+(east?.70f:-.70f);
                    float v=FoundryMap.WorkIslandBound(island,north?3:1)+(north?.70f:-.70f);
                    int index=authored+island*4+corner;
                    FoundryMap.ToFloor(u,v,out X[index],out Y[index]);
                }
            for(int i=0;i<Count;i++)for(int j=0;j<Count;j++)Distance[i,j]=FoundryMap.Segment(X[i],Y[i],X[j],Y[j],.65f)?Length(X[i]-X[j],Y[i]-Y[j]):float.PositiveInfinity;
            for(int k=0;k<Count;k++)for(int i=0;i<Count;i++)for(int j=0;j<Count;j++)Distance[i,j]=Math.Min(Distance[i,j],Distance[i,k]+Distance[k,j]);
        }
        public void Target(float x,float y,float heroX,float heroY,ref float targetX,ref float targetY)
        {
            if(FoundryMap.Segment(x,y,targetX,targetY,.6f))return;
            if(Math.Abs(heroX-_heroX)+Math.Abs(heroY-_heroY)>.25f)
            {
                _heroX=heroX;_heroY=heroY;
                for(int i=0;i<Count;i++)_cost[i]=float.PositiveInfinity;
                for(int j=0;j<Count;j++)if(FoundryMap.Segment(X[j],Y[j],heroX,heroY,.6f))
                {
                    float last=Length(X[j]-heroX,Y[j]-heroY);
                    for(int i=0;i<Count;i++)_cost[i]=Math.Min(_cost[i],Distance[i,j]+last);
                }
            }
            float best=float.PositiveInfinity;int chosen=-1;
            for(int i=0;i<Count;i++)
            {
                float distance=Length(x-X[i],y-Y[i]);
                if(distance<.12f||distance+_cost[i]>=best||!FoundryMap.Segment(x,y,X[i],Y[i],.6f))continue;
                best=distance+_cost[i];chosen=i;
            }
            if(chosen>=0){targetX=X[chosen];targetY=Y[chosen];}else{targetX=x;targetY=y;}
        }
        private static float Length(float x,float y)=>(float)Math.Sqrt(x*x+y*y);
    }
}
