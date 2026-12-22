using System.Collections.Generic;
using System.Threading.Tasks;
using Cryptforge.Art;
using Cryptforge.Content;
using UnityEngine;

namespace Cryptforge.UI
{
    // What the themed floors stand where the foundry has its own things (docs/87 section 7): the yard's press and moulding
    // table, every fire basket, the court's lanterns, the pipes and, on the ice, the two vessels in the pit. Those are part
    // of the region's merged batches, so nothing of them can be switched off by itself; instead:
    // - While Build makes one of them, its vertices are written down as a stretch of their batch (YardReplaced) and its
    //   place as a slot (YardStand) with the depth footprint its vertices take. The batch itself is built as ever: floor
    //   1's meshes, draws and depth do not know of it.
    // - The theme's grade, which already lays its own colours over every batch on a worker (FoundryRegionTheme), leaves
    //   those stretches empty: alpha 0, and in a stream every vertex on one point. The cutaway shader writes neither colour
    //   nor depth for them. The foundry takes the stream away, as always, and the object is back.
    // - The theme's own picture stands on the slot: cards from one atlas (Resources/<theme>/YardProps, the same cells on both
    //   floors), with the slot's depth in vertex z and its flags in UV1, in the iron's cutaway variant - so they hide an
    //   actor behind them and thin in front of the hero exactly as the object they replace. Geometry on a worker, objects
    //   made hidden during the preparation, shown by the change.
    // The walking area, the fires' light and every rule stay the foundry's.
    public sealed partial class FoundryRegionView
    {
        internal const string YardAtlas="YardProps";
        internal const string YardLowName="Yard props, low",YardHighName="Yard props, high",YardDeepName="Yard props, under the deck";
        // The most one theme's cards may take, all layers together.
        internal const int YardVertexCap=3000;

        [System.Flags] internal enum YardThemes{None=0,Ice=1,Gloam=2,Both=3}
        internal enum YardProp{Lamp,StandingLamp,CourtLantern,Press,Table,Pipe,Joint,Vessel}
        // The low layer draws under the rails and posts that stand in front of it, the high one over the ironwork, the deep
        // one with the pit's lining, under the floor.
        internal enum YardLayer{Low,High,Deep}

        // A stretch of a batch's vertices, from From up to End, that the themes leave empty.
        internal readonly struct YardStretch
        {
            internal readonly int From,End;
            internal readonly YardThemes Themes;
            internal YardStretch(int from,int end,YardThemes themes){From=from;End=end;Themes=themes;}
        }

        private sealed class YardSlot
        {
            internal YardProp Kind;
            internal YardThemes Themes;
            internal YardLayer Layer;
            // Where it stands (a pipe: from At to To), its width against the picture's own, and how far from the camera.
            internal Vector3 At,To;
            internal float Scale=1,Far;
            internal DepthFootprint Footprint;
        }
        private readonly List<YardSlot> _yardSlots=new List<YardSlot>();
        private readonly Dictionary<Mesh,YardStretch[]> _yardStretches=new Dictionary<Mesh,YardStretch[]>();
        private YardThemes _yardReplaced;

        // Everything created inside `using(YardReplaced(...))` is left out on those floors.
        private readonly struct YardScope:System.IDisposable
        {
            private readonly FoundryRegionView _view;
            private readonly YardThemes _previous;
            internal YardScope(FoundryRegionView view,YardThemes themes){_view=view;_previous=view._yardReplaced;view._yardReplaced=themes;}
            public void Dispose(){if(_view!=null)_view._yardReplaced=_previous;}
        }
        private YardScope YardReplaced(YardThemes themes)=>new YardScope(this,themes);

        // A stretch written down by the builder that made it; joined to the one before when it goes on from it.
        private static void YardStretchOf(List<YardStretch> stretches,int from,int end,YardThemes themes)
        {
            if(end<=from||themes==YardThemes.None)return;
            int last=stretches.Count-1;
            if(last>=0&&stretches[last].End==from&&stretches[last].Themes==themes)
                stretches[last]=new YardStretch(stretches[last].From,end,themes);
            else stretches.Add(new YardStretch(from,end,themes));
        }

        private static YardThemes YardThemeOf(FloorTheme theme)=>
            theme==FloorTheme.Ice?YardThemes.Ice:theme==FloorTheme.Gloam?YardThemes.Gloam:YardThemes.None;

        // The slot of an object standing on (u, v) at a height, with the depth of the structure being built round it.
        private YardSlot YardStand(YardProp kind,YardThemes themes,YardLayer layer,Vector2 ground,float height,float scale=1)
        {
            Vector3 at=Project(ground.x,ground.y)+Vector3.up*height;
            var slot=new YardSlot{Kind=kind,Themes=themes,Layer=layer,At=at,To=at,Scale=scale,Far=ground.x+ground.y,
                Footprint=_depthScope>=0?_depthFootprints[_depthScope]:null};
            _yardSlots.Add(slot);
            return slot;
        }
        // A pipe's straight between two design points; its width against the picture's.
        private void YardPipe(YardLayer layer,Vector2 from,Vector2 to,float height,float width)
        {
            YardSlot slot=YardStand(YardProp.Pipe,YardThemes.Both,layer,from,height,width/YardPipeWidth);
            slot.To=Project(to.x,to.y)+Vector3.up*height;
            slot.Far=(from.x+from.y+to.x+to.y)*.5f;
        }
        private void YardJoint(YardLayer layer,Vector2 at,float height,float width)=>
            YardStand(YardProp.Joint,YardThemes.Both,layer,at,height,width/YardPipeWidth).Far-=.1f;

        // At the end of Build, while the footprints stand: a slot made outside any structure takes the one that holds it,
        // as its vertices did.
        private void ResolveYardSlots()
        {
            foreach(var slot in _yardSlots)
            {
                if(slot.Footprint!=null)continue;
                int owner=ResolveDepthOwner((slot.At+slot.To)*.5f);
                if(owner>=0)slot.Footprint=_depthFootprints[owner];
            }
        }

        // A graded mesh's stretches emptied for a theme: no alpha, and where the positions are the theme's own (a stream)
        // no area either. Pure: it runs on a worker thread.
        private static void EmptyStretches(YardStretch[] stretches,YardThemes theme,Color[] graded,StreamVertex[] stream)
        {
            if(stretches==null)return;
            foreach(var stretch in stretches)
            {
                if((stretch.Themes&theme)==0)continue;
                for(int v=stretch.From;v<stretch.End&&v<graded.Length;v++)
                {
                    graded[v].a=0;
                    if(stream==null)continue;
                    stream[v].Colour.a=0;
                    stream[v].Position=stream[stretch.From].Position;
                }
            }
        }

        // The atlas, the same on both floors: 2048 x 1024 px at 120 px a unit, y down; each cell with the pixel that lies on
        // the slot's own point. Laid out by Tools/ArtReview/PackYardProps.py, which reads this table's twin there.
        internal const float YardAtlasWidth=2048,YardAtlasHeight=1024,YardPixels=120;
        internal readonly struct YardCell
        {
            internal readonly float X,Y,Width,Height,AnchorX,AnchorY;
            internal YardCell(float x,float y,float width,float height,float anchorX,float anchorY)
            {X=x;Y=y;Width=width;Height=height;AnchorX=anchorX;AnchorY=anchorY;}
        }
        // The footprint's centre on the floor.
        internal static readonly YardCell YardPressCell=new YardCell(0,0,576,504,288,354),YardTableCell=new YardCell(576,0,516,480,258,345);
        // The vessel's centre at the deck: what stands over it, and what goes down to the pool.
        internal static readonly YardCell YardVesselCell=new YardCell(1092,0,360,516,180,402),YardVesselDeepCell=new YardCell(1712,0,336,640,168,60);
        // A lamp on its own foot (the floor), a bowl (the basket's rise), and the light standing in either (YardLightRise
        // over a bowl's point), two of each.
        internal static readonly YardCell YardStandingCell=new YardCell(1452,0,192,360,96,294);
        internal static readonly YardCell[] YardLampCells={new YardCell(0,520,144,232,72,202),new YardCell(888,520,144,232,72,202)};
        internal static readonly YardCell[] YardLightCells={new YardCell(144,520,144,168,72,140),new YardCell(1032,520,144,168,72,140)};
        // The lantern's seat on its post's cap.
        internal static readonly YardCell YardLanternCell=new YardCell(288,520,120,180,60,150);
        // A pipe's joint about its centre, and a length of pipe that meets itself end to end: YardPipePad more of it lies
        // outside the cell on either side.
        internal static readonly YardCell YardJointCell=new YardCell(408,520,144,144,72,72),YardPipeCell=new YardCell(568,520,304,128,0,64);
        internal const float YardPipePad=8,YardPipeWidth=.66f;
        internal const float YardLightRise=.62f;
        // The four beacons at the bridge's foot and beside the gate are slighter than the yard's braziers.
        internal const float YardBeaconScale=.8f;

        private sealed class YardGeometry
        {
            public readonly PropGeometry[] Layers={new PropGeometry(),new PropGeometry(),new PropGeometry()};
            // The high layer's moving tips, and the cells of the depth cover all layers' cards write to.
            public readonly List<FoundryFlameVertex> Tips=new List<FoundryFlameVertex>();
            public FoundryDepthCover.Marks Cover;
        }

        // A theme's cards on its slots, far to near. Pure (the slots and the cover's cells no longer change): it runs on a
        // worker thread while the floor before plays.
        private static YardGeometry YardGeometryOf(List<YardSlot> all,YardThemes theme,FoundryDepthCover cover)
        {
            var made=new YardGeometry();
            var slots=all.FindAll(s=>(s.Themes&theme)!=0);
            var order=new List<int>(slots.Count);
            for(int i=0;i<slots.Count;i++)order.Add(i);
            // Far first; those as far keep the order they were built in.
            order.Sort((a,b)=>slots[a].Far!=slots[b].Far?slots[b].Far.CompareTo(slots[a].Far):a.CompareTo(b));
            int lamps=0;
            foreach(int index in order)
            {
                YardSlot slot=slots[index];
                PropGeometry g=made.Layers[(int)slot.Layer];
                switch(slot.Kind)
                {
                    case YardProp.Press:YardCard(g,slot,YardPressCell,slot.At,false);break;
                    case YardProp.Table:YardCard(g,slot,YardTableCell,slot.At,false);break;
                    case YardProp.CourtLantern:YardCard(g,slot,YardLanternCell,slot.At,false);break;
                    case YardProp.Joint:YardCard(g,slot,YardJointCell,slot.At,false);break;
                    case YardProp.Pipe:YardPipeRun(g,slot);break;
                    case YardProp.Vessel:
                        YardCard(g,slot,YardVesselCell,slot.At,slot.Scale<0);
                        YardCard(made.Layers[(int)YardLayer.Deep],slot,YardVesselDeepCell,slot.At,slot.Scale<0);
                        break;
                    default:
                    {
                        int kind=lamps++%YardLampCells.Length;
                        bool standing=slot.Kind==YardProp.StandingLamp;
                        YardCard(g,slot,standing?YardStandingCell:YardLampCells[kind],slot.At,false);
                        Vector3 bowl=slot.At+Vector3.up*((YardLightRise+(standing?YardBrazierRise:0))*slot.Scale);
                        YardLight(g,slot,YardLightCells[kind],bowl,lamps*1.7f,made.Tips);
                        break;
                    }
                }
            }
            // The deep layer lies under the floor and writes no depth; the others claim their cells, a moving card's grown
            // by the reach of its tips.
            if(cover!=null)
            {
                var triangles=new List<Vector3>();
                for(int layer=0;layer<2;layer++)YardDepthTriangles(made.Layers[layer],triangles);
                made.Cover=cover.MarksOf(triangles,YardTipReach);
            }
            return made;
        }
        private static readonly float YardTipReach=Mathf.Max(FoundryFlameMotion.Reach(new FoundryFlameVertex(0,1,0)).x,
            FoundryFlameMotion.Reach(new FoundryFlameVertex(0,1,0)).y);

        private static void YardDepthTriangles(PropGeometry g,List<Vector3> into)
        {
            for(int t=0;t+2<g.T.Count;t+=3)
            {
                if(g.F[g.T[t]].x<=0)continue;
                for(int k=0;k<3;k++)into.Add(g.V[g.T[t+k]]);
            }
        }

        // One card: the cell round the slot's point, cut at the footprint's left and right ends, where its depth stops
        // running with x. `flip` mirrors the picture about its own point.
        private static void YardCard(PropGeometry g,YardSlot slot,YardCell cell,Vector3 at,bool flip)
        {
            float scale=Mathf.Abs(slot.Scale)/YardPixels;
            float left=at.x-(flip?cell.Width-cell.AnchorX:cell.AnchorX)*scale,right=left+cell.Width*scale;
            float top=at.y+cell.AnchorY*scale,bottom=top-cell.Height*scale;
            float u0=cell.X/YardAtlasWidth,u1=(cell.X+cell.Width)/YardAtlasWidth;
            if(flip){float swap=u0;u0=u1;u1=swap;}
            float v0=1-(cell.Y+cell.Height)/YardAtlasHeight,v1=1-cell.Y/YardAtlasHeight;
            float a=left,b=right;
            if(slot.Footprint!=null)
            {
                a=Mathf.Clamp(slot.Footprint.Left.x,left,right);
                b=Mathf.Clamp(slot.Footprint.Right.x,left,right);
            }
            float from=left;
            for(int piece=0;piece<3;piece++)
            {
                float to=piece==0?a:piece==1?b:right;
                if(slot.Footprint==null)to=right;
                if(to-from<=1e-4f)continue;
                float s=Mathf.Lerp(u0,u1,(from-left)/(right-left)),e=Mathf.Lerp(u0,u1,(to-left)/(right-left));
                YardQuad(g,slot,new Vector3(from,bottom),new Vector3(to,bottom),new Vector3(to,top),new Vector3(from,top),
                    new Vector2(s,v0),new Vector2(e,v0),new Vector2(e,v1),new Vector2(s,v1));
                from=to;
            }
        }

        // A light in its bowl: two rows, the foot still, the middle and the crown moving with the flames' own motion.
        private static void YardLight(PropGeometry g,YardSlot slot,YardCell cell,Vector3 at,float phase,List<FoundryFlameVertex> tips)
        {
            float scale=slot.Scale/YardPixels,left=at.x-cell.AnchorX*scale,right=left+cell.Width*scale;
            float top=at.y+cell.AnchorY*scale,bottom=top-cell.Height*scale,middle=at.y+cell.AnchorY*scale*.45f;
            float u0=cell.X/YardAtlasWidth,u1=(cell.X+cell.Width)/YardAtlasWidth;
            float v0=1-(cell.Y+cell.Height)/YardAtlasHeight,v1=1-cell.Y/YardAtlasHeight,vm=Mathf.Lerp(v0,v1,(middle-bottom)/(top-bottom));
            int first=g.V.Count;
            YardQuad(g,slot,new Vector3(left,bottom),new Vector3(right,bottom),new Vector3(right,middle),new Vector3(left,middle),
                new Vector2(u0,v0),new Vector2(u1,v0),new Vector2(u1,vm),new Vector2(u0,vm));
            YardQuad(g,slot,new Vector3(left,middle),new Vector3(right,middle),new Vector3(right,top),new Vector3(left,top),
                new Vector2(u0,vm),new Vector2(u1,vm),new Vector2(u1,v1),new Vector2(u0,v1));
            foreach(int k in new[]{2,3,4,5})tips.Add(new FoundryFlameVertex(first+k,.35f*slot.Scale,phase));
            foreach(int k in new[]{6,7})tips.Add(new FoundryFlameVertex(first+k,slot.Scale,phase));
        }

        // A pipe's straight, laid in whole lengths of the picture, each stretched a little to end where the run ends; left
        // to right on screen, so its light always falls from above.
        private static void YardPipeRun(PropGeometry g,YardSlot slot)
        {
            Vector3 a=slot.At,b=slot.To;
            if(a.x>b.x){Vector3 swap=a;a=b;b=swap;}
            float length=Vector3.Distance(a,b),scale=slot.Scale/YardPixels;
            if(length<=1e-3f)return;
            Vector3 along=(b-a)/length,up=new Vector3(-along.y,along.x,0)*(YardPipeCell.Height*.5f*scale);
            int count=Mathf.Max(1,Mathf.RoundToInt(length/(YardPipeCell.Width*scale)));
            float u0=YardPipeCell.X/YardAtlasWidth,u1=(YardPipeCell.X+YardPipeCell.Width)/YardAtlasWidth;
            float v0=1-(YardPipeCell.Y+YardPipeCell.Height)/YardAtlasHeight,v1=1-YardPipeCell.Y/YardAtlasHeight;
            for(int i=0;i<count;i++)
            {
                Vector3 p=Vector3.Lerp(a,b,i/(float)count),q=Vector3.Lerp(a,b,(i+1)/(float)count);
                YardQuad(g,slot,p-up,q-up,q+up,p+up,new Vector2(u0,v0),new Vector2(u1,v0),new Vector2(u1,v1),new Vector2(u0,v1));
            }
        }

        private static void YardQuad(PropGeometry g,YardSlot slot,Vector3 p,Vector3 q,Vector3 r,Vector3 s,
            Vector2 up,Vector2 uq,Vector2 ur,Vector2 us)
        {
            int at=g.V.Count;
            YardVertex(g,slot,p,up);YardVertex(g,slot,q,uq);YardVertex(g,slot,r,ur);YardVertex(g,slot,s,us);
            g.T.Add(at);g.T.Add(at+1);g.T.Add(at+2);g.T.Add(at);g.T.Add(at+2);g.T.Add(at+3);
        }
        // The slot's depth and flags on a vertex, as ApplyStructureDepth gives the object it replaces.
        private static void YardVertex(PropGeometry g,YardSlot slot,Vector3 p,Vector2 uv)
        {
            DepthFootprint own=slot.Footprint;
            g.V.Add(new Vector3(p.x,p.y,own!=null?FoundryDepth.Z(own.DepthAt(p.x)):FoundryDepth.Base));
            g.F.Add(own!=null?new Vector2(1,own.Fade?1:0):Vector2.zero);
            g.U.Add(uv);g.C.Add(Color.white);
        }

        // A theme's cards as objects: one for each layer that has any, hidden until the theme is on show.
        private sealed class YardDress
        {
            public readonly GameObject[] Layers=new GameObject[3];
            public FoundryDepthCover.Marks Cover;
        }
        private readonly Dictionary<FloorTheme,YardDress> _yardDresses=new Dictionary<FloorTheme,YardDress>();
        private YardDress _yardShown;

        private Task<YardGeometry> StartYardGeometry(FloorTheme theme)
        {
            if(_yardDresses.ContainsKey(theme)||_yardSlots.Count==0)return null;
            var slots=_yardSlots;
            var cover=_visibility!=null?_visibility.DepthCover:null;
            YardThemes own=YardThemeOf(theme);
            return Task.Run(()=>YardGeometryOf(slots,own,cover));
        }

        private void MakeYard(FloorTheme theme,YardGeometry made,PlatformMaterialSet set)
        {
            if(made==null||set==null||set.FoundryIron==null||_yardDresses.ContainsKey(theme))return;
            var dress=new YardDress{Cover=made.Cover};
            for(int layer=0;layer<made.Layers.Length;layer++)
            {
                PropGeometry g=made.Layers[layer];
                if(g.V.Count==0)continue;
                bool deep=layer==(int)YardLayer.Deep,low=layer==(int)YardLayer.Low;
                string name=deep?YardDeepName:low?YardLowName:YardHighName;
                var mesh=new Mesh{name=name};
                mesh.SetVertices(g.V);mesh.SetUVs(0,g.U);mesh.SetUVs(1,g.F);mesh.SetColors(g.C);mesh.SetTriangles(g.T,0);
                mesh.RecalculateBounds();
                _owned.Add(mesh);
                var obj=new GameObject(name);obj.SetActive(false);obj.transform.SetParent(transform,false);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=obj.AddComponent<MeshRenderer>();
                // The iron's own cutaway variant; the deep cards lie under the floor with the lining, which is flat.
                renderer.sharedMaterial=deep?set.FoundryIron:_visibility.ForStructure(set.FoundryIron);
                renderer.sortingOrder=SceneryOrder(deep?-15.5f:low?-11:-10);
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
                renderer.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
                renderer.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
                if(layer==(int)YardLayer.High&&made.Tips.Count>0)obj.AddComponent<FoundryFlameMotion>().Initialize(mesh,made.Tips);
                // Equal ranks draw by their bounds' centre, the lower one later (as the floor decals do): the low cards before
                // the rails of their rank, the others after everything of theirs.
                var bounds=mesh.bounds;
                bounds.Encapsulate(low?bounds.max+Vector3.up*DecalSortReach:bounds.min+Vector3.down*DecalSortReach);
                mesh.bounds=bounds;
                dress.Layers[layer]=obj;
            }
            _yardDresses.Add(theme,dress);
        }

        private bool IsYardObject(GameObject candidate)
        {
            foreach(var dress in _yardDresses.Values)
                foreach(var layer in dress.Layers)if(layer!=null&&layer==candidate)return true;
            return false;
        }

        // The change of dress: the cards of the theme left hidden with their atlas unbound and their depth lifted from the
        // cover, the new theme's bound, shown and laid. Built during the preparation; only when it never ran, here.
        private void ShowYard(FloorTheme theme,ThemeDress next,PlatformMaterialSet set)
        {
            FoundryDepthCover cover=_visibility!=null?_visibility.DepthCover:null;
            if(_yardShown!=null)
            {
                foreach(var layer in _yardShown.Layers)
                    if(layer!=null){layer.SetActive(false);layer.GetComponent<MeshRenderer>().SetPropertyBlock(null);}
                if(cover!=null)cover.Lift(_yardShown.Cover);
                _yardShown=null;
            }
            if(next==null)return;
            if(!_yardDresses.TryGetValue(theme,out YardDress dress))
            {
                if(_yardSlots.Count==0)return;
                MakeYard(theme,YardGeometryOf(_yardSlots,YardThemeOf(theme),cover),set);
                if(!_yardDresses.TryGetValue(theme,out dress))return;
            }
            if(!next.Variants.TryGetValue(YardAtlas,out Texture2D atlas)||atlas==null)
                next.Variants[YardAtlas]=atlas=Resources.Load<Texture2D>(next.Palette.Folder+YardAtlas);
            foreach(var layer in dress.Layers)
            {
                if(layer==null)continue;
                Bind(new ThemeBlock{Renderer=layer.GetComponent<MeshRenderer>(),Texture=atlas,Colour=Color.white},next.Palette);
                layer.SetActive(true);
            }
            if(cover!=null)cover.Lay(dress.Cover);
            _yardShown=dress;
        }
    }
}
