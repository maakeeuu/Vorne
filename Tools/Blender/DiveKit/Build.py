"""Build the VORNE dive props and optional local inspection renders, in a factory Blender process."""
from pathlib import Path
import argparse, sys, json, importlib
import bpy
from mathutils import Vector
src=Path(__file__).parent.resolve()
sys.path.insert(0,str(src))
from Fabrication import Fabrication

def surfaces(textures):
    material=bpy.data.materials.new('DiveKit')
    material.diffuse_color=(.17,.145,.105,1)
    graph=material.node_tree
    bs=graph.nodes.get('Principled BSDF')
    bs.location=(440,80)
    graph.nodes.get('Material Output').location=(740,80)
    def node(t,x,y):
        a=graph.nodes.new('ShaderNode'+t)
        a.location=(x,y)
        return a
    def tex(label,y):
        obj=node('TexImage',-770,y)
        obj.image=bpy.data.images.load(str(textures/('Dive_'+label+'.png')))
        if label!='Base':obj.image.colorspace_settings.name='Non-Color'
        if label=='Mask':obj.image.alpha_mode='CHANNEL_PACKED'
        return obj
    uv=node('UVMap',-1060,85)
    uv.uv_map='Surface'
    base=tex('Base',460)
    mask=tex('Mask',90)
    normal=tex('Normal',-290)
    split=node('SeparateColor',-355,80)
    inv=node('Math',-120,-65)
    inv.operation='SUBTRACT'
    inv.inputs[0].default_value=1
    nm=node('NormalMap',40,-380)
    nm.inputs['Strength'].default_value=1.
    nm.uv_map='Surface'
    link=graph.links.new
    for image in (base,mask,normal):
        link(uv.outputs['UV'],image.inputs['Vector'])
    link(base.outputs['Color'],bs.inputs['Base Color'])
    link(mask.outputs['Color'],split.inputs[0])
    link(split.outputs[0],bs.inputs['Metallic'])
    link(mask.outputs['Alpha'],inv.inputs[1])
    link(inv.outputs[0],bs.inputs['Roughness'])
    link(normal.outputs['Color'],nm.inputs['Color'])
    link(nm.outputs[0],bs.inputs['Normal'])
    return material

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('asset',choices=['Tank','Mask','FinL','FinR','Lamp'])
    parser.add_argument('--qa',type=Path)
    parser.add_argument('--review',action='store_true')
    parser.add_argument('--export',action='store_true')
    parser.add_argument('--out',type=Path,default=src/'Built')
    parser.add_argument('--unique',action='store_true')
    args=parser.parse_args(sys.argv[sys.argv.index('--')+1:])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    asset=args.asset
    folder=args.out/asset
    folder.mkdir(exist_ok=True,parents=True)
    scene=bpy.context.scene
    scene.name='VORNE '+asset
    scene.unit_settings.system='METRIC'
    scene.unit_settings.scale_length=1
    scene.render.fps=30
    mat=surfaces(args.out.parent/'Textures')
    kind='Fin' if asset.startswith('Fin') else asset
    make=getattr(importlib.import_module(kind),kind.lower())
    if args.qa:
        sys.path.insert(0,str(args.qa))
        import bx_audit
    stats=[]
    objects=[]
    for level in range(3):
        # Blender -Y is the gaze direction. In the static FBX path the user's left maps to +X.
        model=Fabrication(level,mirror=asset=='FinL')
        make(model)
        ob=model.finish('DIVE_'+asset+'_LOD'+str(level),mat,args.unique or args.export)
        objects.append(ob)
        bpy.context.view_layer.update()
        gate=bx_audit.deliverable([ob],profile='game') if args.qa else None
        from Quality import check_mesh,validate
        qc=check_mesh(ob,model.sections) if args.export or args.unique else None
        if qc and not validate(qc):print('CHECK failure',asset,level,qc,flush=True)
        stats.append(dict(name=ob.name,tris=len(ob.data.polygons),parts=len(model.sections),qc=qc,
                          size=[round(d,6) for d in ob.dimensions],uv=len(ob.data.uv_layers),
                          normals=ob.data.has_custom_normals,gate=gate))
        print('CHECK',asset,level,stats[-1]['tris'],stats[-1]['size'],flush=True)
        if gate:
            print('GATE',gate['errors'][:6],gate['warnings'][:4],flush=True)
        if level: ob.hide_render=True; ob.hide_set(True)
    with (folder/'geometry.json').open('w',encoding='utf-8') as fp:
        json.dump(stats,fp,indent=2)
    if args.export:
        if any(not validate(item['qc']) or (item['gate'] is not None and
                     (not item['gate']['pass'] or item['gate']['warnings'])) for item in stats):
            raise ValueError('Asset gate failed')
        from Export import write_fbx
        write_fbx(objects,folder,asset)
    for img in bpy.data.images:
        if img.source=='FILE':
            data=Path(img.filepath).read_bytes()
            img.filepath_raw='//../../Textures/'+img.name
            img.pack(data=data,data_len=len(data))
            if not img.packed_file or len(img.packed_file.data)!=len(data):
                raise ValueError('Texture packing failed: '+img.name)
            for record in img.packed_files:
                if not record.filepath.startswith('//'):
                    raise ValueError('Packed image path is not relative')
    bpy.context.view_layer.objects.active=objects[0]
    objects[0].select_set(True)
    for a in bpy.context.screen.areas:
        if a.type!='VIEW_3D':continue
        region=a.spaces.active.region_3d
        region.view_location=sum((Vector(b) for b in objects[0].bound_box),Vector())/8
        region.view_distance=max(objects[0].dimensions)*1.5
        a.spaces.active.clip_start=.001
        a.spaces.active.shading.color_type='TEXTURE'
        a.spaces.active.overlay.show_floor=False
        a.spaces.active.overlay.show_axis_x=False
        a.spaces.active.overlay.show_axis_y=False
    scene.render.engine='CYCLES'
    # The factory Shading workspace persists the local Documents directory in its
    # file browser. A shorter C string alone leaves the previous bytes in the file.
    for screen in bpy.data.screens:
        for area in screen.areas:
            for space in area.spaces:
                if space.type=='FILE_BROWSER' and space.params:
                    params=space.params
                    params.directory=b'/' * max(2,len(params.directory))
                    params.directory=b'//'
                    if params.directory!=b'//':
                        raise ValueError('File browser path must be relative')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(folder/('DIVE_'+asset+'.blend')),compress=True)
    if args.review and args.qa:
        import bx_review
        print('SHEET',bx_review.review([objects[0]],str(folder/'review'),res=330))
    print('RESULT',json.dumps({'asset':asset,'tris':[s['tris'] for s in stats]}))

if __name__=='__main__':main()
