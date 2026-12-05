using System;

namespace Cryptforge.Art
{
    // Tiny visibility graph around the side loop and passage. No per-frame allocations. The court's pursuit
    // (IFloorMap.NewPursuit on FoundryMap.Court, docs/65 section 3.7): its goal is the hero for a pack, an objective
    // for a pilot. Two graphs: the court's, and the court's with docs/62 section 13's lava channel and the four turning
    // points round its ends (FoundryMap.OutworksChannelOpen), built the first time a pursuer asks while the channel is
    // open. Each query reads the one the scene stands on now; the court's is built exactly as it always was, so the
    // simulation, which never opens the channel, pursues as before.
    public sealed class FoundryPursuit : IPursuit
    {
        private static readonly float[,] Points=
        {
            {(FoundryMap.BridgeStart+4)*.5f,(FoundryMap.BridgeStart+4)*.5f},{-23,-23},{-14,-14},{0,0},{-18,0},{-2,0},{-20,6},
            // Keep the widened loading court connected to both sides of the pit.
            {FoundryMap.West+4,0},{FoundryMap.West+4,12},{FoundryMap.West+4,16},
            {-18,16},{-2,16},{-10,16},{8,6},{16,6},{FoundryMap.GateLandingCentre,6}
        };
        // The channel's turning points stand this far beyond its lava on the floor, as an island's corners do beyond its
        // footprint: past the graph's .65 clearance.
        private const float ChannelRelief=.70f;
        private const int ChannelCorners=4;

        private sealed class Graph
        {
            public readonly bool Channel;
            public readonly int Count;
            public readonly float[] X,Y;
            public readonly float[,] Distance;

            public Graph(bool channel)
            {
                Channel=channel;
                int authored=Points.GetLength(0);
                int court=authored+FoundryMap.WorkIslandCount*4;
                Count=court+(channel?ChannelCorners:0);
                X=new float[Count];Y=new float[Count];Distance=new float[Count,Count];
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
                // The channel's ends, on the floor's own axes, which the channel's faces run along.
                for(int corner=0;channel&&corner<ChannelCorners;corner++)
                {
                    bool east=(corner&1)!=0,north=(corner&2)!=0;
                    X[court+corner]=FoundryMap.ChannelX+(east?1f:-1f)*(FoundryMap.ChannelWidth*.5f+ChannelRelief);
                    Y[court+corner]=north?FoundryMap.ChannelNorth+ChannelRelief:FoundryMap.ChannelSouth-ChannelRelief;
                }
                for(int i=0;i<Count;i++)for(int j=0;j<Count;j++)Distance[i,j]=FoundryMap.Segment(X[i],Y[i],X[j],Y[j],.65f,channel)?Length(X[i]-X[j],Y[i]-Y[j]):float.PositiveInfinity;
                for(int k=0;k<Count;k++)for(int i=0;i<Count;i++)for(int j=0;j<Count;j++)Distance[i,j]=Math.Min(Distance[i,j],Distance[i,k]+Distance[k,j]);
            }
        }

        private static readonly Graph Court=new Graph(false);
        private static readonly Lazy<Graph> CourtWithChannel=new Lazy<Graph>(()=>new Graph(true));
        private readonly float[] _cost=new float[Court.Count+ChannelCorners];
        private float _heroX=float.PositiveInfinity,_heroY;
        // The graph the costs were last read on.
        private Graph _costGraph;
        public void Target(float x,float y,float heroX,float heroY,ref float targetX,ref float targetY)
        {
            Graph graph=FoundryMap.OutworksChannelOpen?CourtWithChannel.Value:Court;
            bool channel=graph.Channel;
            int count=graph.Count;
            float[] px=graph.X,py=graph.Y;
            if(FoundryMap.Segment(x,y,targetX,targetY,.6f,channel))return;
            if(!ReferenceEquals(graph,_costGraph)||Math.Abs(heroX-_heroX)+Math.Abs(heroY-_heroY)>.25f)
            {
                _costGraph=graph;
                _heroX=heroX;_heroY=heroY;
                for(int i=0;i<count;i++)_cost[i]=float.PositiveInfinity;
                for(int j=0;j<count;j++)if(FoundryMap.Segment(px[j],py[j],heroX,heroY,.6f,channel))
                {
                    float last=Length(px[j]-heroX,py[j]-heroY);
                    for(int i=0;i<count;i++)_cost[i]=Math.Min(_cost[i],graph.Distance[i,j]+last);
                }
            }
            float best=float.PositiveInfinity;int chosen=-1;
            for(int i=0;i<count;i++)
            {
                float distance=Length(x-px[i],y-py[i]);
                if(distance<.12f||distance+_cost[i]>=best||!FoundryMap.Segment(x,y,px[i],py[i],.6f,channel))continue;
                best=distance+_cost[i];chosen=i;
            }
            if(chosen>=0){targetX=px[chosen];targetY=py[chosen];}else{targetX=x;targetY=y;}
        }
        private static float Length(float x,float y)=>(float)Math.Sqrt(x*x+y*y);
    }
}
