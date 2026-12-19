using System;
using System.Collections.Generic;
using System.IO;
using iiMenu.Managers;
using iiMenu.Mods;
using iiMenu.Classes.Menu;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Menu
{
    internal sealed class RebornAsset
    {
        static readonly Dictionary<string, Shader> GameShaders = new Dictionary<string, Shader>();
        readonly string resource, key, filePath;
        AssetBundle bundle;
        GameObject prefab;
        bool failed, loading;
        float retryAt;
        internal bool Failed => failed;

        internal RebornAsset(string resource, string key, string filePath = null)
        {
            this.resource = resource;
            this.key = key;
            this.filePath = filePath ?? (MenuBundleDownloads.IsRemote(resource) ? MenuBundleDownloads.PathFor(resource) : null);
        }

        internal GameObject Create()
        {
            if (failed || loading || Time.unscaledTime < retryAt) return null;
            try
            {
                if (!prefab)
                {
                    if (!string.IsNullOrEmpty(filePath))
                    {
                        if (MenuBundleDownloads.IsRemote(resource) && !MenuBundleDownloads.IsValid(resource, filePath))
                        {
                            loading = true;
                            MenuBundleDownloads.Request(resource, success =>
                            {
                                loading = false;
                                if (!success) retryAt = Time.unscaledTime + 10f;
                                else if (resource != "iireborn_gun" && Plugin.MenuReady) Main.ReloadMenu();
                            });
                            return null;
                        }
                        if (!File.Exists(filePath)) return null;
                        bundle = AssetBundle.LoadFromFile(Path.GetFullPath(filePath));
                    }
                    else
                    {
                        using var stream = typeof(RebornAsset).Assembly.GetManifestResourceStream("iiMenu.Resources.Bundles." + resource);
                        if (stream == null) throw new InvalidOperationException("Missing embedded resource " + resource);
                        var bytes = new byte[checked((int)stream.Length)];
                        int offset = 0;
                        while (offset < bytes.Length)
                        {
                            int n = stream.Read(bytes, offset, bytes.Length - offset);
                            if (n == 0) throw new EndOfStreamException();
                            offset += n;
                        }
                        bundle = AssetBundle.LoadFromMemory(bytes);
                    }
                    if (!bundle) throw new InvalidDataException("Cannot load bundle " + resource);
                    prefab = bundle.LoadAsset<GameObject>(key);
                    if (!prefab) throw new InvalidOperationException("Cannot load " + key);
                    RemapBundleShaders(prefab);
                    foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
                    {
                        var material = renderer.sharedMaterial;
                        if (!material || !material.shader || !material.shader.isSupported ||
                            material.shader.name == "Hidden/InternalErrorShader")
                            throw new InvalidOperationException("Unsupported material on " + renderer.name);
                    }
                }
                GameObject instance = Object.Instantiate(prefab);
                foreach (Transform node in instance.GetComponentsInChildren<Transform>(true))
                    node.gameObject.layer = 2;
                foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
                    renderer.allowOcclusionWhenDynamic = false;
                return instance;
            }
            catch (Exception ex)
            {
                Fail(null, ex);
                return null;
            }
        }

        static void RemapBundleShaders(GameObject root)
        {
            var seen = new HashSet<Material>();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.sharedMaterials)
                    Remap(material);
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                Remap(text.fontSharedMaterial);
                if (text.font) Remap(text.font.material);
            }

            void Remap(Material material)
            {
                if (!material || !material.shader || !seen.Add(material)) return;
                string original = material.shader.name;
                bool panel = original == "Reborn/Menu" || original == "Untitled/Flat" ||
                    original == "Hamburbur/Flat" || original == "Sakura/Flat" || original == "Sakura/Icon";
                Texture image = panel && material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
                Color tint = panel ? material.GetColor("_Color") : Color.white;
                string target = panel ? (image ? "Sprites/Default" : "Universal Render Pipeline/Unlit") : original;
                Shader shader;
                if (original.StartsWith("TextMeshPro/", StringComparison.Ordinal) && material.HasProperty("_GradientScale")
                    && Main.LiberationSans && Main.LiberationSans.material)
                    shader = Main.LiberationSans.material.shader;
                else if (!GameShaders.TryGetValue(target, out shader) || !shader)
                    GameShaders[target] = shader = Shader.Find(target);

                if (panel && (!shader || !shader.isSupported))
                    shader = Shader.Find("UI/Default");
                if (!shader || !shader.isSupported)
                {
                    if (panel) throw new InvalidOperationException("Missing VR menu shader for " + original);
                    return;
                }
                if (shader == material.shader) return;
                int queue = material.renderQueue;
                material.shader = shader;
                if (panel)
                {
                    material.color = tint;
                    if (image) material.mainTexture = image;
                }
                if (queue >= 0) material.renderQueue = queue;
            }
        }

        internal void Fail(GameObject instance, Exception ex)
        {
            if (instance) { instance.SetActive(false); Object.Destroy(instance); }
            failed = true;
            LogManager.LogError(key + " disabled, using original visuals: " + ex.Message);
        }

        internal void Release()
        {
            prefab = null;
            if (bundle) bundle.Unload(true);
            bundle = null;
            failed = false;
        }
    }

    internal static class RebornGun
    {
        static readonly RebornAsset Asset = new RebornAsset("iireborn_gun", "iiRebornGun");
        static GameObject model;
        static Transform grip, muzzle;
        internal static bool PointerOnly;

        internal static void Hide()
        {
            if (model && model.activeSelf) model.SetActive(false);
        }

        internal static Vector3 Pose(Vector3 gripCenter, Vector3 up, Vector3 end, float scale, Vector3 fallback)
        {
            if (PointerOnly) { Hide(); return fallback; }
            if (!model)
            {
                model = Asset.Create();
                if (!model) return fallback;
                grip = model.transform.Find("GripPoint");
                muzzle = model.transform.Find("MuzzlePoint");
                if (!grip || !muzzle)
                {
                    Asset.Fail(model, new InvalidOperationException("Missing attachment points"));
                    model = null;
                    return fallback;
                }
            }
            Vector3 aim = end - gripCenter;
            if (aim.sqrMagnitude < .000001f) { Hide(); return fallback; }
            if (Vector3.Cross(aim.normalized, up).sqrMagnitude < .0001f)
                up = Mathf.Abs(aim.normalized.y) < .99f ? Vector3.up : Vector3.forward;
            Quaternion rotation = Quaternion.LookRotation(aim, up);
            const float GunFitScale = 1.22f;
            float gunScale = scale * GunFitScale;
            Vector3 barrel = (muzzle.localPosition - grip.localPosition) * gunScale;
            float forwardSquared = aim.sqrMagnitude - barrel.x * barrel.x - barrel.y * barrel.y;
            if (forwardSquared <= barrel.z * barrel.z) { Hide(); return fallback; }
            Vector3 localAim = new Vector3(barrel.x, barrel.y, Mathf.Sqrt(forwardSquared));
            rotation *= Quaternion.FromToRotation(localAim, Vector3.forward);
            model.transform.localScale = Vector3.one * gunScale;
            model.transform.SetPositionAndRotation(gripCenter - rotation * (grip.localPosition * gunScale), rotation);
            if (!model.activeSelf) model.SetActive(true);
            return muzzle.position;
        }

        internal static void Release()
        {
            Hide();
            if (model) Object.Destroy(model);
            model = null;
            grip = muzzle = null;
            Asset.Release();
        }
    }

    internal sealed class RebornLayout
    {
        static readonly RebornAsset Asset = new RebornAsset("rebornmenu.bundle", "RebornMenu");
        internal const string AssetSwitch = "Switch to Asset Menu";
        internal const string GameObjectSwitch = "Switch to GameObject Menu";
        internal static bool Legacy = true;

        internal static void SelectAssetMenu(bool useAsset, ThemeId theme = ThemeId.Original)
        {
            Legacy = !useAsset;
            MenuTheme.Set(theme);
            var button = Buttons.GetIndex(AssetSwitch);
            button.enabled = useAsset;
            button.overlapText = useAsset ? GameObjectSwitch : AssetSwitch;
        }
        internal static void Release() => Asset.Release();

        internal sealed class Slot
        {
            internal readonly GameObject Root, Face;
            internal readonly TextMeshPro Label;

            internal Slot(Transform t, bool icon = false)
            {
                Root = t.gameObject;
                Face = t.Find("Face").gameObject;
                if (!t.GetComponent<BoxCollider>() || !Face.GetComponent<Renderer>())
                    throw new InvalidOperationException("Invalid slot " + t.name);
                Root.layer = Face.layer = 2;
                if (!icon)
                {
                    Label = t.Find("Label").GetComponent<TextMeshPro>();
                    if (!Label) throw new InvalidOperationException("Missing slot label");
                }
                Root.SetActive(false);
            }

            internal Slot Show()
            {
                Root.SetActive(true);
                return this;
            }
        }

        internal readonly GameObject Background;
        internal readonly TextMeshPro Title, Fps;
        internal readonly Slot Previous, Next, Search, Return, Disconnect;
        Slot[] rows = new Slot[6];
        internal static bool SingleColumn;
        internal const int Capacity = 14;
        internal bool Grid { get; private set; }
        internal int Count, Limit;
        internal Transform Template => rows[0].Root.transform;
        internal bool Inspecting => IsInspection(Category);
        internal static bool IsInspection(int category) =>
            Settings.InspectionButtons != null && ReferenceEquals(Buttons.buttons[category], Settings.InspectionButtons);
        internal static int IntroPages(int category) => !Main.pageScrolling &&
            (IsInspection(category) || (!Main.joystickMenu && Buttons.categoryNames[category] == "Room Mods")) ? 1 : 0;
        internal int Intro => Searching ? 0 : IntroPages(Category);
        internal void RoomArrows()
        {
            Place(Previous,0,0);
            Place(Next,1,0);
            Previous.Root.transform.localPosition += Vector3.down*.2711f;
            Next.Root.transform.localPosition += Vector3.down*.2711f;
        }
        internal readonly int Category = Buttons.CurrentCategoryIndex;
        internal readonly bool Searching = Main.isSearching;

        internal static bool Eligible(string category, bool search, bool playerActions, int entries)
        {
            if (SingleColumn || Main.pageScrolling) return false;
            if (!search && category == "Players") return entries > 0 && Buttons.buttons[Buttons.GetCategory("Players")].Length > 1 && Buttons.buttons[Buttons.GetCategory("Players")][1].buttonText.StartsWith("PlayerButton", StringComparison.Ordinal);
            if (entries <= 10) return false;
            if (search || playerActions) return true;
            switch (category)
            {
                case "Room Mods": case "Important Mods": case "Safety Mods":
                case "Movement Mods": case "Advantage Mods": case "Visual Mods":
                case "Fun Mods": case "Fortnite Emotes": case "Sound Mods":
                case "Projectile Mods": case "Master Mods": case "Overpowered Mods":
                case "Favorite Mods": case "Enabled Mods": case "Experimental Mods":
                case "Detected Mods": case "Competitive":
                case "Soundboard": case "MyInstants": case "Mod List":
                    return true;
                default: return false;
            }
        }

        static void Place(Slot slot, int column, int row)
        {
            slot.Root.transform.localPosition = new Vector3(column == 0 ? -.0695f : .0695f,
                .1071f - row * .03825f, -.006f);
            slot.Face.transform.localScale = slot.Root.GetComponent<BoxCollider>().size =
                new Vector3(.131f, .0306f, .009f);
            slot.Label.rectTransform.sizeDelta = new Vector2(.121f, .026f);
        }

        internal static int PageCapacity(bool grid) => grid ? Capacity : 6;

        internal void SearchField()
        {
            var field = Search.Root.transform;
            field.localPosition = new Vector3(-.036f, -.22185f, -.006f);
            field.GetComponent<BoxCollider>().size = Search.Face.transform.localScale = new Vector3(.205f, .0306f, .009f);
            field.Find("Lens").localPosition = new Vector3(-.086f, 0, -.008f);
            var text = Object.Instantiate(Title, field, false);
            text.gameObject.SetActive(true);
            text.name = "Query";
            text.transform.localPosition = new Vector3(.013f, 0, -.009f);
            text.rectTransform.sizeDelta = new Vector2(.16f, .026f);
            text.alignment = TextAlignmentOptions.Left;
            text.font = Main.activeFont;
            text.enableAutoSizing = true;
            text.fontSizeMax = .195f;
            text.fontSizeMin = .06f;
            text.richText = false;
            text.text = Searching ? Main.keyboardInput + "|" : "Search...";
            if (!text.GetComponent<UIColorChanger>()) text.gameObject.AddComponent<UIColorChanger>().colors = Main.textColors[1];
            if (Searching) Main.keyboardInputObject = text;
        }

        internal void Arrange(int count, bool grid)
        {
            Count = count;
            Grid = grid;
            Limit = PageCapacity(grid);
            if (!grid) return;
            Place(Previous, 0, Capacity / 2);
            Place(Next, 1, Capacity / 2);
            Array.Resize(ref rows, Math.Min(count, Limit));
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] == null)
                {
                    var template = rows[0].Root.transform;
                    rows[i] = new Slot(Object.Instantiate(template, template.parent, false));
                }
                Place(rows[i], i % 2, i / 2);
            }
        }

        internal static void AddStepper(Slot slot, ButtonInfo method, bool positive, int index)
        {
            var t = Object.Instantiate(slot.Root.transform, slot.Root.transform.parent, false);
            var part = new Slot(t).Show();
            t.localPosition += Vector3.right * (positive ? .052f : -.052f);
            part.Face.transform.localScale = t.GetComponent<BoxCollider>().size = new Vector3(.027f,.0306f,.009f);
            part.Label.rectTransform.sizeDelta = new Vector2(.024f,.026f);
            part.Label.text = positive ? "+" : "-";
            part.Label.font = Main.activeFont;
            part.Label.fontStyle = Main.activeFontStyle;
            part.Label.alignment = TextAlignmentOptions.Center;
            part.Label.enableAutoSizing = true;
            part.Label.fontSizeMin = 0;
            part.Label.fontSize = 1;
            part.Label.AddComponent<UIColorChanger>().colors = Main.textColors[method.enabled ? 2 : 1];
            Main.FollowMenuSettings(part.Label);
            if (Main.lastClickedName == method.buttonText + part.Label.text)
                CoroutineManager.instance.StartCoroutine(Main.ButtonClick(index, part.Face.GetComponent<Renderer>()));
            else
                part.Face.AddComponent<ColorChanger>().colors = Main.buttonColors[method.enabled ? 1 : 0];
            Main.FollowMenuSettings(part.Face, !method.enabled);
            var input = part.Root.AddComponent<ButtonCollider>();
            input.relatedText = method.buttonText;
            input.incremental = true;
            input.positive = positive;
        }

        RebornLayout(Transform root)
        {
            Background = root.Find("Background").gameObject;
            Title = root.Find("Header/Title").GetComponent<TextMeshPro>();
            Fps = root.Find("Header/FPS").GetComponent<TextMeshPro>();
            Title.gameObject.SetActive(!Main.hidetitle && !Main.NoticePending);
            Fps.gameObject.SetActive(!Main.disableFpsCounter && !Main.NoticePending);
            root.Find("Back").gameObject.SetActive(false);
            Previous = new Slot(root.Find("Navigation/PreviousPage"));
            Next = new Slot(root.Find("Navigation/NextPage"));
            Disconnect = new Slot(root.Find("Navigation/Disconnect"));
            Search = new Slot(root.Find("Navigation/Search"), true);
            Return = new Slot(root.Find("Navigation/Return"), true);
            for (int i = 0; i < rows.Length; i++)
                rows[i] = new Slot(root.Find("Content/Slot0" + (i + 1)));
        }

        internal Slot Row(int index) => index >= 0 && index < rows.Length ? rows[index].Show() : null;

        internal static bool Compatible()
        {
            return !(Legacy || !Main.thinMenu || Main.PageSize != 6 || Main.buttonOffset != 2 ||
                Main.pageButtonType != 1 || Main.longmenu || Main.checkMode || Main.shouldRound ||
                Main.shouldOutline || Main.innerOutline || Main.annoyingMode || Main.themeType == 7 || Main.themeType == 34 ||
                Main.hideTextOnCamera || Main.NoAutoSizeText || (Main.inTextInput && !Main.isSearching) || (Main.CurrentPrompt != null && !Main.NoticePending) ||
                (Buttons.CurrentCategoryName == "Music Player" && (Main.joystickMenu || Main.pageScrolling)) || Asset.Failed);
        }

        internal static RebornLayout TryOpen(Transform parent)
        {
            if (!Compatible()) return null;
            var instance = Asset.Create();
            if (!instance) return null;
            try
            {
                var carrier = new GameObject("Layout space").transform;
                carrier.SetParent(parent, true);
                var t = instance.transform;
                t.SetParent(carrier, false);
                t.localRotation = Quaternion.Euler(180, 90, 90);
                t.localPosition = Vector3.right * .05f;
                return new RebornLayout(t);
            }
            catch (Exception ex)
            {
                Asset.Fail(instance, ex);
                return null;
            }
        }
    }
}
