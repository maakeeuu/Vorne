#if !UNITY_SERVER
using System;
using UnityEngine;
using UnityEngine.UI;
using Vorne.Domain;
using static Vorne.Runtime.CanvasTools;

namespace Vorne.Runtime
{
    public sealed partial class VorneApp
    {
        sealed class Vital
        {
            readonly Image meter;
            readonly Text reading;
            int last=-1;
            public Vital(CanvasTools ui,Transform parent,string label,float x,float y,Color color)
            {
                var place=Area(parent,label,x,y,225,34);
                Box(place,0,0,225,34,Tint(Ink,.76f));
                ui.Type(place,label,10,-1,155,32,18,Paper,true);
                reading=ui.Type(place,"",138,-1,75,31,20,Paper,true,TextAnchor.MiddleRight,true);
                meter=Box(place,0,31,225,3,color);
            }
            public void Set(float value)
            {
                int n=Mathf.Clamp(Mathf.CeilToInt(value),0,100);
                if(last==n)return;
                last=n;
                reading.text=n.ToString();reading.color=n<21?Error:Paper;
                meter.rectTransform.sizeDelta=new Vector2(2.25f*n,3);
            }
        }
        sealed class Pocket
        {
            readonly Image field,mark,wear;
            readonly Text label,total;
            readonly RawImage icon;
            readonly float w;
            public Pocket(CanvasTools ui,Transform root,float x,float y,float width,float height,
                int index,Action act=null,string glyph=null)
            {
                w=width;
                if(act==null)field=Box(root,x,y,width,height,Shade);
                else field=(Image)ui.ActionAt(root,"Slot "+index,x,y,width,height,act,Muted,Hex("4F6260")).targetGraphic;
                Transform face=field.transform;
                mark=Box(face,0,0,w,4,Color.clear);
                wear=Box(face,10,height-9,w-20,3,Water);
                if(index<Bag.Hot||glyph!=null)
                    ui.Type(face,glyph??(index+1).ToString(),9,5,w-12,24,17,Fog,true);
                icon=Picture(face,Texture2D.whiteTexture,w*.06f,height*.09f,w*.88f,height*.79f,Color.white);
                icon.enabled=false;
                label=ui.Type(face,"",6,19,w-12,height-36,19,Paper,true,TextAnchor.MiddleCenter);
                label.resizeTextForBestFit=true;label.resizeTextMinSize=14;label.resizeTextMaxSize=19;
                total=ui.Type(face,"",6,height-38,w-16,28,18,Soft,true,TextAnchor.MiddleRight,true);
            }
            public void Set(Slot s,bool active,bool picked,Texture image=null)
            {
                mark.color=picked?Water:active?Tan:Color.clear;
                wear.gameObject.SetActive(s.Max>0);
                if(s.Max>0)
                {
                    wear.rectTransform.sizeDelta=new Vector2((w-20)*s.Condition/s.Max,3);
                    wear.color=s.Condition<s.Max*.23f?Error:Soft;
                }
                icon.enabled=image!=null;
                if(image)icon.texture=image;
                label.text=s.Empty||image?"":Catalog.Get(s.Kind).Name;
                label.color=s.Usable?Paper:Error;
                total.text=s.Count>1?"×"+s.Count:Catalog.Weapon(s.Kind)?s.Loaded.ToString():"";
            }
        }
        Vital health,food,drink,breath;
        RectTransform diveLine,interaction,cross;
        Text prompt,depthLabel,conditionText,networkStats;
        Pocket[] quick,content;
        int hudRevision,hudSelection;
        float nextHud,statTime;
        int statFrames;
        readonly string[] equipment={"Тело","Голова","Ноги","Баллон","Фонарь"};
        void MakeHud()
        {
            cross=Area(panel,"Centre",957,537,6,6);
            Box(cross,-1,-1,8,8,Hex("0C1616",.56f));
            Box(cross,1,1,4,4,Paper);
            health=new Vital(ui,panel,"Здоровье",56,888,Hex("C77D65"));
            food=new Vital(ui,panel,"Сытость",56,931,Tan);
            drink=new Vital(ui,panel,"Вода",56,974,Water);
            conditionText=ui.Type(panel,"",56,755,462,123,21,Error,true,TextAnchor.LowerLeft);
            conditionText.gameObject.AddComponent<Shadow>();
            diveLine=Area(panel,"Water",1637,866,225,151);
            depthLabel=ui.Type(diveLine,"",0,10,224,70,37,Paper,true,TextAnchor.MiddleRight,true);
            depthLabel.gameObject.AddComponent<Shadow>();
            breath=new Vital(ui,diveLine,"Воздух",0,108,Water);
            quick=new Pocket[Bag.Hot];
            for(int i=0;i<quick.Length;i++)
                quick[i]=new Pocket(ui,panel,606+119*i,914,113,102,i);
            interaction=Area(panel,"Interaction",754,613,412,60);
            Box(interaction,0,0,412,60,Shade);
            Box(interaction,10,10,40,40,Paper);
            ui.Type(interaction,"E",10,8,40,40,23,Ink,true,TextAnchor.MiddleCenter);
            prompt=ui.Type(interaction,"",67,0,339,60,21,Paper,true);
            networkStats=ui.Type(panel,"",1420,37,437,41,20,Paper,true,TextAnchor.MiddleRight);
            networkStats.gameObject.AddComponent<Shadow>();
            interaction.gameObject.SetActive(false);
            diveLine.gameObject.SetActive(false);
            hudRevision=-1;nextHud=0;lastRender=statTime=Seconds;statFrames=0;
            AddHud();
        }
        void PaintHud()
        {
            var me=client.Me;
            if(hudRevision!=me.Pack.Revision||hudSelection!=me.Selected)
            {
                hudSelection=me.Selected;hudRevision=me.Pack.Revision;
                for(int i=0;i<Bag.Hot;i++)quick[i].Set(me.Pack.Slots[i],i==me.Selected,false,ItemImage(me.Pack.Slots[i].Kind));
            }
            statFrames++;
            if(prefs.Stats&&Seconds>statTime+.6f)
            {
                networkStats.text=$"{Mathf.RoundToInt(statFrames/(Seconds-statTime))} FPS     {client.Ping} мс";
                statFrames=0;statTime=Seconds;
            }
            if(Seconds<nextHud)return;
            nextHud=Seconds+.09f;
            health.Set(me.Health);food.Set(me.Food);drink.Set(me.Drink);
            bool water=client.Prediction.Is(Posture.Under)||me.Air<99f;
            if(water!=diveLine.gameObject.activeSelf)diveLine.gameObject.SetActive(water);
            if(water)
            {
                depthLabel.text=Mathf.Max(0,-client.Prediction.Eye.Y).ToString("0.0")+" м";
                breath.Set(me.Air);
            }
            bool show=usePrompt.Length>0;
            if(show!=interaction.gameObject.activeSelf)interaction.gameObject.SetActive(show);
            if(show)prompt.text=usePrompt;
            conditionText.text=me.Bleeding>0?"Кровотечение":me.Poison>0?"Отравление":me.Warmth<35?"Переохлаждение":
                me.Food<18?"Голод":me.Drink<17?"Жажда":me.Hand.Max>0&&!me.Hand.Usable?"Требуется ремонт":"";
            PaintExtra();
        }
        Texture ItemImage(Item item)
        {
            Texture result=null;ResolveImage(item,ref result);return result;
        }
        RectTransform details,packActions;
        void OpenPack()
        {
            SolidCurtain(.6f);
            Box(panel,112,102,1696,876,Panel);
            ui.Type(panel,"Рюкзак",162,139,446,76,45,Paper,true,TextAnchor.MiddleLeft,true);
            ui.Type(panel,client.Me.Name,604,145,382,60,24,Soft,false,TextAnchor.MiddleRight);
            ui.Button(panel,"Закрыть",1559,148,196,55,()=>Open(View.Play),false,21);
            content=new Pocket[Bag.PlayerSize];
            for(int i=0;i<Bag.Pack;i++)
            {
                int j=i;
                content[i]=new Pocket(ui,panel,162+i%6*142,257+i/6*132,134,124,i,()=>PickPocket(j));
            }
            for(int i=0;i<Bag.Gear;i++)
            {
                int j=i+Bag.Pack;
                content[j]=new Pocket(ui,panel,163+i*170,811,160,119,j,()=>PickPocket(j),equipment[i]);
            }
            details=Area(panel,"Selection",1060,248,690,354);
            packActions=Area(panel,"Actions",1060,605,690,329);
            packHand=-1;
            PaintPack();
        }
        void PickPocket(int i)
        {
            var pack=client.Me.Pack;
            if(i==packHand){packHand=-1;PaintPack();return;}
            if(packHand>=0)
            {
                var s=pack.Slots[packHand];
                if(!s.Empty)
                    Send(Verb.Transfer,slot:packHand,other:i,amount:s.Count);
                packHand=-1;
            }
            else if(!pack.Slots[i].Empty)packHand=i;
            PaintPack();
        }
        void PaintPack()
        {
            var me=client.Me;
            packRevision=me.Pack.Revision;
            if(packHand>=0&&me.Pack.Slots[packHand].Empty)packHand=-1;
            for(int i=0;i<content.Length;i++)
                content[i].Set(me.Pack.Slots[i],i==me.Selected,i==packHand,ItemImage(me.Pack.Slots[i].Kind));
            Clear(details);Clear(packActions);
            if(packHand<0)
            {
                ui.Type(details,"Снаряжение",0,0,669,58,33,Paper,true);
                ui.Type(details,"Выберите предмет, затем место для него. Первые шесть ячеек доступны в игре по клавишам 1–6.",
                    0,74,650,150,25,Soft,false,TextAnchor.UpperLeft);
                ui.Type(details,$"Здоровье   {me.Health:0}      Сытость   {me.Food:0}      Вода   {me.Drink:0}\nТемпература   {me.Warmth:0.0} °C",
                    0,220,676,98,23,Soft);
            }
            else
            {
                int index=packHand;
                var s=me.Pack.Slots[index];
                var def=Catalog.Get(s.Kind);
                ui.Type(details,def.Name,0,2,671,60,33,Paper,true);
                string desc=s.Max>0?$"Прочность  {s.Condition} / {s.Max}":$"Количество  {s.Count} / {def.Limit}";
                if(Catalog.Weapon(s.Kind))desc+="     В магазине  "+s.Loaded;
                ui.Type(details,desc,0,81,669,54,23,Soft);
                ui.Type(details,"Выберите другую ячейку, чтобы переложить предмет.",0,146,675,82,21,Fog);
                if(def.Equipment>=0)ui.Button(details,index<Bag.Pack?"Надеть":"Снять",0,251,264,59,()=>Send(Verb.Equip,slot:index),true);
                if(index<Bag.Hot)ui.Button(details,"В руки",305,251,245,59,()=>{Send(Verb.Select,slot:index);Open(View.Play);});
            }
            PackTools();
        }
        void DeathPanel()
        {
            SolidCurtain(.71f);
            ui.Type(panel,"Вы погибли",313,307,1294,134,86,Paper,true,TextAnchor.MiddleCenter,true);
            ui.Type(panel,"Ваши вещи остались на месте гибели.",310,471,1300,69,26,Soft,false,TextAnchor.MiddleCenter);
            ui.Button(panel,"Вернуться на берег",713,619,494,73,()=>Send(Verb.Respawn),true);
            ui.Button(panel,"В меню",713,713,494,65,LeaveToPort);
            DeathChoices();
        }
        partial void ResolveImage(Item item,ref Texture image);
        partial void AddHud();
        partial void PaintExtra();
        partial void PackTools();
        partial void DeathChoices();
    }
}
#endif
