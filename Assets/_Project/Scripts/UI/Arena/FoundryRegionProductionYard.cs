using UnityEngine;

namespace Cryptforge.UI
{
    public sealed partial class FoundryRegionView
    {
        // An embedded freight-transfer bay ties the salvage edge to the north stock
        // station. All pieces are flush paving/inlays, never sleepers, a raised cart,
        // a collision obstacle or a new interaction. Ordinary movement crosses them.
        private void BuildProductionYard(ArenaView arena)
        {
            var bed=new Builder();
            const float shift=Cryptforge.Art.FoundryMap.WorkyardShift;
            Vector2 centre=new Vector2(-24+shift,7);
            var plate=new Color(.73f,.75f,.80f,.52f);
            var recess=new Color(.59f,.60f,.65f,.72f);
            var rail=new Color(.59f,.55f,.46f,.86f);

            // The working lane keeps a stone floor between its rails. Broad shoulders
            // at the loading edge distinguish this approach from the ceremonial brass.
            YardPanel(bed,new Vector2(Cryptforge.Art.FoundryMap.West+.35f,6.02f),new Vector2(-27.55f+shift,7.98f),plate);
            YardPanel(bed,new Vector2(-24.98f+shift,10.50f),new Vector2(-23.02f+shift,17.65f),
                new Color(.77f,.78f,.82f,.30f));

            const int segments=48;
            const float inner=3.22f,outer=3.7f;
            for(int i=0;i<segments;i++)
            {
                float a=i*Mathf.PI*2/segments,b=(i+1)*Mathf.PI*2/segments;
                // Radial iron bed is deliberately plain: no compass rays, magical
                // glyph, luminous perimeter or closed black disc under the actors.
                SealQuad(bed,centre+SealPolar(a,inner),centre+SealPolar(b,inner),
                    centre+SealPolar(b,outer),centre+SealPolar(a,outer),plate,SealStone);
                Vector2 p=centre+SealPolar(a,3.48f),q=centre+SealPolar(b,3.48f);
                YardRail(bed,p,q,recess,rail,i);
                if(i%6==0)
                {
                    p=centre+SealPolar(a,inner);q=centre+SealPolar(a,outer);
                    Strip(bed,p.x,p.y,q.x,q.y,.065f,recess,CopingTrim.Stone,i);
                }
            }

            // A long transfer table inset into the circular bed: six broad plates,
            // with a straight through-track that can be understood at portrait scale.
            for(int i=0;i<6;i++)
            {
                float u=-27.43f+shift+i*(6.86f/6);
                YardPanel(bed,new Vector2(u+.025f,6.08f),new Vector2(u+6.86f/6-.025f,7.92f),
                    new Color(.62f,.66f,.73f,.63f));
            }
            // Match the two rail gauges at their radial junctions. The north approach
            // ends in a flush service plate before the existing non-walkable shelf.
            foreach(float v in new[]{6.4f,7.6f})
                YardRail(bed,new Vector2(Cryptforge.Art.FoundryMap.West+.35f,v),new Vector2(-20.57f+shift,v),recess,rail,3);
            foreach(float u in new[]{-24.6f+shift,-23.4f+shift})
                YardRail(bed,new Vector2(u,10.43f),new Vector2(u,17.42f),recess,rail,7);
            YardPanel(bed,new Vector2(-24.98f+shift,17.42f),new Vector2(-23.02f+shift,17.68f),plate);
            // Flat pivot cover; its small rectangular outline is mechanical rather
            // than another decorated medallion competing with the central court seal.
            YardPanel(bed,centre-new Vector2(.34f,.26f),centre+new Vector2(.34f,.26f),
                new Color(.7f,.68f,.63f,.6f));
            // Flush freight rails connect the new loading trolley to the turntable.
            // The trolley itself owns a shared blocked footprint, not these rails.
            foreach(float u in new[]{-24.6f+shift,-23.4f+shift})
                YardRail(bed,new Vector2(u,-1.8f),new Vector2(u,3.56f),recess,rail,11);
            Create("Embedded freight transfer yard",bed,arena.PlatformMaterials.Coping,FloorDecal);
            BuildWorkIslands(arena);
        }

        internal const float YardBrazierRise=.55f;

        private void BuildWorkIslands(ArenaView arena)
        {
            for(int island=0;island<Cryptforge.Art.FoundryMap.WorkIslandCount;island++)
            {
                float u0=Cryptforge.Art.FoundryMap.WorkIslandBound(island,0);
                float v0=Cryptforge.Art.FoundryMap.WorkIslandBound(island,1);
                float u1=Cryptforge.Art.FoundryMap.WorkIslandBound(island,2);
                float v1=Cryptforge.Art.FoundryMap.WorkIslandBound(island,3);
                // The shallow iron skid defines the complete collision footprint.
                // Floor paving continues beneath it, and all loads stay inside it.
                bool brazier=island>=Cryptforge.Art.FoundryMap.YardBrazierFirst;
                using(DepthStructure(u0,v0,u1,v1,brazier?YardBrazierRise+1.2f:1.55f))
                using(YardReplaced(YardThemes.Both))
                {
                    // The themed floors' own thing on the same island (FoundryRegionYardProps.cs).
                    YardStand(brazier?YardProp.StandingLamp:island==0?YardProp.Press:YardProp.Table,YardThemes.Both,
                        brazier?YardLayer.High:YardLayer.Low,new Vector2((u0+u1)*.5f,(v0+v1)*.5f),0);
                    var kit=new Builder();
                    WorkshopMetalHull(kit,u0,v0,u1,v1,.015f,.10f,.035f,true);
                    if(brazier)
                    {
                        // A stepped cast foot and a short column carry the bridge head's fire basket at knee height.
                        Vector2 c=new Vector2((u0+u1)*.5f,(v0+v1)*.5f);
                        MassCourse(kit,c,.34f,.30f,.10f,.20f,6,true,new Color(.62f,.62f,.66f));
                        MassCourse(kit,c,.16f,.13f,.20f,YardBrazierRise-.1f,6,true,new Color(.78f,.78f,.82f));
                        Create("Workyard island "+island,kit,arena.PlatformMaterials.FoundryIron,-11);
                        Brazier(arena,c,YardBrazierRise,false);
                        continue;
                    }
                    if(island==0)BuildYardTrolley(kit,u0,v0,u1,v1);
                    else BuildYardMouldBench(kit,u0,v0,u1,v1);
                    Create("Workyard island "+island,kit,island==0?arena.PlatformMaterials.FoundryCastIron:
                        arena.PlatformMaterials.FoundryIron,-11);
                }
            }
        }

        private static void BuildYardTrolley(Builder kit,float u0,float v0,float u1,float v1)
        {
            // The builder arrives holding only the island's skid. The trolley joins the bench and winch's
            // neutral worked-iron family instead of a pale blue tray under a blue cage; its freight is oxide steel on oak.
            int skid=kit.V.Count;
            Vector3 origin=Project((u0+u1)*.5f,(v0+v1)*.5f)+Vector3.up*.63f;
            // Far wheels precede the frame; the near pair is emitted last.
            foreach(float u in new[]{u0+.62f,u1-.62f})YardWheel(kit,u,v1-.18f,YardWheelCentre,YardWheelRadius,false);
            // Through axles run between both wheel hubs, through the cast side frames.
            foreach(float u in new[]{u0+.62f,u1-.62f})
                WorkshopMetalHull(kit,u-.06f,v0+.14f,u+.06f,v1-.14f,YardWheelCentre-.06f,YardWheelCentre+.06f,.012f,true);
            // Two deep cast side frames (.18-.58) carry everything above the axles: a heavy body under a
            // projecting flange with a lit arris and over a dark bottom lip, so the cart reads as thick iron
            // at portrait scale instead of a thin slab on four discs. The far frame is emitted before the
            // sunken deck, the near frame after it.
            YardTrolleySideFrame(kit,u0,u1,v1-.47f,v1-.25f);
            // A sunken plate deck between the frames leaves real air under the load.
            WorkshopMetalHull(kit,u0+.30f,v0+.47f,u1-.30f,v1-.47f,.38f,.46f,.025f,true);
            YardTrolleySideFrame(kit,u0,u1,v0+.25f,v0+.47f);
            // A riveted bronze strap along the near frame's flange face, between the wheels.
            var brass=new System.Collections.Generic.List<Vector2Int>();
            int strap=kit.V.Count;
            WorkshopMetalHull(kit,u0+1.0f,v0+.212f,u1-1.0f,v0+.245f,.505f,.575f,.01f,true);
            for(int rivet=0;rivet<5;rivet++)
            {
                float u=Mathf.Lerp(u0+1.12f,u1-1.12f,rivet/4f);
                WorkshopMetalHull(kit,u-.035f,v0+.196f,u+.035f,v0+.214f,.522f,.558f,.006f,true);
            }
            brass.Add(new Vector2Int(strap,kit.V.Count));
            // Positive design-u recedes in the fixed camera. The far end casting
            // must precede the freight so its legs cannot paint over the billet ends.
            YardTrolleyYoke(kit,u1-.30f,v0,v1);
            brass.Add(new Vector2Int(kit.V.Count-YardClaspVertices,kit.V.Count));
            int stock=kit.V.Count;
            // Two thick oak dunnage bearers span both side frames between the band stations and stand
            // well proud of the load and the flange at each side, so the billets visibly rest on timber
            // laid across the iron and the warm oak ends read at the gameplay camera.
            foreach(float u in YardBearerStations(u0,u1))
                WorkshopMetalHull(kit,u,v0+YardBearerEnd,u+YardBearerWidth,v1-YardBearerEnd,YardFrameTop,YardLoadBase,.025f,true);
            int bearers=kit.V.Count;
            // Three staggered courses of long billets make one broad freight load.
            for(int level=0;level<3;level++)
                for(int row=0;row<3-level;row++)
                {
                    float v=v0+.48f+row*.41f+level*.20f;
                    int first=kit.C.Count;
                    // Unequal sheared ends distinguish the six real billets without
                    // breaking either of the two common load-band contact stations.
                    float left=u0+.43f+((row+level)%3)*.07f;
                    float right=u1-.45f-((row*2+level)%3)*.065f;
                    WorkshopMetalHull(kit,left,v,right,v+.33f,YardLoadBase+level*.20f,YardLoadBase+.19f+level*.20f,.055f,true);
                    // Cool rolled steel: each whole billet takes its own value, so the six read one by one at
                    // portrait scale, with a lit top arris over a dark underside and a clear step below the oak.
                    float billet=BilletValue[(row*2+level*3)%BilletValue.Length]*(1+level*.05f);
                    for(int c=first;c<kit.C.Count;c++)kit.C[c]=YardBilletTone(kit.C[c],billet);
                    // The hull's two side faces lead with their lower pair: darken that underside further.
                    foreach(int lower in new[]{0,1,4,5})
                    {
                        Color c=kit.C[first+lower];kit.C[first+lower]=new Color(c.r*.72f,c.g*.72f,c.b*.72f,1);
                    }
                }
            int freight=kit.V.Count;
            // Folded bands follow all three cargo courses and terminate at deck
            // buckles. Each run connects to the next rather than floating above it.
            foreach(float u in new[]{u0+.85f,u1-.90f})
            {
                // The band is anchored on the near frame's flange and drops to the sunken deck at the far side.
                var profile=new[]{new Vector2(.44f,YardFrameTop),new Vector2(.44f,.905f),
                    new Vector2(.665f,.905f),new Vector2(.665f,1.105f),
                    new Vector2(.905f,1.105f),new Vector2(.905f,1.305f),
                    new Vector2(1.225f,1.305f),new Vector2(1.225f,1.105f),
                    new Vector2(1.435f,1.105f),new Vector2(1.435f,.905f),
                    new Vector2(1.645f,.905f),new Vector2(1.645f,.46f)};
                for(int i=0;i<profile.Length-1;i++)
                {
                    Vector3 a=Project(u,v0+profile[i].x)+Vector3.up*profile[i].y;
                    Vector3 b=Project(u,v0+profile[i+1].x)+Vector3.up*profile[i+1].y;
                    Vector3 width=Project(u+.12f,v0)-Project(u,v0);
                    Vector3 thickness=Mathf.Abs(profile[i+1].y-profile[i].y)>.01f
                        ?Project(u,v0+.025f)-Project(u,v0):Vector3.down*.025f;
                    FullFace(kit,a,b,b+width,a+width,new Color(.60f,.64f,.69f));
                    FullFace(kit,a+thickness,b+thickness,b,a,new Color(.28f,.32f,.39f));
                }
                WorkshopMetalHull(kit,u-.025f,v0+.395f,u+.145f,v0+.47f,.70f,.88f,.02f,true);
                WorkshopMetalHull(kit,u+.035f,v0+.37f,u+.085f,v0+.425f,.755f,.825f,.009f,true);
            }
            // Cast end yokes retain the freight and provide a handhold. Broad legs,
            // sloped haunches and a connected crown read as one casting, with clear
            // air around the billet ends rather than another cage of narrow ribs.
            YardTrolleyYoke(kit,u0+.06f,v0,v1);
            brass.Add(new Vector2Int(kit.V.Count-YardClaspVertices,kit.V.Count));
            // The near wheels have a real cast tread and a broad bronze axle-box cap standing off the frame.
            foreach(float u in new[]{u0+.62f,u1-.62f})
            {
                YardWheel(kit,u,v0+.18f,YardWheelCentre,YardWheelRadius,true);
                brass.Add(new Vector2Int(kit.V.Count-28,kit.V.Count));
            }
            // Value hierarchy: the skid is a dark bearing plate, not a pale tray; the running gear and frame are
            // worked iron, darker toward the floor, lighter on worn top edges; oak bearers carry the oxide-steel load.
            // The skid sits a step darker than the bench's, under the deeper shadowed side frames.
            YardTrolleyIronFinish(kit,0,skid,origin,.62f);
            YardTrolleyIronFinish(kit,skid,stock,origin,1.02f,true);
            for(int i=stock;i<bearers;i++)kit.C[i]=YardBearerTone(kit.C[i]);
            YardTrolleyIronFinish(kit,freight,kit.V.Count,origin,1.02f,true);
            // Bronze fittings - axle caps, yoke clasps and the riveted strap - are the cart's warm metal accent.
            foreach(Vector2Int range in brass)for(int i=range.x;i<range.y;i++)kit.C[i]=YardBronzeTone(kit.C[i]);
            // The complete trolley, including the skid already in this builder,
            // uses one jointless cast field. Existing stock/frame light and all
            // geometry remain; bands no longer repeat the framed global atlas.
            YardTrolleyGrain(kit,origin);
        }

        // Per-billet values, in a fixed order so the stack reads as six separate bars.
        private static readonly float[] BilletValue={.86f,1.08f,.95f,1.15f,.9f,1.02f};

        private static Color YardBearerTone(Color source)
        {
            // Packing oak, the bench timber's family, a little warmer and lighter so its ends carry the
            // trolley's warmth beside the cool steel and iron.
            float value=(source.r*.299f+source.g*.587f+source.b*.114f)*1.04f;
            return new Color(value*1.17f,value*.90f,value*.60f,1);
        }

        private static Color YardBronzeTone(Color source)
        {
            // Rubbed bronze on the authored face light: clearly warmer than the oak (r/b above 2), so the Ice
            // floor's tint, which maps warm metal to frost, takes it with the rest of the brass family.
            float value=(source.r*.299f+source.g*.587f+source.b*.114f)*1.02f;
            return new Color(value*1.22f,value*.93f,value*.50f,1);
        }

        private static Color YardBilletTone(Color source,float billet)
        {
            // Cool blue-grey rolled steel under thin oxide, never warm like the oak it rests on. The authored
            // face light is steepened so the lit top arris separates from the dark sides, and the whole bar
            // sits a clear value step below the timber.
            float light=source.r*.299f+source.g*.587f+source.b*.114f;
            float value=light*billet*.80f*Mathf.Lerp(.66f,1.22f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.75f,light)));
            return new Color(value*.975f,value*1.0f,value*1.015f,1);
        }

        private static void YardTrolleyIronFinish(Builder kit,int first,int end,Vector3 origin,float gain,bool cast=false)
        {
            for(int i=first;i<end;i++)
            {
                Vector3 p=kit.V[i]-origin;
                float age=.9f+.04f*FloorPatina(p.x*.6f+1.3f,p.y*.6f+2.2f);
                // Darker toward the floor, so the deck and its load stand above a shadowed undercarriage.
                float foot=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.62f,-.12f,p.y));
                // The trolley's own cast parts carry a steeper response: worn lit arrises lift and the
                // shadowed faces drop, so the sections read thick. The bench's skid keeps the plain tone.
                Color old=kit.C[i];float light=old.r*.299f+old.g*.587f+old.b*.114f;
                float section=cast?Mathf.Lerp(.84f,1.26f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.85f,light))):1;
                kit.C[i]=WorkyardCastTone(old,gain*age*(1-foot*.2f)*section);
            }
        }

        private static void YardTrolleyGrain(Builder kit,Vector3 origin)
        {
            // Same projected grain density as the formed pit hoods. No clamp or
            // per-piece reset can stretch grain into a seam or collapse a face.
            for(int i=0;i<kit.V.Count;i++)
            {
                Vector3 p=kit.V[i]-origin;
                kit.U[i]=new Vector2(.5f+p.x*.19f,.5f+p.y*.19f);
            }
        }

        private static void YardTrolleyYoke(Builder kit,float u,float v0,float v1)
        {
            // Broad cast legs (.27 x .38) run down past the side frames' flanges to their bottom lip,
            // so each end casting and the frame it clasps read as one heavy piece at portrait scale.
            foreach(float v in new[]{v0+.22f,v1-.60f})
                WorkshopMetalHull(kit,u,v,u+.27f,v+.38f,.18f,1.08f,.055f,true);
            WorkshopMetalHull(kit,u,v0+.52f,u+.27f,v1-.52f,1.08f,1.33f,.05f,true);
            YardTrestleGusset(kit,u,u+.27f,v0+.30f,v0+.72f,.98f,1.33f);
            YardTrestleGusset(kit,u,u+.27f,v1-.30f,v1-.72f,.98f,1.33f);
            // A projecting cast cap over the crown gives the casting a lit flange edge.
            WorkshopMetalHull(kit,u-.03f,v0+.46f,u+.30f,v1-.46f,1.33f,1.40f,.03f,true);
            // A bronze clasp binds the near leg to the side frame's flange (emitted last; toned by the caller).
            WorkshopMetalHull(kit,u-.018f,v0+.202f,u+.288f,v0+.618f,.46f,.62f,.012f,true);
        }

        // A solid triangular casting in the v/height plane. The far triangle goes
        // first and the near face last, retaining the fixed camera's painter order.
        private static void YardTrestleGusset(Builder kit,float u0,float u1,float footV,float innerV,float low,float high)
        {
            Vector3[] a={Project(u0,footV)+Vector3.up*low,Project(u0,innerV)+Vector3.up*high,
                Project(u0,footV)+Vector3.up*high};
            Vector3 across=Project(u1,footV)-Project(u0,footV);
            int first=kit.V.Count;
            FullFace(kit,a[0]+across,a[1]+across,a[2]+across,a[2]+across,new Color(.28f,.32f,.39f));
            kit.T.RemoveRange(kit.T.Count-3,3);
            WorkedStockFace(kit,first,a[0],1.4f,low,high);
            for(int edge=0;edge<3;edge++)
            {
                int next=(edge+1)%3;first=kit.V.Count;
                FullFace(kit,a[edge],a[next],a[next]+across,a[edge]+across,new Color(.43f,.48f,.56f));
                WorkedStockFace(kit,first,a[0],1.45f,low,high);
            }
            first=kit.V.Count;
            FullFace(kit,a[0],a[1],a[2],a[2],new Color(.32f,.36f,.44f));
            kit.T.RemoveRange(kit.T.Count-3,3);
            WorkedStockFace(kit,first,a[0],1.45f,low,high);
        }

        // Shared running-gear dimensions: wheels sit on the skid (.10) and the side frames' flange tops carry the bearers.
        internal const float YardWheelCentre=.44f,YardWheelRadius=.34f,YardFrameTop=.58f,YardBearerWidth=.34f;
        // The oak bearers' top: the lowest billet course rests here.
        internal const float YardLoadBase=.70f;
        // How far in from the island's edge the oak bearers' ends stand; a WorkshopMetalHull has 28 vertices.
        internal const float YardBearerEnd=.22f;
        private const int YardClaspVertices=28;
        // Bearers stand between the two band stations, symmetric about the load's middle.
        internal static float[] YardBearerStations(float u0,float u1)=>new[]{u0+1.22f,u1-1.52f};

        private static void YardTrolleySideFrame(Builder kit,float u0,float u1,float v0,float v1)
        {
            // Heavy body first, then the dark bottom lip and the projecting flange that sit in front of it.
            int body=kit.V.Count;
            WorkshopMetalHull(kit,u0+.14f,v0+.035f,u1-.14f,v1-.02f,.22f,.52f,.015f,true);
            // The body face sits a little under the flange's shadow; it stays a broad mid-value cast face.
            for(int i=body;i<kit.V.Count;i++){Color c=kit.C[i];kit.C[i]=new Color(c.r*.88f,c.g*.88f,c.b*.88f,1);}
            int lip=kit.V.Count;
            WorkshopMetalHull(kit,u0+.14f,v0,u1-.14f,v1,.18f,.24f,.02f,true);
            for(int i=lip;i<kit.V.Count;i++){Color c=kit.C[i];kit.C[i]=new Color(c.r*.6f,c.g*.6f,c.b*.6f,1);}
            WorkshopMetalHull(kit,u0+.14f,v0-.02f,u1-.14f,v1,.50f,YardFrameTop,.035f,true);
        }

        private static void YardWheel(Builder kit,float u,float v,float height,float radius,bool near)
        {
            Vector3 centre=Project(u,v)+Vector3.up*height;
            Vector3 horizontal=(Project(u+1,v)-Project(u,v));
            if(near)
            {
                // A cast tread with real width behind the disc; the camera sees its upper arc as a lit band.
                Vector3 depth=Project(u,v+.085f)-Project(u,v);
                for(int i=0;i<12;i++)
                {
                    float a=i*Mathf.PI/6,b=(i+1)*Mathf.PI/6;
                    Vector3 p=horizontal*(Mathf.Cos(a)*radius)+Vector3.up*(Mathf.Sin(a)*radius);
                    Vector3 q=horizontal*(Mathf.Cos(b)*radius)+Vector3.up*(Mathf.Sin(b)*radius);
                    float lit=Mathf.Lerp(.24f,.70f,(Mathf.Sin((a+b)*.5f)+1)*.5f);
                    int first=kit.V.Count;
                    FullFace(kit,centre+p+depth,centre+q+depth,centre+q,centre+p,new Color(lit,lit*1.04f,lit*1.1f));
                    WorkedStockFace(kit,first,centre,1.3f,height-radius,height+radius);
                }
            }
            // A cast wheel sits in a design-u/height plane. Disc, broad rim and hub are
            // original native geometry, using the existing unframed iron grain.
            for(int i=0;i<12;i++)
            {
                float a=i*Mathf.PI/6,b=(i+1)*Mathf.PI/6;
                Vector3 p=horizontal*(Mathf.Cos(a)*radius)+Vector3.up*(Mathf.Sin(a)*radius);
                Vector3 q=horizontal*(Mathf.Cos(b)*radius)+Vector3.up*(Mathf.Sin(b)*radius);
                int first=kit.V.Count;
                FullFace(kit,centre,centre+p*.64f,centre+q*.64f,centre,new Color(.18f,.21f,.27f));
                kit.T.RemoveRange(kit.T.Count-3,3); // Fan is one triangle, not a degenerate quad.
                FullFace(kit,centre+p*.64f,centre+p,centre+q,centre+q*.64f,new Color(.62f,.66f,.73f));
                WorkedStockFace(kit,first,centre,1.3f,height-radius,height+radius);
                WorkedStockFace(kit,first+4,centre,1.3f,height-radius,height+radius);
            }
            // Six broad cast spokes give each wheel a manufactured centre at portrait size.
            for(int spoke=0;spoke<6;spoke++)
            {
                float angle=spoke*Mathf.PI/3+Mathf.PI/6;
                Vector3 radial=horizontal*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle);
                Vector3 tangent=(horizontal*-Mathf.Sin(angle)+Vector3.up*Mathf.Cos(angle))*.045f;
                FullFace(kit,centre+radial*.07f-tangent,centre+radial*(radius*.66f)-tangent,
                    centre+radial*(radius*.66f)+tangent,centre+radial*.07f+tangent,new Color(.56f,.60f,.67f));
            }
            // The near pair carries a broad axle-box cap standing off the disc; the far hubs stay small.
            if(near)WorkshopMetalHull(kit,u-.11f,v-.09f,u+.11f,v+.01f,height-.11f,height+.11f,.03f,true);
            else WorkshopMetalHull(kit,u-.08f,v-.055f,u+.08f,v+.055f,height-.08f,height+.08f,.015f,true);
        }

        private static void BuildYardMouldBench(Builder kit,float u0,float v0,float u1,float v1)
        {
            Vector3 origin=Project((u0+u1)*.5f,(v0+v1)*.5f)+Vector3.up*.84f;
            // The island's skid arrives first; it becomes the same dark bearing plate as the trolley's.
            int skid=kit.V.Count;
            YardTrolleyIronFinish(kit,0,skid,origin,.70f);
            int first=kit.V.Count;
            // The receiving shelf carries two open spare flasks. Their broad
            // stacked rails replace the old closed box, preserving clear air
            // through the tooling instead of filling the bench with solid clutter.
            WorkshopMetalHull(kit,u0+.24f,v0+.30f,u1-.24f,v1-.30f,.40f,.49f,.025f,true);
            YardStoredFlask(kit,u0+.44f,v0+.44f,u0+1.38f,v1-.42f,.49f,.63f);
            YardStoredFlask(kit,u0+.475f,v0+.475f,u0+1.345f,v1-.455f,.63f,.77f);
            YardBenchIronFinish(kit,first,kit.V.Count,origin);
            // Two thick packing boards are visibly supported by the same shelf,
            // kept under the right-hand flask, never on the walking floor.
            first=kit.V.Count;
            WorkshopMetalHull(kit,u0+1.52f,v0+.52f,u1-.42f,v1-.53f,.49f,.60f,.025f,true);
            WorkshopMetalHull(kit,u0+1.62f,v0+.57f,u1-.47f,v1-.58f,.60f,.71f,.025f,true);
            YardBenchTimberFinish(kit,first,kit.V.Count,origin);
            // Raked cast legs meet the worktop directly. Their broad shoulders
            // replace the old square posts and separate triangular gussets.
            first=kit.V.Count;
            YardMouldingBenchFrame(kit,u0,v0,u1,v1);
            YardBenchIronFinish(kit,first,kit.V.Count,origin);
            // Three hardwood working planks sit on the iron frame. Reuse the iron
            // grain's unframed field with one long, unbroken timber direction.
            first=kit.V.Count;
            for(int plank=0;plank<3;plank++)
            {
                float start=v0+.10f+plank*(v1-v0-.20f)/3;
                float end=v0+.10f+(plank+1)*(v1-v0-.20f)/3-.016f;
                WorkshopMetalHull(kit,u0+.10f,start,u1-.10f,end,.99f,1.13f,.025f,true);
            }
            YardBenchTimberFinish(kit,first,kit.V.Count,origin);
            // Oak flasks and actual recessed sand faces match the neighbouring
            // authored casting bench while retaining the two existing setups.
            YardWorkingMould(kit,u0+.32f,v0+.31f,u0+1.42f,v1-.27f,1.13f,1.40f,false,origin);
            YardWorkingMould(kit,u0+1.70f,v0+.40f,u1-.30f,v1-.47f,1.13f,1.32f,true,origin);
            // Two long-flask clamps have supported jaws and a visible screw crossbar.
            first=kit.V.Count;
            foreach(float v in new[]{v0+.55f,v1-.58f})
            {
                YardMouldClamp(kit,u0+.24f,v);
            }
            // The small flask uses one broad end dog, making the setups asymmetric.
            YardMouldHardwareBox(kit,u1-.57f,v0+.25f,u1-.37f,v0+.43f,1.13f,1.34f);
            YardMouldHardwareBox(kit,u0+1.53f,v0+.26f,u0+1.61f,v1-.30f,1.13f,1.22f);
            YardBenchIronFinish(kit,first,kit.V.Count,origin);
        }

        private static void YardStoredFlask(Builder kit,float u0,float v0,float u1,float v1,float bottom,float top)
        {
            const float rail=.10f;
            WorkshopMetalHull(kit,u0,v1-rail,u1,v1,bottom,top,.015f,true);
            WorkshopMetalHull(kit,u1-rail,v0+rail,u1,v1-rail,bottom,top,.015f,true);
            WorkshopMetalHull(kit,u0,v0,u1,v0+rail,bottom,top,.015f,true);
            WorkshopMetalHull(kit,u0,v0+rail,u0+rail,v1-rail,bottom,top,.015f,true);
        }

        private static void YardBenchIronFinish(Builder kit,int first,int end,Vector3 origin)
        {
            for(int i=first;i<end;i++)
            {
                Vector3 p=kit.V[i]-origin;
                kit.U[i]=new Vector2(.5f+p.x*.105f,.5f+p.y*.105f);
                Color old=kit.C[i];
                float age=.89f+.035f*FloorPatina(p.x*.62f+4.1f,p.y*.62f-1.7f);
                float foot=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.64f,-.15f,p.y));
                float shoulder=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.60f,p.y));
                // Quiet dark worked iron links the transfer bench to its crane;
                // retain directional luminance and the original fire-facing bias.
                kit.C[i]=WorkyardCastTone(old,age*(1-foot*.12f+shoulder*.045f));
            }
        }

        private static Color WorkyardCastTone(Color source,float finish)
        {
            // The native bench and winch share neutral cool iron beside the baked
            // equipment. Preserve source face light and warm reflections; worn
            // shoulders separate from mill scale without lifting every dark face.
            float value=source.r*.299f+source.g*.587f+source.b*.114f;
            float wear=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,.95f,value));
            float gain=finish*Mathf.Lerp(.94f,1.12f,wear);
            float warmth=Mathf.Max(0,source.r-source.b)*.28f;
            return new Color((value*.995f+warmth)*gain,value*1.005f*gain,
                (value*1.025f-warmth*.14f)*gain,1);
        }

        private static void YardBenchTimberFinish(Builder kit,int first,int end,Vector3 origin)
        {
            Vector2 along=((Vector2)(Project(1,0)-Project(0,0))).normalized;
            Vector2 across=new Vector2(-along.y,along.x);
            for(int i=first;i<end;i++)
            {
                Vector2 p=kit.V[i]-origin;
                float length=Vector2.Dot(p,along),width=Vector2.Dot(p,across);
                // The existing plain field is stretched along the real plank axis;
                // shared projected contacts keep the same grain without clamping.
                kit.U[i]=new Vector2(.5f+length*.055f,.5f+width*.18f);
                Color old=kit.C[i];float value=old.r*.299f+old.g*.587f+old.b*.114f;
                float age=.92f+.06f*FloorPatina(length*.38f+2.3f,width*.65f);
                float rubbed=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.10f,.45f,p.y));
                // Desaturated hardwood agrees with the authored casting bench;
                // the upper working planks are rubbed, stored packing stays dull.
                float finish=age*(1+rubbed*.09f);
                kit.C[i]=new Color(value*1.18f*finish,value*.96f*finish,value*.68f*finish,1);
            }
        }

        private static void YardPanel(Builder mesh,Vector2 min,Vector2 max,Color tone)
        {
            // Subdivide long plates for the same local floor-light sampling as inlays.
            int alongU=Mathf.Max(1,Mathf.CeilToInt(max.x-min.x));
            int alongV=Mathf.Max(1,Mathf.CeilToInt(max.y-min.y));
            for(int u=0;u<alongU;u++)for(int v=0;v<alongV;v++)
            {
                float u0=Mathf.Lerp(min.x,max.x,u/(float)alongU),u1=Mathf.Lerp(min.x,max.x,(u+1f)/alongU);
                float v0=Mathf.Lerp(min.y,max.y,v/(float)alongV),v1=Mathf.Lerp(min.y,max.y,(v+1f)/alongV);
                SealQuad(mesh,new Vector2(u0,v0),new Vector2(u1,v0),new Vector2(u1,v1),new Vector2(u0,v1),tone,SealStone);
            }
        }

        private static void YardRail(Builder mesh,Vector2 a,Vector2 b,Color groove,Color rail,int seed)
        {
            Strip(mesh,a.x,a.y,b.x,b.y,.23f,groove,CopingTrim.Stone,seed);
            Strip(mesh,a.x,a.y,b.x,b.y,.09f,rail,CopingTrim.Brass,seed);
        }
    }
}
