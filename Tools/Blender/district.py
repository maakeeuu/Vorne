"""Flooded weather station, ferry terminal, warehouse and pump works.

Hard collision comes from the same kit as the headless simulation. The occupied
terraces use an open perimeter for diving. Sealed curtain walls are opaque.
"""
from vessels import *

def pier(g,x,y,z,w,h,d,kind):
    timber=kind in ('Jetty','Exchange','Workshop')
    floating=kind=='Buoy'
    marine=kind in ('Archive','DiveBell')
    mat='Pier' if timber else 'HullRed' if floating else 'SeaWall' if marine else 'Slab'
    g.box((x,y-.025,z),(w-.085,h-.051,d-.085),'Weld' if floating else mat,.054)
    if timber and g.lod<2:
        n=int(d/.342)
        for k in range(n):
            g.box((x,-.027,z-d*.5+d*(k+.5)/n),(w,.054,d/n-.011),'Crate' if k%13==2 else 'Pier',.006)
    else:g.box((x,-.031,z),(w,.062,d),mat,.009)
    if floating:
        g.pipe((0,-1.47,0),(0,-.478,0),2.394,'HullRed',24,2.528)
        g.pipe((0,-1.28,0),(0,-1.09,0),2.458,'Cabin',24)
        g.pipe((0,-1.83,0),(0,-1.46,0),.34,'Weld',14,2.41)
        g.pipe((0,-37,0),(0,-1.63,0),.041,'Wire',5)
        return
    for s in (-1,1):
        m='Drift' if timber else 'Verdigris' if marine else 'Concrete'
        g.box((x+s*(w*.5-.037),-.378,z),(.196,.439,d+.08),m,.019)
        g.box((x,-.318,z+s*(d*.5-.04)),(w,.452,.197),m,.019)
        for k in (-1,1):
            p=V((x+s*(w*.5-.93),-.415,z+k*(d*.5-.94)))
            if timber:
                g.pipe(p-UP*16,p,.314,'Drift',(12,8,6)[g.lod])
                g.pipe(p-UP*2.83,p-UP*.733,.325,'Wet',10)
            else:
                g.box(p-UP*19,(1.15,38,1.15),'SeaWall',.046)
                g.box(p-UP*.43,(1.55,1.02,1.55),'Concrete',.03)
                g.box(p-UP*1.52,(1.225,.551,1.225),'Wet')
            if g.lod<2:
                for r in (.19,.71):
                    a=p-UP*2.451
                    g.beam(a,p+V((-s*w*r*.38,-.24,0)),.232,.244,m)
                    g.beam(a,p+V((0,-.24,-k*d*r*.38)),.231,.244,m)
            if g.lod==0 and not marine:
                # Floating fenders and cleats are deliberately outside the climbing lane.
                q=V((s*(w*.5+.145),-.659,k*(d*.5-1.6)))
                ring(g,q,.302,.109,'Rubber',RIGHT,21,7)
                for r in (-1,1):
                    a=q+NORTH*(r*.23)
                    g.pipe(a+UP*.202,a+UP*.592-RIGHT*(s*.154),.022,'Rope',6)
                g.box((s*(w*.5-.189),.063,k*(d*.5-.247)),(.253,.133,.516),'Weld',.022)
                g.box((s*(w*.5-.189),.147,k*(d*.5-.247)),(.297,.054,.629),'Steel',.015)
        if g.lod<2:
            for k in range(max(1,int(w/2.36))):
                offset=(k+.5)*w/int(w/2.36)-w*.5
                q=V((x+offset,-.261,z+s*(d*.5+.063)))
                g.box(q,(.153,.394,.071),'Weld')
                if not g.lod:
                    for m in (-1,1):
                        g.pipe(q+UP*(m*.129),q+NORTH*(s*.069)+UP*(m*.129),.036,'Steel',6)

def terrace(g,x,y,z,span,angle,seed):
    # Soil holders carry small wind-pruned trees. Avoid occupied floor heights.
    rng=random.Random(seed)
    n=radial(angle);side=n.cross(UP)
    origin=V((x,y,z))
    g.box(origin,(span,.638,1.7),'Concrete',.058,angle)
    g.box(origin+UP*.334,(span-.176,.117,1.47),'Peat' if g.lod<2 else 'Moss',0,angle)
    g.box(origin-UP*.243+n*.886,(span+.085,.17,.177),'SeaWall',0,angle)
    for i in range(math.ceil(span/2.34)):
        p=origin+side*rng.uniform(-span*.38,span*.38)
        h=rng.uniform(1.43,3.8)
        q=p+UP*h+n*rng.uniform(.25,1.57)+side*rng.uniform(-1.06,1.06)
        g.pipe(p,q,.128,'Root',7-g.lod,.043)
        for j in range((8,5,3)[g.lod]):
            a=j*2.4
            d=radial(a)
            branch=q+d*rng.uniform(.3,1.62)+UP*rng.uniform(-.645,.823)
            if not g.lod:g.pipe(q-UP*.48,branch,.044,'Root',5,.018)
            for k in range((4,2,1)[g.lod]):
                direct=radial(a+k*1.54)
                r=1+g.lod*.39
                card(g,'Camphor' if i%2 else 'BayLaurel',branch-direct*.333,
                     (direct*.947+UP*.64)*r,direct.cross(UP),1.429*r,-.86,.34,2 if not g.lod else 1,.19,.36*k)
    for j in range(math.ceil(span/.872)):
        a=origin+side*((j+.5)*span/math.ceil(span/.872)-span*.5)+n*.863
        if g.lod<2:
            hang(g,*a,angle,rng.uniform(1,4.92),seed+j*217)
        card(g,'BayLaurel',a-UP*.035,n*.431+UP*.882,side,1.44,.362,.52,1,.21)
        card(g,'Bracken',a+UP*.181,n*.445-UP*1.265,side,.88,-.75,.41,2 if g.lod<2 else 1,.18)

def curtain(g,x,y,z,w,h,d):
    # West and east bays turn the corner into two deep vertical fins.
    floor=4
    low=y-h*.5;roof=y+h*.5
    g.box((x,(low+1)*.5,z),(w,1-low,d),'SeaWall',.142)
    g.box((x,-1.54,z),(w+.073,.712,d+.077),'Wet')
    g.box((x,(roof+1)*.5,z),(w,roof-1,d),'GlassDark',.082)
    rng=random.Random(44)
    for face,angle in enumerate([pi,0,pi*.5,-pi*.5]):
        n=radial(angle)
        across=n.cross(UP)
        span=w if face<2 else d
        p=V((x,0,z))+n*((d if face<2 else w)*.5+.039)
        bays=8 if face<2 else 4
        for j in range(bays+1):
            offset=(j/bays-.5)*span
            q=p+across*offset
            cap='Plaster' if j in (0,bays) else 'Verdigris' if j%2==0 else 'Steel'
            if g.lod<2 or j%2==0:
                g.box(q+UP*(roof*.5),( .305 if j in (0,bays) else .14,roof,.42 if j%2==0 else .222),cap,.015,angle)
        for i in range(15):
            yy=i*floor
            cut=2.75 if i==14 else 3.74
            g.box(p+UP*(yy+.312)+n*.067,(span+.13,.556,.321),'Concrete' if i%4==0 else 'Verdigris',0,angle)
            if g.lod==2:
                g.box(p+UP*(yy+cut*.5+.321),(span-.14,cut-.65,.112),'Glass' if i%5 else 'Pane',0,angle)
                continue
            for j in range(bays):
                offset=((j+.5)/bays-.5)*span
                q=p+across*offset+UP*(yy+.641+(.5*(cut-.684)))
                height=cut-.684;width=span/bays-.129
                pick=rng.random()
                mat='Glass' if pick<.47 else 'Pane' if pick<.71 else 'GlassDark' if pick<.93 else 'PaleGlass'
                if i<2:mat='GlassDark' if j%3 else 'Verdigris'
                if i in (6,7,10,13,14) and pick<.29:
                    g.box(q,(width,height,.117),'Shade',0,angle)
                    if g.lod==0:
                        # Chipped panes. Triangulate the broken edge on the facade.
                        a=q+n*.092-UP*(height*.49)
                        b=a+UP*(height*.492)
                        pts=[a-across*(width*.49),a+across*(width*.49),b+across*(width*.49)+UP*.372,
                            b+across*(width*.13)-UP*.39,b-across*(width*.11)-UP*.14,b-across*(width*.49)+UP*.717]
                        g.face([g.point(t) for t in pts],'Pane')
                        g.beam(q+UP*(height*.416),q-UP*.356+across*.31+n*.616,.043,.071,'Steel')
                else:
                    g.box(q,(width,height,.099),mat,0,angle)
                    if not g.lod and pick<.803:
                        g.box(q+n*.064+UP*(height*.28),(width,.067,.078),'Steel',0,angle)
            if i>=3 and (i+face)%5==0:
                g.box(p+UP*yy+n*.324,(span+.11,.139,.81),'Steel',0,angle)
    for s in (-1,1):
        g.box((s*6.79,31.9,8.51),(.65,55.8,1.514),'Plaster',.065)
        g.box((s*7.107,33.216,8.09),(.155,53.026,.22),'Verdigris')
        if g.lod<2:
            for i in (4,8,12):
                g.beam((s*7.08,i*4.06,8.1),(s*7.11,i*4.06+7.82,5.06),.233,.217,'Plaster')
    g.box((0,59.031,8),(13.71,.491,6.115),'Concrete',.037)
    from weather_station import plant
    plant(g)
    for i,(px,yy,pz,span,angle) in enumerate([
        (-2.53,12.121,4.464,7.92,pi),(4.44,20.108,4.467,4.53,pi),
        (.57,36.16,4.42,11.816,pi),(-3.491,52.07,4.38,6.13,pi),
        (2.43,16.186,11.46,8.064,0),(-2.029,40.172,11.47,8.061,0),
        (7.391,28.056,7.531,4.85,pi*.5),(-7.397,28.055,7.53,4.73,-pi*.5),
        (-7.397,8.16,7.53,4.73,-pi*.5),(-3.733,59.31,7.79,4.665,pi)]):
        terrace(g,px,yy,pz,span,angle,44+i*4)
    if g.lod<2:
        cable(g,(-6.7,43.32,5.08),(-4.4,28.15,3.91),4.93,.035)
        cable(g,(2.47,39.329,4.941),(6.252,20.08,4.181),5.41,.039)

def observatory(g):
    from weather_station import lobby
    lobby(g)
    for i,(kind,params) in enumerate(footprint('Observatory')):
        x,y,z,w,h,d=params
        if kind=='Ladder':ladder(g,i,*params)
        elif kind=='Deck':pier(g,*params,'Observatory')
        elif kind=='Tower':curtain(g,*params)
        elif kind in ('Wall','Beam','Slab'):
            mat='Concrete' if kind=='Beam' else 'Plaster' if kind=='Wall' else 'Slab'
            g.box((x,y,z),(w,h,d),mat,.026)
            if kind=='Beam':
                g.box((x,y-1.44,z),(w+.044,.806,d+.044),'SeaWall' if y<3 else 'Verdigris')
                if not g.lod:
                    for k in (.24,.474):g.box((x,y+k,z),(w+.033,.094,d+.03),'Ochre')
                    g.box((x,y+1.691,z),(.744,.331,.744),'Concrete',.022)
            elif kind=='Slab':
                g.box((x,y-.044,z-d*.5),(w,.268,.126),'Verdigris')
                if g.lod==0:
                    for k in (-1,1):
                        g.box((x+k*w*.37,y-.198,z),(.18,.116,d),'Concrete')
            elif g.lod<2:
                g.box((x,y-1.612,z),(w+.038,.443,d+.044),'Verdigris')
                g.box((x,y+.194,z),(w+.034,.143,d+.029),'SeaWall')
        elif kind=='Glass':
            g.box((x,y,z),(w,h,d),'GlassDark')
            for j in range(4):
                g.box((x-w*.5+w*j/3,y,z),(.107,h,.23),'Engine')
                if j<3:
                    for s in (-1,1):g.box((x-w*.5+w*(j+.5)/3,y,z+s*.068),
                        (1.378,h-.318,.051),'Pane' if j==2 else 'Glass')
        elif kind=='Stair':
            g.box((x,y,z),(w,h,d),'Concrete',.009)
            if g.lod<2:g.box((x,y+h*.5-.016,z+(-.169 if x>0 else .169)),(w+.012,.042,.076),'Ochre')
        elif kind=='Rail':guard(g,(x-w*.5,8,z),(x+w*.5,8,z),h,'Verdigris')
    for s in (-1,1):
        x=s*8.5
        a=V((x,0 if x>0 else 4,-3.36*s))
        b=a+NORTH*(6.72*s)+UP*4
        for t in (-1,1):
            q=RIGHT*(1.124*t)
            g.beam(a+q,b+q,.157,.293,'Steel')
            g.beam(a+q+UP*.956,b+q+UP*.956,.059,.059,'Verdigris')
            for i in range(5):
                p=a.lerp(b,i/4)+q
                g.pipe(p,p+UP*.971,.033,'Steel',6)
        g.box((x,4 if x>0 else 8,3.79*s),(2.2,.036,.644),'Stamped')
    # Power and HVAC service along the elevator core, above eye level.
    for i in range(2):
        for j in range(3):
            p=V((-6.501,3.31+i*4-.106*j,4.522-j*.152))
            g.pipe(p,p+RIGHT*12.98,.081,'Weld' if j else 'Ochre',10-g.lod*2)
        if g.lod<2:
            for x in (-5.85,-2,1.339,4.41):
                g.box((x,3.277+i*4,4.378),(.077,.91,.816),'Steel')
            for j in range(11):
                g.box((3.72+j*.083,1.922+i*4,5.116),(.052,2.764,.134),'Engine')
        for j in range(2):
            q=V((-1.458+1.503*j,i*4+1.424,5.137))
            g.box(q,(1.489,2.842,.19),'Engine',.028)
            g.box(q+UP*.76-NORTH*.088,(.47,.592,.097),'GlassDark')
            g.box(q+UP*.76-NORTH*.134,(.329,.461,.018),'Glass')
            g.box(q-UP*1.161-NORTH*.11,(1.357,.349,.071),'Stamped')
        g.box((.013,3.026+i*4,5.049),(3.339,.224,.182),'Weld')
        g.box((1.939,1.351+i*4,5.126),(.183,.47,.219),'Steel')
        g.box((1.939,1.398+i*4,5.002),(.086,.126,.041),'Red')
        if not g.lod:
            for x in (-5.974,-1.362,4.39):
                for z in (-5.24,2.68):
                    a=V((x,i*4+3.625,z))
                    g.box(a,(1.246,.129,.312),'Engine',.022)
                    g.box(a-UP*.066,(1.102,.073,.245),'Foam',.018)
    for i,(x,y,z,l) in enumerate([(-4.852,8,-7.625,4.476),(5.18,7.989,-7.64,2.1),
            (-7.71,4,-7.622,2.863),(-1.168,4,-7.62,1.726),(9.142,4,-7.611,3.186)]):
        hang(g,x,y,z,pi,l,418+i)
    g.socket('Supplies',(4,0,0));g.socket('Technology',(-3,4,4));g.socket('Signal',(0,8,0))
    g.socket('Landing01',(8.5,4,4));g.socket('Landing02',(-8.5,8,-4))

def radio_light(g,p,h,width,mat):
    n=(16,10,7)[g.lod]
    g.pipe(p,p+UP*(h*.89),width,mat,n,width*.72)
    q=p+UP*(h*.86)
    for i in range(3):
        a=q-UP*(i*h*.167)
        g.pipe(a,a+UP*(h*.069),width*(.79+i*.053),'Cabin',n)
    g.pipe(q,q+UP*.176,width*1.41,'Weld',n)
    g.pipe(q+UP*.147,q+UP*(h*.128),width*.677,'Light',n)
    g.pipe(q+UP*(h*.121),q+UP*(h*.155),width*1.08,'HullRed',n,width*.267)
    if g.lod<2:
        for i in range(9):
            b=q+radial(i*tau/9)*(width*.723)
            g.pipe(b,b+UP*(h*.134),.041,'Steel',6)
        g.pipe(q+UP*(h*.148),q+UP*(h*.208),.042,'Steel',7)

def tower(g,kind,x,y,z,w,h,d):
    p=V((x,y-h*.5,z))
    if kind=='Beacon':
        radio_light(g,p,h,1.296,'HullRed')
        for q in (4.132,9.21,17.92):
            g.pipe(p+UP*q,p+UP*(q+.251),1.193,'Steel',16)
        for k in range(12):
            q=p+UP*18.31+radial(k*pi/6)*1.726
            g.pipe(q,q+UP*.84,.034,'Verdigris',6)
            g.pipe(q+UP*.84,q+UP*.84+(radial((k+1)*pi/6)-radial(k*pi/6))*1.726,.034,'Verdigris',6)
        if not g.lod:
            for j in range(34):
                q=p+UP*(3.28+j*.412)-NORTH*(1.337-.011*j)
                g.pipe(q-RIGHT*.262,q+RIGHT*.262,.026,'Rust',6)
                for s in (-1,1):
                    a=q+RIGHT*(.261*s)
                    g.pipe(a,a+NORTH*.192,.027,'Rust',6)
        return
    pump=kind=='PumpStation'
    market=kind=='Exchange'
    core='SeaWall' if pump else 'Plaster'
    roof=y+h*.5
    g.box((x,y,z),(w,h,d),core,.123)
    if pump:
        g.box((x,-1.543,z),(w+.087,.883,d+.091),'Wet')
    c='HullGreen' if market else 'Verdigris' if pump else 'HullBlue'
    for k in range(3 if pump else 4):
        yy=1.852+3.517*k
        for sign in (-1,1):
            g.box((x,yy,z+sign*d*.5),(w-.668,1.428,.097),'GlassDark')
            g.box((x+sign*w*.5,yy,z),(.096,1.428,d-.478),'Glass' if k%2 else 'Pane')
            if g.lod<2:
                for j in range(5):
                    a=x+(j/4-.5)*(w-.672)
                    g.box((a,yy,z+sign*(d*.5+.074)),(.078,1.461,.118),c)
                g.box((x,yy+.788,z+sign*d*.5),(w-.288,.093,.466),'Concrete')
        g.box((x,yy+1.414,z),(w+.338,.266,d+.334),c,.012)
    for s in (-1,1):
        for t in (-1,1):
            g.box((x+s*(w*.5-.124),roof*.5,z+t*(d*.5-.112)),(.41,roof+.71,.396),'Concrete',.016)
    g.box((x,roof+.06,z),(w+.66,.312,d+.641),'Weld')
    if pump:
        terrace(g,x,roof+.246,z-d*.5,6.45,pi,224)
        for i in range(4):
            q=V((x+2.434-i*1.522,roof+.153,z+.961))
            g.pipe(q,q+UP*1.419,.559,'Engine',13)
            g.pipe(q+UP*1.24,q+UP*1.56,.63,'Weld',14)
            if g.lod<2:
                ring(g,q+UP*1.58,.521,.048,'Steel',UP,16,6)
                g.pipe(q+UP*1.519,q+UP*1.57,.428,'Carbon',13)
    elif market:
        antenna(g,(x+.545,roof+.165,z),6.78)
        for sign in (-1,1):
            g.box((x,12.681,z+sign*(d*.5+.189)),(w-.66,.49,.079),'Ochre')
            g.box((x,12.031,z+sign*(d*.5+.19)),(w-.66,.17,.083),'Foam')
        # Coastal weather vane.
        p=V((x-1.11,roof+.192,z-.544))
        g.pipe(p,p+UP*3.449,.067,'Steel',7)
        g.pipe(p+UP*3.216,p+UP*3.154+RIGHT*1.123,.386,'Red',10,.316)
        g.pipe(p+UP*3.154+RIGHT*1.124,p+UP*3.1+RIGHT*1.985,.317,'Cabin',10,.208)
        g.pipe(p+UP*3.1+RIGHT*1.985,p+UP*3.048+RIGHT*2.557,.207,'Red',10,.121)
    else:
        # White medical sign on a petrol field. No protected insignia.
        for sign in (-1,1):
            q=V((x,10.614,z+sign*(d*.5+.118)))
            g.box(q,(2.386,2.38,.22),'Petrol',.088)
            g.box(q+NORTH*(sign*.129),(1.602,.455,.12),'Foam',.028)
            g.box(q+NORTH*(sign*.134),(.455,1.603,.141),'Foam',.028)
        g.pipe((x,roof,z),(x,roof+2.33,z),.873,'Cabin',18)
        g.pipe((x,roof+1.85,z),(x,roof+2.411,z),.91,'Verdigris',18)
        hang(g,x+.981,roof+.229,z-d*.5-.33,pi,3.54,247)

def cladding(g,site,x,y,z,w,h,d):
    washed=site in ('Archive','DiveBell')
    exterior={'Archive':'SeaWall','DiveBell':'HullGreen','Clinic':'Plaster','Exchange':'Peeling',
            'Workshop':'Ribbed','Depot':'Hatch'}[site]
    trim='Weld' if site in ('Workshop','Depot','DiveBell') else 'Verdigris'
    g.box((x,y,z),(w,h,d),exterior,.028)
    g.box((x,.419,z),(w+.066,.871,d+.069),trim)
    g.box((x,h-.097,z),(w+.174,.214,d+.18),'Engine')
    along=w>d
    direction=RIGHT if along else NORTH
    normal=NORTH if along else RIGHT
    yaw=0 if along else pi*.5
    length=w if along else d
    n=math.ceil(length/2.024)
    cy=h*.636
    p=V((x,cy,z))
    for j in range(n):
        q=p+direction*(length*((j+.5)/n-.5))
        a=p+direction*(length*(j/n-.5))
        g.box(a+UP*(h*.5-cy),(.156,h,.372),trim,0,yaw)
        if site=='Workshop' and j%2==0 or site=='Depot' and j<3:continue
        if washed and j%3==0:continue
        g.box(q,(length/n-.123,1.219,.292),'Engine',0,yaw)
        for s in (-1,1):
            frame=q+normal*(s*.154)
            g.box(frame,(length/n-.241,1.093,.052),'GlassDark' if washed or j%3 else 'Pane',0,yaw)
            if g.lod==0:
                g.box(frame+normal*(s*.039),(.04,1.086,.072),'Tin',0,yaw)
                g.box(frame+UP*.631,(length/n-.132,.067,.312),'Weld',0,yaw)
                if site in ('Depot','Workshop'):
                    for k in range(3):
                        g.box(frame+UP*((k-1)*.243)+normal*(.076*s),(length/n-.23,.037,.048),'Steel',0,yaw)
    if g.lod<2:
        for k in range(3):
            q=V((x,.797+k*.421,z))+normal*.264
            g.pipe(q-direction*length*.48,q+direction*length*.48,.048,'Rust' if k==1 else 'Steel',7)
        for i in range(math.floor(length/3)):
            q=V((x,1.21,z))+direction*(length*((i+.5)/math.floor(length/3)-.5))+normal*.258
            g.box(q,(.12,1.047,.18),'Weld',0,yaw)

def shelter(g,site,x,y,z,w,h,d):
    dark=site in ('Archive','DiveBell')
    light=site in ('Exchange','Clinic')
    trim='HullGreen' if light else 'Verdigris' if dark else 'Plate'
    top=y+h*.5
    g.box((x,y,z),(w,h,d),'SeaWall' if dark else 'Slab' if light else 'Hatch',.027)
    g.box((x,y,z-d*.5),(w+.19,.448,.23),trim,.026)
    for s in (-1,1):
        g.box((x+s*w*.5,y,z),(.147,.37,d),trim)
        g.box((x+s*w*.411,y-.221,z),(.183,.31,d-.77),'Engine')
        for k in range(3):
            q=V((x+s*w*.313,top,z+d*((k+.5)/3-.5)))
            if light:
                g.box(q+UP*.31,(1.823,.647,1.127),'Cabin',.069)
                g.pipe(q+UP*.634,q+UP*.69,.459,'Carbon',14)
                if g.lod<2:
                    ring(g,q+UP*.691,.468,.033,'Steel',UP,16,5)
                    for j in range(5):g.box(q+UP*.691+NORTH*((j-2)*.138),(.795,.033,.031),'Steel')
            else:
                g.box(q+UP*.133,(1.636,.312,1.267),'Weld',.038)
                g.box(q+UP*.301,(1.478,.107,1.172),'GlassDark' if dark else 'Pane',.02)
                if g.lod<2:g.box(q+UP*.36,(.108,.102,1.291),'Steel')
        if not g.lod:
            for k in range(4):
                q=V((x+s*w*.253,y-.221,z+d*((k+.5)/4-.5)))
                g.box(q,(1.39,.158,.317),'Weld')
                g.box(q-UP*.089,(1.237,.069,.264),'Foam' if not dark else 'Glass')
    if site=='Depot':
        # Saw-tooth north-light roof, now corroded and partly collapsed.
        for i in range(4):
            a=V((x,top,z+(i-1.5)*d*.238))
            g.beam(a-NORTH*1.585,a+NORTH*1.572+UP*1.618,w-.221,.18,'Ribbed')
            g.box(a+UP*.791+NORTH*1.539,(w-.213,1.631,.114),'Pane')
            for j in range(8):
                p=a+RIGHT*((j-3.5)*2.29)
                g.beam(p-NORTH*1.585,p+NORTH*1.615+UP*1.732,.124,.189,'Rust')
                g.box(p+UP*.811+NORTH*1.501,(.158,1.683,.186),'Weld')
        terrace(g,-4.24,top+.276,z-d*.5,6.11,pi,404)
    if site=='Exchange':
        for s in (-1,1):
            g.pipe((x+s*w*.476,top,z-d*.5),(x+s*w*.476,top+1.549,z-d*.5),.053,'Tin',7)
        cable(g,(x-w*.475,top+1.444,z-d*.5),(x+w*.475,top+1.444,z-d*.5),1.056,.032,'Wire',24)
        if g.lod<2:
            for i in range(19):
                a=(i+.5)/19
                p=V((x+w*.95*(a-.5),top+1.444-4.224*a*(1-a),z-d*.5))
                v=[p-RIGHT*.167,p+RIGHT*.167,p-UP*.396+RIGHT*.169-NORTH*.154]
                mat=('Ochre','Foam','Petrol','Red')[i%4]
                g.bands([list(reversed(v)),[a+NORTH*.009 for a in reversed(v)]],mat)
        from stations import wares
        wares(g)
    if site in ('Clinic','Workshop'):
        terrace(g,-3.645,top+.089,z+d*.408,4.213,0,563)
        hang(g,x-w*.355,top,z-d*.509,pi,1.634,185)
    if site=='Workshop':
        p=V((3.73,top,3.261))
        g.pipe(p,p+UP*4.68,.413,'Weld',14,.34)
        for j in range(4):
            a=p+UP*(.738+1.225*j)
            g.pipe(a,a+UP*.096,.433,'Steel',14)
        g.pipe(p+UP*4.691,p+UP*4.942,.546,'Plate',14,.116)
    if dark:
        for j in range(4):
            p=V((x+(j-2)*1.341,top,z+1.622))
            g.pipe(p,p+UP*.256,.483,'Verdigris',14)
            g.pipe(p+UP*.236,p+UP*(2.33-.432*j),.371,'Weld',12,.295)
            g.pipe(p+UP*(2.326-.432*j),p+UP*(2.45-.432*j),.32,'Steel',12)

def pedestal(g,site,x,y,z,w,h,d):
    market=site=='Exchange'
    g.box((x,y,z),(w-.086,h-.14,d-.115),'Crate' if market else 'Engine',.026)
    g.box((x,h-.049,z),(w,.122,d),'Pier' if market else 'Stamped',.022)
    for j in range(5):
        a=V((x+w*((j+.5)/5-.5),y,z-d*.5+.045))
        g.box(a,(w/5-.058,h-.229,.093),'Drift' if market else 'Verdigris',.013)
        g.box(a+UP*.172-NORTH*.062,(.213,.043,.074),'Steel')
    if market:
        for s in (-1,1):
            a=V((x+s*2.381,h+.018,z))
            g.box(a+UP*.178,(.584,.371,.559),'Stamped',.046)
            g.box(a+UP*.391,(.533,.09,.476),'Steel',.024)
            g.box(a+UP*.194-NORTH*.291,(.387,.118,.043),'GlassDark')
    else:
        g.box((x-.811,h+.097,z),(.478,.134,.467),'Weld',.023)
        g.pipe((x-.811,h+.121,z),(x-.811,h+.52,z),.153,'Engine',10)
        g.box((x-.811,h+.512,z),(.656,.176,.26),'Steel',.022)
        for s in (-1,1):
            g.box((x-.811+.212*s,h+.666,z),(.117,.24,.254),'Engine')
            g.box((x-.811+.16*s,h+.736,z),(.039,.099,.272),'Steel')

def minor(g,site):
    for i,(piece,params) in enumerate(footprint(site)):
        x,y,z,w,h,d=params
        p=V((x,y-h*.5,z))
        if piece=='Deck':pier(g,*params,site)
        elif piece=='Ladder':ladder(g,i,*params)
        elif piece=='Tower':tower(g,site,*params)
        elif piece=='Panel':cladding(g,site,*params)
        elif piece=='Roof':shelter(g,site,*params)
        elif piece=='Tank':tank(g,*params)
        elif piece=='Cargo':cargo(g,4,*params)
        elif piece=='Crate':supply(g,*params)
        elif piece=='Counter':pedestal(g,site,*params)
        elif piece=='Wall':
            g.box((x,y,z),(w,h,d),'Plaster' if site=='Clinic' else 'SeaWall',.017)
            g.box((x,y*.51,z),(w+.037,.516,d+.034),'Verdigris')
        elif piece=='Girder':
            if site=='Buoy':radio_light(g,p,h,.338,'HullRed')
            elif site=='PumpStation':
                g.pipe(p,p+UP*h,.607,'Plate',24,.532)
                for j in range(4):
                    q=p+UP*(j*2.81+11.531)
                    g.pipe(q,q+UP*1.327,.622,'Cabin',16)
                g.pipe(p+UP*21.446,p+UP*22.2,.768,'Graphite',18)
                for j in range(7):
                    q=p+UP*(j*3.056+.128)
                    g.pipe(q,q+UP*.183,.67,'Weld',16)
                if g.lod<2:
                    for s in (-1,1):
                        a=p+RIGHT*(.346*s)-NORTH*.66
                        g.pipe(a,a+UP*21.337,.038,'Verdigris',6)
                    for j in range(57):
                        a=p+UP*(.224+j*.366)-NORTH*.661
                        g.pipe(a+RIGHT*.355,a-RIGHT*.355,.026,'Steel',5)
            else:
                g.box((x,y,z),(w,h,d),'Weld')
                for t in (.064,.749,h-.218):
                    g.box((x,t,z),(w+.113,.125,d+.109),'Tin')
                if site=='DiveBell' and h>6:
                    g.pipe(p+UP*7.42,p+UP*7.644,.313,'HullYard',14)
                    g.pipe(p+UP*7.646,p+UP*8.15,.167,'Light',12)
                    cable(g,p+UP*6.341,V((-3,3.782,3.82)),1.44,.032)
        else:raise ValueError((site,piece))
    if site=='PumpStation':
        from stations import plant_pipework
        plant_pipework(g)
        for i in range(3):
            a=V((-4+.66*i,7.53+.448*i,-5))
            b=V((5+.31*i,7.53+.448*i,6))
            g.pipe(a,b,.291,'HullGreen' if i else 'Rust',14)
            for k in range(5):
                p=a.lerp(b,(k+1)/6)
                g.pipe(p,p+(b-a)*.009,.343,'Steel',14)
        cable(g,(6,19.36,-5),(5,14.23,6),4.59,.024)
    if site=='Jetty':
        for s in (-1,1):
            q=V((s*3.482,-.172,6.832))
            g.pipe(q-UP*7,q+UP*1.347,.151,'Drift',12)
            g.pipe(q+UP*1.211,q+UP*1.361,.164,'Cabin',12)
            if g.lod<2:
                for j in range(4):
                    ring(g,q+UP*(.472+.054*j),.177,.028,'Rope',UP,13,5)
    if site in ('Archive','DiveBell'):
        from stations import marine_lab
        marine_lab(g,site=='Archive')
        rng=random.Random(741)
        # Isolated fans in silty corners leave the swimming lane open.
        for i in range(20 if not g.lod else 9 if g.lod==1 else 4):
            anchor=rng.choice([(-4.745,-4.182),(-4.151,4.122),(4.35,-3.117),(.419,4.181)])
            p=V((anchor[0]+rng.uniform(-.771,.776),-.024,anchor[1]+rng.uniform(-.683,.631)))
            for t in range(5):
                d=radial(t*2.411+rng.random())
                v=d*rng.uniform(.247,.528)+UP*rng.uniform(.232,1.26)
                card(g,'Bracken',p,v,d.cross(UP),rng.uniform(.187,.451),-.714,.726,3,.18)
                if not g.lod:
                    u=V((d.x*.191,.356,d.z*.173))
                    g.pipe(p,p+u,.032,'SeaFan',5,.017)
                    for j in range(3):
                        a=p+u*(.387+j*.21)
                        g.pipe(a,a+d*.149+UP*(.144+j*.063),.023,'Coral',5,.009)
    loot={'Exchange':('Trader',0,1),'Depot':('Tools',-2,1),'PumpStation':('Technology',2,2),
        'Clinic':('Medical',2,-2),'DiveBell':('DeepCache',-2,2),'Archive':('DeepCache',2,3),'Workshop':('Tools',-2,0)}
    name,x,z=loot.get(site,('Supplies',0,0))
    g.socket(name,(x,0,z))
