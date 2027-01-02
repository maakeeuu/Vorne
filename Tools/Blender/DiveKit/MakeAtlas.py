from pathlib import Path
import sys
import bpy
src=Path(__file__).parent
sys.path.insert(0,str(src))
import Surfaces
target=Path(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else src/'Textures'
Surfaces.atlas(target)
print('RESULT', [(p.name,p.stat().st_size) for p in target.glob('*.png')])
