/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using GorillaNetworking;
using iiMenu.Classes.Menu;
using iiMenu.Menu;
using iiMenu.Utilities;
using Photon.Pun;
using Photon.Realtime;
using JoinType = GorillaNetworking.JoinType;

namespace iiMenu.Managers
{

    public static class RoomHistory
    {
        private const int MaxRooms = 30;

        private class RoomEntry
        {
            public string Code = "";
            public DateTime LastJoin;
            public int Joins;
        }

        private static readonly List<RoomEntry> rooms = new List<RoomEntry>();
        private static bool loaded;

        private static string FilePath => $"{PluginInfo.BaseDirectory}/RoomHistory.txt";
        private static string RoomLogsDirectory => $"{PluginInfo.BaseDirectory}/PlayerInfo/RoomLogs";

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
                    if (line.Length == 0) continue;
                    string[] parts = line.Split(';');
                    if (parts.Length < 2) continue;
                    DateTime when;
                    if (!DateTime.TryParse(parts[1], out when)) when = DateTime.MinValue;
                    int joins = 1;
                    if (parts.Length > 2)
                        int.TryParse(parts[2], out joins);
                    joins = Math.Max(1, joins);
                    rooms.Add(new RoomEntry { Code = parts[0], LastJoin = when, Joins = joins });
                }
                rooms.Sort((a, b) => b.LastJoin.CompareTo(a.LastJoin));
                if (rooms.Count > MaxRooms) rooms.RemoveRange(MaxRooms, rooms.Count - MaxRooms);
            }
            catch (Exception exception)
            {
                LogManager.LogError($"RoomHistory load failed: {exception.Message}");
            }
        }

        public static void OnJoinRoom(string code)
        {
            if (string.IsNullOrEmpty(code)) return;
            try
            {
                EnsureLoaded();
                RoomEntry entry = rooms.FirstOrDefault(r => r.Code == code);
                if (entry == null)
                {
                    entry = new RoomEntry { Code = code };
                    rooms.Insert(0, entry);
                }
                else
                {
                    rooms.Remove(entry);
                    rooms.Insert(0, entry);
                }
                entry.LastJoin = DateTime.Now;
                entry.Joins++;
                if (rooms.Count > MaxRooms) rooms.RemoveRange(MaxRooms, rooms.Count - MaxRooms);
                Save();
                RoomLog.BeginRoom(code);
            }
            catch { }
        }

        private static void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath) ?? ".");
                File.WriteAllLines(FilePath, rooms.Select(r =>
                    $"{r.Code};{r.LastJoin:yyyy-MM-dd HH:mm:ss};{r.Joins}"));
            }
            catch (Exception exception)
            {
                LogManager.LogError($"RoomHistory save failed: {exception.Message}");
            }
        }

        public static List<string> GetTopCodes(int count)
        {
            try
            {
                EnsureLoaded();
                return rooms.OrderByDescending(r => r.Joins).Take(count).Select(r => r.Code).ToList();
            }
            catch { return new List<string>(); }
        }

        public static void EnterRoomHistory()
        {
            int category = Buttons.GetCategory("Room History");
            if (category < 0) return;

            var list = new List<ButtonInfo>
            {
                new ButtonInfo
                {
                    buttonText = "Exit Room History",
                    method = () => Buttons.CurrentCategoryName = "Room Mods",
                    isTogglable = false,
                    toolTip = "Returns you back to the room mods."
                }
            };

            try
            {
                EnsureLoaded();
                if (rooms.Count == 0)
                {
                    list.Add(new ButtonInfo
                    {
                        buttonText = "No rooms joined yet",
                        label = true,
                        toolTip = "Join some rooms and they will show up here."
                    });
                }
                else
                {
                    foreach (RoomEntry entry in rooms)
                    {
                        RoomEntry captured = entry;
                        list.Add(new ButtonInfo
                        {
                            buttonText = captured.Code,
                            method = () => EnterRoomDetails(captured),
                            isTogglable = false,
                            toolTip = $"{captured.Joins}x joined, last {captured.LastJoin:g}."
                        });
                    }
                }
            }
            catch (Exception exception)
            {
                LogManager.LogError($"RoomHistory populate failed: {exception.Message}");
            }

            Buttons.buttons[category] = list.ToArray();
            Buttons.CurrentCategoryName = "Room History";
        }

        private static void EnterRoomDetails(RoomEntry entry)
        {
            if (entry == null) return;
            string code = entry.Code;
            var list = new List<ButtonInfo>
            {
                new ButtonInfo
                {
                    buttonText = "Exit " + code,
                    method = EnterRoomHistory,
                    isTogglable = false,
                    toolTip = "Returns to Room History."
                },
                new ButtonInfo
                {
                    buttonText = $"Join {code}",
                    method = () => JoinRoom(code),
                    isTogglable = false,
                    toolTip = $"Joins room {code} ({entry.Joins}x joined, last {entry.LastJoin:g})."
                },
                new ButtonInfo
                {
                    buttonText = $"Room Logs: {code}",
                    method = () => RoomLog.OpenLogs(code),
                    isTogglable = false,
                    toolTip = "Opens the join/leave history for this room in Notepad."
                },
                new ButtonInfo
                {
                    buttonText = $"<color=red>Delete {code}</color>",
                    method = () => DeleteRoom(code),
                    isTogglable = false,
                    toolTip = $"Removes {code} from Room History."
                }
            };

            Buttons.buttons[Buttons.GetCategory("Temporary Category")] = list.ToArray();
            Buttons.CurrentCategoryName = "Temporary Category";
        }

        private static void DeleteRoom(string code)
        {
            try
            {
                EnsureLoaded();
                rooms.RemoveAll(r => r.Code == code);
                Save();
            }
            catch (Exception exception)
            {
                LogManager.LogError($"RoomHistory delete failed: {exception.Message}");
            }
            EnterRoomHistory();
        }

        private static void JoinRoom(string code)
        {
            try
            {
                if (PhotonNetworkController.Instance != null)
                    PhotonNetworkController.Instance.AttemptToJoinSpecificRoom(code, JoinType.Solo);
            }
            catch (Exception exception)
            {
                LogManager.LogError($"RoomHistory join failed: {exception.Message}");
            }
        }

        public static class RoomLog
        {
            private class RoomPlayer
            {
                public string Name = "";
                public string UserId = "";
                public string Color = "";
                public string Cosmetics = "";
                public string Status = "JOINED";
                public DateTime LastSeen;
            }

            private static string currentRoom;
            private static readonly Dictionary<string, RoomPlayer> players = new Dictionary<string, RoomPlayer>();
            private static bool dirty;

            private static string SafeFileName(string code)
            {
                if (string.IsNullOrEmpty(code)) return "unknown";
                foreach (char c in Path.GetInvalidFileNameChars()) code = code.Replace(c, '_');
                return code.Replace(' ', '_');
            }

            private static string FilePathFor(string code) =>
                $"{RoomLogsDirectory}/{SafeFileName(code)}.txt";

            public static void BeginRoom(string code)
            {
                currentRoom = code;
                players.Clear();
                dirty = false;
                try
                {
                    string path = FilePathFor(code);
                    if (File.Exists(path))
                    {
                        foreach (string raw in File.ReadAllLines(path))
                        {
                            string line = raw.Trim();
                            if (line.Length == 0 || line.StartsWith("#")) continue;
                            string[] parts = line.Split(';');
                            if (parts.Length < 6) continue;
                            string key = parts[1];
                            if (string.IsNullOrEmpty(key)) key = parts[0];
                            DateTime seen;
                            if (!DateTime.TryParse(parts.Length > 6 ? parts[6] : "", out seen)) seen = DateTime.MinValue;
                            players[key] = new RoomPlayer
                            {
                                Name = parts[0], UserId = parts[1], Color = parts[2],
                                Cosmetics = parts[3], Status = parts[5], LastSeen = seen
                            };
                        }
                    }
                }
                catch { }

                try
                {
                    if (PhotonNetwork.InRoom && PhotonNetwork.PlayerList != null)
                        foreach (Player p in PhotonNetwork.PlayerList)
                            PlayerJoined(p);
                }
                catch { }
            }

            public static void EndRoom()
            {
                Flush();
                currentRoom = null;
                players.Clear();
                dirty = false;
            }

            public static void PlayerJoined(Player player)
            {
                Upsert(player, "JOINED");
            }

            public static void PlayerLeft(Player player)
            {
                Upsert(player, "LEFT");
            }

            private static void Upsert(Player player, string status)
            {
                if (player == null || string.IsNullOrEmpty(currentRoom)) return;
                try
                {
                    string name = player.NickName ?? "";
                    string userId = !string.IsNullOrEmpty(player.UserId) ? player.UserId : name;
                    if (string.IsNullOrEmpty(userId)) return;

                    RoomPlayer entry;
                    bool isNew = !players.TryGetValue(userId, out entry);
                    if (entry == null)
                    {
                        entry = new RoomPlayer();
                        players[userId] = entry;
                    }

                    entry.Name = Sanitize(name, 64);
                    entry.UserId = Sanitize(userId, 64);
                    entry.Status = status;
                    entry.LastSeen = DateTime.Now;

                    try
                    {
                        NetPlayer netPlayer = NetworkSystem.Instance != null
                            ? NetworkSystem.Instance.GetPlayer(player) : null;
                        VRRig rig = netPlayer != null ? RigUtilities.GetVRRigFromPlayer(netPlayer) : null;
                        if (rig != null)
                        {
                            entry.Color = Sanitize(iiMenu.Extensions.VRRigExtensions.GetColor(rig).ToString(), 32);
                            entry.Cosmetics = Sanitize(iiMenu.Extensions.VRRigExtensions.OwnedCosmeticsString(rig), 160);
                        }
                        else if (isNew)
                        {
                            entry.Color = "-";
                            entry.Cosmetics = "-";
                        }
                    }
                    catch { }

                    dirty = true;
                    Flush();
                }
                catch { }
            }

            private static string Sanitize(string value, int maxLength = 200)
            {
                if (string.IsNullOrEmpty(value)) return "";
                value = value.Replace(';', ',').Replace('\n', ' ').Replace('\r', ' ');
                return value.Length > maxLength ? value.Substring(0, maxLength) : value;
            }

            private static void Flush()
            {
                if (!dirty || string.IsNullOrEmpty(currentRoom)) return;
                dirty = false;
                try
                {
                    Directory.CreateDirectory(RoomLogsDirectory);
                    var ordered = players.Values.OrderBy(p => p.Name);
                    File.WriteAllLines(FilePathFor(currentRoom),
                        new[] { "# NAME;ID;COLOR;COSMETICS;ROOM;STATUS;LASTSEEN" }
                        .Concat(ordered.Select(p =>
                            $"{p.Name};{p.UserId};{p.Color};{p.Cosmetics};{currentRoom};{p.Status};{p.LastSeen:yyyy-MM-dd HH:mm:ss}")));
                }
                catch (Exception exception)
                {
                    LogManager.LogError($"RoomLog save failed: {exception.Message}");
                }
            }

            public static void OpenLogs(string code)
            {
                try
                {
                    Directory.CreateDirectory(RoomLogsDirectory);
                    string path = FilePathFor(code);
                    if (!File.Exists(path))
                        File.WriteAllText(path, "# NAME;ID;COLOR;COSMETICS;ROOM;STATUS;LASTSEEN\n");
                    Process.Start(new ProcessStartInfo("notepad.exe", $"\"{path}\"") { UseShellExecute = true });
                }
                catch (Exception exception)
                {
                    LogManager.LogError($"RoomLog open failed: {exception.Message}");
                    NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> Could not open room logs.");
                }
            }
        }
    }
}
