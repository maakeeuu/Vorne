"""28 • Open-heel fins. The toe points down -Y, the ankle projects onto the origin.
The right boot has its medial edge on Blender +X. L mirrors positions and rebuilds all normals.
"""
from Fabrication import *

def fin(g):
    lod=g.lod
    # y distance from the ankle, half width, edge elevation, thickness.
    blade=[(78,56,3,13),(133,68,2,13),(190,76,1,11),(235,81,1,9),
           (300,87,0,8),(380,96,-1,7),(460,102,-2,6),(531,106.5,-1,5.5),
           (558,106,0,5),(569,101.5,1.3,4)]
    def at(y):
        for a,b in zip(blade,blade[1:]):
            if y<=b[0]+1e-4:
                t=(y-a[0])/(b[0]-a[0])
                return tuple(a[k]*(1-t)+b[k]*t for k in (1,2,3))
        return blade[-1][1:]
    def point(y,k,height=0):
        w,z,d=at(y)
        camber=(1-k*k)*min(9,max(0,(y-155)*.091))
        scallop=max((y-476)/93,0)**1.4*32*(1-k*k)**2
        tip=max(0,(y-524)/45)*max(0,(abs(k)-.87)/.13)*6
        return Vector((w*k,-y+scallop+tip,z-camber+height))
    # A thin, concave blade with a scalloped tip, rounded shoulders and parallel channels.
    stations=[a[0] for a in blade]
    if lod:stations=[stations[k] for k in ([0,1,2,4,6,7,9] if lod==1 else [0,2,4,7,9])]
    knots=([-1,-.97,-.82,-.63,-.44,-.22,0,.22,.44,.63,.82,.97,1],
           [-1,-.74,-.45,0,.45,.74,1],[-1,-.48,0,.48,1])[lod]
    def shell(y):
        dep=at(y)[2]*.5
        return ([point(y,k*.951,dep) for k in knots]+[point(y,k*.951,-dep) for k in knots[::-1]])
    g.shell('bladeL' if g.mirror else 'bladeR',[shell(y) for y in stations],strip_caps=True,
            heights=[(y-78.)/(569.-78.) for y in stations])
    def rib(mat,left,span,profile):
        rings=[]
        for y,k,half,high in span:
            rings.append([point(y,left*(k+half*x),at(y)[2]*.5+h*high) for x,h in profile])
        g.shell(mat,rings)
    rail=[(68,.861,.079,10),(87,.925,.114,16),(143,.943,.11,21),(219,.94,.096,24),
          (312,.935,.081,22),(406,.932,.067,17),(510,.937,.054,12),(568,.942,.054,6)]
    spine=[(-1,-.44),(-1,.54),(-.74,.94),(-.48,1),(.48,1),(.81,.8),(1,.19),(.95,-.65),(.30,-.76),(-.59,-.76)]
    strake=[(-1,-.18),(-.85,.68),(-.58,1),(.58,1),(.85,.68),(1,-.18)]
    if lod:spine=[(-1,-.7),(-1,.82),(.67,1),(1,-.82)];strake=[(-1,-.25),(-.6,.96),(.6,.96),(1,-.25)]
    if lod==2:rail=[rail[k] for k in (0,2,4,6,7)]
    for side in (-1,1):
        rib('rubber',side,rail,spine)
        # Contrasting section along the loaded rail and a tapered ivory channel.
        if lod<2:
            bright=[(169,.942,.059,22),(221,.94,.049,25.9),(312,.935,.039,23.5),
                    (406,.932,.032,18.3),(506,.937,.027,13.3),(541,.941,.006,10.2)]
            rib('oxide',side,bright,[(-1,.8),(-1,1),(.8,1),(1,.8)])
        guide=[(177,.528,.038,7),(219,.60,.069,14),(315,.652,.061,14),
               (405,.668,.05,12),(490,.692,.033,8),(548,.719,.007,3)]
        rib('aged',side,guide if lod<2 else [guide[k] for k in (0,1,3,5)],strake)
        if lod<2:
            inner=[(221,.28,.05,4),(257,.34,.068,7),(343,.383,.063,8),
                   (454,.41,.042,6),(507,.45,.022,2)]
            rib('graphite',side,inner,strake)
        if lod==0:
            for y in (478,494,510):
                rib('oxide',side,[(y,.805,.045,1.1),(y+7,.805,.045,1.1)],strake)
    if lod<2:
        rib('graphite',1,[(192,0,.22,6),(228,0,.21,10),(292,0,.18,7),(362,0,.15,4),
                       (464,0,.012,1.9)],strake)
        if lod==0:
            rib('olive',1,[(229,0,.106,11),(275,0,.09,9),(349,0,.044,5.2),(382,0,.017,4.9)],strake)
    # Sole follows the foot and hides the root of the blade.
    # Truncate behind the heel, following an anatomical boot footprint.
    outline=[(-33,38),(0,43),(30,39),(43,17),(43,-38),(48,-88),
             (62,-134),(63,-165),(54,-196),(28,-214),(1,-220),(-39,-209),
             (-58,-184),(-59,-142),(-52,-105),(-44,-57),(-44,-6)]
    loop=[Vector(t) for t in outline]
    if lod==0:
        loop=[a.lerp(b,t) for a,b in zip(loop,loop[1:]+loop[:1]) for t in (.20,.8)]
    profile=[(-11,.91),(-8,.997),(3,1.012),(10.3,.956)] if lod==0 else [(-10,.965),(10.1,1)]
    g.shell('rubber',[[Vector((x*s,(y+80)*s-80,h)) for x,y in loop] for h,s in profile])
    if lod<2:
        for i in range(-1,5):
            g.box('graphite',(0,-i*29-19,-10.9),(62+2*i,13,4),4,1,sub=1)
    # Foot pocket is hollow with a rolled opening. Wide, higher instep near the ankle.
    shoe=[(6,-215,24,21,6),(5,-205,47,33,5),(4,-180,57,43,4),(2,-146,59,50,3),
          (-1,-108,53,62,3),(-1,-82,49,71,3),(0,-58,45,78,3),(0,-48,44,79,3)]
    def aperture(cx,y,w,top,bottom):
        # The top of the opening slopes toward the toe. The heel wings remain high enough for pivots.
        n=g.choose(20,12,8)
        row=[]
        for i in range(n+1):
            t=pi*i/n
            k=cos(t)
            q=max(0,sin(t))**.81
            travel=max((y+154)/106,0)**1.5
            z=bottom+(top-bottom)*(.13+.87*q)
            row.append(Vector((cx+w*k, y+travel*(62*(1-q)**1.9+5*k),z)))
        return row+[Vector((cx-w*.9,y+travel*66,bottom)),
                    Vector((cx+w*.9,y+travel*74,bottom))]
    cut=shoe if lod==0 else [shoe[k] for k in ([0,1,3,4,6,7] if lod==1 else [0,2,4,7])]
    outer=[aperture(*p) for p in cut]
    inner=[aperture(a,b+2,c-5,d-5,e+4) for a,b,c,d,e in cut[:0:-1]]
    g.shell('graphite',outer+inner)
    # Moulded lip follows the opening, ending at the two wing mounts.
    lip=aperture(0,-47,43.6,79.8,4.2)
    if lod<2:
        g.tube('olive',lip[:-2],4.6,n=g.choose(10,6,4),steps=1)
    # Non-slip vamp brace and thin contrasting keeper.
    for a,b,c,d,e in [shoe[3],shoe[4]]:
        curve=aperture(a,b,c,d,e)
        if lod==2 and b==-146:continue
        g.band('rubber',curve[:-2],g.choose(17,17,14),7.5,initial=Y,steps=1)
    if lod==0:
        a,b,c,d,e=shoe[4]
        curve=aperture(a,b,c+3,d+3,e)
        g.band('oxide',curve[:-2],7,4.4,initial=Y,steps=1)
    for side in (-1,1):
        g.box('rubber',(side*43,-29,18),(43,73,14),10,2.1,RIGHT)
        g.disc('olive',(side*52,-11,25),17.4,16,RIGHT,3,g.choose(24,12,7))
        g.disc('oxide',(side*61,-11,25),11,7,RIGHT,2,g.choose(20,12,6))
        if lod<2:
            g.disc('steel',(side*65,-11,25),5,4,RIGHT,1,10)
            g.box('graphite',(side*49,15,28),(27,20,11),4,1,RIGHT)
            if lod==0:
                for j in (9,15,21):
                    g.box('gunmetal',(side*54,j,28),(21,3.8,3),1,.6,RIGHT,sub=1)
    heel=[(50,-10,24),(49,19,30),(45,42,37),(34,58,40),(16,69,41),
          (0,71,41),(-16,69,41),(-34,58,40),(-45,42,37),(-49,19,30),(-50,-10,24)]
    g.band('rubber',heel,21,6.8,initial=Z,steps=g.choose(3,2,1))
    if lod<2:
        g.band('olive',heel[3:-3],27,9,initial=Z,steps=g.choose(3,2,1))
        g.band('oxide',[(-14,70,50),(-13,75,65),(0,76,70),(13,75,65),(14,70,50)],8,5,initial=Z,steps=g.choose(4,2,1))
