"""Packs the enclosed floors' delivered objects (ArtDirection/2026-12-12/new-floor-props-02: sprites-final and props.json, made
by the owner's ChatGPT in Blender, the pillar reshaped by the lead) into Art/Environment/Halls/Props, with one HallPropSet a floor (docs/66 section 11).

    python Tools/ArtReview/PackHallProps.py

The bell's five frames share everything but the bell: they are cut into one still picture (the dais and the frame, a window
left open where the bell moves) and five windows. Existing GUIDs are kept.
"""
import json
import re
import uuid
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / 'ArtDirection/2026-12-12/new-floor-props-02'
HALLS = ROOT / 'Assets/_Project/Art/Environment/Halls'
OUT = HALLS / 'Props'
TEMPLATE = (ROOT / 'Assets/_Project/Art/Characters/GlassRegent/CHR_GlassRegent_front_idle.png.meta').read_text(encoding='utf-8')
MATERIALS = ROOT / 'Assets/_Project/Art/Environment/Platform/PlatformMaterials.asset'
SET_SCRIPT = ROOT / 'Assets/_Project/Scripts/Art/Unity/HallPropSet.cs.meta'
ASTC_6X6 = 50
PPU = 128
# The window the bell moves in overlaps the still picture by this much, so no seam opens between the two.
OVERLAP = 4
BELL = ['left-2', 'left-1', 'rest', 'right-1', 'right-2']
# HallProps' names and their pictures, in the order of their states.
FLOORS = {
    'Choir': ('choir-inlay', {
        'choir-pillar': ['choir-pillar'], 'choir-forge': ['choir-forge'],
        'choir-gate': ['choir-gate_closed', 'choir-gate_open']}),
    'Observatory': ('observatory-inlay', {
        'observatory-dome': ['observatory-dome_closed', 'observatory-dome_open'],
        'observatory-telescope_west': ['observatory-telescope_west'],
        'observatory-telescope_east': ['observatory-telescope_east'],
        'observatory-armillary': ['observatory-armillary'], 'observatory-forge': ['observatory-forge']}),
}


def guid_of(path):
    meta = Path(str(path) + '.meta')
    return re.search(r'guid: (\w+)', meta.read_text(encoding='utf-8')).group(1) if meta.exists() else uuid.uuid4().hex


def write_meta(path, text):
    Path(str(path) + '.meta').write_text(re.sub(r'guid: \w+', 'guid: ' + guid_of(path), text, count=1), encoding='utf-8', newline='\n')


def save(name, image, pivot):
    """A sprite with its pivot in pixels from the lower left, or, with none, a clamped texture."""
    path = OUT / f'{name}.png'
    text = TEMPLATE
    if pivot is None:
        # The floor's own importer (a plain texture, mipmapped), clamped and with its alpha.
        text = (HALLS / 'ChoirCopingV1.png.meta').read_text(encoding='utf-8').replace('wrapU: 0', 'wrapU: 1')
        text = text.replace('alphaUsage: 0', 'alphaUsage: 1').replace('alphaIsTransparency: 0', 'alphaIsTransparency: 1')
    else:
        assert image.width % 4 == 0 and image.height % 4 == 0, (name, image.size)
        text = re.sub(r'spritePivot: \{[^}]*\}', f'spritePivot: {{x: {pivot[0] / image.width:.8g}, y: {pivot[1] / image.height:.8g}}}', text)
        text = re.sub(r'spritePixelsToUnits: \S+', f'spritePixelsToUnits: {PPU}', text)
    text = re.sub(r'maxTextureSize: \d+', 'maxTextureSize: 2048', text)
    text, found = re.subn(r'(    buildTarget: Android\n(?:    [^\n]*\n)*?    textureFormat: )\d+', rf'\g<1>{ASTC_6X6}', text)
    assert found == 1
    write_meta(path, text)
    image.save(path)
    return guid_of(path)


def bell(frames):
    pictures = {k: Image.open(SRC / f'sprites-final/choir-bell_{k}.png').convert('RGBA') for k in BELL}
    pivot = frames['choir-bell_rest.png']['pivot']
    rest = np.asarray(pictures['rest']).astype(int)
    moving = np.zeros(rest.shape[:2], bool)
    for k in BELL:
        assert frames[f'choir-bell_{k}.png']['pivot'] == pivot
        moving |= np.abs(np.asarray(pictures[k]).astype(int) - rest).max(2) > 0
    ys, xs = np.nonzero(moving)
    # Out to whole blocks of four, and the overlap round that.
    x0, x1 = xs.min() // 4 * 4, (xs.max() + 4) // 4 * 4
    y0, y1 = ys.min() // 4 * 4, (ys.max() + 4) // 4 * 4
    still = np.asarray(pictures['rest']).copy()
    still[y0:y1, x0:x1] = 0
    w0, w1, t0, t1 = x0 - OVERLAP, x1 + OVERLAP, max(0, y0 - OVERLAP), y1 + OVERLAP
    height = rest.shape[0]
    still_guid = save('choir-bell_still', Image.fromarray(still), pivot)
    # Put together again, every frame is the delivered one, to the pixel.
    for k in BELL:
        back = still.copy()
        back[y0:y1, x0:x1] = np.asarray(pictures[k])[y0:y1, x0:x1]
        assert (back == np.asarray(pictures[k])).all(), k
    return still_guid, [save(f'choir-bell_{k}', pictures[k].crop((w0, t0, w1, t1)), (pivot[0] - w0, pivot[1] - (height - t1))) for k in BELL]


def main():
    frames = json.loads((SRC / 'props.json').read_text(encoding='utf-8'))['frames']
    OUT.mkdir(parents=True, exist_ok=True)
    folder = HALLS.with_name('Halls.meta').read_text(encoding='utf-8')
    write_meta(OUT, folder)
    materials = MATERIALS.read_bytes().decode('utf-8')
    script = re.search(r'guid: (\w+)', SET_SCRIPT.read_text(encoding='utf-8')).group(1)
    for floor, (inlay, objects) in FLOORS.items():
        entries = []
        if floor == 'Choir':
            entries.append(('choir-bell', *bell(frames)))
        for name, states in objects.items():
            entries.append((name, None, [save(s, Image.open(SRC / f'sprites-final/{s}.png').convert('RGBA'), frames[s + '.png']['pivot']) for s in states]))
        inlay_guid = save(inlay, Image.open(SRC / f'sprites-final/{inlay}.png').convert('RGBA'), None)
        asset = OUT / f'{floor}Props.asset'
        lines = ['%YAML 1.1', '%TAG !u! tag:unity3d.com,2011:', '--- !u!114 &11400000', 'MonoBehaviour:', '  m_ObjectHideFlags: 0',
                 '  m_CorrespondingSourceObject: {fileID: 0}', '  m_PrefabInstance: {fileID: 0}', '  m_PrefabAsset: {fileID: 0}',
                 '  m_GameObject: {fileID: 0}', '  m_Enabled: 1', '  m_EditorHideFlags: 0',
                 f'  m_Script: {{fileID: 11500000, guid: {script}, type: 3}}', f'  m_Name: {floor}Props', '  m_EditorClassIdentifier: ',
                 '  _entries:']
        for name, still, states in entries:
            lines += [f'  - Name: {name}',
                      '    Still: ' + (f'{{fileID: 21300000, guid: {still}, type: 3}}' if still else '{fileID: 0}'), '    Frames:']
            lines += [f'    - {{fileID: 21300000, guid: {g}, type: 3}}' for g in states]
        lines.append(f'  _inlay: {{fileID: 2800000, guid: {inlay_guid}, type: 3}}')
        guid = guid_of(asset)
        asset.write_text('\n'.join(lines) + '\n', encoding='utf-8', newline='\n')
        Path(str(asset) + '.meta').write_text(f'fileFormatVersion: 2\nguid: {guid}\nNativeFormatImporter:\n  externalObjects: {{}}\n'
                                              '  mainObjectFileID: 11400000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n',
                                              encoding='utf-8', newline='\n')
        # The floor's stone names its objects.
        field = f'_{floor.lower()}Stone:'
        at = materials.index(field)
        trim = re.compile(r'(    Trim: \{[^}]*\}(\r?\n))(    Props: \{[^}]*\}\r?\n)?')
        found = trim.search(materials, at)
        materials = (materials[:found.start()] + found.group(1) + f'    Props: {{fileID: 11400000, guid: {guid}, type: 2}}' +
                     found.group(2) + materials[found.end():])
        print(floor, len(entries), 'objects')
    MATERIALS.write_bytes(materials.encode('utf-8'))
    texels = sum(np.prod(Image.open(p).size) for p in OUT.glob('*.png'))
    print(f'{len(list(OUT.glob("*.png")))} pictures, Android about {texels * 16 / 36 / 2 ** 20:.2f} MiB')


if __name__ == '__main__':
    main()
