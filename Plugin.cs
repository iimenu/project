/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using BepInEx;
using BepInEx.Logging;
using iiMenu.Classes.Menu;
using iiMenu.Managers;
using iiMenu.Menu;
using iiMenu.Patches;
using iiMenu.Patches.Menu;
using System.ComponentModel;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Console = System.Console;

namespace iiMenu
{
    [Description(PluginInfo.Description)]
    [BepInPlugin(PluginInfo.GUID, PluginInfo.Name, PluginInfo.Version)]
    public class Plugin : BaseUnityPlugin
    {
        public static Plugin instance;
        public static ManualLogSource PluginLogger => instance?.Logger;
        public static bool FirstLaunch;
        public static bool LoadedByLoader { get; set; }

        private void Awake()
        {
            // Set console title
            Console.Title = $"ii Reborn // Build {PluginInfo.Version}";
            instance = this;
            Application.quitting += OnApplicationQuitting;

            UnityEngine.AudioConfiguration audioConfig = UnityEngine.AudioSettings.GetConfiguration();
            audioConfig.dspBufferSize = 1024;
            UnityEngine.AudioSettings.Reset(audioConfig);

            string logoLines = PluginInfo.Logo.Split(@"
")
                .Aggregate("", (current, line) => current + (System.Environment.NewLine + "     " + line));

            LogManager.Log($@"
{logoLines}
    ii Reborn  {(PluginInfo.BetaBuild ? "Beta " : "Build")} {PluginInfo.Version}
    Compiled {PluginInfo.BuildTimestamp}
    
    This program comes with ABSOLUTELY NO WARRANTY;
    for details see `https://github.com/iimenu/project/GPL/WARRANTY`
    
    This is free software, and you are welcome to redistribute it under certain conditions;
    see `https://github.com/iimenu/project/GPL/REDISTRIBUTION` for details.
");

            LogManager.Log("Game folder " + Utilities.FileUtilities.GetGamePath());
            LogManager.Log("Working folder " + Directory.GetCurrentDirectory());
            LogManager.Log("Menu loaded through " + (LoadedByLoader ? "loader" : "BepInEx"));

            FirstLaunch = !Directory.Exists(PluginInfo.BaseDirectory);

            string[] ExistingDirectories = {
                "",
                "/Sounds",
                "/Plugins",
                "/Backups",
                "/Macros",
                "/TTS",
                "/PlayerInfo",
                "/CustomScripts",
                "/Friends",
                "/Friends/Messages",
                "/Achievements"
            };

            foreach (string DirectoryString in ExistingDirectories)
            {
                string DirectoryTarget = $"{PluginInfo.BaseDirectory}{DirectoryString}";
                if (!Directory.Exists(DirectoryTarget))
                    Directory.CreateDirectory(DirectoryTarget);
            }

            FirstLaunch = false;

            PatchHandler.PatchAll(true);

            if (File.Exists($"{PluginInfo.BaseDirectory}/iiMenu_Preferences.txt"))
            {
                string[] prefLines = File.ReadAllLines($"{PluginInfo.BaseDirectory}/iiMenu_Preferences.txt");
                if (prefLines.Length > 0 && prefLines[0].Split(";;").Contains("Accept TOS"))
                    TOSPatches.enabled = true;
            }

            string telemetryPreference = Path.Combine(PluginInfo.BaseDirectory, "iiReborn_DisableTelemetry.txt");
            TelemetryClient.DisableTelemetry = File.Exists(telemetryPreference);
            LogManager.Log(TelemetryClient.DisableTelemetry ? "Telemetry disabled by " + telemetryPreference : "Telemetry enabled");

            SceneManager.sceneLoaded -= OnSceneLoadedTelemetry;
            SceneManager.sceneLoaded += OnSceneLoadedTelemetry;
            TelemetryClient.EnsureStarted();

            if (GorillaTagger.Instance != null)
                LoadMenu();
            else
                GorillaTagger.OnPlayerSpawned(LoadMenu);
        }

        private void Start() =>
            TelemetryClient.EnsureStarted();

        private static void OnSceneLoadedTelemetry(Scene scene, LoadSceneMode mode) =>
            TelemetryClient.EnsureStarted();

        private void OnApplicationQuitting()
        {
            try { SessionLog.LogSessionEnd("quit"); } catch { }
            try { RoomHistory.RoomLog.EndRoom(); } catch { }
            try { PlayerDatabase.Flush(); } catch { }
            try { MenuStats.Flush(); } catch { }
            try { TelemetryClient.Shutdown(); } catch { }
            try { IiServersManager.ShutdownForGameExit(); } catch { }
        }

        private void OnDestroy()
        {
            Application.quitting -= OnApplicationQuitting;
            SceneManager.sceneLoaded -= OnSceneLoadedTelemetry;
            try { TelemetryClient.Shutdown(); } catch { }
            try { IiServersManager.ShutdownForGameExit(); } catch { }
            MenuReady = false;
            Main.UnloadMenu();
            try { Utilities.AssetUtilities.ReleaseAll(); } catch { }
        }

        internal static bool MenuReady { get; private set; }

        private static System.Collections.IEnumerator PrepareMenu(GameObject loader)
        {
            float delay = 3f;
            while (loader && !MenuReady)
            {
                if (Utilities.AssetUtilities.LoadAsset<GameObject>("UI"))
                {
                    loader.AddComponent<UI>();
                    MenuReady = true;
                    yield break;
                }
                LogManager.LogError("Menu UI unavailable. Retrying in " + delay + " seconds.");
                yield return new WaitForSecondsRealtime(delay);
                delay = Mathf.Min(delay * 2, 60f);
            }
        }

        private static void LoadMenu()
        {
            PatchHandler.PatchAll();

            GameObject Loader = new GameObject("iiMenu_Loader");
            Loader.AddComponent<CoroutineManager>();
            Loader.AddComponent<NotificationManager>();
            Loader.AddComponent<CustomBoardManager>();
            FrameProfiler.Enabled = File.Exists($"{PluginInfo.BaseDirectory}/iiMenu_EnableDiagnostics.txt") &&
                !File.Exists($"{PluginInfo.BaseDirectory}/iiMenu_DisableFrameLog.txt");
            if (FrameProfiler.Enabled) Loader.AddComponent<FrameProfiler>();
            Loader.AddComponent<MenuStatsTracker>();
            try { iiMenu.Mods.ProximityVoice.UpdateRadiusLabel(); } catch { }
            try { KeyboardSettings.SyncLabels(); } catch { }

            DontDestroyOnLoad(Loader);

            instance.StartCoroutine(PrepareMenu(Loader));

            TelemetryClient.EnsureStarted();

            if (FrameProfiler.Enabled && CoroutineManager.instance != null)
                CoroutineManager.instance.StartCoroutine(iiMenu.Mods.Important.MapStateReport());
        }

        // For SharpMonoInjector usage
        // Don't merge these methods, it just doesn't work
        public static void Inject()
        {
            GameObject iiMenu = new GameObject("iiMenu");
            iiMenu.AddComponent<Plugin>();
        }

        public static void InjectDontDestroy()
        {
            GameObject iiMenu = new GameObject("iiMenu");
            iiMenu.AddComponent<Plugin>();
            DontDestroyOnLoad(iiMenu);
        }
    }
}
