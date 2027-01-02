#if !UNITY_SERVER
using System;
using UnityEngine;
using Vorne.Domain;
using static Vorne.Runtime.CanvasTools;

namespace Vorne.Runtime
{
    public sealed partial class VorneApp
    {
        Preferences planned;
        bool window;
        void Options()
        {
            Title("Настройки");
            planned=JsonUtility.FromJson<Preferences>(JsonUtility.ToJson(prefs));
            window=!Screen.fullScreen;
            ui.Field(panel,"Имя игрока",planned.Player,266,243,599,v=>planned.Player=v,20);
            ui.Type(panel,"Имя изменится при следующем подключении.",267,339,633,56,20,Fog);
            int i=0;
            void Row(string caption,Func<string> value,Action<int> change)
                =>StepRow(267,435+79*i++,626,caption,value,change);
            Row("Угол обзора",()=>planned.Fov+"°",d=>planned.Fov=Mathf.Clamp(planned.Fov+2*d,58,98));
            Row("Чувствительность",()=>Mathf.RoundToInt(planned.Sensitivity*1000).ToString(),
                d=>planned.Sensitivity=Mathf.Clamp(planned.Sensitivity+d*.01f,.018f,.42f));
            Row("Инверсия мыши",()=>planned.Invert?"Да":"Нет",d=>planned.Invert=!planned.Invert);
            Row("Покачивание камеры",()=>planned.Bob?"Да":"Нет",d=>planned.Bob=!planned.Bob);
            Row("Громкость",()=>Mathf.RoundToInt(planned.Volume*100)+" %",d=>planned.Volume=Mathf.Clamp01(planned.Volume+d*.05f));
            ui.Type(panel,"Изображение",996,246,561,62,31,Paper,true);
            i=0;
            void GraphicsRow(string caption,Func<string> value,Action<int> change)
                =>StepRow(996,332+79*i++,650,caption,value,change);
            string[] names={"Высокое","Баланс","Быстрое"};
            GraphicsRow("Качество",()=>names[planned.Quality],d=>planned.Quality=(3+planned.Quality+d)%3);
            GraphicsRow("Режим",()=>window?"Окно":"На экране",d=>window=!window);
            GraphicsRow("Частота кадров",()=>planned.Limit.ToString(),d=>planned.Limit=Mathf.Clamp(planned.Limit+15*d,30,240));
            GraphicsRow("Верт. синхронизация",()=>planned.Vsync?"Вкл":"Выкл",d=>planned.Vsync=!planned.Vsync);
            GraphicsRow("Показывать FPS и пинг",()=>planned.Stats?"Да":"Нет",d=>planned.Stats=!planned.Stats);
            ui.Type(panel,"Разрешение обновляется по размеру окна. В полноэкранном режиме используется разрешение рабочего стола.",
                997,735,620,104,20,Fog);
            ui.Button(panel,"Отмена",999,875,291,70,()=>Open(backTo));
            ui.Button(panel,"Применить",1306,875,341,70,ApplyOptions,true);
        }
        void ApplyOptions()
        {
            planned.Player=planned.Player.Trim();
            if(!Protocol.IsLabel(planned.Player)){Tell("Для имени нужны буквы или цифры, до 20 знаков.",true);return;}
            if(window==Screen.fullScreen)
            {
                if(window)Screen.SetResolution(Math.Min(1600,Screen.currentResolution.width-80),
                    Math.Min(900,Screen.currentResolution.height-100),FullScreenMode.Windowed);
                else Screen.SetResolution(Screen.currentResolution.width,Screen.currentResolution.height,FullScreenMode.FullScreenWindow);
            }
            prefs=planned;ApplyPrefs();
            Guard(SavePrefs);
            Open(backTo);
        }
    }
}
#endif
