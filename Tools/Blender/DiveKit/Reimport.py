"""Read the actual exported file in an empty Blender process and verify the round trip."""
from pathlib import Path
import sys,bpy,json
from mathutils import Vector
src=Path(__file__).parent.resolve()
sys.path.insert(0,str(src))
from Quality import check_mesh,validate

def mm(a,b):return round((Vector(a)-Vector(b)).length*1000,7)
def xyz(v):return [round(float(c),6) for c in v]
def verify(model):
    record=json.loads(model.with_suffix('.json').read_text(encoding='utf-8'))
    name=record['asset']
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(model),use_custom_normals=True,use_image_search=False,
                             use_anim=False,global_scale=1.0,axis_forward='-Z',axis_up='Y')
    objs=list(bpy.context.scene.objects)
    assert len(objs)==len(record['markers'])+3
    summary=dict(asset=name,levels=[],sockets=[],passed=True)
    for i,expected in enumerate(record['models']):
        ob=bpy.data.objects['DIVE_'+name+'_LOD'+str(i)]
        assert ob.type=='MESH'
        qc=check_mesh(ob)
        v=[ob.matrix_world@p.co for p in ob.data.vertices]
        low=xyz([min(p[k] for p in v) for k in range(3)])
        high=xyz([max(p[k] for p in v) for k in range(3)])
        err=max(mm(low,expected['min']),mm(high,expected['max']))
        ok=(err<.1 and qc['triangles']==expected['triangles'] and validate(qc)
            and max(abs(k-1) for k in ob.scale)<.00001)
        summary['levels'].append(dict(lod=i,min=low,max=high,mm_error=err,pass_gate=ok,qc=qc))
        if not ok:summary['passed']=False
    for marker in record['markers']:
        ob=bpy.data.objects[marker['name']]
        p=xyz(ob.matrix_world.translation)
        err=mm(p,marker['position'])
        summary['sockets'].append(dict(name=ob.name,pos=p,mm_error=err))
        if err>.05:summary['passed']=False
    print('READ',name,summary['passed'],[p['mm_error'] for p in summary['levels']],
          [p['mm_error'] for p in summary['sockets']])
    if not summary['passed']:print('DETAIL',json.dumps(summary)[:750])
    model.with_name('import.json').write_text(json.dumps(summary,indent=2)+'\n',encoding='utf-8')
    return summary['passed']

if __name__=='__main__':
    args=sys.argv[sys.argv.index('--')+1:]
    paths=[Path(a) for a in args] if args else list((src/'Built').glob('*/DIVE_*.fbx'))
    results=[verify(f) for f in paths]
    if not paths or not all(results):raise RuntimeError('FBX round trip failed')
