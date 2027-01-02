"""VORNE W02-R. Import the shared collision kit into Blender and measure all ladder exits."""
import bpy, csv, json, math, sys
from pathlib import Path
from mathutils import Vector

src, dest = map(Path, sys.argv[sys.argv.index('--')+1:][:2])
dest.mkdir(exist_ok=False,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.name="VORNE W02-R"
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
def box(name, pos, size, parent):
    dx,dy,dz=(s*.5 for s in size)
    verts=[(x*dx,y*dy,z*dz) for z in (-1,1) for y in (-1,1) for x in (-1,1)]
    f=[(0,2,3,1),(4,5,7,6),(0,1,5,4),(1,3,7,5),(3,2,6,7),(2,0,4,6)]
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],f)
    assert not mesh.validate()
    mesh.update()
    ob=bpy.data.objects.new(name,mesh)
    parent.objects.link(ob)
    ob.location=pos
    return ob

templates={}
with src.open(encoding='utf-8-sig',newline='') as file:
    for row in csv.DictReader(file):
        site=row["site"]
        if site not in templates:
            coll=bpy.data.collections.new(site)
            scene.collection.children.link(coll)
            templates[site]=(coll,[])
        x,y,z,w,h,d=[float(row[k]) for k in ('x','y','z','width','height','depth')]
        coll,parts=templates[site]
        ob=box(f'{site}.{row["part"]}.{len(parts):02d}',(x,-z,y),(w,d,h),coll)
        ob['part']=row['part']
        parts.append(ob)

bpy.context.view_layer.update()
def bbox(ob):
    v=[ob.matrix_world@Vector(p) for p in ob.bound_box]
    return (Vector(min(q[i] for q in v) for i in range(3)),Vector(max(q[i] for q in v) for i in range(3)))

def clearance(parts,l):
    lo,hi=bbox(l)
    dim=0 if l.dimensions.x<l.dimensions.y else 1
    side=1 if l.location[dim]>0 else -1
    edge=min(lo[dim]*side,hi[dim]*side)
    span=1-dim
    gaps=[]
    for p in parts:
        if p['part']=='Ladder':continue
        pmin,pmax=bbox(p)
        if pmax.z<=.01 or pmin.z>=1.79:continue
        dx=max(0,pmin[span]-l.location[span],l.location[span]-pmax[span])
        if dx>=.32:continue
        near=edge-max(pmin[dim]*side,pmax[dim]*side)
        gap=near+.32-math.sqrt(.32**2-dx**2)
        gaps.append((gap,p.name))
    # The source maps Unity +Z to Blender -Y.
    world_side = side if dim == 0 else -side
    return ('+' if world_side==1 else '-')+'XZ'[dim],min(gaps,default=(None,None))

results=[]
for i,(site,(coll,parts)) in enumerate(templates.items()):
    for ob in parts:
        if ob['part']!='Ladder':continue
        face,(gap,barrier)=clearance(parts,ob)
        row=dict(site=site,side=face,gap_m=None if gap is None else round(gap,4),obstacle=barrier,blocked=gap is not None and gap<.64)
        results.append(row)
        ob.color=(1,.12,.02,1) if row['blocked'] else (.12,.8,.67,1)
    for ob in parts:
        if ob['part']!='Ladder':ob.color=(.46,.57,.60,1)
        ob.location+=Vector(((i%4-1.5)*46,(i//4-1.5)*80,0))
for area in bpy.context.screen.areas:
    if area.type=='VIEW_3D':
        area.spaces.active.shading.color_type='OBJECT'
        area.spaces.active.region_3d.view_distance=270
with (dest/'clearance.csv').open('w',newline='',encoding='utf-8') as file:
    wr=csv.DictWriter(file,list(results[0]));wr.writeheader();wr.writerows(results)
bad=[r for r in results if r['blocked']]
with (dest/'clearance.json').open('w') as f:json.dump(bad,f)
count=len(scene.objects)
bpy.ops.wm.save_as_mainfile(filepath=str(dest/'W02-Collision.blend'),compress=True)
bpy.ops.wm.open_mainfile(filepath=str(dest/'W02-Collision.blend'))
assert len(bpy.context.scene.objects)==count
print("RESULT",json.dumps(dict(templates=len(templates),parts=count,ladders=len(results),blocked=bad)))
if not results or bad:
    raise ValueError("Check ladder clearance in clearance.csv")
