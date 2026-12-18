using System.Linq;
using iiMenu.Classes.Menu;
using iiMenu.Extensions;
using iiMenu.Menu;
using UnityEngine;
using UnityEngine.UI;
using static iiMenu.Menu.Main;

namespace iiMenu.Managers
{
    public static class KeyboardSettings
    {
        public static int ThemeIndex = Mathf.Clamp(PlayerPrefs.GetInt("iiReborn_KbTheme", 0), 0, 5);
        public static int AlphaIndex = Mathf.Clamp(PlayerPrefs.GetInt("iiReborn_KbAlpha", 0), 0, 3);
        public static bool Outline = PlayerPrefs.GetInt("iiReborn_KbOutline", 1) == 1;
        public static int ScaleIndex = Mathf.Clamp(PlayerPrefs.GetInt("iiReborn_KbScale", 2), 0, 5);
        public static int HeightIndex = Mathf.Clamp(PlayerPrefs.GetInt("iiReborn_KbHeight", 2), 0, 4);
        public static int DistanceIndex = Mathf.Clamp(PlayerPrefs.GetInt("iiReborn_KbDistance", 1), 0, 3);
        public static int SoundIndex = Mathf.Clamp(PlayerPrefs.GetInt("iiReborn_KbSound", 0), 0, 5);
        public static int HapticIndex = Mathf.Clamp(PlayerPrefs.GetInt("iiReborn_KbHaptic", 0), 0, 3);
        public static bool KeyAnimation = PlayerPrefs.GetInt("iiReborn_KbAnim", 1) == 1;
        public static bool PreviewActive;

        private static readonly string[] ThemeNames = { "Follow Menu", "Midnight", "Neon Cyan", "Sakura", "Gold", "Minimal Dark" };
        private static readonly float[] AlphaValues = { 1f, 0.8f, 0.6f, 0.4f };
        private static readonly string[] AlphaNames = { "100%", "80%", "60%", "40%" };
        private static readonly float[] ScaleValues = { 0.7f, 0.85f, 1.0f, 1.15f, 1.3f, 1.5f };
        private static readonly float[] HeightValues = { -0.3f, -0.15f, 0f, 0.15f, 0.3f };
        private static readonly float[] DistanceValues = { -0.2f, 0f, 0.2f, 0.4f };
        private static readonly string[] SoundNames = { "Tap", "Click", "Wood", "Metal", "Pop", "Silent" };
        private static readonly int[] SoundIds = { 66, 67, 8, 18, 84, -1 };
        private static readonly string[] HapticNames = { "Normal", "Strong", "Light", "Off" };
        private static readonly float[] HapticMultipliers = { 1f, 1.8f, 0.45f, 0f };
        private static Shader originalBgShader;
        private static Shader originalKeyShader;

        public static float CurrentScale => ScaleValues[ScaleIndex];
        public static float CurrentAlpha => AlphaValues[AlphaIndex];
        public static int CurrentSoundId => SoundIds[SoundIndex];
        public static float CurrentHaptic => HapticMultipliers[HapticIndex];

        public static void EnterMenu()
        {
            Buttons.CurrentCategoryName = "Keyboard Settings";
            SyncLabels();
        }

        public static void CycleTheme(bool inc)
        {
            ThemeIndex = (ThemeIndex + (inc ? 1 : ThemeNames.Length - 1)) % ThemeNames.Length;
            Save();
            ApplyLive();
        }

        public static void CycleAlpha(bool inc)
        {
            AlphaIndex = (AlphaIndex + (inc ? 1 : AlphaNames.Length - 1)) % AlphaNames.Length;
            Save();
            ApplyLive();
        }

        public static void SetOutline(bool enabled)
        {
            Outline = enabled;
            Save();
            ApplyLive();
        }

        public static void CycleScale(bool inc)
        {
            ScaleIndex = Mathf.Clamp(ScaleIndex + (inc ? 1 : -1), 0, ScaleValues.Length - 1);
            Save();
            ApplyLive();
        }

        public static void CycleHeight(bool inc)
        {
            HeightIndex = Mathf.Clamp(HeightIndex + (inc ? 1 : -1), 0, HeightValues.Length - 1);
            Save();
            ApplyLive();
        }

        public static void CycleDistance(bool inc)
        {
            DistanceIndex = Mathf.Clamp(DistanceIndex + (inc ? 1 : -1), 0, DistanceValues.Length - 1);
            Save();
            ApplyLive();
        }

        public static void SetPreview(bool enabled)
        {
            PreviewActive = enabled;
            if (enabled)
                Mods.Settings.SpawnKeyboardObject();
            else
                Mods.Settings.DestroyKeyboard();
        }

        public static void CycleSound(bool inc)
        {
            SoundIndex = (SoundIndex + (inc ? 1 : SoundNames.Length - 1)) % SoundNames.Length;
            Save();
        }

        public static void CycleHaptic(bool inc)
        {
            HapticIndex = (HapticIndex + (inc ? 1 : HapticNames.Length - 1)) % HapticNames.Length;
            Save();
        }

        public static void SetKeyAnimation(bool enabled)
        {
            KeyAnimation = enabled;
            Save();
        }

        public static void ResetAll()
        {
            ThemeIndex = 0;
            AlphaIndex = 0;
            Outline = true;
            ScaleIndex = 2;
            HeightIndex = 2;
            DistanceIndex = 1;
            SoundIndex = 0;
            HapticIndex = 0;
            KeyAnimation = true;
            Save();
            ApplyLive();
        }

        private static void Save()
        {
            PlayerPrefs.SetInt("iiReborn_KbTheme", ThemeIndex);
            PlayerPrefs.SetInt("iiReborn_KbAlpha", AlphaIndex);
            PlayerPrefs.SetInt("iiReborn_KbOutline", Outline ? 1 : 0);
            PlayerPrefs.SetInt("iiReborn_KbScale", ScaleIndex);
            PlayerPrefs.SetInt("iiReborn_KbHeight", HeightIndex);
            PlayerPrefs.SetInt("iiReborn_KbDistance", DistanceIndex);
            PlayerPrefs.SetInt("iiReborn_KbSound", SoundIndex);
            PlayerPrefs.SetInt("iiReborn_KbHaptic", HapticIndex);
            PlayerPrefs.SetInt("iiReborn_KbAnim", KeyAnimation ? 1 : 0);
            PlayerPrefs.Save();
            SyncLabels();
        }

        public static void SyncLabels()
        {
            try
            {
                SetOverlap("Keyboard Theme", ThemeNames[ThemeIndex]);
                SetOverlap("Keyboard Transparency", AlphaNames[AlphaIndex]);
                SetOverlap("Keyboard Scale", $"{CurrentScale:0.00}x");
                SetOverlap("Keyboard Height", $"{HeightValues[HeightIndex]:+0.00;-0.00;0.00}m");
                SetOverlap("Keyboard Distance", $"{DistanceValues[DistanceIndex]:+0.00;-0.00;0.00}m");
                SetOverlap("Keyboard Sound", SoundNames[SoundIndex]);
                SetOverlap("Keyboard Haptics", HapticNames[HapticIndex]);

                ButtonInfo outlineBtn = Buttons.GetIndex("Keyboard Outline");
                if (outlineBtn != null) outlineBtn.enabled = Outline;
                ButtonInfo animBtn = Buttons.GetIndex("Keyboard Key Animation");
                if (animBtn != null) animBtn.enabled = KeyAnimation;
            }
            catch { }
        }

        private static void SetOverlap(string buttonName, string value)
        {
            ButtonInfo btn = Buttons.GetIndex(buttonName);
            if (btn != null)
                btn.overlapText = $"{buttonName} <color=grey>[</color><color=green>{value}</color><color=grey>]</color>";
        }

        private static ExtGradient MakeSolid(Color32 color) =>
            new ExtGradient { colors = ExtGradient.GetSolidGradient(color) };

        private static ExtGradient GetThemeBackground()
        {
            switch (ThemeIndex)
            {
                case 1: return MakeSolid(new Color32(18, 22, 38, 255));
                case 2: return MakeSolid(new Color32(10, 30, 42, 255));
                case 3: return MakeSolid(new Color32(45, 22, 38, 255));
                case 4: return MakeSolid(new Color32(40, 32, 12, 255));
                case 5: return MakeSolid(new Color32(20, 20, 20, 255));
                default: return backgroundColor;
            }
        }

        private static ExtGradient GetThemeKeys()
        {
            switch (ThemeIndex)
            {
                case 1: return MakeSolid(new Color32(36, 48, 84, 255));
                case 2: return MakeSolid(new Color32(0, 145, 175, 255));
                case 3: return MakeSolid(new Color32(185, 85, 135, 255));
                case 4: return MakeSolid(new Color32(175, 130, 25, 255));
                case 5: return MakeSolid(new Color32(48, 48, 48, 255));
                default: return buttonColors[0];
            }
        }

        private static ExtGradient WithAlpha(ExtGradient grad, float alpha)
        {
            if (grad == null || grad.colors == null) return grad;
            byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f);
            var keys = new GradientColorKey[grad.colors.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                Color c = grad.colors[i].color;
                c.a = a / 255f;
                keys[i] = new GradientColorKey(c, grad.colors[i].time);
            }
            return new ExtGradient { colors = keys };
        }

        public static void ApplyToKeyboard(GameObject kb)
        {
            if (kb == null) return;

            float alpha = CurrentAlpha;
            bool transparent = alpha < 0.99f;
            Shader transShader = transparent ? (Shader.Find("Sprites/Default") ?? Shader.Find("GUI/Text Shader")) : null;

            Transform bg = kb.transform.Find("Background");
            if (bg != null)
            {
                Renderer bgR = bg.GetComponent<Renderer>();
                if (bgR != null && bgR.material != null)
                {
                    if (originalBgShader == null) originalBgShader = bgR.material.shader;
                    bgR.material.shader = transparent && transShader != null ? transShader : (originalBgShader ?? bgR.material.shader);
                    bgR.material.renderQueue = transparent ? 3000 : -1;
                }
                ColorChanger bgCc = bg.gameObject.GetComponent<ColorChanger>() ?? bg.gameObject.AddComponent<ColorChanger>();
                bgCc.colors = WithAlpha(GetThemeBackground(), alpha);
                if (Outline && shouldOutline)
                    OutlineObject(bg.gameObject, true);
            }

            Transform sep = kb.transform.Find("Seperate");
            Transform def = kb.transform.Find("Keys/default");
            if (sep != null || def != null)
            {
                var keyObjs = (sep != null ? sep.Children().Select(t => t.gameObject) : Enumerable.Empty<GameObject>())
                    .Concat(def != null ? new[] { def.gameObject } : Enumerable.Empty<GameObject>());
                ExtGradient keyColors = WithAlpha(GetThemeKeys(), alpha);
                foreach (GameObject k in keyObjs)
                {
                    Renderer kR = k.GetComponent<Renderer>();
                    if (kR != null && kR.material != null)
                    {
                        if (originalKeyShader == null) originalKeyShader = kR.material.shader;
                        kR.material.shader = transparent && transShader != null ? transShader : (originalKeyShader ?? kR.material.shader);
                        kR.material.renderQueue = transparent ? 3000 : -1;
                    }
                    ColorChanger kCc = k.GetComponent<ColorChanger>() ?? k.AddComponent<ColorChanger>();
                    kCc.colors = keyColors;
                }
            }

            foreach (Renderer r in kb.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.material == null) continue;
                Color c = r.material.color;
                c.a = alpha;
                r.material.color = c;
            }
        }

        private static void ApplyLive()
        {
            if (VRKeyboard == null) return;
            if (PreviewActive)
            {
                Mods.Settings.DestroyKeyboard();
                Mods.Settings.SpawnKeyboardObject();
            }
            else
            {
                ApplyToKeyboard(VRKeyboard);
            }
        }

        public static void UpdatePosition(GameObject kb)
        {
            if (kb == null || GorillaTagger.Instance == null || GorillaTagger.Instance.bodyCollider == null)
                return;

            Vector3 offset = new Vector3(0f, HeightValues[HeightIndex], DistanceValues[DistanceIndex]);
            Transform body = GorillaTagger.Instance.bodyCollider.transform;
            Vector3 desiredPos = body.TransformPoint(offset);
            if (Vector3.Distance(kb.transform.position, desiredPos) > menuScale && !leftSecondary)
            {
                kb.transform.position = desiredPos;
                kb.transform.rotation = body.rotation;
            }
        }
    }
}
