#if !UNITY_SERVER
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Vorne.Domain;
using Vorne.Networking;
using Key=Vorne.Domain.Key;
using N3=System.Numerics.Vector3;

namespace Vorne.Runtime
{
    public sealed partial class VorneApp
    {
        bool jumpQueued;
        float onFoot,aimBlend,nextScan;
        int targetId;
        Source targetKind;
        string usePrompt="";
        int packRevision,packHand=-1;
        public static string FailureText(Denial d)=>d switch
        {
            Denial.InvalidPassword=>"Неверный пароль.",
            Denial.Incompatible=>"Версии клиента и сервера различаются.",
            Denial.Duplicate=>"Этот персонаж уже в игре.",
            Denial.Timeout=>"Сервер не ответил вовремя. Проверьте адрес и сеть.",
            Denial.Full=>"На сервере нет свободных мест.",
            Denial.Busy=>"Сервер занят. Повторите попытку позже.",
            Denial.NotReady=>"Действие пока недоступно.",
            Denial.NoSpace=>"В рюкзаке нет места.",
            Denial.TooFar=>"Подойдите ближе.",
            Denial.Occluded=>"Путь перекрыт.",
            Denial.Dead=>"Персонаж погиб.",
            Denial.TooSoon=>"Нужно немного подождать.",
            Denial.Empty=>"Здесь уже пусто.",
            Denial.Broken=>"Предмет требует ремонта.",
            Denial.Rate=>"Слишком часто.",
            Denial.Unsupported=>"Нужна опора.",
            Denial.Capacity=>"Достигнут лимит мира.",
            Denial.Occupied=>"Уже занято.",
            Denial.Blocked=>"Здесь не хватает места.",
            Denial.Protected=>"Это охраняемая территория.",
            Denial.NoAccess=>"Нет доступа.",
            Denial.NotOwner=>"Это чужая постройка.",
            Denial.Missing=>"Объект больше недоступен.",
            Denial.Wet=>"Нельзя использовать под водой.",
            Denial.NoTarget=>"Цель не найдена.",
            Denial.Locked=>"Заперто.",
            Denial.Unsafe=>"Это опасно.",
            Denial.Already=>"Уже выполнено.",
            Denial.Stale=>"Состояние изменилось. Повторите действие.",
            Denial.UnknownRecipe=>"Сначала изучите рецепт.",
            Denial.NeedsMaterial=>"Не хватает материалов.",
            Denial.NeedsTool=>"Нет подходящего инструмента.",
            Denial.OutOfAmmo=>"Нет боеприпасов.",
            Denial.WrongZone=>"Здесь это сделать нельзя.",
            Denial.InUse=>"Предмет занят.",
            _=>"Действие отклонено сервером."
        };
        uint Send(Verb verb,int target=0,int slot=0,int other=0,int amount=0,string message=null)
        {
            if(!InGame)return 0;
            return client.Request(new Command{Verb=verb,Target=target,Slot=slot,Other=other,Amount=amount,
                Yaw=heading,Pitch=look,Message=message});
        }
        void ReceiveAnswer(Answer answer)
        {
            if(answer.Reason!=Denial.None)
            {
                if(answer.Reason!=Denial.TooSoon)Tell(FailureText(answer.Reason),true,2);
            }
            else if(answer.Verb==Verb.Take&&client.Map.FindNode(answer.Target,out var n))
            {
                Tell(n.Kind switch
                {
                    Source.Tree=>"Получена древесина",Source.Stone=>"Собран камень",
                    Source.Iron=>"Собрана руда",Source.Sulfur=>"Собрана сера",
                    Source.Fruit=>"Собрана провизия",Source.Spring=>"Запас воды пополнен",
                    _=>"Добыча получена"
                },false,1.4f);
                nextScan=0;
            }
            ActionFeedback(answer);
        }
        void Scan()
        {
            var m=client.Prediction;
            N3 eye=m.Eye,dir=Protocol.Forward(heading,look);
            targetId=0;targetKind=0;
            float best=.82f;
            for(int x=WorldMap.CellOf(eye.X-4);x<=WorldMap.CellOf(eye.X+4);x++)
            for(int z=WorldMap.CellOf(eye.Z-4);z<=WorldMap.CellOf(eye.Z+4);z++)
            {
                var cell=client.Map.InCell(x,z);
                for(int j=0;j<cell.Count;j++)
                {
                    var n=cell[j];
                    if(client.Geometry.Hidden.Contains(n.Id))continue;
                    var aim=Simulation.Target(n);
                    var diff=aim-eye;
                    float dist=diff.LengthSquared();
                    if(dist>3.417f*3.417f||dist<.001f)continue;
                    float score=N3.Dot(diff,dir)/(float)Math.Sqrt(dist);
                    if(score<=best||!client.Geometry.Visible(eye,aim,-n.Id))continue;
                    best=score;targetId=n.Id;targetKind=n.Kind;
                }
            }
            usePrompt=targetKind switch
            {
                Source.Tree=>"Заготовить древесину",Source.Stone=>"Собрать камень",
                Source.Iron=>"Добыть руду",Source.Sulfur=>"Добыть серу",
                Source.Fruit=>"Собрать плоды",Source.Spring=>"Напиться и набрать воды",
                Source.Supplies=>"Открыть ящик",Source.Tools=>"Осмотреть инструменты",
                Source.Technology=>"Открыть блок",Source.DeepCache=>"Открыть гермоконтейнер",
                Source.Marine=>"Обыскать сумку",Source.Medical=>"Открыть аптечку",
                Source.Trader=>"Торговать",Source.Signal=>"Проверить приёмник",
                _=>""
            };
            FindContext(eye,dir);
        }
        void UseTarget()
        {
            Scan();
            bool consumed=false;
            UseContext(ref consumed);
            if(!consumed&&targetId>0)Send(Verb.Take,targetId);
        }

        void Control(float dt)
        {
            var me=client.Me;
            if(me.Dead&&screen!=View.Death)Open(View.Death);
            if(!me.Dead&&screen==View.Death)
            {
                heading=client.Prediction.Yaw;look=client.Prediction.Pitch;
                actualEye=Game(client.Prediction.Eye);Open(View.Play);
            }
            var kb=Keyboard.current;var mouse=Mouse.current;
            if(kb!=null&&kb.tabKey.wasPressedThisFrame)
            {
                if(screen==View.Play)Open(View.Bag);
                else if(screen==View.Bag)Open(View.Play);
            }
            if(screen==View.Bag&&packRevision!=me.Pack.Revision)PaintPack();
            bool control=screen==View.Play&&!me.Dead;
            InputFrame frame=default;
            if(control&&kb!=null)
            {
                frame.X=(kb.dKey.isPressed?1:0)-(kb.aKey.isPressed?1:0);
                frame.Z=(kb.wKey.isPressed?1:0)-(kb.sKey.isPressed?1:0);
                if(kb.shiftKey.isPressed)frame.Buttons|=Key.Sprint;
                if(kb.ctrlKey.isPressed||kb.cKey.isPressed)frame.Buttons|=Key.Crouch;
                if(kb.spaceKey.wasPressedThisFrame)jumpQueued=true;
                if(kb.spaceKey.isPressed||jumpQueued)frame.Buttons|=Key.Jump;
                int index=kb.digit1Key.wasPressedThisFrame?0:kb.digit2Key.wasPressedThisFrame?1:
                    kb.digit3Key.wasPressedThisFrame?2:kb.digit4Key.wasPressedThisFrame?3:
                    kb.digit5Key.wasPressedThisFrame?4:kb.digit6Key.wasPressedThisFrame?5:-1;
                if(mouse!=null)
                {
                    var delta=mouse.delta.ReadValue()*(prefs.Sensitivity*(1-aimBlend*.41f));
                    heading=Protocol.Angle(heading+delta.x);
                    look=Mathf.Clamp(look-delta.y*(prefs.Invert?-1:1),-88.9f,88.9f);
                    if(mouse.rightButton.isPressed)frame.Buttons|=Key.Aim;
                    float wheel=mouse.scroll.ReadValue().y;
                    if(Mathf.Abs(wheel)>.01f)index=(me.Selected+(wheel>0?-1:1)+Bag.Hot)%Bag.Hot;
                }
                if(index>=0&&index!=me.Selected)Send(Verb.Select,slot:index);
                if(kb.eKey.wasPressedThisFrame)UseTarget();
                if(kb.rKey.wasPressedThisFrame)Send(Verb.Reload);
                if(kb.fKey.wasPressedThisFrame)Send(Verb.Use,slot:me.Selected);
                ActionControls(kb,mouse,dt,ref frame);
            }
            else jumpQueued=false;
            frame.Yaw=heading;frame.Pitch=look;
            inputTime+=dt;
            while(inputTime>=Protocol.Delta)
            {
                inputTime-=Protocol.Delta;
                client.Move(frame);
                jumpQueued=false;
            }
            var pose=client.Prediction;
            float blend=1-Mathf.Exp(-dt*17);
            aimBlend=Mathf.Lerp(aimBlend,frame.Held(Key.Aim)?1:0,blend);
            float motion=(pose.Is(Posture.Moving)&&pose.Is(Posture.Ground)&&!me.Dead)?1:0;
            onFoot=Mathf.Lerp(onFoot,motion,blend);
            pace+=dt*(pose.Is(Posture.Sprint)?14.25f:9.52f)*onFoot;
            tiltAt=Mathf.Lerp(tiltAt,-frame.X*.64f,blend);
            Vector3 eye=Game(pose.Eye);
            if((actualEye-eye).sqrMagnitude>4||!prefs.Bob)actualEye=eye;
            else actualEye=Vector3.Lerp(actualEye,eye,1-Mathf.Exp(-dt*37));
            float bob=prefs.Bob?onFoot*(1-aimBlend*.86f)*(pose.Is(Posture.Sprint)?.027f:.018f):0;
            Vector3 aim=actualEye+Vector3.up*(Mathf.Sin(pace*2)*bob);
            if(me.Dead)aim.y-=.91f;
            focusFov=Mathf.Lerp(focusFov,prefs.Fov-aimBlend*(me.Hand.Has(Item.Optic)?28:13),blend);
            art.Camera.fieldOfView=focusFov;
            art.Camera.transform.SetPositionAndRotation(aim,Quaternion.Euler(look,heading,prefs.Bob?tiltAt:0));
            PresentPlayer(pose,dt);
            if(control)
            {
                if(Seconds>=nextScan){Scan();nextScan=Seconds+.063f;}
                PaintHud();
            }
            eyePrev=pose.Eye;
        }
        partial void ActionControls(Keyboard kb,Mouse mouse,float dt,ref InputFrame frame);
        partial void ActionFeedback(Answer answer);
        partial void FindContext(N3 eye,N3 dir);
        partial void UseContext(ref bool consumed);
        partial void PresentPlayer(Vorne.Domain.Motion pose,float dt);
    }
}
#endif
