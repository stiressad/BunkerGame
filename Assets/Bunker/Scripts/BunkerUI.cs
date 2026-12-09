using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Sever
{
    public sealed class BunkerUI : MonoBehaviour
    {
        public Font displayFont, monoFont;
        public Texture2D portrait, lettering, paper, housing, darkKey, resetKey, enterKey;
        static readonly Color Ivory=new Color32(232,228,213,255), Ash=new Color32(192,190,175,255),
            Rust=new Color32(193,93,66,255), Black=new Color32(9,11,10,255);
        BunkerGame game;
        RectTransform root,layer;
        Text prompt,caption,objective,lockStatus;
        CanvasGroup reminder;
        Image aim;
        LockReadout readout;
        MissionStep lastStep;
        float showUntil, introUntil;
        bool started;

        public void Initialize(BunkerGame state)
        {
            game=state; root=(RectTransform)transform;
            GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1440,810);
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        }
        static RectTransform Node(RectTransform parent,string name,float x,float y,float w,float h,
            float ax=0,float ay=1,float px=0,float py=1)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform; r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=new Vector2(ax,ay);r.pivot=new Vector2(px,py);
            r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,-y);return r;
        }
        static void Fill(RectTransform r)
        { r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero; }
        static Image Solid(RectTransform r,Color color)
        { var im=r.gameObject.AddComponent<Image>();im.color=color;im.raycastTarget=false;return im; }
        static RawImage Picture(RectTransform r,Texture2D texture)
        { var im=r.gameObject.AddComponent<RawImage>();im.texture=texture;im.raycastTarget=false;return im; }
        Text Write(RectTransform r,string value,int size,Color color,TextAnchor anchor=TextAnchor.MiddleLeft,bool shadow=false)
        {
            var t=r.gameObject.AddComponent<Text>();t.text=value;t.font=monoFont;t.fontSize=size;
            t.color=color;t.alignment=anchor;t.supportRichText=false;t.raycastTarget=false;
            t.verticalOverflow=VerticalWrapMode.Overflow;
            if(shadow) {var s=r.gameObject.AddComponent<Shadow>();s.effectColor=new Color(0,0,0,.95f);s.effectDistance=new Vector2(1,-2);}
            return t;
        }
        Text Line(RectTransform p,string s,float x,float y,float w,float h,int size,Color c)
            => Write(Node(p,"Text",x,y,w,h),s,size,c);
        void Link(RectTransform p,string name,float x,float y,float width,UnityAction action,bool primary=false,string shown=null)
        {
            var r=Node(p,name,x,y,width,46);
            var hit=Solid(r,Color.clear);hit.raycastTarget=true;
            if(primary) Solid(Node(r,"Mark",0,23,23,2),Rust);
            var label=Write(Node(r,"Label",primary?36:0,0,width-36,46),shown??name,20,Color.white,TextAnchor.MiddleLeft,true);
            var b=r.gameObject.AddComponent<Button>();b.targetGraphic=label;
            var c=b.colors;c.normalColor=primary?Ivory:Ash;c.highlightedColor=Color.white;
            c.pressedColor=Rust;b.colors=c;b.navigation=new Navigation{mode=Navigation.Mode.None};b.onClick.AddListener(action);
        }
        void Shade()
        { var s=layer.gameObject.AddComponent<MenuShadow>();s.raycastTarget=false; }
        void Dim(float a) => Solid(layer,new Color(.018f,.022f,.020f,a)).raycastTarget=true;
        public void Render(ScreenMode mode)
        {
            if(layer){layer.gameObject.SetActive(false);Destroy(layer.gameObject);}
            layer=Node(root,mode.ToString(),0,0,1,1);Fill(layer);
            switch(mode)
            {
                case ScreenMode.Title:
                    var backdrop=Node(layer,"Гермодверь",0,0,1,1,.5f,.5f,.5f,.5f);
                    Picture(backdrop,portrait);
                    var fit=backdrop.gameObject.AddComponent<AspectRatioFitter>();
                    fit.aspectRatio=16f/9;fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
                    var title=Node(layer,"Титул",0,0,510,388,.08f,.50f,0,.5f);
                    Line(title,"Б У Н К Е Р",2,4,300,30,20,Ash);
                    Picture(Node(title,"Север",0,48,427,142),lettering);
                    Line(title,"Питание отключено. Гермодверь закрыта.",2,216,560,34,17,Ash);
                    Link(title,"Начать смену",0,286,320,game.Begin,true);
                    Link(title,"Выйти",36,337,240,game.Quit);
                    break;
                case ScreenMode.Walk: WalkHud();break;
                case ScreenMode.Note:
                    Dim(.72f);
                    var n=Node(layer,"Лист из журнала",0,-18,554,643,.5f,.5f,.5f,.5f);
                    Picture(n,paper);n.localRotation=Quaternion.Euler(0,0,-1.7f);
                    var noteExit=Node(layer,"Закрыть",0,326,285,46,.5f,.5f,.5f,0);
                    Link(noteExit,"Убрать записку",0,0,285,game.Resume,false,"[E]  Убрать записку");
                    break;
                case ScreenMode.Panel: Panel();break;
                case ScreenMode.Pause:
                    Shade();
                    var pause=Node(layer,"Пауза",0,0,635,462,.09f,.50f,0,.5f);
                    Line(pause,"Пауза",0,0,500,78,56,Ivory);
                    Line(pause,game.Objective,0,104,660,38,22,Ivory);
                    Line(pause,"WASD   Движение       Мышь   Осмотреться\nE      Действие       F      Фонарик\nShift  Бег            Tab    Задача",0,169,625,120,18,Ash);
                    Link(pause,"Продолжить",0,338,350,game.Resume,true);
                    Link(pause,"Выйти",36,390,250,game.Quit);
                    break;
                case ScreenMode.Complete:
                    Shade();
                    var end=Node(layer,"Финал",0,0,590,272,.08f,.58f,0,.5f);
                    Line(end,"Смена окончена",2,0,460,35,18,Ash);
                    Line(end,"Выход открыт.",0,42,650,80,54,Ivory);
                    Link(end,"Пройти ещё раз",0,167,400,game.Replay,true);
                    Link(end,"Выйти",36,222,240,game.Quit);
                    break;
            }
        }
        void WalkHud()
        {
            aim=Solid(Node(layer,"Прицел",0,0,3,3,.5f,.5f,.5f,.5f),new Color(1,1,.94f,.7f));
            prompt=Write(Node(layer,"Действие",0,38,660,36,.5f,.5f,.5f,1),"",19,Ivory,TextAnchor.MiddleCenter,true);
            caption=Write(Node(layer,"Сообщение",0,-44,1050,48,.5f,0,.5f,0),"",19,Ivory,TextAnchor.MiddleCenter,true);
            var row=Node(layer,"Задача",53,43,680,51);
            reminder=row.gameObject.AddComponent<CanvasGroup>();reminder.blocksRaycasts=false;
            Solid(Node(row,"Штрих",0,23,21,2),Rust);
            objective=Write(Node(row,"Текст",34,0,632,46),"",20,Ivory,TextAnchor.MiddleLeft,true);
            if(!started){started=true;introUntil=Time.unscaledTime+8;showUntil=introUntil;lastStep=game.Step;}
        }
        void Panel()
        {
            Dim(.68f);
            var mount=Node(layer,"Гермозатвор",0,-17,425,559,.5f,.5f,.5f,.5f);Picture(mount,housing);
            readout=Node(mount,"Индикатор",168,115,89,61).gameObject.AddComponent<LockReadout>();readout.raycastTarget=false;
            lockStatus=Write(Node(mount,"Состояние",49,173,328,23),"",13,Ash,TextAnchor.MiddleCenter);
            for(int i=1;i<=9;i++){int digit=i;Key(mount,i-1,i.ToString(),darkKey,()=>game.Digit(digit));}
            Key(mount,9,"Стереть",resetKey,game.Erase);Key(mount,10,"0",darkKey,()=>game.Digit(0));
            Key(mount,11,"Ввод",enterKey,game.Submit);
            Link(mount,"Отойти от панели",63,576,330,game.Resume,false,"[Esc]  Отойти от панели");
        }
        void Key(RectTransform p,int index,string value,Texture2D skin,UnityAction action)
        {
            var r=Node(p,value,52+108*(index%3),237+64*(index/3),102,59);
            var cap=Picture(r,skin);cap.raycastTarget=true;
            Write(Node(r,"Гравировка",1,-2,99,53),value,value.Length==1?29:17,skin==enterKey?Black:Ivory,TextAnchor.MiddleCenter);
            var b=r.gameObject.AddComponent<Button>();b.targetGraphic=cap;b.navigation=new Navigation{mode=Navigation.Mode.None};
            var c=b.colors;c.normalColor=new Color(.94f,.94f,.94f);c.highlightedColor=Color.white;c.pressedColor=new Color(.66f,.66f,.62f);b.colors=c;
            b.onClick.AddListener(action);
        }
        void LateUpdate()
        {
            if(!game)return;
            if(game.Mode==ScreenMode.Walk)
            {
                float now=Time.unscaledTime;
                if(lastStep!=game.Step){lastStep=game.Step;showUntil=now+5;}
                if(Keyboard.current!=null && Keyboard.current.tabKey.isPressed)showUntil=now+2;
                objective.text=game.Objective;reminder.alpha=Mathf.Clamp01((showUntil-now)*1.8f);
                var action=game.Prompt;aim.enabled=action.Length==0;
                prompt.text=action.Length==0?"":"[E]  "+action;
                var msg=game.Message;
                caption.text=msg.Length>0?msg:now<introUntil?"WASD — движение    F — фонарик    Tab — задача    Esc — пауза":"";
            }
            else if(game.Mode==ScreenMode.Panel)
            {
                readout.SetEntry(game.Entry,game.BadEntry);
                lockStatus.text=game.BadEntry?"ОТКАЗ. ПОВТОРИТЕ ВВОД":game.Entry.Length==2?"ПОДТВЕРДИТЕ ВВОД":"ВВЕДИТЕ КОД";
                lockStatus.color=game.BadEntry?new Color32(245,141,111,255):new Color32(187,188,144,255);
            }
        }
    }
}
