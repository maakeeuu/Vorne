"""Shipping geometry checks. No external library or network dependencies."""
import bpy
from mathutils.bvhtree import BVHTree

def signed2(a,b,c):
    return (b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x)

def check_unique(ob):
    """UV0 intentionally shares trim areas. Only the secondary UV must be unique."""
    mesh=ob.data
    if mesh.uv_layers[1].name!='Unique':raise ValueError('Missing Unique UV')
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=ob
    ob.select_set(True)
    index=mesh.uv_layers.active_index
    settings=bpy.context.scene.tool_settings
    sync=settings.use_uv_select_sync
    mode=tuple(settings.mesh_select_mode)
    try:
        mesh.uv_layers.active_index=1
        settings.use_uv_select_sync=True
        settings.mesh_select_mode=(False,False,True)
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='DESELECT')
        if 'FINISHED' not in bpy.ops.uv.select_overlap(extend=False):
            raise ValueError('Could not inspect UV islands')
        bpy.ops.object.mode_set(mode='OBJECT')
        return sum(face.select for face in mesh.polygons)
    finally:
        if ob.mode=='EDIT':bpy.ops.object.mode_set(mode='OBJECT')
        mesh.uv_layers.active_index=index
        settings.mesh_select_mode=mode
        settings.use_uv_select_sync=sync
        ob.select_set(False)


def check_mesh(ob,sections=None):
    """Report topology, directional normals, UVs and overlaps within each subpart."""
    mesh=ob.data
    if not mesh.has_custom_normals:raise ValueError('Missing split normals')
    if len(mesh.uv_layers)!=2:raise ValueError('Expected Surface and Unique')
    if any(len(p.vertices)!=3 for p in mesh.polygons):raise ValueError('Non-triangular face')
    coords=[v.co.copy() for v in mesh.vertices]
    polys=[tuple(p.vertices) for p in mesh.polygons]
    tree=BVHTree.FromPolygons(coords,polys,all_triangles=True)
    stats=dict(vertices=len(coords),triangles=len(polys))
    if sections is not None:
        stats['unique_overlap_faces']=check_unique(ob)
        owner=[]
        for start,(idx,mat) in enumerate(sections):
            stop=sections[start+1][0] if start+1<len(sections) else len(coords)
            owner.extend([start]*(stop-idx))
        same_part=[(a,b) for a,b in tree.overlap(tree)
                  if a<b and owner[polys[a][0]]==owner[polys[b][0]]
                  and not set(polys[a])&set(polys[b])]
        stats['self_contacts']=len(same_part)
    stats['invalid_normals']=sum(not .98<n.vector.length<1.02 for n in mesh.corner_normals)
    stats['uv_layers']=[]
    for layer in mesh.uv_layers:
        uv=[v.uv.copy() for v in layer.data]
        triangles=[[uv[k] for k in face.loop_indices] for face in mesh.polygons]
        areas=[abs(signed2(*tri))*.5 for tri in triangles]
        stats['uv_layers'].append(dict(channel=layer.name,area=round(sum(areas),6),
                       degenerate=sum(a<1e-14 for a in areas),
                       outside=sum(not (0<=p.x<=1 and 0<=p.y<=1) for p in uv)))
    return stats

def validate(record):
    if any(record.get(k,0) for k in ('self_contacts','invalid_normals','unique_overlap_faces')):return False
    return all(not uv['degenerate'] and not uv['outside'] for uv in record['uv_layers'])
