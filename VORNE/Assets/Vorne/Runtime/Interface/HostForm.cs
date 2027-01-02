#if !UNITY_SERVER
using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Vorne.Domain;
using static Vorne.Runtime.CanvasTools;

namespace Vorne.Runtime
{
    public sealed partial class VorneApp
    {
        Rules worldRules;
        bool existing;
        string worldSeed,hostSecret="",saveKey;
        CancellationTokenSource chartStop;
        Task<MapPreview> generating;
        MapPreview chart;
        Texture2D chartTexture;
        RawImage preview;
        Text mapSummary,mapWait;
        Button enterHost;
        float restartPreview;
        int worldPrivacy;

        void NewWorld()
        {
            int number=1;
            while(Directory.Exists(paths.Folder("Берег-"+number)))number++;
            worldRules=new Rules{Name="Берег "+number};
            if(number>1)worldRules.World=WorldSpec.Default(BitConverter.ToInt32(Guid.NewGuid().ToByteArray(),0));
            existing=false;worldPrivacy=0;hostSecret="";
            saveKey="Берег-"+number;
            worldSeed=worldRules.World.Seed.ToString();
            Open(View.Host);
        }
        void HostForm()
        {
            Title(existing?worldRules.Name:"Создать мир");
            if(existing)
            {
                ui.Type(panel,"Для входа нужен пароль",268,297,1000,77,34,Paper,true);
                ui.Field(panel,"Пароль мира",hostSecret,269,437,670,v=>hostSecret=v,64,true);
                ui.Button(panel,"Войти",270,610,324,62,()=>Guard(()=>StartLocal(saveKey,worldRules,hostSecret,false)),true);
                return;
            }
            ui.Field(panel,"Название мира",worldRules.Name,267,238,652,v=>worldRules.Name=v,36);
            ui.Field(panel,"Ключ карты",worldSeed,267,349,457,v=>{worldSeed=v;QueuePreview();},11);
            ui.Button(panel,"Другой ключ",740,382,179,52,()=>
            {
                worldSeed=BitConverter.ToInt32(Guid.NewGuid().ToByteArray(),0).ToString();
                Open(View.Host);
            },false,20);
            string privacy=new[]{"На этом ПК","По адресу","В списке сети"}[worldPrivacy];
            ui.Type(panel,"Доступ",267,462,200,30,20,Soft);
            ui.Button(panel,privacy,267,495,316,52,()=>
            {
                worldPrivacy=(worldPrivacy+1)%3;
                worldRules.Bind=worldPrivacy==0?"127.0.0.1":"0.0.0.0";
                worldRules.Listed=worldPrivacy==2;
                Open(View.Host);
            },false,21);
            ui.Field(panel,"Пароль по желанию",hostSecret,601,462,318,v=>hostSecret=v,64,true);
            ui.Type(panel,new[]{"Подключиться можно только на этом компьютере.",
                "Понадобится адрес хоста. Мир скрыт из поиска.",
                "Мир виден в локальной сети. Для интернета проверьте NAT."}[worldPrivacy],267,560,651,66,21,Soft);
            ui.Button(panel,"Рельеф и острова",267,653,315,60,()=>Open(View.EditWorld),false,21);
            ui.Button(panel,"Правила сервера",600,653,319,60,()=>Open(View.EditRules),false,21);
            ui.Type(panel,"Хост доступен, пока вы в игре. Мир сохранится при выходе.",269,760,645,68,22,Fog);
            enterHost=ui.Button(panel,"Создать и войти",267,865,652,77,()=>
            {
                if(chart==null||!chart.Spec.Equals(worldRules.World))return;
                Guard(()=>StartLocal(saveKey,worldRules,hostSecret,true));
            },true,25);
            PreviewPane();
        }
        void StepRow(float x,float y,float width,string label,Func<string> value,Action<int> change)
        {
            ui.Type(panel,label,x,y,width-285,56,22,Soft);
            var number=ui.Type(panel,value(),x+width-222,y,159,56,23,Paper,true,TextAnchor.MiddleCenter);
            void StepBy(int n){change(n);number.text=value();}
            ui.Button(panel,"−",x+width-279,y+1,55,53,()=>StepBy(-1),false,26);
            ui.Button(panel,"+",x+width-58,y+1,55,53,()=>StepBy(1),false,25);
            Box(panel,x,y+60,width,1,Line);
        }
        void WorldForm()
        {
            Title("Рельеф и острова");
            int row=0;
            void Edit(string key,Func<int> get,Action<int> set,int amount,int lo,int hi,string unit="")
            {
                StepRow(267,225+row++*62,657,key,()=>get()+unit,d=>
                {
                    set(Mathf.Clamp(get()+amount*d,lo,hi));
                    QueuePreview();
                });
            }
            Edit("Размер карты",()=>worldRules.World.Size,v=>
            {
                var old=worldRules.World;
                var next=WorldSpec.Default(old.Seed,v);
                next.WaterPercent=old.WaterPercent;next.Channel=old.Channel;
                next.Depth=old.Depth;next.Vegetation=old.Vegetation;
                worldRules.World=next;Open(View.EditWorld);
            },100,1000,3000," м");
            Edit("Острова",()=>worldRules.World.IslandCount,v=>worldRules.World.IslandCount=v,1,4,25);
            Edit("Минимальный диаметр",()=>worldRules.World.MinDiameter,v=>worldRules.World.MinDiameter=v,20,40,1200," м");
            Edit("Максимальный диаметр",()=>worldRules.World.MaxDiameter,v=>worldRules.World.MaxDiameter=v,20,40,Math.Min(1200,worldRules.World.Size-32)," м");
            Edit("Площадь воды",()=>worldRules.World.WaterPercent,v=>worldRules.World.WaterPercent=v,1,65,82," %");
            Edit("Глубина",()=>worldRules.World.Depth,v=>worldRules.World.Depth=v,2,20,60," м");
            Edit("Ширина проливов",()=>worldRules.World.Channel,v=>worldRules.World.Channel=v,1,25,60," м");
            Edit("Растительность",()=>worldRules.World.Vegetation,v=>worldRules.World.Vegetation=v,5,25,180," %");
            Edit("Районы",()=>worldRules.World.Districts,v=>worldRules.World.Districts=v,1,1,3);
            Edit("Малые объекты",()=>worldRules.World.MinorSites,v=>worldRules.World.MinorSites=v,1,2,10);
            ui.Button(panel,"Сбросить",267,886,247,60,()=>
            {
                worldRules.World=WorldSpec.Default(worldRules.World.Seed);Open(View.EditWorld);
            });
            enterHost=ui.Button(panel,"Применить",534,886,390,60,()=>Open(View.Host),true);
            PreviewPane();
        }

        string portInput;
        void RuleForm()
        {
            Title("Правила сервера");
            int row=0;
            void Limit(string key,Func<int> get,Action<int> set,int step,int min,int max)
            {
                StepRow(267,252+72*row++,655,key,()=>get().ToString(),d=>set(Mathf.Clamp(get()+d*step,min,max)));
            }
            Limit("Мест на сервере",()=>worldRules.MaxPlayers,v=>
            {
                worldRules.MaxPlayers=v;worldRules.TeamLimit=Math.Min(v,worldRules.TeamLimit);Open(View.EditRules);
            },1,1,Protocol.MaxPlayers);
            Limit("В команде",()=>worldRules.TeamLimit,v=>worldRules.TeamLimit=v,1,1,worldRules.MaxPlayers);
            Limit("Автосохранение, с",()=>worldRules.SaveInterval,v=>worldRules.SaveInterval=v,5,5,300);
            void Rate(string key,Func<float> get,Action<float> set)
            {
                StepRow(267,252+72*row++,655,key,()=>get().ToString("0.##")+" ×",
                    d=>set(Mathf.Clamp(get()+d*.25f,.25f,5)));
            }
            Rate("Сбор ресурсов",()=>worldRules.Gather,v=>worldRules.Gather=v);
            Rate("Количество добычи",()=>worldRules.Loot,v=>worldRules.Loot=v);
            Rate("Скорость изготовления",()=>worldRules.CraftSpeed,v=>worldRules.CraftSpeed=v);
            Rate("Расход на содержание",()=>worldRules.Upkeep,v=>worldRules.Upkeep=v);
            portInput=worldRules.Port.ToString();
            ui.Field(panel,"Игровой порт UDP",portInput,1047,249,563,v=>portInput=v,5);
            ui.Type(panel,"Для поиска сервера используется следующий порт. Оба порта должны быть свободны.",
                1047,365,572,130,23,Soft);
            ui.Type(panel,"В открытом мире рейды возможны, пока сервер работает. Выход хоста сохранит мир и отключит участников.",
                1047,547,569,185,23,Fog);
            ui.Button(panel,"Применить",1275,869,378,74,()=>
            {
                if(!int.TryParse(portInput,out int v)||v<1024||v>65534){Tell("Задайте порт от 1024 до 65534.",true);return;}
                worldRules.Port=v;Open(View.Host);
            },true);
        }

        void PreviewPane()
        {
            Box(panel,1026,245,586,508,Shade);
            preview=Picture(panel,Texture2D.blackTexture,1065,245,508,508,Color.white);
            mapWait=ui.Type(panel,"Проверка карты…",1062,315,512,370,23,Paper,false,TextAnchor.MiddleCenter);
            mapSummary=ui.Type(panel,"",1026,761,609,77,21,Soft,false,TextAnchor.MiddleCenter);
            string[] labels={"Порт","Торговля","Глубина"};
            Color[] key={Paper,Tan,Water};
            for(int i=0;i<3;i++)
            {
                var dot=Box(panel,1065+186*i,881,11,11,key[i]);
                dot.rectTransform.localRotation=Quaternion.Euler(0,0,45);
                ui.Type(panel,labels[i],1095+186*i,857,160,52,21,Soft);
            }
            QueuePreview();
        }
        void QueuePreview()
        {
            CancelBake();
            if(enterHost)enterHost.interactable=false;
            chart=null;
            restartPreview=Seconds+.24f;
            if(mapWait)mapWait.text="Проверка карты…";
            if(preview)preview.color=Tint(Color.white,.21f);
            if(mapSummary)mapSummary.text="";
        }
        void CancelBake()
        {
            if(chartStop==null)return;
            var old=chartStop;chartStop=null;
            old.Cancel();
            generating.ContinueWith(done=>
            {
                if(done.IsFaulted)_=done.Exception;
                old.Dispose();
            },TaskScheduler.Default);
            generating=null;
        }
        void DisposePreview()
        {
            CancelBake();chart=null;restartPreview=0;
            if(chartTexture)Destroy(chartTexture);
            chartTexture=null;preview=null;mapWait=null;mapSummary=null;enterHost=null;
        }
        void PreviewTick()
        {
            if(existing||!preview)return;
            if(restartPreview>0&&Seconds>=restartPreview)
            {
                restartPreview=0;
                if(!int.TryParse(worldSeed,NumberStyles.Integer,CultureInfo.InvariantCulture,out worldRules.World.Seed))
                {mapWait.text="Ключ карты должен быть целым числом.";return;}
                chartStop=new CancellationTokenSource(TimeSpan.FromSeconds(15));
                generating=MapPreview.Bake(worldRules.World,chartStop.Token);
            }
            if(generating==null||!generating.IsCompleted)return;
            var task=generating;generating=null;
            chartStop.Dispose();chartStop=null;
            if(task.IsCanceled){mapWait.text="Карта рассчитывается слишком долго. Смените параметры.";return;}
            if(task.IsFaulted)
            {
                var e=task.Exception.GetBaseException();
                mapWait.text=e is ArgumentException?e.Message:"Ошибка создания карты. Попробуйте другой ключ.";
                return;
            }
            chart=task.Result;
            if(chartTexture)Destroy(chartTexture);
            chartTexture=new Texture2D(MapPreview.Pixels,MapPreview.Pixels,TextureFormat.RGBA32,false)
                {name="Archipelago",wrapMode=TextureWrapMode.Clamp};
            chartTexture.SetPixels32(chart.Data);chartTexture.Apply(false,true);
            preview.texture=chartTexture;preview.color=Color.white;
            mapWait.text="";
            mapSummary.text=$"{chart.Spec.Size} м   /   {chart.Spec.IslandCount} остр.   /   {chart.Sites} объектов\nВода {chart.Water:P0}     Глубина до {chart.Spec.Depth} м";
            enterHost.interactable=true;
        }
    }
}
#endif
