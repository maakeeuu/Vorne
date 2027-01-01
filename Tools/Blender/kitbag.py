"""Seafarer's holdall with worn oilcloth, side pockets and an open zip."""
from loft import *

def duffel(g,main='Oilskin',length=.553,seed=5):
    lx=length
    rng=random.Random(seed)
    phase=rng.random()*tau
    def seam(t,u,inflate=0):
        # Flatten the bottom at the contact patch. The crown sags at the zip.
        x=lx*t
        a,b=cos(u),sin(u)
        falloff=.748+.264*max(0,1-abs(t)**5)**.319
        end=abs(t)**7
        control=math.exp(-((abs(t)-.524)/.076)**2)
        pinch=.053*control+.042*end
        w=falloff*(1-pinch)
        wrinkle=(.0076*sin(36*t+5.371*b+phase)+.0041*sin(65*t+6*a-4*b+1.6)+
            .0025*sin(9*b+73*t-3.1)+.0036*sin(19*t-11*b+phase))*(.36+end*2.7+.61*abs(b))
        wrinkle*=.332+.18*abs(b)+.313*end
        ridge=.0018*sin(41*b+15*t)*(.45+.21*sin(23*t))+.0058*cos(14*b-5*t)
        offset=.018*sin(3*t+phase)*max(0,b)
        z=.283*spow(a,.765)*w+.015*b+.021*t+offset
        y=.252+.254*spow(b,.827)*w
        z+=a*(wrinkle+ridge)+.011*sin(8*t+b*3)
        y+=b*wrinkle+.013*a+.021*t*b-.046*max(0,b)**12*(1-.5*t**2)
        z+=inflate*a;y+=inflate*b
        if y<.023:y=.009+(y+.035)*.173
        return V((x-.017*end*sin(2*u),y,z))
    divisions=(72,36,14)[g.lod]
    radial_count=(44,24,12)[g.lod]
    # Parametric unwrap has its seam underneath the foot.
    origin=-pi*.5
    def outer(t,angle,h=0):
        return seam(t,angle,h)
    old=[]
    for j in range(divisions+1):
        t=-1+2*j/divisions
        ring=[g.point(outer(t,origin+i*tau/radial_count)) for i in range(radial_count)]
        if j==0:
            g.face(ring,'Saddle')
        else:
            for i in range(radial_count):
                k=(i+1)%radial_count
                u=origin+(i+.5)*tau/radial_count
                colour=main
                if sin(u)<-.61 or (abs(t)>.949):colour='Saddle'
                if abs(t)<.39 and sin(u)>.989:colour='Rubber'
                a,b=lx*(t-2/divisions),lx*t
                c,d=1.714*i/radial_count,1.714*(i+1)/radial_count
                g.face([old[i],ring[i],ring[k],old[k]],colour,True,uv=[(a,c),(b,c),(b,d),(a,d)])
        old=ring
    g.face(old,'Saddle',flip=True)
    for s in (-1,1):
        # Two end gussets, raised piping and wrinkled bellows pouches.
        side=RIGHT*s
        r=(32,19,9)[g.lod]
        origin=V((lx*s,.238,.027*s))
        band=[]
        for push,inflate in ((-.043,.96),(.032,1.01),(.091,.977),(.108,.841),(.113,.46)):
            band.append([origin+side*push+NORTH*(.162*inflate*spow(cos(i*tau/r),.644))-
                UP*(s*.154*inflate*spow(sin(i*tau/r),.719))+side*(.004*cos(i*4.3)) for i in range(r)])
        g.bands(band,['Webbing',main,main,main],smooth=True)
        if g.lod==2:continue
        tube(g,band[2],.0042,'Webbing',6,closed=True)
        tube(g,[seam(.944*s,i*tau/r,.0043) for i in range(r)],.0067,'Saddle',6,closed=True)
        oval(g,origin+side*.112,NORTH,UP,.094,.069,.004,'Saddle',20)
        eye(g,origin+side*.122-UP*.026,side,.634)
        for t in (-1,1):
            aim=RIGHT*t
            p=seam(.524*t,pi if s<0 else 0,.013)
            p.y=.313
            p+=NORTH*(s*.008)
            oval(g,p,NORTH.cross(UP),UP,.043,.039,.0051,'Brass',20,.422)
            bar=p+NORTH*(s*.006)
            g.pipe(bar-RIGHT*.042,bar+RIGHT*.042,.005,'Tin',7)
        if not g.lod:
            for j in range(3):
                eye(g,origin+side*.114+NORTH*((j-1)*.063)-UP*.105,side,.368)
            tube(g,[seam(.977*s,tau*i/48,.0031) for i in range(48)],.0014,'Thread',4,closed=True)
    if g.lod<2:
        for t in (-1,1):
            seq=[seam(.524*t,-pi*.48+tau*i/68,.017) for i in range(68)]
            woven(g,seq+[seq[0]],RIGHT,.068,.011,'Webbing',1,True)
            for s in (-1,1):
                q=seam(t*.524,0 if s==1 else pi,.012)
                eye(g,q+UP*.096+NORTH*(.006*s),NORTH*s,.415)
            # Buckles close above the belly of the bag.
            c=seam(.52*t,pi*.5,.028)
            oval(g,c,RIGHT,NORTH,.045,.055,.006,'Graphite',22,.425)
            g.pipe(c-RIGHT*.044,c+RIGHT*.044,.0063,'Brass',7)
        for s in (-1,1):
            ends=[seam(t*.524,pi*.5-.682*s,.022) for t in (-1,1)]
            a,b=ends
            cords=[a,a+V((.019,.088,-s*.008)),V((-.17,.555,s*.12)),
                   V((-.083,.576,s*.066)),V((.055,.581,s*.052)),V((.184,.546,s*.106)),
                   b+V((-.023,.1,-s*.032)),b]
            tube(g,path(cords,6 if not g.lod else 3),.014,'Webbing',8)
            tube(g,cords[2:6],.0218,'Saddle',10,sweep=6)
            for end in (a,b):
                oval(g,end,RIGHT,UP,.03,.021,.0053,'Brass',16,.531)
            if not g.lod:
                for c in (-1,1):
                    tube(g,[p+UP*.019+NORTH*.009*c for p in path(cords[2:6],6)],.00124,'Thread',4)
            for t in (0,.021):
                # double-stitched welt on lower panel
                tube(g,[seam(i/25,(pi*1.209 if s<0 else -.671)+t,.006) for i in range(-24,25)],.00234,'Webbing',4)
        for side in (-1,1):
            seq=[seam(i/36,pi*.5+side*.096,.0077) for i in range(-31,32)]
            tube(g,seq,.0062,'Graphite',6)
        c=seam(.704,pi*.5,.016)
        g.box(c,(.043,.017,.041),'Brass',.006)
        oval(g,c-RIGHT*.031+UP*.008,RIGHT,NORTH,.033,.012,.003,'Tin',17)
        if not g.lod:
            for j in range(85):
                a=seam((j-42)*.0196,pi*.5,.011)
                g.pipe(a-NORTH*.016,a+NORTH*.016,.00291,'Brass',5)
        for j in range(2):
            c=seam(0,pi if j==0 else 0,.014)
            # Stiff stitched label on the two large fabric panels.
            n=NORTH*(-1 if not j else 1)
            p=c+n*.014
            g.box(p,(.241,.111,.007),'Faded',.003)
            oval(g,p+n*.005,RIGHT,UP,.112,.048,.0011,'Webbing',22,.207)
            # A stitched anchor motif.
            m=p+n*.006
            oval(g,m+UP*.024,RIGHT,UP,.008,.008,.0029,'Thread',14,.999)
            g.pipe(m+UP*.021,m-UP*.034,.0042,'Thread',6)
            g.pipe(m+UP*.012-RIGHT*.02,m+UP*.012+RIGHT*.02,.0038,'Thread',6)
            for side in (-1,1):
                tube(g,[m-UP*.033,m-UP*.026+RIGHT*.019*side,m-UP*.007+RIGHT*.031*side],
                     .0032,'Thread',5,sweep=4)
            eye(g,p+RIGHT*.087+n*.006,n,.386)
    # A deformed bundle of rope with an untied end and three small bindings.
    if g.lod==0:
        origin=V((-.346,.099,-.421))
        for i in range(4):
            path0=[]
            for j in range(46):
                t=tau*j/45
                rr=.172+.013*cos(3*t+.31*i)+.008*sin(6*t-.604*i)
                a=origin+RIGHT*rr*cos(t)+NORTH*rr*.725*sin(t)+UP*((i-2)*.036+.009*cos(t*3+i))
                path0.append(a)
            tube(g,path0,.0184,'Rope',9)
        tube(g,[path0[-1],origin+V((.173,.014,.013)),origin+V((.211,-.074,.039)),
            origin+V((.358,-.078,-.061)),origin+V((.526,-.079,-.035)),
            origin+V((.651,-.079,.024))],.018,'Rope',9,sweep=7)
        for i in (1,2,3):
            a=tau*(i-.61)/3
            f=RIGHT*cos(a)+NORTH*.725*sin(a)
            p=origin+f*.175-UP*.019
            for m in (-1,0,1):
                oval(g,p+f.cross(UP)*(.007*m),f.normalized(),UP,.032,.081,.004,'Webbing',19,.676)
    elif g.lod==1:
        for i in range(3):
            oval(g,V((-.346,.031+i*.043,-.421)),RIGHT,NORTH,.17,.13,.025,'Rope',18,.923)
    g.socket('Lid',(0,.473,0))

def capsule(g):
    # Submersible brass seal, pressure vessel and four hinged locking dogs.
    n=(48,24,12)[g.lod]
    p=V((0,0,0))
    profile=[(.019,.317),(.05,.383),(.094,.398),(.127,.381),(.183,.369),(.28,.373),
        (.535,.373),(.608,.387),(.662,.416),(.714,.421),(.735,.409),(.752,.411),
        (.779,.41),(.823,.358),(.856,.291),(.889,.181),(.895,.137)]
    mats=['Rubber','Steel','Weld','HullYard','HullYard','HullYard','HullYard','Brass','Graphite',
          'Rubber','Brass','Steel','HullYard','HullYard','HullYard','Weld']
    lathe(g,p,UP,profile,mats,n)
    for j in range(8):
        out=radial(j*tau/8)
        side=UP.cross(out)
        pos=out*.387
        g.beam(pos+UP*.138,pos+UP*.608,.041,.046,'Brass')
        if j%2==0:
            a=pos+UP*.731
            tube(g,[a-UP*.166,a-UP*.086+out*.048,a+UP*.06+out*.055,a+UP*.131-out*.083],.029,'Steel',8,sweep=2)
            if g.lod<2:
                for t in (-1,1):
                    q=a+UP*(.063*t)+out*.046
                    g.pipe(q-side*.049,q+side*.049,.026,'Graphite',8)
                    hexagon(g,q+side*.049,side,.017,'Tin')
    for t in (.111,.597):
        arc(g,p+UP*t,UP,.399,.025,'Steel',n=n,sides=7)
    a=V((0,.963,0))
    arc(g,a,UP,.169,.018,'Red',n=n,sides=7)
    g.pipe(a-UP*.082,a+UP*.031,.035,'Brass',12)
    for j in range(5):g.pipe(a,a+radial(j*tau/5)*.165,.013,'Weld',6)
    q=V((0,.421,-.378))
    g.pipe(q,q-NORTH*.036,.136,'Steel',n)
    g.pipe(q-NORTH*.036,q-NORTH*.055,.12,'Lamp',n)
    if g.lod<2:
        arc(g,q-NORTH*.06,NORTH,.138,.016,'Brass')
        for j in (-1,0,1):
            a=q+RIGHT*(j*.06)-NORTH*.069
            w=math.sqrt(.132**2-(.061*j)**2)
            g.pipe(a-UP*w,a+UP*w,.009,'Graphite',6)
    g.socket('Lid',(0,.791,0))
