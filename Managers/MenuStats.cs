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
using iiMenu.Classes.Menu;
using iiMenu.Menu;
using iiMenu.Mods;
using UnityEngine;

namespace iiMenu.Managers
{

    public static class MenuStats
    {
        private static readonly Dictionary<string, double> modSeconds = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        private static double menuSeconds;
        private static bool loaded;
        private static bool menuOpen;
        private static bool dirty;
        private static float nextSaveTime;
        private static float nextStatsRefresh;

        private const float SaveInterval = 30f;

        private static string FilePath => $"{PluginInfo.BaseDirectory}/MenuStats.txt";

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
                    if (parts[0] == "MENUTIME" && parts.Length >= 2)
                    {
                        if (double.TryParse(parts[1], out double mt))
                            menuSeconds = mt;
                        continue;
                    }
                    if (parts.Length < 3) continue;
                    double seconds;
                    if (!double.TryParse(parts[2], out seconds)) continue;
                    if (parts[0] == "MOD")
                        modSeconds[parts[1]] = seconds;
                }
            }
            catch (Exception exception)
            {
                LogManager.LogError($"MenuStats load failed: {exception.Message}");
            }
        }

        public static void SetMenuOpen(bool open) => menuOpen = open;

        public static void TrackFrame()
        {
            try
            {
                if (!loaded) EnsureLoaded();
                float dt = Time.unscaledDeltaTime;
                if (menuOpen)
                {
                    menuSeconds += dt;
                    dirty = true;
                }

                if (Buttons.buttons == null || Buttons.categoryNames == null) return;
                int categoryIndex = 0;
                foreach (ButtonInfo[] category in Buttons.buttons)
                {
                    if (categoryIndex < Buttons.categoryNames.Length &&
                        Buttons.IsModCategory(categoryIndex))
                    {
                        foreach (ButtonInfo button in category)
                        {
                            if (button == null || !button.enabled || button.label || button.hideFromArraylist)
                                continue;
                            string key = button.buttonText;
                            double current;
                            modSeconds.TryGetValue(key, out current);
                            modSeconds[key] = current + dt;
                            dirty = true;
                        }
                    }
                    categoryIndex++;
                }

                if (Buttons.CurrentCategoryName == "Menu Stats" && Main.menu != null && Time.unscaledTime >= nextStatsRefresh)
                {
                    nextStatsRefresh = Time.unscaledTime + 0.5f;
                    RefreshStatsTab();
                }

                if (dirty && Time.unscaledTime >= nextSaveTime)
                {
                    nextSaveTime = Time.unscaledTime + SaveInterval;
                    Flush();
                }
            }
            catch { }
        }

        private static string FormatDuration(double seconds)
        {
            if (seconds < 60) return $"{seconds:F0}s";
            if (seconds < 3600) return $"{seconds / 60:F1}m";
            return $"{seconds / 3600:F1}h";
        }

        public static void EnterStatsTab()
        {
            RefreshStatsTab(false);
            Buttons.CurrentCategoryName = "Menu Stats";
        }

        private static void RefreshStatsTab(bool recreateMenu = true)
        {
            int category = Buttons.GetCategory("Menu Stats");
            if (category < 0) return;

            EnsureLoaded();

            var list = new List<ButtonInfo>
            {
                new ButtonInfo
                {
                    buttonText = "Exit Menu Stats",
                    method = () => Buttons.CurrentCategoryName = "Main",
                    isTogglable = false,
                    toolTip = "Returns you back to the main page."
                }
            };

            list.Add(Label($"Menu Play Time: {FormatDuration(menuSeconds)}"));

            if (modSeconds.Count > 0)
            {
                var top = modSeconds.OrderByDescending(kv => kv.Value).First();
                list.Add(Label($"Most Used Mod: {StripTags(top.Key)} ({FormatDuration(top.Value)})"));
            }
            else
            {
                list.Add(Label("Most Used Mod: none yet"));
            }

            List<string> topRooms = RoomHistory.GetTopCodes(3);
            list.Add(Label("Top Rooms: " + (topRooms.Count > 0 ? string.Join(", ", topRooms) : "none yet")));

            try
            {
                DateTime created = Directory.GetCreationTime(PluginInfo.BaseDirectory);
                list.Add(Label($"First Menu Use: {created:dd MMMM yyyy}"));
            }
            catch
            {
                list.Add(Label("First Menu Use: unknown"));
            }

            Buttons.buttons[category] = list.ToArray();
            if (recreateMenu && Main.menu != null)
                Main.ReloadMenu();
        }

        private static ButtonInfo Label(string text) => new ButtonInfo
        {
            buttonText = text,
            label = true,
            isTogglable = false,
            toolTip = "Menu statistics."
        };

        private static string StripTags(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            int start = name.IndexOf('<');
            while (start >= 0)
            {
                int end = name.IndexOf('>', start);
                if (end < 0) break;
                name = name.Remove(start, end - start + 1);
                start = name.IndexOf('<');
            }
            return name;
        }

        public static void Flush()
        {
            if (!loaded) EnsureLoaded();
            if (!dirty && !File.Exists(FilePath)) return;
            dirty = false;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath) ?? ".");
                var lines = new List<string> { $"MENUTIME;{menuSeconds:F1}" };
                lines.AddRange(modSeconds.Select(kv => $"MOD;{kv.Key};{kv.Value:F1}"));
                File.WriteAllLines(FilePath, lines);
            }
            catch (Exception exception)
            {
                LogManager.LogError($"MenuStats save failed: {exception.Message}");
            }
        }
    }

    public class MenuStatsTracker : MonoBehaviour
    {
        private void Awake()
        {
            try
            {
                Main.OnMenuOpened += () =>
                {
                    MenuStats.SetMenuOpen(true);
                    if (StreamerMode.Active)
                        StreamerMode.ApplyToMenu(Main.menu);
                };
                Main.OnMenuClosed += () => MenuStats.SetMenuOpen(false);
            }
            catch { }
        }

        private void Update()
        {
            try { MenuStats.TrackFrame(); } catch { }
            try { PlayerDatabase.Tick(); } catch { }
            try { PlayerDatabase.Sweep(); } catch { }
            try { StreamerMode.Tick(); } catch { }
        }
    }
}
