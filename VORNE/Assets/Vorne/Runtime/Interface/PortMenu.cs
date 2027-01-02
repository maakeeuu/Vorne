#if !UNITY_SERVER
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Vorne.Domain;
using Vorne.Networking;
using static Vorne.Runtime.CanvasTools;

namespace Vorne.Runtime
{
    public sealed partial class VorneApp
    {
        string busyTitle;
        Text waitMessage,waitTip;
        Image progress;
        RectTransform directory;
        int worldPage;
        const int PerPage=6;
        void Open(View target)
        {
            if(screen==View.Servers&&target!=screen){lookup?.Dispose();lookup=null;}
            if(screen==View.EditWorld||screen==View.Host)DisposePreview();
            screen=target;
            FocusGame(target==View.Play);
            Clear(panel);Clear(backdrop);
            banner.text="";
            panel.name=target.ToString();
            if(target==View.Play){MakeHud();return;}
            if(target==View.Bag){OpenPack();return;}
            if(target==View.Home){Home();return;}
            if(target==View.Wait)
            {
                SolidCurtain(.76f);
                Logo(767,374,386);
                waitMessage=ui.Type(panel,busyTitle,260,556,1400,55,34,Paper,true,TextAnchor.MiddleCenter);
                Box(panel,690,636,540,4,Line);
                progress=Box(panel,690,636,2,4,Water);
                waitTip=ui.Type(panel,"",300,670,1320,44,21,Soft,false,TextAnchor.MiddleCenter);
                ui.Button(panel,"Отмена",841,781,238,55,LeaveToPort);
                return;
            }
            if(target==View.Death){DeathPanel();return;}
            bool narrow=target==View.Pause||target==View.ConfirmExit||target==View.Failure;
            SolidCurtain(narrow?.48f:.61f);
            if(!narrow)
            {
                Box(panel,216,81,1488,916,Panel);
                ui.Button(panel,"Назад",266,130,148,49,Back,false,20);
                Box(panel,266,208,1388,1,Line);
            }
            switch(target)
            {
                case View.Worlds:Worlds();break;
                case View.Host:HostForm();break;
                case View.EditWorld:WorldForm();break;
                case View.EditRules:RuleForm();break;
                case View.Servers:Servers();break;
                case View.Verify:Verify();break;
                case View.Options:Options();break;
                case View.Failure:
                    Box(panel,530,320,860,401,Panel);
                    ui.Type(panel,"Нет соединения",584,368,759,72,48,Paper,true);
                    ui.Type(panel,problem,584,460,744,111,25,Soft);
                    ui.Button(panel,"В меню",584,608,276,66,()=>Open(View.Home),true);
                    ui.Button(panel,"Серверы",876,608,267,66,()=>Open(View.Servers));
                    break;
                case View.ConfirmExit:
                    Box(panel,531,351,858,378,Panel);
                    ui.Type(panel,InGame?"Покинуть мир?":"Выйти из игры?",587,398,733,67,44,Paper,true);
                    ui.Type(panel,InGame?host!=null?"Мир сохранится. Остальные игроки будут отключены.":
                        "Ваш персонаж останется на сервере.":"Подтвердите выход на рабочий стол.",588,477,738,84,24,Soft);
                    ui.Button(panel,"Отмена",588,612,342,64,Back);
                    ui.Button(panel,InGame?"Выйти в меню":"Выйти",950,612,379,64,()=>
                    {if(InGame)LeaveToPort();else Exit(0);},true);
                    break;
                case View.Pause:PauseMenu();break;
            }
        }
        void SolidCurtain(float alpha)
        {
            var face=Box(backdrop,0,0,1,1,Hex("081215",alpha));Fill(face.rectTransform);
        }
        void Logo(float x,float y,float width)
        {
            var logo=Area(panel,"VORNE",x,y,width,width*100/472).gameObject.AddComponent<Wordmark>();
            logo.raycastTarget=false;logo.color=Paper;
        }
        void Title(string text)
        {
            ui.Type(panel,text,455,108,1199,83,48,Paper,true,TextAnchor.MiddleLeft,true);
        }
        void Back()
        {
            switch(screen)
            {
                case View.Home: Open(View.ConfirmExit);break;
                case View.Wait:LeaveToPort();break;
                case View.Play:Open(View.Pause);break;
                case View.Pause:case View.Bag:Open(View.Play);break;
                case View.Options:ApplyOptions();break;
                case View.EditWorld:case View.EditRules:Open(View.Host);break;
                case View.Verify:joinSecret="";candidate=null;Open(View.Servers);break;
                case View.ConfirmExit:Open(InGame?View.Pause:View.Home);break;
                case View.Death:break;
                default:hostSecret="";Open(View.Home);break;
            }
        }
        void Home()
        {
            SolidCurtain(.088f);
            Box(panel,-2900,-1200,2900,3480,Hex("071316",.88f));
            ui.Veil(panel,0,-1200,1120,3480,Hex("071316",.88f));
            Logo(144,157,532);
            bool resume=SessionPaths.IsSlot(prefs.LastWorld)&&File.Exists(paths.Config(prefs.LastWorld));
            int row=0;
            void Choice(string name,Action act)
            {
                float y=407+row*79;
                bool first=row++==0;
                var button=ui.ActionAt(panel,name,130,y,431,71,act,first?Paper:Color.clear,first?Tan:Hover);
                ui.Type(button.transform,name,23,-2,370,71,first?35:32,first?Ink:Paper,true,TextAnchor.MiddleLeft,true);
                if(first)
                {
                    Box(button.transform,361,34,39,3,Ink);
                    var upper=Box(button.transform,389,25,17,3,Ink);
                    upper.rectTransform.localRotation=Quaternion.Euler(0,0,-39);
                    var lower=Box(button.transform,387,44,17,3,Ink);
                    lower.rectTransform.localRotation=Quaternion.Euler(0,0,39);
                }
            }
            if(resume)Choice("Продолжить",()=>Guard(()=>Resume(prefs.LastWorld)));
            Choice("Создать мир",NewWorld);
            Choice("Мои миры",()=>{worldPage=0;Open(View.Worlds);});
            Choice("Серверы",()=>Open(View.Servers));
            Choice("Настройки",()=>{backTo=View.Home;Open(View.Options);});
            var exit=ui.ActionAt(panel,"Выход",130,897,247,60,()=>Open(View.ConfirmExit),Color.clear,Hover);
            ui.Type(exit.transform,"Выход",24,0,212,60,26,Soft,true);
            ui.Type(panel,"v"+Application.version,152,981,174,42,18,Tint(Soft,.76f));
        }

        void PauseMenu()
        {
            Box(panel,91,92,627,896,Panel);
            Logo(154,155,323);
            ui.Type(panel,client.Name,154,281,492,55,35,Paper,true);
            ui.Type(panel,client.Map.Spec.Size+" м     /     "+client.Map.Spec.Seed+"     /     "+client.Ping+" мс",154,341,486,37,22,Soft);
            ui.Button(panel,"Продолжить",154,430,492,65,()=>Open(View.Play),true);
            ui.Button(panel,"Настройки",154,509,492,65,()=>{backTo=View.Pause;Open(View.Options);});
            ui.Button(panel,"Выйти в меню",154,588,492,65,()=>Open(View.ConfirmExit));
            if(host!=null)
            {
                string addressText=host.Sim.Rules.Bind=="127.0.0.1"?"Только на этом компьютере":
                    "Порты UDP  "+host.Sim.Rules.Port+" и "+(host.Sim.Rules.Port+1);
                ui.Type(panel,addressText,154,704,490,49,21,Soft);
                ui.Type(panel,"Отпечаток хоста",154,788,277,42,20,Fog);
                string fingerprint=host.Fingerprint;
                ui.Type(panel,fingerprint.Substring(0,32)+"\n"+fingerprint.Substring(32),154,837,500,78,21,Soft);
                ui.Button(panel,"Скопировать",462,785,184,47,()=>
                {GUIUtility.systemCopyBuffer=fingerprint;Tell("Отпечаток скопирован");},false,18);
            }
            ui.Type(panel,"Управление",820,296,555,64,37,Paper,true);
            string[] shortcuts={"W A S D","Shift","Пробел","Ctrl","E","Tab","1–6","ЛКМ  /  ПКМ","R"};
            string[] actions={"Движение","Бег","Прыжок или всплытие","Присесть или нырнуть","Действие","Рюкзак","Быстрый доступ","Удар или выстрел  /  прицел","Перезарядка"};
            for(int i=0;i<actions.Length;i++)
            {
                ui.Type(panel,shortcuts[i],824,385+51*i,204,50,24,Tan,true);
                ui.Type(panel,actions[i],1034,385+51*i,590,50,24,Paper);
            }
        }

        void Worlds()
        {
            Title("Мои миры");
            var list=Directory.EnumerateDirectories(paths.Worlds)
                .Select(p=>new DirectoryInfo(p)).Where(d=>SessionPaths.IsSlot(d.Name)&&File.Exists(paths.Config(d.Name)))
                .OrderByDescending(d=>File.GetLastWriteTimeUtc(Path.Combine(d.FullName,"islands.sav"))).ToList();
            worldPage=Mathf.Clamp(worldPage,0,Math.Max(0,(list.Count-1)/PerPage));
            int first=worldPage*PerPage;
            if(list.Count==0)
            {
                ui.Type(panel,"Сохранённых миров пока нет",270,289,1220,68,35,Paper,true);
                ui.Type(panel,"Создайте первый архипелаг или зайдите на сервер друга.",270,365,1220,50,25,Soft);
            }
            for(int i=first;i<Math.Min(list.Count,first+PerPage);i++)
            {
                string slot=list[i].Name;
                Rules settings;
                float y=244+(i-first)*95;
                try{settings=paths.Read(slot);}
                catch(Exception e) when (e is IOException||e is ArgumentException||e is UnauthorizedAccessException)
                {
                    ui.Type(panel,slot+"     Ошибка чтения настроек",277,y,1310,80,25,Error);continue;
                }
                var entry=ui.ActionAt(panel,slot,267,y,1385,83,()=>Guard(()=>Resume(slot)),Muted,Hex("394E4C"));
                ui.Type(entry.transform,settings.Name,25,0,540,83,28,Paper,true);
                ui.Type(entry.transform,settings.World.Size+" м",609,0,180,83,23,Soft);
                ui.Type(entry.transform,settings.World.Seed.ToString(),818,0,235,83,23,Soft);
                ui.Type(entry.transform,settings.PasswordVerifier.Length>0?"С паролем":"Играть",1085,0,265,83,23,Tan,true,TextAnchor.MiddleRight);
            }
            if(first>0)ui.Button(panel,"Ранее",267,892,166,60,()=>{worldPage--;Open(View.Worlds);});
            if(first+PerPage<list.Count)ui.Button(panel,"Дальше",453,892,166,60,()=>{worldPage++;Open(View.Worlds);});
            ui.Button(panel,"Создать мир",1304,881,348,69,NewWorld,true);
        }
        void Resume(string slot)
        {
            Rules settings=paths.Read(slot);
            if(settings==null){Open(View.Worlds);Tell("Сохранение не найдено.",true);return;}
            if(string.IsNullOrEmpty(settings.PasswordVerifier)) StartLocal(slot,settings,"",false);
            else {worldRules=settings;saveKey=slot;existing=true;hostSecret="";Open(View.Host);}
        }
        void Servers()
        {
            Title("Серверы");
            ui.Field(panel,"Адрес IPv4",address,267,243,469,v=>address=v,15);
            ui.Field(panel,"Игровой порт",remotePort,754,243,190,v=>remotePort=v,5);
            ui.Button(panel,"Найти по адресу",977,275,324,54,()=>Guard(()=>LookFor(false)),true,22);
            ui.Button(panel,"Поиск в локальной сети",1316,275,338,54,()=>Guard(()=>LookFor(true)),false,21);
            directory=Area(panel,"Directory",267,387,1386,422);
            ui.Type(panel,"В сети видны открытые миры на выбранном порту. Для закрытого мира введите адрес хоста.",
                267,851,1386,46,22,Soft);
            ui.Type(panel,"Для входа через интернет хосту нужны доступные порты UDP, игровой и следующий за ним. Автоматического проброса нет.",
                267,898,1386,62,20,Fog);
            RefreshListings(false);
        }
        void RefreshListings(bool checking)
        {
            Clear(directory);
            if(lookup==null||lookup.Replies.Count==0)
            {
                var message=checking?"Ищем миры…":lookup==null?"Укажите адрес друга или запустите поиск в сети.":
                    "Миров не найдено. Проверьте адрес, оба порта и доступность хоста.";
                ui.Type(directory,message,0,20,1330,86,26,Soft);
                return;
            }
            for(int i=0;i<Math.Min(5,lookup.Replies.Count);i++)
            {
                var row=lookup.Replies[i];
                var b=ui.ActionAt(directory,row.Endpoint,0,83*i,1386,72,()=>
                {
                    candidate=row;address=row.Address;remotePort=row.Port.ToString();
                    joinSecret="";Open(View.Verify);
                },Muted,Hex("3B524F"));
                ui.Type(b.transform,row.Name,18,0,430,72,24,Paper,true);
                ui.Type(b.transform,row.Endpoint,474,0,318,72,21,Soft);
                ui.Type(b.transform,row.Online+" / "+row.Capacity,802,0,143,72,23,Soft);
                ui.Type(b.transform,row.Ping+" мс",971,0,129,72,23,Soft);
                ui.Type(b.transform,row.ProtocolId!=Protocol.Version?"Другая версия":row.Locked?"С паролем":"Войти",1110,0,249,72,22,Tan,true,TextAnchor.MiddleRight);
            }
        }
        string PinFile(Listing entry)=>Path.Combine(paths.Profiles,"peer-"+Digest.Of(entry.Endpoint)+".pin");
        void Remember(Listing entry)
        {
            string path=PinFile(entry);
            if(!File.Exists(path))File.WriteAllText(path,entry.Fingerprint,Protocol.Utf8);
        }
        void Verify()
        {
            Title("Подключение");
            var row=candidate;
            ui.Type(panel,row.Name,270,265,1275,66,39,Paper,true);
            ui.Type(panel,row.Endpoint+"    /    "+row.Size+" м    /    "+row.Online+" из "+row.Capacity,270,341,1138,52,24,Soft);
            string path=PinFile(row);
            string known=File.Exists(path)?File.ReadAllText(path,Protocol.Utf8).Trim():"";
            bool different=known.Length!=0&&known!=row.Fingerprint;
            ui.Type(panel,different?"Отпечаток хоста изменился. Вход заблокирован.":
                known.Length==0?"Первый вход. Сверьте отпечаток с владельцем сервера.":"Сохранённый отпечаток совпадает.",
                272,456,1280,52,26,different?Error:Paper,true);
            ui.Type(panel,row.Fingerprint.Substring(0,32)+"\n"+row.Fingerprint.Substring(32),272,533,1220,94,29,Soft);
            if(different||row.ProtocolId!=Protocol.Version)
            {
                ui.Type(panel,different?"Проверьте адрес и свяжитесь с владельцем мира.":"У сервера другая версия игры.",272,716,1284,60,25,Error);return;
            }
            if(row.Locked)ui.Field(panel,"Пароль",joinSecret,272,701,617,v=>joinSecret=v,64,true);
            ui.Button(panel,known.Length==0?"Подтвердить и войти":"Войти",1228,867,425,74,()=>Guard(()=>Dial(row,row.Fingerprint)),true);
        }

        void RefreshLoading()
        {
            float ratio=client==null?.08f:client.Active?.95f:.19f+client.Progress*.7f;
            progress.rectTransform.sizeDelta=new Vector2(540*ratio,4);
            waitMessage.text=busyTitle;
            waitTip.text=client==null?"":client.Status==JoinState.Map?"Получение карты":
                client.Status==JoinState.Checking?"Проверка доступа":client.Active?"Загрузка окружения":"Соединение с миром";
        }

        void UpdateInterface()
        {
            if(screen==View.Host||screen==View.EditWorld)PreviewTick();
        }
    }
}
#endif
