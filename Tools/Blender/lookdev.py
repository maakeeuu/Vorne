"""Neutral and daylit review in metres. Only loads project-local generated libraries."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from geometry import *
import mathutils

reset()
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=28
scene.cycles.use_denoising=True
scene.cycles.max_bounces=4
scene.cycles.transparent_max_bounces=22
scene.cycles.sample_clamp_indirect=4
scene.render.resolution_x=1920
scene.render.resolution_y=1080
scene.render.resolution_percentage=100
scene.render.film_transparent=False
scene.render.image_settings.file_format='PNG'
scene.view_settings.view_transform='AgX'
scene.view_settings.look='AgX - Medium High Contrast'
scene.view_settings.exposure=.0
try:
    p=bpy.context.preferences.addons['cycles'].preferences
    p.compute_device_type='OPTIX';p.get_devices()
    for dev in p.devices:dev.use=dev.type=='OPTIX'
    if any(dev.use for dev in p.devices):scene.cycles.device='GPU'
except Exception as error:print('Cycles CPU',error)

world=bpy.data.worlds.new('Morning')
scene.world=world
world.use_nodes=True
bs=next(n for n in world.node_tree.nodes if n.type=='BACKGROUND')
sky=world.node_tree.nodes.new('ShaderNodeTexEnvironment')
sky.image=bpy.data.images.load(str(next((ART/'Surfaces').glob('*.hdr'))))
world.node_tree.links.new(sky.outputs[0],bs.inputs[0])
bs.inputs[1].default_value=1.21
sun=bpy.data.lights.new('Sunlight','SUN')
sun.energy=3.12;sun.angle=.032;sun.color=(1,.925,.806)
ob=bpy.data.objects.new('Sunlight',sun)
scene.collection.objects.link(ob)
ob.rotation_euler=V((.65,-.48,-.78)).to_track_quat('-Z','Y').to_euler()
cam=bpy.data.cameras.new('View')
camera=bpy.data.objects.new('View',cam)
scene.camera=camera
scene.collection.objects.link(camera)
cam.lens=37

def frame(point,target,lens):
    camera.location=point
    camera.rotation_euler=(V(target)-V(point)).to_track_quat('-Z','Y').to_euler()
    camera.data.lens=lens

sources={}
def library(file):
    with bpy.data.libraries.load(str(LOCAL/(file+'.blend')),link=True) as (src,dst):
        dst.objects=[k for k in src.objects if k.endswith('_LOD0')]
    for o in dst.objects:sources[o.name[:-5]]=o

def place(name,loc,heading=0,scale=1):
    source=sources[name]
    obj=bpy.data.objects.new(name,source.data)
    obj.location=loc
    obj.scale=(scale,)*3
    obj.rotation_euler.z=heading
    scene.collection.objects.link(obj)
    return obj

def tile(material_name,texture,size):
    swatch[material_name]=['ffffff',.22,.0,texture,size,'FFFFFF']
    return material(material_name)

def terrain():
    n=123
    pts=[];polys=[]
    for j in range(n):
        for i in range(n):
            x=(i-n/2)*.7;y=(j-n/2)*.7+17
            z=height(x,y)
            pts.append((x,y,z))
            if i*j:
                k=i+j*n
                polys.append((k-n-1,k-n,k,k-1))
    m=bpy.data.meshes.new('Dunes')
    m.from_pydata(pts,[],polys);m.update()
    top=bpy.data.objects.new('Dunes',m);scene.collection.objects.link(top)
    for kind,key,scale in [('Sand','coast_sand_01',2.45),('Pitted','coast_sand_rocks_02',2.65),('ShadeGrass','leafy_grass',2.75)]:
        surf=tile(kind,key,scale)
        m.materials.append(surf)
    mixed=bpy.data.materials.new('Dune strip');mixed.use_nodes=True
    ns=mixed.node_tree.nodes;connect=mixed.node_tree.links.new
    uvnode=ns.new('ShaderNodeTexCoord')
    tex=ns.new('ShaderNodeTexNoise');tex.inputs['Scale'].default_value=.84;tex.inputs['Detail'].default_value=5
    connect(uvnode.outputs['UV'],tex.inputs['Vector'])
    sep=ns.new('ShaderNodeSeparateXYZ');connect(uvnode.outputs['UV'],sep.inputs[0])
    mult=ns.new('ShaderNodeMath');mult.operation='MULTIPLY';mult.inputs[1].default_value=7.1
    connect(tex.outputs['Fac'],mult.inputs[0])
    total=ns.new('ShaderNodeMath');total.operation='ADD';connect(mult.outputs[0],total.inputs[0]);connect(sep.outputs[1],total.inputs[1])
    def blend(layer):
        scale=ns.new('ShaderNodeVectorMath');scale.operation='SCALE';scale.inputs['Scale'].default_value=.39
        connect(uvnode.outputs['UV'],scale.inputs[0])
        colors=[]
        for key in ('coast_sand_01','coast_sand_rocks_02','leafy_grass'):
            t=ns.new('ShaderNodeTexImage');t.image=bpy.data.images.load(str(next((ART/'Surfaces').glob(key+'_'+layer+'*.jpg'))),check_existing=True)
            connect(scale.outputs[0],t.inputs[0]);colors.append(t.outputs[0])
        v=colors[0]
        for n,(x,y) in enumerate(((.35,3.8),(3.8,5.3))):
            fac=ns.new('ShaderNodeMapRange');fac.inputs[1].default_value=x;fac.inputs[2].default_value=y;fac.clamp=True
            connect(total.outputs[0],fac.inputs[0])
            over=ns.new('ShaderNodeMixRGB')
            connect(fac.outputs[0],over.inputs[0]);connect(v,over.inputs[1]);connect(colors[n+1],over.inputs[2])
            v=over.outputs[0]
        return v
    sand=next(n for n in ns if n.type=='BSDF_PRINCIPLED')
    connect(blend('diff'),sand.inputs['Base Color'])
    bump=ns.new('ShaderNodeNormalMap');connect(blend('nor_gl'),bump.inputs['Color'])
    connect(bump.outputs[0],sand.inputs['Normal']);sand.inputs['Roughness'].default_value=.75
    m.materials.append(mixed)
    uv=m.uv_layers.new(name='SurfaceMetres')
    for p in m.polygons:
        p.use_smooth=True
        x,y,z=p.center
        p.material_index=3
        for j in p.loop_indices:
            x,y,z=pts[m.loops[j].vertex_index]
            uv.data[j].uv=(x,y)
    m.update()
def height(x,y):return .21+.044*y+.21*sin(.41*x+.8)*cos(.24*y)+.038*sin(x*3.52+y*.68)

mode=sys.argv[sys.argv.index('--')+1] if '--' in sys.argv else 'Coast'
if mode=='Coast':
    library('Littoral')
    library('Outcrop')
    frame((3.38,-13.5,1.65),(.2,3.1,3.76),22)
    terrain()
    coords=[('Laurel',-.5,3.22,.8,1),('Palm',5.04,1.91,.54,1.02),('Coconut',-5.8,.01,2.2,1.13),('Coconut',6.55,3.24,2.85,.88)]
    for name,x,y,turn,s in coords:place('ENV_'+name,(x,y,height(x,y)-.04),turn,s)
    rng=random.Random(72)
    for k in range(32):
        x=rng.uniform(-26,24);y=rng.uniform(8.7,31)
        if x>3 and x<11:continue
        place('ENV_'+rng.choice(['Laurel','Camphor','Fig','Palm','Coconut']),(x,y,height(x,y)),rng.uniform(0,tau),rng.uniform(.63,1.27))
    for k in range(117):
        x=rng.uniform(-14,14);y=rng.uniform(-2.2,13)
        if abs(x-1.6)<1.9 and y<5 or sin(.7*x-.9*y)<-.6:continue
        shrub='Bush' if y>1.8 else 'Fern'
        place('ENV_'+rng.choice(['Fern',shrub,'Bush']),(x,y,height(x,y)),rng.uniform(0,tau),rng.uniform(.4,1.3))
    for k in range(1230):
        x=rng.uniform(-12,12);y=rng.uniform(-3.1,7)
        if abs(x-1.6)<2 and y<4 or y<-2+1.6*sin(.64*x) or sin(1.6*x-.4*y)<-.7:continue
        place('ENV_'+rng.choice(['Tuft','Dune']),(x,y,height(x,y)),rng.uniform(0,tau),rng.uniform(.63,1.57))
    for k in range(73):
        x=rng.uniform(-7,-3.1);y=rng.uniform(-10.2,-6.8)
        place('ENV_'+rng.choice(['Fern','Dune','Tuft']),(x,y,height(x,y)),rng.uniform(0,tau),rng.uniform(.48,1.19))
    for k in range(136):
        x=rng.uniform(-15,15);y=rng.uniform(-10,6)
        s=rng.uniform(.09,.63)
        if abs(x-2)<3:s*=.35
        place('ENV_Shoal',(x,y,height(x,y)-.025),rng.uniform(0,tau),s)
    for x,y,s in [(-2.6,-5.7,1.8),(-4.5,-4,1.1),(8.2,-4.,1.61),(-5.4,-5.8,2.67),(7,-4,.79),(-8.8,-1,2.73),(6.1,.3,1.18),(5.2,.3,.78)]:
        place('ENV_Stone',(x,y,height(x,y)-.21*s),rng.uniform(0,tau),s)
    for k in range(850):
        x=rng.uniform(-29,29);y=rng.uniform(6,33)
        place('ENV_'+rng.choice(['Bush','Fern','Bush','Shoal']),(x,y,height(x,y)-.12),rng.uniform(0,tau),rng.uniform(.72,2.4))
    for k in range(123):
        x=rng.uniform(-10,14);y=rng.uniform(-6,5)
        if abs(x-.71)<1.17 and y<5:continue
        place('ENV_Dune',(x,y,height(x,y)-.043),rng.uniform(0,tau),rng.uniform(.41,.94))
    for k in range(67):
        x=rng.uniform(-30,32);y=rng.uniform(29,51)
        place('ENV_'+rng.choice(['Laurel','Camphor','Fig','Palm','Coconut']),(x,y,height(x,y)),rng.uniform(0,tau),rng.uniform(.81,1.62))
elif mode in ('Workshop','Starboard','Pilot','Hull','Locker','Tools'):
    library('Harbor')
    if mode=='Workshop':
        place('BOX_Marine',(0,0,0))
        place('BOX_DeepCache',(1.348,-.082,0))
        frame((-1.37,3.126,1.421),(.546,.017,.441),47)
        floor=Form(0)
        floor.box((0,-.071,0),(6,.141,6),'Dock')
        floor.mesh('Steel table',scene.collection)
    else:
        place('POI_Freighter',(0,0,0))
        place('BOX_Marine',(2,3,.023))
        place('BOX_Tools',(-3,-13,.015))
        if mode=='Starboard':frame((28.31,55.25,8.231),(0,1.146,5.522),29)
        if mode=='Pilot':frame((-14.446,-3.491,5.38),(0,-24.29,6.45),34)
        if mode=='Hull':frame((-48.2,46.122,19.112),(0,-.018,4.84),37)
        if mode=='Locker':frame((-1.7,-17.811,1.495),(-1.46,-20.71,1.198),27)
        if mode=='Tools':frame((-4.213,-11.616,1.04),(-3,-13,.41),48)
else:
    library(mode)
    name=sys.argv[sys.argv.index('--')+2]
    place(name,(0,0,0))
    dim=sources[name].dimensions
    size=max(dim)
    frame((size*.71,-size*1.17,size*.58),(0,0,dim.z*.28),40)
    mode=name
scene.render.filepath=str(LOCAL/(mode+'.png'))
bpy.context.view_layer.update()
print('Starting',mode,scene.cycles.device,flush=True)
bpy.ops.render.render(write_still=True)
print('VORNE RENDER',mode)
