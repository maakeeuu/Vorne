"""Profile modelling for curved hulls, rigging, gaskets, textiles and machined parts."""
from fittings import *
from mathutils.geometry import interpolate_bezier

def spow(t,p):return math.copysign(abs(t)**p,t)

def path(points,steps):
    if steps==1:return [V(p) for p in points]
    seq=[V(p) for p in points];out=[]
    for i,(a,b) in enumerate(zip(seq,seq[1:])):
        p=seq[max(0,i-1)]
        q=seq[min(len(seq)-1,i+2)]
        out.extend(interpolate_bezier(a,a+(b-p)*.162,b-(q-a)*.162,b,steps+1)[:-1])
    out.append(seq[-1])
    return out

def tube(g,points,r,mat,sides=8,caps=True,closed=False,sweep=1,axis=None,stretch=1):
    """Rotation-minimising sections along a variable-radius path, wrapped UVs."""
    points=path(points,sweep)
    w=axis or UP
    if closed:points=[*points,points[0]]
    old=None;length=0.
    fixed=not callable(r)
    for i,q in enumerate(points):
        previous=points[i-1] if i>0 else points[-2] if closed else q
        nxt=points[i+1] if i+1<len(points) else points[1] if closed else q
        v=(nxt-previous).normalized()
        if abs(w.dot(v))>.989:w=NORTH if abs(v.z)<.87 else RIGHT
        across=v.cross(w).normalized()
        w=across.cross(v)
        radius=r if fixed else r(i/(len(points)-1))
        ring=[g.point(q+(w*cos(j*tau/sides)+across*sin(j*tau/sides))*radius) for j in range(sides)]
        if old is not None:
            span=length+(q-previous).length
            for j in range(sides):
                k=(j+1)%sides
                a,b=j*tau*radius/sides,(j+1)*tau*radius/sides
                g.face([old[j],old[k],ring[k],ring[j]],mat,True,
                    uv=[(a,length*stretch),(b,length*stretch),(b,span*stretch),(a,span*stretch)])
            length=span
        elif caps and not closed:g.face(ring,mat,flip=True)
        old=ring
    if caps and not closed:g.face(old,mat)

def lathe(g,p,axis,profile,mat,n=24,caps=True):
    """Profile of (axial distance, radius). One label per section optional."""
    axis=V(axis).normalized()
    u=axis.cross(RIGHT if abs(axis.x)<.8 else NORTH).normalized()
    v=axis.cross(u)
    rings=[]
    for h,r in profile:
        rings.append([V(p)+axis*h+r*(u*cos(i*tau/n)+v*sin(i*tau/n)) for i in range(n)])
    g.bands(rings,mat,caps,True)

def arc(g,p,axis,r,t,material,start=0,end=tau,n=28,sides=7):
    a=V(axis).normalized()
    u=RIGHT if abs(a.x)<.8 else UP
    v=a.cross(u).normalized()
    u=v.cross(a)
    po=[V(p)+r*(u*cos(start+(end-start)*k/n)+v*sin(start+(end-start)*k/n)) for k in range(n+1)]
    tube(g,po,t,material,sides,axis=a,caps=(end-start)<tau-.001)

def oval(g,p,horiz,vertical,w,h,thickness,mat,count=24,power=.67):
    points=[p+horiz*w*spow(cos(i*tau/count),power)+vertical*h*spow(sin(i*tau/count),power) for i in range(count)]
    tube(g,points,thickness,mat,6,closed=True,axis=horiz.cross(vertical))

def woven(g,points,direction,width,thick,mat,steps=1,stitch=False):
    """Backed webbing with a continuous weave and two loose stitched selvedges."""
    samples=path(points,steps)
    bands=[];edges=[];w=V(direction).normalized()
    for i,p in enumerate(samples):
        tangent=(samples[min(len(samples)-1,i+1)]-samples[max(0,i-1)]).normalized()
        z=tangent.cross(w).normalized()
        w=z.cross(tangent)
        bands.append([p+w*(a*width*.5)+z*(b*thick*.5)
           for a,b in [(-1,-1),(1,-1),(1,1),(-1,1)]])
        edges.append([p+w*width*.408*s-z*thick*.53 for s in (-1,1)])
    g.bands(bands,mat)
    if not g.lod and stitch:
        for i in (0,1):
            tube(g,[q[i] for q in edges],.00093,'Thread',4)

def eye(g,p,normal,scale=1,material='Brass'):
    p=V(p);n=V(normal)
    rings=(16,10,6)[g.lod]
    g.pipe(p-n*.006*scale,p+n*.001*scale,.022*scale,'Rubber',rings)
    if g.lod<2:arc(g,p+n*.0012*scale,n,.014*scale,.0047*scale,material,n=rings,sides=6-g.lod)

def hexagon(g,p,normal,r,mat='Steel',washer=True):
    n=V(normal)
    if washer:g.pipe(p-n*r*.11,p+n*r*.25,r*1.374,'Graphite',10)
    if g.lod==0:lathe(g,p,n,[(r*.13,r*.95),(r*.65,r),(r*.81,r*.813)],mat,6)
    else:g.pipe(p,p+n*r*.71,r,mat,6,smooth=False)
