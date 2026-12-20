using iiMenu.Classes.Menu;
using iiMenu.Managers;
using iiMenu.Mods;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace iiMenu.Menu
{
    internal sealed class MenuPlate : MaskableGraphic
    {
        internal const float ButtonDepth = 9f;
        internal const float BodyDepth = 12f;
        internal float thickness;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r = rectTransform.rect;
            var bl = new Vector3(r.xMin,r.yMin);
            var tl = new Vector3(r.xMin,r.yMax);
            var tr = new Vector3(r.xMax,r.yMax);
            var br = new Vector3(r.xMax,r.yMin);
            var back = Vector3.forward * thickness;

            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float shade)
            {
                int start = mesh.currentVertCount;
                Color32 tint = new Color(color.r * shade, color.g * shade, color.b * shade, color.a);
                mesh.AddVert(a,tint,Vector2.zero);
                mesh.AddVert(b,tint,Vector2.up);
                mesh.AddVert(c,tint,Vector2.one);
                mesh.AddVert(d,tint,Vector2.right);
                mesh.AddTriangle(start,start+1,start+2);
                mesh.AddTriangle(start,start+2,start+3);
            }

            Face(br+back,tr+back,tl+back,bl+back,.65f);
            Face(bl+back,tl+back,tl,bl,.72f);
            Face(br,tr,tr+back,br+back,.72f);
            Face(tl,tl+back,tr+back,tr,.88f);
            Face(bl+back,bl,br,br+back,.55f);
            Face(bl,tl,tr,br,1f);
        }
    }

    internal sealed class ThemeBrowser : MonoBehaviour
    {
        static ThemeBrowser current;
        static int index;
        static int revision;
        static int pending = -1;
        static readonly string[] Actions = { "Exit Themes", "Previous Theme", "Next Theme", "Randomize Theme", "Apply Theme" };
        static readonly string[] Sample = { "Join Discord", "Settings", "Players", "Favorite Mods", "Enabled Mods", "Room Mods" };
        Color key, ink, focus, focusInk;
        void SetButtonColors()
        {
            ink=focusInk=Color.white;
            switch (MenuTheme.Selected)
            {
                case ThemeId.Untitled:
                    key=new Color32(25,25,25,255);
                    focus=new Color32(62,62,62,255);
                    break;
                case ThemeId.Hamburbur:
                    key=new Color32(12,14,33,255);
                    focus=new Color32(53,66,145,255);
                    break;
                case ThemeId.Sakura:
                    key=new Color32(252,86,229,255);
                    focus=new Color32(152,137,224,255);
                    ink=focusInk=new Color32(255,233,190,255);
                    break;
                default:
                    key=Main.buttonColors[0].GetCurrentColor();
                    focus=Main.buttonColors[1].GetCurrentColor();
                    ink=Main.textColors[1].GetCurrentColor();
                    focusInk=Main.textColors[2].GetCurrentColor();
                    break;
            }
        }
        const float Pitch = 190;
        readonly RectTransform[] cards = new RectTransform[4];
        TextMeshProUGUI caption;
        RectTransform viewport;
        float start;
        int direction;
        bool jumped;

        internal static bool Requested => Buttons.CurrentCategoryName == "Themes" && !Main.clickGUI &&
            !Main.isSearching && !Main.inTextInput && Main.CurrentPrompt == null;
        internal static void Open()
        {
            CancelPending();
            index = MenuTheme.Index;
            Main.joystickButtonSelected = 2;
            Buttons.CurrentCategoryName = "Themes";
            UpdateLabel();
        }
        static void CancelPending()
        {
            revision++;
            pending = -1;
        }
        internal static void Back()
        {
            CancelPending();
            Buttons.CurrentCategoryName = "Menu Settings";
        }
        internal static void Apply()
        {
            if (pending == index) return;
            int selected = index;
            int request = ++revision;
            string bundle = MenuBundleDownloads.ThemeBundle(selected);
            if (bundle == null || MenuBundleDownloads.IsValid(bundle))
            {
                Settings.ChooseTheme(selected);
                Back();
                Main.ReloadMenu();
                return;
            }

            pending = selected;
            string name = MenuTheme.Name(selected);
            NotificationManager.SendNotification("Downloading " + name + " theme...");
            MenuBundleDownloads.Request(bundle, success =>
            {
                if (request != revision) return;
                pending = -1;
                if (Buttons.CurrentCategoryName != "Themes") return;
                if (!success)
                {
                    NotificationManager.SendNotification("Failed to download " + name + " theme.");
                    return;
                }
                Settings.ChooseTheme(selected);
                Back();
                Main.ReloadMenu();
                NotificationManager.SendNotification(name + " theme download complete");
            });
        }
        static void UpdateLabel() => Buttons.GetIndex("Apply Theme").overlapText = "Apply " + MenuTheme.Name(index);
        internal static void Shuffle() => Move(Random.Range(1,MenuTheme.Count));
        static int Wrap(int n) => (n % MenuTheme.Count + MenuTheme.Count) % MenuTheme.Count;
        internal static void Move(int delta)
        {
            CancelPending();
            int old = index;
            index = Wrap(index + delta);
            UpdateLabel();
            if (current && Requested) current.Slide(old,delta);
        }
        internal static bool Handle(string action)
        {
            if (!current || !Requested) return false;
            if (action=="Apply Theme" || action=="Exit Themes")
            {
                if (action=="Apply Theme") Apply();
                else { Back(); Main.ReloadMenu(); }
                return true;
            }
            switch (action)
            {
                case "NextPage": case "Next Theme": Move(1); return true;
                case "PreviousPage": case "Previous Theme": Move(-1); return true;
                case "Randomize Theme": Shuffle(); return true;
                default: return false;
            }
        }

        internal static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h)
        {
            var t = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            t.gameObject.layer = Main.hideTextOnCamera ? 19 : 2;
            t.SetParent(parent,false);
            t.sizeDelta = new Vector2(w,h);
            t.anchoredPosition = new Vector2(x,y);
            return t;
        }
        internal static RectTransform Plate(Transform parent,float x,float y,float w,float h,Color color)
        {
            var t = Rect(parent,"Surface",x,y,w,h);
            var image = t.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return t;
        }
        internal static RectTransform SolidPlate(Transform parent,float x,float y,float w,float h,Color color,bool button)
        {
            var t = Rect(parent,"Surface",x,y,w,h);
            var surface = t.gameObject.AddComponent<MenuPlate>();
            surface.thickness = button ? MenuPlate.ButtonDepth : MenuPlate.BodyDepth;
            surface.color = color;
            surface.raycastTarget = false;
            if (button)
            {
                t.localPosition += Vector3.back * surface.thickness;
                var hit = t.gameObject.AddComponent<BoxCollider>();
                hit.isTrigger = true;
                hit.size = new Vector3(w,h,surface.thickness);
                hit.center = Vector3.forward * (surface.thickness * .5f);
            }
            return t;
        }

        internal static TextMeshProUGUI Label(Transform parent,string text,float x,float y,float w,float h,Color ink)
        {
            var label = Rect(parent,"Label",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = Main.activeFont;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMax = h*.84f;
            label.fontSizeMin = 5;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.color = ink;
            label.text = text;
            return label;
        }
        void Button(int id,string text,float x,float y,float width,float height)
        {
            bool selected = Main.joystickMenu && Main.joystickButtonSelected == id;
            var t = SolidPlate(transform,x,y,width,height,selected ? focus : key,true);
            t.gameObject.AddComponent<ButtonCollider>().relatedText = Actions[id];
            Label(t,text,0,0,width-8,height*.56f,selected ? focusInk : ink);
        }
        internal static GameObject Mount(Transform menu)
        {
            var carrier = new GameObject("Theme space").transform;
            carrier.SetParent(menu,true);
            var t = Rect(carrier,"Themes",0,0,316,444);
            var canvas = t.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            t.localRotation = Quaternion.Euler(180,90,90);
            t.localScale = Vector3.one*.001f;
            t.localPosition = Vector3.right*.05f;
            var view = current = t.gameObject.AddComponent<ThemeBrowser>();
            Main.joystickButtonSelected = Mathf.Clamp(Main.joystickButtonSelected,0,4);
            Main.joystickSelectedButton = Actions[Main.joystickButtonSelected];
            view.SetButtonColors();
            var background = SolidPlate(t,0,0,316,444,new Color32(16,18,27,255),false);
            view.Button(0,"Back",-109,195,72,34);
            Label(t,"Themes",0,195,130,28,Color.white);
            view.viewport = Rect(t,"Previews",0,45,292,244);
            view.viewport.gameObject.AddComponent<RectMask2D>();
            view.Button(1,"<",-119,-113,52,43);
            view.Button(2,">",119,-113,52,43);
            view.caption = Label(t,MenuTheme.Name(index),0,-113,176,25,Color.white);
            view.Button(3,"Randomize",-75,-179,139,50);
            view.Button(4,"Apply",75,-179,139,50);
            for (int i=0;i<3;i++) view.cards[i]=view.Card(Wrap(index+i-1));
            view.Position(1);
            return background.gameObject;
        }

        static readonly Texture2D[] previews=new Texture2D[4];
        static Texture2D Preview(int id)
        {
            if (previews[id]) return previews[id];
            string name="Mini"+MenuTheme.Name(id)+".png";
            using var stream=typeof(ThemeBrowser).Assembly.GetManifestResourceStream(PluginInfo.ClientResourcePath+"."+name);
            if (stream==null) return Texture2D.grayTexture;
            using var buffer=new System.IO.MemoryStream();
            stream.CopyTo(buffer);
            var texture=new Texture2D(2,2,TextureFormat.RGB24,true) { name=name, wrapMode=TextureWrapMode.Clamp };
            texture.LoadImage(buffer.ToArray(),true);
            return previews[id]=texture;
        }
        internal static void Release()
        {
            CancelPending();
            foreach (var preview in previews) if (preview) Destroy(preview);
        }

        RectTransform Card(int id)
        {
            if (id>=1 && id<=3)
            {
                var mini=Rect(viewport,"Home",0,0,178,236);
                var image=mini.gameObject.AddComponent<RawImage>();
                image.raycastTarget=false;
                image.texture=Preview(id);
                image.uvRect=id==1 ? new Rect(.06f,.04f,.88f,.92f) :
                    id==2 ? new Rect(.16f,.11f,.68f,.82f) : new Rect(.095f,.095f,.81f,.76f);
                mini.gameObject.AddComponent<CanvasGroup>();
                return mini;
            }
            Settings.Palette(MenuTheme.Palette(id),out var bg,out var keys,out var text);
            Color shell=bg.GetColorTime(.25f),key=keys[0].GetColorTime(.25f);
            Color ink=text[1].GetColorTime(.25f),accent=keys[1].GetColorTime(.25f);
            var card=Plate(viewport,0,0,168,234,shell);
            Label(card,"iiReborn",0,99,145,18,ink);
            for (int i=0;i<Sample.Length;i++)
            {
                var row=Plate(card,0,70-28*i,148,24,key);
                Label(row,Sample[i],0,0,124,15,ink);
            }
            var footer=Plate(card,0,-98,148,20,accent);
            Label(footer,"<      1 / 4      >",0,0,138,13,ink);
            card.gameObject.AddComponent<CanvasGroup>();
            return card;
        }

        void Slide(int old,int delta)
        {
            if (direction!=0) Finish();
            direction=delta>0 ? 1 : -1;
            int next=direction==1?2:0;
            jumped=Wrap(old+direction)!=index;
            if (jumped)
            {
                Discard(cards[next]);
                cards[next]=Card(index);
            }
            cards[3]=Card(Wrap(index+direction));
            caption.text=MenuTheme.Name(index);
            start=Time.unscaledTime;
            Position(0);
        }
        void Position(float progress)
        {
            for (int i=0;i<4;i++)
            {
                var t=cards[i];
                if (!t) continue;
                float x=(i==3 ? direction*2 : i-1)-direction*progress;
                t.anchoredPosition=Vector2.right*(x*Pitch);
                float fade=Mathf.Clamp01(Mathf.Abs(x));
                t.localScale=Vector3.one*(1-.09f*fade);
                t.GetComponent<CanvasGroup>().alpha=1-.45f*fade;
            }
        }
        static void Discard(RectTransform t)
        {
            t.gameObject.SetActive(false);
            Destroy(t.gameObject);
        }
        void Finish()
        {
            int leaving=direction==1?0:2;
            Discard(cards[leaving]);
            if (jumped) Discard(cards[1]);
            cards[leaving]=jumped ? Card(Wrap(index-direction)) : cards[1];
            cards[1]=cards[2-leaving];
            cards[2-leaving]=cards[3];
            cards[3]=null;
            direction=0;
            Position(1);
        }
        void Update()
        {
            if (direction==0) return;
            float p=(Time.unscaledTime-start)/.32f;
            if (p>=1) Finish();
            else Position(Mathf.SmoothStep(0,1,p));
        }
        void OnDisable() { if (current==this) current=null; }
    }
}
