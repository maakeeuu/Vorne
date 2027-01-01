"""Salt-wind canopy models. Skeleton growth and the card textures are original."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from geometry import *
from mathutils import Quaternion

def radial(t):return V((sin(t),0,cos(t)))

def stem(g,path,radii,sides,mat='CamphorBark',rough=.09,phase=0):
    last=None
    across=RIGHT.copy()
    length=0.
    rpt=swatch[mat][4]
    wrap=(radii[0]*.78+radii[-1]*.22)*tau
    for j,(p,r) in enumerate(zip(path,radii)):
        f=(path[min(j+1,len(path)-1)]-path[max(0,j-1)]).normalized()
        if abs(f.dot(across))>.986:across=NORTH.copy()
        tang=f.cross(across).normalized()
        across=tang.cross(f)
        points=[]
        for i in range(sides):
            a=tau*i/sides
            radius=r*(1+rough*(.66*sin(5*a+phase+j*.29)+.54*cos(7*a+j*.14)+.49*sin(2*a-j*.48)))
            points.append(g.point(p+(across*cos(a)+tang*sin(a))*radius))
        if last:
            dist=length+(p-path[j-1]).length
            for i in range(sides):
                k=(i+1)%sides
                u,v=wrap*i/sides,wrap*(i+1)/sides
                g.face([last[i],last[k],points[k],points[i]],mat,True,
                       uv=((u,length),(v,length),(v,dist),(u,dist)))
            length=dist
        else:g.face(points,mat,flip=True)
        last=points
    g.face(last,mat)

def card(g,mat,start,aim,side,span,bow=-.2,roll=0,steps=2,bend=.115,tilt=0):
    f=aim.normalized()
    if abs(f.dot(side.normalized()))>.995:side=RIGHT if abs(f.x)<.8 else NORTH
    normal=f.cross(side).normalized()
    right=normal.cross(f)
    old=None
    cols=2 if steps>1 else 1
    for i in range(steps+1):
        t=i/steps
        axis=Quaternion(f,tilt+roll*(t-.5))@right
        q=start+aim*t+UP*(bow*t*(t-1))
        ring=[]
        for j in range(cols+1):
            u=j/cols
            offset=(u-.5)*span
            p=q+axis*offset-normal*(bend*abs(offset))
            ring.append(g.point(p))
        if old:
            for j in range(cols):
                a=j/cols;b=(j+1)/cols
                g.face((old[j],ring[j],ring[j+1],old[j+1]),mat,True,
                       uv=((a,t-1/steps),(a,t),(b,t),(b,t-1/steps)))
        old=ring

def roots(g,trunk,base=1):
    if g.lod==2:return
    rng=random.Random(741)
    for k in range(11 if not g.lod else 7):
        a=k*2.39
        d=radial(a)
        end=radial(a+rng.uniform(-.45,.45))
        f=rng.uniform(.78,1.31)
        path=[trunk*.45+d*base*.09,d*.28*base+UP*.34*f,d*.51*base+UP*.104,
              (d*.5+end*.36)*base-UP*.065,end*base*f-UP*.29]
        stem(g,path,[v*base for v in (.11,.144,.11,.064,.016)],9-g.lod*4,'Root',.17,k)

def canopy(g,seed,spread=1,h=1,lean=.1):
    layout=random.Random(seed)
    lod=g.lod
    bend=radial(seed*1.52)
    crown=V((.15,3.16*h,.1))
    def point(t):
        curve=bend*(.14*sin(t*4.4)+lean*t*t*1.9)+radial(1.7*seed)*(.046*cos(6.31*t))
        return UP*(-.45+3.68*t*h)+curve
    n=(20,10,5)[lod]
    path=[point(i/n) for i in range(n+1)]
    stem(g,path,[.205+.39*max(0,1-t*4.9)**2+.083*(1-t)+.058*max(0,t-.86)*6.8
                 for t in (i/n for i in range(n+1))],(17,10,6)[lod],rough=.115)
    roots(g,point(.435))
    for k in range(9):
        rng=random.Random(seed*173+k*121)
        a=k*2.4+rng.uniform(-.21,.21)
        d=radial(a);horiz=radial(a+1.57)
        f=k/8
        branch=point(.726+f*.245)
        radius=spread*(3.46-1.99*f*f)*rng.uniform(.84,1.21)
        terminal=d*radius+UP*h*(4.15+f*3.86+rng.uniform(-.54,.56))+bend*(1.9*lean)
        joints=[branch,branch.lerp(terminal,.13)+UP*.24,branch.lerp(terminal,.42)+horiz*.21,
                branch.lerp(terminal,.61)+UP*.51+horiz*.11,terminal-UP*.45+d*.08,terminal]
        if lod==2:
            stem(g,[joints[0],joints[2],terminal],[.15,.095,.032],4)
        else:
            stem(g,joints,[.161,.131,.112,.088,.048,.014],(9,5)[lod],rough=.117,phase=k)
        for j in range((8,6,3)[lod]):
            leaf_rng=random.Random(4000*seed+k*93+j)
            near=joints[2+j%3]
            w=radial(a+(j-2.5)*.81+leaf_rng.uniform(-.15,.15))
            tip=near.lerp(terminal,.37)+w*leaf_rng.uniform(.46,1.36)+UP*leaf_rng.uniform(-.16,1.34)
            knot=near.lerp(tip,.43)+UP*leaf_rng.uniform(-.11,.36)
            if lod==0:stem(g,[near,knot,tip],[.061,.034,.012],6,phase=j)
            elif lod==1:stem(g,[near,tip],[.053,.011],4)
            for m in range((7,5,4)[lod]):
                start=tip if m<5 else knot
                side=radial(a+m*2.44+j*2.11)
                r=leaf_rng
                size=r.uniform(1.04,1.72)*(1+.29*lod)
                aim=(side*r.uniform(.5,1.1)+UP*r.uniform(-.49,1.23)).normalized()*size
                mat='Camphor' if (k+j+m)%3 else 'BayLaurel'
                card(g,mat,start,aim,side.cross(UP),size*r.uniform(.76,1.12),
                     r.uniform(-.96,.28),r.uniform(-1.35,1.35),(3,2,1)[lod],.26,r.uniform(-1.35,1.35))
    if lod<2:
        for i in range(5 if lod==0 else 2):
            h0=.44+.033*i
            p=point(h0)
            q=p+radial(i*2.4)*.36+UP*.19
            g.pipe(p,q,.072,'CamphorBark',8-lod*3,.036)
            if i%2==0:
                card(g,'BayLaurel',q,radial(i*2.4)*.43+UP*.34,radial(i*2.4+1.57),.48,-.195,.35)
    g.socket('Gather',point(.439))

def palm(g,seed=5,height=7.8,spread=3.35,wind=1.2):
    rng=random.Random(seed)
    lod=g.lod
    n=(34,14,7)[lod]
    d=radial(seed*2.31)
    def trunk(t):return UP*(-.33+t*(height+.33))+d*wind*(2.5*t*t-1.57*t*t*t)+d.cross(UP)*(.19*sin(t*4.2))
    ts=[i/n for i in range(n+1)]
    def radius(t):return .146+.064*(1-t)+.184*max(0,1-t*5)**2+.082*max(0,t-.85)*6.6+.008*sin(29*t)
    stem(g,[trunk(t) for t in ts],[radius(t) for t in ts],(16,9,6)[lod],'Bark',.075)
    roots(g,trunk(.17),.79)
    top=trunk(1.)
    if lod<2:
        for i in range(5 if not lod else 3):
            p=top+radial(2.4*i)*.245+UP*rng.uniform(-.33,.16)
            g.orb(p,(.127,.18,.132),'Cork' if i%2 else 'Trunk',7-lod*2,4-lod,.06)
        for k in range(32 if not lod else 13):
            facing=radial(k*2.398)
            p=trunk(.855+.128*k/32)
            q=p+facing*.192+UP*.073
            tip=q+facing*rng.uniform(.062,.175)+UP*rng.uniform(.026,.242)
            stem(g,[p,q,tip],[.107,.069,.021],6 if not lod else 4,'Bark',.092,k)
    for i in range((27,24,17)[lod]):
        rng.seed(seed*71+i)
        angle=i*2.39996+rng.uniform(-.12,.12)
        d0=radial(angle)
        d1=d0.cross(UP)
        t=(i%7)/6
        length=spread*rng.uniform(.78,1.135)*(1.12-.72*t*t)
        rise=spread*(-.43+1.28*t+rng.uniform(-.22,.13))
        base=top+UP*((t-.5)*.42)+d0*.09
        target=d0*length+UP*rise+d*wind*.19
        mat='OldFrond' if i%7==0 else 'FanPalm'
        bow=-spread*rng.uniform(1.04,1.62)
        card(g,mat,base,target,d1,rng.uniform(1.21,1.82),bow,rng.uniform(-1.45,1.45),(9,5,3)[lod],.5,rng.uniform(-.44,.44))
        if not lod:
            path=[base+target*(k/8)+UP*bow*k/8*(k/8-1) for k in range(9)]
            stem(g,path,[.037-.0042*i for i in range(9)],4,'Bark',.055)
    g.socket('Gather',trunk(.172))

def shrub(g,h=.87,berry=False):
    for k in range((16,12,6)[g.lod]):
        a=k*2.4
        d=radial(a)
        p=V((0,-.076,0))
        v=h*(d*(.66+.32*sin(k*1.73))+UP*(.78+.38*cos(k*4.1)))
        card(g,'BayLaurel',p,v,d.cross(UP),.92*h,-.53,.81,(3,2,1)[g.lod],.14,sin(k))
        if berry and k%2==0:
            s=p+v*.78
            g.orb(s,(.067,.079,.065),'Fruit',8-g.lod*2,4 if g.lod<2 else 3,.07)
            if g.lod==0:g.orb(s+d*.075-UP*.091,(.061,.064,.056),'Berry',7,4,.065)
    if berry:g.socket('Gather',(0,.52,0))

def fern(g,h=.91):
    for i in range((17,12,7)[g.lod]):
        a=i*2.399
        d=radial(a)
        t=(i%7)/6
        p=d*.018-UP*.032
        card(g,'Bracken',p,(d*(1.12-.75*t)+UP*(.15+.81*t))*h,d.cross(UP),h*(.53-.18*t),
             -h*1.32,-.44+.88*sin(14*a),(5,3,2)[g.lod],.41,.63*sin(i))

def tuft(g,dry=False):
    # Sparser fans with a high centre and irregular skirts let loose blades
    # break up the transition to wind-scoured patches of sand.
    rng=random.Random(381 if dry else 235)
    for i in range((7,4,2)[g.lod]):
        c=radial(2.396*i+rng.uniform(-.347,.347))
        p=c*rng.uniform(.012,.148)-UP*.054
        h=(.46 if dry else .55)*(1-i*.09)*rng.uniform(.74,1.083)
        aim=c*rng.uniform(.095,.314)+UP*h+RIGHT*(.093 if dry else .039)
        span=rng.uniform(.572,.84) if i<4 else rng.uniform(.337,.587)
        card(g,'Dune' if dry else 'Sedge',p,aim,c.cross(UP),span,-h*.67,
             rng.uniform(-.32,.32),2 if not g.lod else 1,rng.uniform(.09,.265))

if __name__=='__main__':
    reset()
    b=Batch('Littoral')
    for name,model in [
        ('Laurel',lambda g:canopy(g,73,1.04,1.03,.82)),
        ('Fig',lambda g:canopy(g,14,.91,.92,-.65)),
        ('Camphor',lambda g:canopy(g,39,.7,1.26,.21)),
        ('Palm',lambda g:palm(g,7,8.25,3.92,.98)),
        ('Coconut',lambda g:palm(g,9,5.61,3.48,2.14))]:
        b.add('ENV_'+name,model,18,(.275,.079,.007))
    b.add('ENV_Fruit',lambda g:shrub(g,1.17,True),4,(.11,.027,.005))
    b.add('ENV_Fern',fern,4,(.12,.045,.009))
    b.add('ENV_Tuft',tuft,3,(.053,.021,.009))
    b.add('ENV_Dune',lambda g:tuft(g,True),3,(.053,.021,.009))
    b.add('ENV_Bush',shrub,4,(.14,.051,.007))
    b.finish()
