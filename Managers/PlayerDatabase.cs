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
using iiMenu.Extensions;
using UnityEngine;
using static iiMenu.Utilities.RigUtilities;

namespace iiMenu.Managers
{

    public static class PlayerDatabase
    {
        private class Record
        {
            public string Name = "";
            public string UserId = "";
            public string Color = "";
            public string Cosmetics = "";
            public DateTime LastSeen;
            public string Room = "";
        }

        private static readonly Dictionary<string, Record> records = new Dictionary<string, Record>();
        private static bool loaded;
        private static bool dirty;
        private static float nextSaveTime;

        private const float ResightCooldown = 30f;
        private const float SaveInterval = 15f;

        private static string DirectoryPath => $"{PluginInfo.BaseDirectory}/PlayerInfo";
        private static string FilePath => $"{DirectoryPath}/PlayerDB.txt";

        private static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (string raw in File.ReadAllLines(FilePath))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    string[] parts = line.Split(';');
                    if (parts.Length < 6) continue;
                    string key = parts[1];
                    if (string.IsNullOrEmpty(key)) key = parts[0];
                    if (records.ContainsKey(key)) continue;
                    DateTime seen;
                    if (!DateTime.TryParse(parts[4], out seen)) seen = DateTime.MinValue;
                    records[key] = new Record
                    {
                        Name = parts[0],
                        UserId = parts[1],
                        Color = parts[2],
                        Cosmetics = parts[3],
                        LastSeen = seen,
                        Room = parts.Length > 5 ? parts[5] : ""
                    };
                }
            }
            catch (Exception exception)
            {
                LogManager.LogError($"PlayerDatabase load failed: {exception.Message}");
            }
        }

        private static string Sanitize(string value, int maxLength = 200)
        {
            if (string.IsNullOrEmpty(value)) return "";
            value = value.Replace(';', ',').Replace('\n', ' ').Replace('\r', ' ');
            return value.Length > maxLength ? value.Substring(0, maxLength) : value;
        }

        public static void RecordSeen(VRRig rig, string room)
        {
            if (rig == null) return;
            try
            {
                EnsureLoaded();

                NetPlayer player = GetPlayerFromVRRig(rig);
                string name = player != null ? player.NickName : rig.GetName();
                string userId = player != null && !string.IsNullOrEmpty(player.UserId) ? player.UserId : name;
                if (string.IsNullOrEmpty(userId)) return;

                Record record;
                bool isNew = !records.TryGetValue(userId, out record);
                if (!isNew && (DateTime.Now - record.LastSeen).TotalSeconds < ResightCooldown)
                    return;

                if (record == null)
                {
                    record = new Record();
                    records[userId] = record;
                }

                record.Name = Sanitize(name, 64);
                record.UserId = Sanitize(userId, 64);
                record.Color = Sanitize(ColorUtility.ToHtmlStringRGB(rig.GetColor()), 16);
                record.Cosmetics = Sanitize(rig.OwnedCosmeticsString(), 160);
                record.LastSeen = DateTime.Now;
                record.Room = Sanitize(room ?? "", 32);
                dirty = true;
            }
            catch { }
        }

        public static string GetLastSeenDisplay(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return null;
            try
            {
                EnsureLoaded();
                Record record;
                if (!records.TryGetValue(userId, out record)) return null;

                DateTime seen = record.LastSeen;
                if (seen == DateTime.MinValue) return null;

                string time = seen.ToString("h:mm tt");
                if (seen.Date == DateTime.Now.Date)
                    return $"TODAY - {time}";
                return $"{Ordinal(seen.Day)} {seen.ToString("MMMM yyyy")} - {time}";
            }
            catch { return null; }
        }

        private static string Ordinal(int day)
        {
            if (day >= 11 && day <= 13) return day + "th";
            switch (day % 10)
            {
                case 1: return day + "st";
                case 2: return day + "nd";
                case 3: return day + "rd";
                default: return day + "th";
            }
        }

        private static float nextSweep;

        public static void Sweep()
        {
            if (Time.unscaledTime < nextSweep) return;
            nextSweep = Time.unscaledTime + 2f;

            try
            {
                if (!Photon.Pun.PhotonNetwork.InRoom) return;
                string room = Photon.Pun.PhotonNetwork.CurrentRoom != null
                    ? Photon.Pun.PhotonNetwork.CurrentRoom.Name : "";
                foreach (VRRig rig in VRRigCache.ActiveRigs)
                    RecordSeen(rig, room);
            }
            catch { }
        }

        public static void Tick()
        {
            if (!dirty || Time.unscaledTime < nextSaveTime) return;
            nextSaveTime = Time.unscaledTime + SaveInterval;
            Flush();
        }

        public static void Flush()
        {
            if (!loaded) EnsureLoaded();
            if (!dirty) return;
            dirty = false;
            try
            {
                Directory.CreateDirectory(DirectoryPath);
                var ordered = records.Values.OrderByDescending(r => r.LastSeen);
                File.WriteAllLines(FilePath, ordered.Select(r =>
                    $"{r.Name};{r.UserId};{r.Color};{r.Cosmetics};{r.LastSeen:yyyy-MM-dd HH:mm:ss};{r.Room}"));
            }
            catch (Exception exception)
            {
                LogManager.LogError($"PlayerDatabase save failed: {exception.Message}");
            }
        }
    }
}
