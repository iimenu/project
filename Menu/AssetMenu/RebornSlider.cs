using System;
using iiMenu.Mods;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using static iiMenu.Menu.Main;

namespace iiMenu.Menu
{
    internal sealed class RebornSlider : MonoBehaviour
    {
        static RebornSlider owner;
        Transform fill, knob;
        float width, fraction;
        int steps, last;
        Action<int> commit;
        Action<int> preview;
        Func<int> read;
        Collider finger;
        Camera mouseCamera;
        internal bool Available
        {
            get => knob.gameObject.activeSelf;
            set
            {
                if (Available == value) return;
                knob.gameObject.SetActive(value);
                GetComponent<BoxCollider>().enabled = value;
                if (!value) Cancel();
            }
        }
        internal bool Dragging => owner == this;

        internal static RebornSlider Create(Transform parent, float x, float y, float width, int steps,
            int initial, Action<int> preview, Action<int> commit)
        {
            var go = new GameObject("Slider") { layer = 2 };
            go.transform.SetParent(parent,false);
            go.transform.localPosition = new Vector3(x,y,-.014f);
            go.AddComponent<BoxCollider>().size = new Vector3(width+.012f,.024f,.017f);
            go.GetComponent<BoxCollider>().isTrigger = true;
            var slider = go.AddComponent<RebornSlider>();
            slider.width = width;
            slider.steps = steps;
            slider.preview = preview;
            slider.commit = commit;
            var bar = slider.Piece(PrimitiveType.Cube, .002f);
            bar.localScale = new Vector3(width,.004f,.001f);
            slider.fill = slider.Piece(PrimitiveType.Cube,0);
            slider.knob = slider.Piece(PrimitiveType.Sphere,-.002f);
            slider.knob.localScale = Vector3.one*.014f;
            slider.Draw(initial);
            return slider;
        }

        Transform Piece(PrimitiveType type,float z)
        {
            var o = GameObject.CreatePrimitive(type);
            o.layer = 2;
            o.GetComponent<Collider>().enabled = false;
            Destroy(o.GetComponent<Collider>());
            o.transform.SetParent(transform,false);
            o.transform.localPosition = Vector3.forward*z;
            var renderer=o.GetComponent<Renderer>();
            renderer.sharedMaterial = menuBackground.GetComponent<Renderer>().sharedMaterial;
            if(MenuTheme.Selected!=ThemeId.Original)
            {
                var tint=new MaterialPropertyBlock();
                tint.SetColor("_Color",z>0?Color.gray:Color.white);
                tint.SetColor("_BaseColor",z>0?Color.gray:Color.white);
                renderer.SetPropertyBlock(tint);
                return o.transform;
            }
            o.AddComponent<iiMenu.Classes.Menu.ColorChanger>().colors = z > 0 ? buttonColors[0] : textColors[1];
            return o.transform;
        }

        internal void Set(int value)
        {
            if (Dragging || value == last) return;
            Draw(value);
        }

        void Draw(int value)
        {
            last = Mathf.Clamp(value,0,steps);
            fraction = last/(float)steps;
            fill.localScale = new Vector3(width*fraction,.004f,.001f);
            fill.localPosition = Vector3.right*(width*(fraction-1)*.5f);
            knob.localPosition = new Vector3(width*(fraction-.5f),0,-.002f);
            preview?.Invoke(last);
        }

        internal void StartMouse(Camera camera)
        {
            if (!owner && Available && Mouse.current != null)
            {
                owner=this;
                mouseCamera=camera;
                Update();
            }
        }

        void Update()
        {
            if (!menu || !Available || joystickMenu || !transform.IsChildOf(menu.transform)) { Cancel(); return; }
            if (read != null && !Dragging) Set(read());
            if (owner && !Dragging) return;
            Vector3 p;
            if (mouseCamera)
            {
                if (Mouse.current == null || !Mouse.current.leftButton.isPressed) { Release(); return; }
                var ray = mouseCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
                if (!new Plane(transform.forward,transform.position).Raycast(ray,out float dist)) return;
                p = transform.InverseTransformPoint(ray.GetPoint(dist));
            }
            else
            {
                if (!Dragging)
                {
                    if (Time.time < buttonCooldown || !buttonCollider || !buttonCollider.gameObject.activeInHierarchy) return;
                    p = transform.InverseTransformPoint(buttonCollider.transform.position);
                    if (Mathf.Abs(p.y)>.012f || Mathf.Abs(p.x)>width*.5f+.006f || Mathf.Abs(p.z)>.011f) return;
                    owner=this;
                    finger=buttonCollider;
                }
                if (!finger || !finger.gameObject.activeInHierarchy) { Release(); return; }
                p=transform.InverseTransformPoint(finger.transform.position);
                if (Mathf.Abs(p.y)>.018f || Mathf.Abs(p.z)>.023f || Mathf.Abs(p.x)>width*.5f+.035f) { Release(); return; }
                buttonCooldown=Time.time+.1f;
            }
            int value = Mathf.RoundToInt(Mathf.Clamp01(p.x/width+.5f)*steps);
            if (value == last) return;
            Draw(value);
            if (finger && steps<=50 && GorillaTagger.Instance)
                GorillaTagger.Instance.StartVibration(finger.transform.parent==GorillaTagger.Instance.leftHandTransform,.06f,.018f);
        }

        void Release()
        {
            Cancel();
            commit(last);
        }
        void Cancel()
        {
            if (Dragging) owner=null;
            finger=null;
            mouseCamera=null;
        }
        void OnDisable() => Cancel();

        internal static void WorldScale(Transform slot)
        {
            var text=slot.Find("Label").GetComponent<TextMeshPro>();
            float width=slot.GetComponent<BoxCollider>().size.x;
            text.enableAutoSizing=true;
            text.fontSizeMin=.05f;
            text.rectTransform.sizeDelta=new Vector2(width*.45f,.023f);
            text.transform.localPosition=new Vector3(-width*.24f,0,-.008f);
            Create(slot,width*.235f,0,width*.4f,Movement.worldScaleNames.Length-1,Movement.worldScaleCycle,
                i=>text.text="World Scale  "+Movement.worldScaleNames[i],
                i=>{ Movement.worldScaleCycle=i-1; Movement.ChangeWorldScale(); }).read=()=>Movement.worldScaleCycle;
        }

        static readonly int[] FlyOrder = {4,0,1,2,3};
        static readonly float[] Fly = {.5f,5,10,30,60}, Arms = {.75f,1.1f,1.25f,1.5f,2};
        internal static bool Setting(RebornLayout layout,int index,string name)
        {
            int steps;
            Func<int> current;
            Func<int,string> format;
            Action<int> apply;
            switch (name)
            {
                case "Change Fly Speed":
                    steps=4; current=()=>Array.IndexOf(FlyOrder,Movement.flySpeedCycle);
                    format=i=>Fly[i].ToString("0.#");
                    apply=i=>{ Movement.flySpeedCycle=FlyOrder[i]-1; Movement.ChangeFlySpeed(); };
                    break;
                case "Change World Scale":
                    steps=Movement.worldScaleNames.Length-1; current=()=>Movement.worldScaleCycle;
                    format=i=>Movement.worldScaleNames[i];
                    apply=i=>{ Movement.worldScaleCycle=i-1; Movement.ChangeWorldScale(); };
                    break;
                case "Change Arm Length":
                    steps=4; current=()=>Movement.longarmCycle;
                    format=i=>Arms[i].ToString("0.##");
                    apply=i=>{ Movement.longarmCycle=i-1; Movement.ChangeArmLength(); };
                    break;
                case "Change Timer Speed":
                    steps=49; current=()=>Movement.timerPowerIndex-1;
                    format=i=>((i+1)/10f).ToString("0.0")+"x";
                    apply=i=>{ Movement.timerPowerIndex=i; Movement.ChangeTimerSpeed(); };
                    break;
                case "Change Menu Scale":
                    steps=28; current=()=>Mathf.RoundToInt(menuScale*10)-2;
                    format=i=>((i+2)*10)+"%";
                    apply=i=>{ Settings.menuScaleIndex=i+1; Settings.ChangeMenuScale(); ReloadMenu(); };
                    break;
                case "Change Button Volume":
                    steps=10; current=()=>buttonClickVolume;
                    format=i=>(i*10)+"%";
                    apply=i=>{ buttonClickVolume=i-1; Settings.ChangeButtonVolume(true,true); };
                    break;
                default: return false;
            }
            var slot=layout.Row(index);
            slot.Root.GetComponent<BoxCollider>().enabled=false;
            slot.Face.SetActive(false);
            var t=slot.Label;
            t.font=activeFont; t.fontStyle=activeFontStyle;
            t.rectTransform.sizeDelta=new Vector2(.118f,.026f);
            t.transform.localPosition=new Vector3(-.076f,0,-.008f);
            t.alignment=TextAlignmentOptions.Left;
            t.AddComponent<iiMenu.Classes.Menu.UIColorChanger>().colors=textColors[1];
            FollowMenuSettings(t);
            Create(slot.Root.transform,.061f,0,.135f,steps,current(),i=>t.text=name.Substring(7)+"  "+format(i),apply).read=current;
            return true;
        }
    }
}
