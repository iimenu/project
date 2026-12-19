/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GorillaNetworking;
using iiMenu.Classes.Menu;
using iiMenu.Menu;
using Photon.Pun;
using Photon.Realtime;

namespace iiMenu.Managers
{

    public static class SessionLog
    {
        private static bool inSession;
        private static bool sessionLogged;
        private static DateTime sessionStart;
        private static string sessionRoom = "";

        private static string FilePath => $"{PluginInfo.BaseDirectory}/SessionLog.txt";

        public static void NotifyJoined()
        {
            inSession = true;
            sessionLogged = false;
            sessionStart = DateTime.Now;
            try
            {
                sessionRoom = PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null
                    ? PhotonNetwork.CurrentRoom.Name
                    : "";
            }
            catch { sessionRoom = ""; }
        }

        public static void LogSessionEnd(string forcedReason = null)
        {
            if (!inSession || sessionLogged) return;
            sessionLogged = true;
            inSession = false;

            string reason = forcedReason ?? DetectReason();
            string mods = CollectMods(out int modCount);
            TimeSpan duration = sessionStart != DateTime.MinValue ? DateTime.Now - sessionStart : TimeSpan.Zero;
            string durText = duration.TotalHours >= 1
                ? $"{(int)duration.TotalHours}h {duration.Minutes}m {duration.Seconds}s"
                : duration.TotalMinutes >= 1
                    ? $"{duration.Minutes}m {duration.Seconds}s"
                    : $"{Math.Max(0, (int)duration.TotalSeconds)}s";
            string roomText = string.IsNullOrEmpty(sessionRoom) ? "-" : sessionRoom;
            string modsText = modCount > 0 ? mods : "none";

            try
            {
                string directory = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);
                if (!File.Exists(FilePath))
                    File.WriteAllText(FilePath, "# ii Reborn Session Log\n");
                File.AppendAllText(FilePath,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Room: {roomText} | Reason: {reason} | Duration: {durText} | {modsText}\n");
            }
            catch (Exception exception)
            {
                LogManager.LogError($"SessionLog write failed: {exception.Message}");
            }
        }

        private static string DetectReason()
        {
            try
            {
                string failure = GorillaComputer.instance != null
                    ? GorillaComputer.instance.generalFailureText ?? ""
                    : "";
                string text = failure.ToLowerInvariant();
                if (text.Contains("ban")) return "ban";
                if (text.Contains("automod") || text.Contains("auto-mod") || text.Contains("auto mod")) return "automod";
                if (text.Contains("kick") || text.Contains("removed") || text.Contains("vote")) return "kick";
            }
            catch { }

            try
            {
                DisconnectCause? cause = PhotonNetwork.NetworkingClient?.DisconnectedCause;
                switch (cause)
                {
                    case DisconnectCause.DisconnectByClientLogic:
                    case DisconnectCause.None:
                        return "disconnect";
                    case null:
                        return "unknown";
                    default:
                        return "disconnect";
                }
            }
            catch { }

            return "disconnect";
        }

        private static string CollectMods(out int count)
        {
            var names = new List<string>();
            try
            {
                if (Buttons.buttons == null || Buttons.categoryNames == null)
                {
                    count = 0;
                    return "";
                }
                int categoryIndex = 0;
                foreach (ButtonInfo[] category in Buttons.buttons)
                {
                    if (categoryIndex < Buttons.categoryNames.Length &&
                        !Buttons.categoryNames[categoryIndex].Contains("Settings"))
                    {
                        names.AddRange(category
                            .Where(button => button != null && button.enabled && !button.label)
                            .Select(button => CleanModName(button.overlapText ?? button.buttonText)));
                    }
                    categoryIndex++;
                }
            }
            catch { }

            count = names.Count;
            string result = string.Join(", ", names.Take(50));
            return result.Length > 900 ? result.Substring(0, 900) : result;
        }

        private static string CleanModName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            name = Regex.Replace(name, "<.*?>", string.Empty);
            return name.Length > 64 ? name.Substring(0, 63) : name;
        }
    }
}
