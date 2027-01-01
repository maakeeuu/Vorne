"""North Sound. The waterline is 1.7 m below the freighter's working deck."""
from fittings import *

def shell(g,half,length,depth,large):
    # Station widths along the hull, flaring towards the weather deck.
    stations=[(-1,.117),(-.98,.275),(-.94,.527),(-.892,.726),(-.817,.889),(-.751,.964),(-.63,1),(.62,1),(.83,.984),(.931,.935),(.98,.85),(1,.746)]
    def station(y,scale,stretch,flare):
        pts=[(half*w**flare*scale,y,z*length*stretch) for z,w in stations]
        return [(-x,y,z) for x,y,z in pts]+list(reversed(pts))
    loops=[station(y*depth,w,d,f) for y,w,d,f in [
        (-1,.61,.867,1.9),(-.92,.845,.904,1.6),(-.71,.957,.939,1.52),
        (-.42,.981,.957,1.44),(-.34,.99,.973,1.34),(-.267,.994,.98,1.23),
        (-.226,.995,.983,1.23),(-.137,.999,.991,1.1),(-.039,1,1,1)]]
    g.bands(loops,['Weld','Weld','HullRed','Rust','Wet','Verdigris','HullBlue','HullRed'] if large else
                   ['Weld','Weld','HullBlue','Wet','Wet','HullGreen','HullGreen','Cabin'],smooth=True)
    if not large:loops[-1]=station(-.115,1,1,1)
    rim=station(0,1.005,1,1)
    g.bands([station(-depth*.042,1,1,1),rim],['Weld' if large else 'HullGreen'],caps=False)
    g.face([g.point(p) for p in rim],'Dock' if large else 'Pier')
    if large:
        for i in range(len(rim)):
            j=(i+1)%len(rim)
            a,b=V(rim[i]),V(rim[j])
            if max(a.z,b.z)<-24 or min(a.z,b.z)>27:
                # Raised bulwark sweeps up toward the forepeak. Leave ladder stations open.
                if a.x*b.x<=0:continue
                p=a+UP*(1+max(0,-a.z-28)*.14)
                q=b+UP*(1+max(0,-b.z-28)*.14)
                g.beam((a+p)*.5,(b+q)*.5,.1,(p-a).length,'HullRed' if a.z<0 else 'Plate')
                g.beam(p,q,.149,.153,'Weld')
                if g.lod<2:
                    g.beam(a,p,.166,.178,'Plate')
                    g.beam(a-RIGHT*(.43 if a.x>0 else -.43),a.lerp(p,.76),.12,.096,'Weld')
        # A strake follows the sheer below the fresh load line.
        for y in (-.171,-.196):
            curve=station(depth*y,1.002,.989,1.15)
            for u,v in zip(curve,curve[1:]+curve[:1]):
                g.beam(u,v,.041,.072,'Cabin' if y>-.19 else 'Weld')
    if g.lod>=2:return
    g.box((0,-depth+.007,.02*length),(.18,.31,length*1.69),'Weld')
    for s in (-1,1):
        for h,a in ((-.146,.9995),(-.255,.995)):
            pts=station(depth*h,a,.99 if a>.998 else .981,1.14 if a>.998 else 1.22)
            pts=pts[:12] if s<0 else pts[12:]
            for p,q in zip(pts,pts[1:]):g.beam(p,q,.072,.089,'Weld')
        g.box((s*(half-.054),-.18,0),(.125,.266,1.273*length),'Plate',.013)
        if not large:continue
        for z in range(-23,25,3):
            if abs(z)<2:continue
            g.beam((s*6.985,-.197,z),(s*6.93,-2.16,z),.053,.052,'Plate')
            if g.lod:continue
            for i in range(5):
                p=V((s*6.978,-.373-i*.314,z))
                g.pipe(p,p+RIGHT*(s*.022),.038,'Weld',6)
        for z in (-18,-6,8,21):
            p=V((s*7.094,-.98,z))
            ring(g,p,.372,.128,'Rubber',RIGHT,20,8)
            for t in (-1,1):
                g.pipe(p+UP*.34+NORTH*(t*.159),p+UP*.979+NORTH*(t*.28),.026,'Wire',5)
        for z in (-25.5,-21.5,26.5,30.5):
            p=V((s*(6.937-max(0,abs(z)-22)*.086),-.691,z))
            g.pipe(p-RIGHT*(s*.1),p+RIGHT*(s*.084),.247,'Plate',18)
            g.pipe(p+RIGHT*(s*.071),p+RIGHT*(s*.092),.171,'Shade',18)
    if not large:return
    # Inlaid hatch coamings and seam plates sit under the traversable plane.
    for z in (-18.7,-8.4,3.8,14.2):
        g.box((0,.003,z),(5.09,.016,7.81),'Weld')
        for k in range(6):g.box((0,.017,z-3.159+k*1.269),(4.94,.026,1.23),'Stamped',.017)
        if not g.lod:
            for s in (-1,1):
                for i in range(8):
                    g.box((s*2.489,.029,z-3.4+i*.97),(.199,.043,.125),'Tin',.01)
    for s in (-1,1):
        for i in range(15):
            g.box((s*5.87,.003,-25.6+i*3.76),(.085,.009,2.77),'Ochre')
        for i in (-1,1):
            g.box((s*1.7,.004,i*31.74),(2,.011,.094),'Foam')
        # Mooring bollards stay at the rail, clear of the swimming ladders.
        for z in (-28,-3.53,3.54,31):
            a=V((s*(5.414 if z==-28 else 6.09 if z==31 else 6.75),.01,z))
            g.box(a+UP*.06,(.44,.14,1.02),'Weld',.026)
            for k in (-1,1):
                b=a+NORTH*(k*.272)
                g.pipe(b,b+UP*.463,.131,'Graphite',10)
                g.pipe(b+UP*.409,b+UP*.494,.165,'Steel',10)
                if z==31 and not g.lod:
                    for m in range(4):ring(g,b+UP*(.17+.059*m),.161,.031,'Rope',UP,16,5)

def buoy_ring(g,centre,normal):
    if g.lod==2:return
    n=V(normal)
    c=V(centre)
    r=n.cross(UP)
    ring(g,c,.311,.078,'Red',n,26 if not g.lod else 14,8 if not g.lod else 5)
    for t in (0,pi*.5,pi,pi*1.5):
        d=r*cos(t)+UP*sin(t)
        q=c+d*.309
        a=n.cross(d)
        g.pipe(q-a*.057,q+a*.057,.083,'Foam',10)
    if g.lod==0:ring(g,c,.422,.012,'Rope',n,21,5)

def antenna(g,p,h):
    p=V(p)
    g.pipe(p,p+UP*h,.135,'Cabin',10,.058)
    for i,portion in enumerate((.39,.66,.82)):
        c=p+UP*(h*portion)
        w=h*(.28-.06*i)
        g.box(c,(2*w,.102,.136),'Weld')
        for s in (-1,1):
            q=c+RIGHT*(s*w)
            g.pipe(q,q+UP*(.71+i*.213),.026,'Steel',6)
            if g.lod<2:g.pipe(q,p+UP*(h*portion-.29*w),.041,'Tin',5)
    g.pipe(p+UP*h,p+UP*(h+.16),.114,'Red',8)
    if not g.lod:
        for s in (-1,1):cable(g,p+UP*h,p+RIGHT*(s*h*.54),.23,.019)

def bridge(g):
    # Sealed deckhouse, recessed portholes, navigation bridge, uptake and radar.
    for i in range(3):
        h=i*2.7
        w=10.96-.134*i;d=8.953-.096*i
        g.box((0,h+1.336,25),(w,2.68,d),'Cabin' if i else 'Salt',.085)
        g.box((0,h+2.661,25),(11.23,.145,9.21),'Verdigris',.026)
        if g.lod==2:continue
        for s in (-1,1):
            for j in range(6):
                x=-4.25+j*1.7
                z=25+s*(d*.5+.023)
                if not i and j==2:
                    g.box((x,1.049,z),(1.142,2.098,.091),'Weld',.034)
                    g.box((x,1.055,z+s*.068),(.991,1.981,.083),'HullGreen',.063)
                    a=V((x,1.346,z+s*.126))
                    ring(g,a,.186,.033,'Tin',NORTH,20,6)
                    g.pipe(a,a+NORTH*(s*.014),.167,'Glass',14)
                    g.box((x+.355,1,z+s*.124),(.217,.037,.048),'Tin')
                else:
                    p=V((x,h+1.546,z))
                    if i==0:
                        g.pipe(p-NORTH*(s*.048),p+NORTH*(s*.028),.267,'Steel',16)
                        g.pipe(p,p+NORTH*(s*.038),.221,'GlassDark',16)
                        if not g.lod:ring(g,p+NORTH*(s*.014),.278,.036,'Weld',NORTH,18,6)
                    else:
                        g.box(p,(1.084,.831,.082),'Weld',.013)
                        g.box(p+NORTH*(s*.035),(.986,.735,.056),'Glass' if j%3 else 'GlassDark')
                        g.box(p+UP*.456,(1.16,.07,.29),'Plate')
            for j in range(5):
                p=V((s*(w*.5+.026),h+1.54,21.671+1.66*j))
                g.box(p,(.09,.857,.94),'Weld')
                g.box(p+RIGHT*(s*.04),(.078,.777,.826),'Pane' if j%2 else 'GlassDark')
            if i>=1:
                g.box((s*5.72,h-.06,25),(1.21,.151,9.246),'Stamped')
                guard(g,(s*6.24,h,20.44),(s*6.24,h,29.52),.98,'Cabin')
                for k in range(5):
                    p=V((s*6.126,h-.102,20.784+k*2.11))
                    g.beam(p,p-RIGHT*s*.951-UP*.752,.127,.13,'Verdigris')
    g.box((0,8.094,25),(13.989,.179,10.157),'Plate',.03)
    g.box((0,9.471,24.8),(10.908,2.708,8.39),'Cabin',.168)
    g.box((0,9.697,24.8),(11.13,1.3,8.6),'GlassDark',.126)
    g.box((0,10.834,24.8),(11.831,.25,9.339),'Verdigris',.069)
    for s in (-1,1):
        for k in range(8):
            p=V((-4.791+1.37*k,9.72,24.8+s*4.324))
            g.box(p,(1.247,1.058,.064),['Glass','Pane','Glass','PaleGlass','Glass','GlassDark','Pane','Glass'][k])
            if not g.lod:
                g.box(p+RIGHT*.689,(.091,1.421,.218),'Cabin')
                g.beam(p+UP*.566,p-UP*.033+NORTH*(s*.069)+RIGHT*.484,.02,.02,'Steel')
        for k in range(6):
            g.box((s*5.577,9.72,21.3+k*1.395),(.071,1.038,1.269),'Glass' if k%4 else 'Pane')
        guard(g,(s*6.939,8.12,19.951),(s*6.939,8.12,30.023),.96,'Cabin')
        guard(g,(-6.928,8.122,25+s*4.992),(6.928,8.122,25+s*4.992),.96,'Cabin')
        if g.lod<2:
            buoy_ring(g,(s*5.92,8.69,19.875),NORTH)
            for x in (4.11,4.52):
                p=V((s*x,.03,20.397))
                g.pipe(p,p+UP*7.992,.091,'Weld',9)
                for k in range(6):g.pipe(p+UP*(1.213*k),p+UP*(1.213*k+.062),.13,'Steel',10)
            g.pipe((s*6.73,8.2,20.24),(s*6.73,9.58,20.24),.036,'Steel',7)
            g.pipe((s*6.73,9.58,20.24),(s*6.73,9.826,20.24),.13,'Red' if s==1 else 'Emerald',11)
    antenna(g,(-1.138,10.949,22.58),6.238)
    g.box((1.1,12.79,27.15),(3.386,4.12,2.821),'HullRed',.22)
    g.box((1.1,14.474,27.15),(3.457,.682,2.871),'Graphite',.19)
    g.box((1.1,13.082,27.15),(3.41,.349,2.841),'Cabin')
    for s in (-1,1):
        p=V((1.1+.72*s,14.79,27.27))
        g.pipe(p,p+UP*.772+NORTH*.28,.569,'Steel',16,.474)
        g.pipe(p+UP*.779+NORTH*.287,p+UP*.84+NORTH*.312,.404,'Carbon',16)
    if not g.lod:
        hang(g,4.42,8.06,19.87,pi,2.02,627)
        hang(g,-5.27,5.433,20.381,pi,3.067,331)
        hang(g,-3.96,5.41,20.373,pi,2.35,543)

def derrick(g,x,y,z,w,h,d):
    # Twin-port cargo derricks. Slewing gear, luffing boom and twin purchase.
    p=V((x,y-h*.5,z))
    n=(22,12,8)[g.lod]
    top=p+UP*h
    g.pipe(p,top,.339,'HullYard',n,.289)
    fore=z<0
    reach=18.41 if fore else 16.7
    f=radial(.58 if fore else -2.13)
    side=f.cross(UP)
    s=p+UP*(h*.476)
    a=s+f*1.061
    head=a+f*reach+UP*(h*(.27 if fore else .04))
    for height in (.11,.83,h*.427,h*.534,h-.32):
        q=p+UP*height
        g.pipe(q,q+UP*.232,.418,'Weld',n)
    g.pipe(s-UP*1.128,s+UP*.724,.619,'HullRed',n)
    g.pipe(s-UP*.933,s-UP*.66,1.963,'Weld',n)
    g.pipe(s-UP*.678,s-UP*.581,1.984,'HullYard',n)
    # Counterweight slabs and operator's enclosed cabin.
    yaw=math.atan2(f.x,f.z)
    for k in range(3 if g.lod<2 else 1):
        g.box(s-f*1.262+UP*(-.366+k*.366),(2.338,.334,1.211),'Weld',.038,yaw)
    g.box(s+side*1.061+f*.716+UP*.351,(1.478,1.876,1.579),'HullYard',.057,yaw)
    g.box(s+side*1.061+f*.716+UP*.626,(1.501,.917,1.627),'Glass',.063,yaw)
    g.box(s+side*1.061+f*.716+UP*1.353,(1.667,.171,1.8),'Weld',.03,yaw)
    g.beam(s,a,.453,.501,'Weld')
    g.beam(top-side*1.092,top+side*1.092,.232,.375,'Plate')
    g.pipe(top,top+UP*.208,.156,'Red',10)
    bottom=[a-side*.716,a+side*.716,a+UP*1.315]
    tip=[head-side*.441,head+side*.441,head+UP*.704]
    for b,c in zip(bottom,tip):g.beam(b,c,.174,.159,'HullYard')
    spans=13 if g.lod==0 else 8
    for i in range(spans if g.lod<2 else 0):
        for j in range(3):
            u,v=j,(j+1)%3
            if i%2:u,v=v,u
            b=bottom[u].lerp(tip[u],i/spans)
            c=bottom[v].lerp(tip[v],(i+1)/spans)
            g.beam(b,c,.088,.09,'HullYard')
            if not g.lod:g.beam(b,bottom[v].lerp(tip[v],i/spans),.07,.089,'Weld')
    end=head-UP*(4.24 if fore else 6.72)
    for sign in (-1,1):
        q=top+side*sign*.85
        r=tip[2]+side*sign*.348
        g.pipe(q,r,.046,'Wire',5)
        g.pipe(q,s-f*1.429+side*(sign*.792),.052,'Wire',5)
        g.pipe(r,end+side*(sign*.186),.039,'Wire',5)
        if g.lod==2:continue
        for c in (q,r):
            g.pipe(c-side*.133,c+side*.133,.291,'HullYard',12)
            g.pipe(c-side*.154,c+side*.154,.12,'Steel',8)
        q=p+side*(sign*.275)+f*.392
        g.pipe(q,q+UP*(h-.52),.029,'Tin',6)
        g.box(a+side*(.586*sign),(.207,.719,.913),'Weld',.045,yaw)
    if not g.lod:
        for i in range(int(h/.325)-1):
            q=p+f*.392+UP*(.34+i*.325)
            g.pipe(q-side*.274,q+side*.274,.023,'Weld',6)
        for i in range(13):
            q=s-UP*.581+radial(i*tau/13)*1.937
            r=s-UP*.581+radial((i+1)*tau/13)*1.937
            g.pipe(q,q+UP*.898,.027,'HullYard',6)
            g.pipe(q+UP*.893,r+UP*.893,.033,'HullYard',6)
    g.pipe(end-side*.271,end+side*.271,.384,'HullYard',12)
    g.pipe(end-side*.282,end+side*.282,.211,'Weld',10)
    if g.lod<2:ring(g,end-UP*.487,.187,.055,'Steel',side,14,6)

def freighter(g):
    shell(g,7,34,6,True)
    container=0
    for i,(category,args) in enumerate(footprint('Freighter')):
        x,y,z,w,h,d=args
        if category=='Ladder':ladder(g,i,*args)
        if category=='Cargo':
            cargo(g,container,*args)
            container+=1
        if category=='Girder':derrick(g,*args)
        if category=='Tank':tank(g,*args)
        if category=='Rail' and d>10:
            guard(g,(x,.005,z-d*.5),(x,.005,z+d*.5),h,'Plate')
            if not g.lod:
                buoy_ring(g,(x*.978,.534,z+(d*.5-1.42)*(1 if z<0 else -1)),RIGHT)
                for k in (-1,1):
                    p=V((x,.052,z+k*7.34))
                    g.pipe(p,p+UP*1.321,.037,'Weld',7)
                    g.pipe(p+UP*1.272,p+UP*1.47,.081,'Cabin',7)
    bridge(g)
    cable(g,(-4,19.1,-24),(-4,16.09,17),2.174,.024,segments=22)
    cable(g,(-4,16.1,17),(-1.138,17.119,22.58),.68,.026,segments=7)
    g.socket('Marine',(2,.01,-3))
    g.socket('Tools',(-3,.01,13))
    g.socket('Mooring',(7.1,-1.7,-9))

def skiff(g):
    shell(g,2.5,6,2,False)
    for i,(kind,params) in enumerate(footprint('Skiff')):
        if kind=='Ladder':ladder(g,i,*params)
    g.box((0,1.12,4),(3.376,2.24,2.993),'Peeling',.126)
    g.box((0,2.279,4),(3.688,.16,3.257),'HullGreen',.063)
    for s in (-1,1):
        for i in range(3):
            p=V((i*1.071-1.071,1.579,4+s*1.493))
            g.box(p,(.96,.79,.089),'Weld',.024)
            g.box(p+NORTH*(s*.033),(.841,.701,.039),'Pane' if i else 'Glass')
            if i<2:
                p=V((s*1.689,1.566,3.33+i*1.31))
                g.box(p,(.097,.821,1.163),'Weld')
                g.box(p+RIGHT*(s*.039),(.051,.738,1.084),'Glass')
        g.pipe((s*1.368,2.14,5.11),(s*1.368,3.114,5.11),.19,'Steel',14)
        g.pipe((s*1.368,2.879,5.11),(s*1.368,3.104,5.11),.204,'Graphite',14)
        g.pipe((s*1.34,.08,2.382),(s*1.34,2.21,2.382),.037,'Rust',6)
    antenna(g,(.22,2.27,4.59),3.397)
    g.pipe((-.56,2.38,3.41),(-.56,2.81,3.41),.369,'Cabin',16)
    g.orb((-.56,2.82,3.41),(.365,.247,.365),'Cabin',13,5)
    buoy_ring(g,(.52,.724,2.372),NORTH)
    g.socket('Marine',(0,0,1))
