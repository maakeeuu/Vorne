"""Original dive trims baked by Blender. All outputs share one 2048-square atlas.
UV origin in the lower left. R metal, G occlusion, B unused, A perceptual smoothness.
"""
from pathlib import Path
import json
import struct
import zlib
import numpy as np
from Weather import Surface
import Finishes
import Markings

SIZE=2048
# 128 pixel cells: x, y, width, height, sRGB, roughness, metallic, relief.
# Retain the original seeds in order. The left fin has its own field at the end.
TILES={
    'tank':     (0,0,8,8,'958B70',.67,0,1.39),
    'rubber':   (8,0,4,4,'292927',.86,0,1.22),
    'graphite': (12,0,4,4,'363836',.71,0,1.12),
    'webbing':  (8,4,4,4,'514F3C',.84,0,1.26),
    'aged':     (12,4,4,4,'9F895F',.73,0,1.05),
    'bladeR':   (0,8,3,8,'565641',.76,0,1.28),
    'olive':    (6,8,3,4,'6C6B4E',.69,0,1.23),
    'oxide':    (9,8,3,4,'763E2B',.72,0,1.07),
    'gunmetal': (12,8,4,4,'52524A',.59,0,1.26),
    'lensL':    (6,12,3,4,'2F3639',.126,0,.81),
    'lensR':    (9,12,3,4,'2F3639',.126,0,.81),
    'steel':    (12,12,2,2,'C2BFB5',.44,1,.95),
    'brass':    (14,12,2,2,'C39E61',.49,1,1.1),
    'dial':     (12,14,2,2,'B8AB87',.32,0,.92),
    'silver':   (14,14,2,2,'C4C1B5',.29,1,.58),
    'bladeL':   (3,8,3,8,'565641',.76,0,1.28),
}

# Nominal uncoated reflectance, sRGB. The dark phosphate and enamel flake
# away to the same steel. The lamp reflector has a brighter silver finish.
ALLOYS={'tank':'CAC9C4','gunmetal':'CAC9C4','steel':'CAC9C4',
        'brass':'DFBF8B','silver':'E2E0DA'}


def rectangle(name):
    x,y,w,h=TILES[name][:4]
    return (x*128,y*128,w*128,h*128,12 if min(w,h)>2 else 8)


def uv(name,u,v):
    x,y,w,h,pad=rectangle(name)
    return ((x+pad+u*(w-2*pad))/SIZE,(y+pad+v*(h-2*pad))/SIZE)


def png(path, data):
    def chunk(key,b):
        return struct.pack('>I',len(b))+key+b+struct.pack('>I',zlib.crc32(key+b))
    h,w,c=data.shape
    body=b''.join(b'\0'+v.tobytes() for v in data[::-1])
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,6 if c==4 else 2,0,0,0))+
                     chunk(b'IDAT',zlib.compress(body,8))+chunk(b'IEND',b''))


def finish(name,seed):
    x,y,w,h,pad=rectangle(name)
    colour,rough,metal,strength=TILES[name][4:]
    # Generate the same continuous finish across revisions, including the original
    # lens scratches. The narrower trims use a filtered sample of the same field.
    t=Surface(512 if w==384 else w,h,pad,seed,colour,rough,metal)
    if name=='tank':Markings.cylinder(t)
    elif name in ('bladeL','bladeR'):Markings.blade(t)
    elif name=='dial':Markings.dial(t)
    elif name.startswith('lens'):Finishes.lens(t)
    elif name=='rubber':Finishes.rubber(t)
    elif name=='webbing':Finishes.canvas(t)
    elif name in ('steel','brass','silver','gunmetal'):Finishes.metal(t,name)
    else:Finishes.polymer(t,name)
    if name=='tank':t.wrap((1,))
    elif name not in ('bladeL','bladeR','dial','lensL','lensR'):t.wrap((0,1))
    if t.w!=w:t.fit_width(w)
    return t.finish(strength,ALLOYS.get(name))


def atlas(folder):
    folder=Path(folder)
    folder.mkdir(exist_ok=True,parents=True)
    maps=[np.zeros((SIZE,SIZE,c),np.uint8) for c in (3,4,3)]
    coverage=np.zeros((SIZE,SIZE),np.uint8)
    report={}
    for i,name in enumerate(TILES):
        x,y,w,h,p=rectangle(name)
        arrays=finish(name,375+i)
        coverage[y:y+h,x:x+w]+=1
        for canvas,pixels in zip(maps,arrays):
            if not np.all(np.isfinite(pixels)):raise ValueError(name)
            canvas[y:y+h,x:x+w]=np.clip(pixels*255+.5,0,255).astype('uint8')
        colour,mask,normal=arrays
        rough=1-mask[p:-p,p:-p,3]
        mean=colour[p:-p,p:-p].mean(axis=(0,1))
        report[name]=dict(srgb=[int(round(float(c)*255)) for c in mean],
            roughness_p05_median_p95=[round(float(v),3) for v in np.percentile(rough,[5,50,95])],
            metal_fraction=round(float(mask[...,0].mean()),5),
            ao_min=round(float(mask[p:-p,p:-p,1].min()),3))
        if name in ALLOYS:
            raw=colour[mask[...,0]==1].max(axis=1)
            if not len(raw) or np.any(raw<180/255):raise ValueError('Check exposed alloy: '+name)
            report[name]['metal_srgb_peak_p05_median_p95']=[
                int(round(float(v)*255)) for v in np.percentile(raw,[5,50,95])]
        print('PBR',name,report[name],flush=True)
    if not np.all(coverage==1):raise ValueError('Atlas coverage')
    for name in ('rubber','bladeL','bladeR','webbing','graphite','aged','olive','oxide','lensL','lensR'):
        if report[name]['metal_fraction']!=0:raise ValueError('Metal in insulator '+name)
    for name in ('rubber','bladeL','bladeR'):
        if report[name]['roughness_p05_median_p95'][1]<.74:raise ValueError('Rubber is too smooth: '+name)
    for name in ('lensL','lensR'):
        low,median,high=report[name]['roughness_p05_median_p95']
        if median>.23 or high-low<.12:raise ValueError('Missing clear or weathered glass: '+name)
    # A mirrored copy is conspicuous in paired icons. Check the visible part
    # of each blade, excluding the common moulded borders and the foot pockets.
    for pixels,channel in zip(maps,(1,3,0)):
        def field(name):
            x,y,w,h,p=rectangle(name)
            return pixels[y+h//3:y+h-p,x+p:x+w-p,channel].astype(np.int16)
        a,b=field('bladeL'),field('bladeR')
        if min(np.abs(a-b).mean(),np.abs(a-b[:,::-1]).mean())<3:
            raise ValueError('Repeated fin wear')
    if not .003<report['tank']['metal_fraction']<.10:raise ValueError('Check exposed cylinder steel')
    aged=report['aged']['srgb']
    if aged[2]>=aged[0] or max(aged)>215:raise ValueError('Check yellowed plastic')
    for key,pixels in zip(['Base','Mask','Normal'],maps):png(folder/('Dive_'+key+'.png'),pixels)
    (folder/'SurfaceChecks.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
