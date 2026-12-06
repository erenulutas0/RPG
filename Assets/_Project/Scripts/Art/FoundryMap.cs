using System;
using Cryptforge.Combat;

namespace Cryptforge.Art
{
    // One immutable layout shared by rendering, movement, spawn placement and pursuit.
    public sealed class FoundryMap : IFloorMap, IFloorSites
    {
        // The court as a floor's map (IFloorMap, docs/65 section 3.7) and as a floor's sites (IFloorSites, docs/66 M0): one
        // instance whose every answer is a static's below. It keeps no state, so the scene and every simulated run share
        // it. The court's features (the halls' districts, the gate, the altars, the pit) stay statics; the rules that place
        // a room or a fixture ask them through IFloorSites, so a floor on another map plays the same rooms at its own.
        public static readonly FoundryMap Court = new FoundryMap();
        private FoundryMap() { }
        public const float Axis = .70710678f;
        // Reference-led court: four units of west-yard span are reassigned to the
        // entrance forecourt; pit, gate and bridge endpoints keep their anchors.
        // A narrower gate causeway ends in a full-width landing. These same bounds
        // own the floor mesh, hero clearance, spawning and the pursuit visibility graph.
        public const int West=-32,South=-18,North=18,East=14;
        // Shorter causeway; rigid landing and gate architecture translate together.
        // The court, furnace opening and arrival bridge retain their world anchors.
        public const int GateOffset=-4,GateLandingStart=28+GateOffset,GateLandingEnd=32+GateOffset;
        public const float GateLandingCentre=(GateLandingStart+GateLandingEnd)*.5f;
        // Presentation only: the gate landing's floor rises RampRise screen units between design u RampStart and
        // RampEnd. Combat, navigation and the simulation never read it; FoundrySurface's lift and IFloorMap.Height are
        // this one body.
        public const float RampStart=GateLandingStart+1f,RampEnd=GateLandingEnd-1f,RampRise=1.25f;
        public static float RampHeight(float u)
        {
            float along=(u-RampStart)/(RampEnd-RampStart);
            return (along<0f?0f:along>1f?1f:along)*RampRise;
        }
        public static float Height(float x,float y)
        {
            ToDesign(x,y,out float u,out _);
            return RampHeight(u);
        }
        // Original west service assemblies were authored against the -24 court edge.
        public const int WestAssemblyOffset=West+24;
        // Interior production equipment moves half the west extension, keeping
        // working space on both sides between the moving rim and the fixed pit.
        public const float WorkyardShift=(West+30)*.5f;
        public const int PitWest=-16,PitSouth=2,PitEast=-4,PitNorth=14;
        public const int CornerCut=6;
        public const int NorthCornerCut=4,CornerCount=4;
        // Raised work islands occupy existing paving. Rendering and navigation
        // share their exact footprint; they do not cut holes in the floor union.
        private static readonly float[,] WorkIslands=
        {
            {-26f+WorkyardShift,-4f,-22f+WorkyardShift,-1.8f},
            {-21.8f+WorkyardShift,11.8f,-18.6f+WorkyardShift,14.0f},
            // Three standing yard braziers (2026-10-21) light the dark workyard as the concept's fire baskets do. Their
            // .9-square footprints are solid like the equipment's, in the yard's open quadrants clear of the freight
            // lanes, the turntable and the trolley, leaving actor passages of at least 1.9 units on every side, and out of
            // the screen columns of the rail lanterns so no basket reads as a lantern's crown.
            {-29.05f,11.95f,-28.15f,12.85f},{-28.85f,1.05f,-27.95f,1.95f},{-20.95f,2.05f,-20.05f,2.95f}
        };
        // Islands from this index on are yard braziers rather than equipment.
        public const int YardBrazierFirst=2;
        public static int WorkIslandCount=>WorkIslands.GetLength(0);
        public static float WorkIslandBound(int island,int coordinate)=>WorkIslands[island,coordinate];
        // Four diagonal edges share one boundary with render clipping and pursuit.
        public static bool CourtPlane(float u,float v) => u+v>=West+South+CornerCut && u-v<=East-South-CornerCut &&
            u+v<=East+North-NorthCornerCut && u-v>=West-North+NorthCornerCut;
        public static bool UncutCell(int u,int v) => Inside(u+.5f,v+.5f,false);
        private static readonly int[,] Rooms =
        {
            {West,South,PitWest,North},{PitEast,South,East,North},
            {PitWest,South,PitEast,PitSouth},{PitWest,PitNorth,PitEast,North},
            {East,0,GateLandingStart,10},{GateLandingStart,-2,GateLandingEnd,12}
        };
        public const int BridgeStart=-66,BridgeEnd=-22,BridgeHalfWidth=5;
        public const int BridgeWestSeam=2*South-BridgeHalfWidth,BridgeEastSeam=2*South+BridgeHalfWidth;
        public static bool Bridge(float u,float v) => u-v>=-BridgeHalfWidth&&u-v<=BridgeHalfWidth&&u+v>=BridgeStart&&u+v<=BridgeEnd;
        public static int RectangleCount => Rooms.GetLength(0);
        public static int Bound(int rectangle,int coordinate) => Rooms[rectangle,coordinate];
        public static void ToFloor(float u,float v,out float x,out float y) { x=(u-v)*Axis;y=(u+v)*Axis; }
        public static void ToDesign(float x,float y,out float u,out float v) { u=(x+y)*Axis;v=(y-x)*Axis; }
        public static bool Cell(int u,int v) => Inside(u+.5f,v+.5f);
        private static bool Inside(float u,float v,bool clipped=true)
        {
            for(int i=0;i<RectangleCount;i++)if(u>=Rooms[i,0]&&u<=Rooms[i,2]&&v>=Rooms[i,1]&&v<=Rooms[i,3]&&
                (!clipped||i>=4||CourtPlane(u,v)))return true;
            return Bridge(u,v);
        }
        // docs/62 section 13, the double-tap jump probe (2026-12-05): a narrow lava channel cut through the east court's
        // paving, the greybox the jump crosses. It exists only while an Outworks phase runs in the scene: EncounterController
        // opens it as the phase begins and shuts it as the phase ends or the scene goes, so the halls, the Descent
        // simulation and a release build (which never plays the phase) never meet it. It runs straight up the screen - floor
        // x fixed, floor y along it - so it is crossed by a sideways jump, the one the tall view does not foreshorten, and the
        // way across it on the screen is the way across it on the floor. While it is open it is a wall as the pit is: Contains
        // and Segment refuse it with the actor's clearance measured across it on the floor, Move slides along its faces, the
        // pursuit walks round its ends (FoundryPursuit), and no horde spot, pack entry or landing stands in it.
        //   Its lava is ChannelWidth across; a hero walked into its lip stops HeroMotion.EdgeMargin off it on either side, so
        // the jump across it is 0.8 + 2 x 0.6 = 2.0 of JumpRule.Range's 2.4: straight across, a take-off up to 0.4 short of
        // the lip still lands, and from the lip a jump up to 33 degrees off square. Walking round it from its middle is about
        // 14 units, four seconds at the foundry's 3.5 a second, against the jump's 0.55.
        public const float ChannelX=3.5f,ChannelWidth=.8f,ChannelSouth=-6f,ChannelNorth=5f;
        public static bool OutworksChannelOpen{get;internal set;}
        public static bool Contains(float x,float y,float margin)
        {
            ToDesign(x,y,out float u,out float v);
            return SurfaceContains(x,y,margin)&&!WorkIslandIntersection(u,v,u,v,margin)&&(!OutworksChannelOpen||!ChannelIntersection(x,y,x,y,margin));
        }
        // As Contains, with the channel open or shut whatever the scene's phase says (the jump's landing and the tests).
        public static bool Contains(float x,float y,float margin,bool channel)
        {
            ToDesign(x,y,out float u,out float v);
            return SurfaceContains(x,y,margin)&&!WorkIslandIntersection(u,v,u,v,margin)&&(!channel||!ChannelIntersection(x,y,x,y,margin));
        }
        // For paving, inlays and exterior mass placement: occupied paving remains
        // a physical surface even though actors cannot walk through its equipment.
        public static bool SurfaceContains(float x,float y,float margin)
        {
            ToDesign(x,y,out float u,out float v);
            // Conservative square clearance in the orthonormal design plane. All void strips exceed twice the margin.
            return Inside(u,v)&&Inside(u-margin,v-margin)&&Inside(u+margin,v-margin)&&Inside(u-margin,v+margin)&&Inside(u+margin,v+margin);
        }
        public static bool Segment(float x,float y,float tx,float ty,float margin)
        {
            ToDesign(x,y,out float u,out float v);ToDesign(tx,ty,out float tu,out float tv);
            return !WorkIslandIntersection(u,v,tu,tv,margin)&&
                Line(u-margin,v-margin,tu-margin,tv-margin)&&Line(u+margin,v-margin,tu+margin,tv-margin)&&
                Line(u-margin,v+margin,tu-margin,tv+margin)&&Line(u+margin,v+margin,tu+margin,tv+margin)&&
                (!OutworksChannelOpen||!ChannelIntersection(x,y,tx,ty,margin));
        }
        // As Segment, with the channel open or shut whatever the scene's phase says (the pursuit's graphs, the jump, tests).
        public static bool Segment(float x,float y,float tx,float ty,float margin,bool channel)
        {
            ToDesign(x,y,out float u,out float v);ToDesign(tx,ty,out float tu,out float tv);
            return !WorkIslandIntersection(u,v,tu,tv,margin)&&
                Line(u-margin,v-margin,tu-margin,tv-margin)&&Line(u+margin,v-margin,tu+margin,tv-margin)&&
                Line(u-margin,v+margin,tu-margin,tv+margin)&&Line(u+margin,v+margin,tu+margin,tv+margin)&&
                (!channel||!ChannelIntersection(x,y,tx,ty,margin));
        }
        // Whether a floor square of half-size margin swept from (x, y) to (tx, ty) meets the channel's lava, on the floor's
        // own axes (the channel's), its boundary contact blocked as an island's is.
        private static bool ChannelIntersection(float x,float y,float tx,float ty,float margin)
        {
            float clearance=margin+1e-4f;
            float enter=0,exit=1;
            return Slab(x,tx-x,ChannelX-ChannelWidth*.5f-clearance,ChannelX+ChannelWidth*.5f+clearance,ref enter,ref exit)&&
                Slab(y,ty-y,ChannelSouth-clearance,ChannelNorth+clearance,ref enter,ref exit);
        }
        // Exact swept square clearance: endpoint/corner sampling alone can miss
        // a narrow crossing or a tangent. Boundary contact is conservatively blocked.
        private static bool WorkIslandIntersection(float u,float v,float tu,float tv,float margin)
        {
            // Keep nominal boundary contact conservative after the orthonormal
            // float round trip on Mono, .NET and IL2CPP (as for entry rim relief).
            float clearance=margin+1e-4f;
            for(int i=0;i<WorkIslandCount;i++)
            {
                float enter=0,exit=1;
                if(Slab(u,tu-u,WorkIslands[i,0]-clearance,WorkIslands[i,2]+clearance,ref enter,ref exit)&&
                    Slab(v,tv-v,WorkIslands[i,1]-clearance,WorkIslands[i,3]+clearance,ref enter,ref exit))return true;
            }
            return false;
        }
        // Exact interval union: sampling could miss a tiny corner cut and leave a pursuer stuck there.
        private static bool Line(float u,float v,float tu,float tv)
        {
            float covered=0;
            for(int pass=0;pass<=RectangleCount;pass++)
            {
                float furthest=covered;
                for(int r=0;r<=RectangleCount;r++)
                {
                    float enter=0,exit=1;
                    bool intersects=r==RectangleCount
                        ? Slab(u-v,(tu-tv)-(u-v),-BridgeHalfWidth,BridgeHalfWidth,ref enter,ref exit)&&Slab(u+v,(tu+tv)-(u+v),BridgeStart,BridgeEnd,ref enter,ref exit)
                        : Slab(u,tu-u,Rooms[r,0],Rooms[r,2],ref enter,ref exit)&&Slab(v,tv-v,Rooms[r,1],Rooms[r,3],ref enter,ref exit);
                    if(intersects&&r<4)intersects=Slab(u+v,(tu+tv)-(u+v),West+South+CornerCut,East+North-NorthCornerCut,ref enter,ref exit)&&
                        Slab(u-v,(tu-tv)-(u-v),West-North+NorthCornerCut,East-South-CornerCut,ref enter,ref exit);
                    if(!intersects)continue;
                    if(enter<=covered+1e-6f)furthest=Math.Max(furthest,exit);
                }
                if(furthest>=1)return true;
                if(furthest<=covered)return false;
                covered=furthest;
            }
            return false;
        }
        private static bool Slab(float origin,float direction,float low,float high,ref float enter,ref float exit)
        {
            if(Math.Abs(direction)<1e-8f)return origin>=low&&origin<=high;
            float a=(low-origin)/direction,b=(high-origin)/direction;
            enter=Math.Max(enter,Math.Min(a,b));exit=Math.Min(exit,Math.Max(a,b));return enter<=exit;
        }
        public static bool Move(ref float x,ref float y,float dx,float dy,float margin)
        {
            if(OutworksChannelOpen)return MoveBesideChannel(ref x,ref y,dx,dy,margin);
            float startX=x,startY=y;
            int steps=Math.Max(1,(int)Math.Ceiling(Math.Max(Math.Abs(dx),Math.Abs(dy))/.15f));
            ToDesign(dx/steps,dy/steps,out float du,out float dv);
            for(int i=0;i<steps;i++)
            {
                float nx=x+dx/steps,ny=y+dy/steps;
                if(Segment(x,y,nx,ny,margin)){x=nx;y=ny;continue;}
                ToFloor(du,0,out float sx,out float sy);
                if(Segment(x,y,x+sx,y+sy,margin)){x+=sx;y+=sy;}
                ToFloor(0,dv,out sx,out sy);
                if(Segment(x,y,x+sx,y+sy,margin)){x+=sx;y+=sy;}
            }
            return x!=startX||y!=startY;
        }
        // Move while the Outworks channel is open: the same steps and slides, and a step the channel stops dead - its faces
        // run along the floor's axes, not the court's, so neither of the court's slides runs along them - slides along the
        // floor's axes instead, so a walk pressed into the channel's lip at a slant follows it rather than sticking.
        private static bool MoveBesideChannel(ref float x,ref float y,float dx,float dy,float margin)
        {
            float startX=x,startY=y;
            int steps=Math.Max(1,(int)Math.Ceiling(Math.Max(Math.Abs(dx),Math.Abs(dy))/.15f));
            ToDesign(dx/steps,dy/steps,out float du,out float dv);
            for(int i=0;i<steps;i++)
            {
                float nx=x+dx/steps,ny=y+dy/steps;
                if(Segment(x,y,nx,ny,margin,true)){x=nx;y=ny;continue;}
                float bx=x,by=y;
                ToFloor(du,0,out float sx,out float sy);
                if(Segment(x,y,x+sx,y+sy,margin,true)){x+=sx;y+=sy;}
                ToFloor(0,dv,out sx,out sy);
                if(Segment(x,y,x+sx,y+sy,margin,true)){x+=sx;y+=sy;}
                if(x!=bx||y!=by||!ChannelIntersection(bx,by,nx,ny,margin))continue;
                if(Segment(x,y,nx,y,margin,true))x=nx;
                if(Segment(x,y,x,ny,margin,true))y=ny;
            }
            return x!=startX||y!=startY;
        }
        // The foundry's halls (2026-10-23): after a floor's first, each combat room opens at a district of its own and
        // begins when the hero walks onto it - the workyard, the pit's south rim (where the pit's eruptions reach into the
        // pack: second, so floor 1's three later halls reach it), the court's east and north, then round again -
        // so the floor is crossed rather than fought on one spot. The first room is fought where the floor begins.
        // The round runs on across the climb (2026-10-25): a floor starts where the floor before it left off, by the
        // authored floors' later halls (EncounterController.LaterHalls), three a floor, so floor 1 walks workyard, pit rim,
        // east; floor 2 north, workyard, pit rim; floor 3 east, north, workyard - every floor its own route over the same
        // map, the north court among them. On the foundry floor 1's extra elite (V0.1, FloorDefinition.FoundryExtraElites)
        // takes the next district, the north court, on floor 1 alone: the floors above keep their routes.
        public const float RoomSiteRadius=1.6f;
        private static readonly float[,] RoomSites={{-25f,7f},{-10f,-1.5f},{8f,-8f},{4f,12f}};
        public static int RoomSiteCount=>RoomSites.GetLength(0);
        // The district of a floor's combat room by its order among the floor's combat rooms (1 the second; 0 has none),
        // after the halls the run's earlier floors opened (0 on the first floor).
        public static void RoomSite(int hallsBefore,int ordinal,out float x,out float y)
        {
            if(hallsBefore<0)throw new ArgumentOutOfRangeException(nameof(hallsBefore));
            if(ordinal<1)throw new ArgumentOutOfRangeException(nameof(ordinal));
            int i=(hallsBefore+ordinal-1)%RoomSites.GetLength(0);
            ToFloor(RoomSites[i,0],RoomSites[i,1],out x,out y);
        }
        // The floor's two altars (AltarRule), before the lantern shrines on the court's south and north rails, far enough in
        // that their sigils stay clear of the rail on screen.
        private static readonly float[,] AltarSites={{-7.5f,-15.2f},{1.5f,15.4f}};
        public static int AltarCount=>AltarSites.GetLength(0);
        public static void AltarSite(int altar,out float x,out float y)=>ToFloor(AltarSites[altar,0],AltarSites[altar,1],out x,out y);
        // The gate landing in front of the door (design u 24..28, v -2..12): the floor's boss walks out of the gate onto
        // it, and the opened gate is left from its centre line by standing still (ExitRule), as the finale's exit is.
        public const float GateExitU=26.6f,GateExitV=5f,GateBossU=27.1f,GateBossSpacing=1.3f;
        public static void GateExitSpot(out float x,out float y)=>ToFloor(GateExitU,GateExitV,out x,out y);
        // The boss first, on the door's axis; any escort alternates either side of it along the landing.
        public static void PlaceAtGate(int count,EntryPlacement[] output)
        {
            for(int slot=0;slot<count;slot++)
            {
                float v=GateExitV+((slot+1)/2)*(slot%2==1?-GateBossSpacing:GateBossSpacing);
                ToFloor(GateBossU,v,out float x,out float y);
                output[slot]=new EntryPlacement(EntrySide.Far,0,x,y);
            }
        }
        // Where the horde's enemies walk in (HordeDirector): rings HordeSpotNear..HordeSpotFar units out from the hero, so they
        // come in from the edge of the view rather than appear beside it; attempt picks the ring and the angle, the angle
        // turned by the spawn's ordinal so successive spawns come from all round. False where the spot is off the floor.
        public const float HordeSpotNear=7f,HordeSpotFar=12f;
        public const int HordeSpotAngles=16,HordeSpotAttempts=HordeSpotAngles*6;
        public static bool HordeSpot(int ordinal,int attempt,float hx,float hy,out float x,out float y)
        {
            if(attempt<0||attempt>=HordeSpotAttempts)throw new ArgumentOutOfRangeException(nameof(attempt));
            int ring=attempt/HordeSpotAngles,turn=attempt%HordeSpotAngles;
            float radius=HordeSpotNear+(HordeSpotFar-HordeSpotNear)*ring/5f;
            double angle=(turn*7+ordinal*5)%HordeSpotAngles*Math.PI*2/HordeSpotAngles;
            x=hx+(float)Math.Cos(angle)*radius;y=hy+(float)Math.Sin(angle)*radius;
            return Contains(x,y,HeroMotion.EdgeMargin+.02f);
        }
        public static void PlacePack(int ordinal,int count,float hx,float hy,float separation,EntryPlacement[] output)
        {
            for(int slot=0;slot<count;slot++)
            {
                bool found=false;
                for(float radius=3.5f;radius<=12&&!found;radius+=.75f)
                for(int k=0;k<64&&!found;k++)
                {
                    double angle=(k+(ordinal+slot)*17)*Math.PI/32;
                    float x=hx+(float)Math.Cos(angle)*radius,y=hy+(float)Math.Sin(angle)*radius;
                    if(!Contains(x,y,HeroMotion.EdgeMargin+.02f)||!Segment(hx,hy,x,y,HeroMotion.EdgeMargin))continue;
                    bool clear=true;
                    for(int j=0;j<slot;j++)if(ArenaFloor.FloorDistanceSquared(x,y,output[j].X,output[j].Y)<separation*separation){clear=false;break;}
                    if(!clear)continue;
                    output[slot]=new EntryPlacement(EntrySides.SideOf(ordinal,slot),0,x,y);found=true;
                }
                if(!found)throw new InvalidOperationException("Foundry entry has insufficient separated visible floor.");
            }
        }
        // IFloorMap (docs/65 section 3.7): the statics above, and the court's own answers for the rest - one level and
        // no wall a flight cannot cross (P0a's pads cross the pit and the islands), so a jump lands wherever the hero
        // may stand; an enemy stops anywhere on the floor, as PackMotion always let it; no leash.
        bool IFloorMap.Contains(float x,float y,float margin)=>Contains(x,y,margin);
        bool IFloorMap.Segment(float x,float y,float tx,float ty,float margin)=>Segment(x,y,tx,ty,margin);
        bool IFloorMap.Move(ref float x,ref float y,float dx,float dy,float margin)=>Move(ref x,ref y,dx,dy,margin);
        float IFloorMap.Height(float x,float y)=>Height(x,y);
        bool IFloorMap.CanLand(float fromX,float fromY,float toX,float toY)=>Contains(toX,toY,HeroMotion.EdgeMargin);
        bool IFloorMap.IsStoppingPoint(float x,float y,float heroX,float heroY,float margin)=>Contains(x,y,margin);
        IPursuit IFloorMap.NewPursuit()=>new FoundryPursuit();
        bool IFloorMap.Leashed(float x,float y,float heroX,float heroY)=>false;
        int IFloorMap.HordeSpotAttempts=>HordeSpotAttempts;
        bool IFloorMap.HordeSpot(int ordinal,int attempt,float heroX,float heroY,out float x,out float y)=>
            HordeSpot(ordinal,attempt,heroX,heroY,out x,out y);
        void IFloorMap.PlacePack(int ordinal,int count,float heroX,float heroY,float separation,EntryPlacement[] output)
            =>PlacePack(ordinal,count,heroX,heroY,separation,output);
        // IFloorSites (docs/66 M0): the statics above to the bit - a run starts at the court's origin; the four districts'
        // round (RoomSite); no place of the Forge's (it opens where the hero stands); the two altars; the gate's landing and
        // its walk-out (GateExitSpot, PlaceAtGate); the pit's eruption at the centre (PitEruptionRule's band).
        public const float EntryX=0f,EntryY=0f;
        void IFloorSites.Entry(out float x,out float y){x=EntryX;y=EntryY;}
        int IFloorSites.RoomSiteCount=>RoomSiteCount;
        float IFloorSites.RoomSiteRadius=>RoomSiteRadius;
        void IFloorSites.RoomSite(int hallsBefore,int ordinal,out float x,out float y)=>RoomSite(hallsBefore,ordinal,out x,out y);
        bool IFloorSites.ForgeSite(out float x,out float y){x=y=0f;return false;}
        int IFloorSites.AltarCount=>AltarCount;
        void IFloorSites.AltarSite(int altar,out float x,out float y)=>AltarSite(altar,out x,out y);
        void IFloorSites.GateExitSpot(out float x,out float y)=>GateExitSpot(out x,out y);
        void IFloorSites.PlaceAtGate(int count,EntryPlacement[] output)=>PlaceAtGate(count,output);
        FloorHazard IFloorSites.Hazard=>FloorHazard.PitEruption;
        // docs/66 M1: the court's chest stands on ChestRule's own ring, as it always has.
        bool IFloorSites.ChestSpot(int roomIndex,out float x,out float y){x=y=0f;return false;}
    }
}
