"""The objects of floors 4 and 5 (docs/66 section 11), as delivered by the owner's ChatGPT, 2026-12-12, but for the pillar,
which is the lead's. Run python -B Tools/ArtReview/BuildBlenderFloorProps.py (TMP and TEMP on E:).
--landmarks for bell and dome only, --draft for an inexpensive inspection.
--pack-only reuses renders. --only=choir-gate,... refreshes selected plates.
The camera, emission toon group, hulls, mesh primitives and linear-light box
filter are adapted from BuildBlenderAstronomer.py. No asset imports in Blender.
"""
import os,sys,math,time,json,subprocess
from pathlib import Path
# The delivered folder (untracked): the raw passes and sheets live there; this copy keeps the script in git.
BASE=Path(__file__).resolve().parents[2]/'ArtDirection/2026-12-12/new-floor-props-02'
SURF=BASE.parent/'new-floor-surfaces-01'
DRAFT='--draft' in sys.argv
FIRST='--landmarks' in sys.argv
SS=1 if DRAFT else 4
SAMPLES=3 if DRAFT else 1
PPU=128
CANVAS_PX=(256,256)
ELEVATION=math.radians(30)
HEIGHT=1/math.cos(ELEVATION)
GLOW_SCALE=.25
OUTLINE=(18,13,20)
CACHE=BASE/'.work'
DEST=CACHE/'test' if DRAFT else BASE
OUT=CACHE/('test-raw' if DRAFT else 'raw')
OUT.mkdir(exist_ok=True,parents=True)
SELECT=next((arg.split('=')[1].split(',') for arg in sys.argv if arg.startswith('--only=')),[])
# footprint, overhang allowance, free total draw height if applicable, working canvas, working pivot
SPEC={
 'choir-bell':(11,11,.8,None,(1456,864),(728,384)),
 'observatory-dome':(12,6,None,6.5,(1600,900),(800,224)),
 'choir-pillar':(3,3,1.2,None,(440,400),(220,116)),
 'choir-forge':(4,4,1.2,None,(576,480),(288,156)),
 'choir-gate':(7,1,None,5,(960,704),(480,64)),
 'observatory-telescope':(2,2,1.2,None,(320,328),(160,88)),
 'observatory-armillary':(2,2,1.2,None,(320,328),(160,88)),
 'observatory-forge':(4,6,1.2,None,(576,640),(288,224)),
 'choir-inlay':(16,16,None,0,(1024,1024),(512,512)),
 'observatory-inlay':(20,12,None,0,(1280,768),(640,384))}
ANGLES={'rest':0,'left-1':10,'left-2':20,'right-1':-10,'right-2':-20}
def variants(k):
 if k.endswith('bell'):return list(ANGLES)
 if k.endswith(('gate','dome')):return ['closed','open']
 if k.endswith('telescope'):return ['west','east']
 return ['']
def stem(k,v):return k+('_'+v if v else '')
KEYS=list(SPEC)[:2] if FIRST else list(SPEC)
def to_linear(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def outlined(lin, alpha):
    """One texel of dark outline round the silhouette, soft at the corners, under the figure."""
    pad = np.pad(alpha[..., 0], 1)
    grown = np.maximum.reduce([pad[1:-1, 1:-1], pad[:-2, 1:-1], pad[2:, 1:-1], pad[1:-1, :-2], pad[1:-1, 2:],
                               0.7 * pad[:-2, :-2], 0.7 * pad[2:, 2:], 0.7 * pad[:-2, 2:], 0.7 * pad[2:, :-2]])[..., None]
    ink = to_linear(np.array(OUTLINE) / 255.0)
    return lin + ink * grown * (1 - alpha), alpha + grown * (1 - alpha)


def finish(lin, alpha):
    straight = np.where(alpha > 1e-6, lin / np.maximum(alpha, 1e-6), 0)
    out = np.concatenate([to_srgb(straight), np.clip(alpha, 0, 1)], axis=-1)
    out = (out * 255 + 0.5).astype(np.uint8)
    out[out[..., 3] < 2] = 0
    return out



def plate(n,base=None,flat=False):
    """Stream rows to bound memory when filtering the 6400px-wide renders."""
    img=Image.open(OUT/(n+'.png')).convert('RGBA')
    bg=Image.open(OUT/(base+'.png')).convert('RGBA') if base else None
    w,h=img.width//SS,img.height//SS
    assert img.size==(w*SS,h*SS)
    def linear(src,rect):
        a=np.asarray(src.crop(rect),dtype=np.float32)/255.
        return to_linear(a[:,:,:3])*a[:,:,3:],a[:,:,3:]
    rows=[]
    for y in range(0,h,32):
        rect=(0,y*SS,w*SS,min(h,y+32)*SS)
        c,a=linear(img,rect)
        if bg:
            b,d=linear(bg,rect)
            c+=b*(1-a)
            a+=d*(1-a)
        rows.append(np.concatenate((c,a),2).reshape(-1,SS,w,SS,4).mean((1,3)))
    data=np.concatenate(rows)
    c,a=data[:,:,:3],data[:,:,3:]
    if flat:
        return Image.fromarray(finish(c*.64,a*.64))
    return Image.fromarray(finish(*outlined(c,a)))

def pack():
    target=DEST/'sprites-final'
    target.mkdir(exist_ok=True,parents=True)
    records={}
    for k in KEYS:
        w,d,limit,cap,canvas,pivot=SPEC[k]
        flat=k.endswith('inlay')
        frames={}
        for v in variants(k):
            n=stem(k,v)
            pic=plate(n,'bell-static' if k=='choir-bell' else None,flat)
            assert pic.size==canvas
            frames[n]=pic
        boxes=[i.getbbox() for i in frames.values()]
        l,t,r,b=[f(q) for f,q in zip([min,min,max,max],zip(*boxes))]
        assert min(l,t,canvas[0]-r,canvas[1]-b)>=8,(k,l,t,r,b)
        if flat:crop=(0,0,*canvas)
        else:
            xadd=(-(r-l))%4
            yadd=(-(b-t))%4
            crop=(l-8-xadd//2,t-8-yadd//2,r+8+(xadd+1)//2,b+8+(yadd+1)//2)
        px,py=pivot[0]-crop[0],pivot[1]+crop[3]-canvas[1]
        for n,full in frames.items():
            pic=full.crop(crop)
            filename=n+'.png'
            pic.save(target/filename)
            left,top,right,bottom=pic.getbbox()
            high=(pic.height-top-py)/128.
            over=high-d/4
            rec=dict(canvas=list(pic.size),pivot=[px,py],footprint=[w,d],shape='circle' if k=='choir-bell' else 'cut-front' if k.endswith('dome') else 'rectangle',
                     drawn_height=0 if flat else (bottom-top)/128.,top_above_pivot=0 if flat else high,
                     over_back_edge=None if flat else over,ppu=64 if flat else 128,
                     alpha_bounds_top_left=[left,top,right,bottom],source_crop=list(crop))
            if k=='choir-bell':rec['swing_degrees']=ANGLES[n.split('_')[1]]
            records[filename]=rec
            print(filename,pic.size,'over',round(over,3),'height',rec['drawn_height'],flush=True)
            if DRAFT:
                pic.resize(tuple(round(q*.45) for q in pic.size),Image.Resampling.LANCZOS).save(DEST/(n+'.png'))
    (DEST/'props.json').write_text(json.dumps(dict(pivot_origin='lower left, pixels',footprint_units='world XY',drawn_height_units='projected world units, visible silhouette',supersample=SS,frames=records),indent=2))
    if not FIRST: review(records)

def validate(records):
    target=DEST/'sprites-final'
    names={stem(k,v)+'.png' for k in SPEC for v in variants(k)}
    assert names==set(records)=={f.name for f in target.glob('*.png')} and len(names)==17
    manifest=json.loads((DEST/'props.json').read_text())['frames']
    assert records==manifest
    # Independent footprint / height budget from the level design.
    budget=[(11,11,.8),(12,6,6.5),(3,3,1.2),(4,4,1.2),(7,1,5),(2,2,1.2),(2,2,1.2),(4,6,1.2),(16,16,0),(20,12,0)]
    checks=[]
    hero=np.array(Image.open(SURF/'refs'/'hero.png').convert('RGBA'))[:,:,3]>127
    fixed=plate('bell-static')
    static=np.array(fixed)
    common=static[:,:,3]>0
    for k,contract in zip(SPEC,budget):
        w,d,limit,cap,(W,H),(px,py)=SPEC[k]
        assert (w,d,cap if cap!=None else limit)==contract
        flat=k.endswith('inlay')
        boxes=[];canvases=set()
        for v in variants(k):
            n=stem(k,v)
            rec=manifest[n+'.png']
            g=json.loads((OUT/(n+'.json')).read_text())
            assert max(map(abs,g['x']))<=w/2+.0001 and max(map(abs,g['y']))<=d/2+.0001,(n,g)
            assert g['z'][0]>=-.001,(n,g)
            if k=='choir-bell':assert g['radius']<=w/2
            assert rec['footprint']==[w,d]
            img=Image.open(target/(n+'.png'))
            assert img.mode=='RGBA' and list(img.size)==rec['canvas']
            assert img.width%4==img.height%4==0
            l,t,r,b=img.getbbox()
            assert [l,t,r,b]==rec['alpha_bounds_top_left']
            clearance=min(l,t,img.width-r,img.height-b)
            assert clearance>=8,(n,clearance)
            boxes.append((l,t,img.width-r,img.height-b))
            x,y=rec['pivot']
            u,vv,a,bb=rec['source_crop']
            assert (x+u,y+H-bb)==(px,py) and (a-u,bb-vv)==img.size
            assert 0<x<img.width and 0<y<img.height
            canvases.add((x,y,*img.size))
            raw=Image.open(OUT/(n+'.png'))
            assert raw.size==(W*SS,H*SS)
            ar=np.array(img)
            delta=ar[:,:,:3].astype(np.int32)-[255,90,60]
            danger=int((((delta*delta).sum(2))<3600).sum())
            assert not danger,n
            over=(img.height-y-t)/128.-d/4
            if flat:
                assert img.size==(64*w,64*d) and (x,y)==(w*32,d*32)
                assert ar[:,:,3].max()<=178 and rec['drawn_height']==0
                if k=='choir-inlay':
                    ys,xs=np.nonzero(ar[:,:,3])
                    assert np.hypot(ys+.5-512,xs+.5-512).min()>=5.6*64
            else:
                assert (b-t)/128==rec['drawn_height'] and rec['over_back_edge']==over
                assert l>=x-w*64-2 and r<=x+w*64+2 and b<=img.height-y+d*32+2
                if limit is not None:assert over<=limit,(n,over)
                if cap:assert (b-t)/128<=cap and g['z'][1]<=cap,(n,b-t)
            if k=='choir-bell':
                # The alpha union of all moving samples is the only area that can change.
                # Include one final texel around the union for the packed outline.
                from PIL import ImageFilter
                moving=raw.getchannel('A').resize((W,H),Image.Resampling.BOX).filter(ImageFilter.MaxFilter(3))
                mask=np.array(moving)==0
                common &= mask
                assert np.array_equal(ar[mask[vv:bb,u:a]],static[vv:bb,u:a][mask[vv:bb,u:a]])
            # Test the front 48 rows of helmet at the same placement as the phone proof.
            shown='-'
            if limit is not None:
                hx=x-hero.shape[1]//2
                hy=img.height-y-round(64*(d/2+.5))-hero.shape[0]
                yy,xx=np.nonzero(hero[:48])
                ix=xx+hx;iy=yy+hy
                inside=(ix>=0)&(iy>=0)&(ix<img.width)&(iy<img.height)
                hidden=int((ar[iy[inside],ix[inside],3]>0).sum())
                shown=round(100*(1-hidden/len(xx)),1)
                assert shown==100,(n,shown)
            checks.append(dict(file=n,clearance=clearance,helmet=shown,danger=danger,geometry=g))
        assert len(canvases)==1
        if not flat:assert all(8<=i<=10 for i in np.min(boxes,axis=0)),(k,boxes)
    total=int(common.sum())
    assert total>150000
    print('MATCHED STATIC BELL PIXELS',total,flush=True)
    (DEST/'.work' if not DRAFT else DEST).mkdir(exist_ok=True)
    (CACHE/('qa-draft.json' if DRAFT else 'qa.json')).write_text(json.dumps(dict(checks=checks,bell_static_pixels=total),indent=2))

def review(records):
    validate(records)
    proof(records)

def proof(records):
    from PIL import ImageFont
    ink='#101016'
    brass='#d9b57a'
    silver='#adbddd'
    white='#e8e5db'
    def font(size,bold=False):
        try:return ImageFont.truetype('segoeuib.ttf' if bold else 'segoeui.ttf',size)
        except OSError:return ImageFont.load_default(size)
    def label(board,point,msg,sz=24,col=white,bold=False,anchor='lm'):
        ImageDraw.Draw(board).text(point,msg,font=font(sz,bold),fill=col,anchor=anchor)
    def read(n):
        return Image.open(DEST/'sprites-final'/(n+'.png')).convert('RGBA')
    def scaled(im,scale,ys=1):
        return im.resize((round(im.width*scale),round(im.height*scale*ys)),Image.Resampling.LANCZOS)
    def paste(board,src,x,y):
        board.paste(src,(round(x),round(y)),src)
    def repeat(dst,img,rect):
        x,y,x2,y2=rect
        for yy in range(y,y2,img.height):
            for xx in range(x,x2,img.width):
                dst.paste(img.crop((0,0,min(img.width,x2-xx),min(img.height,y2-yy))),(xx,yy))
    hero=Image.open(SURF/'refs/hero.png').convert('RGBA')
    def scene(n,width,h):
        who=n.split('-')[0]
        tex=lambda part:Image.open(SURF/(who+'-'+part+'.png')).convert('RGB')
        view=Image.new('RGB',(width,h),ink)
        repeat(view,scaled(tex('floor'),1,.5),(0,0,width,h))
        rec=records[n+'.png']
        flat=rec['ppu']==64
        w,d=rec['footprint']
        back=round((d/2+.5)*64)
        pic=read(n)
        x,y=rec['pivot']
        ahead=max(back+hero.height,pic.height-y)
        if flat:
            pic=scaled(pic,2,.5)
            x*=2
        dx=width//2-92
        dy=round((h+ahead-y)*.5)
        if '-gate' in n or '-dome' in n:
            ey=dy-int(d*32)-62
            repeat(view,scaled(tex('wall'),.5),(0,0,width,ey))
            repeat(view,scaled(tex('trim'),.25,.5),(0,0,width,64))
        if flat:paste(view,pic,dx-x,dy-pic.height+y)
        paste(view,hero,dx-hero.width//2,dy-back-hero.height)
        if not flat:paste(view,pic,dx-x,dy-pic.height+y)
        paste(view,hero,dx+64*w+48,dy-hero.height)
        return view
    for who,title,tone,layout in [
        ('choir','The Choir of Gears',brass,[
            (1040,['bell_rest','pillar']),(958,['bell_left-2','forge']),(934,['bell_right-2','bell_left-1']),
            (932,['bell_right-1','gate_closed']),(814,['gate_open']),(1530,['inlay'])]),
        ('observatory','The Ashen Observatory',silver,[
            (1030,['dome_closed']),(1030,['dome_open']),
            (720,['telescope_west','telescope_east','armillary']),(770,['forge']),(1152,['inlay'])])]:
        width=3800 if who=='choir' else 3080
        board=Image.new('RGB',(width,154+sum(h+86 for h,_ in layout)),ink)
        label(board,(44,68),title,57,tone,True)
        label(board,(width-48,66),'128 px / unit     •     Rear hero +0.5 north     •     Side hero east',32,white,False,'rm')
        y=143
        for h,items in layout:
            weights=[2 if 'bell' in n or 'dome' in n else 1.55 if 'gate' in n else 1 for n in items]
            # Reserve a full 11-unit dais and adjacent hero even in paired views.
            if len(items)==2 and any('bell' in item for item in items):weights=[1,1] if 'bell' in items[1] else [1.2,1]
            x=36
            for nm,weight in zip(items,weights):
                n=who+'-'+nm
                span=int((width-72-24*(len(items)-1))*weight/sum(weights))
                img=scene(n,span,h)
                board.paste(img,(x,y))
                label(board,(x+7,y+h+32),n,29,tone)
                x+=span+24
            y+=h+86
        board.save(DEST/('preview-'+who+'.png'))
    # One physical scale. The two inlays stay in their authoring plane on the sheet.
    board=Image.new('RGB',(1860,2932),ink)
    draw=ImageDraw.Draw(board)
    label(board,(45,57),'CRYPTFORGE',25,brass,True)
    label(board,(1815,57),'ENVIRONMENT   /   04 + 05      •      48 px per unit      •      Inlays in plan',21,white,False,'rm')
    for y,who,c in [(129,'04    The Choir of Gears',brass),(1801,'05    The Ashen Observatory',silver)]:
        label(board,(44,y),who,40,c,True)
        draw.line((44,y+45,1816,y+45),c,2)
    used=set()
    def cell(n,cx,cy,w,h):
        incoming=read(n)
        pic=scaled(incoming,48/records[n+'.png']['ppu'])
        assert pic.width<=w-12 and pic.height<=h-42,(n,pic.size,w,h)
        bg='#201c1c' if n.startswith('choir') else '#1a1c27'
        draw.rounded_rectangle((cx-w//2,cy-h//2,cx+w//2,cy+h//2),radius=10,fill=bg)
        paste(board,pic,cx-pic.width/2,cy-pic.height/2-16)
        label(board,(cx,cy+h//2-23),n,20,white,False,'mm')
        used.add(n+'.png')
    for i,s in enumerate(['left-2','left-1','rest','right-1','right-2']):
        cell('choir-bell_'+s,[333,930,1527][i%3],373+i//3*369,581,353)
    cell('choir-pillar',1377,742,278,353)
    cell('choir-forge',1676,742,278,353)
    # The large flat ring occupies both gate rows at their right.
    for i,n in enumerate(('closed','open')):
        cell('choir-gate_'+n,481,1136+i*416,874,398)
    cell('choir-inlay',1377,1344,878,818)
    for i,n in enumerate(('closed','open')):
        cell('observatory-dome_'+n,482+896*i,2056,876,384)
    cell('observatory-inlay',538,2585,988,638)
    for i,s in enumerate(['telescope_west','telescope_east','armillary','forge']):
        cell('observatory-'+s,1237+(i%2)*393,2422+(i//2)*327,374,311)
    assert used==set(records)
    board.save(DEST/'sheet.png')


# REVIEW

if '--build-scene' not in sys.argv:
    from PIL import Image, ImageDraw, ImageFont
    import numpy as np
    started=time.perf_counter()
    OUT.mkdir(exist_ok=True,parents=True)
    env=os.environ.copy()
    for key in ['TEMP','TMP','BLENDER_USER_RESOURCES','BLENDER_USER_CONFIG','BLENDER_USER_DATAFILES',
                'BLENDER_USER_SCRIPTS','BLENDER_USER_CACHE','CUDA_CACHE_PATH','OPTIX_CACHE_PATH']:
        folder=CACHE/('tmp' if key in ['TMP','TEMP'] else key)
        folder.mkdir(parents=True,exist_ok=True)
        env[key]=str(folder)
    env['PYTHONDONTWRITEBYTECODE']='1'
    if '--proof' in sys.argv:
        proof(json.loads((DEST/'props.json').read_text())['frames'])
        sys.exit(0)
    if '--pack-only' not in sys.argv:
        subprocess.run(['E:/Blender/blender-4.5.9-windows-x64/blender.exe','--background','--factory-startup',
                        '--python-exit-code','1','--python',str(Path(__file__).resolve()),'--','--build-scene',
                        *sys.argv[1:]],env=env,cwd=BASE,check=True)
    if '--check-only' not in sys.argv:pack()
    print('ELAPSED',round(time.perf_counter()-started,2))
    sys.exit(0)

import bpy, bmesh
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
OUT.mkdir(exist_ok=True,parents=True)
def lin(hexstr, alpha=1.0):
    """sRGB hex to the linear RGBA the node inputs take; the Standard view transform writes it back exactly."""
    h = hexstr.lstrip('#')
    out = []
    for i in (0, 2, 4):
        c = int(h[i:i + 2], 16) / 255
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return (*out, alpha)

def lerp(a, b, t):
    return a + (b - a) * t

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = SAMPLES
scene.cycles.use_adaptive_sampling = False
scene.cycles.use_denoising = False
scene.cycles.seed = 11
scene.cycles.max_bounces = 1
scene.cycles.diffuse_bounces = 0
scene.cycles.glossy_bounces = 0
scene.cycles.transmission_bounces = 0
scene.cycles.volume_bounces = 0
scene.cycles.transparent_max_bounces = 24
scene.cycles.pixel_filter_type = 'BOX'
scene.cycles.filter_width = 1.0
scene.render.film_transparent = True
scene.render.resolution_x = CANVAS_PX[0] * SS
scene.render.resolution_y = CANVAS_PX[1] * SS
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGBA'
scene.render.image_settings.color_depth = '8'
scene.render.image_settings.compression = 15
scene.view_settings.view_transform = 'Standard'
scene.view_settings.look = 'None'
scene.view_settings.exposure = 0
scene.view_settings.gamma = 1
scene.world = bpy.data.worlds.new('No light: the materials shade themselves')
scene.world.use_nodes = True
scene.world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0
bpy.context.preferences.filepaths.save_version = 0
collection = scene.collection

# Screen axes in world space. The camera looks north (+Y) and down 30 degrees.
RIGHT = Vector((1, 0, 0))
UP = Vector((0, math.sin(ELEVATION), math.cos(ELEVATION)))
FORWARD = Vector((0, math.cos(ELEVATION), -math.sin(ELEVATION)))
TOWARD = -FORWARD
# The key light, fixed to the screen: from the upper left and a little in front (the painted roster's light).
KEY = (-0.55 * RIGHT + 0.76 * UP + 0.34 * TOWARD).normalized()
# A cool rim from behind the upper left: the far edge of dark iron still separates from the dark stone floor.
RIM = (-0.62 * RIGHT + 0.58 * UP - 0.52 * TOWARD).normalized()
# A warm rim from behind, low on the right: the foundry's fires, opposite the cool key.
WARM_RIM = (0.58 * RIGHT - 0.25 * UP - 0.78 * TOWARD).normalized()
HALF = (KEY + TOWARD).normalized()


# ---------------------------------------------------------------------------------------------------------------------
# State shared by every material: the phase's heat, the windup's flare, death's cooling, and which pass renders
# ---------------------------------------------------------------------------------------------------------------------
def build_state_group():
    ng = bpy.data.node_groups.new('Scenery state', 'ShaderNodeTree')
    for name in ('Heat', 'Flare', 'Life', 'Glow pass'):
        ng.interface.new_socket(name, in_out='OUTPUT', socket_type='NodeSocketFloat')
    out = ng.nodes.new('NodeGroupOutput')
    for i, (name, value) in enumerate((('Heat', 0.0), ('Flare', 1.0), ('Life', 1.0), ('Glow pass', 0.0))):
        node = ng.nodes.new('ShaderNodeValue')
        node.name = name
        node.outputs[0].default_value = value
        ng.links.new(node.outputs[0], out.inputs[i])
    return ng


STATE = build_state_group()


def set_state(heat=None, flare=None, life=None, glow_pass=None):
    for name, value in (('Heat', heat), ('Flare', flare), ('Life', life), ('Glow pass', glow_pass)):
        if value is not None:
            STATE.nodes[name].outputs[0].default_value = value


# ---------------------------------------------------------------------------------------------------------------------
# Shading: one toon group, fed by authored palettes
# ---------------------------------------------------------------------------------------------------------------------
def build_toon_group():
    ng = bpy.data.node_groups.new('Foundry scenery', 'ShaderNodeTree')
    io = ng.interface
    for name, kind, default in [
            ('Light', 'NodeSocketColor', (1, 1, 1, 1)), ('Mid', 'NodeSocketColor', (.5, .5, .5, 1)),
            ('Shadow', 'NodeSocketColor', (.2, .2, .2, 1)), ('Deep', 'NodeSocketColor', (.05, .05, .05, 1)),
            ('Spec', 'NodeSocketFloat', 0.0), ('Spec Color', 'NodeSocketColor', (1, 1, 1, 1)),
            ('Rim', 'NodeSocketFloat', 0.35), ('Occlusion', 'NodeSocketFloat', 1.0),
            ('Band Shift', 'NodeSocketFloat', 0.0), ('Glint', 'NodeSocketFloat', 0.0),
            ('Facet', 'NodeSocketFloat', 0.5), ('Ember', 'NodeSocketFloat', 1.0)]:
        socket = io.new_socket(name, in_out='INPUT', socket_type=kind)
        socket.default_value = default
    # A colour, not a shader: materials mix zones as colours and emit once (as BuildBlenderArcanist.py).
    io.new_socket('Color', in_out='OUTPUT', socket_type='NodeSocketColor')
    n, l = ng.nodes, ng.links
    gi = n.new('NodeGroupInput')
    go = n.new('NodeGroupOutput')
    geo = n.new('ShaderNodeNewGeometry')
    state = n.new('ShaderNodeGroup')
    state.node_tree = STATE

    def vec(v):
        c = n.new('ShaderNodeCombineXYZ')
        c.inputs[0].default_value, c.inputs[1].default_value, c.inputs[2].default_value = v
        return c.outputs[0]

    def math_node(op, a, b=None, c=None):
        m = n.new('ShaderNodeMath')
        m.operation = op
        for i, value in enumerate((a, b, c)):
            if value is None:
                continue
            if isinstance(value, (int, float)):
                m.inputs[i].default_value = value
            else:
                l.new(value, m.inputs[i])
        return m.outputs[0]

    def dot(a, b):
        d = n.new('ShaderNodeVectorMath')
        d.operation = 'DOT_PRODUCT'
        l.new(a, d.inputs[0])
        l.new(b, d.inputs[1])
        return d.outputs['Value']

    def step(value, low, high):
        r = n.new('ShaderNodeMapRange')
        r.interpolation_type = 'SMOOTHSTEP'
        l.new(value, r.inputs['Value'])
        r.inputs['From Min'].default_value = low
        r.inputs['From Max'].default_value = high
        return r.outputs['Result']

    def mix(fac, a, b):
        m = n.new('ShaderNodeMixRGB')
        if isinstance(fac, (int, float)):
            m.inputs['Fac'].default_value = fac
        else:
            l.new(fac, m.inputs['Fac'])
        l.new(a, m.inputs['Color1'])
        l.new(b, m.inputs['Color2'])
        return m.outputs['Color']

    def add_colour(a, b, fac):
        m = n.new('ShaderNodeMixRGB')
        m.blend_type = 'ADD'
        l.new(fac, m.inputs['Fac'])
        l.new(a, m.inputs['Color1'])
        l.new(b, m.inputs['Color2'])
        return m.outputs['Color']

    def rgb(hexstr):
        node = n.new('ShaderNodeRGB')
        node.outputs[0].default_value = lin(hexstr)
        return node.outputs[0]

    normal = geo.outputs['Normal']
    half_lambert = math_node('MULTIPLY_ADD', dot(normal, vec(KEY)), 0.5, 0.5)
    # Every facet of a plate takes one value: each flat face carries its own small random shift ('facet'), so the
    # planes read hand-painted, a little lighter or darker than the next, as on the painted Grunt's boulders.
    facet = math_node('MULTIPLY', math_node('SUBTRACT', gi.outputs['Facet'], 0.5), 0.09)
    lit = math_node('ADD', math_node('ADD', half_lambert, gi.outputs['Band Shift']), facet)
    # Painted value steps with clean transitions: shadow, the local colour, the lit plane. Dark iron reads as dark
    # until a plane turns to the key; then it flashes the cool steel of its light colour.
    first = step(lit, 0.36, 0.5)
    second = step(lit, 0.73, 0.85)
    colour = mix(first, gi.outputs['Shadow'], gi.outputs['Mid'])
    colour = mix(second, colour, gi.outputs['Light'])
    # A loose brush breakup on the undeformed surface (Generated coordinates), so it sticks to the plate.
    coords = n.new('ShaderNodeTexCoord')
    brush = n.new('ShaderNodeTexNoise')
    brush.inputs['Scale'].default_value = 6.0
    brush.inputs['Detail'].default_value = 2.0
    l.new(coords.outputs['Generated'], brush.inputs['Vector'])
    drift = n.new('ShaderNodeCombineColor')
    for channel, spread in enumerate((0.22, 0.22, 0.2)):
        l.new(math_node('MULTIPLY_ADD', brush.outputs['Fac'], spread, 1 - spread / 2), drift.inputs[channel])
    paint = n.new('ShaderNodeMixRGB')
    paint.blend_type = 'MULTIPLY'
    paint.inputs['Fac'].default_value = 1.0
    l.new(colour, paint.inputs['Color1'])
    l.new(drift.outputs[0], paint.inputs['Color2'])
    colour = paint.outputs['Color']
    # Baked contact occlusion (1 open, 0 closed) pulls hard toward the deep colour: under the pauldrons, between the
    # plates, under the helm's brim.
    closed = math_node('SUBTRACT', 1.0, step(gi.outputs['Occlusion'], 0.3, 0.97))
    colour = mix(closed, colour, gi.outputs['Deep'])
    # The lamps inside light the bronze from below. Surfaces turned down catch an amber bounce,
    # stronger in the second phase and gone as it dies.
    heat = state.outputs['Heat']
    life = state.outputs['Life']
    bounce = math_node('MULTIPLY', step(dot(normal, vec(Vector((0, 0, -1)))), 0.2, 0.8), 0.13)
    bounce = math_node('MULTIPLY', bounce, math_node('MULTIPLY', math_node('MULTIPLY_ADD', heat, 0.6, 1.0), life))
    bounce = math_node('MULTIPLY', bounce, gi.outputs['Ember'])
    colour = add_colour(colour, rgb('#FFB64D'), bounce)
    # A cool rim on edges turned to the upper left and away.
    facing = n.new('ShaderNodeLayerWeight')
    facing.inputs['Blend'].default_value = 0.4
    rim = math_node('MULTIPLY', step(facing.outputs['Facing'], 0.5, 0.82), math_node('MAXIMUM', dot(normal, vec(RIM)), 0.0))
    rim = math_node('MULTIPLY', rim, gi.outputs['Rim'])
    colour = add_colour(colour, rgb('#B9CCF2'), math_node('MULTIPLY', rim, 0.55))
    # A warm rim from behind on the lower right, the foundry's fires: only the last sliver of the silhouette.
    warm_rim = math_node('MULTIPLY', step(facing.outputs['Facing'], 0.66, 0.9),
                         math_node('MAXIMUM', dot(normal, vec(WARM_RIM)), 0.0))
    colour = add_colour(colour, rgb('#FFBC6D'), math_node('MULTIPLY', warm_rim, 0.09))
    # A hard painted highlight for steel and brass, and a pin-point glint inside it.
    half = math_node('MAXIMUM', dot(normal, vec(HALF)), 0.0)
    spec = math_node('MULTIPLY', step(math_node('POWER', half, 36.0), 0.35, 0.55), gi.outputs['Spec'])
    colour = add_colour(colour, gi.outputs['Spec Color'], spec)
    glint = math_node('MULTIPLY', step(math_node('POWER', half, 180.0), 0.4, 0.7), gi.outputs['Glint'])
    colour = add_colour(colour, rgb('#FFFDF2'), glint)
    l.new(colour, go.inputs['Color'])
    return ng


TOON = build_toon_group()


class Shading:
    """Builds a material: toon colours per palette, mixed as colours by the zones the material computes, emitted once.
    The material shades itself; the scene has no lights. In the glow pass every material emits black except the
    burning ones, which emit their colour scaled by GLOW_SCALE."""

    def __init__(self, name):
        self.mat = bpy.data.materials.new(name)
        self.mat.use_nodes = True
        self.nodes = self.mat.node_tree.nodes
        self.links = self.mat.node_tree.links
        for node in list(self.nodes):
            self.nodes.remove(node)
        self.out = self.nodes.new('ShaderNodeOutputMaterial')
        self._occlusion = None
        self._facet = None
        self._state = None

    def state(self, name):
        if self._state is None:
            self._state = self.nodes.new('ShaderNodeGroup')
            self._state.node_tree = STATE
        return self._state.outputs[name]

    def occlusion(self):
        if self._occlusion is None:
            a = self.nodes.new('ShaderNodeAttribute')
            a.attribute_type = 'GEOMETRY'
            a.attribute_name = 'occlusion'
            sep = self.nodes.new('ShaderNodeSeparateColor')
            self.links.new(a.outputs['Color'], sep.inputs[0])
            self._occlusion = sep.outputs[0]
        return self._occlusion

    def facet(self):
        if self._facet is None:
            a = self.nodes.new('ShaderNodeAttribute')
            a.attribute_type = 'GEOMETRY'
            a.attribute_name = 'facet'
            self._facet = a.outputs['Fac']
        return self._facet

    def toon(self, palette, spec=0.0, spec_color='#EAF1FF', rim=0.4, band_shift=0.0, occlusion=True, glint=0.0,
             ember=1.0):
        light, mid, shadow, deep = PALETTES[palette] if isinstance(palette, str) else palette
        g = self.nodes.new('ShaderNodeGroup')
        g.node_tree = TOON
        g.inputs['Light'].default_value = lin(light)
        g.inputs['Mid'].default_value = lin(mid)
        g.inputs['Shadow'].default_value = lin(shadow)
        g.inputs['Deep'].default_value = lin(deep)
        g.inputs['Spec'].default_value = spec
        g.inputs['Glint'].default_value = glint
        g.inputs['Spec Color'].default_value = lin(spec_color)
        g.inputs['Rim'].default_value = rim
        g.inputs['Band Shift'].default_value = band_shift
        g.inputs['Ember'].default_value = ember
        if occlusion:
            self.links.new(self.occlusion(), g.inputs['Occlusion'])
        self.links.new(self.facet(), g.inputs['Facet'])
        return g.outputs['Color']

    def rgb(self, hexstr):
        node = self.nodes.new('ShaderNodeRGB')
        node.outputs[0].default_value = lin(hexstr)
        return node.outputs[0]

    def mix(self, fac, a, b):
        m = self.nodes.new('ShaderNodeMixRGB')
        if isinstance(fac, (int, float)):
            m.inputs['Fac'].default_value = fac
        else:
            self.links.new(fac, m.inputs['Fac'])
        self.links.new(a, m.inputs['Color1'])
        self.links.new(b, m.inputs['Color2'])
        return m.outputs['Color']

    def math(self, op, a, b=None, c=None, clamp=False):
        m = self.nodes.new('ShaderNodeMath')
        m.operation = op
        m.use_clamp = clamp
        for i, value in enumerate((a, b, c)):
            if value is None:
                continue
            if isinstance(value, (int, float)):
                m.inputs[i].default_value = value
            else:
                self.links.new(value, m.inputs[i])
        return m.outputs[0]

    def scale(self, colour, factor):
        m = self.nodes.new('ShaderNodeVectorMath')
        m.operation = 'SCALE'
        self.links.new(colour, m.inputs[0])
        if isinstance(factor, (int, float)):
            m.inputs['Scale'].default_value = factor
        else:
            self.links.new(factor, m.inputs['Scale'])
        return m.outputs[0]

    def noise(self, scale, detail=2.0):
        coord = self.nodes.new('ShaderNodeTexCoord')
        tex = self.nodes.new('ShaderNodeTexNoise')
        tex.inputs['Scale'].default_value = scale
        tex.inputs['Detail'].default_value = detail
        self.links.new(coord.outputs['Generated'], tex.inputs['Vector'])
        return tex.outputs['Fac']

    def backfacing(self):
        return self.nodes.new('ShaderNodeNewGeometry').outputs['Backfacing']

    def finish(self, colour, glow=None):
        """Emits colour in the beauty pass. glow: the burning colour the glow pass shows, or None for black."""
        black = self.rgb('#000000')
        pass_colour = self.scale(glow, GLOW_SCALE) if glow is not None else black
        final = self.mix(self.state('Glow pass'), colour, pass_colour)
        e = self.nodes.new('ShaderNodeEmission')
        self.links.new(final, e.inputs['Color'])
        e.inputs['Strength'].default_value = 1.0
        self.links.new(e.outputs[0], self.out.inputs['Surface'])
        return self.mat


def plain(name, palette, **kw):
    s = Shading(name)
    return s.finish(s.toon(palette, **kw))


def outline_material():
    s = Shading('Contour (inverted hull)')
    # The hull's normals are flipped: its far side faces the camera and draws, its near side is see-through.
    emit = s.nodes.new('ShaderNodeEmission')
    colour = s.mix(s.state('Glow pass'), s.rgb(OUTLINE), s.rgb('#000000'))
    s.links.new(colour, emit.inputs['Color'])
    transparent = s.nodes.new('ShaderNodeBsdfTransparent')
    mix = s.nodes.new('ShaderNodeMixShader')
    s.links.new(s.backfacing(), mix.inputs['Fac'])
    s.links.new(emit.outputs[0], mix.inputs[1])
    s.links.new(transparent.outputs[0], mix.inputs[2])
    s.links.new(mix.outputs[0], s.out.inputs['Surface'])
    return s.mat


PARTS = {}      # name -> object
INFO = {}       # name -> dict(bone, material, contour, chamfer, occluder)


def new_object(name, verts, faces, bone, material, contour=True, chamfer=0.006, occluder=False, flat=True):
    name = bone+' | '+name
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    mesh.validate()
    # A closed part faces outward whatever order its rings ran in; an open plate keeps the front its rows give it.
    bm = bmesh.new()
    bm.from_mesh(mesh)
    if all(len(e.link_faces) == 2 for e in bm.edges):
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    for poly in mesh.polygons:
        poly.use_smooth = not flat
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    name = obj.name
    obj.data.materials.append(MATERIALS[material])
    PARTS[name] = obj
    INFO[name] = dict(bone=bone, material=material, contour=contour, chamfer=chamfer, occluder=occluder)
    return obj


def loft(name, rings, bone, material, closed=True, cap_start=False, cap_end=False, **kw):
    """Quads between consecutive rings (each a list of points, same length, counter-clockwise seen from the side the
    normals face). Caps fan to the ring's centre."""
    n = len(rings[0])
    m = len(rings)
    verts = [p for ring in rings for p in ring]
    faces = []
    cols = n if closed else n - 1
    for j in range(m - 1):
        for i in range(cols):
            i1 = (i + 1) % n
            faces.append((j * n + i, j * n + i1, (j + 1) * n + i1, (j + 1) * n + i))
    for cap, j, flip in [(cap_start, 0, True), (cap_end, m - 1, False)]:
        if not cap:
            continue
        centre = sum(rings[j], Vector()) / n
        verts.append(centre)
        c = len(verts) - 1
        for i in range(cols):
            i1 = (i + 1) % n
            face = (j * n + i, j * n + i1, c)
            faces.append(tuple(reversed(face)) if flip else face)
    return new_object(name, verts, faces, bone, material, **kw)


def ellipsoid(name, centre, radii, bone, material, rings=6, segments=10, axes=None, lower=-1.0, upper=1.0, **kw):
    """A faceted ellipsoid (or a band of one, lower..upper in latitude sine), optionally on its own axes."""
    ax = axes or (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)))
    verts, faces = [], []
    lats = [math.asin(lerp(lower, upper, j / rings)) for j in range(rings + 1)]
    for lat in lats:
        for i in range(segments):
            lon = 2 * math.pi * i / segments
            p = (ax[0] * (radii[0] * math.cos(lat) * math.cos(lon)) + ax[1] * (radii[1] * math.cos(lat) * math.sin(lon))
                 + ax[2] * (radii[2] * math.sin(lat)))
            verts.append(Vector(centre) + p)
    for j in range(rings):
        for i in range(segments):
            i1 = (i + 1) % segments
            faces.append((j * segments + i, j * segments + i1, (j + 1) * segments + i1, (j + 1) * segments + i))
    for cap, j, flip, pole in [(lower > -0.999, 0, True, None), (upper < 0.999, rings, False, None)]:
        if not cap:
            continue
        ring = verts[j * segments:(j + 1) * segments]
        verts.append(sum(ring, Vector()) / segments)
        c = len(verts) - 1
        for i in range(segments):
            i1 = (i + 1) % segments
            face = (j * segments + i, j * segments + i1, c)
            faces.append(tuple(reversed(face)) if flip else face)
    if lower <= -0.999:
        verts.append(Vector(centre) - ax[2] * radii[2])
        c = len(verts) - 1
        for i in range(segments):
            faces.append((c, (i + 1) % segments, i))
    if upper >= 0.999:
        verts.append(Vector(centre) + ax[2] * radii[2])
        c = len(verts) - 1
        for i in range(segments):
            faces.append((c, rings * segments + i, rings * segments + (i + 1) % segments))
    return new_object(name, verts, faces, bone, material, **kw)


def box(name, centre, size, bone, material, axes=None, taper=1.0, **kw):
    """A box on its own axes (x, y, z unit vectors), size the full extents; taper scales the +z face."""
    ax = axes or (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)))
    hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
    verts = []
    for sz in (-1, 1):
        t = taper if sz > 0 else 1.0
        for sy, sx in ((-1, -1), (-1, 1), (1, 1), (1, -1)):
            verts.append(Vector(centre) + ax[0] * (sx * hx * t) + ax[1] * (sy * hy * t) + ax[2] * (sz * hz))
    faces = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    return new_object(name, verts, faces, bone, material, **kw)


def tube(name, path, radii, bone, material, count=8, cap_start=True, cap_end=True, twist_ref=Vector((0, -1, 0)), **kw):
    """A tube along a polyline with a radius per point (r or (rx, ry)); its frames are transported to stay untwisted."""
    rings = []
    prev_normal = None
    for k, p in enumerate(path):
        tangent = (path[min(k + 1, len(path) - 1)] - path[max(k - 1, 0)]).normalized()
        if prev_normal is None:
            normal = (twist_ref - tangent * twist_ref.dot(tangent))
            if normal.length < 1e-6:
                normal = Vector((1, 0, 0)) - tangent * tangent.x
            normal.normalize()
        else:
            normal = (prev_normal - tangent * prev_normal.dot(tangent)).normalized()
        prev_normal = normal
        binormal = tangent.cross(normal)
        r = radii[k]
        rx, ry = (r, r) if isinstance(r, (int, float)) else r
        rings.append([p + normal * (rx * math.cos(2 * math.pi * i / count)) + binormal * (ry * math.sin(2 * math.pi * i / count))
                      for i in range(count)])
    return loft(name, rings, bone, material, closed=True, cap_start=cap_start, cap_end=cap_end, **kw)


def torus(name, centre, axes, radii, wire, bone, material, count=14, wire_count=6, arc=(0.0, 2 * math.pi), **kw):
    """A ring of wire: centre, axes (u, v, normal), radii (ru, rv) of its path, wire radius; arc for a broken link."""
    u, v, nrm = axes
    a0, a1 = arc
    closed = abs(a1 - a0 - 2 * math.pi) < 1e-6
    steps = count if closed else count - 1
    path = []
    for i in range(count if closed else count):
        a = a0 + (a1 - a0) * i / steps
        path.append(Vector(centre) + u * (radii[0] * math.cos(a)) + v * (radii[1] * math.sin(a)))
    rings = []
    for i, p in enumerate(path):
        a = a0 + (a1 - a0) * i / steps
        tangent = (-u * (radii[0] * math.sin(a)) + v * (radii[1] * math.cos(a))).normalized()
        out = (p - Vector(centre)).normalized()
        out = (out - tangent * out.dot(tangent)).normalized()
        rings.append([p + out * (wire * math.cos(2 * math.pi * k / wire_count)) + nrm * (wire * math.sin(2 * math.pi * k / wire_count))
                      for k in range(wire_count)])
    if closed:
        n = wire_count
        verts = [p for ring in rings for p in ring]
        faces = []
        m = len(rings)
        for j in range(m):
            j1 = (j + 1) % m
            for i in range(n):
                i1 = (i + 1) % n
                faces.append((j * n + i, j * n + i1, j1 * n + i1, j1 * n + i))
        return new_object(name, verts, faces, bone, material, **kw)
    return loft(name, rings, bone, material, closed=True, cap_start=True, cap_end=True, **kw)

V=Vector
X,Y,Z=V((1,0,0)),V((0,1,0)),V((0,0,1))
pi=math.pi
B='case'
def bead(b,n,m,c,r,outline=False,**kw):
    return ellipsoid(n,c,(r,r,r) if isinstance(r,(int,float)) else r,b,m,contour=outline,chamfer=0,**kw)

def line(b,n,m,pts,r,outline=False,k=9,**kw):
    return tube(n,[V(p) for p in pts],([r]*len(pts) if isinstance(r,(int,float)) else r),b,m,
                count=k,contour=outline,chamfer=0,**kw)

def shaft(b,n,m,a,d,profile,outline=True,k=12,**kw):
    return line(b,n,m,[V(a)+V(d)*t for t,r in profile],[r for t,r in profile],outline,k,**kw)

def band(b,n,m,c,d,r,w,outline=False):
    return shaft(b,n,m,c,d,[(-w*.5,r*.91),(-w*.28,r),(w*.28,r),(w*.5,r*.91)],outline,16)

def tile(b,n,m,c,size,outline=False,cut=.007,**kw):
    return box(n,c,size,b,m,contour=outline,chamfer=cut,**kw)

from math import sin,cos,radians as rad
T=Matrix.Translation
def rot(axis,degrees):return Matrix.Rotation(rad(degrees),4,axis)
def finish_modifiers(obj):
    info = INFO[obj.name]
    if info['chamfer'] > 0:
        bev = obj.modifiers.new('Chamfer', 'BEVEL')
        bev.width = info['chamfer']
        bev.segments = 1
        bev.limit_method = 'ANGLE'
        bev.angle_limit = math.radians(28)
        bev.harden_normals = False
    if info['contour']:
        obj.data.materials.append(MATERIALS['outline'])
        hull = obj.modifiers.new('Contour', 'SOLIDIFY')
        hull.thickness = CONTOUR
        hull.offset = 1.0
        hull.use_flip_normals = True
        hull.use_rim = False
        hull.use_even_offset = False
        hull.use_quality_normals = False
        hull.material_offset = 1


def facet_attribute(obj, seed):
    """A deterministic random value per face, so each plane is painted a little lighter or darker than the next."""
    mesh = obj.data
    attr = mesh.attributes.new('facet', 'FLOAT', 'FACE')
    for i in range(len(mesh.polygons)):
        h = math.sin((i + 1) * 12.9898 + seed * 78.233) * 43758.5453
        attr.data[i].value = .5 if INFO[obj.name]['material']=='walnut' else h - math.floor(h)


camera_data = bpy.data.cameras.new('Game view: orthographic, 30 degrees down, looking north')
camera_data.type = 'ORTHO'
camera_data.sensor_fit = 'AUTO'
camera_data.clip_start = 0.1
camera_data.clip_end = 100
camera = bpy.data.objects.new('Camera', camera_data)
collection.objects.link(camera)
scene.camera = camera
camera.rotation_euler = (math.pi / 2 - ELEVATION, 0, 0)


def frame_camera(canvas, pivot):
    """The render canvas in final texels and where the floor origin lands on it, at PPU texels a unit: the body's frames
    on CANVAS_PX. The pivot stays on a texel corner."""
    scene.render.resolution_x = canvas[0] * SS
    scene.render.resolution_y = canvas[1] * SS
    camera_data.ortho_scale = max(canvas) / PPU
    # The canvas centre sits this far from the floor origin, so the origin lands on the pivot.
    centre = ((canvas[0] / 2 - pivot[0]) / PPU) * RIGHT + ((canvas[1] / 2 - pivot[1]) / PPU) * UP
    camera.location = centre - FORWARD * 20


OUTLINE='#120D14'
CONTOUR=.009
MATERIALS={'outline':outline_material()}
PALETTES={}
for name,colors,spec in [
 ('umber','594c42 3a322c 29201f 170f15',0),
 ('ashlar','695a4a 493c31 302724 1b141b',0),
 ('iron','494046 2f292b 1e1920 100e13',.035),
 ('ivory','c2b6a1 a89f90 827367 55463b',.014),
 ('marble','cfc4b0 bdb29f 9a8c7c 6b5a4c',.014),
 ('brass','d8b66f ab8043 714f2b 3e291d',.084),
 ('bronze','a07a45 6b4e2e 45301f 281b17',.065),
 ('bell','daac5e ac7733 805026 482b19',.125),
 ('rim','e1bf78 c69a54 8f6232 50321d',.125),
 ('basalt','424456 2b2c3a 1e1e2b 14141e',.009),
 ('slate','515368 393b4c 242433 171724',.012),
 ('silver','b5bbce 858da9 555872 2c2d40',.061),
 ('navy','363e61 252b49 161c34 0b1022',.018),
 ('indigo','313858 20253d 141a30 0b0f1b',.018),
 ('gold','b9985d 927039 624328 38231b',.086),
 ('glass','4b6177 233347 101826 060814',.13),
 ('void','171622 100f18 080910 05060d',0)]:
    PALETTES[name]=colors.split()
    MATERIALS[name]=plain(name,name,spec=spec,glint=spec*.48,rim=.087 if spec>.03 else .026,ember=0,
                           spec_color='#ffedc9' if name not in ('glass','silver') else '#c6e3ff')
for n,c in dict(flame='ffc25e',coal='b36c27',wick='ffdf8a',outer='af7635',inner='e9b857',sun='ffe8a3',
                gleam='fff6dc',inlayA='8a6a3c',inlayB='7c829a').items():
    s=Shading(n)
    MATERIALS[n]=s.finish(s.rgb(c))
B='stationary'
def block(m,c,size,bv=.025,edge=False,**kw):
    return tile(B,m,m,c,size,edge,bv,**kw)
def rod(m,p,q,r,k=16,edge=False):
    return line(B,m,m,[p,q],r,edge,k)
def lathe(m,c,prof,d=Z,k=48,edge=False):
    return shaft(B,m,m,c,d,prof,edge,k)
def disc(m,c,r,h,d=Z,k=48,edge=False):
    return lathe(m,c,[(-h/2,r),(h/2,r)],d,k,edge)
def ball(m,c,r):
    return bead(B,m,m,c,r,segments=16,rings=8)
def wire(m,pts,r,k=8):
    return line(B,m,m,pts,r,False,k)
def loop(m,c,r,w,u=X,v=Y,count=72,arc=(0,2*pi)):
    return torus(m,c,(u,v,u.cross(v)),(r,r) if isinstance(r,(int,float)) else r,w,B,m,count=count,wire_count=8,arc=arc,contour=False,chamfer=0)
def polar(r,a,z):return V((r*cos(a),r*sin(a),z))
def prism(m,poly,origin,u,v,thick,bv=.01):
    normal=u.cross(v)
    pts=[V(origin)+u*x+v*y for x,y in poly]
    n=len(pts)
    return new_object(m,pts+[p+normal*thick for p in pts],[tuple(range(n)),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],B,m,False,bv)
def wedge(m,c,ri,ro,a,b,h,u=X,v=Y,bv=.008,num=5):
    return prism(m,[(r*cos(t),r*sin(t)) for r,A,D in [(ro,a,b),(ri,b,a)] for t in [A+(D-A)*i/num for i in range(num+1)]],c,u,v,h,bv)
def wheel(c,r,N,m='brass',spokes=6,inner=.60):
    c=V(c)
    disc('iron',c,r*.275,r*.17,Y)
    for i in range(N):
        a=2*pi*i/N
        wedge(m,c-Y*.04,r*.79,r,a-.79/N,a+.79/N,.105,X,Z,.012,2)
    wedge(m,c-Y*.06,r*inner,r*.837,0,2*pi-.0004,.11,X,Z,.009,72)
    for i in range(spokes):
        a=2*pi*i/spokes
        u=X*cos(a)+Z*sin(a)
        block(m,c+u*(r*.39)-Y*.093,(r*.59,.1,r*.095),.009,axes=(u,Y,u.cross(Y)))
    disc(m,c-Y*.115,r*.24,.13,Y,32)
    disc('bronze',c-Y*.194,r*.14,.09,Y,8)
    disc('brass',c-Y*.242,r*.077,.03,Y,8)

def bell():
    global B
    B='dais'
    for j,(r,z,h,num) in enumerate([(5.46,0,.15,32),(4.82,.15,.17,28)]):
        disc('iron',(0,0,z+.045),r-.018,.09,Z,128)
        for i in range(num):
            a=(i+j*.5)*2*pi/num
            wedge('ashlar' if (i*7)%11<3 else 'umber',(0,0,z+.04),r-.85,r,a+.0016,a+2*pi/num-.0016,h-.04,bv=.015)
        loop('bronze',(0,0,z+.06),r-.012,.027,count=144)
        loop('brass',(0,0,z+h-.014),r-.032,.031,count=144)
        disc('umber',(0,0,z+h*.5-.006*j),r-.83,h,Z,128)
        if j:disc('umber',(0,0,.314),3.93,.01,Z,128)
    for r,m,w in [(3.97,'bronze',.04),(3.83,'brass',.016),(2.92,'bronze',.026),(2.83,'iron',.017)]:
        loop(m,(0,0,.317),r,w,count=120)
    for i in range(18):
        a=2*pi*i/18
        wedge('brass' if i%2==0 else 'bronze',(0,0,.149),4.97,5.31,a-.009,a+.009,.011,bv=.002,num=1)
    B='belfry'
    for s in [-1,1]:
        x=s*3.54
        for z,w,d,h,m in [(.395,1.07,3.22,.15,'iron'),(.50,.98,3.13,.08,'bronze'),(.61,.83,2.99,.17,'iron')]:
            block(m,(x,0,z),(w,d,h),.035)
        for q in [-1,1]:
            a=V((x,q*1.09,.63)); b=V((s*3.32,0,2.98))
            u=(b-a).normalized(); v=u.cross(X).normalized(); ex=v.cross(u)
            block('iron',(a+b)/2,(.66,.56,(b-a).length),.055,True,axes=(ex,v,u),taper=.78)
            for t in [.105,.63,.92]:
                block('bronze',a.lerp(b,t),(.73-t*.11,.65-t*.095,.15),.023,axes=(ex,v,u))
            for e in [-1,1]:
                rod('bronze',a+e*ex*.275+q*v*.24,b+e*ex*.225+q*v*.20,.036,8)
            block('bronze',a+Y*q*.28+Z*.07,(.57,.21,.36),.04)
            disc('brass',a+Y*q*.399+Z*.09,.10,.065,Y,8)
        block('iron',(s*3.32,0,2.92),(.85,.85,.70),.074,True)
        block('bronze',(s*3.32,0,3.255),(.88,.87,.11),.036)
        for m,y,r in [('bronze',-.435,.296),('brass',-.49,.208),('iron',-.54,.125)]:
            disc(m,(s*3.32,y,2.94),r,.09,Y,10)
        rod('bronze',(s*1.04,0,2.97),(s*3.94,0,2.97),.183,20)
        for t in [1.48,2.72,3.86]:disc('brass',(s*t,0,2.97),.238,.105,X,18)
    B='cast'
    lathe('bell',(0,0,0),[(1.08,2.43),(1.17,2.46),(1.31,2.25),(1.50,2.04),(1.73,1.87),(2.05,1.70),(2.40,1.53),(2.57,1.44),(2.70,1.29),(2.79,1.04),(2.83,.64)],Z,72,True)
    for z,r,w,m in [(1.11,2.43,.055,'rim'),(1.256,2.33,.036,'bronze'),(1.34,2.22,.027,'rim'),(1.58,1.99,.023,'rim'),(1.69,1.912,.023,'bronze'),(2.17,1.653,.033,'bronze'),(2.24,1.619,.033,'rim'),(2.48,1.50,.043,'brass'),(2.57,1.45,.035,'rim')]:
        loop(m,(0,0,z),r,w)
    for i in range(18):
        a=2*pi*i/18-pi*.5
        pts=[polar(r,a+t,z) for t,z,r in [(0,2.13,1.68),(.115,1.92,1.78),(0,1.737,1.88),(-.115,1.92,1.78),(0,2.13,1.68)]]
        wire('bronze',pts,.022)
        ball('rim',polar(1.78,a,1.92),.052)
    for r,z,m in [(1.18,2.766,'brass'),(.94,2.82,'bronze'),(.82,2.856,'rim')]:
        disc(m,(0,0,z),r,.084,Z,48)
    block('bronze',(0,0,2.95),(2.54,.61,.27),.058,True)
    for x in [-.96,.96]:
        block('brass',(x,0,2.966),(.18,.674,.307),.025)
    disc('iron',(0,0,3.101),.56,.14,Z,36)
    for i in range(9):
        a=2*pi*i/9
        wedge('brass',(0,0,3.164),.37,.538,a-.088,a+.088,.064,num=2)
    disc('brass',(0,0,3.184),.42,.112,Z,40)
    disc('bronze',(0,0,3.245),.295,.066,Z,40)
    disc('rim',(0,0,3.29),.171,.075,Z,8)
    B='tongue'
    rod('iron',(0,0,2.66),(0,0,.627),.093)
    ball('bronze',(0,0,.641),.258)
    B='stationary'

def dome():
    global B
    # Low drum on a clipped plinth. The roof is elliptical in plan.
    plan=[(-5.96,-1.28),(-4.34,-2.94),(4.34,-2.94),(5.96,-1.28),(5.96,2.54),(-5.96,2.54)]
    for z,f,h,m in [(0,1,.135,'basalt'),(.132,.991,.049,'gold'),(.18,.98,.15,'slate')]:
        prism(m,[(x*f,y*f) for x,y in plan],(0,0,z),X,Y,h,.024)
    for z,rx,ry,h,m in [(.32,5.63,2.61,1.99,'basalt'),(.34,5.75,2.68,.15,'slate'),(.49,5.73,2.66,.05,'gold'),(2.04,5.73,2.65,.22,'indigo'),(2.15,5.8,2.68,.08,'gold')]:
        loft(m,[[V((rx*cos(i*pi/48),ry*sin(i*pi/48),t)) for i in range(96)] for t in (z,z+h)],B,m,True,True,True,contour=False,chamfer=.015)
    for s in (-1,1):
        for angle in (24,42,60,78):
            a=rad(angle)
            p=V((s*5.6*sin(a),-2.60*cos(a),0))
            normal=V((s*sin(a)/5.6,-cos(a)/2.6,0)).normalized()
            ax=(Z.cross(normal),-normal,Z)
            for h,d,w,z,m in [(1.68,.24,.31,1.24,'slate'),(.26,.34,.48,.56,'basalt'),(.105,.36,.48,.72,'gold'),(.20,.3,.46,1.97,'gold')]:
                block(m,p+Z*z,(w,d,h),.018,axes=ax)
            block('gold',p+normal*.14+Z*1.31,(.066,.048,.95),.01,axes=ax)
        for angle in (33,51,69):
            a=rad(angle)
            p=V((s*5.63*sin(a),-2.62*cos(a),1.30))
            normal=V((s*sin(a)/5.6,-cos(a)/2.6,0)).normalized()
            ax=(Z.cross(normal),-normal,Z)
            block('indigo',p,(.65,.10,1.29),.046,axes=ax)
            for m,r,h in [('gold',.232,.07),('glass',.18,.10),('silver',.086,.112)]:
                disc(m,p+normal*h,r,.048,normal,16)
    for r,z,m in [(1,2.28,'bronze'),(.978,2.37,'gold')]:
        loop(m,(0,0,z),(5.79*r,2.69*r),.078,count=128)
    def cap(a,t,f=1):
        return V((5.68*f*cos(a)*cos(t),2.60*f*sin(a)*cos(t),2.31+2.29*f*sin(t)))
    for j in range(16):
        a=2*pi*j/16
        rings=[[cap(a+i*pi/64,t*pi/40) for i in range(9)] for t in range(20)]
        loft('navy' if j%2==0 else 'indigo',rings,B,'navy' if j%2==0 else 'indigo',closed=False,contour=False,chamfer=0)
        wire('bronze',[cap(a,t*pi/40,1.006) for t in range(20)],.074)
        wire('gold',[cap(a,t*pi/40,1.028) for t in range(20)],.031)
    for r,h,z,m in [(.69,.116,4.59,'bronze'),(.585,.076,4.68,'gold'),(.47,.113,4.77,'indigo'),(.323,.092,4.85,'gold')]:
        disc(m,(0,0,z),r,h,Z,32)
    wire('gold',[(0,-1.42,4.30),(0,-2.18,4.65),(0,-2.761,5.04),(0,-2.778,4.89)],.071)
    block('gold',(0,-2.847,5.056),(.126,.089,.526),.021)
    # Recessed entrance and circular meridian instrument.
    block('basalt',(0,-2.46,1.30),(3.86,.536,2.14),.08)
    block('void',(0,-2.77,1.205),(2.93,.099,1.82),.015)
    for s in (-1,1):
        for w,z,h,m in [(.48,1.36,2.13,'slate'),(.6,.498,.346,'basalt'),(.638,.694,.072,'gold'),(.61,2.20,.18,'gold')]:
            block(m,(s*1.64,-2.66,z),(w,.502 if m=="slate" else .581,h),.026)
        block('gold',(s*1.64,-2.922,1.425),(.091,.045,1.27),.01)
        B='closed'
        block('indigo',(s*.698,-2.847,1.2),(1.37,.073,1.73),.018)
        for dx in [.056,.354,.697,1.036,1.316]:
            block('gold' if dx in (.056,1.316) else 'basalt',(s*dx,-2.898,1.195),(.071,.052,1.70),.01)
        for z in [.515,1.54]:
            block('gold',(s*.684,-2.926,z),(1.31,.056,.082),.012)
        loop('gold',(s*.29,-2.957,1.03),.119,.028,X,Z,24)
        B='open'
        block('gold',(s*1.33,-2.86,1.16),(.086,.13,1.62),.01)
        B='stationary'
    block('slate',(0,-2.81,.287),(3.18,.36,.174),.016)
    block('gold',(0,-2.97,.32),(3.21,.048,.061),.01)
    for m,r,y,depth in [('indigo',1.704,-2.56,.551),('gold',1.59,-2.697,.112),('basalt',1.48,-2.765,.10),('bronze',1.35,-2.834,.092),('outer',1.234,-2.884,.036),('sun',.73,-2.954,.015),('gleam',.40,-2.957,.014)]:
        disc(m,(0,y,3.274),r,depth,Y,96)
    for i in range(1,33):
        t=i/32
        h=t**.74
        name='Optic %02d'%i
        shade=Shading(name)
        MATERIALS[name]=shade.finish(shade.mix(h,shade.rgb('C68A3B'),shade.rgb('FFE8A3')))
        disc(name,(0,-2.903-.048*t,3.274),1.211-.497*t,.019,Y,80)
    loop('bronze',(0,-2.838,3.274),1.551,.108,X,Z,96)
    loop('gold',(0,-2.877,3.274),1.649,.055,X,Z,96)
    for r,w,m in [(1.66,.047,'gold'),(1.337,.045,'brass'),(1.07,.032,'gold'),(.70,.028,'outer')]:
        loop(m,(0,-2.923,3.274),r,w,X,Z,96)
    for i in range(12):
        a=(i+.5)*pi/6
        disc('brass',(1.499*cos(a),-2.966,3.274+1.499*sin(a)),.045,.083,Y,8)
    for x,z in [(3.35,.103),(.103,3.35)]:
        block('gold',(0,-2.968,3.274),(x,.037,z),.01)
    disc('bronze',(0,-2.977,3.274),.236,.035,Y,32)
    disc('brass',(0,-2.997,3.274),.16,.024,Y,8)

def pillar():
    # A short limestone pillar on square shoes, its capital nearly as wide as its foot, a recessed lantern in its south face.
    # The lead's proportions (docs/66 section 11): the delivered one, a small dark box on a wide tray, read as an open chest.
    for z,h,w,m in [(0,.16,2.88,'umber'),(.16,.13,2.72,'bronze'),(.29,.06,2.66,'brass'),(.35,.07,2.46,'marble'),
                    (1.17,.07,2.20,'bronze'),(1.24,.05,2.34,'brass'),(1.29,.15,2.52,'marble'),(1.44,.06,2.58,'brass'),(1.50,.04,2.46,'marble')]:
        block(m,(0,0,z+h/2),(w,w,h),.029)
    block('marble',(0,0,.80),(2.24,2.24,.80),.066,True,taper=.93)
    disc('bronze',(0,0,1.553),.80,.03,Z,48)
    disc('marble',(0,0,1.566),.70,.03,Z,48)
    disc('brass',(0,0,1.577),.30,.03,Z,32)
    for s in (-1,1):
        for t in (-1,1):
            block('brass',(s*1.12,t*1.12,1.51),(.30,.30,.10),.022)
    for m,y,w,h in [('bronze',-1.037,.60,.66),('iron',-1.084,.44,.558),('coal',-1.119,.31,.476),('flame',-1.153,.21,.401),('wick',-1.184,.09,.334)]:
        block(m,(0,y-.05,.80),(w,.119,h),.021)
    for z in [.50,1.10]:
        block('brass',(0,-1.17,z),(.60,.16,.076),.016)
def gate():
    global B
    block('umber',(0,.23,3.497),(5.926,.29,1.631),.026)
    # Radial voussoirs with a broad blind tympanum over the doorway.
    block('void',(0,.295,1.54),(5.94,.22,3.06),.02)
    prism('void',[(2.33*cos(i*pi/40),1.74+2.33*sin(i*pi/40)) for i in range(41)],(0,.3,0),X,Z,.18,0)
    for s in [-1,1]:
        for i in range(7):
            block('umber' if i%3 else 'ashlar',(s*2.941,0,.317+i*.62),(1.03,.785,.615),.038)
        for z,h,m,w in [(.14,.28,'umber',1.17),(.343,.122,'bronze',1.168),(1.88,.15,'bronze',1.12),(4.12,.135,'brass',1.105),(4.328,.33,'ashlar',1.17)]:
            block(m,(s*2.909,0,z),(w,.95,h),.031)
        block('bronze',(s*2.895,-.405,2.21),(.26,.105,3.47),.02)
        for z in [.622,1.88,3.84]:
            disc('brass',(s*2.895,-.467,z),.081,.049,Y,8)
        for i in range(3):
            block('ashlar',(s*2.25,-.018,.29+i*.557),(.555,.763,.55),.031)
        block('bronze',(s*2.214,-.054,1.688),(.68,.867,.154),.021)
        block('brass',(s*2.021,-.405,.856),(.081,.086,1.534),.011)
    for i in range(13):
        a=i*pi/13
        wedge('ashlar' if i%3==0 else 'umber',(0,.35,1.73),1.95,2.465,a+.003,a+pi/13-.003,.655,X,Z,.028,4)
    for r,m in [(1.964,'brass'),(2.418,'bronze')]:
        loop(m,(0,-.331,1.73),r,.042,X,Z,72,(0,pi))
    for s in [-1,1]:
        for i in range(3):
            block('umber',(s*(.482+i*.944),0,4.286),(.943,.629,.51),.034)
    block('bronze',(0,0,4.542),(5.97,.78,.096),.025)
    for x in [-2.54,2.54]:wheel((x,-.157,3.04),.465,9,'bronze',5)
    # Two retracting grilles and the short raised ends in the open frame.
    for state in ['closed','open']:
        B=state
        for s in [-1,1]:
            for i in range(6):
                x=s*(.114+.324*i)
                top=1.77+math.sqrt(1.958**2-x*x)
                low=.125 if state=='closed' else top-.30
                block('iron',(x,-.137,(low+top)/2),(.14,.173,top-low),.018)
                block('bronze',(x-.034,-.224,(low+top)/2),(.029,.022,top-low),.005)
                lathe('brass',(x,-.147,low),[(-.105,.011),(.048,.094),(.113,.093)],Z,4)
            if state=='closed':
                for z in [.32,1.11,2.06]:
                    block('bronze',(s*.971,-.254,z),(1.91,.088,.14),.014)
                    for i in range(6):disc('brass',(s*(.114+.324*i),-.31,z),.039,.031,Y,8)
                block('bronze',(s*.092,-.292,1.175),(.124,.09,2.33),.012)
    B='stationary'
    disc('iron',(0,.054,3.293),1.097,.216,Y,64)
    wheel((0,-.361,3.293),1.114,18,'brass',8,.666)
    for s in [-1,1]:
        block('iron',(s*1.374,-.143,2.55),(.713,.177,.173),.026)
        disc('brass',(s*1.529,-.254,2.55),.088,.092,Y,8)

def scope():
    for a in [pi*.5,pi*7/6,pi*11/6]:
        f=polar(.964,a,.04)
        p=polar(.125,a,.966)
        rod('bronze',f,p,(.042,.083),10,True)
        rod('gold',f.lerp(p,.15),f.lerp(p,.26),.064,10)
        disc('gold',f,.088,.077,Z,8)
        rod('bronze',f.lerp(p,.42),(0,0,.546),.027,8)
    lathe('gold',(0,0,0),[(.48,.079),(.54,.108),(.648,.076),(.888,.075),(.98,.192),(1.08,.183)],Z,16)
    block('bronze',(0,0,1.114),(.325,.20,.233),.032)
    rod('gold',(-.285,0,1.177),(.285,0,1.177),.087)
    c=V((0,0,1.294))
    d=V((0,-.914,.405)).normalized()
    lathe('gold',c,[(-1.01,.073),(-.81,.076),(-.808,.112),(-.498,.122),(-.49,.148),(.005,.175),(.038,.201),(.789,.225),(.82,.266),(.991,.268)],d,24,True)
    for t,r in [(-.975,.11),(-.788,.14),(-.485,.164),(-.143,.195),(.08,.219),(.793,.268),(.970,.285)]:
        disc('brass' if t<0 or t>.77 else 'bronze',c+d*t,r,.056,d,24)
    disc('indigo',c+d*1.006,.224,.036,d,32)
    disc('glass',c+d*1.03,.187,.026,d,32)
    ball('silver',c+d*1.049+X*.057+Z*.076,.029)
    loop('gold',c+d*1.022,.234,.022,X,d.cross(X),40)
def armillary():
    lathe('basalt',(0,0,0),[(0,.815),(.086,.815),(.141,.69),(.21,.64),(.26,.48)],Z,16,True)
    for r,z,m in [(.758,.10,'gold'),(.531,.239,'bronze'),(.261,.31,'gold')]:
        disc(m,(0,0,z),r,.053,Z,24)
    disc("bronze",(0,0,.32),.16,.21,Z,16)
    c=Z*.981
    u=V((.426,0,.905)).normalized()
    p=u.cross(Y)
    loop('gold',c,.762,.052,X,Z)
    loop('brass',c,.668,.031,u,Y)
    loop('gold',c,.67,.051,p,Y)
    loop('gold',c,.558,.028,X,V((0,.735,-.678)))
    rod('gold',c-u*.776,c+u*.795,.028)
    ball('brass',c,.146)
    for s in [-1,1]:
        ball('gold',c+u*s*.81,.064)
        ball('silver',c+Y*s*.54,.052)
    for i in range(16):
        a=i*pi/8
        ball('brass',c+X*.76*cos(a)+Z*.76*sin(a),.062)


def mouth(y,z,r,is_stone):
    # The fire is geometry inside a dark recess. No emissive halo.
    c=V((0,y,z))
    profile=[(-r,-.43),(r,-.43)]+[(r*cos(i*pi/24),r*sin(i*pi/24)) for i in range(25)]
    prism('void',profile,c,X,Z,.059,.004)
    for i in range(9):
        a=pi*i/9
        wedge(('slate' if i%2 else 'basalt') if is_stone else 'bronze',c,r,r+.205,a+.008,a+pi/9-.008,.144,X,Z,.018,3)
    for s in [-1,1]:
        block('slate' if is_stone else 'bronze',c+X*s*(r+.102)-Z*.213-Y*.072,(.206,.145,.47),.014)
    for i,(x,h) in enumerate([(-.77,.36),(-.57,.62),(-.29,.82),(-.1,.56),(.14,1.035),(.42,.76),(.62,.5),(.79,.31)]):
        for j,m in enumerate(['coal','flame','wick']):
            w=r*(.22-.056*j)
            high=h*(1-j*.32)
            poly=[(-w,0),(w,0),(w*.88,high*.32),(.41*w,high*.58),(.56*w,high*.87),(.93*w,high),(-.21*w,high*.74),(-.77*w,high*.61),(-w,high*.21)]
            prism(m,poly,c+X*r*x-Y*(.065+.009*j)-Z*.399,X,Z,.006,0)
    block('iron',c-Y*.114-Z*.312,(r*2,.087,.088),.01)
    if not is_stone:
        for i in range(-3,4):
            x=i*r*.247
            h=math.sqrt(r*r-x*x)
            block('iron',c+X*x+Z*(h*.5-.18)-Y*.14,(.083,.047,h+.36),.009)
    block('bronze' if not is_stone else 'slate',c-Y*.082-Z*.456,(2*r+.54,.422,.123),.023)
def furnace():
    block('umber',(0,0,.113),(2.75,2.63,.226),.047)
    block('bronze',(0,0,.237),(2.63,2.53,.099),.025)
    block('iron',(0,0,.77),(2.56,2.44,.97),.072,True)
    # Segmented arched boiler cover.
    c=V((0,1.17,1.128))
    for i in range(9):
        a=i*pi/9
        wedge('iron' if i%3 else 'umber',c,.354,1.196,a+.003,a+pi/9-.003,2.35,X,Z,.017,4)
    for y in [-1.188,-.88,.785,1.049]:
        wedge('bronze',(0,y,1.128),1.174,1.24,0,pi,.104,X,Z,.012,32)
    for s in [-1,1]:
        for x in [-.989,.989]:
            block('bronze',(x,s*1.198,.816),(.16,.11,1.14),.013)
        for y in [-.911,.827]:
            block('bronze',(s*1.28,y,.827),(.11,.156,1.116),.015)
            for z in [.48,1.092]:disc('brass',(s*1.352,y,z),.056,.049,X,8)
    mouth(-1.255,.911,.702,False)
    # Offset bent smoke pipe with two collars and an open top.
    pts=[(-.44,.12,1.91),(-.44,.12,2.121),(-.52,.12,2.242),(-.70,.12,2.323),(-1.21,.12,2.323),(-1.349,.12,2.396),(-1.398,.12,2.5),(-1.398,.12,2.747)]
    wire('iron',pts,.187,16)
    for x in [-.794,-1.163]:disc('gold',(x,.12,2.323),.213,.094,X,16)
    disc('bronze',(-1.398,.12,2.717),.216,.096,Z,16)
    disc('void',(-1.398,.12,2.771),.141,.018,Z,16)
def hearth():
    # Both hearth and anvil face southeast. Offsetting the centres keeps the approach clear.
    global B
    B='stove'
    for z,h,sz,m in [(0,.22,2.756,'basalt'),(.22,.10,2.65,'silver'),(.32,1.335,2.56,'basalt')]:
        block(m,(0,0,z+h/2),(sz,1.826,h),.052)
    for i in range(3):
        block('slate' if i==1 else 'basalt',(0,0,1.38+.213*i),(2.68-.356*i,1.937-.256*i,.257),.048)
    block('basalt',(0,0,1.93),(1.32,1.082,.33),.026)
    block('gold',(0,0,2.086),(1.45,1.265,.078),.016)
    block('slate',(0,0,2.20),(1.55,1.334,.19),.033)
    block('void',(0,0,2.292),(1.115,.83,.042),.027)
    for s in (-1,1):
        for i in range(4):
            block('slate' if i%2 else 'basalt',(s*1.129,-.661,.421+i*.328),(.355,.873,.317),.027)
        block('gold',(s*1.125,-.69,1.08),(.39,.886,.064),.01)
    mouth(-.969,.867,.699,True)
    B='anvil'
    block('basalt',(0,0,.113),(1.254,.807,.226),.03)
    for z,w,h,m in [(.215,1.076,.15,'gold'),(.361,.828,.257,'basalt'),(.598,1.118,.099,'silver')]:
        block(m,(0,0,z+h/2),(w,.657,h),.022)
    block('slate',(0,0,.801),(1.279,.61,.261),.023)
    rod('silver',(-.61,0,.842),(-1.092,0,.91),(.201,.035),8)
    block('silver',(.098,0,.946),(1.101,.652,.093),.023)
    B='stationary'

def stripe(mat,points,width,closed=False):
    # Planar strips in world units, projected straight down by the inlay camera.
    pts=[V((x,y,0)) for x,y in points]
    vertices=[];faces=[]
    for i,p in enumerate(pts):
        a=pts[i-1] if i or closed else pts[i]
        b=pts[(i+1)%len(pts)] if i<len(pts)-1 or closed else pts[i]
        n=Z.cross(b-a).normalized()*(width*.5)
        vertices.extend([p+n,p-n])
    for i in range(len(pts) if closed else len(pts)-1):
        j=(i+1)%len(pts)
        faces.append((2*i,2*i+1,2*j+1,2*j))
    new_object('inlay',vertices,faces,B,mat,False,0)
def orbit(m,x,y,r,w,a=0,b=2*pi):
    n=max(36,int(r*72))
    closed=(a==0 and b==2*pi)
    stripe(m,[(x+r*cos(a+(b-a)*i/n),y+r*sin(a+(b-a)*i/n)) for i in range(n+int(not closed))],w,closed)
def choir_mark():
    m='inlayA'
    orbit(m,0,0,6.1,.088)
    orbit(m,0,0,7.2,.103)
    for i in range(9):
        a=pi/2+2*pi*i/9
        stripe(m,[(r*cos(a),r*sin(a)) for r in (6.42,6.89)],.112)
def sky_mark():
    m='inlayB'
    centers=[]
    for r,angles in [(3.12,[-34,0,34]),(6.59,[-46,0,46]),(10.41,[-41,-21,0,21,41])]:
        end=math.acos(.198/r) if r<9 else rad(67)
        start=-pi/2-end
        for angle in angles:
            t=rad(angle)-pi/2
            gap=(.297 if not angle else .168)/r
            a,b=start,t-gap
            steps=max(8,round((b-a)*r*12))
            stripe(m,[(r*cos(a+(b-a)*q/steps),6+r*sin(a+(b-a)*q/steps)) for q in range(steps+1)],.077)
            start=t+gap
        b=-pi/2+end
        stripe(m,[(r*cos(start+(b-start)*q/64),6+r*sin(start+(b-start)*q/64)) for q in range(65)],.077)
        for a in angles:
            centers.append((r*sin(rad(a)),6-r*cos(rad(a)),.297 if not a else .168))
    for a,b in [(-5.8,-4.707),(-4.113,-.887),(-.293,2.583),(3.177,5.8)]:stripe(m,[(0,a),(0,b)],.084)
    for x,y,r in centers:orbit(m,x,y,r,.081)
    for s in [-1,1]:
        x=s*6.45;y=-.718
        poly=[]
        for i in range(16):
            a=i*pi/8;r=.838 if i%4==0 else .494 if i%2==0 else .232
            poly.append((x+r*cos(a),y+r*sin(a)))
        stripe(m,poly,.076,True)
        orbit(m,x,y,.09,.065)
OTHERS={'choir-pillar':pillar,'choir-forge':furnace,'choir-gate':gate,'observatory-telescope':scope,
        'observatory-armillary':armillary,'observatory-forge':hearth,'choir-inlay':choir_mark,'observatory-inlay':sky_mark}


# OTHER MODELS

def bake_occlusion():

    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    verts, polys = [], []
    for name, obj in PARTS.items():
        if INFO[name]['material'] in ('void','flame','inner','sun'):
            continue
        ev = obj.evaluated_get(deps)
        mesh = ev.to_mesh()
        base = len(verts)
        verts.extend([v.co.copy() for v in mesh.vertices])
        polys.extend([[base + i for i in p.vertices] for p in mesh.polygons])
        ev.to_mesh_clear()
    tree = BVHTree.FromPolygons(verts, polys, all_triangles=False, epsilon=0.0)
    dirs = []
    count = 5 if DRAFT else 13
    for i in range(count):
        zc = 1 - (i + 0.5) / count
        r = math.sqrt(max(0.0, 1 - zc * zc))
        a = i * 2.399963
        dirs.append(Vector((r * math.cos(a), r * math.sin(a), zc)))
    reach = 0.23
    norm = sum(d.z for d in dirs)
    for name, obj in PARTS.items():
        ev = obj.evaluated_get(deps)
        mesh = ev.to_mesh()
        values = []
        for v in mesh.vertices:
            n = v.normal.normalized()
            t = n.orthogonal().normalized()
            b = n.cross(t)
            origin = v.co + n * 0.005
            occluded = 0.0
            for d in dirs:
                ray = t * d.x + b * d.y + n * d.z
                hit = tree.ray_cast(origin, ray, reach)
                if hit[0] is not None:
                    occluded += (1 - hit[3] / reach) * d.z
            values.append(occluded)
        ev.to_mesh_clear()
        attr = obj.data.color_attributes.new('occlusion', 'FLOAT_COLOR', 'POINT')
        for i, o in enumerate(values):
            open_ = max(0.0, 1 - 0.62 * o / norm)
            attr.data[i].color = (open_, open_, open_, 1.0)

MODEL={'choir-bell':bell,'observatory-dome':dome}
if not FIRST:MODEL.update(OTHERS)
scene.render.use_persistent_data=True
scene.render.use_file_extension=True
scene.render.fps=24
scene.render.dither_intensity=0
scene.frame_start=1
scene.frame_end=25
# Fixed world-space key for all orientations.
if not DRAFT and '--cpu' not in sys.argv:
    try:
        prefs=bpy.context.preferences.addons['cycles'].preferences
        prefs.compute_device_type='CUDA'
        prefs.refresh_devices()
        for dev in prefs.devices: dev.use=dev.type=='CUDA'
        if any(d.use for d in prefs.devices): scene.cycles.device='GPU'
    except Exception as e:print('CPU fallback',e)
rootlist=[]
positions=[(-8,0),(8,0),(-15,14),(-10,14),(-3,14),(3,14),(7,14),(13,14),(-11,-19),(10,-19)]
def render(st):
    print('Drawing',st,flush=True)
    scene.render.filepath=str(OUT/(st+'.png'))
    bpy.ops.render.render(write_still=True)

for idx,k in enumerate(KEYS):
    w,d,limit,cap,canvas,pivot=SPEC[k]
    collection=bpy.data.collections.new(k)
    scene.collection.children.link(collection)
    root=bpy.data.objects.new(k,None)
    collection.objects.link(root)
    rootlist.append(root)
    flat=k.endswith('inlay')
    root.scale=(1,1,1 if flat else HEIGHT*(.97 if k.endswith("dome") else 1))
    root['footprint_xy']=[w,d]
    PARTS.clear();INFO.clear()
    MODEL[k]()
    if not flat:bake_occlusion()
    rig={}
    for i,(name,obj) in enumerate(PARTS.items()):
        group=INFO[name]['bone']
        if group not in rig:
            r=bpy.data.objects.new(k+' / '+group,None)
            collection.objects.link(r)
            r.parent=root
            if group in ('cast','tongue'):r.location.z=2.97
            rig[group]=r
        obj.parent=rig[group]
        obj.location=-rig[group].location
        if k=='choir-bell' and group!='dais':obj.location.y-=.30
        if not flat:
            facet_attribute(obj,i)
            finish_modifiers(obj)
    if k.endswith("dome"):root.scale.y=.989
    if k=='choir-pillar':root.scale.z*=.83
    if k=='choir-gate':root.scale=(.993,.786,HEIGHT*.966)
    if k=='observatory-armillary':root.scale.z*=.913
    if k=='observatory-telescope':root.scale=(.905,.905,HEIGHT*.922)
    if k=='choir-forge':root.scale=(.961,.961,HEIGHT*.703)
    if k=='observatory-forge':
        root.scale.z*=.753
        for grp,p in [('stove',(-.169,.802,0)),('anvil',(.241,-1.644,0))]:
            rig[grp].location=rot('Z',-40)@V(p)
    camera.rotation_euler.x=0 if flat else pi/2-ELEVATION
    PPU=64 if flat else 128
    frame_camera(canvas,pivot)
    if flat:camera.location=(0,0,20)
    if k.endswith('forge'):root.rotation_euler.z=rad(40)
    def select(v):
        for name,obj in PARTS.items():
            g=INFO[name]['bone']
            obj.hide_render=(g in ('closed','open') and g!=v) or (k=='choir-bell' and ((g in ('cast','tongue'))==(v=='static')))
        if k=='choir-bell' and v!='static':
            rig['cast'].rotation_euler.y=rad(ANGLES[v])
            rig['tongue'].rotation_euler.y=rad(ANGLES[v]*.69)
        if k.endswith('telescope'): root.rotation_euler.z=rad(58 if v=='west' else -58)
        bpy.context.view_layer.update()
    if not SELECT or k in SELECT:
        if k=='choir-bell':
            select('static')
            render('bell-static')
        for v in variants(k):
            select(v)
            points=[]
            for name,obj in PARTS.items():
                if INFO[name]['bone'] in ('closed','open') and INFO[name]['bone']!=v: continue
                mat=obj.matrix_world
                points.extend([mat@p.co for p in obj.data.vertices])
            ext=[(min(p[a] for p in points),max(p[a] for p in points)) for a in (0,1,2)]
            bounds=dict(x=ext[0],y=ext[1],z=[u/HEIGHT for u in ext[2]],radius=max(math.hypot(p.x,p.y) for p in points))
            (OUT/(stem(k,v)+'.json')).write_text(json.dumps(bounds))
            render(stem(k,v))
    select(variants(k)[0])
    for name,obj in PARTS.items():
        obj.hide_render=INFO[name]['bone']=='open'
        obj.hide_viewport=obj.hide_render
    if k=='choir-bell':
        for fr,deg in [(1,0),(3,10),(7,20),(11,10),(13,0),(15,-10),(19,-20),(23,-10),(25,0)]:
            for part,lag in [('cast',1),('tongue',.69)]:
                p=rig[part]
                p.rotation_euler.y=rad(deg*lag)
                p.keyframe_insert(data_path='rotation_euler',frame=fr)
    # In the editable gallery frame 1 shows closed entries and the west instrument.
    # Frame 13 swaps to open entries and the east instrument, under the same key.
    if k.endswith(('gate','dome')):
        for name,obj in PARTS.items():
            part=INFO[name]['bone']
            if part not in ('open','closed'):continue
            for fr,is_open in [(1,False),(13,True),(25,False)]:
                obj.hide_viewport=obj.hide_render=(part=='open')!=is_open
                for prop in ('hide_render','hide_viewport'):obj.keyframe_insert(data_path=prop,frame=fr)
    if k.endswith('telescope'):
        for fr,angle in [(1,58),(13,-58),(25,58)]:
            root.rotation_euler.z=rad(angle)
            root.keyframe_insert(data_path='rotation_euler',frame=fr)
    collection.hide_render=True
    root.location=(*positions[idx],0)
if not DRAFT and not FIRST:
    for col in bpy.data.collections:col.hide_render=False
    scene.timeline_markers.new("Closed / west",frame=1)
    scene.timeline_markers.new("Open / east",frame=13)
    scene.frame_set(1)
    camera.rotation_euler.x=pi/2-ELEVATION
    camera.location= -FORWARD*42
    camera_data.ortho_scale=44
    scene.render.resolution_x=2200
    scene.render.resolution_y=1640
    scene.render.filepath=str(CACHE/'gallery.png')
    for sc in bpy.data.screens:
        for area in sc.areas:
            if area.type=='VIEW_3D':
                area.spaces.active.region_3d.view_perspective='CAMERA'
                area.spaces.active.overlay.show_overlays=False
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'floor-props.blend'),compress=True)

