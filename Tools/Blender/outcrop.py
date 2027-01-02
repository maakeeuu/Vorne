"""Eroded sea rock, mineral inclusions, freshwater outlet and tide growth."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from thicket import *
from mathutils import noise
import bmesh

def ridges(v,octaves):
    return noise.fractal(v,1.,2.,octaves,noise_basis='PERLIN_ORIGINAL')

def stone(g,p,extent,seed,mat,sub=3,tilt=.12,flat=.78,vein=None):
    bm=bmesh.new()
    bmesh.ops.create_icosphere(bm,subdivisions=sub,radius=1)
    bm.verts.ensure_lookup_table()
    bm.verts.index_update()
    rng=random.Random(seed)
    q=V((rng.random()*81,rng.random()*128,rng.random()*34))
    ids=[]
    seam=[]
    for vert in bm.verts:
        d=vert.co.copy()
        p1=d+q
        r=ridges(p1*1.67,4)*.249+ridges(p1*.74,3)*.153
        x,y,z=[math.copysign(abs(k)**flat,k) for k in d]
        fracture=.028*sin(y*25+x*4+z*.87+r*15)
        u=V((x*(1+fracture)+.08*y,y+tilt*x+tilt*.46*z,z*(1+fracture*.8)-.059*y))
        u*=1+r
        u.y=min(u.y,.921+tilt*(u.x+u.z*.54)+r*.43)
        u.z=min(1+.108*u.y,u.z)
        s=u.y-.27*u.x+.19*u.z+.108*sin(6.9*u.x+2.6*u.z)+r*.26
        distance=min(abs(s-.24),abs(s+.37)*1.62,abs(s-.62)*2.34)
        seam.append(distance)
        if vein:
            u*=1+.023*math.exp(-distance*distance*69)
        ids.append(g.point(V(p)+V((u.x*extent[0],u.y*extent[1],u.z*extent[2]))))
    for face in bm.faces:
        m=mat
        if vein:
            v=sum(seam[t.index] for t in face.verts)/3
            if v<.102+.009*(5-sub)+rng.uniform(-.041,.034):m=vein
            elif v<.145:m='Weld' if vein=='Iron' else 'Limestone'
        g.face([ids[v.index] for v in face.verts],m,sub>=3)
    bm.free()

def deposit(g,ore):
    lod=g.lod
    rng=random.Random(67+ore*433)
    M='Limestone' if not ore else 'Basalt'
    mineral=('','Iron','Sulphur')[ore]
    stone(g,(0,.314,0),(.686,.664,.638),39+ore,M,(5,4,3)[lod],.19 if ore==0 else -.24,.71,mineral)
    for k in range((9,5,2)[lod]):
        pos=radial(k*2.39)*rng.uniform(.43,.88)+UP*rng.uniform(-.041,.094)
        d=rng.uniform(.093,.248)
        stone(g,pos,(d*1.35,d*.84,d),143+k,M,(3,2,1)[lod],.14,.79)
    g.socket('Gather',(0,.52,0))

def shoal(g,key=1):
    for i in range((9,6,3)[g.lod]):
        d=(.51+.27*sin(i*1.9))*(1-i*.069)
        p=radial(i*2.4+key)*i*.12-UP*.063
        stone(g,p,(d,.54*d,d*.92),key*36+i,'Wet' if i%4==0 else 'Limestone',(3,2,1)[g.lod],.14,.63)

def spring(g):
    lod=g.lod
    n=(20,15,12)[lod]
    for i in range(n):
        d=radial(tau*i/n)
        scale=.172+.064*lod
        stone(g,d*.92+UP*.065,(scale*1.45,.32+.1*sin(i*4.1),scale*1.24),
              i+4,'Wet' if i%3 else 'Limestone',(3,2,1)[lod])
    g.pipe((0,-.17,0),(0,.212,0),.9,'Turquoise',40-lod*10)
    g.pipe((0,-.27,.83),(0,1.135,.83),.105,'Verdigris',16-lod*4)
    for y in (.53,.82,1.08):
        g.pipe((0,y,.83),(0,y+.045,.83),.128,'Steel',15-lod*3)
    g.pipe((0,1.055,.83),(0,1.17,.83),.147,'Weld',14-lod*3)
    g.pipe((0,1.103,.83),(0,1.103,.248),.08,'Verdigris',14-lod*3)
    g.pipe((0,1.13,.263),(0,.96,.263),.081,'Brass',15-lod*4)
    g.pipe((0,.989,.263),(0,.952,.263),.091,'Steel',15-lod*4)
    g.pipe((0,.96,.267),(0,.21,.267),.044,'Turquoise',7,.026)
    if lod<2:
        for i in range(4):
            t=i/4*tau
            g.pipe((0,1.3,.83),radial(t)*.18+V((0,1.3,.83)),.015,'Weld',6)
        g.pipe((0,1.09,.83),(0,1.345,.83),.039,'Brass',12)
        for i in range(20):
            a=tau*i/20;b=tau*(i+1)/20
            g.pipe(radial(a)*.168+V((0,1.3,.83)),radial(b)*.168+V((0,1.3,.83)),.021,'Petrol',6)
        for i in range(4):
            g.pivot=V(((-1)**i*(.89+i*.142),.03,.86*cos(i)))
            fern(g,.47+(i%3)*.11)
            g.pivot=V((0,0,0))
    g.socket('Gather',(0,.54,0))
    g.socket('Splash',(0,.216,.268))

def strata(g,rubble=False):
    rng=random.Random(741 if rubble else 412)
    if not rubble:
        for i in range((5,4,3)[g.lod]):
            w=rng.uniform(.581,1.438)
            p=V((rng.uniform(-.661,.661),.134-i*.022,-.696+i*.324))
            stone(g,p,(w,rng.uniform(.171,.274),rng.uniform(.376,.612)),
                  704+i,'Limestone' if i in (0,1,3) else 'Basalt',(3,2,1)[g.lod],.141,.51)
    for i in range((13,7,3)[g.lod]):
        d=rng.uniform(.061,.381)
        p=V((rng.uniform(-.988,.988),rng.uniform(.108,.199),rng.uniform(-.947,.846)))
        stone(g,p,(d*.98,.581*d,d*.874),611+i,'Basalt' if i%3 else 'Limestone',2 if not g.lod else 1,.137,.74)

def reed(g):
    rng=random.Random(16)
    for i in range((26,13,6)[g.lod]):
        a=i*2.39
        out=radial(a)
        t=rng.uniform(.19,.62)
        p=out*rng.uniform(.01,.329)-UP*.06
        v=out*rng.uniform(.048,.462)+UP*t
        if g.lod==0 and i<6:
            g.pipe(p,p+v,.0039,'Moss',4,.0021)
            g.pipe(p+v,p+v+UP*.071,.011,'Cork',4,.0037)
        card(g,'Sedge' if i%4 else 'Dune',p,v,out.cross(UP),rng.uniform(.253,.454),-.31,.46,
             2 if not g.lod else 1,.06,.616)

def kelp(g):
    lod=g.lod
    for j in range((13,8,4)[lod]):
        d=radial(j*2.4)
        p=d*(.37+(j%3)*.15)-UP*.11
        s=.9+.71*(j%4)
        for i in range((3,2,1)[lod]):
            card(g,'Bracken',p,UP*s*(1-i*.27)+d*.4,d.cross(UP),.39,-.6,2.1,5-lod,.23,i*2.2)
    for k in range((9,5,2)[lod]):
        u=radial(k*2.42)
        p=u*.48-UP*.1
        q=p+UP*(.35+k*.039)+u*.24
        g.pipe(p,q,.07,'Coral',6-lod,.04)
        for i in range(3-lod):
            a=p.lerp(q,.56+i*.12)
            g.pipe(a,a+radial(k+i*2.5)*.24+UP*.2,.04,'SeaFan',4,.018)

if __name__=='__main__':
    reset()
    b=Batch('Outcrop')
    for j,k in enumerate(('Stone','Iron','Sulfur')):
        b.add('ENV_'+k,lambda g:deposit(g,j),4,(.081,.025,.0045))
    b.add('ENV_Spring',spring,5,(.108,.033,.005))
    b.add('ENV_Shoal',shoal,4,(.07,.028,.007))
    b.add('ENV_Kelp',kelp,5,(.08,.04,.018))
    b.add('ENV_Strata',strata,5,(.16,.075,.011))
    b.add('ENV_Scree',lambda g:strata(g,True),4,(.157,.089,.017))
    b.add('ENV_Reed',reed,3,(.083,.028,.017))
    b.finish()
