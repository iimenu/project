/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using HarmonyLib;
using iiMenu.Mods;
using Photon.Voice;
using Photon.Voice.Unity;

namespace iiMenu.Patches.Menu
{

    [HarmonyPatch(typeof(Speaker), nameof(Speaker.OnAudioFrame))]
    public static class ProximityVoicePatch
    {
        static void Prefix(Speaker __instance, FrameOut<float> frame)
        {
            if (!ProximityVoice.Enabled || frame?.Buf == null)
                return;

            float gain = ProximityVoice.GetGainFor(__instance);
            if (gain >= 0.999f)
                return;

            float[] buffer = frame.Buf;
            for (int i = 0; i < buffer.Length; i++)
                buffer[i] *= gain;
        }
    }
}
