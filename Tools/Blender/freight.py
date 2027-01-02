"""FCL and tank cargo. Dimensions follow the blocking envelope of SiteKit."""
from loft import *

def ink(g,p,right,up,width,height,number,mat='Salt'):
    # Stencil numerals. Their breaks join the bridges of the reusable metal stencil.
    chars={
        '0':[[(-.13,0),(-.39,.06),(-.48,.21),(-.48,.79),(-.376,.96),(-.13,1)],[(.13,1),(.38,.96),(.48,.79),(.48,.21),(.371,.047),(.13,0)]],
        '1':[[(-.311,.796),(.061,.976),(.061,.036)], [(-.298,.036),(.372,.036)]],
        '2':[[(-.432,.744),(-.341,.934),(-.143,.981),(.218,.981),(.396,.902),(.463,.736),(.389,.612),(-.21,.268)],[(-.308,.213),(-.444,.111),(-.444,.04),(.461,.04)]],
        '3':[[(-.459,.956),(.436,.956),(-.018,.58)],[(-.094,.496),(.256,.496),(.433,.347),(.434,.142),(.22,.03),(-.24,.03),(-.449,.157)]],
        '4':[[(-.397,.376),(.171,.969),(.171,.435)],[(-.444,.295),(.451,.295)],[(.171,.223),(.171,.001)]],
        '5':[[(-.391,.52),(-.391,.963),(.414,.963)],[(-.401,.492),(.205,.492),(.429,.371),(.429,.144),(.28,.036),(-.217,.036),(-.445,.164)]],
        '6':[[(-.404,.438),(-.39,.706),(-.19,.924),(.11,.967),(.327,.911)],[(.047,.486),(.23,.486),(.423,.316),(.331,.106),(.149,.036),(-.263,.036),(-.393,.216),(-.39,.387),(-.117,.491)]],
        '7':[[(-.419,.96),(.445,.96),(.245,.73)],[(.155,.618),(-.247,.018)]],
        '8':[[(-.092,.968),(-.301,.926),(-.416,.811),(-.362,.657),(-.217,.531),(.371,.347),(.411,.208),(.309,.077),(.098,.021)],
              [(.094,.968),(.301,.926),(.411,.811),(.354,.659),(.217,.561)],[(-.217,.485),(-.384,.349),(-.413,.193),(-.282,.063),(-.09,.027)]],
        '9':[[(-.072,.963),(-.324,.902),(-.424,.71),(-.315,.574),(-.119,.512),(.272,.512)],[(.116,.974),(.403,.881),(.414,.378),(.281,.161),(.032,.039),(-.391,.05)]]}
    for i,c in enumerate(str(number)):
        centre=p+right*((i-(len(str(number))-1)/2)*width*1.364)
        def loc(pt):return centre+right*(width*pt[0])+up*(height*(pt[1]-.5))
        for line in chars[c]:
            for a,b in zip(line,line[1:]):
                u,v=loc(a),loc(b)
                perp=(v-u).cross(right.cross(up)).normalized()*height*.056
                delta=(v-u).normalized()*height*.017
                verts=(u-delta+perp,v+delta+perp,v+delta-perp,u-delta-perp)
                ids=[g.point(t) for t in verts]
                g.face(ids,mat)
                # Local X reads in the opposite direction in Unity's left-handed
                # view. Reflect only the lettering and keep its outward winding.
                for idx,vertex in zip(ids,reversed(verts)):
                    g.stencil[idx]=tuple(g.world(vertex-right*(2*(vertex-p).dot(right))))

def iso_frame(g,w,h,d,mat):
    for s in (-1,1):
        for t in (-1,1):
            x=s*(w*.5-.059);z=t*(d*.5-.067)
            g.beam((x,.023,z),(x,h-.023,z),.107,.11,mat)
            g.box((x,h*.5+t*(h*.5-.069),0),(.106,.092,d-.17),mat,.008)
            g.box((0,h*.5+t*(h*.5-.065),s*(d*.5-.06)),(w-.182,.107,.116),mat,.009)
            if g.lod==2:continue
            for y in (.075,h-.075):
                p=V((x,y,z))
                g.box(p,(.152,.152,.162),'WeldPlate',.016)
                for n in (NORTH*t,RIGHT*s):
                    q=p+n*.086
                    g.pipe(q-n*.012,q+n*.001,.034,'Shade',9)
                    if g.lod==0:arc(g,q,n,.036,.0048,'Steel',n=10,sides=4)

def coldbox(g,w,h,d,which):
    # Recessed corrugations are pressed from one sheet, with radiused folds.
    body=['HullGreen','HullBlue','HullRed','Weathered','HullCoat'][which%5]
    iso_frame(g,w,h,d,body)
    g.box((0,h*.5,0),(w-.227,h-.227,d-.316),body,.025)
    if g.lod==2:return
    for s in (-1,1):
        x=s*(w*.5-.106)
        ribs=int((d-.4)/.285)
        for j in range(ribs):
            gap=(d-.397)/ribs
            z=(j+.5-ribs*.5)*gap
            k=V((x,h*.5,z))
            points=[(0,-.491),(.007,-.324),(.046,-.213),(.046,.213),(.007,.327),(0,.492)]
            old=[]
            for yy,r in [(.114,.1),(.164,.89),(h-.162,1),(h-.113,.17)]:
                row=[g.point((x+xx*s*r,yy,z+zz*gap)) for xx,zz in points]
                if old:
                    for m in range(5):g.face([old[m],row[m],row[m+1],old[m+1]],body,False,flip=s<0)
                old=row
        # Numbered lock box and interrupted reflectors at the loading end.
        g.box((x+.061*s,h-.568,.5*d-.952),(.036,.533,1.159),'WheelTrim',.014)
        ink(g,V((x+.083*s,h-.572,.5*d-.955)),NORTH*(-s),UP,.178,.331,('284','403','072','128','804')[which%5],'Enamel')
        if not g.lod:
            for j in range(3):
                g.box((x+.061*s,.07,(-.376+j*.376)*d),(.01,.064,.379),'Weathered')
        normal=NORTH*s
        z=s*(d*.5-.119)
        for t in (-1,1):
            xx=t*(w*.246)
            g.box((xx,h*.5,z),(w*.48,h-.176,.099),'Rubber',.037)
            g.box((xx,h*.5,z+.053*s),(w*.458,h-.231,.07),body,.027)
            for k in range(5):
                p=V((xx,.477+k*.408,z+.082*s))
                g.box(p,(w*.41,.189,.078),body,.031)
            for k in (-1,1):
                q=V((xx+.333*k,0,z+.154*s))
                g.pipe(q+UP*.104,q+UP*(h-.094),.023,'Tin',7)
                for top in (.132,.636,h*.47,h-.38,h-.126):
                    a=q+UP*top
                    g.box(a-normal*.029,(.081,.109,.063),'Steel',.007)
                    if not g.lod:
                        g.pipe(a-UP*.052,a+UP*.047,.031,'Graphite',9)
                        for m in (-1,1):hexagon(g,a+RIGHT*(.043*m),normal,.011,'Tin',False)
                k0=q+UP*(.81+.083*k)
                tube(g,[k0,k0-RIGHT*(.032*k)+normal*.08,k0-RIGHT*(.254*k)+normal*.078],.017,'Steel',7,sweep=2)
                if g.lod:continue
                g.box(k0+normal*.055-RIGHT*(.188*k),(.059,.131,.094),'Weld',.007)
                for j in (0,1,2):
                    a=V((t*1.008,.367+.911*j,z+.153*s))
                    g.box(a,(.273,.092,.057),'Steel',.012)
                    g.pipe(a+RIGHT*(.104*t)-UP*.093,a+RIGHT*(.104*t)+UP*.093,.032,'Tin',9)
            # Blank number panels are never substituted with generated text.
            if t==1:
                g.box((xx,h-.426,z+.126*s),(.532,.301,.029),'Saddle',.011)
                ink(g,V((xx,h-.426,z+.145*s)),RIGHT*s,UP,.101,.161,str(720+which*13),'Enamel')
            else:
                q=V((xx,h-.793,z+.127*s))
                u=V((1,1,0)).normalized()
                v=V((-1,1,0)).normalized()
                g.face([g.point(q+(u*k+v*l)*.159) for k,l in ((-1,-1),(1,-1),(1,1),(-1,1))],'Ochre',flip=s<0)
                for t0 in range(3):
                    a=q+UP*(.081-.056*t0)+normal*.005
                    g.beam(a-RIGHT*(.035+t0*.032),a+RIGHT*(.035+t0*.032),.007,.023,'Graphite')
    for k in range(int(d/.429)):
        q=V((0,h-.097,-d*.5+.24+.421*k))
        g.box(q,(w-.237,.067,.185),body,.022)

def tank_container(g,w,h,d,seed):
    iso_frame(g,w,h,d,'RustGuard')
    n=(40,25,12)[g.lod]
    p=UP*(h*.5)
    radius=min(w,h)*.437
    e=d*.5
    profile=[(-e+.182,.142),(-e+.2,.391),(-e+.264,.643),(-e+.379,.872),(-e+.506,.979),
        (-e+.649,1),(e-.649,1),(e-.506,.979),(e-.379,.872),(e-.264,.643),
        (e-.2,.391),(e-.182,.142)]
    lathe(g,p,NORTH,[(z,r*radius) for z,r in profile],
        ['WheelTrim','Weathered','Cabin','Salt','WeldPlate','Cabin','WeldPlate','Salt','Cabin','Weathered','WheelTrim'],n)
    for i in range(6):
        z=(-.5+(i+.5)/6)*(d-.361)
        g.pipe(p+NORTH*(z-.044),p+NORTH*(z+.044),radius+.034,'Steel' if i%2 else 'WheelTrim',n)
    for s in (-1,1):
        # A safety grid closes the end frame even where the dished tank head curves away.
        q=p+NORTH*(e-.118)*s
        for sign in (-1,1):
            for t in (-1,1):
                a=q+RIGHT*sign*(w*.5-.089)+UP*t*(h*.5-.089)
                g.beam(a-RIGHT*sign*.716,a-UP*t*.746,.141,.129,'Plate')
            a=q+RIGHT*sign*.969
            g.beam(a-UP*1.194,a+UP*1.194,.131,.129,'Weathered')
        if g.lod==2:continue
        a=p+NORTH*(e-.174)*s
        lathe(g,a,NORTH*s,[(0,.33),(.117,.331),(.138,.279),(.171,.274)],
            ['Steel','Scupper','WheelTrim'],n)
        for k in range(10):
            v=V((cos(tau*k/10),sin(tau*k/10),0))
            hexagon(g,a+v*.302+NORTH*.126*s,NORTH*s,.026,'Tin',False)
        b=a+NORTH*.25*s
        arc(g,b,NORTH,.158,.019,'HullRed',n=22,sides=6)
        g.pipe(a,b,.032,'Brass',9)
        for i in range(5):
            out=V((cos(i*tau/5),sin(i*tau/5),0))
            g.pipe(b,b+out*.152,.011,'Weld',5)
        c=p+RIGHT*((radius+.049)*s)
        g.box(c,(.071,.754,2.486),'HullGreen',.013)
        ink(g,c+RIGHT*(.039*s),NORTH*(-s),UP,.359,.552,'087' if seed else '351','Enamel')
        line=[(s*.931,.144,-e+.058),(s*.931,.29,-e+.19),(s*.831,.391,-e+.297),
            (s*.821,.391,e-.291),(s*.942,.373,e-.061)]
        tube(g,line,.071,'Steel',9,sweep=2)
        if g.lod==0:
            for j in range(7):
                a=V((s*.919,.172+.321*j,s*(e-.011)))
                g.pipe(a,a-RIGHT*.452*s,.027,'Tin',7)
            g.pipe(a-UP*1.982-RIGHT*.452*s,a+UP*.312-RIGHT*.452*s,.029,'Steel',8)
        lathe(g,V((s*.227,h-.275,s*d*.29)),UP,[(0,.273),(.074,.332),(.125,.33),(.148,.251)],
              ['Weld','Steel','WheelTrim'],18)
    # Riveted crash plating closes the corner gaps behind the FCL end frames.
    for sign in (-1,1):
        x=sign*(w*.5-.159)
        q=p+NORTH*sign*(d*.5-.28)
        for sy in (-1,1):
            for sx in (-1,1):
                c=q+UP*(sy*1.161)+RIGHT*(sx*1.12)
                a=c-RIGHT*(sx*1.094)
                b=c-UP*(sy*1.162)
                verts=[c,a,b]
                if (a-c).cross(b-c).z<0:verts.reverse()
                g.bands([verts,[pt+NORTH*.045 for pt in verts]],'WeldPlate')
            g.box((x,h*.5+sy*1.106,0),(.127,.263,d-.319),'WheelTrim')
    for s in (-1,1):
        g.box((s*1.065,.269,0),(.113,.39,d-.109),'RustGuard')
        for z in range(-int(e)+1,int(e)):
            g.beam((s*1.095,.079,z-.391),(s*.991,.618,z+.147),.087,.092,'Weld')

def lashed(g,w,h,d):
    # A continuous irregular tarpaulin drawn tight over a stack of timber.
    iso_frame(g,w,h,d,'WeldPlate')
    g.box((0,.477,0),(w-.231,.813,d-.29),'Crate')
    for i in range(7):
        g.box((0,.184+.131*i,0),(w-.184,.094,d-.265),'Drift')
    length=d-.182
    lo=-length/2
    rings=[]
    num=(92,42,15)[g.lod]; cols=(44,24,12)[g.lod]
    def cloth(t,a,push=0):
        tie=math.cos(3*pi*t)
        pleat=math.exp(-21*tie*tie)
        high=spow(sin(a),.52)
        sag=(.057+.067*max(0.,-high))*(1-pleat)+.016*cos(t*2*pi)
        r=.994-.066*pleat-.015*abs(2*t-1)**8
        creases=.014*cos(t*61.41-6*high)+.012*sin(t*53-5*a)+.016*cos(8*a+46*t)
        waist=(w*.466+push)*r+creases
        return V((spow(cos(a),.44)*waist,1.534+high*(.967*r+push)-sag+creases,
                  lo+length*t+.024*math.cos(9*a+8*t)))
    for i in range(num+1):
        rings.append([cloth(i/num,tau*j/cols) for j in range(cols)])
    g.bands(rings,'Twill',smooth=True)
    for j in range(3):
        t=(j+.5)/3
        seq=[cloth(t,i*tau/cols,.037) for i in range(cols+1)]
        woven(g,seq,NORTH,.081,.017,'Faded',1,False)
        for s in (-1,1):
            q=V((s*1.089,.12,lo+length*t))
            g.beam(q,q+UP*1.257,.084,.093,'Webbing')
            if not g.lod:
                a=q+UP*.47
                g.box(a,(.127,.211,.125),'Steel',.013)
                oval(g,a+RIGHT*s*.051,UP,NORTH,.14,.061,.014,'Brass',16,.469)
        if g.lod==2:continue
        for s in (-1,1):
            end=lo+length*(s+1)*.5
            for u in (-1,1):
                g.beam((u*1.089,.176,end),(u*.839,2.313,end),.081,.051,'Webbing')
            g.beam((-1.064,.167,end),(1.032,2.084,end),.047,.046,'Rope')

def cargo(g,index,x,y,z,w,h,d):
    previous=g.pivot.copy()
    g.pivot+=V((x,y-h*.5,z))
    if index in (0,3):tank_container(g,w,h,d,index)
    elif index==2:lashed(g,w,h,d)
    else:coldbox(g,w,h,d,index)
    g.pivot=previous
