"""Original port kit. Run on a clean Blender background instance."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from district import *
from equipment_cases import *

if __name__=='__main__':
    reset()
    b=Batch('Harbor')
    b.add('POI_Freighter',freighter,80,(.5,.16,.017))
    b.add('POI_Skiff',skiff,16,(.29,.072,.012))
    b.add('POI_Observatory',observatory,37,(.54,.17,.025))
    for site in ('Exchange','PumpStation','Depot','Clinic','Workshop','Jetty','Beacon','Buoy','DiveBell','Archive'):
        b.add('POI_'+site,lambda g:minor(g,site),27,(.32,.097,.012))
    for key in ('Supplies','Technology','Marine','DeepCache','Trader','Signal','Medical','Tools'):
        b.add('BOX_'+key,lambda g:cache(g,key),3,(.109,.037,.006))
    b.finish()
