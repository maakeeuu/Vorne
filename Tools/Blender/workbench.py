"""Fine scale coatings for close-up tools. Derive colour, roughness and normal together."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from drydock import *

def materials():
    f=Field(1024,8913)
    x,y=f.x,f.y
    pitted=f.spectrum(4,58,43,.62)
    wear=f.spectrum(6,5,4,.65)
    fine=f.spot(1024)
    tooling=f.spot(29,854)
    score=f.cuts(846,1)
    erosion=curve(.55,2.1,wear+.216*pitted)
    salt=curve(1.42,3.8,wear-.28*pitted)
    cuts=curve(.32,.731,score+.074*pitted)
    # Sulphated recesses in a cold blued film, high points burnished by contact.
    base=mix(rgb('414342'),rgb('85827a'),(.612*erosion+.534*cuts)[:,:,None])
    color=mix(base,rgb('895936'),salt[:,:,None])
    color*=1+(.026*fine+.029*tooling+.044*pitted+.058*wear)[:,:,None]
    h=.014*pitted+.009*tooling-.091*score-.022*wear+.005*fine
    publish('BlackOxide',color,h,1-.191*cuts-.118*salt,.704+.22*erosion-.457*salt,
        .549+.057*wear-.085*salt+.21*erosion+.066*tooling,2.29)
    grain=f.spot(42,731)
    q=.066*grain+.044*pitted+.061*wear+.189*cuts
    base=rgb('aeb3b1')*(1+q[:,:,None])
    publish('Machined',base,.018*grain-.069*score+.009*pitted,1-.162*cuts,.888-.16*salt,
        .661-.037*pitted-.169*cuts+.04*grain,1.3)
    # A shallow rhombic grip. Grooves wear down before the backing rubber.
    plus=np.abs(np.sin((x*21+y*23)*pi))
    minus=np.abs(np.sin((x*21-y*23)*pi))
    emboss=np.minimum(plus,minus)*(.963-.33*erosion)
    base=rgb('41433e')*(.65+.46*emboss+.061*pitted+.059*wear+.029*fine)[:,:,None]
    publish('Diamond',base,.925*emboss+.018*fine-.11*cuts,
        .51+.48*emboss,0,.146+.179*emboss+.078*erosion+.034*fine,3.39)
    # Long grain follows tool axes in mesh UVs. An elliptic warp breaks up regular rings.
    ribbons=f.spectrum(6,11,2,.491)
    knot=np.cos(tau*y)*np.sin(tau*x*3)
    grain=2*pi*(x*25+1.26*ribbons+.436*knot)
    rings=np.sin(grain)*.56+.216*np.sin(grain*2.0)+.213*np.sin(grain*3.0)
    pores=curve(.74,2.06,f.spot(430,25)+.38*pitted)
    wash=.19*rings+.111*wear+.105*ribbons+.064*f.spot(705,83)-.186*pores
    base=rgb('90633e')*(1+wash[:,:,None])
    publish('Ash',base,.038*rings-.081*pores+.012*fine-.068*score,
        .978-.17*pores,0,.341+.039*rings+.057*wear-.104*pores,1.49)

if __name__=='__main__':
    reset()
    materials()
