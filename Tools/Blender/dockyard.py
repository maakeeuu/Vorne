"""North Sound salvage yard. Shell platework, recessed cabin glazing and deck gear."""
from loft import *
from vessels import buoy_ring, antenna

def hatch(g,p,n,mat='HullCoat',round_port=True):
    """Raised dogged watertight door, welded coaming, hinge pins, port, wheel and latch."""
    p=V(p);n=V(n)
    v=UP.cross(n)
    o=p+UP*1.103
    c=o+n*.084
    def rim(width,height,r,offset,material):
        oval(g,o+n*offset,v,UP,width,height,r,material,(36,24,12)[g.lod],.291)
    def plate(half,high,t,material):
        k=(32,20,12)[g.lod]
        loops=[]
        for z,r in [(-.042,1),(t-.019,1),(t,.959)]:
            loops.append([o+n*z+v*(half*spow(cos(i*tau/k),.269)*r)+UP*(high*spow(sin(i*tau/k),.269)*r)
                for i in range(k)])
        g.bands(loops,material,smooth=True)
    plate(.603,1.049,.051,'Scupper')
    plate(.513,.964,.102,mat)
    if g.lod==2:return
    rim(.559,1.017,.026,.057,'Weld')
    rim(.491,.936,.015,.109,'Steel')
    q=c+UP*.44+n*.047
    k=(28,15,12)[g.lod]
    if round_port:
        lathe(g,q,n,[(-.048,.232),(.024,.23),(.047,.208),(.048,.151),(.03,.143)],
            ['Graphite','Brass','Steel','GlassDark'],k)
        if not g.lod:
            for j in range(10):
                a=tau*j/10
                hexagon(g,q+n*.047+v*(cos(a)*.192)+UP*(sin(a)*.192),n,.013,'Tin',False)
    q=c-UP*.196
    g.pipe(q,q+n*.177,.058,'Steel',15)
    arc(g,q+n*.177,n,.202,.019,'HullYard',n=k,sides=7)
    for i in range(5):
        d=v*cos(tau*i/5)+UP*sin(tau*i/5)
        g.pipe(q+n*.141,q+n*.177+d*.195,.013,'Steel',6)
    for sign in (-1,1):
        for j in (-1,1):
            a=c+v*(.526*sign)+UP*(.661*j)+n*.039
            if sign<0:
                g.pipe(a-UP*.126,a+UP*.126,.043,'Plate',10)
                g.pipe(a-UP*.143,a+UP*.143,.024,'Tin',9)
                g.beam(a,a-v*.131,.037,.113,'Weld')
            else:
                g.beam(a+v*.097,a-v*.168,.056,.055,'Steel')
                g.pipe(a,a+n*.062,.031,'Brass',8)
    if g.lod:return
    # Pressed relief flutes and a sill with a radius at each end.
    for j in range(6):
        a=c-UP*(.516+j*.054)+n*.034
        g.pipe(a-v*.316,a+v*.316,.012,'Graphite',6)
    tube(g,[o+UP*1.121+v*.62,o+UP*1.194+v*.47,o+UP*1.194-v*.47,o+UP*1.121-v*.62],.046,'Plate',9,sweep=4)

def glass_band(g,c,outline,h,pane_height,material,wrap=True):
    # Piecewise sloped glass between solid mullions; offsets are normal to each facet.
    def pt(xz,t):
        x,z=xz
        return V((x*(1+.056*t),c.y+h*t,z*(1+.111*t)))+V((c.x,0,c.z))
    for j,(a,b) in enumerate(zip(outline,outline[1:]+outline[:1])):
        u=(pt(b,.5)-pt(a,.5)).normalized()
        n=u.cross(UP).normalized()
        side=(pt(b,.5)-pt(a,.5)).length
        g.beam(pt(a,0),pt(b,0),.237,.215,material)
        g.beam(pt(a,1),pt(b,1),.259,.278,'WheelTrim')
        g.beam(pt(a,0),pt(a,1),.211,.211,'Cabin')
        count=max(1,round(side/1.49))
        for i in range(count):
            def at(s,t):return pt(a,t).lerp(pt(b,t),(s+i)/count)
            if i:g.beam(at(0,0),at(0,1),.136,.122,'Cabin')
            # The glass sits inside the paint and a rubber gasket.
            for k,offset in enumerate((.037,.107) if g.lod<2 else (.028,)):
                mat='Shield' if k==0 else ('GlassDark','Pane','Glass','Shield','Glass','GlassDark')[(j+i*5)%6]
                dy=(1-pane_height/h)*.5
                t=.052 if k else .013
                pts=[at(t,dy+t),at(1-t,dy+t),at(1-t,1-dy-t),at(t,1-dy-t)]
                g.face([g.point(p+n*offset) for p in pts],mat)
                if k==1 and not g.lod:
                    for m,p in enumerate(pts):
                        g.beam(p+n*.125,pts[(m+1)%4]+n*.125,.039,.036,'Rubber')
                    if n.z<-.4:
                        anchor=at(.389,.923)+n*.152
                        tip=at(.578,.49)+n*.154
                        g.pipe(anchor,tip,.014,'Graphite',6)
                        g.pipe(tip-UP*.424,tip+UP*.363,.02,'Rubber',6)
            if g.lod==0 and j%2==0:
                q=at(.137,.118)+n*.171
                g.pipe(q,q+u*.36,.016,'Weld',6)

def outline(x,z,cut):
    return [(-x,-z+cut),(-x,z-cut),(-x+cut,z),(x-cut,z),
            (x,z-cut),(x,-z+cut),(x-cut,-z),(-x+cut,-z)]

def level(g,origin,foot,steps,mat):
    g.bands([[origin+V((x*f,y,z*d)) for x,z in foot] for y,f,d in steps],mat)

def exhaust(g,p):
    # Leaning twin funnel with a raked cowl, exhaust stubs and a soot-black throat.
    n=(28,16,10)[g.lod]
    shape=[(1.13*spow(cos(j*tau/n),.744),-1.42*spow(sin(j*tau/n),.686)) for j in range(n)]
    sections=[(-.14,1.192),(.36,1.21),(1.89,1.043),(2.09,1.043),(2.32,1.018),(2.67,1),(3.531,.916),(3.606,.942),(3.674,.925)]
    loops=[]
    for y,scale in sections:
        loops.append([p+V((x*scale,y+z*.112,z*scale+y*.23)) for x,z in shape])
    g.bands(loops,['Scupper','Antifoul','Enamel','Antifoul','Antifoul','Graphite','Steel','Carbon'],smooth=True)
    for j in range(3):
        q=p+V((-.577+.577*j,3.519,.779+.231*cos(j)))
        u=(UP+NORTH*.192).normalized()
        lathe(g,q,u,[(0,.215),(.521,.217),(.652,.267),(.72,.267),(.72,.213),(.422,.21)],
            ['Steel','Graphite','Graphite','Steel','Carbon'],16)
    if g.lod<2:
        for i in range(8):
            c=p+UP*(1.109+.113*i)-NORTH*(1.231-.056*i)
            g.beam(c-RIGHT*.735,c+RIGHT*.735,.113,.084,'Graphite')

def deckhouse(g):
    home=V((0,0,25))
    hull=outline(5.463,4.467,.678)
    level(g,home,hull,[(-.05,1,1),(.233,1,1),(.316,.998,.991),
        (2.667,.998,.991),(5.559,.94,.944),(7.648,.867,.879),(7.851,.87,.88)],
        ['Weld','RustGuard','HullCoat','Cabin','Salt','Cabin'])
    for j in range(3):
        h=(2.7,5.599,7.867)[j]
        # Gallery decks cantilever from angled brackets.
        deck=outline((5.95,6.239,6.648)[j],(4.79,4.891,5.214)[j],1.062)
        level(g,home,deck,[(h-.195,.989,.989),(h-.072,1,1),(h,1,1)],
            ['WeldPlate','WheelTrim'])
        for k,((x,z),(u,v)) in enumerate(zip(deck,deck[1:]+deck[:1])):
            if j or k not in (2,6):
                a=home+V((x,h,z));b=home+V((u,h,v))
                guard(g,a,b,.927,'Weathered',False)
                if g.lod<2:
                    n=max(1,int((b-a).length/2.5))
                    for r in range(n):
                        p=a.lerp(b,(r+.5)/n)-UP*.197
                        d=V((p.x,0,p.z-25)).normalized()
                        g.beam(p,p-d*(1.16+.195*j)-UP*.799,.118,.144,'Scupper')
            if not g.lod and j<2 and k%2==0:
                a=home+V((x,h-.083,z));b=home+V((u,h-.083,v))
                for i in range(8):
                    q=a.lerp(b,(i+.5)/8)
                    g.pipe(q-UP*.077,q+UP*.061,.018,'Steel',6)
    for s in (-1,1):
        # Flood doors are visibly locked. All navigation stays outside the core.
        hatch(g,(s*1.381,.034,25+s*4.454),NORTH*s,'HullGreen')
        for k in range(5):
            x=(k-2)*1.73
            if abs(x-s*1.381)<1:continue
            p=home+V((x,1.618,4.446*s))
            n=NORTH*s
            lathe(g,p,n,[(-.06,.298),(.06,.301),(.081,.277),(.09,.204),(.078,.2)],['Plate','Weld','Tin','GlassDark'],(24,16,8)[g.lod])
            if not g.lod:
                for t in range(8):
                    q=p+V((cos(t*tau/8)*.247,sin(t*tau/8)*.247,0))+n*.086
                    g.pipe(q,q+n*.018,.016,'Steel',6,smooth=False)
        for j in range(2):
            h=(4.19,6.63)[j]
            for k in range(5):
                if j==0 and k==3:continue
                q=home+V(((k-2)*1.894,h,(4.363-.251*j)*s))
                g.box(q,(1.358,.954,.153),'WheelTrim',.038)
                g.box(q+NORTH*(s*.095),(1.222,.809,.048),'Shield' if k%3 else 'Glass',.014)
                if g.lod==0:
                    g.box(q+UP*.612,(1.41,.054,.559),'Weathered',.013)
                    g.box(q+NORTH*(s*.147),(.038,.88,.056),'Graphite')
        # Return windows and a bank of louvres.
        for i in range(3):
            y=(1.584,4.167,6.552)[i]
            for k in range(4):
                p=home+V(((5.462-.245*i)*s,y,(k-1.5)*1.782))
                g.box(p,(.192,.997,1.356),'WheelTrim',.031)
                g.box(p+RIGHT*.111*s,(.067,.89,1.202),'GlassDark' if i!=1 else 'Glass')
                if i==0 and k>1 and g.lod<2:
                    for j in range(8):
                        q=p+RIGHT*.192*s+UP*(j*.109-.383)
                        g.beam(q-NORTH*.665,q+NORTH*.665,.129,.054,'Weathered')
        if g.lod<2:
            # Pipes follow the taper from service deck to scupper. Each run has elbows and unions.
            for i in range(3):
                x=(3.915+.236*i)*s
                seq=[(x,.071,20.402),(x,2.52,20.402),(x,2.777,20.36),
                    (x,4.351,20.446),(x,5.817,20.486),(x,7.368,20.666),
                    (x,7.533,20.721),(x,7.686,21.492)]
                tube(g,seq,.069 if i else .108,['Plate','Weathered','WheelTrim'][i],8,sweep=3)
                for k in range(5):
                    a=V((x,.414+k*1.536,20.402+max(0,k-1)*.063))
                    g.pipe(a,a+UP*.101,.091 if i else .143,'Tin',10)
            # Projecting navigation bridge wing.
            p=home+V((6.177*s,8.107,-2.899))
            buoy_ring(g,p+UP*.36-NORTH*1.845,NORTH)
            g.pipe(p,p+UP*1.468,.051,'Graphite',8)
            g.pipe(p+UP*1.349,p+UP*1.701,.141,'Red' if s==1 else 'Emerald',14)
    # Faceted pilothouse with forward-canted windshield. Continuous sill and visor.
    upper=outline(5.042,3.033,1.317)
    cabin=V((0,7.83,24.22))
    level(g,cabin,upper,[(0,.991,.985),(.221,.991,.985),(1.095,1,1)],['WheelTrim','Cabin'])
    glass_band(g,cabin+UP*1.097,upper,1.628,1.552,'Cabin')
    level(g,cabin,upper,[(2.721,1.052,1.106),(2.82,1.113,1.245),(2.98,1.102,1.216),(3.111,1.064,1.154)],
        ['Weathered','WheelTrim','Salt'])
    exhaust(g,V((1.434,10.919,26.236)))
    antenna(g,(-1.138,10.949,22.58),6.238)
    p=V((-3.347,10.925,24.141))
    g.pipe(p,p+UP*1.252,.183,'Cabin',11)
    g.orb(p+UP*1.564,(.796,.704,.796),'Foam',16-g.lod*4,9-g.lod*2)
    if g.lod<2:
        for z in (21.487,26.386):
            for s in (-1,1):
                q=V((4.144*s,10.91,z))
                g.pipe(q,q+UP*1.29,.041,'Graphite',7)
                g.pipe(q+UP*1.24,q+UP*3.86,.014,'Tin',6,.007)
                cable(g,q+UP*1.29,(-1.138,14.639,22.58),.72,.016)
        hang(g,4.42,7.871,19.746,pi,1.847,627)
        hang(g,-5.27,5.586,20.084,pi,2.643,331)
        hang(g,-4.366,5.59,20.063,pi,1.553,543)
        hang(g,3.114,7.875,19.819,pi,1.277,502)

def capstan(g,q,scale=1):
    n=(24,12,8)[g.lod]
    profile=[(0,.334),(.064,.334),(.098,.246),(.176,.242),(.202,.305),(.262,.298),
             (.341,.182),(.511,.168),(.62,.251),(.734,.27),(.773,.241),(.796,.076)]
    lathe(g,q,UP,[(y*scale,r*scale) for y,r in profile],
        ['Weld','Rust','WheelTrim','Plate','HullCoat','HullYard','Weld','HullYard','HullCoat','Steel','Graphite'],n)
    if g.lod==2:return
    for j in range(8):
        d=radial(j*tau/8)
        hexagon(g,q+d*.28*scale+UP*.068*scale,UP,.028*scale,'Steel',False)
        if not g.lod:
            g.beam(q+UP*.623*scale+d*.251*scale,q+UP*.754*scale+d*.261*scale,.045,.045,'Plate')
    pts=[]
    for j in range(90):
        d=radial(j*tau/27)
        pts.append(q+d*.209*scale+UP*(.339+.00292*j)*scale)
    tube(g,pts,.038*scale,'Rope',7)
