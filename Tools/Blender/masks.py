"""Preflight maps before Unity sees any .meta files in a clean checkout."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from leaf_workshop import store_texture
from geometry import *
import numpy as np

def masks():
    out=ART/'Masks'
    out.mkdir(exist_ok=True)
    for source in sorted((ART/'Surfaces').glob('*_arm_?k.jpg')):
        path=out/(source.stem.rsplit('_arm_',1)[0]+'.png')
        if path.is_file() and path.stat().st_mtime>source.stat().st_mtime:continue
        image=bpy.data.images.load(str(source))
        image.colorspace_settings.name='Non-Color'
        image.alpha_mode='CHANNEL_PACKED'
        w,h=image.size
        arm=np.empty((h,w,4),dtype='float32')
        image.pixels.foreach_get(arm.ravel())
        packed=arm[:,:,[2,0,3,1]]
        packed[:,:,2]=1.
        packed[:,:,3]=1.-packed[:,:,3]
        store_texture(path,packed,True)
        bpy.data.images.remove(image)
        print('Mask',path.name,w,h)

if __name__=='__main__':
    reset()
    masks()
