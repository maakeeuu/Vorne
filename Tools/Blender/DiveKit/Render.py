"""Studio turn, with an orthographic framing based on the actual world-space vertices."""
from pathlib import Path
import sys,argparse,json
import bpy
from mathutils import Vector,Matrix
from math import radians
root=Path(__file__).parent
def load(asset,lod,source):
    with bpy.data.libraries.load(str(source/asset/('DIVE_'+asset+'.blend')),link=False) as (available,dest):
        dest.objects=[f'DIVE_{asset}_LOD{lod}']
    ob=dest.objects[0]
    bpy.context.collection.objects.link(ob)
    ob.hide_render=False;ob.hide_set(False)
    return ob

def area(pos,energy,shape,size,height,col,aim=(0,0,0)):
    light=bpy.data.lights.new('Softbox','AREA')
    light.energy=energy;light.color=col
    light.shape=shape;light.size=size
    if shape=='RECTANGLE':light.size_y=height
    modal=bpy.data.objects.new('Softbox',light)
    bpy.context.collection.objects.link(modal)
    modal.location=pos
    modal.rotation_euler=(Vector(aim)-Vector(pos)).to_track_quat('-Z','Y').to_euler()
    return modal

def lighting():
    world=bpy.data.worlds.new('North window')
    bpy.context.scene.world=world
    world.color=(.24,.31,.36)
    area((-1.4,-1.7,1.9),85,'RECTANGLE',1.8,1.25,(1,.87,.72))
    area((1.7,.5,1.2),120,'RECTANGLE',.4,1.5,(.63,.88,1))
    area((-1,1.4,.4),70,'RECTANGLE',.35,1.4,(.85,1,.95))
    area((.6,-1.7,.05),22,'DISK',1.5,1.5,(.86,.94,1))
    area((.0,.2,-1.3),7,'RECTANGLE',1.8,.4,(.48,.63,.74))

def set_camera(objs,view,margin=1.14,roll=0):
    scene=bpy.context.scene
    camera=bpy.data.cameras.new('Studio')
    camera.clip_start=.001
    camera.type='ORTHO'
    cam=bpy.data.objects.new('Studio',camera)
    scene.collection.objects.link(cam);scene.camera=cam
    d=Vector(view).normalized()
    m=(-d).to_track_quat('-Z','Y').to_matrix()@Matrix.Rotation(radians(roll),3,'Z')
    pts=[m.transposed()@(ob.matrix_world@v.co) for ob in objs for v in ob.data.vertices]
    lo=Vector(min(p[i] for p in pts) for i in range(3))
    hi=Vector(max(p[i] for p in pts) for i in range(3))
    cam.location=m@((hi+lo)*.5)+d*3
    cam.rotation_euler=m.to_euler()
    aspect=scene.render.resolution_x/scene.render.resolution_y
    camera.ortho_scale=max((hi-lo).x,(hi-lo).y*aspect)*margin/min(1,aspect)
    return cam

def engine(width,height,samples,alpha):
    scene=bpy.context.scene
    scene.render.engine='CYCLES'
    scene.cycles.samples=samples
    scene.cycles.use_denoising=True
    scene.cycles.max_bounces=4
    scene.cycles.diffuse_bounces=2
    scene.cycles.glossy_bounces=2
    scene.render.resolution_x=width;scene.render.resolution_y=height
    scene.render.resolution_percentage=100
    scene.render.film_transparent=alpha
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    scene.view_settings.exposure=-.25
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGBA' if alpha else 'RGB'
    return scene

def preview():
    args=argparse.ArgumentParser()
    args.add_argument('asset')
    args.add_argument('--lod',type=int,default=0)
    args.add_argument('--source',type=Path,default=root/'Built')
    args.add_argument('--to',type=Path)
    args.add_argument('--dir',type=float,nargs=3)
    args.add_argument('--size',type=int,nargs=2,default=(720,720))
    args.add_argument('--samples',type=int,default=12)
    args.add_argument('--alpha',action='store_true')
    args.add_argument('--roll',type=float,default=0.)
    args.add_argument('--icon',action='store_true')
    args=args.parse_args(sys.argv[sys.argv.index('--')+1:])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    name=args.asset
    elements=[]
    for item in (['FinR','FinL'] if name=='Fins' else [name]):
        ob=load(item,args.lod,args.source)
        lo=Vector(min(v.co[i] for v in ob.data.vertices) for i in range(3))
        hi=Vector(max(v.co[i] for v in ob.data.vertices) for i in range(3))
        ob.location=-(hi+lo)*.5
        if name=='Fins':
            ob.location.x+=-.130 if item=='FinR' else .130
            ob.location.y+=-.052 if item=='FinR' else .052
        elements.append(ob)
    bpy.context.view_layer.update()
    lighting()
    scene=engine(*args.size,args.samples,args.alpha)
    view=args.dir or {'Tank':(.34,-1,.22),'Mask':(.36,-1,.4),'Lamp':(.9,-1,.5),
                      'FinL':(.42,.50,1),'FinR':(-.42,.50,1),'Fins':(.28,.28,1)}[name]
    if args.icon:
        # Keep the largest recognisable contour within a square silhouette at 48 px.
        view,ang={
            'Mask':((.39,-1,.445),-8),
            'Lamp':((.88,-.80,1.04),-7),
            'Tank':((.28,-1,.195),29),
            'Fins':((-.46,.69,1.68),-4),
        }[name]
        args.roll=ang
        scene.render.film_transparent=True
        scene.render.image_settings.color_mode='RGBA'
        scene.view_settings.exposure=-.08
        if name=='Mask':
            area((.025,-1.75,-.624),2.1,'RECTANGLE',.73,.062,(.85,.99,1))
            area((-1.68,-1.42,-.79),5,'RECTANGLE',.47,.085,(.76,.96,1))
    set_camera(elements,view,1.10 if args.icon else 1.13,args.roll)
    output=args.to or args.source/(name+'_L'+str(args.lod)+'.png')
    scene.render.filepath=str(output.resolve())
    bpy.ops.render.render(write_still=True)
    print('RESULT',json.dumps({'path':output.name,'meshes':[o.name for o in elements],'packed':[(im.name,im.packed_file is not None) for im in bpy.data.images if im.source=='FILE']}))
if __name__=='__main__':preview()
