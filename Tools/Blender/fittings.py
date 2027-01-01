"""Architectural and marine details in metres. Joints are fitted to simulation blocks."""
import csv
from thicket import *

def footprint(name):
    with open(Path(__file__).parent/'kit.csv',encoding='utf-8-sig') as f:
        for record in csv.DictReader(f):
            if record['site']!=name:continue
            yield record['part'],tuple(float(record[s]) for s in ('x','y','z','width','height','depth'))

def ring(g,p,r,t,mat,axis=UP,steps=24,sides=7):
    n=V(axis).normalized()
    u=n.cross(NORTH if abs(n.z)<.83 else UP).normalized()
    v=n.cross(u)
    ids=[]
    for i in range(steps):
        a=tau*i/steps;out=u*cos(a)+v*sin(a)
        ids.append([g.point(V(p)+(r+t*cos(tau*j/sides))*out+n*t*sin(tau*j/sides)) for j in range(sides)])
    for i in range(steps):
        a,b=ids[i],ids[(i+1)%steps]
        for j in range(sides):
            k=(j+1)%sides
            g.face([a[j],b[j],b[k],a[k]],mat,True)

def cable(g,start,end,dip,radius,mat='Wire',segments=14):
    start,end=V(start),V(end)
    last=start
    for i in range(1,segments+1):
        t=i/segments
        p=start.lerp(end,t)-UP*(4*dip*t*(1-t))
        g.pipe(last,p,radius,mat,5,caps=False)
        last=p

def ladder(g,key,x,y,z,w,h,d):
    side=RIGHT if w>d else NORTH
    normal=V((0,0,1 if z>0 else -1)) if w>d else V((1 if x>0 else -1,0,0))
    p=V((x,y-h*.5,z))-normal*.224
    g.socket('Climb'+str(key),p+UP*h)
    lod=g.lod
    for s in (-1,1):
        q=p+side*(s*.427)
        g.pipe(q,q+UP*(h+.67),.038,'Signal',8-lod*2)
        if lod<2:
            for t in (.23,h-.22,h+.64):
                a=q+UP*t
                g.pipe(a,a-normal*.279,.033,'Steel' if t<h else 'Signal',7)
            g.pipe(q-normal*.28+UP*h,q-normal*.28+UP*(h+.64),.034,'Signal',7)
    if lod<2:
        for i in range(9):
            c=p+UP*(.24+i*.316)
            g.pipe(c-side*.43,c+side*.43,.031,'Tin' if i<7 else 'Signal',7-lod)

def guard(g,start,end,high,mat,foot=True):
    a,b=V(start),V(end)
    n=math.ceil((a-b).length/2.26)
    if foot:g.beam(a+UP*.087,b+UP*.087,.072,.174,'Weld')
    for h in ([high,.49] if g.lod<2 else [high]):g.beam(a+UP*h,b+UP*h,.061,.061,mat)
    for i in range(0,n+1,2 if g.lod==2 else 1):
        q=a.lerp(b,i/n)
        g.beam(q,q+UP*high,.058,.065,mat)
        if g.lod==0 and foot:
            g.box(q+UP*.113,(.133,.214,.153),'Weld')

def tank(g,x,y,z,w,h,d):
    m=V((x,y-h*.5,z))
    r=w*.489
    n=(32,18,10)[g.lod]
    small=h<=2.1
    g.pipe(m+UP*.072,m+UP*(h-.2),r,'HullGreen' if small else 'Cabin',n)
    g.pipe(m+UP*(h-.209),m+UP*h,r,'Plate',n,r*.75)
    for t in (.08,h*.27,h*.67,h-.22):
        g.pipe(m+UP*t,m+UP*(t+.052),r*1.014,'Weld',n)
    if g.lod<2:
        g.pipe(m+UP*h,m+UP*(h+.075),r*.3,'Steel',14)
        g.pipe(m+NORTH*r,m+NORTH*r+UP*(h*.87),.048,'Rust',8)
        g.pipe(m+NORTH*r+UP*(h*.87),m+NORTH*(r-.22)+UP*(h*.87),.053,'Tin',7)
        if not small:
            for i in range(4):
                t=tau*i/4
                p=m+radial(t)*r
                g.pipe(p,p+UP*h,.09,'Verdigris',6)
            for i in range(14):
                a,b=(tau*i/14,tau*(i+1)/14)
                p=m+UP*(h-.11)
                g.pipe(p+radial(a)*r,p+radial(a)*r+UP*.93,.031,'Tin',5)
                g.pipe(p+radial(a)*r+UP*.93,p+radial(b)*r+UP*.93,.031,'Tin',5)

def cargo(g,index,x,y,z,w,h,d):
    # Corrugated steel sides, ISO corner castings and opposed doors.
    lod=g.lod
    color=['HullRed','HullGreen','HullYard','HullBlue','HullRed','Verdigris'][index%6]
    g.box((x,y,z),(w-.12,h-.092,d-.115),color,.012)
    for s in (-1,1):
        xx=x+s*(w*.5-.045)
        zz=z+s*(d*.5-.043)
        for t in (-1,1):
            yy=y+t*(h*.5-.048)
            g.box((xx,yy,z),(.096,.096,d),'Weld')
            g.box((x,yy,zz),(w,.092,.093),color)
            g.box((xx,y,z+t*(d*.5-.045)),(.113,h,.115),color,.009)
        if lod>=2:continue
        ribs=int(d/.273)
        for i in range(ribs):
            zz=z-d*.5+d*(i+.5)/ribs
            g.box((xx,y,zz),(.075,h-.244,.122),color)
        for side in (-1,1):
            dz=z+side*(d*.5-.028)
            q=x+s*w*.245
            g.box((q,y,dz),(w*.47,h-.247,.063),color,.015)
            for k in (-1,1):
                g.pipe((q+k*.31,y-1.11,dz+side*.055),(q+k*.31,y+1.11,dz+side*.055),.021,'Tin',6)
                if not lod:
                    for m in (-1,0,1):
                        g.box((q+k*.31,y+.94*m,dz+side*.042),(.077,.098,.091),'Steel')
                    g.box((q+k*.25,y-.62,dz+side*.082),(.243,.041,.046),'Steel')
            if not lod:
                for k in (-1,1):
                    for j in (-1,1):
                        plate=(q+k*.51,y+1.2*j,dz+side*.028)
                        g.box(plate,(.147,.156,.086),'Steel')
                        g.box((plate[0],plate[1],plate[2]+side*.044),(.082,.045,.008),'Shade')
        if not lod:
            g.box((x+s*(w*.5-.004),y+.63,z-d*.324),(.029,.31,.59),'Ochre')
            for k in range(3):
                g.box((x+s*(w*.5+.013),y+.697-k*.064,z-d*.324),(.009,.028,.37-.035*k),'Graphite')
    if lod==0:
        for i in range(int(d/.3)):
            g.box((x,y+h*.5-.038,z-d*.5+.18+.3*i),(w-.27,.061,.115),color)

def supply(g,x,y,z,w,h,d):
    g.box((x,y,z),(w-.07,h-.055,d-.07),'Crate',.035)
    for s in (-1,1):
        for t in (-1,1):
            g.box((x+s*(w*.5-.051),y,z+t*(d*.5-.051)),(.107,h,.107),'Drift')
            g.box((x,y+s*(h*.5-.052),z+t*(d*.5-.05)),(w,.105,.093),'Drift')
            g.box((x+s*(w*.5-.047),y+t*(h*.5-.053),z),(.094,.106,d),'Drift')
        if g.lod<2:
            g.beam((x-.42*w,y-.4*h,z+s*d*.499),(x+.42*w,y+.4*h,z+s*d*.499),.113,.042,'Pier')
            g.box((x+s*(w*.5-.15),y+h*.5+.008,z),(.047,.012,d+.04),'Steel')
            g.box((x+s*(w*.5-.15),y,z-d*.5-.007),(.047,h,.026),'Steel')
        if not g.lod:
            for t in (-1,1):
                for v in (-1,1):
                    g.box((x+s*(w*.5-.11),y+t*(h*.5-.052),z+v*(d*.5+.015)),(.226,.094,.035),'Weld')

def hang(g,x,y,z,direction,length,seed):
    if g.lod>1:return
    rng=random.Random(seed)
    point=V((x,y,z))
    out=radial(direction);across=out.cross(UP)
    for i in range(10 if not g.lod else 5):
        d=rng.uniform(.25,1.08)*length
        p=point+across*rng.uniform(-.72,.72)+out*rng.uniform(.031,.28)
        q=p+across*rng.uniform(-.34,.34)-UP*d
        if not g.lod:g.pipe(p,q,.013,'Vine',4,.007)
        for j in range(max(1,math.ceil(d/.65))):
            a=p.lerp(q,j/max(1,d/.65))
            card(g,'BayLaurel',a,-UP*.93+across*rng.uniform(-.43,.43)+out*.105,across,
                 .61+rng.random()*.32,.24,.68,2 if not g.lod else 1,.23,rng.uniform(-.64,.64))
