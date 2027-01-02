"""FBX export for Unity 6000.7, static meshes only. Sockets use a common local basis.
One metre in Blender and Unity. Place controls in the Unity prefab, not this file.
"""
import bpy,json
from mathutils import Vector

def info(asset):
    """Coordinates in the authoring basis (+Z up, -Y towards the diver's gaze), mm."""
    if asset=='Tank':
        return (29,{'Back':(0,113,281),'Valve':(84,0,620),'Regulator':(72,-82,149),
                    'Carry':(0,40,663),'Base':(0,0,0)},[
            ('Cylinder',(0,0,290),(186,186,580)),
            ('Harness',(0,94,283),(201,39,390)),('Valve',(0,12,625),(170,81,123))])
    if asset=='Mask':
        return (27,{'Bridge':(0,0,0),'Face':(0,29,3),'EyeL':(39,0,3),'EyeR':(-39,0,3)},[
            ('Frame',(0,2,0),(183,59,80)),('Strap',(0,118,5),(181,185,51))])
    if asset.startswith('Fin'):
        return (28,{'Ankle'+asset[-1]:(0,0,0),'Heel':(0,67,39),'Toe':(0,-201,18),'Tip':(0,-538,-8)},[
            ('Pocket',(0,-73,34),(119,280,86)),('Blade',(0,-381,-2),(190,365,31))])
    if asset=='Lamp':
        return (30,{'Grip':(0,0,0),'Beam':(0,-108,0),'Switch':(0,-43,30),'Loop':(0,78,-7)},[
            ('Grip',(0,10,0),(46,130,46)),('Head',(0,-80,0),(73,54,73))])
    raise ValueError(asset)

def write_fbx(objects,folder,asset):
    item,markers,collisions=info(asset)
    path=folder/('DIVE_'+asset+'.fbx')
    # A clean temporary material slot prevents the exporter writing absolute image/image-source paths.
    plain=bpy.data.materials.new('DiveKit_Slot')
    original=objects[0].data.materials[0]
    bpy.ops.object.select_all(action='DESELECT')
    empties=[]
    try:
        for index,o in enumerate(objects):
            o.hide_set(False);o.hide_render=False;o.select_set(True)
            o.data.materials[0]=plain
        for key,p in markers.items():
            obj=bpy.data.objects.new('SOCK_'+key,None)
            obj.location=Vector(p)*.001
            obj.empty_display_type='ARROWS'
            obj.empty_display_size=.019
            bpy.context.collection.objects.link(obj)
            obj.select_set(True)
            empties.append(obj)
        bpy.context.view_layer.objects.active=objects[0]
        bpy.context.view_layer.update()
        status=bpy.ops.export_scene.fbx(filepath=str(path),check_existing=False,
            use_selection=True,use_visible=False,global_scale=1,apply_unit_scale=True,
            apply_scale_options='FBX_SCALE_ALL',use_space_transform=True,bake_space_transform=True,
            object_types={'MESH','EMPTY'},use_mesh_modifiers=True,mesh_smooth_type='FACE',
            use_tspace=True,use_custom_props=False,add_leaf_bones=False,bake_anim=False,
            use_triangles=True,path_mode='STRIP',embed_textures=False,axis_forward='-Z',axis_up='Y')
        if 'FINISHED' not in status:raise RuntimeError('FBX export cancelled')
    finally:
        for o in empties:o.select_set(False);o.hide_set(True);o.hide_render=True
        for index,o in enumerate(objects):
            o.data.materials[0]=original
            o.select_set(False)
            o.hide_set(index>0);o.hide_render=index>0
        bpy.data.materials.remove(plain)
    data=path.read_bytes()
    if any(p in data.lower() for p in (b':\\users\\',b':/users/',b'.png',b'.blend',b'file:///')):
        raise RuntimeError('Unexpected path or dependency in '+path.name)
    def xyz(v):return [round(float(c),6) for c in v]
    def lod_info(ob):
        return dict(triangles=len(ob.data.polygons),vertices=len(ob.data.vertices),
                    min=xyz([min(v.co[k] for v in ob.data.vertices) for k in range(3)]),
                    max=xyz([max(v.co[k] for v in ob.data.vertices) for k in range(3)]))
    record=dict(schema=1,asset=asset,item=item,models=[lod_info(ob) for ob in objects],
                markers=[dict(name='SOCK_'+key,position=xyz(Vector(val)*.001)) for key,val in markers.items()],
                volumes=[dict(name='COL_'+key,position=xyz(Vector(pos)*.001),size=xyz(Vector(size)*.001))
                         for key,pos,size in collisions])
    (folder/(path.stem+'.json')).write_text(json.dumps(record,indent=2)+'\n',encoding='utf-8')
    print('FBX',path.name,len(data),'bytes')
