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
# 256 pixel cells: x, y, width, height, sRGB, roughness, metallic, relief
TILES={
    'tank':     (0,0,4,4,'958B70',.67,0,1.39),
    'rubber':   (4,0,2,2,'292927',.86,0,1.22),
    'graphite': (6,0,2,2,'363836',.71,0,1.12),
    'webbing':  (4,2,2,2,'514F3C',.84,0,1.26),
    'aged':     (6,2,2,2,'9F895F',.73,0,1.05),
    'blade':    (0,4,2,4,'565641',.76,0,1.28),
    'olive':    (2,4,2,2,'6C6B4E',.69,0,1.23),
    'oxide':    (4,4,2,2,'763E2B',.72,0,1.07),
    'gunmetal': (6,4,2,2,'52524A',.59,0,1.26),
    'lensL':    (2,6,2,2,'2F3639',.126,0,.81),
    'lensR':    (6,6,2,2,'2F3639',.126,0,.81),
    'steel':    (4,6,1,1,'C2BFB5',.44,1,.95),
    'brass':    (5,6,1,1,'C39E61',.49,1,1.1),
    'dial':     (4,7,1,1,'B8AB87',.32,0,.92),
    'silver':   (5,7,1,1,'C4C1B5',.29,1,.58),
}

def rectangle(name):
    x,y,w,h=TILES[name][:4]
    return (x*256,y*256,w*256,h*256,12 if min(w,h)>1 else 8)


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
    t=Surface(w,h,pad,seed,colour,rough,metal)
    if name=='tank':Markings.cylinder(t)
    elif name=='blade':Markings.blade(t)
    elif name=='dial':Markings.dial(t)
    elif name.startswith('lens'):Finishes.lens(t)
    elif name=='rubber':Finishes.rubber(t)
    elif name=='webbing':Finishes.canvas(t)
    elif name in ('steel','brass','silver','gunmetal'):Finishes.metal(t,name)
    else:Finishes.polymer(t,name)
    if name=='tank':t.wrap((1,))
    elif name not in ('blade','dial','lensL','lensR'):t.wrap((0,1))
    return t.finish(strength)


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
        print('PBR',name,report[name],flush=True)
    if not np.all(coverage==1):raise ValueError('Atlas coverage')
    for name in ('rubber','blade','webbing','graphite','aged','olive','oxide','lensL','lensR'):
        if report[name]['metal_fraction']!=0:raise ValueError('Metal in insulator '+name)
    for name in ('rubber','blade'):
        if report[name]['roughness_p05_median_p95'][1]<.74:raise ValueError('Rubber is too smooth: '+name)
    for name in ('lensL','lensR'):
        low,median,high=report[name]['roughness_p05_median_p95']
        if median>.23 or high-low<.12:raise ValueError('Missing clear or weathered glass: '+name)
    if not .003<report['tank']['metal_fraction']<.10:raise ValueError('Check exposed cylinder steel')
    aged=report['aged']['srgb']
    if aged[2]>=aged[0] or max(aged)>215:raise ValueError('Check yellowed plastic')
    for key,pixels in zip(['Base','Mask','Normal'],maps):png(folder/('Dive_'+key+'.png'),pixels)
    (folder/'SurfaceChecks.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
