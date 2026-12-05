using System.Collections.Generic;
using Cryptforge.Art;
using UnityEngine;

namespace Cryptforge.UI
{
    public sealed partial class FoundryRegionView
    {
        // The concept divides the laid court with one worn bronze network: an
        // octagon setting around the seal, spokes to the rim and paired lane lines
        // beside both processional ways. Each line is the seal's construction - a
        // stone channel with a thin metal course - and is clipped to open walking
        // floor, so it never runs into the pit, under equipment or past the kerb.
        internal const float CourtInlayRadius=7f;
        private const float CourtInlayStep=.25f,CourtInlayClearance=.55f;
        // Spokes along the processional ways are replaced by their lane lines.
        private static readonly int[] CourtInlaySpokes={0,1,2,3,4,6,7};
        // A lane line's centre: just outside the processional stone's edge, its band covering that edge.
        private const float CourtLaneOffset=CourtPathHalfWidth+.16f;
        // The deck station (s = u+v) where the bridge's lane lines end, short of the bridge's start.
        private const float CourtBridgeLaneEnd=FoundryMap.BridgeStart+2;

        private void BuildCourtInlayNetwork(ArenaView arena)
        {
            var inlay=new Builder();
            BuildCourtInlayGeometry(inlay);
            Create("Court bronze inlay network",inlay,arena.PlatformMaterials.Coping,FloorDecal);
        }

        private static void BuildCourtInlayGeometry(Builder inlay)
        {
            var octagon=new Vector2[8];
            for(int k=0;k<8;k++)octagon[k]=CourtSealCentre+new Vector2(Mathf.Cos(k*Mathf.PI/4),Mathf.Sin(k*Mathf.PI/4))*CourtInlayRadius;
            int seed=0;
            for(int k=0;k<8;k++)CourtInlayRun(inlay,octagon[k],octagon[(k+1)%8],false,ref seed);
            foreach(int k in CourtInlaySpokes)
            {
                Vector2 direction=(octagon[k]-CourtSealCentre).normalized;
                CourtInlayRun(inlay,octagon[k],octagon[k]+direction*40,true,ref seed);
            }
            foreach(Vector2 end in CourtProcessionalEnds)
            {
                Vector2 direction=(end-CourtSealCentre).normalized,side=new Vector2(-direction.y,direction.x);
                foreach(float sign in new[]{-1f,1f})
                {
                    Vector2 offset=side*sign*CourtLaneOffset;
                    // Each lane line starts under the seal's outer ring and crosses the octagon setting, so the
                    // processional stone is edged in brass from the medallion outward instead of showing a bare
                    // cut through the court's flags inside the octagon.
                    float t=Mathf.Sqrt(CourtOuterRingRadius*CourtOuterRingRadius-CourtLaneOffset*CourtLaneOffset);
                    CourtInlayRun(inlay,CourtSealCentre+direction*t+offset,end+offset,false,ref seed);
                    // The way to the bridge carries its lane lines straight down the deck, on the deck's own axis
                    // at the lane's lateral station, where two thinner offset bridge lines used to restart.
                    if(end!=CourtProcessionalEnds[0])continue;
                    Vector2 lane=end+offset;
                    Vector2 deck=DeckDesign(CourtBridgeLaneEnd,lane.x-lane.y);
                    CourtInlayRun(inlay,lane,deck,false,ref seed);
                }
            }
            CourtOuterRing(inlay);
            WeatherHeraldry(inlay);
        }

        // Emits the open stretches of a..b. A spoke (firstOnly) is one stretch from
        // its octagon vertex to the first rim, pit or equipment boundary.
        private static void CourtInlayRun(Builder inlay,Vector2 a,Vector2 b,bool firstOnly,ref int seed)
        {
            int steps=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)/CourtInlayStep));
            int start=-1;
            for(int i=0;i<=steps+1;i++)
            {
                bool open=i<=steps&&CourtInlayOpen(Vector2.Lerp(a,b,i/(float)steps));
                if(open)
                {
                    if(start<0)
                    {
                        if(firstOnly&&i>0)return;
                        start=i;
                    }
                    continue;
                }
                if(start<0)continue;
                if(i-1-start>=2)
                    CourtInlayLine(inlay,Vector2.Lerp(a,b,start/(float)steps),Vector2.Lerp(a,b,(i-1)/(float)steps),seed++);
                if(firstOnly)return;
                start=-1;
            }
        }

        // As in the concept: a dressed stone band edged by two bright metal courses, which reads at map scale where a
        // single thin line dissolved into the flagstone joints.
        internal const float CourtInlayBand=.30f,CourtInlayCourse=.06f;
        // A property, not a static field: partial-class field initialisers across files have no defined order.
        private static Color CourtInlayBrass=>CeremonialBrass*1.18f;
        private static void CourtInlayLine(Builder inlay,Vector2 p,Vector2 q,int seed)
        {
            var channel=new Color(1.02f,.99f,1.02f);
            Strip(inlay,p.x,p.y,q.x,q.y,CourtInlayBand,channel,CopingTrim.Stone,seed);
            Vector2 side=new Vector2(p.y-q.y,q.x-p.x).normalized*(CourtInlayBand*.5f-CourtInlayCourse*.5f);
            foreach(float sign in new[]{-1f,1f})
            {
                Vector2 a=p+side*sign,b=q+side*sign;
                Strip(inlay,a.x,a.y,b.x,b.y,CourtInlayCourse,CourtInlayBrass,CopingTrim.Brass,seed);
            }
        }

        // A second ring just outside the seal's stone setting, so the seal reads as the concept's double-ringed medallion.
        internal const float CourtOuterRingRadius=5.3f;
        private static void CourtOuterRing(Builder inlay)
        {
            const int segments=48;
            for(int i=0;i<segments;i++)
            {
                Vector2 a=CourtSealPoint(i*Mathf.PI*2/segments,CourtOuterRingRadius);
                Vector2 b=CourtSealPoint((i+1)*Mathf.PI*2/segments,CourtOuterRingRadius);
                CourtInlayLine(inlay,a,b,100+i);
            }
        }

        private static bool CourtInlayOpen(Vector2 design)
        {
            if(Vector2.Distance(design,CourtSealCentre)<CourtStoneRadius+.1f)return false;
            FoundryMap.ToFloor(design.x,design.y,out float x,out float y);
            // The court's paving as built, whatever docs/62 section 13's probe channel says while its phase runs.
            if(!FoundryMap.Contains(x,y,CourtInlayClearance,false))return false;
            foreach(Vector2 boiler in BoilerCentres)
                if(Vector2.Distance(design,boiler)<BoilerPlinth+CourtInlayClearance)return false;
            foreach(var lamp in ForgeLamps())
                if(DistanceFromFloorBox(design.x,design.y,lamp.Box.x,lamp.Box.y,lamp.Box.z,lamp.Box.w)<CourtInlayClearance)return false;
            return true;
        }
    }
}
