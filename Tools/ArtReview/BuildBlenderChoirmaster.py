r"""Choirmaster Nine's model and sprites (docs/71 N3), as delivered by the owner's ChatGPT, 2026-12-12. Rebuild:
python -B Tools/ArtReview/BuildBlenderChoirmaster.py   (TMP and TEMP on E:)

The system Python process launches headless Blender and packs its output using
the installed Pillow and NumPy. --draft renders faster for silhouette review.
All modelling, lighting, posing and rendering happen inside Blender.
Camera, toon shader, hull, mesh helpers and linear-light packing adapted from
Tools/ArtReview/BuildBlenderWarden.py and PackWardenSprites.py.
"""
import os, sys, math, time, subprocess, json
from pathlib import Path
# The delivered folder (untracked): the sources, raw passes and sheets live there; this copy keeps the script in git.
ROOT = Path(__file__).resolve().parents[2]
BASE = ROOT / 'ArtDirection/2026-12-12/choirmaster-nine-blender-01'
POSES = ['idle','step-a','pass-a','step-b','pass-b','windup','strike']
FACINGS = [('front',234), ('rear',130)]
WINDS=['windup-step-a','windup-pass-a','windup','windup-pass-b']
POSES+=['windup-step-a','windup-pass-a','windup-pass-b']
FALL_SECONDS={'fall-struck':.16,'fall-knee':.44,'fall-topple':.16,'fall-down':.56}
FALLS=list(FALL_SECONDS)
SHARED=FALLS[2:]
DRAFT = '--draft' in sys.argv
SS = 2 if DRAFT else 4
SAMPLES = 1 if DRAFT else 4
PPU = 128
CANVAS_PX = (512,512)
PIVOT_PX = (224,72)
SCALE = .953
ELEVATION = math.radians(30)
HEIGHT = 1 / math.cos(ELEVATION)
GLOW_SCALE = .25
FALL_CANVAS=(576,512)
FALL_PIVOT=(228,123)
STRIDE=.76*SCALE
SPEED=.8
CLIP_SECONDS={'walk':STRIDE/(4*SPEED),'windup-walk':STRIDE/(4*SPEED),'idle':.6,'windup':.4,'strike':.12}
DEST=BASE/'.proof2' if DRAFT else BASE
OUT=DEST/'raw'
CACHE=DEST/'.work2'
OUTLINE = (18,13,20)
HALO_ALPHA = .85
BLOOM = {'idle':(1.05,.47,2.8,.22),'windup':(1.1,.56,3.6,.35)}

def to_linear(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def blur(image, sigma):
    """A separable gaussian on an (h, w, c) float image, zero beyond its edges."""
    radius = max(1, int(sigma * 3 + 0.5))
    x = np.arange(-radius, radius + 1)
    kernel = np.exp(-x * x / (2 * sigma * sigma))
    kernel /= kernel.sum()
    out = image
    for axis in (0, 1):
        padded = np.pad(out, [(radius, radius) if a == axis else (0, 0) for a in range(3)])
        acc = np.zeros_like(out)
        for k, weight in enumerate(kernel):
            acc += weight * (padded[k:k + out.shape[0]] if axis == 0 else padded[:, k:k + out.shape[1]])
        out = acc
    return out


def downsample(path, ss):
    a = np.asarray(Image.open(path).convert('RGBA')).astype(np.float32) / 255.0
    alpha = a[..., 3:4]
    lin = to_linear(a[..., :3]) * alpha
    h, w = alpha.shape[0] // ss, alpha.shape[1] // ss
    return (lin.reshape(h, ss, w, ss, 3).mean(axis=(1, 3)), alpha.reshape(h, ss, w, ss, 1).mean(axis=(1, 3)))


def glow_of(path, ss, scale):
    """The glow pass's emission at the game's resolution, in linear light (the render wrote it at scale)."""
    a = np.asarray(Image.open(path).convert('RGB')).astype(np.float32) / 255.0
    lin = to_linear(a) / scale
    h, w = lin.shape[0] // ss, lin.shape[1] // ss
    return lin.reshape(h, ss, w, ss, 3).mean(axis=(1, 3))


def outlined(lin, alpha):
    """One texel of dark outline round the silhouette, soft at the corners, under the figure."""
    pad = np.pad(alpha[..., 0], 1)
    grown = np.maximum.reduce([pad[1:-1, 1:-1], pad[:-2, 1:-1], pad[2:, 1:-1], pad[1:-1, :-2], pad[1:-1, 2:],
                               0.7 * pad[:-2, :-2], 0.7 * pad[2:, 2:], 0.7 * pad[:-2, 2:], 0.7 * pad[2:, :-2]])[..., None]
    ink = to_linear(np.array(OUTLINE) / 255.0)
    return lin + ink * grown * (1 - alpha), alpha + grown * (1 - alpha)


def bloomed(lin, alpha, glow, phase):
    sigma, gain, wide_sigma, wide_gain = BLOOM[phase]
    light = blur(glow, sigma) * gain + blur(glow, wide_sigma) * wide_gain
    amount = np.clip(light.max(axis=-1, keepdims=True), 0, 1)
    return lin + light, alpha + amount * HALO_ALPHA * (1 - alpha)


def finish(lin, alpha):
    straight = np.where(alpha > 1e-6, lin / np.maximum(alpha, 1e-6), 0)
    out = np.concatenate([to_srgb(straight), np.clip(alpha, 0, 1)], axis=-1)
    out = (out * 255 + 0.5).astype(np.uint8)
    out[out[..., 3] < 2] = 0
    return out


def pack():
    from PIL import ImageChops
    meta=json.loads((OUT/'frames.json').read_text())
    assert len(meta['frames'])==46
    dest=DEST/'sprites-final'
    dest.mkdir(exist_ok=True,parents=True)
    frames={}
    stats={}
    for rec in meta['frames']:
        key=rec['sprite'][:-4]
        beauty=OUT/rec['file']
        light=OUT/rec['glow']
        with Image.open(beauty) as source, Image.open(light) as emit:
            assert source.size==emit.size==tuple(v*SS for v in rec['canvas'])
        linear,a=outlined(*downsample(beauty,SS))
        glow=glow_of(light,SS,GLOW_SCALE)
        # Surface bloom can brighten the silhouette but cannot expand it.
        # With the same geometry and sample seed, alpha is bit-identical.
        kind='windup' if rec['pose'] in WINDS or rec['pose']=='fall-struck' else 'idle'
        bright,_=bloomed(linear,a,glow,kind)
        im=Image.fromarray(finish(linear+(bright-linear)*a,a))
        if key.endswith('_hot'):
            other=frames[key[:-4]]
            assert not ImageChops.difference(im.getchannel('A'),other.getchannel('A')).getbbox(),key
        im.save(dest/rec['sprite'])
        frames[key]=im
        x,y,r,b=im.getbbox()
        margin=min(x,y,im.width-r,im.height-b)
        assert margin>=4,(key,margin)
        if rec['pose']=='idle':assert 307<=b-y<=333,(key,b-y)
        data=np.asarray(im)
        mean=float((data[data[:,:,3]>127,:3]@[.2126,.7152,.0722]).mean()/255)
        stats[key]={'bounds':[x,y,r,b],'margin':margin,'mean':round(mean,5)}
        print('Packed',key,stats[key],flush=True)
    assert len(frames)==46
    if not DRAFT:assert .33<=stats['front_idle']['mean']<=.36
    (CACHE/'bounds.json').write_text(json.dumps(stats,indent=1))
    for rec in meta['frames']:
        for key in ('file','glow'):rec[key]='raw/'+rec[key]
        rec['sprite']='sprites-final/'+rec['sprite']
    (DEST/'frames.json').write_text(json.dumps(meta,indent=1))

    def board(w,h):
        return Image.new('RGB',(w,h),'#3A3531')
    def paste(dst,src,x,y):
        dst.paste(src,(int(x),int(y)),src)
    def label(canvas,x,y,text,size=16,color='#E8DFD6'):
        font=ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf',size)
        ImageDraw.Draw(canvas).text((x,y),text,fill=color,font=font,anchor='mm')
    rows=[(f,suffix) for suffix in ('','_hot') for f,_ in FACINGS]
    # All sprites on this plate are 1:1. Align feet vertically, allow
    # asymmetric room for the rod, and trim only transparent margins.
    order=['idle',*POSES[1:5],*WINDS,'strike']
    sizes=[]
    for p in order:
        bounds=[frames[f+'_'+p+s].getbbox() for f,s in rows]
        sizes.append((min(b[0] for b in bounds)-14,max(b[2] for b in bounds)+14))
    width=sum(r-l for l,r in sizes)+285
    sheet=board(width,2380)
    label(sheet,width//2,30,'CHOIRMASTER NINE     /     128 PX PER UNIT',27,'#F2C985')
    x=137
    for (l,r),p in zip(sizes,order):
        label(sheet,x+(r-l)//2,76,p.upper(),17)
        x+=r-l
    for j,(f,suf) in enumerate(rows):
        y=98+465*j
        label(sheet,73,y+176,f.upper(),17)
        label(sheet,73,y+202,'II   HOT' if suf else 'I   COOL',17,'#F2C985')
        x=137
        for p,(l,r) in zip(order,sizes):
            im=frames[f+'_'+p+suf]
            box=im.getbbox()
            assert box[1]>=44 and box[3]<=509
            paste(sheet,im.crop((l,44,r,509)),x,y)
            x+=r-l
    y=1975
    falls=['front_fall-struck','rear_fall-struck','front_fall-knee','rear_fall-knee','fall-topple','fall-down']
    pics=[frames[n] for n in falls]
    pics.append(Image.open(ROOT/'Assets/_Project/Art/Characters/ForgeWarden/CHR_Warden_front_idle.png').convert('RGBA'))
    for i,im in enumerate(pics):
        l,t,r,b=im.getbbox()
        cx=int(width*(i+.5)/7)
        label(sheet,cx,y-13,falls[i].upper() if i<6 else 'WARDEN   /   IDLE',17,'#F2C985')
        paste(sheet,im.crop((l,t,r,b)),cx-(r-l)//2,y+14+(358-(b-t))//2)
    sheet.save(DEST/'sheet-final.png')

    phone=board(3*230,4*230)
    for j,(f,suf) in enumerate(rows):
        for i,p in enumerate(('idle','windup','strike')):
            im=frames[f+'_'+p+suf].resize((230,230),Image.Resampling.LANCZOS)
            paste(phone,im,i*230,j*230)
    phone.save(DEST/'phone-final.png')

    def gif(name,seq,delays):
        w,h=seq[0].size
        atlas=board(w*len(seq),h)
        for i,im in enumerate(seq):atlas.paste(im,(i*w,0))
        pal=atlas.quantize(256,dither=Image.Dither.NONE)
        images=[im.quantize(palette=pal,dither=Image.Dither.NONE) for im in seq]
        images[0].save(DEST/(name+'.gif'),save_all=True,append_images=images[1:],
                       duration=delays,loop=0,optimize=False,disposal=2)
    beats=[10*round(i*100*CLIP_SECONDS['walk']) for i in range(5)]
    for f,_ in FACINGS:
        for prefix,cycle in [('walk-',POSES[1:5]),('windup-walk-',WINDS)]:
            seq=[]
            for p in cycle:
                dst=board(800,480)
                for i,s in enumerate(['','_hot']):
                    im=frames[f+'_'+p+s]
                    l,t,r,b=im.getbbox()
                    assert l>=22 and r<=422 and t>=24 and b<=504
                    paste(dst,im.crop((22,24,422,504)),i*400,0)
                seq.append(dst)
            gif(prefix+f,seq,[b-a for a,b in zip(beats,beats[1:])])
        seq=[]
        for p in FALLS:
            im=frames[p if p in SHARED else f+'_'+p]
            dst=board(*im.size)
            paste(dst,im,0,0)
            seq.append(dst)
        gif('fall-'+f,seq,[round(t*1000) for t in FALL_SECONDS.values()])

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
    if '--pack-only' not in sys.argv:
        subprocess.run(['E:/Blender/blender-4.5.9-windows-x64/blender.exe','--background','--factory-startup',
                        '--python-exit-code','1','--python',str(Path(__file__).resolve()),'--','--build-scene',
                        *sys.argv[1:]],env=env,cwd=BASE,check=True)
    pack()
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


def smooth(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def lerp(a, b, t):
    return a + (b - a) * t


# ---------------------------------------------------------------------------------------------------------------------
# Scene
# ---------------------------------------------------------------------------------------------------------------------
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
    ng = bpy.data.node_groups.new('Choirmaster state', 'ShaderNodeTree')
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
    ng = bpy.data.node_groups.new('Choirmaster toon', 'ShaderNodeTree')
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
    colour = add_colour(colour, rgb('#FFBC6D'), math_node('MULTIPLY', warm_rim, 0.6))
    # A hard painted highlight for steel and brass, and a pin-point glint inside it.
    half = math_node('MAXIMUM', dot(normal, vec(HALF)), 0.0)
    spec = math_node('MULTIPLY', step(math_node('POWER', half, 36.0), 0.35, 0.55), gi.outputs['Spec'])
    colour = add_colour(colour, gi.outputs['Spec Color'], spec)
    glint = math_node('MULTIPLY', step(math_node('POWER', half, 180.0), 0.4, 0.7), gi.outputs['Glint'])
    colour = add_colour(colour, rgb('#FFFDF2'), glint)
    l.new(colour, go.inputs['Color'])
    return ng


TOON = build_toon_group()


OUTLINE = '#120D14'
PALETTES = {
    'bronze': ('#916038','#53361F','#312020','#170F19'),
    'edge': ('#F6D194','#A36A31','#633618','#341E18'),
    'bell': ('#A16C3A','#674528','#352117','#1B1118'),
    'walnut': ('#613923','#45261C','#2E1A19','#1D1017'),
    'grain': ('#9F6548','#784731','#452820','#20141A'),
    'ivory': ('#EFDFC3','#CFC6B4','#967B65','#634735'),
    'iron': ('#9194AC','#423948','#27222C','#140F18'),
    'lining': ('#714329','#362128','#170F18','#0E0811'),
}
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


MATERIALS={'outline':outline_material()}
for mat,spec,rim,shift in [('bronze',.22,.59,.006),('bell',.30,.45,-.015),('edge',.39,.38,.01),
                            ('walnut',.0,.38,.005),('grain',.07,.42,.025),
                            ('ivory',.075,.19,-.01),('iron',.55,.58,.025),('lining',0,.13,0)]:
    MATERIALS[mat]=plain(mat,mat,spec=spec,glint=spec*.85,rim=rim,band_shift=shift,
                          spec_color='#FFE7BC',ember=.26)
# One set of materials for all poses. The case only leaks light along stave
# joints. Individual lamp groups go dark in sequence during the collapse.
s=Shading('Eye recess')
MATERIALS['void']=s.finish(s.rgb('#170D15'))
for key,col in [('bore','#FFB544'),('song','#FFCB61'),('leak','#CE862B')]:
    s=Shading(key)
    dark=s.rgb('#170D15') if key!='leak' else s.toon('lining',rim=.1,ember=.1)
    strength=s.math('MULTIPLY',s.state('Heat'),s.state('Life'))
    bright=s.scale(s.rgb(col),.44 if key=='leak' else .97)
    if key!='leak':
        # A hot core behind a dark lip. The falloff is model-space vertex data.
        core=s.nodes.new('ShaderNodeAttribute')
        core.attribute_name='resonance'
        value=s.math('MULTIPLY_ADD',core.outputs['Fac'],1.44,.018)
        bright=s.scale(bright,value)
    MATERIALS[key]=s.finish(s.mix(strength,dark,bright),s.scale(bright,strength))
for mat,col in [('amber','#FFAB39'),('heart','#FFB32D'),('fire','#FFEDAB'),('tip','#FFCB5C')]:
    for late in (0,1):
        key=mat+str(late)
        s=Shading(key)
        alive=s.math('GREATER_THAN',s.state('Life'),.26 if late else .62)
        color=s.mix(s.state('Heat'),s.rgb(col),s.rgb('#FFF6D4' if mat=='fire' else '#FFDF85'))
        factor=s.math('MULTIPLY',alive,s.state('Life'))
        if mat=='heart':
            factor=s.math('MULTIPLY',factor,s.state('Flare'))
        glow=s.scale(color,factor)
        MATERIALS[key]=s.finish(s.mix(alive,s.rgb('#291B1A'),glow),glow)
MATERIALS['tip']=MATERIALS['tip1']
MATERIALS['fire']=MATERIALS['fire1']

# ---------------------------------------------------------------------------------------------------------------------
# Geometry: every part is low-poly and flat-shaded, chamfered by a bevel so its edges catch the key in painted lines
# ---------------------------------------------------------------------------------------------------------------------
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


def ring_points(cx, cy, z, rx, ry, count, start=-math.pi / 2, keel=0.0, back=0.0):
    """A polygon ring (counter-clockwise from above, first point at the front, -Y). keel pushes the front centre
    forward (a breastplate's ridge, a helm's prow), back pushes the back out."""
    pts = []
    for i in range(count):
        a = start + 2 * math.pi * i / count
        x, y = rx * math.cos(a), ry * math.sin(a)
        front = max(0.0, -math.sin(a))
        rear = max(0.0, math.sin(a))
        y -= keel * front ** 6
        y += back * rear ** 2
        pts.append(Vector((cx + x, cy + y, z)))
    return pts


def frame_points(origin, axis, rings):
    """Rings built round an axis: rings is [(t, rx, ry)], t along the axis from origin; returns point rings."""
    axis = Vector(axis)
    length = axis.length
    d = axis.normalized()
    ref = Vector((0, -1, 0)) if abs(d.y) < 0.9 else Vector((1, 0, 0))
    u = (ref - d * ref.dot(d)).normalized()     # toward the front
    v = d.cross(u)
    out = []
    for t, rx, ry, *rest in rings:
        count = rest[0] if rest else 8
        c = Vector(origin) + d * (t * length)
        out.append([c + u * (ry * math.cos(2 * math.pi * k / count)) + v * (rx * math.sin(2 * math.pi * k / count))
                    for k in range(count)])
    return out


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

# Walnut shell, deep arched rails and brass hinge work. Front is -Y.
profile=[(.70,.266,.157),(.80,.372,.208),(.91,.391,.214),(1.05,.356,.206),
         (1.25,.362,.207),(1.43,.435,.23),(1.61,.488,.24),(1.72,.46,.221),
         (1.93,.36,.161),(1.99,.31,.13)]
def section(z):
    for (lo,w,d),(hi,w2,d2) in zip(profile,profile[1:]):
        if z<=hi:
            a=max(0,(z-lo)/(hi-lo))
            return lerp(w,w2,a),lerp(d,d2,a)
    return profile[-1][1:]
def support(z,u,side):
    w,d=section(z)
    return V((w*u,side*d*(1-abs(u)**3.6)**(1/3.6),z))
def ring(z):
    def bow(t):return math.copysign(abs(t)**(2/3.6),t)
    return [V((section(z)[0]*bow(math.cos(a*pi/16)),section(z)[1]*bow(math.sin(a*pi/16)),z)) for a in range(32)]
loft('Bent walnut sound box',[ring(p[0]) for p in profile],B,'walnut',cap_start=True,cap_end=True,occluder=True,chamfer=.003,flat=False)
for side in (1,-1):
    for i in range(-4,5):
        line(B,'Stave seam','leak',[support(z,i*.21,side) for z,w,d in profile],.006,k=5)
        line(B,'Wood ribbon','grain',[support(z,i*.21+.047+.013*math.sin(25*z+i),side) for z,w,d in profile],.004,k=5)
    for sign in [-1,1]:
        path=[support(z,sign*.92,side) for z,w,d in profile[:-1]]
        line(B,'Case spine','bronze',path,.031)
        line(B,'Gilt reveal','edge',[p+Y*side*.024 for p in path],.009)
        for z0,rise in [(.725,.235),(1.385,.268)] if side==1 else [(.682,.287),(1.295,.325)]:
            arc=[support(z0+rise*math.sin(i*pi/18),sign*i*.108,side)+Y*side*.012 for i in range(10)]
            line(B,'Arch','bell',arc,.034)
            line(B,'Arch fillet','edge',[p+Z*.025+Y*side*.012 for p in arc],.010)
            for p in arc[2::5]:
                bead(B,'Nail','edge',p+Y*side*.032,.014)
        if side==1:
            for z in (.997,1.38):
                tile(B,'Butt hinge','bell',(sign*.155,.214,z),(.084,.03,.093),cut=.009)
                band(B,'Barrel','edge',(sign*.151,.231,z),Z,.015,.099)
                for dx in (-.027,.027):bead(B,'Hinge pin','edge',(sign*.155+dx,.235,z),.009)
    for z in (.8,1.49) if side==1 else (.703,1.36):
        bead(B,'Lozenge','edge',(0,side*(section(z)[1]+.014),z),(.037,.032,.068),segments=4,rings=2)
# The lightboard is a shield set forward of the waist. Four pairs, one solo.
levels=[(.656,.028),(.765,.16),(1.305,.163),(1.43,.332),(1.53,.369)]
def panel(z,w):
    return [V((x,y,z)) for x,y in [(-w,-.252),(w,-.252),(w,-.095),(-w,-.095)]]
loft('Blackwood register',[panel(z,w) for z,w in levels],B,'lining',cap_start=True,cap_end=True,chamfer=.012)
for s in [-1,1]:
    line(B,'Register bezel','bell',[(s*w,-.251,z) for z,w in levels],.022)
    line(B,'Gilt lip','edge',[(s*w,-.269,z) for z,w in levels],.008)
for i in range(9):
    end=i==8
    group=str(int(i in [0,3,5,6,8]))
    c=V((0 if end else (-1 if i%2==0 else 1)*.073,-.268,.80 if end else 1.321-.129*(i//2)))
    r=.068 if end else .042
    b='solo' if end else B
    band(b,'Lamp socket '+str(i+1),'bronze',c,-Y,r*1.35,.049)
    band(b,'Precious rim','edge',c-Y*.024,-Y,r*1.13,.018)
    bead(b,'Lamp '+str(i+1),('heart' if end else 'amber')+group,c-Y*.036,(r*.91,r*.53,r*.91))
    bead(b,'Pilot flame','fire'+group,c-Y*(.035+r*.46)+Z*.006,(r*.48,r*.19,r*.48))
# The solo stop's flash lives inside the lens at rest, expanding on its own
# keyed bone so the saved windup works even without the sprite bloom pass.
flare_c=V((0,-.330,.80))
for j in range(4):
    a=j*pi/4
    ray=X*math.cos(a)+Z*math.sin(a)
    length=.158 if not j%2 else .094
    line('glory','Solo ray','fire',[flare_c+ray*t for t in [-length,0,length]],
         [.001,.012 if not j%2 else .008,.001],k=6)
# Fan: each pipe is a flared outer shell, turned rim and a recessed dark bore.
pipes={}
for i in range(-4,5):
    q=abs(i)
    pipe='pipe.'+str(5+i)
    start=V((i*.079,.025,1.72-.019*q))
    end=V((i*.206,-.026-.009*q,2.397-.087*q-.003*q*q))
    pipes[pipe]=(start,end,i)
    axis=end-start
    d=axis.normalized()
    radius=[.116,.097,.09,.081,.074][q]
    def pipe_section(t,r):return (t,r*radius,r*radius,20)
    shell=frame_points(start,axis,[pipe_section(t,r) for t,r in [(0,.66),(.17,.69),(.65,.80),(.95,.98),(1,1),(1,.81),(.78,.73)]])
    # Angled cuts open the pipes to the 30 degree game view.
    lip=(Z*.81+d*.19).normalized()
    u=(-Y+lip*lip.y).normalized()
    v=lip.cross(u)
    for j,dr,rr in [(3,-.027,.98),(4,0,1),(5,0,.81),(6,-.089,.73)]:
        shell[j]=[end+dr*d+rr*radius*(u*math.cos(a*pi/10)+v*math.sin(a*pi/10)) for a in range(20)]
    loft('Resonator '+str(5+i),shell,pipe,'bell',cap_start=True,cap_end=True,chamfer=0,contour=True,occluder=True)
    bore=band(pipe,'Bore shadow','bore',end-d*.012,lip,radius*.835,.005)
    attr=bore.data.attributes.new('resonance','FLOAT','POINT')
    for j,vtx in enumerate(bore.data.vertices):
        delta=vtx.co-end+d*.012
        attr.data[j].value=max(0,1-(delta-lip*delta.dot(lip)).length/(radius*.75))
    torus('Rolled brass lip',end,(u,v,lip),
           (radius*.936,)*2,.011,pipe,'edge',count=24,contour=False,chamfer=0)
    for t in (.28,.37):
        band(pipe,'Ferrule','edge',start+axis*t,d,radius*.81,.022)

# Curved brass bridge on the reverse where the pipes enter the case.
for s in (-1,1):
    for base,r,m in [(1.837,.029,'bell'),(1.863,.011,'edge')]:
        path=[support(base-.096*(i/9)**1.5,s*i*.108,1)+Y*.014 for i in range(10)]
        line(B,'Pipe rail',m,path,r)
    for u in [.28,.64]:
        pos=support(1.837-.096*u**1.5,s*u,1)+Y*.045
        bead(B,'Nail','edge',pos,.015)
for z in [1.545,1.64,1.735]:
    bead(B,'Registration stop','bell',support(z,0,1)+Y*.009,(.028,.027,.05),segments=4,rings=2)
# A separate porcelain casting for every witness. The singing faces tilt
# toward the elevated camera. Sockets, brows, noses and mouths are solid relief.
mouths={}
def witness(i,col,row):
    origin=V((col*.234,-.307+row*.035+.009*abs(col),1.563+row*.23))
    skew=Matrix.Rotation(math.radians(-14),3,'X') @ Matrix.Rotation(math.radians(4*col),3,'Z')
    skew=skew @ Matrix.Rotation(math.radians([-6,2,5,4,-3,-5,-5,0,6][i-1]),3,'Y')
    def pt(x,y,z):return origin+skew@V((x,y,z))
    def detail(n,m,x,y,z,rx,ry,rz,tilt=0):
        rot=skew@Matrix.Rotation(tilt,3,'Y')
        joint='voice.'+str(i) if n in ('Lip','Singing mouth','Mouth rim') else B
        item=bead(joint,n,m,pt(x,y,z),(rx,ry,rz),axes=tuple(rot.col),segments=12,rings=5)
        if m=='song':
            attr=item.data.attributes.new('resonance','FLOAT','POINT')
            for j,vtx in enumerate(item.data.vertices):
                local=rot.transposed()@(vtx.co-pt(x,y,z))
                attr.data[j].value=max(0,1-(local.x/rx)**2-(local.z/rz)**2)**1.7
    # squared brow, high cheeks, taper to a small chin
    rows=[]
    for z,w,dep in [(-.113,.044,.042),(-.084,.081,.065),(-.023,.109,.078),
                     (.044,.114,.078),(.094,.109,.071),(.114,.075,.048)]:
        rows.append([pt(w*x,dep*y,z) for x,y in [(0,-1),(.63,-.94),(.93,-.65),(1,.1),(.78,1),(-.78,1),(-1,.1),(-.93,-.65),(-.63,-.94)]])
    loft('Witness '+str(i),rows,B,'ivory',cap_start=True,cap_end=True,chamfer=.003,flat=False)
    tile(B,'Choir mounting','bronze',origin+Y*.071,(.205,.161,.19),cut=.014)
    for sign in [-1,1]:
        cant=sign*[.33,-.28,.11,-.24,.32,-.08,.26,-.16,-.36][i-1]
        detail('Hollow gaze','void',sign*.05,-.076,.034,.037,.014,.02,cant)
        detail('Brow','ivory',sign*.05,-.075,.063,.05,.016,.014,cant)
        detail('Cheek','ivory',sign*.067,-.066,-.004,.029,.012,.026)
    detail('Bridge','ivory',0,-.08,.026,.014,.021,.041)
    detail('Nose','ivory',0,-.091,.005,.022,.022,.016)
    radius=[.042,.047,.039,.038,.046,.041,.042,.04,.046][i-1]
    width=[.031,.044,.029,.041,.035,.045,.036,.044,.03][i-1]
    mouths['voice.'+str(i)]=(pt(0,-.089,-.049),skew)
    detail('Lip','ivory',0,-.073,-.053,.055,.023,.054)
    detail('Mouth rim','bronze',0,-.089,-.049,width+.007,.010,radius*1.02)
    detail('Singing mouth','song',0,-.091,-.049,width,.011,radius*.88)
for k in range(9):witness(k+1,k%3-1,k//3)

# Rest pose. Local +X is the machine's left. The limb axes point down.
sides=[(-1,'.R'),(1,'.L')]
hip=.796
thigh=.342
shin=.332
ankle=hip-thigh-shin
upper=.46
lower=.43
grip=.138
batlen=.686
def hippt(s):return V((s*.231,0,hip))
def shoulder(s):return V((s*.513,0,1.548))
for s,side in sides:
    h=hippt(s)
    kn=h-Z*thigh
    a=kn-Z*shin
    b='femur'+side
    bead(b,'Hip','iron',h,.124,True)
    shaft(b,'Splined thigh','bronze',h,-Z,[(.052,.115),(.122,.117),(.16,.09),(.26,.068),(.32,.07)])
    band(b,'Greave trim','bell',h-Z*.143,Z,.115,.036)
    b='tibia'+side
    band(b,'Knee','iron',kn,X,.106,.227,True)
    for j in [-1,1]:
        band(b,'Hinge','bell',kn+X*j*.099,X,.111,.065)
        band(b,'Kneecap','bronze',kn+X*j*.135,X,.075,.018)
        bead(b,'Bolt','edge',kn+X*j*.145,(.015,.043,.043),segments=8)
    shaft(b,'Strut','iron',kn,-Z,[(.055,.067),(.103,.074),(.216,.059),(.293,.08),(.327,.086)])
    band(b,'Boot cuff','bell',kn-Z*.247,Z,.085,.056)
    b='boot'+side
    sole=V((a.x,-.054,.042))
    tile(b,'Sole','bronze',sole,(.31,.424,.084),True,.015)
    tile(b,'Rand','edge',sole+Z*.034,(.308,.42,.027),cut=.006)
    tile(b,'Steel toe','bell',sole+Z*.083,(.29,.397,.105),True,.018,taper=.88)
    tile(b,'Instep','bronze',a+Z*.035,(.259,.238,.134),False,.018,taper=.74)
    band(b,'Ankle','iron',a+Z*.057,X,.072,.211)
    for j in [-1,1]:
        for v in [-.241,.133]:
            bead(b,'Toe stud','edge',(a.x+j*.084,v,.14),.022)
        bead(b,'Ankle nut','edge',a+X*(.137*j)+Z*.044,.023)
    sh=shoulder(s)
    el=sh-Z*upper
    wr=el-Z*lower
    band(B,'Shoulder drum','bronze',sh,X,.15,.197,True)
    for u,r,w in [(-.067,.162,.025),(.039,.15,.031),(.089,.127,.045)]:
        band(B,'Shoulder moulding','bell',sh+X*s*u,X,r,w)
    band(B,'Shoulder hub','iron',sh+X*s*.115,X,.092,.044)
    bead(B,'Pivot','edge',sh+X*s*.138,(.021,.061,.061))
    b='humerus'+side
    shaft(b,'Upper piston','bronze',sh,-Z,[(.021,.076),(.143,.08),(.18,.05),(.37,.047),(.423,.066),(.46,.061)])
    for dz in (.166,.38):
        band(b,'Ring','edge',sh-Z*dz,Z,.064,.024)
    b='radius'+side
    bead(b,'Elbow','iron',el,.082,True)
    band(b,'Elbow pin','bell',el,X,.071,.183)
    bead(b,'Rivet','edge',el+X*s*.096,(.014,.044,.044))
    shaft(b,'Vambrace','bell',el,-Z,[(.045,.063),(.072,.088),(.14,.082),(.19,.06),(.35,.039),(.42,.042)])
    band(b,'Vent','bronze',el-Z*.149,Z,.085,.024)
    for dz,r in [(.069,.093),(.161,.081),(.388,.057),(.417,.064)]:
        band(b,'Ring','edge',el-Z*dz,Z,r,.025)
    b='hand'+side
    bead(b,'Carpal','bronze',wr,.056,True)
    bead(b,'Palm','ivory',wr-Z*.076,(.056,.064,.09),True)
    # Four articulated fingers and opposing thumb. Right hand curls around Y-axis grip.
    for j in range(4):
        y=(j-1.5)*.032
        if s<0:
            points=[(-.023,y,-.098),(-.043,y,-.142),(-.018,y,-.17),(.021,y,-.165),(.033,y,-.14)]
        else:
            length=[.103,.121,.117,.084][j]
            points=[(.025,y,-.10),(.037,y*1.31,-.135),(.022,y*1.5,-.143-length*.54),(-.024,y*1.6,-.124-length)]
        path=[wr+V(p) for p in points]
        line(b,'Finger','ivory',path,[.02,.019,.016,.014,.011][:len(path)],k=7)
        bead(b,'Knuckle','bronze',path[1],.021)
    line(b,'Thumb','ivory',[wr+V(v) for v in [(-s*.029,-.034,-.047),(-s*.063,-.072,-.096),(-s*.03,-.094,-.14)]],[.027,.022,.014])
    if s<0:
        at=wr-Z*grip
        shaft('baton','Iron baton','iron',at,-Y,[(-.12,.017),(.097,.022),(.126,.018),(batlen,.012)],False)
        line('baton','Gilt glint','edge',[at-Y*.105+Z*.015,at-Y*batlen+Z*.01],[.013,.009],k=6)
        for offset in (-.099,.092):band('baton','Ferrule','edge',at-Y*offset,Y,.027,.031)
        bead('baton','Downbeat','tip',at-Y*batlen,.025)
        for v in [X,Z]:
            line('baton','Star glint','fire',[at-Y*batlen+v*t for t in (-.052,0,.052)],[.001,.012,.001],k=6)

arm_data = bpy.data.armatures.new('Choirmaster Nine rig')
RIG = bpy.data.objects.new('Choirmaster Nine', arm_data)
collection.objects.link(RIG)
bpy.context.view_layer.objects.active = RIG
RIG.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
eb = arm_data.edit_bones


def bone(name, head, tail, parent=None):
    b = eb.new(name)
    b.head = Vector(head)
    b.tail = Vector(tail)
    if parent:
        b.parent = eb[parent]
    b.use_connect = False
    return b


bone('root',(0,0,0),(0,-.1,0))
bone(B,(0,0,hip),(0,0,1.92),'root')
bone('solo',(0,-.268,.80),(0,-.41,.80),B)
bone('glory',flare_c,flare_c-Y*.1,B)
for key,(start,end,_) in pipes.items():bone(key,start,end,B)
for key,(o,axes) in mouths.items():bone(key,o,o+axes@Z*.075,B)
for s,side in sides:
    h=hippt(s)
    k=h-Z*thigh
    a=k-Z*shin
    sh=shoulder(s)
    el=sh-Z*upper
    wr=el-Z*lower
    bone('femur'+side,h,k,B)
    bone('tibia'+side,k,a,'femur'+side)
    bone('boot'+side,a,a-Y*.19,'tibia'+side)
    bone('humerus'+side,sh,el,B)
    bone('radius'+side,el,wr,'humerus'+side)
    bone('hand'+side,wr,wr-Z*grip,'radius'+side)
    if s<0:
        bone('baton',wr-Z*grip,wr-Z*grip-Y*batlen,'hand.R')

bpy.ops.object.mode_set(mode='OBJECT')
REST = {b.name: b.matrix_local.copy() for b in arm_data.bones}
REST_TAIL={b.name:b.tail_local.copy() for b in arm_data.bones}
PARENT = {b.name:b.parent.name if b.parent else None for b in arm_data.bones}
for pb in RIG.pose.bones:
    pb.rotation_mode = 'QUATERNION'


def bind(obj, bone_name):
    group = obj.vertex_groups.new(name=bone_name)
    group.add(list(range(len(obj.data.vertices))), 1.0, 'REPLACE')
    obj.parent = RIG
    mod = obj.modifiers.new('Rig', 'ARMATURE')
    mod.object = RIG
    mod.use_deform_preserve_volume = False


for name, obj in PARTS.items():
    bind(obj, INFO[name]['bone'])

CONTOUR = 0.0075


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


for k, obj in enumerate(PARTS.values()):
    facet_attribute(obj, k)

def two_bone(a, target, l1, l2, pole):
    d = target - a
    dist = min(max(d.length, abs(l1 - l2) + 1e-4), l1 + l2 - 1e-4)
    dn = d.normalized()
    cos_a = (l1 * l1 + dist * dist - l2 * l2) / (2 * l1 * dist)
    sin_a = math.sqrt(max(0.0, 1 - cos_a * cos_a))
    p = pole - dn * pole.dot(dn)
    if p.length < 1e-6:
        p = Vector((0, -1, 0)) - dn * dn.y
    p.normalize()
    middle = a + dn * (l1 * cos_a) + p * (l1 * sin_a)
    end = a + dn * dist
    return middle, end, dn.cross(p).normalized()


# Pose matrices in armature space. Segment lengths never change.
def rot(axis,degrees):
    return Matrix.Rotation(math.radians(degrees),4,axis)
T=Matrix.Translation
def place(origin,dest,r):
    return T(dest)@r.to_4x4()@T(-origin)
def solve(name):
    gait=POSES[1+WINDS.index(name)] if name in WINDS else name
    walk=gait in POSES[1:5]
    step=POSES.index(gait)-1
    phase=step*pi/2
    sweep=round(math.cos(phase)) if walk else 0
    shift=round(math.sin(phase)) if walk else 0
    raise_arms=name in WINDS
    slam=name=='strike'
    centre=V((-.046*shift,0,.739 if walk and sweep else .775 if walk else .754))
    body=rot('Z',-4*sweep)@rot('Y',-2*shift)@rot('X',3)
    if raise_arms:
        body=rot('Z',-4*sweep)@rot('Y',-2*shift)@rot('X',-5)
    if slam:
        body=rot('Z',19)@rot('X',26)@rot('Y',-13)
        centre=V((-.075,-.025,.565))
    state={'root':Matrix.Identity(4),B:place(Z*hip,centre,body)}
    lp=V((0,-.268,.80))
    state['solo']=state[B]@place(lp,lp,Matrix.Scale(1.38 if raise_arms else 1,4))
    state['glory']=state[B]@place(flare_c,flare_c,Matrix.Scale(1 if raise_arms else .09,4))
    def limb(x,y,side,src,middle,end,start,goal,pole):
        l1=(middle-src).length
        l2=(end-middle).length
        if (goal-start).length >= l1+l2:
            raise ValueError((name,side,x,'unreachable', (goal-start).length,l1+l2))
        joint,wrist,_=two_bone(start,goal,l1,l2,V(pole))
        def align(p,q):
            return (-Z).rotation_difference((q-p).normalized()).to_matrix()
        state[x+side]=place(src,start,align(start,joint))
        state[y+side]=place(middle,joint,align(joint,wrist))
    for s,side in sides:
        h=hippt(s)
        k=h-Z*thigh
        a=k-Z*shin
        # A contact at -.19, support at 0, toe-off at +.19, swing at 0.
        # The root travels .19 forward per frame in the game.
        y=s*sweep*.19 if walk else s*.045
        lift=.123 if walk and s*shift>0 else 0
        width=.262 if walk else .402 if raise_arms else .52 if slam else .298
        if slam:y=.145*s
        foot=V((s*width,y,ankle+lift))
        limb('femur','tibia',side,h,k,a,state[B]@h,foot,((1.65 if slam else .52)*s,-1,0))
        state['boot'+side]=place(a,foot,rot('Z',s*(6 if walk else 12))@rot('X',12 if lift else 0))
        sh=shoulder(s)
        el=sh-Z*upper
        wr=el-Z*lower
        base=state[B]@sh
        wrist=base+V((s*(.417+.079*max(0,s*sweep)),-.115-.215*s*sweep,-.705+.095*abs(sweep)))
        hand=V((s*.015,-.21,-.98)).normalized()
        stick=V((-.56,-.31,-.784)).normalized()
        pole=(s*.30,.74,-.42)
        if raise_arms:
            wrist=base+V((s*.676,-.084,.492 if s<0 else .532))
            hand=V((s*.38,.16,.91)).normalized()
            stick=V((-.47,-.05,.88)).normalized()
            pole=(s*.2,.1,-1)
        if slam and s>0:
            wrist=base+V((.757,.212,.302))
            hand=V((.96,-.18,.21)).normalized()
            pole=(.1,-.62,1)
        if slam and s<0:
            stick=V((.424,.019,-.905)).normalized()
            contact=V((-.048,-1.172,0))
            hand=V((-.025,-1,-.2)).normalized()
            hand=(hand-stick*hand.dot(stick)).normalized()
            wrist=contact-stick*batlen-hand*grip
            pole=(-1,-.25,-.24)
        if s<0:
            if not slam:
                hand=(hand-stick*hand.dot(stick)).normalized()
            axes=Matrix((stick.cross(hand).normalized(),-stick,-hand)).transposed()
        else:
            axes=(-Z).rotation_difference(hand).to_matrix()
            if raise_arms:axes=axes@rot('Z',-56).to_3x3()
        limb('humerus','radius',side,sh,el,wr,base,wrist,pole)
        state['hand'+side]=place(wr,wrist,axes)
        if s<0:
            state['baton']=state['hand.R']
            if slam:
                assert (state['baton']@(wr-Z*grip-Y*batlen)-contact).length<.0001
    return state

# Collapse backwards onto the sound box. The final two exposures share
# one orientation. All transforms below are specified in unscaled rig units.
def collapse(p):
    hit,knee,tip,down=(p==name for name in FALLS)
    idx=FALLS.index(p)
    centre=V([(0,.046,.701),(0,.014,.431),(0,.135,.36),(0,.246,.289)][idx])
    body=rot('X',[-19,-2,-53,-90][idx])
    m=place(Z*hip,centre,body)
    state={'root':Matrix.Identity(4),B:m,'solo':m,
           'glory':m@place(flare_c,flare_c,Matrix.Scale(.90 if hit else .08,4))}
    def segment(b,origin,start,end):
        axis=(-Z).rotation_difference((end-start).normalized()).to_matrix()
        state[b]=place(origin,start,axis)
    for s,side in sides:
        h=hippt(s)
        k=h-Z*thigh
        a=k-Z*shin
        start=m@h
        if hit:
            foot=V((s*.305,s*.057,ankle))
            pitch=0
        elif knee:
            foot=V((-.296,.278,.29) if s<0 else (.367,-.49,ankle))
            pitch=61 if s<0 else 0
        elif tip:
            foot=V((s*.408,-.238+.11*s,.194))
            pitch=-39
        else:
            foot=V((s*.347,-.403+(.035 if s<0 else 0),.165))
            pitch=-87
        pole=V((s*(1.27 if knee else .63),-1,1.65 if knee else .35)) if hit or knee else V((s*(1.58 if tip else .76),0,1))
        if knee and s<0:
            # Roll forward onto the knee bearing. Toe and hinge both contact stone.
            joint=start+V((-.192,-.043,-.281)).normalized()*thigh
            foot=joint+V((-.142,.262,.14)).normalized()*shin
        else:
            joint,actual,_=two_bone(start,foot,thigh,shin,pole)
            assert (foot-actual).length<.0001,(p,side,'ankle')
        segment('femur'+side,h,start,joint)
        segment('tibia'+side,k,joint,foot)
        state['boot'+side]=place(a,foot,rot('Z',-42 if knee and s<0 else s*9)@rot('X',pitch))
        sh=shoulder(s)
        el=sh-Z*upper
        wr=el-Z*lower
        base=m@sh
        if hit:
            wrist=base+V((s*(.558 if s<0 else .683),-.412,-.31 if s<0 else .061))
            hand=V((0,-.08,-1) if s<0 else (.76,-.3,.54))
            stick=V((-.83,-.531,-.16))
            pole=V((s*.4,.48,-1))
        elif knee:
            wrist=V((-.829,-.27,.423) if s<0 else (.894,-.222,.453))
            hand=V((-.53,-.41,-.74) if s<0 else (.26,-.44,-1))
            stick=V((-.837,-.34,-.378))
            pole=V((s*.82,.62,-.35))
        elif tip:
            wrist=V((s*1.042,.466,.334))
            hand=V((s*.603,-.5,-.494))
            pole=V((s*.99,-.68,.16))
        else:
            wrist=V((s*.987,.373 if s<0 else .451,.077))
            hand=V((s*.78,-.58,.13))
            pole=V((s,0,-.44))
        hand.normalize()
        if s<0 and (hit or knee):
            stick.normalize()
            hand=(hand-stick*hand.dot(stick)).normalized()
            axes=Matrix((stick.cross(hand).normalized(),-stick,-hand)).transposed()
        else:
            axes=(-Z).rotation_difference(hand).to_matrix()
        elbow,actual,_=two_bone(base,wrist,upper,lower,pole)
        assert (actual-wrist).length<.0001,(p,side,'hand')
        segment('humerus'+side,sh,base,elbow)
        segment('radius'+side,el,elbow,wrist)
        state['hand'+side]=place(wr,wrist,axes)
        if s<0:
            if hit or knee:state['baton']=state['hand.R']
            else:
                at=wr-Z*grip
                landing=V((-1.302,.174,.168) if tip else (-1.54,.072,.038))
                direction=V((-.256,-.949,-.177) if tip else (-.331,-.944,0)).normalized()
                state['baton']=place(at,landing,(-Y).rotation_difference(direction).to_matrix().to_4x4()@rot('Y',45))
    return state

LIFE=dict(zip(FALLS,[1.58,.51,.16,0]))
def apply(name):
    state=collapse(name) if name in FALLS else solve(name)
    for key,(start,end,i) in pipes.items():
        splay=1 if name=='fall-down' else .25 if name=='fall-topple' else 0
        m=rot('Y',splay*i*(8.5 if abs(i)==4 else 6.4))@rot('X',splay*((i*7)%5-2)*4)
        state[key]=state[B]@place(start,start,m)
    for key,(o,axes) in mouths.items():
        m=Matrix.Scale(.094 if name=='fall-down' else .6 if name=='fall-topple' else 1,4,axes@Z)
        state[key]=state[B]@place(o,o,m)

    for b,m in state.items():
        parent=PARENT[b]
        delta=state[parent].inverted()@m if parent else m
        RIG.pose.bones[b].matrix_basis=REST[b].inverted()@delta@REST[b]
    set_state(flare=3.95 if name in WINDS else 1,life=LIFE.get(name,1))
    return state

def bake_occlusion():
    apply('idle')
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    verts, polys = [], []
    for name, obj in PARTS.items():
        if not INFO[name]['occluder']:
            continue
        ev = obj.evaluated_get(deps)
        mesh = ev.to_mesh()
        base = len(verts)
        verts.extend([v.co.copy() for v in mesh.vertices])
        polys.extend([[base + i for i in p.vertices] for p in mesh.polygons])
        ev.to_mesh_clear()
    tree = BVHTree.FromPolygons(verts, polys, all_triangles=False, epsilon=0.0)
    dirs = []
    count = 12 if DRAFT else 32
    for i in range(count):
        zc = 1 - (i + 0.5) / count
        r = math.sqrt(max(0.0, 1 - zc * zc))
        a = i * 2.399963
        dirs.append(Vector((r * math.cos(a), r * math.sin(a), zc)))
    reach = 0.16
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
            open_ = max(0.0, 1 - 1.28 * o / norm)
            attr.data[i].color = (open_, open_, open_, 1.0)


bake_occlusion()
for obj in PARTS.values():
    finish_modifiers(obj)


# ---------------------------------------------------------------------------------------------------------------------
# Camera, facings and the frame loop
# ---------------------------------------------------------------------------------------------------------------------
RIG.scale = (SCALE, SCALE, SCALE * HEIGHT)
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


frame_camera(CANVAS_PX, PIVOT_PX)


def set_facing(degrees):
    RIG.rotation_euler = (0, 0, math.radians(degrees - 270))





scene.render.use_persistent_data=True
scene.render.use_file_extension=True
scene.render.fps=24
scene.frame_start=scene.frame_end=1
def footprint(state):
    # Same floor projection, five samples per bone and compensation as Warden.
    m=RIG.matrix_world
    out=[]
    for key in REST:
        if key=='root':continue  # stationary origin, no mesh
        r={'case':.274,'humerus':.065,'radius':.072,'hand':.065,'femur':.105,
           'tibia':.098,'boot':.135,'baton':.018,'solo':.075,'glory':.014,
           'pipe':.079,'voice':.045}[key.split('.')[0]]
        head=REST[key].to_translation()
        for i in range(5):
            world=m@(state[key]@head.lerp(REST_TAIL[key],i/4))
            out.append([round(world.x,4),round(world.y*math.sin(ELEVATION),4),
                        round(world.z/HEIGHT,4),round(r*SCALE,4)])
    return out

def check_pose(p):
    # BVH test on rigid clusters including their bevels and contour shells.
    from collections import defaultdict
    from itertools import combinations
    deps=bpy.context.evaluated_depsgraph_get()
    groups=defaultdict(lambda:([],[]))
    for obj in PARTS.values():
        key=obj.vertex_groups[0].name
        if key.startswith(('voice.','pipe.')) or key in ('solo','glory'):key=B
        ev=obj.evaluated_get(deps)
        mesh=ev.to_mesh()
        pts,faces=groups[key]
        base=len(pts)
        pts.extend(v.co.copy() for v in mesh.vertices)
        faces.extend([base+i for i in poly.vertices] for poly in mesh.polygons)
        ev.to_mesh_clear()
    trees={key:BVHTree.FromPolygons(*g) for key,g in groups.items()}
    touches=[]
    for a,b in combinations(trees,2):
        if PARENT[a]==b or PARENT[b]==a:continue
        if trees[a].overlap(trees[b]):touches.append((a,b))
    levels={b:round(min(v.z for v in pts),4) for b,(pts,_) in groups.items()}
    print('QA',p,touches,levels if p in FALLS else min(levels.values()),flush=True)
    if not DRAFT:assert not touches,(p,touches)

def check_rig():
    for p in POSES+FALLS:
        state=apply(p)
        bpy.context.view_layer.update()
        for name in state:
            matrix=RIG.pose.bones[name].matrix@REST[name].inverted()
            assert max(abs(v) for row in matrix-state[name] for v in row)<.0001,(p,name)
        check_pose(p)
    for cycle in (POSES[1:5],WINDS):
        for s,start in [('.R',0),('.L',2)]:
            feet=[]
            for i in range(3):
                f=solve(cycle[(start+i)%4])['boot'+s].copy()
                f.translation-=Y*(.19*i)
                feet.append(f)
            assert max(abs(v) for f in feet for row in f-feet[0] for v in row)<1e-5
    for i,p in enumerate(WINDS):
        for part in ('boot','femur','tibia'):
            for s in ['.L','.R']:
                a=solve(p)[part+s]
                b=solve(POSES[1+i])[part+s]
                assert max(abs(k) for row in a-b for k in row)<1e-5
    for stem in ['Resonator ','Witness ','Lamp ','Singing mouth']:
        assert sum(n.split(' | ')[-1].startswith(stem) and 'socket' not in n for n in PARTS)==9

check_rig()
if '--check-only' in sys.argv:sys.exit(0)
print('Model ready',len(PARTS),flush=True)
started=time.perf_counter()
records=[]
for facing,deg in FACINGS:
    for p in POSES+FALLS:
        fall=p in FALLS
        if p in SHARED and facing=='rear':continue
        # The common topple and remains face left with the spine falling right.
        angle={'fall-topple':193,'fall-down':193}.get(p,deg)
        set_facing(angle)
        canvas,pivot=(FALL_CANVAS,FALL_PIVOT) if fall else (CANVAS_PX,PIVOT_PX)
        frame_camera(canvas,pivot)
        state=apply(p)
        for variant in (['hot'] if fall else ['cool','hot']):
            set_state(heat=float(variant=='hot'))
            bpy.context.view_layer.update()
            stem=p+'_'+variant
            for glow,suffix in [(0,''),(1,'_glow')]:
                set_state(glow_pass=glow)
                scene.cycles.samples=1 if glow else SAMPLES
                path=OUT/facing/(stem+suffix+'.png')
                path.parent.mkdir(parents=True,exist_ok=True)
                scene.render.filepath=str(path)
                bpy.ops.render.render(write_still=True)
            key=('' if p in SHARED else facing+'_')+p+('_hot' if variant=='hot' and not fall else '')
            clip='fall' if fall else 'walk' if p in POSES[1:5] else 'windup-walk' if p.startswith('windup-') else p
            seconds=FALL_SECONDS[p] if fall else CLIP_SECONDS[clip]
            record=dict(pose=p,variant=variant,phase=variant,facing=facing,shared=p in SHARED,
                        clip=clip,seconds=seconds,canvas=canvas,pivot=pivot,angle=angle,
                        file=facing+'/'+stem+'.png',glow=facing+'/'+stem+'_glow.png',sprite=key+'.png')
            if fall:record['footprint']=footprint(state)
            records.append(record)
            print('Rendered',key,round(time.perf_counter()-started,2),flush=True)
meta=dict(blender=bpy.app.version_string,ppu=PPU,supersample=SS,canvas=CANVAS_PX,pivot=PIVOT_PX,
          fall_canvas=FALL_CANVAS,fall_pivot=FALL_PIVOT,elevation_degrees=30,height_compensation=HEIGHT,
          scale=SCALE,stride=round(STRIDE,5),walk_cycle_distance=round(STRIDE,5),glow_scale=GLOW_SCALE,
          facings=dict(FACINGS),poses=POSES+FALLS,clip_seconds=CLIP_SECONDS,fall_seconds=FALL_SECONDS,
          footprint_bones=[b for b in REST if b!='root'],samples_per_bone=5,frames=records)
(OUT/'frames.json').write_text(json.dumps(meta,indent=1))
set_state(glow_pass=0,heat=0,life=1)
scene.cycles.samples=SAMPLES
frame_camera(CANVAS_PX,PIVOT_PX)
scene.render.filepath=str(CACHE/'inspection.png')
print('RENDER_SECONDS',round(time.perf_counter()-started,2),flush=True)
if not DRAFT:
    RIG.animation_data_create()
    # Every action carries its own material state as well as its transforms.
    for p in POSES+FALLS:
        for hot in ([True] if p in FALLS else [False,True]):
            name=p+('_hot' if hot and p not in FALLS else '')
            action=bpy.data.actions.new('Choirmaster Nine | '+name)
            action.use_fake_user=True
            RIG.animation_data.action=action
            apply(p)
            for pb in RIG.pose.bones:
                for prop in ['location','rotation_quaternion','scale']:
                    pb.keyframe_insert(prop,frame=1)
            for key,val in [('Heat',float(hot)),('Life',LIFE.get(p,1.0)),('Flare',3.95 if p in WINDS else 1.)]:
                RIG[key]=float(val)
                RIG.keyframe_insert(data_path='["'+key+'"]',frame=1)
            set_facing(193 if p in SHARED else 234)
            RIG.keyframe_insert('rotation_euler',frame=1)
    RIG.animation_data.action=bpy.data.actions['Choirmaster Nine | idle']
    for key in ['Heat','Life','Flare']:
        driver=STATE.nodes[key].outputs[0].driver_add('default_value').driver
        driver.type='AVERAGE'
        variable=driver.variables.new()
        variable.name='strength'
        variable.type='SINGLE_PROP'
        target=variable.targets[0]
        target.id=RIG
        target.data_path='["'+key+'"]'
    scene.frame_set(1)
    bpy.context.view_layer.update()
    for sc in bpy.data.screens:
        for area in sc.areas:
            if area.type=='VIEW_3D':
                area.spaces.active.region_3d.view_perspective='CAMERA'
                area.spaces.active.overlay.show_overlays=False
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'choirmaster.blend'),compress=True)



