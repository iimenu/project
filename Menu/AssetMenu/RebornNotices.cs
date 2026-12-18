using System;
using iiMenu.Managers;
using TMPro;
using UnityEngine;

namespace iiMenu.Menu
{
    internal static class RebornNotices
    {
        static float start, duration;
        static bool repeated, animating, failed;
        static TextMeshProUGUI source;

        internal static void Push(TextMeshProUGUI text, int milliseconds, bool repeat)
        {
            source = text;
            start = Time.time;
            duration = Mathf.Max(.001f, milliseconds / 1000f);
            repeated = repeat;
            animating = !failed;
        }

        static void Animate(TextMeshProUGUI text, float age)
        {
            text.ForceMeshUpdate();
            float enter = Mathf.SmoothStep(0,1,age/Mathf.Min(.28f,duration*.3f));
            float fade = Mathf.SmoothStep(0,1,(duration-age)/Mathf.Min(.3f,duration*.3f));
            if (enter >= 1 && fade >= 1) return;
            var info = text.textInfo;
            for (int i=0; i<info.characterCount; i++)
            {
                var ch = info.characterInfo[i];
                if (!ch.isVisible) continue;
                bool newest = ch.lineNumber == info.lineCount-1;
                var mesh = info.meshInfo[ch.materialReferenceIndex];
                var shift = newest
                    ? new Vector3((repeated ? .22f : -1f)*(1-enter)+.5f*(1-fade),-.25f*(1-enter),0)
                    : new Vector3(0,repeated ? 0 : enter-1,0);
                for (int j=ch.vertexIndex; j<ch.vertexIndex+4; j++)
                {
                    mesh.vertices[j] += shift*text.fontSize;
                    if (newest) mesh.colors32[j].a = (byte)(mesh.colors32[j].a * (repeated ? 1 : enter) * fade);
                }
            }
            text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }

        internal static void Update(TextMeshProUGUI text)
        {
            if (failed || !animating) return;
            try
            {
                float age = Time.time-start;
                if (text != source || Main.disableNotifications || string.IsNullOrEmpty(text.text) || age >= duration)
                {
                    Clear();
                    return;
                }
                if (age < .32f || duration-age < .32f) Animate(text,age);
            }
            catch (Exception e)
            {
                failed = true;
                Clear();
                LogManager.LogError("Notification animation disabled: " + e.Message);
            }
        }

        internal static void Clear()
        {
            animating = false;
            if (source) source.SetVerticesDirty();
        }

        internal static void Release()
        {
            Clear();
            source = null;
            failed = false;
        }
    }
}
