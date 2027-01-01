"""Curved curtain walls around a storm station. Open arcades below the flood plant."""
from dockyard import *
from freight import ink

def balcony(g,center,r,phase,arc_width,seed):
    # The hangers, rail, planter and concrete fascia follow the same circular edge.
    n=(22,14,9)[g.lod]
    angles=[phase+arc_width*(j/n-.5) for j in range(n+1)]
    curve=[center+radial(a)*r for a in angles]
    len0=len(curve)
    outline0=curve+[center+radial(a)*(r-1.621) for a in reversed(angles)]
    g.bands([outline0,[q+UP*.427 for q in outline0]],'Clinker')
    for h,rad,mat in ((.1,.091,'SeaWall'),(.413,.054,'Weathered'),(1.33,.047,'WheelTrim')):
        tube(g,[q+UP*h for q in curve],rad,mat,6)
    if g.lod==2:return
    for i in range(0,n+1,2):
        u=curve[i]
        g.pipe(u+UP*.381,u+UP*1.378,.037,'WeldPlate',6)
        g.beam(u-UP*.063,u-UP*1.24-radial(angles[i])*1.716,.121,.189,'Clinker')
        if not g.lod and i%4==0:
            hang(g,*u,angles[i],1.22+1.768*(1+sin(seed*i)),seed+i*3)
        p=u+UP*.311-radial(angles[i])*.794
        for j in range(7):
            a=seed+i*.414+j*2.39
            v=radial(a)
            card(g,'BayLaurel',p,v*.82+UP*(.527+.55*(1+cos(a*3))),v.cross(UP),1.04,-.529,.443,2,.119)

def reflector(g,p,r,forward):
    # Ribbed parabolic dish with open rear support, tripod and feed horn.
    axis=V(forward).normalized()
    x=axis.cross(UP).normalized();z=axis.cross(x)
    n=(32,22,12)[g.lod]
    rings=[]
    for i in range(7):
        a=.064+.936*i/6
        rings.append([p+axis*(r*a*a*.387)+r*a*(x*cos(j*tau/n)+z*sin(j*tau/n)) for j in range(n)])
    g.bands(rings,'Salt',False,True)
    inner=[[x+axis*.031 for x in reversed(seq)] for seq in rings]
    g.bands(inner,'Cabin',False,True)
    tube(g,rings[-1],.088,'Scupper',7,closed=True)
    for j in range(0,n,2 if g.lod==0 else 3):
        tube(g,[a[j]-axis*.069 for a in rings],.054,'WeldPlate',5)
    tip=p+axis*(.863*r)
    for j in range(3):
        q=rings[-1][j*n//3]
        g.pipe(q,tip,.059,'WheelTrim',7)
    lathe(g,tip,axis,[(-.22,.42),(-.13,.37),(.11,.24),(.22,.24)],['Weld','Weathered','Steel'],n)
    lathe(g,p-axis*.88,axis,[(-.24,.816),(.19,.729),(1.134,.41)],['WheelTrim','Graphite'],n)
    g.pipe(p-axis*.62-UP*3.571,p-axis*.62,.721,'Weathered',n,.434)
    if g.lod<2:
        for i in (-1,1):
            g.pipe(p-axis*.636-UP*2.322,p+x*i*(r*.705)+axis*.188,.127,'Weld',8)
        cable(g,p-axis*.944,p-axis*.614-UP*4.132,1.96,.053)

def plant(g):
    home=V((0,0,8))
    # A polygonal weather gallery wraps the lift shaft, with levels stepped back on the north.
    n=(32,24,16)[g.lod]
    def ringpts(y,sx,sz):
        return [home+V((sx*spow(cos(i*tau/n),.573),y,-sz*spow(sin(i*tau/n),.571))) for i in range(n)]
    # Offset only at upper levels. Keep the three traversable floors completely clear.
    for j in range(3):
        y=12.712+j*15.868
        top=y+3.99
        w=(7.948,8.651,8.104)[j];d=(4.185,4.582,4.178)[j]
        foot=ringpts(y,w*.957,d*.972)
        edge=ringpts(y+.444,w,d)
        mid=ringpts(top-.727,w*1.012,d*1.049)
        cap=ringpts(top-.447,w*1.057,d*1.103)
        g.bands([foot,edge,mid,cap,ringpts(top,w*1.053,d*1.077)],
            ['Cast','GlassDark','WheelTrim','Clinker'])
        for i,base in enumerate(edge):
            k=(i+1)%n
            start=base.lerp(edge[k],.048)
            stop=base.lerp(edge[k],.952)
            outer=mid[i].lerp(mid[k],.952)
            inner=mid[i].lerp(mid[k],.048)
            t=(edge[k]-base).cross(UP).normalized()
            g.face([g.point(p+t*.069) for p in (start,stop,outer,inner)],['Glass','Pane','Glass','Shield','GlassDark','Glass'][i%6])
            g.beam(base,cap[i],.127,.173,'WheelTrim' if i%4 else 'Cast')
            if not g.lod:
                g.beam(start.lerp(inner,.855),stop.lerp(outer,.855),.23,.055,'Steel')
                if i%3==0:
                    g.beam(foot[i],foot[i]-UP*2.193-t*1.772,.228,.321,'Cast')
        tube(g,foot,.136,'WheelTrim',8,closed=True)
        tube(g,cap,.144,'Weathered',8,closed=True)
    # The upper instrument room is a lifted cylinder on a tapering concrete plinth.
    a=home+UP*58.894
    lathe(g,a,UP,[(0,4.137),(.279,5.183),(.607,5.051),(.71,4.62),(2.914,4.816),
        (3.071,5.382),(3.477,5.46),(3.586,5.055),(3.737,4.813)],
        ['WheelTrim','Clinker','Scupper','GlassDark','Weld','Cabin','WheelTrim','Concrete'],n)
    for i in range(n):
        d=radial(tau*i/n)
        q=a+d*4.62+UP*.71
        g.beam(q,q+UP*2.21+d*.215,.097,.14,'Weathered')
        if g.lod<2:
            q=a+d*5.31+UP*3.589
            g.pipe(q,q+UP*.933,.029,'Steel',5)
    if g.lod<2:arc(g,a+UP*4.52,UP,5.314,.035,'WheelTrim',n=n,sides=5)
    reflector(g,a+UP*7.114,4.314,(.618,.749,-.823))
    antenna(g,(-5.644,59.141,9.801),14.058)
    if g.lod<2:
        for s in (-1,1):
            cable(g,(-5.628,70.78,9.832),(s*5.73,59.19,5.865),1.317,.036)
    for k,(x,y,z,angle,w) in enumerate([(2.214,16.54,8.11,pi+.441,2.4),(-2.81,31.72,7.96,pi+.22,2.25),
                (2.43,47.664,8.223,.116,1.82),(-1.447,55.936,8.365,pi-.516,2.614)]):
        balcony(g,V((x,y,z)),5.423,angle,w,72+k*2)
    if g.lod==2:return
    # Buckled steel sun breakers, exposed bent struts, broken recesses and debris.
    for i in range(14):
        axis=V((-6.88,11.31+i*3.38,4.92))
        if i not in (2,3,7,9,10):
            g.beam(axis,axis+V((.311,2.718,.096)),.122,.182,'Plate')
            g.beam(axis,axis+V((-1.026,1.6,1.812)),.143,.161,'Weathered')
        if i not in (0,1,7,11):continue
        cable(g,axis,axis+V((-1.138,-3.117,-.499)),1.421,.032)
        for j in range(3):
            p=axis+V((j*.522,0,-.213))
            tube(g,[p,p-UP*.427,p+V((.267,-1.7,-.148)),p+V((.318,-2.083,.174))],.036,'Rust',5,sweep=3)
    # Hollow service conduits on a shielded side, with bands and expansion curves.
    for i in range(3):
        p=V((6.758+.389*i,1.451,9.754))
        tube(g,[p-UP*4,p+UP*9.711,p+UP*10.367+NORTH*.425,p+UP*11.424+NORTH*.425,
            p+UP*11.928,p+UP*25.913,p+UP*26.415+NORTH*.535,p+UP*27.604+NORTH*.535,p+UP*39.27],
            .141,'Scupper' if i==0 else 'HullCoat',8,sweep=3)
        for j in range(13):
            q=p+UP*(1.025+j*2.984)
            g.pipe(q,q+UP*.132,.206,'Steel',9)
    for i in range(2):
        q=V((-4.03+i*8.437,9.405,5.132))
        ink(g,q,-RIGHT,UP,.816,1.304,'04','Cabin')

def lobby(g):
    for j in range(2):
        y=j*4
        # Hollow cable chains and air ducts above head height.
        for i in range(3):
            a=V((-6.121,3.456+y-i*.119,-6.162+i*.251))
            tube(g,[a+UP*.326,a,a+V((.647,-.068,.117)),a+V((4.58,-.062,.116)),
                a+V((5.606,-.291,.241)),a+V((6.088,-.352,1.08)),a+V((6.483,-.278,6.011))],
                .074 if i else .141,'WeldPlate' if i else 'Weathered',8,sweep=2)
        p=V((1.821,y+1.56,-2.541))
        g.pipe(p-UP*1.037,p+UP*1.678,.073,'Antifoul',8)
        for k in range(4):
            q=p+UP*(.651*k-.916)
            g.pipe(q,q+UP*.077,.099,'WeldPlate',8)
        arc(g,p+UP*.177-RIGHT*.172,RIGHT,.223,.024,'Red',n=16,sides=5)
        g.pipe(p+UP*.177-RIGHT*.23,p+UP*.177,.047,'Brass',8)
        for i in range(5):g.pipe(p+UP*.177-RIGHT*.171,p+UP*.177-RIGHT*.171+V((0,.218*cos(i*tau/5),.218*sin(i*tau/5))),.016,'Weld',5)
        for i in (-1,1):
            g.pipe((6.25*i,.08+y,4.701),(6.25*i,3.567+y,4.701),.14,'WeldPlate',10)
        if g.lod==2:continue
        # Coping channels at frame joints and a broken canopy over the disused instrument desk.
        tube(g,[(-6.48,y+3.3,-4.36),(-5.8,y+3.05,-4.25),(-3.29,y+2.736,-4.36),
            (-1.665,y+2.855,-4.357),(1.93,y+3.382,-4.35)],.036,'Wire',6,sweep=4)
        for k in range(6):
            q=V((-3.511+k*.467,y+2.463,-5.921))
            g.pipe(q-UP*.411,q+UP*.861,.025,'Plate',5)
        ink(g,V((-3.666,1.834+y,1.437)),-RIGHT,UP,.497,.846,'0'+str(j+1),'Scupper')
        # A dropped lamp housing on two slack chains.
        a=V((-4.236,y+2.593,1.291))
        b=a+V((1.278,.236,-.731))
        g.beam(a,b,.284,.11,'Engine')
        for p in (a,b):cable(g,p,V((p.x+.051,3.715+y,p.z)),.083,.019)
        for i in range(4):
            n=V((.332,0,.175))*((i-1.5)*.136)
            g.pipe(a-UP*.071+n,b-UP*.071+n,.028,'Cabin',7)
    if g.lod==0:
        rng=random.Random(631)
        for y in (0,4,8):
            for i in range(72):
                x,z=rng.choice([(-6.56+rng.random()*.852,4.286-rng.random()*6.67),
                           (rng.uniform(-5.012,4.946),4.817-rng.random()*.85),
                           (-3.81+rng.uniform(-1.431,1.424),1.29+rng.random()*.551)])
                e=rng.uniform(.026,.184)
                g.orb((x,y+.006,z),(e,.227*e,e*.653),rng.choice(['Clinker','Weld','Glass','Concrete']),5,3,.293,False)
