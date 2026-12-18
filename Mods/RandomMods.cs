using System;
using System.Collections.Generic;
using iiMenu.Classes.Menu;
using iiMenu.Managers;
using iiMenu.Menu;

namespace iiMenu.Mods
{
    internal static class RandomMods
    {

        static readonly string[] Pool = {
            "Monke Light", "Gamesense Ring", "Info Watch", "Jump Predictions", "Ghost Trail",
            "Mic Volume Bars", "Past Steps", "Audio Visualizer", "Minimap", "Velocity Overlay",
            "Ping Overlay", "FPS Overlay", "Time Overlay", "Nearby Overlay", "Playtime Overlay",
            "Big Head Monkeys", "Big Hands Monkeys", "Spinning Monkeys", "Upside Down Monkes",
            "Short Monkeys", "Tall Monkeys", "Small Monkeys", "Big Monkeys", "Flat Monkeys",
            "2D Monkeys", "Cosmetics Only Monkeys", "Player Color Codes", "Platform Indicators",
            "Voice Indicators", "Name Tags", "FPS Name Tags", "Velocity Name Tags", "Ping Name Tags",
            "Platform Name Tags", "Halo ESP", "Jump Prediction ESP", "Heartbeat Sensor ESP",
            "Last Joined Chams", "Last Joined Box ESP", "Casual Player Arrows", "Casual Tracers",
            "Casual Breadcrumbs", "Casual Bone ESP", "Casual Hollow Box ESP", "FOV Cone ESP"
        };
        static readonly List<ButtonInfo> owned = new List<ButtonInfo>(10);
        internal static bool Temporary(ButtonInfo b) => b.buttonText=="Random Mods" || owned.Contains(b);
        internal static void Start()
        {
            if (owned.Count!=0) return;
            var choices=new List<ButtonInfo>();
            foreach (string name in Pool)
            {
                var b=Buttons.GetIndex(name);
                if (b!=null && !b.enabled && b.isTogglable && !b.detected && b.disableMethod!=null &&
                    !TelemetryClient.IsModDisabled(b,out _) && !choices.Contains(b)) choices.Add(b);
            }
            while (owned.Count<10 && choices.Count>0)
            {
                int i=UnityEngine.Random.Range(0,choices.Count);
                var b=choices[i];
                choices.RemoveAt(i);
                b.enabled=true;
                try
                {
                    b.enableMethod?.Invoke();
                    if (b.enabled) owned.Add(b);
                    else Disable(b);
                }
                catch (Exception ex) { LogManager.LogError(ex); Disable(b); }
            }
            if (owned.Count==10) return;
            Stop();
            Buttons.GetIndex("Random Mods").enabled=false;
            NotificationManager.SendNotification("Random Mods needs ten available local effects.");
        }
        static void Disable(ButtonInfo b)
        {
            b.enabled=false;
            try { b.disableMethod?.Invoke(); }
            catch (Exception ex) { LogManager.LogError(ex); }
        }
        internal static void Stop()
        {
            for (int i=owned.Count-1;i>=0;i--)
                if (owned[i].enabled) Disable(owned[i]);
            owned.Clear();
        }
    }
}
