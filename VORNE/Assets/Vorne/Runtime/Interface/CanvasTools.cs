#if !UNITY_SERVER
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Vorne.Runtime
{
    // All coordinates use a 1920 x 1080 safe area. Wide screens extend the
    // backdrop and keep labels away from the peripheral monitors.
    internal sealed class CanvasTools:IDisposable
    {
        public readonly Canvas Canvas;
        public readonly RectTransform Frame,Screen;
        readonly GameObject events;
        readonly Font copy,heading;
        readonly Texture2D gradient;
        public static readonly Color Ink=Hex("101B1D"), Paper=Hex("F3EEE1"), Soft=Hex("CBD3CB"),
            Tan=Hex("EBB580"), Fog=Hex("93A9A7"), Error=Hex("FFAA86"), Water=Hex("91CBBF"),
            Panel=Hex("101C1E",.934f), Shade=Hex("0B1316",.81f), Muted=Hex("233537",.88f),
            Line=Hex("B2C9BE",.24f), Hover=Hex("CFE3D4",.17f);
        public static Color Hex(string code,float a=1)
        {
            if(!ColorUtility.TryParseHtmlString("#"+code,out var col))throw new ArgumentException(code);
            col.a=a;return col;
        }
        public CanvasTools()
        {
            var root=new GameObject("VORNE Interface",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            Canvas=root.GetComponent<Canvas>();Canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder=30;Canvas.pixelPerfect=false;
            var scale=root.GetComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1920,1080);
            scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            Screen=(RectTransform)root.transform;
            Frame=Area(Screen,"Safe frame",0,0,1920,1080);
            Frame.anchorMin=Frame.anchorMax=Frame.pivot=new Vector2(.5f,.5f);
            Frame.anchoredPosition=Vector2.zero;
            if(!EventSystem.current)events=new GameObject("Interface input",typeof(EventSystem),typeof(InputSystemUIInputModule));
            copy=Font.CreateDynamicFontFromOSFont(new[]{"Segoe UI","Arial"},27);
            heading=Font.CreateDynamicFontFromOSFont(new[]{"Bahnschrift","Segoe UI","Arial"},56);
            if(!copy||!heading)throw new InvalidOperationException("Установите системный шрифт с кириллицей.");
            gradient=new Texture2D(256,1,TextureFormat.RGBA32,false,true){name="Veil",wrapMode=TextureWrapMode.Clamp};
            var colors=new Color32[256];
            for(int i=0;i<256;i++)
            {
                float t=i/255f;
                colors[i]=new Color(1,1,1,1-Mathf.SmoothStep(0,1,t));
            }
            gradient.SetPixels32(colors);gradient.Apply(false,true);
        }
        public static RectTransform Area(Transform parent,string name,float x,float y,float w,float h)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
            r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
        }
        public static void Fill(RectTransform r)
        {
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
        }
        public static void Clear(Transform r)
        {
            for(int i=r.childCount-1;i>=0;i--)
            {
                var child=r.GetChild(i).gameObject;child.SetActive(false);Object.Destroy(child);
            }
        }
        public static Image Box(Transform root,float x,float y,float w,float h,Color color,string name="Surface")
        {
            var a=Area(root,name,x,y,w,h).gameObject.AddComponent<Image>();
            a.color=color;a.raycastTarget=false;return a;
        }
        public static RawImage Picture(Transform root,Texture texture,float x,float y,float w,float h,Color color)
        {
            var a=Area(root,"Image",x,y,w,h).gameObject.AddComponent<RawImage>();
            a.texture=texture;a.color=color;a.raycastTarget=false;return a;
        }
        public void Veil(Transform root,float x,float y,float w,float h,Color col)
        {
            Picture(root,gradient,x,y,w,h,col);
        }
        public Text Type(Transform root,string label,float x,float y,float w,float h,int size,Color color,
            bool bold=false,TextAnchor anchor=TextAnchor.MiddleLeft,bool display=false)
        {
            var t=Area(root,"Text",x,y,w,h).gameObject.AddComponent<Text>();
            t.font=display?heading:copy;
            t.fontSize=size;
            t.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            t.alignment=anchor;t.alignByGeometry=false;
            t.horizontalOverflow=HorizontalWrapMode.Wrap;
            t.verticalOverflow=VerticalWrapMode.Truncate;
            t.supportRichText=false;t.color=color;t.raycastTarget=false;t.text=label;
            return t;
        }
        public Button ActionAt(Transform root,string id,float x,float y,float w,float h,Action action,
            Color background,Color highlighted)
        {
            var face=Box(root,x,y,w,h,Color.white,id);
            face.raycastTarget=true;
            var b=face.gameObject.AddComponent<Button>();
            var colors=b.colors;
            colors.normalColor=background;
            colors.highlightedColor=highlighted;
            colors.selectedColor=highlighted;
            colors.pressedColor=new Color(highlighted.r*.82f,highlighted.g*.84f,highlighted.b*.82f,highlighted.a);
            colors.disabledColor=Hex("344546",.45f);
            colors.fadeDuration=.076f;
            b.colors=colors;b.targetGraphic=face;
            b.onClick.AddListener(()=>action());
            return b;
        }
        public Button Button(Transform root,string caption,float x,float y,float w,float h,Action action,
            bool primary=false,int size=23,bool left=false)
        {
            var b=ActionAt(root,caption,x,y,w,h,action,primary?Paper:Muted,primary?Tan:Hex("435A59"));
            Type(b.transform,caption,left?19:5,0,w-(left?26:10),h,size,primary?Ink:Paper,true,
                left?TextAnchor.MiddleLeft:TextAnchor.MiddleCenter);
            return b;
        }
        public InputField Field(Transform root,string label,string value,float x,float y,float width,
            Action<string> change,int limit=32,bool hidden=false)
        {
            Type(root,label,x,y,width,31,20,Soft);
            var field=Box(root,x,y+34,width,51,Muted,label);field.raycastTarget=true;
            var f=field.gameObject.AddComponent<InputField>();
            f.targetGraphic=field;
            var entry=Type(field.transform,"",15,0,width-30,51,24,Paper);
            entry.horizontalOverflow=HorizontalWrapMode.Overflow;
            f.textComponent=entry;f.customCaretColor=true;f.caretColor=Paper;f.caretWidth=2;
            f.selectionColor=Hex("8CAC9A",.47f);
            f.lineType=InputField.LineType.SingleLine;
            f.characterLimit=limit;
            if(hidden)f.contentType=InputField.ContentType.Password;
            f.SetTextWithoutNotify(value??"");
            f.onValueChanged.AddListener(v=>change(v));
            Box(field.transform,0,49,width,2,Line);
            return f;
        }
        public void Dispose()
        {
            if(Canvas)Object.Destroy(Canvas.gameObject);
            if(events)Object.Destroy(events);
            Object.Destroy(gradient);Object.Destroy(copy);Object.Destroy(heading);
        }
    }

    // An original lettering cut for the ship's stencils. Coordinates use
    // cap height 100. The counter in the O and R is open to the background.
    internal sealed class Wordmark:MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();float sx=rectTransform.rect.width/472f, sy=rectTransform.rect.height/100f;
            void Quad(float x1,float y1,float x2,float y2,float x3,float y3,float x4,float y4)
            {
                int id=v.currentVertCount;
                void P(float x,float y)=>v.AddVert(new Vector3(x*sx,-y*sy,0),color,Vector2.zero);
                P(x1,y1);P(x2,y2);P(x3,y3);P(x4,y4);
                v.AddTriangle(id,id+1,id+2);v.AddTriangle(id,id+2,id+3);
            }
            void Bar(float x,float y,float w,float h)=>Quad(x,y,x+w,y,x+w,y+h,x,y+h);
            Quad(0,0,24,0,51,100,28,100);
            Quad(62,0,84,0,56,100,44,74);
            void Ring(float start,float height)
            {
                var points=new Vector2[8];
                void Shape(int i,float x,float y)=>points[i]=new Vector2(x+start,y);
                Shape(0,15,0);Shape(1,65,0);Shape(2,80,15);Shape(3,80,height-15);
                Shape(4,65,height);Shape(5,15,height);Shape(6,0,height-15);Shape(7,0,15);
                var inner=new Vector2[8];
                for(int i=0;i<8;i++)
                    inner[i]=new Vector2(start+40+(points[i].x-start-40)*.444f,height*.5f+(points[i].y-height*.5f)*(height-37)/height);
                for(int i=0;i<8;i++)
                {
                    int j=(i+1)%8;
                    var a=points[i];var b=points[j];var c=inner[j];var d=inner[i];
                    Quad(a.x,a.y,b.x,b.y,c.x,c.y,d.x,d.y);
                }
            }
            Ring(96,100);
            Ring(193,65);Bar(193,0,22,100);
            Quad(228,58,252,58,278,100,252,100);
            Bar(293,0,21,100);Bar(354,0,21,100);Quad(307,0,318,0,362,81,362,100);
            Quad(307,0,362,100,350,100,307,23);
            Bar(395,0,22,100);Bar(417,0,55,19);Bar(417,40,47,19);Bar(417,81,55,19);
        }
    }
}
#endif
