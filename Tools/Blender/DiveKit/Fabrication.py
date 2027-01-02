"""Static prop fabrication in millimetres. Output objects are metres, Z up, front -Y."""
from math import sin, cos, pi, tau, radians, atan2
import bpy
import bmesh
from mathutils import Vector, Matrix
from Surfaces import uv

X,Y,Z=(Vector(v) for v in [(1,0,0),(0,1,0),(0,0,1)])
I=Matrix.Identity(3)
FRONT=Matrix.Rotation(pi/2,3,'X')
RIGHT=Matrix.Rotation(pi/2,3,'Y')
def rotate(deg,axis='Z'):
    return Matrix.Rotation(radians(deg),3,axis)

def circle(n):
    return [(cos(pi/2+tau*i/n),sin(pi/2+tau*i/n)) for i in range(n)]

def rectangle(w,h,r,segments):
    r=min(r,w*.499,h*.499)
    if r<.04 or segments==0:
        return [(w*.5,h*.5),(-w*.5,h*.5),(-w*.5,-h*.5),(w*.5,-h*.5)]
    points=[]
    for i,(dx,dy) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
        for j in range(segments+1):
            t=(i+j/segments)*pi/2
            points.append((dx*(w*.5-r)+r*cos(t),dy*(h*.5-r)+r*sin(t)))
    return points

def spline(points,steps):
    pts=[Vector(p) for p in points]
    if steps<=1:return pts
    p=[pts[0]*2-pts[1],*pts,pts[-1]*2-pts[-2]]
    result=[]
    for k in range(len(pts)-1):
        a,b,c,d=p[k:k+4]
        for j in range(steps):
            t=j/steps
            result.append(.5*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t))
    return result+[pts[-1]]

def lengths(points):
    out=[0.]
    for a,b in zip(points,points[1:]):out.append(out[-1]+(Vector(a)-Vector(b)).length)
    return [t/out[-1] for t in out]

def planar(points):
    line=Vector(points[1])-Vector(points[0])
    line.normalize()
    normal=(Vector(points[1])-Vector(points[0])).cross(Vector(points[len(points)//2])-Vector(points[0])).normalized()
    if abs(normal.z)>.999:line=X.copy()
    if abs(normal.z)<.01:line=Z.cross(normal).normalized()
    up=normal.cross(line)
    coords=[(line.dot(p),up.dot(p)) for p in points]
    low=[min(z) for z in zip(*coords)]
    high=[max(z) for z in zip(*coords)]
    return [tuple((a[i]-low[i])/max(.001,high[i]-low[i]) for i in (0,1)) for a in coords]

class Fabrication:
    def __init__(self,lod,mirror=False):
        self.lod=lod
        self.mirror=mirror
        self.verts=[]
        self.faces=[]
        self.coords=[]
        self.sections=[]
        self.variant=0

    def choose(self,near,mid,far):
        return (near,mid,far)[self.lod]

    def _face(self,indices,material,pairs):
        self.faces.append(tuple(indices))
        if material in ('rubber','graphite','aged','oxide','olive','gunmetal','steel','brass'):
            for u,v in pairs:
                if self.variant&1:u=1-u
                if self.variant&2:v=1-v
                if self.variant&4:u,v=v,u
                self.coords.append(uv(material,u,v))
        else:
            self.coords.extend(uv(material,u,v) for u,v in pairs)

    def shell(self,mat,rings,*,closed=False,ends=None,heights=None,strip_caps=False):
        """Join ordered cross sections. The two caps can use separate trim regions."""
        m,n=len(rings),len(rings[0])
        assert n>=3 and m>=2 and all(len(r)==n for r in rings)
        start=len(self.verts)
        self.sections.append((start,mat))
        # Opposite sides and individual moulded ribs never repeat the same scuff in lockstep.
        mean=sum((sum(row,Vector()) for row in rings),Vector())/(m*n)
        if self.mirror:mean.x=-mean.x
        self.variant=(round(mean.x*.81)+round(mean.y*1.13)*3+round(mean.z*.95)*7)&7
        for ring in rings:
            self.verts.extend(((-p[0] if self.mirror else p[0])*.001,p[1]*.001,p[2]*.001) for p in ring)
        tv=heights or lengths([r[0] for r in rings]+([rings[0][0]] if closed else []))
        tu=lengths(list(rings[0])+[rings[0][0]])
        for i in range(m if closed else m-1):
            a=start+n*i;b=start+n*((i+1)%m)
            for j in range(n):
                nxt=(j+1)%n
                left,right=tu[j],tu[j+1]
                channel=mat
                if mat=='blade':
                    # Separate upper and lower skin. Keep wear aligned to the physical ribs.
                    if j in (n//2-1,n-1):
                        left,right=0.,.035
                        channel='graphite'
                    else:
                        width=rings[0][n//2-1][0]-rings[0][0][0]
                        left=(rings[0][j][0]-rings[0][0][0])/width
                        right=(rings[0][nxt][0]-rings[0][0][0])/width
                        # Mirror the wear along with the boot, so the pair has distinct surface marks.
                self._face((a+j,a+nxt,b+nxt,b+j),channel,
                           [(left,tv[i]),(right,tv[i]),(right,tv[i+1]),(left,tv[i+1])])
        if not closed:
            for i in [0,-1]:
                idx=start+(m-1 if i else 0)*n
                strip=list(range(idx,idx+n))
                if strip_caps:
                    # Pair both sides of the thin, cambered blade across each scalloped end.
                    assert n%2==0
                    for k in range(n//2-1):
                        a=k/(n//2-1);b=(k+1)/(n//2-1)
                        span=[strip[k],strip[k+1],strip[-k-2],strip[-k-1]]
                        cap_uv=[(a,1),(b,1),(b,0),(a,0)]
                        if i==0:span.reverse();cap_uv.reverse()
                        self._face(span,mat,cap_uv)
                    continue
                coords=planar(rings[i])
                if i==0:strip.reverse();coords.reverse()
                self._face(strip,ends[i] if ends else mat,coords)

    def lathe(self,mat,center,profile,n=None,rot=I,closed=False,ends=None,heights=None):
        cx=Vector(center)
        unit=circle(n or self.choose(32,18,10))
        self.shell(mat,[[cx+rot@Vector((x*r,y*r,h)) for x,y in unit] for h,r in profile],
                   closed=closed,ends=ends,heights=heights)

    def disc(self,mat,center,r,h,rot=I,bevel=0,n=None,ends=None):
        b=min(bevel,h*.42,r*.42)
        z=h/2
        if b and self.lod==0:profile=[(-z,r-b),(-z+b,r),(z-b,r),(z,r-b)]
        else:profile=[(-z,r),(z,r)]
        self.lathe(mat,center,profile,n,rot,ends=ends)

    def torus(self,mat,center,r,t,rot=I,n=None):
        profile=[(t*s,r+t*c) for c,s in circle(self.choose(8,5,4))]
        self.lathe(mat,center,profile,n,rot,closed=True)

    def box(self,mat,center,size,r=1.5,edge=.8,rot=I,sub=None):
        cx=Vector(center)
        w,h,d=size
        sub=self.choose(3,1,0) if sub is None else sub
        e=min(edge,d*.4,r*.80,w*.15,h*.15) if self.lod==0 else 0
        z=d*.5
        profile=[(-z,e),(-z+e,0),(z-e,0),(z,e)] if e else [(-z,0),(z,0)]
        self.shell(mat,[[cx+rot@Vector((x,y,height)) for x,y in rectangle(w-2*inset,h-2*inset,r-inset,sub)]
                        for height,inset in profile])

    def tube(self,mat,points,r,n=None,steps=None,section=None,initial=Z):
        """Sweep a circular hose or custom webbing profile using a transported frame."""
        axis=spline(points,steps or self.choose(4,2,1))
        shape=section or [(r*x,r*y) for x,y in circle(n or self.choose(10,7,5))]
        normal=initial.copy()
        loops=[]
        for i,p in enumerate(axis):
            t=(axis[min(i+1,len(axis)-1)]-axis[max(i-1,0)]).normalized()
            if abs(t.dot(normal))>.98:normal=X.copy() if abs(t.x)<.98 else Y.copy()
            normal=(normal-normal.dot(t)*t).normalized()
            bit=t.cross(normal)
            loops.append([p+normal*x+bit*y for x,y in shape])
        self.shell(mat,loops,heights=lengths(axis))

    def band(self,mat,points,width,depth,initial=Z,steps=None):
        self.tube(mat,points,0,section=rectangle(width,depth,.36*depth,self.choose(1,0,0)),
                  initial=initial,steps=steps)

    def finish(self,name,material,unique_uv=False):
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata(self.verts,[],self.faces)
        if mesh.validate():raise RuntimeError('Invalid input topology: '+name)
        mesh.update()
        layer=mesh.uv_layers.new(name='Surface')
        assert len(layer.data)==len(self.coords)
        layer.data.foreach_set('uv',[z for pair in self.coords for z in pair])
        bm=bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
        bm.normal_update()
        for f in bm.faces:f.smooth=True
        for edge in bm.edges:
            edge.smooth=edge.is_manifold and edge.calc_face_angle(0)<radians(53)
        bmesh.ops.triangulate(bm,faces=bm.faces[:],quad_method='BEAUTY',ngon_method='BEAUTY')
        bm.normal_update()
        # A long concave shell can fool recalc_face_normals at the most distant vertex.
        # Test each independent solid using its signed volume on the final triangles.
        bm.verts.index_update()
        starts={offset:[] for offset,_ in self.sections}
        owner={}
        for i in range(len(bm.verts)):
            if i in starts:current=starts[i]
            owner[i]=current
        for face in bm.faces:owner[face.verts[0].index].append(face)
        for group in starts.values():
            if not group:raise ValueError('Empty section')
            pivot=group[0].verts[0].co
            volume6=sum((f.verts[0].co-pivot).dot((f.verts[1].co-pivot).cross(f.verts[2].co-pivot)) for f in group)
            if volume6<0:bmesh.ops.reverse_faces(bm,faces=group)
            if abs(volume6)<1e-14:raise RuntimeError('Zero volume')
        bm.normal_update()
        invalid=sum(not e.is_manifold for e in bm.edges)
        tiny=sum(f.calc_area()<1.e-13 for f in bm.faces)
        if invalid or tiny:raise RuntimeError(f'{name}: non-manifold={invalid} tiny={tiny}')
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        obj=bpy.data.objects.new(name,mesh)
        bpy.context.collection.objects.link(obj)
        mesh.materials.append(material)
        obj['parts']=len(self.sections)
        obj['lod']=self.lod
        bpy.context.view_layer.objects.active=obj
        obj.select_set(True)
        wn=obj.modifiers.new('Face-weighted highlights','WEIGHTED_NORMAL')
        wn.keep_sharp=True
        wn.weight=37
        wn.mode='FACE_AREA_WITH_ANGLE'
        bpy.ops.object.modifier_apply(modifier=wn.name)
        if unique_uv:
            obj.data.uv_layers.new(name='Unique')
            obj.data.uv_layers.active_index=1
            bpy.ops.object.mode_set(mode='EDIT')
            bpy.ops.mesh.select_all(action='SELECT')
            bpy.ops.uv.smart_project(angle_limit=radians(62),island_margin=.003,area_weight=.1,
                                     margin_method='SCALED',scale_to_bounds=True)
            bpy.ops.object.mode_set(mode='OBJECT')
            obj.data.uv_layers.active_index=0
            obj.data.uv_layers[0].active_render=True
        obj.select_set(False)
        return obj
