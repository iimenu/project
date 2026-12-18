/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using System;
using System.Collections.Generic;
using System.Reflection;
using iiMenu.Classes.Menu;
using iiMenu.Extensions;
using iiMenu.Menu;
using iiMenu.Utilities;
using Photon.Voice.Unity;
using UnityEngine;

namespace iiMenu.Mods
{

    public static class ProximityVoice
    {
        public static bool Enabled;
        public static float Radius = PlayerPrefs.GetFloat("iiReborn_ProximityRadius", 25f);

        private static readonly PropertyInfo actorProperty = typeof(Speaker).GetProperty("Actor");

        private static readonly Dictionary<int, VRRig> actorRigs = new Dictionary<int, VRRig>();
        private static float nextRigScan;

        public static float GetGainFor(Speaker speaker)
        {
            if (!Enabled || speaker == null) return 1f;
            try
            {
                VRRig rig = FindRigFor(speaker);
                if (rig == null || rig.isLocal) return 1f;

                Vector3 localPos = GorillaTagger.Instance.headCollider.transform.position;
                Vector3 targetPos = rig.headMesh != null
                    ? rig.headMesh.transform.position
                    : rig.transform.position;

                float distance = Vector3.Distance(localPos, targetPos);
                if (distance >= Radius) return 0f;

                float t = 1f - distance / Radius;
                return Mathf.Clamp01(t * t * (3f - 2f * t));
            }
            catch { return 1f; }
        }

        private static VRRig FindRigFor(Speaker speaker)
        {
            VRRig direct = speaker.GetComponentInParent<VRRig>();
            if (direct != null)
                return direct;

            int actorNumber = GetActorNumber(speaker);
            if (actorNumber < 0) return null;

            if (Time.unscaledTime >= nextRigScan)
            {
                nextRigScan = Time.unscaledTime + 0.5f;
                actorRigs.Clear();
                try
                {
                    foreach (VRRig rig in VRRigCache.ActiveRigs)
                    {
                        if (rig == null) continue;
                        NetPlayer player = rig.GetPlayer();
                        if (player != null && player.ActorNumber >= 0)
                            actorRigs[player.ActorNumber] = rig;
                    }
                }
                catch { }
            }

            VRRig found;
            return actorRigs.TryGetValue(actorNumber, out found) ? found : null;
        }

        private static int GetActorNumber(Speaker speaker)
        {
            try
            {
                if (actorProperty == null) return -1;
                object actor = actorProperty.GetValue(speaker);
                if (actor == null) return -1;

                PropertyInfo numberProperty = actor.GetType().GetProperty("ActorNumber");
                if (numberProperty == null) return -1;
                object value = numberProperty.GetValue(actor);
                return value is int i ? i : -1;
            }
            catch { return -1; }
        }

        public static void ChangeRadius(bool increment)
        {
            Radius = Mathf.Clamp(Radius + (increment ? 5f : -5f), 5f, 100f);
            PlayerPrefs.SetFloat("iiReborn_ProximityRadius", Radius);
            PlayerPrefs.Save();
            UpdateRadiusLabel();
        }

        public static void UpdateRadiusLabel()
        {
            try
            {
                ButtonInfo button = Buttons.GetIndex("Proximity Chat Radius");
                if (button != null)
                    button.overlapText =
                        $"Proximity Chat Radius <color=grey>[</color><color=green>{Radius:F0}m</color><color=grey>]</color>";
            }
            catch { }
        }
    }
}
