/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using GorillaNetworking;
using HarmonyLib;
using PlayFab;
using System;
using System.Collections.Generic;

namespace iiMenu.Patches.Menu
{
    public class ErrorPatches
    {
        public static bool enabled;
        public static bool ErrorCall(PlayFabError error)
        {
            if (!enabled || error == null || string.IsNullOrEmpty(error.ErrorMessage))
                return true;

            if (!error.ErrorMessage.Contains("is currently banned"))
                return true;

            if (error.ErrorDetails == null || GorillaComputer.instance == null)
                return true;

            try
            {
                using Dictionary<string, List<string>>.Enumerator enumerator = error.ErrorDetails.GetEnumerator();
                if (!enumerator.MoveNext())
                    return true;

                KeyValuePair<string, List<string>> keyValuePair = enumerator.Current;
                if (keyValuePair.Value == null || keyValuePair.Value.Count == 0 || string.IsNullOrEmpty(keyValuePair.Value[0]))
                    return true;

                bool isIndefinite = keyValuePair.Value[0] == "Indefinite";
                DateTime banEnd = DateTime.MaxValue;
                if (!isIndefinite && !DateTime.TryParse(keyValuePair.Value[0], out banEnd))
                    return true;

                TimeSpan remaining = banEnd - DateTime.UtcNow;
                string playerId = PlayFabAuthenticator.instance != null ? PlayFabAuthenticator.instance.GetPlayFabPlayerId() : "";
                string header = error.ErrorMessage.Contains("IP")
                    ? "Your IP has been banned."
                    : $"Your account {playerId} has been banned.";

                string banMessage = @$"{header}
Ban Reason: {keyValuePair.Key}
Time Left: {(isIndefinite ? "Indefinite" : FormatTimeLeft(remaining))}
Unban Date: {(isIndefinite ? "Never" : banEnd.ToString("MMMM dd, yyyy h:mm tt"))}";

                GorillaComputer.instance.GeneralFailureMessage(banMessage);
                return false;
            }
            catch
            {
                return true;
            }
        }

        private static string FormatTimeLeft(TimeSpan time)
        {
            if (time <= TimeSpan.Zero)
                return "Expired";

            var parts = new List<string>();

            int months = time.Days / 30;
            int weeks = (time.Days % 30) / 7;
            int days = (time.Days % 30) % 7;

            if (months > 0) parts.Add($"{months} months");
            if (weeks > 0) parts.Add($"{weeks} weeks");
            if (days > 0) parts.Add($"{days} days");
            if (time.Hours > 0) parts.Add($"{time.Hours} hours");
            if (time.Minutes > 0) parts.Add($"{time.Minutes} minutes");
            if (time.Seconds > 0) parts.Add($"{time.Seconds} seconds");

            return string.Join(" ", parts);
        }
    }

    [HarmonyPatch(typeof(GorillaComputer), nameof(GorillaComputer.OnErrorShared))]
    public class ComputerErrorShared
    {
        public static bool Prefix(PlayFabError error) => ErrorPatches.ErrorCall(error);
    }

    [HarmonyPatch(typeof(PlayFabAuthenticator), nameof(PlayFabAuthenticator.OnPlayFabError))]
    public class PlayFabErrorShared
    {
        public static bool Prefix(PlayFabError obj) => ErrorPatches.ErrorCall(obj);
    }
}
