"""Ebb 17. Port pilot launch with a rounded pilothouse, crash rails and a recovery winch."""
from loft import *
from dockyard import hatch, capstan
from vessels import buoy_ring
from freight import ink

def railings(g):
    # Sections end before each embarkation ladder. The bow rises where it meets the fairlead.
    for sign in (-1,1):
        nose=[(.56,-5.914,.69),(.713,-5.853,.67),(1.32,-5.631,.574),(1.802,-5.332,.482),
              (2.20,-4.881,.354),(2.394,-4.493,.281),(2.48,-3.77,.226),(2.48,-1.02,.224)]
        stern=[(2.48,.97,.224),(2.48,3.719,.269),(2.447,4.969,.281),(2.322,5.571,.316),
               (2.099,5.848,.335),(1.84,5.965,.337),(.661,5.97,.337)]
        for segment in (nose,stern):
            base=[V((sign*x,.0,z)) for x,z,h in segment]
            top=[V((sign*x,h,z)) for x,z,h in segment]
            # Inset flange, plated sides, closed top edge and continuous rubber rubbing strake.
            for i,(a,b) in enumerate(zip(base,base[1:])):
                c,d=top[i],top[i+1]
                n=UP.cross(b-a).normalized()*sign
                end_a,end_b=[ [g.point(q+n*t+UP*k) for t,k in ((-.088,-.192),(.019,-.192))]+
                         [g.point(r+n*.019),g.point(r-n*.088)] for q,r in ((a,c),(b,d))]
                for j,mat in enumerate(('HullWet','HullCoat','WheelTrim','Faded')):
                    k=(j+1)%4
                    g.face((end_a[j],end_a[k],end_b[k],end_b[j]),mat,flip=sign<0)
                g.face(end_a,'WheelTrim',flip=sign>0)
                g.face(end_b,'WheelTrim',flip=sign<0)
                if g.lod<2:
                    g.beam(a-n*.079,c-n*.077,.067,.13,'Scupper')
                    if segment==nose and i in (2,4,6):
                        g.beam(a-n*.289,c-n*.065,.054,.049,'WheelTrim')
            tube(g,[p+UP*.012 for p in top],.057,'WheelTrim',(9,6,4)[g.lod])
            tube(g,[p-UP*.183+RIGHT*(sign*.026) for p in base],.093,'Rubber',(11,7,5)[g.lod])
            if g.lod==2:continue
            # Bent continuous handrails with swaged ferrules.
            pts=[q+UP*.536-RIGHT*(sign*.051) for q in top]
            tube(g,[top[0],pts[0]-UP*.07,pts[0].lerp(pts[1],.68)]+pts[1:-1]+
                 [pts[-1].lerp(pts[-2],.153),pts[-1]-UP*.075,top[-1]],.03,'Steel',8,sweep=2)
            for i in range(2,len(top)-1,2):
                g.pipe(top[i],pts[i],.031,'WheelTrim',7)
                g.pipe(top[i],top[i]+UP*.109,.049,'Weld',8)
            for j in range(len(pts)-1):
                cable(g,pts[j]-UP*.269,pts[j+1]-UP*.269,.029,.012,'Wire',3)
        if g.lod==2:continue
        for z in (-3.15,-1.52,1.411,3.65):
            # Two old tires and two bulb fenders, all tied off to the deck.
            q=V((sign*2.63,-.44,z))
            if abs(z)>3:
                ring(g,q,.351,.119,'Rubber',RIGHT,26-g.lod*11,9-g.lod*4)
                if not g.lod:
                    for side in (-1,1):ring(g,q+RIGHT*(side*.102),.345,.015,'Graphite',RIGHT,25,5)
            else:
                lathe(g,q,UP,[(-.398,.041),(-.363,.143),(-.276,.201),(-.176,.214),
                    (.253,.219),(.346,.192),(.433,.079),(.524,.062)],
                    ['Weld','Faded','Faded','Faded','Faded','WheelTrim','Scupper'],16-g.lod*6)
            for side in (-1,1):
                p=q+NORTH*(side*.155)+UP*.324
                tube(g,[p,p+UP*.217,q+UP*.716-RIGHT*(sign*.232)+NORTH*(side*.319)],.022,'Rope',6)
        for z in (-4.811,5.27):
            q=V((sign*1.666,.014,z))
            for k in (-1,1):
                b=q+NORTH*(k*.208)
                lathe(g,b,UP,[(0,.119),(.049,.119),(.081,.077),(.282,.077),(.302,.107),(.34,.112)],
                    ['Weld','Weld','Steel','Graphite','WheelTrim'],10)
            g.pipe(q-NORTH*.424+UP*.222,q+NORTH*.424+UP*.222,.047,'Steel',8)

def wheelhouse(g):
    # Envelope is centred on the domain's 3.40 x 3.00 m collision volume.
    origin=V((0,0,3.35))
    def loop(y,width,depth,cut,lean=0):
        points=[]
        for i in range(4):
            a=pi*(1-i*.5)
            for j in range(4):
                t=a-pi*.5*j/3
                x=(width-cut)*(-1 if i in (0,3) else 1)+cut*cos(t)
                z=(depth-cut)*(1 if i<2 else -1)+cut*sin(t)
                points.append(origin+V((x,y,z+lean)))
        return points
    g.bands([loop(*s) for s in [(-.03,1.698,1.49,.405),(.131,1.698,1.49,.405),
        (.176,1.682,1.473,.427),(.873,1.553,1.324,.529,.063),
        (1.017,1.526,1.292,.551,.076),(1.061,1.572,1.343,.539,.069)]],
        ['Scupper','WheelTrim','HullGreen','Faded','WheelTrim'],smooth=True)
    # Reverse raked windscreen with a faceted wraparound corner. The rear door
    # interrupts both sills in its own bay, with a sealed bulkhead below the visor.
    bottom=[(-1.509,-.889),(-1.509,.883),(-1.058,1.269),
            (1.058,1.269),(1.509,.883),(1.509,-.889),(.931,-1.228),(-.931,-1.228)]
    def at(j,u,t):
        x,z=bottom[j];b,d=bottom[(j+1)%len(bottom)]
        return origin+V(((x+(b-x)*u)*(1+.057*t),1.032+t*1.102,
            (z+(d-z)*u)*(1+.172*t)+.079-.109*t))
    for j in range(len(bottom)):
        n=(at(j,1,.5)-at(j,0,.5)).cross(UP).normalized()
        count=3 if j==6 else 2 if j in (0,4) else 1
        g.beam(at(j,0,0),at(j,0,1),.101,.106,'Faded')
        for k in range(count):
            def pane(u,v):return at(j,(u+k)/count,v)
            if k:g.beam(pane(0,0),pane(0,1),.091,.084,'Faded')
            for offset,margin,mat in [(0,0,'Cabin'),(.021,.072,'Rubber'),(.028,.105,('Pane','Glass','Shield','GlassDark')[(j+k)%4])]:
                if j==2 and margin>0:continue
                ps=[pane(a,b)+n*offset for a,b in [(margin,margin),(1-margin,margin),
                                                    (1-margin,1-margin),(margin,1-margin)]]
                g.face([g.point(p) for p in ps],mat)
                if g.lod<2 and offset==.021:
                    for i,p in enumerate(ps):g.beam(p,ps[(i+1)%4],.021,.021,'Steel')
            if not g.lod and j==6:
                q=pane(.433,.949)+n*.067
                tip=pane(.603,.461)+n*.079
                g.pipe(q,tip,.015,'Graphite',7)
                g.pipe(tip-UP*.336-NORTH*.096,tip+UP*.373+NORTH*.115,.023,'Rubber',8)
    g.bands([loop(*s) for s in [(2.077,1.661,1.574,.472,-.069),(2.134,1.776,1.74,.547,-.092),
        (2.221,1.771,1.729,.548,-.093),(2.256,1.734,1.707,.548,-.091),
        (2.322,1.291,1.289,.605,-.071),(2.351,1.08,1.082,.611)]],
        ['WheelTrim','HullGreen','WheelTrim','Faded','Faded'],smooth=True)
    # Aft hatch is flush with the 1.15 m landing and faces the widened boarding space.
    hatch(g,(0,0,4.787),NORTH,'HullGreen')
    if g.lod==2:return
    buoy_ring(g,(-.797,.556,1.864),NORTH)
    for sign in (-1,1):
        q=origin+RIGHT*(sign*1.682)
        tube(g,[q+NORTH*.897+UP*.701,q+NORTH*.827+UP*1.143,q+NORTH*.782+UP*1.836,
                q+NORTH*.685+UP*2.084],.023,'Steel',8,sweep=3)
        # Cabinet vents, hand-painted yard number, dogged side access plate.
        for i in range(5):
            p=V((sign*(1.654-i*.013),.389+i*.073,3.932))
            g.beam(p-NORTH*.279,p+NORTH*.279,.046,.039,'Graphite')
        normal=RIGHT*sign
        ink(g,V((sign*1.669,.558,2.833)),-NORTH*sign,UP,.265,.359,'17','Faded')
    for j in range(5):
        p=V((.716,.433+.083*j,1.853+.022*j))
        g.beam(p-RIGHT*.351,p+RIGHT*.351,.047,.048,'Scupper')

def roof_gear(g):
    # Backstay, twin leaning mast legs, radar drive, light housings, whip and aerial leads.
    m=V((.097,2.24,3.966))
    mast=V((0,1,.195)).normalized()
    for sign in (-1,1):
        a=m+RIGHT*(sign*.842)
        b=m+mast*2.321+RIGHT*(sign*.093)
        g.pipe(a,b,.076,'WheelTrim',10,.047)
        g.pipe(a+NORTH*.563,a.lerp(b,.59),.046,'Steel',8)
        g.pipe(a,a+UP*.167,.116,'Scupper',12)
        q=m+RIGHT*(sign*1.089)+mast*1.33
        g.pipe(q-UP*.043,q+UP*.185,.091,'Graphite',10)
        g.pipe(q+UP*.111,q+UP*.189,.099,'Light',10)
        g.pipe(m+mast*.929,q,.038,'WheelTrim',7)
        if g.lod<2:
            cable(g,b,V((sign*1.393,2.237,2.397)),.256,.013,'Wire',10)
            r=V((sign*1.404,2.313,2.675))
            g.pipe(r,r+UP*.459,.068,'Steel',9,.051)
            g.pipe(r+UP*.43,r+UP*(1.523+sign*.342),.015,'Wire',6,.006)
    p=m+mast*1.33
    g.pipe(p-RIGHT*1.181,p+RIGHT*1.181,.065,'Cabin',10)
    q=m+mast*2.284
    lathe(g,q,UP,[(0,.215),(.12,.225),(.143,.121),(.244,.119),(.338,.176)],
          ['WheelTrim','Steel','Carbon','WheelTrim'],12)
    g.box(q+UP*.362,(1.59,.131,.224),'Faded',.04,.234)
    g.pipe(m-NORTH*.583,m+mast*2.873,.042,'Steel',9,.031)
    g.pipe(m+mast*2.82,m+mast*3.056,.086,'Light',10)
    # Radar dome and recessed searchlight in a yoke.
    q=V((-.786,2.297,2.841))
    lathe(g,q,UP,[(0,.161),(.148,.224),(.154,.424),(.233,.459),(.472,.433),
        (.58,.383),(.693,.29),(.748,.144),(.761,.044)],
        ['WheelTrim','Scupper','WheelTrim','Faded','Faded','Faded','Faded','Faded'],(28,16,8)[g.lod])
    p=V((.817,2.294,2.089))
    g.pipe(p,p+UP*.273,.144,'Scupper',12)
    u=p+UP*.442
    n=V((.39,-.147,-1)).normalized()
    lathe(g,u,n,[(-.29,.116),(-.235,.19),(-.183,.222),(.068,.239),(.111,.253),(.169,.248),
                 (.178,.211),(.133,.192)],['Steel','Weld','Scupper','WheelTrim','Steel','WheelTrim','PaleGlass'],20-g.lod*5)
    for sign in (-1,1):
        a=u+UP.cross(n).normalized()*(sign*.264)
        g.pipe(a,p+UP*.168,.034,'WheelTrim',7)
        if not g.lod:hexagon(g,a,UP.cross(n).normalized()*sign,.056,'Steel')

def deck_gear(g):
    capstan(g,V((-1.781,.011,-3.677)),.917)
    if g.lod==2:return
    q=V((0,.016,-2.433))
    oval(g,q,RIGHT,NORTH,1.083,1.416,.059,'WheelTrim',32,.328)
    for x in (-.492,.492):
        u=q+RIGHT*x
        g.box(u,(.951,.037,2.604),'Tread',.012)
        for z in (-.87,.87):
            a=u+NORTH*z
            g.pipe(a,a+UP*.031,.151,'Steel',12)
            g.pipe(a+UP*.032,a+UP*.047,.111,'Graphite',12)
            g.pipe(a+UP*.054-RIGHT*.148,a+UP*.054+RIGHT*.148,.02,'Steel',8)
    if not g.lod:
        pts=[V((-1.646,.388,-3.496)),V((-1.583,.133,-3.359)),V((-1.46,.049,-3.168)),
             V((-1.559,.041,-2.662)),V((-1.722,.041,-2.384))]
        for i in range(129):
            a=i*tau/24; r=.32-.00057*i
            pts.append(V((-1.707+r*.791*sin(a),.048+.0025*i,-1.965-r*1.327*cos(a))))
        tube(g,pts,.031,'Rope',7,sweep=2)
    for x in (-1,1):
        a=V((x*1.958,.014,1.349))
        for i in range(6):
            b=a-RIGHT*(x*.094*i)
            g.beam(b-NORTH*.258,b+NORTH*.258,.042,.026,'Scupper')
        # Whaleback hatch grips and two low, bolted fairleads.
        p=V((x*1.018,.009,-4.862))
        lathe(g,p,UP,[(0,.171),(.092,.173),(.103,.13),(.145,.121)],
            ['Weld','WheelTrim','Scupper'],14)
        arc(g,p+UP*.121,NORTH,.087,.031,'Steel',0,pi,13,6)

def launch(g):
    wheelhouse(g)
    roof_gear(g)
    railings(g)
    deck_gear(g)
