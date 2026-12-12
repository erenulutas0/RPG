r"""The Starved Astronomer's model and sprites (docs/71 A3), as delivered by the owner's ChatGPT, 2026-12-12. Rebuild:
python -B Tools/ArtReview/BuildBlenderAstronomer.py   (TMP and TEMP on E:)

The system Python process launches headless Blender and packs its output using
the installed Pillow and NumPy. --draft renders faster for silhouette review.
All modelling, lighting, posing and rendering happen inside Blender.
Camera, toon shader, hull, mesh helpers and linear-light packing adapted from
Tools/ArtReview/BuildBlenderWarden.py and PackWardenSprites.py.
"""
import os, sys, math, time, subprocess, json
from pathlib import Path
# The delivered folder (untracked): the raw passes and sheets live there; this copy keeps the script in git.
ROOT = Path(__file__).resolve().parents[2]
BASE = ROOT / 'ArtDirection/2026-12-12/starved-astronomer-blender-01'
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
SCALE = .788
ELEVATION = math.radians(30)
HEIGHT = 1 / math.cos(ELEVATION)
GLOW_SCALE = .25
FALL_CANVAS=(704,512)
FALL_PIVOT=(365,155)
STRIDE=.68*SCALE
SPEED=.9
CLIP_SECONDS={'walk':STRIDE/(4*SPEED),'windup-walk':STRIDE/(4*SPEED),'idle':.6,'windup':.4,'strike':.12}
IDLE='--idle' in sys.argv
DEST=BASE/'.idle' if IDLE else BASE/'.draft' if DRAFT else BASE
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
    assert len(meta['frames'])==(2 if IDLE else 46)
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
        if rec['pose']=='idle' and not DRAFT and not IDLE:assert 320<=b-y<=346,(key,b-y)
        data=np.asarray(im)
        mean=float((data[data[:,:,3]>127,:3]@[.2126,.7152,.0722]).mean()/255)
        stats[key]={'bounds':[x,y,r,b],'margin':margin,'mean':round(mean,5)}
        print('Packed',key,stats[key],flush=True)
    if IDLE:return
    assert len(frames)==46
    if not DRAFT:assert .30<=stats['front_idle']['mean']<=.36 and stats['rear_idle']['mean']>=.24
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
    # asymmetric room for the sextant, and trim only transparent margins.
    order=['idle',*POSES[1:5],*WINDS,'strike']
    sizes=[]
    for p in order:
        bounds=[frames[f+'_'+p+s].getbbox() for f,s in rows]
        sizes.append((min(b[0] for b in bounds)-14,max(b[2] for b in bounds)+14))
    width=sum(r-l for l,r in sizes)+285
    sheet=board(width,2550)
    label(sheet,width//2,30,'THE STARVED ASTRONOMER     /     128 PX PER UNIT',27,'#F2C985')
    x=137
    for (l,r),p in zip(sizes,order):
        label(sheet,x+(r-l)//2,76,p.upper(),17)
        x+=r-l
    for j,(f,suf) in enumerate(rows):
        y=98+502*j
        label(sheet,73,y+176,f.upper(),17)
        label(sheet,73,y+202,'II   HOT' if suf else 'I   COOL',17,'#F2C985')
        x=137
        for p,(l,r) in zip(order,sizes):
            im=frames[f+'_'+p+suf]
            box=im.getbbox()
            assert box[1]>=5 and box[3]<=507
            paste(sheet,im.crop((l,5,r,507)),x,y)
            x+=r-l
    y=2130
    falls=['front_fall-struck','rear_fall-struck','front_fall-knee','rear_fall-knee','fall-topple','fall-down']
    pics=[frames[n] for n in falls]
    pics.append(Image.open(ROOT/'Assets/_Project/Art/Characters/ForgeWarden/CHR_Warden_front_idle.png').convert('RGBA'))
    pics.append(Image.open(BASE.parent/'choirmaster-nine-blender-01/sprites-final/front_idle.png').convert('RGBA'))
    for i,im in enumerate(pics):
        l,t,r,b=im.getbbox()
        cx=int(width*(i+.5)/8)
        label(sheet,cx,y-13,falls[i].upper() if i<6 else ('WARDEN   /   IDLE' if i==6 else 'NINE   /   IDLE'),17,'#F2C985')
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
                dst=board(1024,512)
                for i,s in enumerate(['','_hot']):
                    im=frames[f+'_'+p+s]
                    l,t,r,b=im.getbbox()
                    assert min(l,t,512-r,512-b)>3
                    paste(dst,im,i*512,0)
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
    ng = bpy.data.node_groups.new('Astronomer state', 'ShaderNodeTree')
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
    ng = bpy.data.node_groups.new('Astronomer toon', 'ShaderNodeTree')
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

PALETTES.update({
 'cloth':('#716994','#45426A','#383353','#211D38'),
 'fold':('#615578','#40365B','#31294B','#181528'),
 'stole':('#796F99','#534B74','#423852','#201B32'),
 'flesh':('#E5BF94','#B68769','#7B5244','#462A2B'),
 'hair':('#D3C3AB','#918681','#5F5255','#312633'),
 'linen':('#E2D4C0','#B8AAA1','#7E7374','#49404C'),
 'copper':('#A77850','#77442F','#56332C','#281922'),
 'gold':('#FFDF92','#C78C43','#895127','#462523'),
 'glass':('#3B405D','#22233B','#19172E','#0B0A1A')})
for mat in ('cloth','fold','stole','flesh','hair','linen','copper','gold','glass'):
    metal=mat in ('copper','gold')
    MATERIALS[mat]=plain(mat,mat,spec=.32 if metal else .035,glint=.23 if metal else 0,
                           rim=.46 if metal else .27,spec_color='#FFEBBD',ember=.09)
for key,pal,cold,warm,color in [
 ('stars','gold',0,.50,'#FFDB83'),('seam','edge',0,1.28,'#FFDF77'),
 ('eyes','lining',1.65,3.3,'#FFF1B6'),('lens','glass',0,.87,'#FFCD62'),
 ('core','glass',0,1.54,'#FFF2B8'),('shine','ivory',.08,1.8,'#FFFEFC')]:
    s=Shading(key)
    heat=s.state('Heat')
    amt=s.math('MULTIPLY_ADD',heat,warm-cold,cold)
    if key in ['lens','core','shine']:
        flare=s.math('SUBTRACT',s.state('Flare'),1)
        amt=s.math('ADD',amt,s.math('MULTIPLY',flare,.192 if key=='lens' else .56))
    amt=s.math('MULTIPLY',amt,s.state('Life'))
    glow=s.scale(s.rgb(color),amt)
    base=s.toon(pal,rim=.12,ember=0,spec=.035)
    if key in ('lens','core'):
        # One continuous blue glass surface with a lighter lower rim.
        n=s.nodes.new('ShaderNodeNewGeometry')
        d=s.nodes.new('ShaderNodeVectorMath')
        d.operation='DOT_PRODUCT'
        s.links.new(n.outputs['Normal'],d.inputs[0])
        d.inputs[1].default_value=(.26,-.67,-.695)
        fac=s.math('MULTIPLY_ADD',d.outputs['Value'],1.9,-.72,clamp=True)
        base=s.mix(fac,s.rgb('#131127'),s.rgb('#54507C'))
    if key=='shine':base=s.mix(s.state('Life'),s.rgb('#201831'),s.rgb('#B7C9F4'))
    s.finish(s.mix(s.math('MULTIPLY',amt,1.45,clamp=True),base,glow),glow)
    MATERIALS[key]=s.mat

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

from math import sin,cos,radians as rad
T=Matrix.Translation
def rot(axis,degrees):return Matrix.Rotation(rad(degrees),4,axis)
def place(a,b,r):return T(b)@r.to_4x4()@T(-a)
def aim(d,t):return d.rotation_difference(t).to_matrix().to_4x4()
def ring(b,n,m,o,u,v,r,w):
    torus(n,o,(u,v,u.cross(v)),(r,r),w,b,m,count=24,contour=False,chamfer=0)
def disk(b,n,m,o,u,v,r,d):
    shaft(b,n,m,o,u.cross(v),[(-d/2,r),(d/2,r)],False,24,twist_ref=u)
def star(b,o,u,v,r,m='stars'):
    pts=[o+(cos(i*pi/8)*u+sin(i*pi/8)*v)*r*[1,.26,.57,.26][i%4] for i in range(16)]
    new_object('Compass rose',[o]+pts,[(0,i+1,(i+1)%16+1) for i in range(16)],b,m,False,0)
def moon(b,o,u,v,r):
    pts=[]
    for i in range(13):
        a=i*pi/12
        pts.extend([o+r*((.45-sin(a)*d)*u+cos(a)*v) for d in [1.46,.68]])
    new_object('Waning moon',pts,[(i,i+1,i+3,i+2) for i in range(0,24,2)],b,'stars',False,0)

B='spine'
W=V((0,0,1.235))
head=V((0,-.342,2.032))
def shoulder(s):return V((s*.298,-.126,1.786))
def hip(s):return V((s*.123,0,1.055))
def sid(s):return '.R' if s<0 else '.L'
def torso(n,m,rows,outline=True):
    loft(n,[ring_points(0,y,z,w,d,18) for z,y,w,d in rows],B,m,cap_start=True,cap_end=True,
         chamfer=0,contour=outline,occluder=True)
torso('Wasted frame','fold',[(1.01,0,.215,.158),(1.22,0,.181,.148),(1.41,-.023,.191,.15),
 (1.65,-.078,.3,.188),(1.8,-.115,.34,.207),(1.88,-.135,.245, .173),(1.948,-.188,.145,.114)])
torso('Girdle','walnut',[(1.19,0,.235,.19),(1.275,0,.218,.174)])
for z in [1.203,1.268]:
    torus('Braid',(0,0,z),(X,Y,Z),(.231,.185),.009,B,'edge',contour=False,chamfer=0)
for i in range(3):
    line(B,'Cowl','cloth' if i!=1 else 'stole',[(.265*t,-.302+.07*t*t,1.535+.055*i+.20*t*t) for t in [j/6 for j in range(-6,7)]],.048)
line(B,'Neck','flesh',[(0,-.119,1.77),(0,-.22,1.913),head],.099)
# Hand-cut facial planes, exposed cheekbones and a broken fold across the eyes.
H='skull'
loft('Gaunt visage',[ring_points(0,head.y+y,head.z+z,w,d,14) for z,y,w,d in [
 (-.179,-.051,.058,.064),(-.122,-.035,.078,.091),(-.08,-.017,.086,.112),(-.04,0,.126,.134),
 (.046,.007,.135,.15),(.104,.016,.12,.121),(.15,.015,.076,.086),(.164,.012,.038,.046)]],H,'flesh',
 cap_start=True,cap_end=True,contour=True,chamfer=.002,occluder=True)
line(H,'Hooked nose','flesh',[head+V(t) for t in [(0,-.123,.006),(0,-.174,-.064),(0,-.155,-.079)]],[.019,.028,.023])
line(H,'Frown','lining',[head+V((i*.05,-.135+.012*abs(i),-.109-.014*abs(i))) for i in (-1,0,1)],.009)
bead(H,'Chin','flesh',head+V((0,-.112,-.145)),(.058,.032,.035))
for s in [-1,1]:
    line(H,'Cheek','flesh',[head+V((s*x,y,z)) for x,y,z in [(.105,-.065,-.032),(.071,-.107,-.066),(.049,-.114,-.103)]],[.031,.028,.009])
    line(H,'Starlight','eyes',[head+V((s*x,y,z)) for x,y,z in [(.012,-.151,-.024),(.065,-.139,-.022),(.127,-.092,-.005)]],[.013,.023,.009])
    for i in range(5):
        x=s*(.106+.02*sin(i))
        line(H,'Silver lock','hair' if i%2==0 else 'linen',
         [head+V(p) for p in [(s*.064,.029,.12),(x,-.067+.04*i,.051),(x*1.17,-.05+.047*i,-.074),
          (x*1.36,.025+.042*i,-.122),(x*1.26,.058+.036*i,-.167),(x*1.63,.10+.032*i,-.206+.021*i)]],
          [.018,.039,.035,.027,.017,.002],False,7)
    line(H,'Wisp','hair',[head+V((s*x,y,z)) for x,y,z in [(.12,-.066,-.024),(.141,-.07,-.137),(.126,-.086,-.266),(.162,-.121,-.318)]],[.019,.023,.012,.001])
bead(H,'Hair bun','hair',head+Y*.099+Z*.018,(.124,.121,.126))
for i in range(3):
    axis=rot('Y',[-6,8,-3][i])@Z
    shaft(H,'Ash binding','linen' if i!=1 else 'hair',head+Z*(.006+i*.023),axis,
          [(-.021,.159),(.007,.164),(.024,.155)],False,18)
bead(H,'Knot','linen',head+Y*.174,(.055,.053,.042))
for s in (-1,1):
    line(H,'Loose end','linen',[head+Y*.18,head+V((s*.07,.203,-.04)),head+V((s*.065,.215,-.08)),head+V((s*.074,.245,-.115))],[.028,.024,.018,.002])
for s in [-1,1]:
    line(H,'Sideburn','hair',[head+V((s*x,y,z)) for x,y,z in [(.107,-.09,-.015),(.117,-.103,-.092),(.078,-.094,-.193),(.089,-.063,-.237)]],[.023,.019,.012,.001])
line(H,'Goatee','hair',[head+V((0,-.115,-.145)),head+V((0,-.124,-.188)),head+V((0,-.113,-.257))],[.035,.021,.001])
# Instrument. Graduated nested tubes and the return from the spine.
A='scope'
mount=V((0,.064,1.738))

axis=V((0,-1,-.162)).normalized()
up=X.cross(axis)*-1
lens=V((0,-.491,2.526))
back=lens-axis*.912
shaft(A,'Socket','bronze',mount,Y,[(-.06,.16),(.028,.222),(.11,.185),(.16,.121)],True,20)
for y,r in [(.032,.217),(.108,.176)]:band(A,'Socket rim','gold',mount+Y*y,Y,r,.035)
for i in range(10):
    bead(A,'Bolt','gold',mount+Y*.081+.174*(X*cos(i*pi/5)+Z*sin(i*pi/5)),.022)
arc=[mount+Y*.128,V((0,.433,1.812)),V((0,.612,1.973)),V((0,.693,2.207)),V((0,.692,2.448)),V((0,.566,2.637)),back,back+axis*.083]
line(A,'Crook','copper',arc,[.131,.115,.11,.116,.119,.128,.135,.14],True,16,occluder=True,twist_ref=X)
for i in (1,3,5):
    d=(arc[i+1]-arc[i-1]).normalized()
    band(A,'Crook joint','gold',arc[i],d,.15,.061)
    band(A,'Luminous gasket','seam',arc[i]+d*.016,d,.151,.011)
shaft(A,'Barrel','copper',lens,axis,[(-.929,.138),(-.64,.168),(-.62,.186),(-.368,.202),(-.35,.223),(-.044,.282),(-.013,.281)],True,24,twist_ref=X,occluder=True)
for t,r in [(-.878,.166),(-.634,.205),(-.353,.245),(-.092,.299),(-.024,.313)]:
    band(A,'Collar','gold' if t!=-.092 else 'bronze',lens+axis*t,axis,r,.055)
    band(A,'Light seal','seam',lens+axis*(t-.021),axis,r*.985,.011)
    for i in range(8):
        bead(A,'Rivet','edge',lens+t*axis+(X*cos(i*pi/4)+up*sin(i*pi/4))*r,.014)
disk(A,'Aperture','lining',lens+axis*.006,X,up,.272,.014)
ring(A,'Inner rim','gold',lens+axis*.017,X,up,.256,.012)
bead(A,'Objective','lens',lens+axis*.012,(.244,.244,.067),False,axes=(X,up,axis),segments=28,rings=12,flat=False)
bead(A,'Light well','core',lens+axis*.065,(.151,.151,.027),False,axes=(X,up,axis),segments=24,flat=False)
for i in range(2):
    line(A,'Skylight','shine',[lens+axis*(.07 if i==0 else .057)+(X*cos(a)+up*sin(a))*(.164 if not i else .198) for a in [2+.11*j for j in range(6-i*2)]],.015 if not i else .008)
# The offset yoke presents the wheel to the player.
wheel=V((-.521,-.555,2.445))
wu=V((.999,.102,0)).normalized()
wn=wu.cross(Z)
line(A,'Yoke','bronze',[lens-axis*.132-X*.214,wheel-wn*.08,wheel],.043,True)
ring('wheel','Wheel','gold',wheel,wu,Z,.188,.021)
for i in range(8):
    u=wu*cos(i*pi/4)+Z*sin(i*pi/4)
    line('wheel','Spoke','edge',[wheel,wheel+.188*u],.012)
band('wheel','Wheel boss','gold',wheel,wn,.05,.073)


# Individual skirt gores. Radial flutes, tooth lengths, embroidered edges and appliques
# use the same surface function. The shorter layer hangs over the long one.
panels={}
def panel(i,outer):
    b='gore.'+str(i)+('.over' if outer else '.under')
    a=rad(22.5+45*i+outer*7)
    outward=V((sin(a),-cos(a),0))
    side=V((cos(a),sin(a),0))
    rear=max(0,outward.y)
    front=max(0,-outward.y)
    w=.446 if not outer else .386
    length=(1.095+.043*rear-.166*front+.066*cos(2*i))*(.554+.068*cos(i*7) if outer else 1)
    def at(t,f,extra=0):
        angle=a+w*f*(1-.19*t)+.09*t*sin(i*4)+.05*sin(t*pi)*f
        d=V((sin(angle),-cos(angle),0))
        r=.213+ .148*t+.138*t*t+.163*rear*t*t+(.018+.017*t)*cos(5.2*f+1.6*i)
        r+=outer*(.024+.112*t)+extra
        return V((d.x*r,d.y*r*(.84+.16*t)+(.087+.112*rear)*t*t,1.237-length*t))
    heights=[.81,.91,.76,.84,.96,1.02,.936,.975,.81,.91,.85,.736,.83]
    heights=[v+.045*sin(i*4+outer+j) for j,v in enumerate(heights)]
    def row(p):return [at(p*h,(j/6-1)*(1-.27*p**4)) for j,h in enumerate(heights)]
    grid=[row(t) for t in [0,.18,.37,.58,.76,.88,.965,1]]
    loft('Torn velvet',grid[::-1],b,'cloth' if (i+outer)%2 else 'fold',closed=False,contour=False,chamfer=0,occluder=True)
    line(b,'Frayed gold','edge',grid[-1],.009,False,5)
    line(b,'Selvedge','edge',[r[0] for r in grid],.007,False,5)
    panels[b]=(at(0,0),at(.915,0),outward,outer)
    def symbol(t,f,size,fn):
        o=at(t,f,.044)
        u=(at(t,f+.05)-at(t,f-.05)).normalized()
        v=(at(t-.05,f)-at(t+.05,f)).normalized()
        fn(b,o,u,v,size)
    if outer:
        line(b,'Celestial meridian','stars',[at(.09+j*.061,-.52+.038*j,.013) for j in range(12)],.0065,False,5)
        line(b,'Orbit','stars',[at(.34+.12*sin(j*.27),j/6-1,.008) for j in range(13)],.006,False,5)
        symbol(.45,-.12,.077,star)
        if i%2:symbol(.72,.19,.036,star)
    else:
        symbol(.752,-.03,.068,moon if i%2==0 else star)
        line(b,'Map border','stars',[at(.49+.115*sin(j*.23),j/6-1,.009) for j in range(13)],.006,False,5)
for i in range(8):
    for layer in (0,1):panel(i,layer)
# Mantle, medallions and tapering split pennants.
for s in [-1,1]:
    brooch=V((s*.276,-.324,1.749))
    disk(B,'Clasp','bronze',brooch,X,Z,.084,.033)
    ring(B,'Medallion','gold',brooch-Y*.022,X,Z,.076,.011)
    star(B,brooch-Y*.028,X,Z,.069,'gold')
    for j in range(2):
        path=[V((s*x,y,z)) for x,y,z in [(.267,-.3,1.77),(.294,-.28,1.59),(.32,-.24,1.345),(.458,-.164,1.169),(.556,-.113,1.015)]]
        if j:path=[V((q.x*1.12,.063+(1.8-q.z)*.3,q.z+.054)) for q in path]
        line(B,'Scarf','stole' if not j else 'cloth',path,[(.065,.029),(.094,.041),(.067,.028),(.054,.019),(.002,.002)],False,9,twist_ref=X)
        line(B,'Braid','edge',[p+X*s*w-Y*.018 for p,w in zip(path,[.06,.092,.059,.047,0])],.008)
    for j in range(2):
        edge=[V((s*x,y,z)) for x,y,z in [(.195,.05,1.834),(.255,.144,1.661),(.223,.204,1.412),(.341,.274,1.156),(.412,.343,1.027)]]
        if j:edge=[p+V((-.118*s,.018,-.09)) for p in edge]
        line(B,'Mantle tail','fold' if j else 'cloth',edge,[(.067,.034),(.087,.045),(.056,.039),(.038,.015),(.001,.001)],False,9,twist_ref=X)
        line(B,'Mantle trim','edge',[p+V((s*w,.014,0)) for p,w in zip(edge,[.06,.08,.052,.035,0])],.007)
# Lower legs are wrapped in alternating leather and faded cloth.
thigh=.53
shin=.521
upper=.464
lower=.506
ank=.114
for s in [-1,1]:
    suf=sid(s)
    h=hip(s)
    k=h-Z*thigh
    foot=k-Z*shin
    shaft('femur'+suf,'Breeches','lining',h,-Z,[(0,.083),(.28,.082),(.5,.068),(.55,.067)])
    bead('tibia'+suf,'Knee','walnut',k,.079,True)
    shaft('tibia'+suf,'Hose','walnut',k,-Z,[(0,.063),(.14,.082),(.37,.056),(.521,.053)])
    for j in range(7):
        o=k-Z*(.117+j*.062)
        band('tibia'+suf,'Puttee','grain' if j%2 else 'bronze',o,(Z+X*.14*s+Y*.12*(-1)**j).normalized(),.091-.004*j,.057)
    b='boot'+suf
    for z,mat,w,height in [(-.09,'lining',.086,.024),(-.056,'walnut',.083,.049)]:
        loft('Wrapped shoe',[ring_points(foot.x,-.066,foot.z+z+f*height,w*g,.156*g,14) for f,g in [(-1,.95),(0,1),(1,.865)]],b,mat,cap_start=True,cap_end=True,chamfer=.003)
    bead(b,'Instep','walnut',foot-Y*.018,(.073,.093,.082))
    for j in range(3):
        ring(b,'Foot strap','grain',foot-Y*(.063+.05*j)-Z*(.018+.01*j),X,Z,.074-.006*j,.011)
    sh=shoulder(s)
    el=sh-Z*upper
    b='humerus'+suf
    shaft(b,'Arm','flesh',sh,-Z,[(0,.072),(.22,.062),(.36,.047),(upper,.053)])
    # Bell sleeves with cutaway lining, pulled back to reveal the forearm.
    for i in range(2):
        rings=[]
        for t,r in [(0,.117),(.24,.145),(.67,.139),(1,.17)]:
            rings.append([sh+V((r*cos(a),r*sin(a),-(t*(.343-.121*i+.036*cos(3*a)*t)-.064))) for a in [2*pi*j/20 for j in range(20)]])
        loft('Sleeve',rings[::-1],b,'cloth' if not i else 'stole',cap_end=True,contour=False,chamfer=0,occluder=True)
        line(b,'Piping','edge',rings[-1]+rings[-1][:1],.009,False,5)
    bead(b,'Mantle','fold',sh,(.167,.161,.14),False)
    b='radius'+suf
    bead(b,'Elbow','flesh',el,.054)
    shaft(b,'Sinew','flesh',el,-Z,[(0,.045),(.093,.061),(.18,.053),(.4,.031),(lower,.037)],True)
    line(b,'Tendon','flesh',[el+V((s*.043,0,-.023)),el+V((s*.055,0,-.136)),el+V((s*.029,0,-.45))],[.012,.014,.006])
    # Local -Z is the wrist-to-knuckle axis, the grip is at the origin.
    b='hand'+suf
    bead(b,'Palm','flesh',Z*.051,(.059,.04,.078),True)
    for j in range(4):
        x=(j-1.5)*.029
        line(b,'Finger','flesh',[(x,-.023,.052),(x,-.038,-.012),(x,-.024,-.042),(x,.008,-.043)],[.016,.016,.014,.009],False,7)
    line(b,'Thumb','flesh',[(-s*.046,.008,.064),(-s*.065,.024,.017),(-s*.029,.025,-.008)],[.021,.021,.014])
# Sextant, in the XZ plane. Its centre is the pin through the fingers.
S='sextant'
zero=V((0,0,0))
def arcpoint(a,r):return (X*sin(rad(a))-Z*cos(rad(a)))*r
for a in [-34,34]:
    line(S,'Index bar','gold',[zero,arcpoint(a,.562)],.025,True,8)
    line(S,'Heel','edge',[arcpoint(a,.457),arcpoint(a,.565)],.039)
for r,w,m in [(.47,.016,'edge'),(.513,.039,'gold'),(.549,.014,'edge'),(.287,.016,'gold')]:
    line(S,'Graduated limb',m,[arcpoint(j,r) for j in range(-36,37,3)],w,r==.513)
for j in range(-30,31,6):
    line(S,'Tick','bronze',[arcpoint(j,r)-Y*.038 for r in [.488,.536 if j%12 else .522]],.005)
for p,r in [(zero,.054),(arcpoint(34,.268),.041)]:
    band(S,'Pivot','gold',p,Y,r,.123)
    bead(S,'Pin','bronze',p-Y*.065,r*.57)

arm_data = bpy.data.armatures.new('Starved Astronomer rig')
RIG = bpy.data.objects.new('Starved Astronomer', arm_data)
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

bone(B,W,head,'root')
bone(H,head-Z*.13,head+Z*.14,B)
bone(A,mount,lens,B)
bone('wheel',wheel,wheel+wu*.188,A)
for b,(o,e,d,layer) in panels.items():bone(b,o,e,'root')
for s in (-1,1):
    suf=sid(s)
    h=hip(s)
    k=h-Z*thigh
    f=k-Z*shin
    sh=shoulder(s)
    el=sh-Z*upper
    bone('femur'+suf,h,k,'root')
    bone('tibia'+suf,k,f,'femur'+suf)
    bone('boot'+suf,f,f-Y*.18,'tibia'+suf)
    bone('humerus'+suf,sh,el,B)
    bone('radius'+suf,el,el-Z*lower,'humerus'+suf)
    bone('hand'+suf,Z*.124,zero,'radius'+suf)
bone(S,zero,-Z*.545,'hand.L')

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

def solve(name):
    state={'root':Matrix.Identity(4)}
    raised=name in WINDS
    j=WINDS.index(name) if raised else POSES[1:5].index(name) if name in POSES[1:5] else -1
    beat=[1,0,-1,0,0][j]
    shift=[0,-1,0,1,0][j]
    hit,kneel,tip,down=[name==f for f in FALLS]
    lunge=name=='strike'
    # Pelvis travel, spine lean and yaw. The last two poses fold forward onto the apron.
    offset=V((shift*.045,0,.027*abs(shift)))
    pitch,yaw,roll=1.8*beat,-3*beat,2*shift
    if lunge:offset,pitch,yaw,roll=V((.065,-.046,-.259)),17,-22,6
    if hit:offset,pitch,yaw,roll=V((0,.048,-.064)),-17,8,-7
    if kneel:offset,pitch,yaw,roll=V((0,0,-.494)),19,-5,4
    if tip:offset,pitch,yaw,roll=V((0,-.156,-.589)),47,0,3
    if down:offset,pitch,yaw,roll=V((0,-.36,-.754)),77,0,0
    waist=W+offset
    body=place(W,waist,rot('Z',yaw)@rot('Y',roll)@rot('X',pitch))
    state[B]=body
    scope=body@place(mount,mount,rot('X',-21 if down else -7 if tip else -5 if raised else -13 if lunge else 0))
    state[A]=scope
    nod=12 if raised else 5 if kneel else -16
    state[H]=body@place(head,head,rot('X',nod)@rot('Z',34 if down else 10))
    state['wheel']=scope@place(wheel,wheel,rot(wn,48 if raised else beat*6))
    for b,(o,e,d,layer) in panels.items():
        v=V((d.x*9,(-16+14*beat*d.x-abs(shift)*7 if d.y<0 else 5),0))
        # Swing first away from knees, then across the stride with delayed hem.
        if lunge:v=V((d.x*19,24 if d.y>0 else -52,0))
        if hit:v=V((d.x*15,-26 if d.y<0 else 6,0))
        if kneel:v=V((d.x*20,-86 if d.y<-.7 else (-61 if d.y<0 else 37),0))
        if tip:v=V((d.x*30,-48 if d.y<0 else 35,0))
        if down:v=V((d.x*51,74,0))
        v*=1+.055*layer
        direction=rot('X',v.y)@rot('Y',-v.x)@rot('Z',2*shift+3*beat)
        if down and d.y<-.7:
            direction=rot('Z',d.x*29)@rot('X',96.6)@rot('Z',-math.degrees(math.atan2(d.x,-d.y)))
        state[b]=place(o,(body@o+Z*(.007 if down and d.y<-.7 else 0) if down or tip else o+offset),direction)
    for s in (-1,1):
        suf=sid(s)
        h=hip(s)
        k=h-Z*thigh
        f=k-Z*shin
        pelvis=body@h if tip or down else h+offset
        foot=V((s*.229,-.048*s,ank))
        orient=rot('Z',s*8)
        pole=V((s*.18,-1,0))
        if j>=0:foot=V((s*.19,s*beat*.17,ank+(.079 if s*shift<0 else 0)))
        if lunge:foot=V((s*.168,-.736*s-.025,ank))
        if hit:foot=V((s*.254,-.14*s,ank))
        if kneel or tip:
            foot=V((.345,-.521,ank)) if s>0 else V((-.245,.366,.247))
            if s<0:orient=rot('X',49)
            if kneel and s<0:pole=V((-.124,-1,-.24))
            if tip and s>0:
                foot=V((.422,.235,.245))
                orient=rot('X',49)
                pole=V((.6,-.55,-1))
        if down:
            foot=V((s*.506,.635-.01*s,.145))
            orient=rot('Z',s*37)@rot('X',138)
            pole=V((s*1,0,.35))
        knee,end,_=two_bone(pelvis,foot,thigh,shin,pole)
        
        assert (end-foot).length<.0001,(name,s)
        state['femur'+suf]=place(h,pelvis,aim(-Z,knee-pelvis))
        state['tibia'+suf]=place(k,knee,aim(-Z,end-knee))
        state['boot'+suf]=place(f,end,orient)
        sh=shoulder(s)
        start=body@sh
        if s<0:
            grip=state['wheel']@(wheel-wu*.188)
            handrot=scope.to_3x3().to_4x4()@rot('X',-33)@rot('Y',207)
            pole=V((-1,.09,-.7))
            if down:
                grip=V((-1.068,-.988,.062))
                handrot=rot('X',68)@rot('Y',21)
                pole=V((-1,.7,-.3))
        else:
            grip=V((.88,-.404+.105*beat,1.009))+offset
            handrot=rot('Y',-16)@rot('X',-16)
            pole=V((.5,.9,-.05))
            sr=rot('Z',12)@rot('Y',-10+beat*10)
            if raised:
                grip=V((1.257,-.431,1.659))+offset
                handrot=rot('X',2)@rot('Y',-92)
                sr=rot('Z',6)@rot('Y',-47)
            if lunge:
                grip=V((.124,-1.37,1.062))
                handrot=rot('X',-66)
                pole=V((1,.05,.4))
                sr=rot('Z',-23)@rot('X',-21)@rot('Y',3)
            if hit:
                grip=V((1.14,.136,1.366))
                handrot=rot('Y',-62)
                sr=rot('Z',-3)@rot('Y',-62)
            if kneel:
                grip=V((.949,-.697,.595))
                sr=rot('Z',4)@rot('Y',-34)
            if tip:
                grip=V((.875,-1.236,.315))
                handrot=rot('X',-46)
                sr=rot('X',-63)@rot('Z',-13)
            if down:
                grip=V((.921,-.621,.064))
                handrot=rot('X',65)@rot('Y',-26)
                pole=V((1,-1,-.5))
            state[S]=T(V((1.18,-.962,.065)))@rot('Z',38)@rot('X',-90) if down else T(grip)@sr
        wrist=grip+handrot@(Z*.124)
        elbow,end,_=two_bone(start,wrist,upper,lower,pole)
        assert (wrist-end).length<.0001,(name,s)
        state['humerus'+suf]=place(sh,start,aim(-Z,elbow-start))
        state['radius'+suf]=place(sh-Z*upper,elbow,aim(-Z,end-elbow))
        state['hand'+suf]=T(grip)@handrot
    return state

LIFE=dict(zip(FALLS,[1.58,.51,.16,0]))
def apply(name):
    state=solve(name)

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
        r={'spine':.21,'humerus':.115,'radius':.048,'hand':.052,'femur':.092,'tibia':.08,'boot':.107,'skull':.155,'scope':.185,'sextant':.067,'gore':.112,'wheel':.104}[key.split('.')[0]]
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
    ids=defaultdict(list)
    for obj in PARTS.values():
        key=obj.vertex_groups[0].name
        if key.startswith('gore.'):key='skirt'
        ev=obj.evaluated_get(deps)
        mesh=ev.to_mesh()
        pts,faces=groups[key]
        ids[key].extend([obj.name]*len(mesh.polygons))
        base=len(pts)
        pts.extend(v.co.copy() for v in mesh.vertices)
        faces.extend([base+i for i in poly.vertices] for poly in mesh.polygons)
        ev.to_mesh_clear()
    trees={key:BVHTree.FromPolygons(*g) for key,g in groups.items()}
    # Require actual geometry contact in addition to the analytical grip target.
    assert bool(trees['hand.R'].overlap(trees['wheel'])) == (p!='fall-down'),p
    assert bool(trees['hand.L'].overlap(trees[S])) == (p!='fall-down'),p
    touches=[]
    for a,b in combinations(trees,2):
        if B in (a,b) and any(k.startswith('femur') for k in (a,b)):
            # Upper thigh enters the pelvis at the hip. Test against loose flaps below.
            pairs=trees[a].overlap(trees[b])
            if not any('Scarf' in ids[a][i] or 'Cowl' in ids[a][i] for i,j in pairs):continue
        if PARENT.get(a)==b or PARENT.get(b)==a:continue
        if {a,b} in [{'wheel','hand.R'},{B,'skirt'}]:continue
        pairs=trees[a].overlap(trees[b])
        if H in (a,b) and any(k.startswith('humerus') for k in (a,b)):
            # Hair rests on the mantle. Test the actual arm against the skull.
            pairs=[(i,j) for i,j in pairs if 'Arm' in ids[b][j] or 'visage' in ids[a][i]]
        if pairs:
            touches.append((a,b))
            if p in ('idle','fall-down','strike','fall-knee','fall-topple','windup'):print('HIT',p,sorted(set((ids[a][i],ids[b][j]) for i,j in pairs))[:6])
    levels={b:round(min(v.z for v in pts),4) for b,(pts,_) in groups.items()}
    print('QA',p,touches,levels if p in FALLS else min(levels.values()),flush=True)
    assert min(levels.values())>=-.008,(p,levels)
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
                f.translation-=Y*(.17*i)
                feet.append(f)
            assert max(abs(v) for f in feet for row in f-feet[0] for v in row)<1e-5
    for i,p in enumerate(WINDS):
        for part in ('boot','femur','tibia'):
            for s in ['.L','.R']:
                a=solve(p)[part+s]
                b=solve(POSES[1+i])[part+s]
                assert max(abs(k) for row in a-b for k in row)<1e-5
if not IDLE:check_rig()
if '--check-only' in sys.argv:sys.exit(0)

started=time.perf_counter()
records=[]
for facing,deg in FACINGS:
    for p in (['idle'] if IDLE else POSES+FALLS):
        fall=p in FALLS
        if p in SHARED and facing=='rear':continue
        # The shared fall pitches the lens down to the left, with the train to the right.
        angle={'fall-topple':210,'fall-down':210}.get(p,deg)
        set_facing(angle)
        canvas,pivot=(FALL_CANVAS,FALL_PIVOT) if fall else (CANVAS_PX,PIVOT_PX)
        frame_camera(canvas,pivot)
        state=apply(p)
        for variant in (['cool'] if IDLE else ['hot'] if fall else ['cool','hot']):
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
if not DRAFT and not IDLE:
    RIG.animation_data_create()
    # Every action carries its own material state as well as its transforms.
    for p in POSES+FALLS:
        for hot in ([True] if p in FALLS else [False,True]):
            name=p+('_hot' if hot and p not in FALLS else '')
            action=bpy.data.actions.new('Starved Astronomer | '+name)
            action.use_fake_user=True
            RIG.animation_data.action=action
            apply(p)
            for pb in RIG.pose.bones:
                for prop in ['location','rotation_quaternion','scale']:
                    pb.keyframe_insert(prop,frame=1)
            for key,val in [('Heat',float(hot)),('Life',LIFE.get(p,1.0)),('Flare',3.95 if p in WINDS else 1.)]:
                RIG[key]=float(val)
                RIG.keyframe_insert(data_path='["'+key+'"]',frame=1)
            set_facing(210 if p in SHARED else 234)
            RIG.keyframe_insert('rotation_euler',frame=1)
    RIG.animation_data.action=bpy.data.actions['Starved Astronomer | idle']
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
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'astronomer.blend'),compress=True)




