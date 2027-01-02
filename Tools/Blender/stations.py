"""Location-specific set dressing, laid out by navigable space and service access."""
from dockyard import *
from freight import ink

def canopy_cloth(g,start,width,reach,drop,sag,mat,wind=0):
    # Woven awning anchored at four corners. A catenary along each free edge.
    nx=(20,10,5)[g.lod]
    ny=(10,5,3)[g.lod]
    def at(u,v):
        lift=-sag*(.32+.68*v)*sin(u*pi)-.282*sag*sin(pi*v)+wind*u*v
        ripple=sin(u*32+.418*v+cos(u*5.2))*.019*(.1+v)+.0074*cos(41*u-1.771*v)
        return start+V((width*u,lift-v*drop+ripple,-reach*v+.061*sin(u*pi*2)*v))
    seq=[]
    for j in range(ny+1):
        row=[]
        for i in range(nx+1):
            q=at(i/nx,j/ny)
            row.append([g.point(q),g.point(q-UP*.012)])
        seq.append(row)
    for j in range(ny):
        for i in range(nx):
            quad=[seq[j][i],seq[j][i+1],seq[j+1][i+1],seq[j+1][i]]
            uv=[(i*width/nx,j*reach/ny),((i+1)*width/nx,j*reach/ny),
                ((i+1)*width/nx,(j+1)*reach/ny),(i*width/nx,(j+1)*reach/ny)]
            for k in (0,1):g.face([v[k] for v in quad],mat,True,bool(k),uv)
    for s in (0,1):
        tube(g,[at(s,i/ny) for i in range(ny+1)],.024,'Rope',6)
        tube(g,[at(i/nx,s) for i in range(nx+1)],.028,'Webbing',6)
    if g.lod:return
    for i in range(1,7):
        a=at(i/7,1)
        eye(g,a+UP*.024,NORTH*-1,.717)
        if i%2==0:
            b=at((i+1)/7,1)
            cable(g,a,b,.124,.012,'Rope',7)

def bottle(g,p,h=.334,mat='Emerald',label='Faded'):
    n=(12,8,6)[g.lod]
    lathe(g,p,UP,[(y*h,r*h) for y,r in ((.002,.117),(.027,.148),(.286,.15),(.55,.149),
          (.641,.145),(.72,.074),(.91,.061),(.945,.071),(.956,.076),(.99,.075))],
          [mat,mat,label,mat,mat,mat,mat,'Brass','Steel'],n)

def jug(g,p,s=1):
    lathe(g,p,UP,[(y*s,r*s) for y,r in [(0,.154),(.033,.183),(.092,.183),(.126,.172),
        (.343,.172),(.382,.183),(.417,.173),(.454,.143),(.472,.12)]],
        ['Graphite','HullCoat','Brass','HullCoat','Brass','HullCoat','WheelTrim','Graphite'],(18,10,8)[g.lod])
    g.pipe(p+UP*(.456*s),p+UP*(.502*s),.053*s,'Tin',12)
    if not g.lod:
        oval(g,p+UP*(.458*s),RIGHT,UP,.113*s,.089*s,.012*s,'Steel',19,.497)

def cage_lamp(g,p,drop,size=1,glow='Light'):
    q=p-UP*drop
    g.pipe(p,q,.017*size,'Wire',5)
    lathe(g,q,-UP,[(y*size,r*size) for y,r in [(0,.076),(.109,.092),(.142,.179),(.188,.248),(.211,.249),
        (.22,.12),(.39,.12),(.452,.09),(.463,.045)]],['Steel','Weld','Scupper','WheelTrim','Steel',glow,glow,glow],(16,12,8)[g.lod])
    if g.lod==2:return
    for k in range(6):
        out=radial(k*tau/6)
        tube(g,[q+out*.143*size-UP*.196*size,q+out*.143*size-UP*.397*size,
                q+out*.106*size-UP*.477*size,q-UP*.49*size],.012*size,'Graphite',5)
    arc(g,q-UP*.353*size,UP,.144*size,.013*size,'Graphite',n=16,sides=5)

def wares(g):
    # All small stock stays on the stall or the upper rack above the rear walkway.
    for i in range(4):
        x=-6.969+i*3.481
        p=V((x,4.418,-3.39))
        canopy_cloth(g,p,3.456,3.537,.783,.491+.049*(i%2),'Faded' if i in (0,3) else 'Oilskin',.046*cos(i))
        a=p-NORTH*3.532-UP*.782
        g.beam(p,a,.088,.076,'WheelTrim')
        g.beam(p+UP*.07,a-NORTH*.035,.051,.041,'Steel')
        cable(g,a,p+UP*1.042,.193,.026,'Wire',7)
        g.pipe(p,p+UP*1.132,.068,'Steel',7)
    for s in (-1,1):
        a=V((s*6.949,4.41,-3.38))
        g.pipe(a,a-NORTH*3.54-UP*.747,.047,'Weld',7)
        if g.lod<2:
            cage_lamp(g,a+UP*.014-NORTH*3.389-UP*.781,.17,.81)
    if g.lod==2:return
    # Chilled produce, a brass weighing scale and an old radio.
    for j in range(2):
        x=-1.69+j*.722
        g.box((x,1.076,-.084),(.665,.127,.558),'Kiln',.022)
        for t in (-1,1):
            g.box((x+t*.318,1.176,-.084),(.036,.131,.552),'Pier',.006)
            g.box((x,1.178,-.084+t*.262),(.65,.142,.03),'Drift',.006)
        for k in range(15):
            q=V((x+(k%5-2)*.116,1.184+.039*sin(k*2.7),-.249+.148*(k//5)))
            g.orb(q,(.069,.074,.071),'Fruit' if j==0 else 'Bud',8-g.lod*2,5-g.lod,.046)
            if not g.lod:g.pipe(q+UP*.05,q+UP*.097+RIGHT*.019,.004,'Root',5)
    p=V((1.164,1.007,-.116))
    lathe(g,p,UP,[(.012,.192),(.051,.196),(.074,.141),(.121,.126),(.247,.114),(.287,.159),(.341,.23)],
           ['Graphite','HullGreen','Brass','HullGreen','Steel','Tin'],18)
    q=p+UP*.18-NORTH*.154
    g.pipe(q+NORTH*.14,q,.136,'Brass',18)
    g.pipe(q,q-NORTH*.017,.115,'Enamel',16)
    g.pipe(q-NORTH*.022,q-NORTH*.022+V((.042,.075,0)),.006,'Red',5)
    for j in range(3):jug(g,V((1.627+j*.172,1.003,.067)),.487)
    for j in range(2):
        p=V((0,2.42+j*.719,6.073))
        g.box(p,(13.19,.084,.646),'Pier',.019)
        for sign in (-1,1):
            g.box(p+NORTH*(sign*.299)+UP*.081,(13.25,.182,.057),'Drift')
        for k in range(17):
            q=p+RIGHT*(k*.762-6.08)+UP*.048
            if (k+j)%5==0:continue
            if k%4==0:jug(g,q,.94)
            elif k%4==1:
                for t in range(3):
                    a=q+UP*(t*.127)
                    g.orb(a,(.303,.092,.218),'Faded' if t%2 else 'Oilskin',11,5,.155)
            elif k%4==2:
                for t in range(4):bottle(g,q+RIGHT*((t-1.5)*.136),.366+.066*sin(t*3))
            else:
                g.box(q+UP*.215,(.601,.429,.452),'HullCoat',.034)
                g.box(q+UP*.349,(.623,.065,.475),'Steel',.007)
    for j in range(6):
        q=V((j*2.432-6.121,2.317,6.03))
        g.beam(q+UP*.034,q+UP*1.57,.087,.095,'Weld')
        g.beam(q+UP*.211,q+NORTH*.324-UP*.591,.068,.071,'Steel')
    cable(g,(-6.85,4.39,-1.431),(6.88,4.39,-1.431),.673,.025,'Wire',20)
    for j in range(4):
        t=(j+.5)/4
        cage_lamp(g,V((-6.85+13.73*t,4.39-.673*4*t*(1-t),-1.431)),.338,.86)
    for s in (-1,1):
        a=V((s*6.902,4.233,-2.712))
        for i in range(4):
            q=a+RIGHT*(-s*.071)-UP*(.128*i+.244)
            arc(g,q,NORTH,.351,.023,'Rope',n=20,sides=6)
    for k in range(4):
        p=V((-.125+k*.148,1.021,-.131))
        bottle(g,p,.346+k*.02,'Glass' if k%2 else 'HullGreen')
    if g.lod==0:
        # A folding stool, slatted stock rack and coils mounted to the posts.
        for j in range(7):
            p=V((-6.817,2.681,4.844-j*.934))
            tube(g,[p,p+RIGHT*.274,p+RIGHT*.313-UP*.161],.023,'Steel',6,sweep=3)
            for k in range(4):
                oval(g,p+RIGHT*(.193+.036*k)-UP*.487,NORTH,UP,.214,.475,.018,
                     'Rope' if j%2 else 'Wire',24,.789)
        for k in range(6):
            q=V((6.839,2.341,2.413+.694*k))
            q.y+=.163*math.cos(k)
            cable(g,q,q-RIGHT*.493,.331,.017,'Wire',6)
            buoy_ring(g,q-RIGHT*.241-UP*.674,RIGHT)

def ceiling_arch(g,p,r,h,depth,t,mat,steps):
    for k in range(steps+1):
        a=k*pi/steps
        b=p+RIGHT*(r*math.cos(a))+UP*(h*math.sin(a))
        if k:
            g.beam(last,b,t,t,mat)
            g.beam(last+NORTH*depth,b+NORTH*depth,t,t,mat)
        if k%4==0:g.beam(b,b+NORTH*depth,t,t,mat)
        last=b

def marine_lab(g,archive):
    if archive:
        # Flooded civil archives. Buckled fins, old catalogue rails and a shattered entrance.
        for i in range(6):
            x=-6.213+i*2.471
            a=V((x,4.624,-4.619))
            g.beam(a,a+NORTH*.147+UP*.836,.168,.126,'Cast')
            g.beam(a+UP*.234,a+V((.682,.617,-.591)),.133,.128,'Weld')
            if i>=4:
                g.beam(a+UP*.012,a+RIGHT*.194-UP*(.934+i*.061),.071,.079,'Steel')
                for t in (-1,1):
                    q=a+RIGHT*(.21*t)-UP*.22
                    g.face([g.point(q+v) for v in (RIGHT*.381,UP*.073,-UP*.796+NORTH*.067)],'Pane')
        ink(g,V((-3.731,4.819,-4.948)),-RIGHT,UP,.174,.322,'14')
        if g.lod<2:
            rng=random.Random(437)
            for j in range(4):
                p=V((0,.74+j*.837,5.691))
                g.box(p,(12.749,.095,.421),'WeldPlate')
                for k in range(22):
                    q=p+RIGHT*((k-10.5)*.564)+UP*.084
                    if rng.random()<.258:continue
                    a=q+UP*.231
                    g.box(a,(.517,.508,.364),'HullGreen' if k%3 else 'Scupper',.012)
                    g.box(a-NORTH*.195,(.241,.092,.049),'Steel')
                    if not g.lod:
                        for m in (-1,1):
                            g.pipe(a-NORTH*.227+RIGHT*(m*.101),a-NORTH*.257+RIGHT*(m*.101),.016,'Brass',6)
                        g.box(a-NORTH*.258,(.273,.024,.021),'Tin')
            for i in range(9):g.box((-6.281+i*1.571,2.03,5.444),(.073,4.22,.11),'Weld')
            for i in range(4):
                cable(g,(-4.533+i*.863,4.641,-3.854),(-3.41+i*.711,4.624,1.892),.991+i*.29,.034,'Wire')
            cage_lamp(g,V((2.118,4.711,3.073)),.811,1.23,'Lamp')
        return
    # Cradle and exposed pressure locks of a salvage research station.
    c=V((-1,3.998,1))
    lathe(g,c,UP,[(-.255,2.161),(.032,2.172),(.147,1.718),(.346,1.753),(1.862,1.741),
                 (2.081,1.542),(2.411,1.23),(2.577,.943),(2.621,.771),(2.713,.721)],
          ['SeaWall','Steel','HullYard','HullWet','Steel','HullGreen','HullWet','Brass','WeldPlate'],(32,22,12)[g.lod])
    for j in range(11):
        out=radial(tau*j/11)
        a=c+out*1.748+UP*1.064
        g.pipe(a-out*.064,a+out*.094,.397,'Weld',14)
        g.pipe(a+out*.066,a+out*.113,.311,'Glass',14)
        if g.lod<2:
            arc(g,a+out*.112,out,.354,.047,'Steel',n=18,sides=6)
            tube(g,[c+out*2.232,c+UP*.314+out*1.817,c+UP*2.037+out*1.781,c+UP*2.716+out*.457],
                 .078,'WeldPlate',7,sweep=4)
    for q in (c+UP*.338,c+UP*1.827):
        arc(g,q,UP,1.778,.102,'Steel',n=28)
    for s in (-1,1):
        p=V((s*3.927-1,3.21,-3.655))
        tube(g,[p+RIGHT*.77*s+UP*1.43,p+UP*1.03,p+UP*.31,p-RIGHT*s*.547],
             .183,'HullWet',10,sweep=4)
        if g.lod<2:
            q=V((-1+s*3.311,2.276,4.701))
            for j in range(3):
                a=q-RIGHT*(s*j*.276)
                tube(g,[a-UP*2.219,a,a+V((-.11,.582,-.233)),a+V((-.11,1.271,-.981))],
                     .116,'HullYard' if j==2 else 'HullCoat',9,sweep=3)
                for k in range(5):g.pipe(a-UP*(k*.442),a-UP*(k*.442-.06),.157,'Steel',8)
    ceiling_arch(g,V((-1,2.956,-3.37)),4.024,.657,7.372,.144,'Weathered',12)
    if g.lod<2:
        cage_lamp(g,V((-1.348,3.691,1.894)),.363,1.28,'Lamp')
        hatch(g,(-1.164,.036,4.793),-NORTH,'HullYard')
        for k in range(4):
            z=-2.119+1.549*k
            a=V((-4.771,1.71,z))
            lathe(g,a,RIGHT,[(-.131,.51),(.072,.511),(.098,.419),(.118,.387)],
                  ['Scupper','Tin','GlassDark'],20)
            arc(g,a+RIGHT*.115,RIGHT,.406,.037,'Weld')
        for k in range(5):
            p=V((-.8+k*.317,2.873,4.62))
            tube(g,[p,p+NORTH*.162-UP*.211,p-UP*.226+RIGHT*.461,p+UP*.433+RIGHT*.414],.027,'Wire',5,sweep=3)

def plant_pipework(g):
    for i in range(4):
        base=V((4.837+i*.367,0,-4.813))
        tube(g,[base-UP*.263,base+UP*4.242,base+UP*4.913-NORTH*1.234,
                base+UP*5.327-NORTH*1.539,base+UP*5.387-RIGHT*7.72-NORTH*1.562],
                .131,'WeldPlate' if i%2 else 'HullYard',8,sweep=4)
    for s in (-1,1):
        p=V((-3.912,7.388,4+s*3.79))
        q=p+RIGHT*3.531
        tube(g,[p,p+UP*3.706,p+UP*4.312+RIGHT*1.117,q+UP*4.411,q+UP*3.018],.29,'Scupper',10,sweep=4)
        cable(g,q+UP*2.111,V((6,12.611,-5)),2.353,.052)
    if g.lod<2:
        p=V((-.972,3.328,.744))
        for j in range(5):
            a=p+UP*.39*j
            tube(g,[a,a+RIGHT*.622-NORTH*1.137,a+RIGHT*1.267-NORTH*1.531,
                 a+RIGHT*6.321-NORTH*1.53,a+RIGHT*6.739-NORTH*2.171,a+RIGHT*6.71-NORTH*5.41],
                 .144 if j%2 else .186,'Weld' if j==2 else 'Verdigris',10,sweep=4)
        for i in range(4):
            q=V((-.45,2.126,1.077+i*1.739))
            g.pipe(q,q+RIGHT*.138,.639,'Brass',20)
            g.pipe(q+RIGHT*.121,q+RIGHT*.164,.567,'Carbon',20)
            for j in range(6):
                a=radial(j*tau/6)
                u=V((0,a.x,a.z))
                g.beam(q+RIGHT*.186,q+RIGHT*.168+u*.536,.112,.131,'Engine')
            for k in range(-4,5):
                s=math.sqrt(.602**2-(k*.126)**2)
                a=q+RIGHT*.262+NORTH*(k*.126)
                g.pipe(a+UP*s,a-UP*s,.012,'Tin',5)
        for i in range(4):
            cage_lamp(g,V((-.055,4.996,1.087+i*1.778)),.387,.88)
