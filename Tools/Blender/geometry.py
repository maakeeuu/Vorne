"""Metric authoring in engine coordinates. Store the Blender mesh in Z-up.
Repetition of atlas-free PBR tiles is intentional. UVs are projected by face in metres.
"""
from pathlib import Path
import math, struct, itertools, gzip, random, json, os, sys
from math import sin, cos, pi, tau
import bpy
from mathutils import Vector as V

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'VORNE/Assets/Vorne/Art'
LOCAL = ROOT / 'SourceArt/Local'
LOCAL.mkdir(parents=True, exist_ok=True)
OUT = LOCAL / 'Export'
OUT.mkdir(exist_ok=True)
UP = V((0,1,0))
RIGHT = V((1,0,0))
NORTH = V((0,0,1))
swatch = json.loads((Path(__file__).parent/'palette.json').read_text('utf8'))
mats = {}
def color(value):
    rgb = [int(value[i:i+2],16)/255 for i in (0,2,4)]
    return (*(x/12.92 if x<.04045 else ((x+.055)/1.055)**2.4 for x in rgb),1)

def material(name):
    if name not in mats:
        props = swatch[name]
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        shader = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
        shader.inputs['Base Color'].default_value = m.diffuse_color = color(props[0])
        shader.inputs['Roughness'].default_value = 1-props[1]
        shader.inputs['Metallic'].default_value = props[2]
        if len(props)>3:
            nodes=m.node_tree.nodes
            link=m.node_tree.links.new
            tex,unit,tint=props[3:6]
            foliage=tex.startswith('@')
            inhouse=tex.startswith('#')
            def source(layer,x,y,raw):
                if foliage:
                    filename=ART/'Botany'/(tex[1:]+('_N' if raw else '')+'.png')
                elif inhouse:
                    suffix={'diff':'','nor_gl':'_N','arm':'_M'}[layer]
                    filename=ART/'Coatings'/(tex[1:]+suffix+'.png')
                else:
                    filename=sorted((ART/'Surfaces').glob(tex+'_'+layer+'*_?k.jpg'))[-1]
                im=bpy.data.images.load(str(filename),check_existing=True)
                if raw:im.colorspace_settings.name='Non-Color'
                if layer=='arm' and inhouse:im.alpha_mode='CHANNEL_PACKED'
                n=nodes.new('ShaderNodeTexImage');n.location=(x,y);n.image=im
                link(mapping.outputs[0],n.inputs[0])
                return n
            uv=nodes.new('ShaderNodeTexCoord');uv.location=(-1200,0)
            mapping=nodes.new('ShaderNodeMapping');mapping.location=(-1000,0)
            mapping.inputs['Scale'].default_value=(1/unit,1/unit,1/unit)
            link(uv.outputs['UV'],mapping.inputs['Vector'])
            albedo=source('diff',-770,370,False)
            mix=nodes.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.location=(-340,370)
            mix.inputs[0].default_value=1
            mix.inputs[2].default_value=color(tint)
            link(albedo.outputs[0],mix.inputs[1]);link(mix.outputs[0],shader.inputs['Base Color'])
            bump=source('nor_gl',-770,-20,True)
            n=nodes.new('ShaderNodeNormalMap');n.location=(-320,-30)
            n.inputs[0].default_value=.68 if foliage else 1.46 if 'denim' in tex else 1.12 if inhouse else .95
            link(bump.outputs[0],n.inputs['Color']);link(n.outputs[0],shader.inputs['Normal'])
            if foliage:
                link(albedo.outputs['Alpha'],shader.inputs['Alpha'])
                shader.inputs['Subsurface Weight'].default_value=.033
            else:
                packed=source('arm',-770,-375,True)
                split=nodes.new('ShaderNodeSeparateColor');split.location=(-325,-338)
                link(packed.outputs[0],split.inputs[0])
                if inhouse:
                    inv=nodes.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.location=(-125,-452)
                    inv.inputs[0].default_value=1
                    link(packed.outputs['Alpha'],inv.inputs[1]);link(inv.outputs[0],shader.inputs['Roughness'])
                    link(split.outputs[0],shader.inputs['Metallic'])
                else:
                    link(split.outputs[1],shader.inputs['Roughness'])
                    link(split.outputs[2],shader.inputs['Metallic'])
        mats[name] = m
    return mats[name]

def to_b(p):
    return p[0],-p[2],p[1]

def to_u(p):
    return p[0],p[2],-p[1]

class Form:
    def __init__(self,lod,seed=1):
        self.lod=lod
        self.r=random.Random(seed)
        self.pts=[]
        self.faces=[]
        self.labels=[]
        self.smooth=[]
        self.sockets={}
        self.explicit_uv={}
        self.stencil={}
        self.pivot=V((0,0,0))
        self.turn=0
        self.unit=1

    def socket(self,name,position):
        assert name not in self.sockets
        self.sockets[name]=tuple(self.world(position))

    def world(self,v):
        x,y,z=v
        c,s=cos(self.turn),sin(self.turn)
        return self.pivot+V((c*x+s*z,y,c*z-s*x))*self.unit

    def point(self,p):
        ix=len(self.pts)
        self.pts.append(to_b(self.world(p)))
        return ix

    def face(self,verts,mat,smooth=False,flip=False,uv=None):
        if uv is not None:
            self.explicit_uv[len(self.faces)]=list(reversed(uv)) if flip else uv
        self.faces.append(tuple(reversed(verts)) if flip else tuple(verts))
        self.labels.append(mat)
        self.smooth.append(smooth)

    def shape(self,points,faces,mat,smooth=False):
        ids=[self.point(p) for p in points]
        for face in faces:
            self.face([ids[j] for j in face],mat,smooth)

    def bands(self,loops,mat,caps=True,smooth=False):
        # Clockwise rings in (x,z) for a top normal in the positive y direction.
        indices=[[self.point(p) for p in ring] for ring in loops]
        n=len(indices[0])
        for k,(a,b) in enumerate(zip(indices,indices[1:])):
            m=mat if isinstance(mat,str) else mat[k]
            for i in range(n):
                j=(i+1)%n
                self.face([a[i],a[j],b[j],b[i]],m,smooth)
        if caps:
            self.face(indices[0],mat if isinstance(mat,str) else mat[0],flip=True)
            self.face(indices[-1],mat if isinstance(mat,str) else mat[-1])

    def box(self,p,size,mat,bevel=0,angle=0):
        x,y,z=p
        a,b,c=(v/2 for v in size)
        if min(a,b,c)<.00001: raise ValueError((p,size,mat))
        e=min(bevel,min(a,b,c)*.75) if not self.lod else 0
        if not e and not angle:
            i=len(self.pts)
            for h in (y-b,y+b):
                for u,v in ((-a,-c),(-a,c),(a,c),(a,-c)):
                    self.point((x+u,h,z+v))
            for face in ((3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)):
                self.face([i+k for k in face],mat)
            return
        cs,sn=cos(angle),sin(angle)
        def rect(h,w,d,r):
            seq=[(-w,-d),(-w,d),(w,d),(w,-d)] if not r else [
                (-w,-d+r),(-w,d-r),(-w+r,d),(w-r,d),(w,d-r),(w,-d+r),(w-r,-d),(-w+r,-d)]
            return [(x+cs*u+sn*v,y+h,z+cs*v-sn*u) for u,v in seq]
        rings=[rect(-b,a,c,0),rect(b,a,c,0)]
        if e:
            rings=[rect(-b,a-e,c-e,e*.22),rect(-b+e,a,c,e),
                   rect(b-e,a,c,e),rect(b,a-e,c-e,e*.22)]
        self.bands(rings,mat)

    def pipe(self,a,b,radius,mat,n=10,end=None,smooth=True,caps=True):
        a,b=V(a),V(b)
        f=(b-a).normalized()
        if f.length_squared<.5:raise ValueError((a,b,mat))
        u=f.cross(NORTH if abs(f.z)<.87 else RIGHT).normalized()
        v=f.cross(u)
        n=max(3,n)
        dirs=[u*cos(tau*i/n)+v*sin(tau*i/n) for i in range(n)]
        self.bands([[a+d*radius for d in dirs],[b+d*(end or radius) for d in dirs]],mat,caps,smooth)

    def beam(self,a,b,width,depth,mat,side=None):
        a,b=V(a),V(b)
        f=(b-a).normalized()
        u=f.cross((UP if abs(f.y)<.98 else RIGHT) if side is None else V(side)).normalized()
        v=f.cross(u)
        self.bands([[pt+u*(s*width/2)+v*(t*depth/2) for s,t in ((-1,-1),(1,-1),(1,1),(-1,1))]
                    for pt in (a,b)],mat)

    def orb(self,p,size,mat,n=9,rings=6,noise=0,smooth=True):
        x,y,z=p
        a,b,c=size
        loops=[]
        for j in range(rings):
            t=pi*((j+.27)/(rings-.46)-.5)
            ring=[]
            for i in range(n):
                u=tau*(i+.22*(j%2))/n
                r=1+self.r.uniform(-noise,noise) if noise else 1
                ring.append((x+a*cos(t)*cos(u)*r,y+b*sin(t)*(r+1)*.5,z-c*cos(t)*sin(u)*r))
            loops.append(ring)
        self.bands(loops,mat,smooth=smooth)

    def ribbon(self,spine,side,widths,mat,arch=.28):
        strips=[]
        d=V(side).normalized()
        for p,w in zip(spine,widths):
            p=V(p)
            verts=[self.point(p-d*w),self.point(p+UP*(arch*w)),self.point(p+d*w)]
            strips.append(verts)
        for a,b in zip(strips,strips[1:]):
            for k in (0,1):
                f=[a[k],b[k],b[k+1],a[k+1]]
                self.face(f,mat,True)

    def mesh(self,name,collection):
        m=bpy.data.meshes.new(name)
        m.from_pydata(self.pts,[],self.faces)
        labels=list(dict.fromkeys(self.labels))
        for label in labels:m.materials.append(material(label))
        ids={k:j for j,k in enumerate(labels)}
        m.polygons.foreach_set('material_index',[ids[k] for k in self.labels])
        m.polygons.foreach_set('use_smooth',self.smooth)
        m.update()
        if m.validate(verbose=True):raise ValueError('Blender repaired mesh '+name)
        uv=m.uv_layers.new(name='SurfaceMetres')
        coords=[0.]*(2*len(m.loops))
        for poly in m.polygons:
            if poly.index in self.explicit_uv:
                for j,st in zip(poly.loop_indices,self.explicit_uv[poly.index]):
                    coords[2*j],coords[2*j+1]=st
                continue
            n=poly.normal
            ax=max(range(3),key=lambda j:abs(n[j]))
            # Project parts in shared metre coordinates. Keep Y-up vertical across seams.
            for j in poly.loop_indices:
                px,py,pz=self.pts[m.loops[j].vertex_index]
                if ax==2:u,v=px,py
                elif ax==0:u,v=py,pz
                else:u,v=px,pz
                coords[j*2]=u
                coords[j*2+1]=v
        uv.data.foreach_set('uv',coords)
        m.update()
        obj=bpy.data.objects.new(name,m)
        collection.objects.link(obj)
        return obj

def write_name(f,key):
    s=key.encode('ascii')
    f.write(bytes([len(s)]));f.write(s)

def export_level(f,obj,stencil):
    m=obj.data
    m.calc_loop_triangles()
    uv=m.uv_layers.active.data
    normals=m.corner_normals
    keys={}
    points=bytearray()
    groups=[[] for mat in m.materials]
    for tri in m.loop_triangles:
        if tri.area<2.e-11:
            raise ValueError(('zero area',obj.name,tri.index))
        bucket=groups[tri.material_index]
        for i in tri.loops:
            vertex=m.loops[i].vertex_index
            pos=stencil[vertex] if vertex in stencil else to_u(m.vertices[vertex].co)
            norm=to_u(normals[i].vector)
            if sum(v*v for v in norm)<.8: norm=to_u(tri.normal)
            key=struct.pack('<8f',*pos,*norm,*uv[i].uv)
            if key not in keys:
                keys[key]=len(keys)
                points.extend(key)
            bucket.append(keys[key])
    f.write(struct.pack('<i',len(keys)));f.write(points)
    f.write(struct.pack('<i',len(groups)))
    for mat,group in zip(m.materials,groups):
        write_name(f,mat.name)
        f.write(struct.pack('<i',len(group)))
        f.write(struct.pack('<%di'%len(group),*group))
    return len(m.loop_triangles),len(keys),len(groups)

class Batch:
    def __init__(self,title):
        self.title=title
        self.records=[]
        self.slot=0
        self.x=0
        self.z=0

    def add(self,name,build,space=12,thresholds=(.16,.045,.009)):
        col=bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(col)
        tris=[]
        filename=OUT/(name+'.vmesh')
        if self.x+space>192:self.z+=90;self.x=0
        pos=to_b((self.x+space*.5,0,self.z))
        with open(str(filename)+'.tmp','wb') as raw,gzip.GzipFile(filename='',fileobj=raw,mode='wb',mtime=0,compresslevel=5) as f:
            f.write(b'VME1'); f.write(struct.pack('<3f',*thresholds))
            for lod in range(3):
                g=Form(lod,37)
                build(g)
                o=g.mesh(name+'_LOD'+str(lod),col)
                o.location=pos
                o.hide_render=lod>0;o.hide_viewport=lod>0
                t,v,subs=export_level(f,o,g.stencil)
                tris.append(t)
                if not lod:
                    sockets=g.sockets
                    materials=subs
                    for k,p in sockets.items():
                        item=bpy.data.objects.new('SOCK_'+name+'_'+k,None)
                        col.objects.link(item)
                        item.location=V(to_b(p))+V(pos)
                        item.empty_display_size=.11
            f.write(struct.pack('<i',len(sockets)))
            for key,pt in sockets.items():
                write_name(f,key);f.write(struct.pack('<3f',*pt))
        if not tris[0]>=tris[1]>=tris[2]:
            raise ValueError((name,tris))
        os.replace(str(filename)+'.tmp',filename)
        self.records.append((name,*tris,materials,len(sockets),filename.stat().st_size))
        print('VORNE',name,tris,materials,len(sockets))
        self.slot+=1;self.x+=space

    def finish(self):
        bpy.context.view_layer.update()
        area=next((x for x in bpy.context.screen.areas if x.type=='VIEW_3D'),None)
        if area:
            view=area.spaces.active
            view.shading.color_type='MATERIAL'
            view.overlay.show_extras=False
            view.overlay.show_floor=False
            view.region_3d.view_distance=76
            view.region_3d.view_location=(41,-3,6)
            view.clip_end=3500
        out=LOCAL/(self.title+'.blend')
        bpy.context.preferences.filepaths.save_version=0
        bpy.ops.wm.save_as_mainfile(filepath=str(out),compress=True)
        csv=LOCAL/(self.title+'.csv')
        with csv.open('w',encoding='utf8') as f:
            f.write('name,tri0,tri1,tri2,materials,sockets,bytes\n')
            for record in self.records:f.write(','.join(str(k) for k in record)+'\n')
        with (LOCAL/'materials.csv').open('w',encoding='utf8') as f:
            for key,props in swatch.items():f.write(key+','+','.join(str(k) for k in props)+'\n')
        print('VORNE Batch saved',len(self.records),out.name)

def reset():
    if not bpy.app.background or '--factory-startup' not in sys.argv:
        raise RuntimeError('Run in a separate Blender background process with factory startup.')
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system='METRIC'
    bpy.context.scene.unit_settings.scale_length=1
