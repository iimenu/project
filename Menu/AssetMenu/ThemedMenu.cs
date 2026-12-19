/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using System;
using iiMenu.Classes.Menu;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Menu
{
    internal sealed class ThemedMenu
    {
        internal const int Capacity = 6;
        static readonly RebornAsset Untitled = new RebornAsset("untitled.bundle", "Untitled");
        static readonly RebornAsset Hamburbur = new RebornAsset("hamburbur.bundle", "Hamburbur");
        static readonly RebornAsset Sakura = new RebornAsset("sakura.bundle", "Sakura");
        static readonly MaterialPropertyBlock Tint = new MaterialPropertyBlock();
        readonly Transform root;
        readonly Transform[] slots = new Transform[Capacity];
        readonly ThemeId theme = MenuTheme.Selected;
        readonly TextMeshPro page;
        readonly Renderer search;
        internal readonly GameObject Background;
        internal readonly int Category = Buttons.CurrentCategoryIndex;
        internal readonly bool Searching = Main.isSearching;
        internal int Count { get; private set; }
        internal int LastPage => Math.Max(0, (Count - 1) / Capacity);

        internal static bool UsesList(int category) =>
            MenuTheme.Selected != ThemeId.Original && Main.CurrentPrompt == null &&
            (Main.isSearching || (!Main.inTextInput && !RebornLayout.IsInspection(category) &&
            Buttons.categoryNames[category] != "Music Player"));

        internal static ThemedMenu Open(Transform parent)
        {
            if (!UsesList(Buttons.CurrentCategoryIndex)) return null;
            var asset = MenuTheme.Selected == ThemeId.Untitled ? Untitled :
                MenuTheme.Selected == ThemeId.Hamburbur ? Hamburbur : Sakura;
            var instance = asset.Create();
            if (!instance)
            {
                if (asset.Failed) RebornLayout.SelectAssetMenu(true);
                return null;
            }
            var carrier = new GameObject("Theme space").transform;
            try
            {
                carrier.SetParent(parent, true);
                var t = instance.transform;
                t.SetParent(carrier, false);
                t.localRotation = Quaternion.Euler(180, 90, 90);
                t.localPosition = Vector3.right * .05f;
                return new ThemedMenu(t);
            }
            catch (Exception ex)
            {
                asset.Fail(instance, ex);
                Object.Destroy(carrier.gameObject);
                RebornLayout.SelectAssetMenu(true);
                return null;
            }
        }

        internal static void Release()
        {
            Untitled.Release();
            Hamburbur.Release();
            Sakura.Release();
            if (lens) Object.Destroy(lens);
            lens = null;
        }

        static ButtonCollider Connect(Transform node, string action)
        {
            node.gameObject.layer = 2;
            var button = node.gameObject.AddComponent<ButtonCollider>();
            button.relatedText = action;
            return button;
        }

        Renderer Wire(string path, string action, bool show = true)
        {
            var node = root.Find(path);
            node.gameObject.SetActive(show);
            if (!show) return null;
            Connect(node, action);
            return node.Find("Face").GetComponent<Renderer>();
        }

        static Mesh lens;
        internal readonly TextMeshPro Title;
        internal static TMP_FontAsset HudFont;
        static ThemeId fontTheme;
        internal static TMP_FontAsset CurrentFont => fontTheme==MenuTheme.Selected && HudFont ? HudFont : Main.activeFont;
        static Mesh ring, disc;
        static Mesh Circle(bool filled)
        {
            if(filled ? disc : ring)return filled ? disc : ring;
            const int n=40;
            var vertices=new Vector3[2*n];
            var indices=new int[6*n];
            for(int i=0;i<n;i++)
            {
                float a=i*Mathf.PI*2/n;
                var v=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                int k=i*2,next=(k+2)%(2*n),j=i*6;
                vertices[k]=v;
                vertices[k+1]=filled?Vector3.zero:v*.78f;
                indices[j]=k;indices[j+1]=k+1;indices[j+2]=next;
                indices[j+3]=next;indices[j+4]=k+1;indices[j+5]=next+1;
            }
            var mesh=new Mesh {name="Toggle",vertices=vertices,triangles=indices};
            if(filled)disc=mesh;else ring=mesh;
            return mesh;
        }

        static void Lens(Transform parent, Material material, float x, float size, Color color)
        {
            if (!lens)
            {
                const int n = 32;
                var vertices = new Vector3[n * 2 + 4];
                var indices = new int[n * 6 + 6];
                for (int i = 0; i < n; ++i)
                {
                    float a = Mathf.PI * 2 * i / n;
                    var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    var center = new Vector3(-.09f, .09f, 0);
                    vertices[2*i] = center + dir * .4f;
                    vertices[2*i+1] = center + dir * .278f;
                    int k = 2*i, next = (k+2) % (2*n);
                    int j = 6*i;
                    indices[j] = k; indices[j+1] = k+1; indices[j+2] = next;
                    indices[j+3] = next; indices[j+4] = k+1; indices[j+5] = next+1;
                }
                int first = 2*n;
                vertices[first] = new Vector3(.105f,-.20f,0);
                vertices[first+1] = new Vector3(.39f,-.485f,0);
                vertices[first+2] = new Vector3(.485f,-.39f,0);
                vertices[first+3] = new Vector3(.20f,-.105f,0);
                Array.Copy(new[]{first,first+2,first+1, first,first+3,first+2},0,indices,n*6,6);
                lens = new Mesh { name = "Menu search lens", vertices = vertices, triangles = indices };
                lens.RecalculateBounds();
            }
            var icon = new GameObject("Lens").transform;
            icon.SetParent(parent,false);
            icon.localPosition = new Vector3(x,0,-.007f);
            icon.localScale = Vector3.one * size;
            icon.gameObject.AddComponent<MeshFilter>().sharedMesh = lens;
            var renderer = icon.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            ColorFace(renderer,color);
        }

        TextMeshPro Caption(Transform parent, string name, Vector3 pos, float width, float size, Color ink)
        {
            var text = Object.Instantiate(slots[0].Find("Label").GetComponent<TextMeshPro>(), parent, false);
            text.name = name;
            text.transform.localPosition = pos;
            text.rectTransform.sizeDelta = new Vector2(width, size * .15f);
            text.fontSize = text.fontSizeMax = size;
            text.fontSizeMin = .048f;
            text.enableAutoSizing = true;
            text.alignment = TextAlignmentOptions.Center;
            text.color = ink;
            text.text = "";
            return text;
        }

        Renderer SearchBar(float x,float y,float width,float height,float fontSize, Color fill, Color ink)
        {
            var bar = Object.Instantiate(slots[0], slots[0].parent, false);
            bar.name = "SearchBar";
            bar.localPosition = new Vector3(x,y,bar.localPosition.z);
            var box = bar.GetComponent<BoxCollider>();
            box.size = new Vector3(width,height,box.size.z);
            var face = bar.Find("Face");
            face.localScale = new Vector3(width,height,face.localScale.z);
            var surface = face.GetComponent<Renderer>();
            ColorFace(surface,fill);
            Connect(bar,"Search");
            if(theme == ThemeId.Untitled)
            {
                bar.Find("Description").gameObject.SetActive(false);
                bar.Find("Status").gameObject.SetActive(false);
            }
            var label = bar.Find("Label").GetComponent<TextMeshPro>();
            label.transform.localPosition = new Vector3(0,0,-.007f);
            label.rectTransform.sizeDelta = new Vector2(width - (Searching ? 1.75f : 1.2f)*height,height * .88f);
            if (!Searching) label.transform.localPosition += Vector3.right * (height * .28f);
            label.enableAutoSizing = true;
            label.fontSize = label.fontSizeMax = fontSize;
            label.fontSizeMin = .06f;
            label.alignment = TextAlignmentOptions.Left;
            label.color = ink;
            label.richText = false;
            label.text = Searching ? Main.keyboardInput + "|" : "Search...";
            Lens(bar,surface.sharedMaterial,(height-width)*.5f,height*.48f,ink);
            if (Searching)
            {
                Main.keyboardInputObject = label;
                var cancel = Caption(bar,"Close",new Vector3((width-height)*.5f,0,-.007f),height*.7f,fontSize,ink);
                cancel.text = "X";
            }
            return surface;
        }

        void Highlight(string path,bool active)
        {
            var face = root.Find(path+"/Face").GetComponent<Renderer>();
            ColorFace(face,active ? new Color32(252,86,229,255) : new Color32(255,137,180,255));
        }

        ThemedMenu(Transform t)
        {
            root = t;
            Background = t.Find("Background").gameObject;
            for (int i = 0; i < Capacity; ++i) slots[i] = t.Find("Content/Slot0" + (i + 1));
            var title = Title = t.Find("Header/Title").GetComponent<TextMeshPro>();
            title.gameObject.SetActive(!Main.hidetitle);
            var name = Buttons.CurrentCategoryName;
            bool home = name == "Main";
            bool find = Searching || !Main.disableSearchButton;
            Wire("Navigation/PreviousPage", "PreviousPage");
            Wire("Navigation/NextPage", "NextPage");
            if (theme != ThemeId.Sakura) Wire("Navigation/Disconnect", "Disconnect", !Main.disableDisconnectButton);
            switch (theme)
            {
                case ThemeId.Untitled:
                    title.text = Searching ? "iiReborn   <size=75%>-   Search</size>" :
                        home ? "iiReborn" : "iiReborn   <size=75%>-   " + name + "</size>";
                    title.enableAutoSizing = true;
                    title.fontSizeMin = .08f;
                    title.fontSizeMax = .17f;
                    page = t.Find("Header/Page").GetComponent<TextMeshPro>();
                    Main.fpsCount = t.Find("Header/FPS").GetComponent<TextMeshPro>();
                    Main.fpsCount.text = "";
                    for (int i=0;i<Capacity;i++)
                    {
                        var slot = slots[i];
                        slot.localPosition += Vector3.down * (.001f + .0037f*i);
                        var face = slot.Find("Face");
                        face.localScale = new Vector3(.29f,.054f,.004f);
                        slot.GetComponent<BoxCollider>().size = new Vector3(.29f,.054f,.007f);
                    }
                    if (find) search = SearchBar(0,-.208f,.29f,.036f,.136f,new Color32(22,22,22,255),new Color32(192,192,192,255));
                    break;
                case ThemeId.Hamburbur:
                    var tab = t.Find("Navigation/Return");
                    foreach (Transform mark in tab)
                        if (mark.name != "Face") mark.gameObject.SetActive(false);
                    search = Wire("Navigation/Return","Search",find);
                    if (search) Lens(tab,search.sharedMaterial,0,.021f,Color.white);
                    if (Searching)
                    {
                        title.gameObject.SetActive(false);
                        SearchBar(0,.170f,.269f,.042f,.23f,new Color32(12,14,33,255),Color.white);
                    }
                    page = Caption(t,"Page",new Vector3(.106f,.082f,-.012f),.044f,.121f,new Color32(185,190,224,255));
                    break;
                case ThemeId.Sakura:
                    title.text = Searching ? "SEARCH" : home ? "iiReborn" : name.ToUpperInvariant();
                    Wire("Navigation/Appearance", "Menu Settings");
                    Wire("Navigation/Settings", "Settings");
                    Wire("Shortcuts/Home", "Exit Settings");
                    Wire("Shortcuts/Favorites", "Favorite Mods");
                    Wire("Shortcuts/Enabled", "Enabled Mods");
                    Wire("Shortcuts/Players", "Players");
                    Wire("Shortcuts/Music", "Music Player");
                    Highlight("Shortcuts/Home",home && !Searching);
                    Highlight("Shortcuts/Favorites",name=="Favorite Mods" && !Searching);
                    Highlight("Shortcuts/Enabled",name=="Enabled Mods" && !Searching);
                    Highlight("Shortcuts/Players",name=="Players" && !Searching);
                    Highlight("Shortcuts/Music",name=="Music Player" && !Searching);
                    Highlight("Navigation/Settings",name=="Settings" && !Searching);
                    Highlight("Navigation/Appearance",name=="Menu Settings" && !Searching);
                    if (find) search = SearchBar(.018f,.168f,.117f,.034f,.134f,new Color32(61,30,50,255),new Color32(255,189,219,255));
                    page = Caption(t,"Page",new Vector3(.104f,.168f,-.014f),.043f,.133f,new Color32(255,163,207,255));
                    break;
            }
            fontTheme=theme;
            HudFont=slots[0].Find("Label").GetComponent<TextMeshPro>().font;
            title.richText=true;
            if(Main.doCustomName && !Searching)title.text=Main.customMenuName;
            title.text=Main.FollowMenuSettings(title.text,false);
            foreach (var slot in slots) slot.gameObject.SetActive(false);
            if (Main.hideTextOnCamera)
                foreach (var text in root.GetComponentsInChildren<TMP_Text>(true)) text.gameObject.layer = 19;
        }

        internal void Arrange(int count)
        {
            Count = count;
            Main.pageOffset = 0;
            Main.pageNumber = Mathf.Clamp(Main.pageNumber, 0, LastPage);
            UpdatePage();
            if (count == 0)
            {
                var empty = Caption(root,"Empty",new Vector3(0,0,-.018f),.23f,.17f,Color.white);
                empty.text = Searching ? "No results" : "No entries";
            }
            int visible = Math.Min(Capacity, Math.Max(0, count - Main.pageNumber * Capacity));
            if (Main.joystickMenu)
            {
                Main.joystickButtonSelected = Mathf.Clamp(Main.joystickButtonSelected, 0,
                    Math.Max(0, visible - (Main.joystickMenuSearching ? 0 : 1)));
                if (Main.joystickMenuSearching && Main.joystickButtonSelected == visible)
                {
                    Main.joystickSelectedButton = "Search";
                    if (search) ColorFace(search, Color.red);
                }
            }
        }

        internal void UpdatePage()
        {
            if (!page) return;
            var prefix = theme == ThemeId.Untitled ? "page " : "";
            page.text = Main.noPageNumber ? "" : $"{prefix}{Main.pageNumber + 1}/{LastPage + 1}";
        }

        static void ColorFace(Renderer renderer, Color color)
        {
            Tint.SetColor("_Color", color);
            Tint.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(Tint);
        }

        internal sealed class Row
        {
            internal readonly TextMeshPro Label;
            internal readonly TMP_FontAsset Font;
            internal readonly Renderer Face;
            internal readonly ButtonCollider Input;
            readonly MeshFilter indicator;
            readonly TextMeshPro description, status;
            readonly ThemeId theme;
            readonly bool selected;
            readonly Color off;
            readonly bool steps;

            internal Row(Transform t, ThemeId theme, ButtonInfo method, int index)
            {
                this.theme = theme;
                t.gameObject.SetActive(true);
                Label = t.Find("Label").GetComponent<TextMeshPro>();
                Font = Label.font;
                Face = t.Find("Face").GetComponent<Renderer>();
                off = Face.sharedMaterial.color;
                selected = Main.joystickMenu && index == Main.joystickButtonSelected;
                if (selected) Main.joystickSelectedButton = method.buttonText;
                if (theme == ThemeId.Untitled)
                {
                    description = t.Find("Description").GetComponent<TextMeshPro>();
                    status = t.Find("Status").GetComponent<TextMeshPro>();
                    if(method.isTogglable && !method.label && !method.incremental)
                    {
                        var dot=new GameObject("Toggle"){layer=2};
                        dot.transform.SetParent(t,false);
                        dot.transform.localPosition=new Vector3(.122f,0,-.007f);
                        dot.transform.localScale=Vector3.one*.007f;
                        indicator=dot.AddComponent<MeshFilter>();
                        var surface=dot.AddComponent<MeshRenderer>();
                        surface.sharedMaterial=Face.sharedMaterial;
                        ColorFace(surface,Color.white);
                    }
                }
                var box = t.GetComponent<BoxCollider>();
                box.enabled = !method.label;
                if (!method.label) Input = Connect(t, method.buttonText);
                steps = method.incremental && (Main.incrementalButtons || method.buttonText == MenuTheme.Key) && !method.label;
                if (steps)
                {
                    Vector3 full = box.size;
                    bool selector = method.buttonText == MenuTheme.Key;
                    box.size = new Vector3(full.x * .70f, full.y, full.z);
                    Label.rectTransform.sizeDelta = new Vector2(full.x * .67f, full.y * .87f);
                    Label.transform.localPosition = Vector3.forward * Label.transform.localPosition.z;
                    Label.alignment = TextAlignmentOptions.Center;
                    foreach (int sign in new[]{-1,1})
                    {
                        var edge = new GameObject(sign < 0 ? "Previous" : "Next").transform;
                        edge.SetParent(t, false);
                        edge.localPosition = Vector3.right * (sign * full.x * .425f);
                        var hit = edge.gameObject.AddComponent<BoxCollider>();
                        hit.isTrigger = true;
                        hit.size = new Vector3(full.x * .15f, full.y, full.z);
                        var input = Connect(edge, method.buttonText);
                        input.incremental = true;
                        input.positive = sign > 0;
                        var arrow = Object.Instantiate(Label, edge, false);
                        arrow.rectTransform.sizeDelta = new Vector2(full.x * .12f, full.y * .84f);
                        arrow.text = selector ? (sign < 0 ? "-" : "+") : (sign < 0 ? "<" : ">");
                    }
                }
                Label.enableAutoSizing = true;
                Label.fontSizeMax = theme == ThemeId.Hamburbur ? .232f : Label.fontSize;
                if (theme == ThemeId.Hamburbur) Label.fontSize = .232f;
                Label.fontSizeMin = .05f;
                Label.overflowMode = TextOverflowModes.Truncate;
            }

            internal void Refresh(ButtonInfo method)
            {
                bool on = method.isTogglable && method.enabled;
                if (status)
                {
                    bool detail = !steps && method.isTogglable && !method.label;
                    description.text = detail ? Main.RowDescription(method) : "";
                    if(indicator)indicator.sharedMesh=Circle(on);
                    status.text = steps || method.label || detail ? "" :
                        method.buttonText.StartsWith("Exit ", StringComparison.Ordinal) ? "<" : ">";
                    status.fontSize = detail ? .084f : .14f;
                    status.color = !detail ? (Color32)Color.white : on ? new Color32(161,223,148,255) : new Color32(158,158,158,255);
                    if (!steps) Label.transform.localPosition = new Vector3(-.011f, detail ? .011f : 0, -.003f);
                }
                Color tint = off;
                if (theme == ThemeId.Sakura)
                    tint = (method.isTogglable && !on) || method.buttonText.StartsWith("Exit ", StringComparison.Ordinal)
                        ? new Color32(152,137,224,255) : new Color32(252,86,229,255);
                else if (on) tint = theme == ThemeId.Untitled ? new Color32(62,62,62,255) : new Color32(53,66,145,255);
                ColorFace(Face, selected ? (Color)new Color32(176,50,70,255) : tint);
            }
        }

        internal Transform SliderSlot(int index)
        {
            var slot=slots[index];
            slot.gameObject.SetActive(true);
            slot.GetComponent<BoxCollider>().enabled=false;
            if(theme==ThemeId.Untitled)
            {
                slot.Find("Description").gameObject.SetActive(false);
                slot.Find("Status").gameObject.SetActive(false);
            }
            return slot;
        }

        internal Row Bind(int index, ButtonInfo method) => new Row(slots[index], theme, method, index);
    }
}
