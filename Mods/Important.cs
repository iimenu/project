/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using BepInEx;
using GorillaExtensions;
using GorillaGameModes;
using GorillaNetworking;
using GorillaTagScripts;
using HarmonyLib;
using iiMenu.Extensions;
using iiMenu.Managers;
using iiMenu.Managers.DiscordRPC;
using iiMenu.Managers.DiscordRPC.Logging;
using iiMenu.Patches.Menu;
using iiMenu.Utilities;
using Photon.Pun;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using Valve.Newtonsoft.Json;
using static iiMenu.Menu.Main;
using static iiMenu.Utilities.AssetUtilities;
using static iiMenu.Utilities.RandomUtilities;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Object = UnityEngine.Object;
using Input = iiMenu.Input;

namespace iiMenu.Mods
{
    public static class Important
    {
        public static string oldId = "";
        public async static void CheckNewAcc()
        {
            await Task.Delay(10000);

            if (PhotonNetwork.LocalPlayer.UserId != oldId)
                playTime = 0f;
        }

        public static Coroutine queueCoroutine;
        public static int reconnectDelay = 1;

        public static IEnumerator QueueRoomCoroutine(string roomName)
        {
            NetworkSystemPUN instance = (NetworkSystemPUN)NetworkSystem.Instance;

            instance.ReturnToSinglePlayer();
            yield return new WaitUntil(() => instance.netState == NetSystemState.Idle);
            yield return new WaitForSeconds(0.5f);

            // instance.netState = NetSystemState.Connecting;

            while (!instance.InRoom)
            {
                PhotonNetworkController.Instance.AttemptToJoinSpecificRoom(roomName, JoinType.Solo);
                yield return new WaitForSeconds(reconnectDelay);
            }
        }

        public static void QueueRoom(string roomName)
        {
            if (queueCoroutine != null)
                CoroutineManager.instance.StopCoroutine(queueCoroutine);

            queueCoroutine = CoroutineManager.instance.StartCoroutine(QueueRoomCoroutine(roomName));
        }

        public static void EnableUnlockGamemodes()
        {
            Patches.Menu.UnlockGamemodesPatch.enabled = true;
            RefreshGameModes();
        }

        public static void DisableUnlockGamemodes()
        {
            Patches.Menu.UnlockGamemodesPatch.enabled = false;
            RefreshGameModes();
        }

        private static void RefreshGameModes()
        {
            foreach (var layout in UnityEngine.Resources.FindObjectsOfTypeAll<GameModeSelectorButtonLayout>())
            {
                if (layout.gameObject.activeSelf)
                {
                    layout.gameObject.SetActive(false);
                    layout.gameObject.SetActive(true);
                }
            }
        }

        public static void Reconnect()
        {
            string roomName = NetworkSystem.Instance.RoomName;

            NetworkSystem.Instance.ReturnToSinglePlayer();
            QueueRoom(roomName);
        }

        public static void CancelReconnect()
        {
            if (queueCoroutine != null)
                CoroutineManager.instance.StopCoroutine(queueCoroutine);

            NetworkSystem.Instance.netState = NetworkSystem.Instance.InRoom ? NetSystemState.InGame : NetSystemState.Idle;

            partyLastCode = null;
            partyKickReconnecting = false;
        }

        public static void FixMap()
        {
            if (ZoneManagement.instance == null)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> The zone system is not loaded yet.");
                return;
            }

            if (CoroutineManager.instance == null)
                return;

            CoroutineManager.instance.StartCoroutine(FixMapCoroutine());
        }

        public static string[] micModes = new string[] { "Default", "Open Talk", "Push To Talk", "Push To Mute" };
        public static int micModeIndex = 0;

        public static void CycleMicMode(bool positive)
        {
            micModeIndex += positive ? 1 : -1;

            if (micModeIndex > 3) micModeIndex = 0;
            if (micModeIndex < 0) micModeIndex = 3;

            var button = iiMenu.Menu.Buttons.GetIndex("Mic Mode");
            if (button != null)
                button.overlapText = $"Mic Mode <color=grey>[</color><color=green>{micModes[micModeIndex]}</color><color=grey>]</color>";
        }

        public static void RunMicMode()
        {
            if (micModeIndex == 0) return;
            if (GorillaTagger.Instance == null || GorillaTagger.Instance.myRecorder == null || ControllerInputPoller.instance == null) return;

            bool pressingButton = ControllerInputPoller.instance.leftControllerPrimaryButton || ControllerInputPoller.instance.leftControllerSecondaryButton || ControllerInputPoller.instance.rightControllerPrimaryButton || ControllerInputPoller.instance.rightControllerSecondaryButton || Input.GetKey(KeyCode.V);
            bool targetState = GorillaTagger.Instance.myRecorder.TransmitEnabled;

            if (micModeIndex == 1)
            {
                targetState = true;
            }
            else if (micModeIndex == 2)
            {
                targetState = pressingButton;
            }
            else if (micModeIndex == 3)
            {
                targetState = !pressingButton;
            }

            if (GorillaTagger.Instance.myRecorder.TransmitEnabled != targetState)
            {
                GorillaTagger.Instance.myRecorder.TransmitEnabled = targetState;
            }
        }


        public static void FixAudioBug()
        {
            UnityEngine.AudioConfiguration config = UnityEngine.AudioSettings.GetConfiguration();
            config.dspBufferSize = 1024;
            UnityEngine.AudioSettings.Reset(config);
            NotificationManager.SendNotification("<color=grey>[</color><color=green>SUCCESS</color><color=grey>]</color> Audio engine reset.");
        }

        private static IEnumerator FixMapCoroutine()
        {
            GTZone zone = ResolveMapZone();

            LogMapState("start");
            NotificationManager.SendNotification($"<color=grey>[</color><color=cyan>MAP</color><color=grey>]</color> Reloading the world ({zone})...", 4000);

            try
            {
                ZoneManagement.SetActiveZones(new GTZone[0]);
                ZoneManagement.SetActiveZone(zone);
            }
            catch (Exception e)
            {
                LogManager.LogError($"FixMap: zone reload failed: {e}");
                NotificationManager.SendNotification($"<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> Could not reload the map: {e.Message}");
                yield break;
            }

            yield return new WaitForSeconds(2f);

            if (MapIsVisible(zone))
            {
                LogMapState("zone-ok");
                NotificationManager.SendNotification($"<color=grey>[</color><color=cyan>MAP</color><color=grey>]</color> The world is back ({zone}).", 4000);
                yield break;
            }

            LogMapState("zone-failed");

            if (ActivateZoneObjects(zone))
                LogManager.Log($"FixMap: force-activated the {zone} root objects");

            try { ZoneManagement.SetActiveZone(zone); } catch { }

            yield return new WaitForSeconds(2f);

            bool fixedMap = MapIsVisible(zone);
            LogMapState(fixedMap ? "recovered" : "failed");

            NotificationManager.SendNotification(fixedMap
                ? $"<color=grey>[</color><color=cyan>MAP</color><color=grey>]</color> The world is back ({zone})."
                : "<color=grey>[</color><color=yellow>MAP</color><color=grey>]</color> The world will not reload. Restart the game and turn iiServers off first.", 8000);
        }

        private static GTZone ResolveMapZone()
        {
            try
            {
                GorillaNetworkJoinTrigger trigger = PhotonNetworkController.Instance != null ? PhotonNetworkController.Instance.currentJoinTrigger : null;
                if (trigger != null)
                    return trigger.zone;

                List<GTZone> activeZones = ZoneManagement.instance != null ? ZoneManagement.instance.activeZones : null;
                if (activeZones != null && activeZones.Count > 0)
                    return activeZones[0];
            }
            catch { }

            return GTZone.forest;
        }

        private static bool MapIsVisible(GTZone zone) =>
            IsZoneSceneLoaded(zone) && GetObject("Environment Objects/LocalObjects_Prefab") != null;

        private static bool IsZoneSceneLoaded(GTZone zone)
        {
            try { return ZoneManagement.instance != null && ZoneManagement.instance.IsSceneLoaded(zone); } catch { return false; }
        }

        private static bool ActivateZoneObjects(GTZone zone)
        {
            try
            {
                if (ZoneManagement.instance == null)
                    return false;

                GameObject[] roots = ZoneManagement.instance.GetZoneData(zone).rootGameObjects;
                if (roots == null || roots.Length == 0)
                    return false;

                foreach (GameObject root in roots)
                {
                    if (root != null && !root.activeSelf)
                        root.SetActive(true);
                }

                return true;
            }
            catch (Exception e)
            {
                LogManager.LogError($"FixMap: could not activate the {zone} objects: {e.Message}");
                return false;
            }
        }

        public static bool BetterOptimizationEnabled;
        private static float nextBetterOptCheckTime;
        private static GTZone lastOptimizedZone = GTZone.none;

        public static void EnableBetterOptimization()
        {
            BetterOptimizationEnabled = true;
            ZonePatch.enabled = true;
            GTZone current = GetCurrentZone();
            lastOptimizedZone = current;
            UnloadInactiveMaps(current);
            RunOptimizationCleanup();
        }

        public static void DisableBetterOptimization()
        {
            BetterOptimizationEnabled = false;
            ZonePatch.enabled = false;
            try
            {
                ZoneManagement.AddSceneToForceStayLoaded("City");
                ZoneManagement.SetActiveZone(GetCurrentZone());
            }
            catch { }
        }

        public static void BetterOptimizationUpdate()
        {
            if (!BetterOptimizationEnabled)
                return;

            if (Time.time < nextBetterOptCheckTime)
                return;

            nextBetterOptCheckTime = Time.time + 1f;

            try
            {
                ZoneManagement.RemoveSceneFromForceStayLoaded("City");
                GTZone current = GetCurrentZone();
                if (current != lastOptimizedZone || (ZoneManagement.instance != null && ZoneManagement.instance.activeZones.Count > 1))
                {
                    lastOptimizedZone = current;
                    UnloadInactiveMaps(current);
                    RunOptimizationCleanup();
                }
            }
            catch { }
        }

        public static void OnNetworkTrigger(GorillaNetworkJoinTrigger trigger)
        {
            if (!BetterOptimizationEnabled || trigger == null)
                return;

            try
            {
                GTZone destZone = trigger.zone;
                if (destZone == GTZone.none && trigger.primaryTriggerForMyZone != null)
                    destZone = trigger.primaryTriggerForMyZone.zone;

                if (destZone == GTZone.none && !string.IsNullOrEmpty(trigger.networkZone))
                    Enum.TryParse<GTZone>(trigger.networkZone, true, out destZone);

                if (destZone == GTZone.none)
                    return;

                lastOptimizedZone = destZone;
                UnloadInactiveMaps(destZone);

                if (trigger.makeSureThisIsDisabled != null)
                {
                    foreach (var obj in trigger.makeSureThisIsDisabled)
                    {
                        if (obj != null && obj.activeSelf)
                            obj.SetActive(false);
                    }
                }

                if (trigger.makeSureThisIsEnabled != null)
                {
                    foreach (var obj in trigger.makeSureThisIsEnabled)
                    {
                        if (obj != null && !obj.activeSelf)
                            obj.SetActive(true);
                    }
                }

                RunOptimizationCleanup();
            }
            catch { }
        }

        public static void UnloadInactiveMaps(GTZone keepZone)
        {
            try
            {
                if (ZoneManagement.instance == null)
                    return;

                ZoneManagement.RemoveSceneFromForceStayLoaded("City");

                string keepSceneName = null;
                try
                {
                    var keepData = ZoneManagement.instance.GetZoneData(keepZone);
                    if (keepData != null)
                    {
                        keepData.active = true;
                        keepSceneName = keepData.sceneName;
                        if (keepData.rootGameObjects != null)
                        {
                            foreach (var root in keepData.rootGameObjects)
                            {
                                if (root != null && !root.activeSelf)
                                    root.SetActive(true);
                            }
                        }

                        if (!string.IsNullOrEmpty(keepSceneName) && !SceneManager.GetSceneByName(keepSceneName).isLoaded)
                            SceneManager.LoadSceneAsync(keepSceneName, LoadSceneMode.Additive);
                    }
                }
                catch { }

                foreach (GTZone z in Enum.GetValues(typeof(GTZone)))
                {
                    if (z == keepZone || z == GTZone.none)
                        continue;

                    try
                    {
                        var data = ZoneManagement.instance.GetZoneData(z);
                        if (data != null)
                        {
                            data.active = false;
                            if (data.rootGameObjects != null)
                            {
                                foreach (var root in data.rootGameObjects)
                                {
                                    if (root != null && root.activeSelf)
                                        root.SetActive(false);
                                }
                            }
                        }
                    }
                    catch { }
                }

                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    Scene s = SceneManager.GetSceneAt(i);
                    if (!s.isLoaded || s.name == "GorillaTag" || (!string.IsNullOrEmpty(keepSceneName) && s.name == keepSceneName))
                        continue;

                    try
                    {
                        ZoneManagement.RemoveSceneFromForceStayLoaded(s.name);
                        SceneManager.UnloadSceneAsync(s, UnloadSceneOptions.UnloadAllEmbeddedSceneObjects);
                    }
                    catch { }
                }

                try
                {
                    ZoneManagement.SetActiveZone(keepZone);
                }
                catch { }
            }
            catch { }
        }

        public static void RunOptimizationCleanup()
        {
            try
            {
                Resources.UnloadUnusedAssets();
                GC.Collect();

                if (Camera.main != null && Camera.main.farClipPlane > 200f)
                    Camera.main.farClipPlane = 200f;

                QualitySettings.particleRaycastBudget = 64;
                QualitySettings.vSyncCount = 0;
            }
            catch { }
        }

        public static GTZone GetCurrentZone()
        {
            try
            {
                if (VRRig.LocalRig != null && VRRig.LocalRig.zoneEntity != null && VRRig.LocalRig.zoneEntity.currentZone != GTZone.none)
                    return VRRig.LocalRig.zoneEntity.currentZone;

                if (PhotonNetworkController.Instance != null && PhotonNetworkController.Instance.currentJoinTrigger != null && PhotonNetworkController.Instance.currentJoinTrigger.zone != GTZone.none)
                    return PhotonNetworkController.Instance.currentJoinTrigger.zone;

                if (ZoneManagement.instance != null && ZoneManagement.instance.activeZones != null && ZoneManagement.instance.activeZones.Count > 0)
                    return ZoneManagement.instance.activeZones[ZoneManagement.instance.activeZones.Count - 1];
            }
            catch { }

            return GTZone.forest;
        }

        public static IEnumerator MapStateReport()
        {
            yield return new WaitForSeconds(3f);
            LogMapState("boot-3s");

            yield return new WaitForSeconds(4f);
            LogMapState("boot-7s");

            yield return new WaitForSeconds(5f);
            LogMapState("boot-12s");

            yield return new WaitForSeconds(8f);
            LogMapState("boot-20s");

            yield return new WaitForSeconds(20f);
            LogMapState("boot-40s");
        }

        private static void LogMapState(string tag)
        {
            try
            {
                string scenes = "";
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    scenes += (i == 0 ? "" : ",") + SceneManager.GetSceneAt(i).name;

                ZoneManagement zoneManager = ZoneManagement.instance;
                List<GTZone> zones = zoneManager != null ? zoneManager.activeZones : null;
                string zoneList = zones == null || zones.Count == 0 ? "none" : string.Join(",", zones);

                LogManager.Log($"MapState[{tag}]: scene={SceneManager.GetActiveScene().name} scenes={scenes} zones={zoneList} initialized={(zoneManager != null && zoneManager.Initialized)} localObjects={(GetObject("Environment Objects/LocalObjects_Prefab") != null)} treeRoom={(GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom") != null)} inRoom={(NetworkSystem.Instance != null && NetworkSystem.Instance.InRoom)} netState={(NetworkSystem.Instance != null ? NetworkSystem.Instance.netState.ToString() : "none")} photon={PhotonNetwork.NetworkClientState} region={PhotonNetwork.CloudRegion}");
            }
            catch (Exception e)
            {
                LogManager.LogError($"MapState[{tag}] failed: {e.Message}");
            }
        }

        public static void DumpWorldState()
        {
            if (CoroutineManager.instance == null)
                return;

            CoroutineManager.instance.StartCoroutine(DumpWorldStateRoutine());
        }

        private static IEnumerator DumpWorldStateRoutine()
        {
            float startY = RigHeight();
            LogManager.Log(WorldDumpLine("dump-a", startY));

            yield return new WaitForSeconds(1.5f);

            float endY = RigHeight();
            LogManager.Log(WorldDumpLine("dump-b", endY));
            LogManager.Log($"WorldDump: height changed by {(startY - endY):0.00} over 1.5s, positive means falling");

            NotificationManager.SendNotification("World state written to the log", 6000);
        }

        private static float RigHeight()
        {
            try
            {
                return GorillaTagger.Instance != null && GorillaTagger.Instance.bodyCollider != null
                    ? GorillaTagger.Instance.bodyCollider.transform.position.y
                    : float.NaN;
            }
            catch { return float.NaN; }
        }

        private static string WorldDumpLine(string tag, float rigY)
        {
            try
            {
                Scene active = SceneManager.GetActiveScene();
                string scenes = "";

                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    Scene scene = SceneManager.GetSceneAt(i);
                    GameObject[] roots = scene.GetRootGameObjects();
                    string names = "";

                    for (int r = 0; r < roots.Length && r < 40; r++)
                        names += (r == 0 ? "" : ", ") + (roots[r].activeSelf ? roots[r].name : roots[r].name + "(off)");

                    scenes += $" [{scene.name} loaded={scene.isLoaded} roots={roots.Length}: {names}]";
                }

                ZoneManagement zoneManager = ZoneManagement.instance;
                List<GTZone> zones = zoneManager != null ? zoneManager.activeZones : null;
                string zoneInfo = "none";

                if (zones != null && zones.Count > 0)
                {
                    string parts = "";
                    int index = 0;

                    foreach (GTZone zone in zones)
                    {
                        bool loaded = false;
                        try { loaded = zoneManager.IsSceneLoaded(zone); } catch { }

                        int zoneRoots = -1;
                        try
                        {
                            GameObject[] roots = zoneManager.GetZoneData(zone).rootGameObjects;
                            zoneRoots = roots == null ? -1 : roots.Length;
                        }
                        catch { }

                        parts += (index++ == 0 ? "" : ", ") + $"{zone}(loaded={loaded} roots={zoneRoots})";
                    }

                    zoneInfo = parts;
                }

                bool masterConnected = false;
                try { masterConnected = GorillaComputer.instance != null && GorillaComputer.instance.isConnectedToMaster; } catch { }

                return $"WorldDump[{tag}]: rigY={rigY:0.00} scene={active.name} scenes={scenes} zones={zoneInfo} environment={FindEnvironment()} netState={(NetworkSystem.Instance != null ? NetworkSystem.Instance.netState.ToString() : "none")} photon={PhotonNetwork.NetworkClientState} region={PhotonNetwork.CloudRegion} masterConnected={masterConnected}";
            }
            catch (Exception e)
            {
                return $"WorldDump[{tag}] failed: {e}";
            }
        }

        private static string FindEnvironment()
        {
            try
            {
                List<string> found = new List<string>();
                int visited = 0;

                foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    if (root == null)
                        continue;

                    if (root.name == "Environment Objects")
                        found.Add($"root Environment Objects active={root.activeSelf}");

                    WalkForEnvironment(root.transform, found, ref visited);
                }

                return found.Count == 0 ? "nothing named Environment Objects or LocalObjects_Prefab in the active scene" : string.Join(" | ", found);
            }
            catch (Exception e) { return $"scan failed: {e.Message}"; }
        }

        private static void WalkForEnvironment(Transform target, List<string> found, ref int visited)
        {
            if (visited > 60000 || found.Count >= 6)
                return;

            for (int i = 0; i < target.childCount; i++)
            {
                Transform child = target.GetChild(i);
                visited++;

                if (child.name == "LocalObjects_Prefab" || child.name == "TriggerZones_Prefab")
                    found.Add($"{child.name} activeInHierarchy={child.gameObject.activeInHierarchy} activeSelf={child.gameObject.activeSelf}");

                WalkForEnvironment(child, found, ref visited);
            }
        }

        public static void JoinRandom()
        {
            if (PhotonNetwork.InRoom)
            {
                NetworkSystem.Instance.ReturnToSinglePlayer();
                CoroutineManager.instance.StartCoroutine(JoinRandomDelay());
                return;
            }

            GorillaNetworkJoinTrigger trigger = PhotonNetworkController.Instance.currentJoinTrigger ?? GorillaComputer.instance.GetJoinTriggerForZone("forest");
            PhotonNetworkController.Instance.AttemptToJoinPublicRoom(trigger);
        }

        public static IEnumerator JoinRandomDelay()
        {
            yield return new WaitForSeconds(1.5f);
            JoinRandom();
        }

        public static async Task ForceCreateRoom(string name, RoomConfig options)
        {
            if (NetworkSystem.Instance.InRoom)
                await NetworkSystem.Instance.ReturnToSinglePlayer();

            await (NetworkSystem.Instance as NetworkSystemPUN).TryCreateRoom(name, options);
        }

        public static bool instantCreate;
        public static void CreateRoom(string roomName, bool isPublic, JoinType roomJoinType = JoinType.Solo)
        {
            var netTrigger = PhotonNetworkController.Instance.currentJoinTrigger ?? GorillaComputer.instance.GetJoinTriggerForZone("forest");
            RoomConfig roomConfig = new RoomConfig
            {
                createIfMissing = true,
                isJoinable = true,
                isPublic = isPublic,
                MaxPlayers = RoomSystem.GetRoomSizeForCreate(netTrigger.zone, Enum.Parse<GameModeType>(GorillaComputer.instance.currentGameMode.Value, true), !isPublic, SubscriptionManager.IsLocalSubscribed()),
                CustomProps = new Hashtable
                {
                    { "gameMode", netTrigger.GetFullDesiredGameModeString() },
                    { "platform", PhotonNetworkController.Instance.platformTag },
                    { "queueName", GorillaComputer.instance.currentQueue },
                    { "language", LocalisationManager.CurrentLanguage.ToString() },
                    { "fan_club", SubscriptionManager.IsLocalSubscribed() ? "true" : "false" }
                }
            };


            PhotonNetworkController.Instance.currentJoinType = roomJoinType;

            if (roomJoinType == JoinType.JoinWithParty || roomJoinType == JoinType.ForceJoinWithParty)
                Task.Run(PhotonNetworkController.Instance.SendPartyFollowCommands);

            switch (roomJoinType)
            {
                case JoinType.JoinWithNearby:
                case JoinType.JoinWithElevator:
                    roomConfig.SetFriendIDs(PhotonNetworkController.Instance.FriendIDList);
                    break;
                case JoinType.JoinWithParty:
                case JoinType.ForceJoinWithParty:
                    roomConfig.SetFriendIDs(FriendshipGroupDetection.Instance.PartyMemberIDs.ToList());
                    break;
            }

            if (instantCreate)
            {
                (NetworkSystem.Instance as NetworkSystemPUN).internalState = NetworkSystemPUN.InternalState.Searching_Creating;
                _ = ForceCreateRoom(roomName, roomConfig);
            }
            else
                NetworkSystem.Instance.ConnectToRoom(roomName, roomConfig);
        }

        public static void BroadcastRoom(string roomName, bool create, string key, string shuffler)
        {
            string text = NetworkSystem.ShuffleRoomName(roomName, shuffler.Substring(2, 8), true) + "|" + NetworkSystem.ShuffleRoomName("ABCDEFGHIJKLMNPQRSTUVWXYZ123456789".Substring(NetworkSystem.Instance.currentRegionIndex, 1), shuffler[..2], true);

            BroadcastMyRoomRequest broadcastMyRoomRequest = new BroadcastMyRoomRequest
            {
                KeyToFollow = key,
                RoomToJoin = text,
                Set = create
            };

            GorillaServer.Instance.BroadcastMyRoom(broadcastMyRoomRequest, delegate {}, delegate { });
        }

        // The code below is fully safe. I know, it seems suspicious.
        public static void RestartGame()
        {
            string logoLines = PluginInfo.Logo.Split(@"
")
                .Aggregate("", (current, line) => current + (Environment.NewLine + "echo      " + line));

            string restartScript = @"@echo off
title ii Reborn
color 0E

cls
echo." + logoLines + @"
echo.

echo Your game is restarting, please wait...
echo.

:WAIT_LOOP
tasklist /FI ""IMAGENAME eq Gorilla Tag.exe"" | find /I ""Gorilla Tag.exe"" >nul
if %ERRORLEVEL%==0 (
    timeout /t 1 >nul
    goto WAIT_LOOP
)

start steam://run/1533390
exit";
            
            string fileName = $"{PluginInfo.BaseDirectory}/RestartScript.bat";

            File.WriteAllText(fileName, restartScript);

            string filePath = FileUtilities.GetGamePath() + "/" + fileName;
            Process.Start(filePath);
            Application.Quit();
        }

        public static void OpenGorillaTagFolder()
        {
            string filePath = Assembly.GetExecutingAssembly().Location.Split("BepInEx\\")[0];
            Process.Start(filePath);
        }

        private static DiscordRpcClient discord;
        private static DateTime? startTime;
        private static DateTime? endTime;
        private static float updateTime;
        private static float discordCheckTime;
        private static bool discordMissing;

        public static bool showPublicRoomCode = true;

        public static void DiscordRPC()
        {
            if (discord == null)
            {
                if (discordMissing && Time.time < discordCheckTime)
                    return;

                discordCheckTime = Time.time + 30f;

                if (!DiscordIsRunning())
                {
                    if (!discordMissing)
                    {
                        discordMissing = true;
                        LogManager.Log("Discord is not running, the Discord RPC is paused until it starts");
                    }

                    return;
                }

                discordMissing = false;

                discord = new DiscordRpcClient(PluginInfo.DiscordAppId, -1, new DiscordLogManager(LogLevel.Trace), false);

                discord.Initialize();
            }

            discord.Invoke();

            if (NetworkSystem.Instance.InRoom)
            {
                endTime = null;

                if (startTime == null)
                    startTime = DateTime.UtcNow;
            }
            else
            {
                startTime = null;

                if (endTime == null)
                    endTime = DateTime.UtcNow;
            }

            if (Time.time > updateTime)
            {
                updateTime = Time.time + 1f;
                bool inRoom = NetworkSystem.Instance.InRoom;
                string roomName = "-";
                if (inRoom)
                {
                    bool isPrivate = PhotonNetwork.CurrentRoom != null && !PhotonNetwork.CurrentRoom.IsVisible;
                    roomName = (isPrivate || !showPublicRoomCode) ? "HIDDEN" : NetworkSystem.Instance.RoomName;
                }

                string smallImageKey = inRoom ? PluginInfo.DiscordSmallImageKeyOnline : PluginInfo.DiscordSmallImageKeyOffline;
                Managers.DiscordRPC.Assets assets = null;

                if (!string.IsNullOrEmpty(PluginInfo.DiscordLargeImageKey) || !string.IsNullOrEmpty(smallImageKey))
                {
                    assets = new Managers.DiscordRPC.Assets();

                    if (!string.IsNullOrEmpty(PluginInfo.DiscordLargeImageKey))
                    {
                        assets.LargeImageKey = PluginInfo.DiscordLargeImageKey;
                        assets.LargeImageText = "ii Reborn";
                    }

                    if (!string.IsNullOrEmpty(smallImageKey))
                    {
                        assets.SmallImageKey = smallImageKey;
                        assets.SmallImageText = inRoom ? "Online" : "Offline";
                    }
                }

                try
                {
                    discord.SetPresence(new RichPresence
                    {
                        Details = inRoom ? (GorillaGameManager.instance != null ? $"Playing {GorillaGameManager.instance.GameType().ToString().ToLower()}" : "Playing in a room") : "Playing alone",
                        State = inRoom && PhotonNetwork.CurrentRoom != null ? $"Room: {roomName} ({PhotonNetwork.PlayerList.Length}/{PhotonNetwork.CurrentRoom.MaxPlayers})" : (inRoom ? $"Room: {roomName}" : "Not in a room"),
                        Assets = assets,
                        Timestamps = inRoom ? new Timestamps
                        {
                            Start = startTime ?? endTime ?? DateTime.UtcNow
                        } : null
                    });
                }
                catch (Exception e)
                {
                    LogManager.LogError($"Failed to update the Discord presence at {e.StackTrace}: {e.Message}");
                }
            }
        }

        public static void DisableDiscordRPC()
        {
            if (discord == null)
                return;

            try
            {
                discord.ClearPresence();
                discord.Dispose();
            }
            catch (Exception e)
            {
                LogManager.LogError($"Failed to shut down Discord RPC at {e.StackTrace}: {e.Message}");
            }

            discord = null;
            discordMissing = false;
        }

        private static bool DiscordIsRunning()
        {
            return true;
        }




        public static string Title => iiMenu.Managers.SmtcReader.Current().Title;
        public static string Artist => iiMenu.Managers.SmtcReader.Current().Artist;
        public static bool Paused => iiMenu.Managers.SmtcReader.Current().Paused;
        public static bool ValidData => iiMenu.Managers.SmtcReader.Current().HasData;
        public static float StartTime => iiMenu.Managers.SmtcReader.Current().Start;
        public static float EndTime => iiMenu.Managers.SmtcReader.Current().End;
        public static float ElapsedTime => iiMenu.Managers.SmtcReader.Current().Position;
        
        public static void EnsureIntegrationProgram() { iiMenu.Managers.SmtcReader.Begin(); }
        public static System.Collections.IEnumerator UpdateDataCoroutinePublic(float delay = 0f) { yield break; }

        private static byte[] lastArtBytes;
        private static UnityEngine.Texture2D _icon = new UnityEngine.Texture2D(2, 2);
        public static UnityEngine.Texture2D Icon
        {
            get
            {
                var snap = iiMenu.Managers.SmtcReader.Current();
                if (snap.Art != lastArtBytes)
                {
                    lastArtBytes = snap.Art;
                    if (snap.Art != null)
                    {
                        if (_icon == null) _icon = new UnityEngine.Texture2D(2, 2);
                        bool success = _icon.LoadImage(snap.Art);
                        if (!success) { UnityEngine.Debug.LogError("Failed to LoadImage for SMTC Art! Length: " + snap.Art.Length); }
                    }
                    else
                        _icon = null;
                }
                return _icon;
            }
        }

        // Credits to The-Graze/MusicControls for control methods
        internal enum VirtualKeyCodes : uint
        {
            NEXT_TRACK = 0xB0,
            PREVIOUS_TRACK = 0xB1,
            PLAY_PAUSE = 0xB3,
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, CallingConvention = CallingConvention.StdCall)]
        internal static extern void keybd_event(uint bVk, uint bScan, uint dwFlags, uint dwExtraInfo);
        internal static void SendKey(VirtualKeyCodes virtualKeyCode) => keybd_event((uint)virtualKeyCode, 0, 0, 0);

        public static void PreviousTrack()
        {
            
            
            SendKey(VirtualKeyCodes.PREVIOUS_TRACK);
        }

        public static void PauseTrack()
        {
            
            SendKey(VirtualKeyCodes.PLAY_PAUSE);
        }

        public static void SkipTrack()
        {
            
            
            SendKey(VirtualKeyCodes.NEXT_TRACK);
        }

        public static float musicPlayerDataDelay;
        private static float inputDelay;

        private static GameObject mediaIcon;

        private static TextMeshPro mediaText;

        private static TMP_SpriteAsset _mediaSpriteSheet;
        public static TMP_SpriteAsset MediaSpriteSheet
        {
            get
            {
                if (_mediaSpriteSheet == null)
                {
                    _mediaSpriteSheet = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                    _mediaSpriteSheet.name = "iiMenu_SpriteSheet";

                    var textureList = new List<Texture2D>();
                    var spriteDataList = new List<(string name, int index)>();

                    void AddSprite(string name, Texture2D tex)
                    {
                        spriteDataList.Add((name, textureList.Count));
                        textureList.Add(tex);
                    }

                    AddSprite("Pause", LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Important/pause.png", $"Images/Mods/Important/pause.png"));

                    int maxSize = 512;
                    Texture2D spriteSheet = new Texture2D(maxSize, maxSize);
                    Rect[] rects = spriteSheet.PackTextures(textureList.ToArray(), 2, maxSize);

                    _mediaSpriteSheet.spriteSheet = spriteSheet;
                    _mediaSpriteSheet.material = new Material(Shader.Find("TextMeshPro/Sprite"))
                    {
                        mainTexture = spriteSheet
                    };

                    _mediaSpriteSheet.spriteInfoList = new List<TMP_Sprite>();
                    Traverse.Create(_mediaSpriteSheet).Field("m_Version").SetValue("1.1.0"); // TextMeshPro kills itself unless this is set.

                    _mediaSpriteSheet.spriteGlyphTable.Clear();
                    for (int i = 0; i < spriteDataList.Count; i++)
                    {
                        var rect = rects[i];

                        var glyph = new TMP_SpriteGlyph
                        {
                            index = (uint)i,
                            metrics = new GlyphMetrics(
                                width: rect.width * spriteSheet.width,
                                height: rect.height * spriteSheet.height,
                                bearingX: -(rect.width * spriteSheet.width) / 2f,
                                bearingY: rect.height * spriteSheet.height * 0.8f,
                                advance: rect.width * spriteSheet.width
                            ),
                            glyphRect = new GlyphRect(
                                x: (int)(rect.x * spriteSheet.width),
                                y: (int)(rect.y * spriteSheet.height),
                                width: (int)(rect.width * spriteSheet.width),
                                height: (int)(rect.height * spriteSheet.height)
                            ),
                            scale = 1f,
                            atlasIndex = 0
                        };
                        _mediaSpriteSheet.spriteGlyphTable.Add(glyph);
                    }

                    _mediaSpriteSheet.spriteCharacterTable.Clear();
                    for (int i = 0; i < spriteDataList.Count; i++)
                    {
                        var (name, _) = spriteDataList[i];

                        var character = new TMP_SpriteCharacter(0xFFFE, _mediaSpriteSheet.spriteGlyphTable[i])
                        {
                            name = name,
                            scale = 1f,
                            glyphIndex = (uint)i
                        };
                        _mediaSpriteSheet.spriteCharacterTable.Add(character);
                    }

                    _mediaSpriteSheet.UpdateLookupTables();
                }
                return _mediaSpriteSheet;
            }
        }

        public static void MediaIntegration()
        {
            iiMenu.Managers.SmtcReader.Begin();
            var snap = iiMenu.Managers.SmtcReader.Current();
            

            {


                if (mediaText == null)
                {
                    GameObject textHolder = new GameObject("iiMenu_MediaText");

                    TextMeshPro text = textHolder.GetOrAddComponent<TextMeshPro>();
                    text.color = Color.white;
                    text.fontSize = 0.75f;
                    text.fontStyle = activeFontStyle;
                    text.font = activeFont;
                    text.alignment = TextAlignmentOptions.Left;
                    text.spriteAsset = MediaSpriteSheet;
                    text.margin = new Vector4(0.5f, 0, 0, 0);

                    if (text != null && text.fontMaterial != null)
                        text.fontMaterial.shader = TextMeshProExtensions.TmpShader;

                    mediaText = text;
                }

                mediaText.transform.localScale = Vector3.one * VRRig.LocalRig.scaleFactor;
                mediaText.transform.position = GorillaTagger.Instance.headCollider.transform.TransformPoint(new Vector3(-0.35f, 0.2f, 1f));
                mediaText.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                mediaText.transform.Rotate(0f, 180f, 0f);
                mediaText.transform.position += mediaText.transform.right * mediaText.bounds.size.x;

                FollowMenuSettings(mediaText);

                float clampedElapsed = Mathf.Clamp(snap.Position, snap.Start, snap.End);
                mediaText.text =
                    $@"{snap.Artist} - {snap.Title}
{(snap.Paused ? "  <sprite name=\"Pause\"> " : "")}{Mathf.Floor(clampedElapsed / 60)}:{Mathf.Floor(clampedElapsed % 60):00} - {Mathf.Floor(snap.End / 60)}:{Mathf.Floor(snap.End % 60):00}";



                if (!snap.Paused)
                    

                if (Time.time > inputDelay)
                {
                    if (Mathf.Abs(leftJoystick.x) > 0.5f)
                    {
                        inputDelay = Time.time + 0.5f;
                        PlayButtonSound(null, true, true);

                        if (leftJoystick.x > 0f)
                            SkipTrack();
                        else
                            PreviousTrack();
                    }

                    if (leftJoystickClick)
                    {
                        inputDelay = Time.time + 0.5f;
                        PlayButtonSound(null, true, true);

                        PauseTrack();
                    }
                }


            }
        }

        public static void DisableMediaIntegration()
        {
            iiMenu.Managers.SmtcReader.End();

            if (mediaIcon != null)
                Object.Destroy(mediaIcon);

            if (mediaText != null)
                Object.Destroy(mediaText.gameObject);

            mediaIcon = null;
            mediaText = null;
        }

        #pragma warning disable CS0618 // Type or member is obsolete
        private static bool wasenabled = true;

        public static void EnableFPC()
        {
            if (TPC != null)
                wasenabled = TPC.gameObject.transform.Find("CM vcam1").GetComponent<CinemachineVirtualCamera>().enabled;
        }

        public static float zoomFOV = 35f;
        public static void MoveFPC()
        {
            if (TPC != null)
            {
                if (menu != null && !XRSettings.isDeviceActive)
                    return;

                float FOV = 90f;
                if (Input.GetKey(KeyCode.C))
                {
                    Vector2 scroll = Mouse.current != null ? Mouse.current.scroll.ReadValue() : Vector2.zero;
                    zoomFOV += -scroll.y * 5f;
                    zoomFOV = Mathf.Clamp(zoomFOV, 10f, 90f);
                    TPC.fieldOfView = Mathf.Lerp(TPC.fieldOfView, zoomFOV, 0.1f);
                }
                else
                {
                    zoomFOV = 35f;
                    TPC.fieldOfView = Mathf.Lerp(TPC.fieldOfView, FOV, 0.1f);
                }
                TPC.gameObject.transform.Find("CM vcam1").GetComponent<CinemachineVirtualCamera>().enabled = false;
                TPC.gameObject.transform.position = Input.GetKey(KeyCode.C) ? Vector3.Lerp(TPC.transform.position, GorillaTagger.Instance.headCollider.transform.position, 0.1f) : GorillaTagger.Instance.headCollider.transform.position;
                TPC.gameObject.transform.rotation = Quaternion.Lerp(TPC.transform.rotation, GorillaTagger.Instance.headCollider.transform.rotation, 0.075f);
            }
        }

        public static void DisableFPC()
        {
            if (TPC != null)
            {
                TPC.GetComponent<Camera>().fieldOfView = 60f;
                TPC.gameObject.transform.Find("CM vcam1").GetComponent<CinemachineVirtualCamera>().enabled = wasenabled;
            }
        }
        #pragma warning restore CS0618 // Type or member is obsolete

        public static void ForceEnableHands(bool enabled = true)
        {
            if (!XRSettings.isDeviceActive)
                return;

            ConnectedControllerHandler.Instance.overrideLeftEnable = enabled;
            ConnectedControllerHandler.Instance.overrideRightEnable = enabled;

            ConnectedControllerHandler.Instance.UpdateControllerStates();
        }

        private static bool reportMenuToggle;
        public static void OculusReportMenu()
        {
            if (leftPrimary && !reportMenuToggle)
            {
                GorillaMetaReport metaReporting = GetObject("Miscellaneous Scripts").transform.Find("MetaReporting").GetComponent<GorillaMetaReport>();
                metaReporting.gameObject.SetActive(true);
                metaReporting.enabled = true;

                metaReporting.StartOverlay();
            }
            reportMenuToggle = leftPrimary;
        }

        private static bool acceptedTOS;
        public static void AcceptTOS()
        {
            GameObject RoomObject = GetObject("Miscellaneous Scripts/PrivateUIRoom_HandRays");
            if (RoomObject == null)
                return;

            HandRayController HandRayController = RoomObject.GetComponent<HandRayController>();
            PrivateUIRoom PrivateUIRoom = RoomObject.GetComponent<PrivateUIRoom>();

            if (!acceptedTOS && PrivateUIRoom.inOverlay)
            {
                HandRayController.DisableHandRays();

                PrivateUIRoom.StopOverlay();

                if (!TOSPatches.enabled)
                {
                    GorillaTagger.Instance.tapHapticStrength = 0.5f;
                    GorillaSnapTurn.LoadSettingsFromCache();
                    TOSPatches.enabled = true;
                }

                acceptedTOS = true;
            }

            if (RoomObject.activeSelf)
                RoomObject.SetActive(false);
        }
        
        public static IEnumerator RedeemShinyRocks()
        {
            Task<GetPlayerData_Data> newSessionDataTask = KIDManager.TryGetPlayerData(true); 

            while (!newSessionDataTask.IsCompleted)
                yield return null;
            if (newSessionDataTask.IsFaulted)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> Failed to redeem shiny rocks.");
                yield break;
            }

            GetPlayerData_Data newSessionData = newSessionDataTask.Result;
            if (newSessionData.responseType == GetSessionResponseType.NOT_FOUND)
            {
                Task optInTask = KIDManager.Server_OptIn();

                while (!optInTask.IsCompleted)
                    yield return null;
                if (optInTask.IsFaulted)
                {
                    NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> Failed to redeem shiny rocks.");
                    yield break;
                }

                NotificationManager.SendNotification("<color=grey>[</color><color=green>SUCCESS</color><color=grey>]</color> Successfully redeemed shiny rocks!");
                CosmeticsController.instance.GetCurrencyBalance();
            }
            else
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You have already redeemed the shiny rocks.");
            yield break;
        }

        public static void JoinDiscord() =>
            Process.Start(serverLink);

        public static void CopyPlayerPosition()
        {
            string text = "Body\n";
            Transform p = GorillaTagger.Instance.bodyCollider.transform;
            text += $"new Vector3({p.position.x}f, {p.position.y}f, {p.position.z}f);";
            text += $"new Quaternion({p.rotation.x}f, {p.rotation.y}f, {p.rotation.z}f, {p.rotation.w}f);\n\n";

            text += "Head\n";
            p = GorillaTagger.Instance.headCollider.transform;
            text += $"new Vector3({p.position.x}f, {p.position.y}f, {p.position.z}f);";
            text += $"new Quaternion({p.rotation.x}f, {p.rotation.y}f, {p.rotation.z}f, {p.rotation.w}f);\n\n";

            text += "Left Hand\n";
            p = VRRig.LocalRig.leftHand.rigTarget.transform;
            text += $"new Vector3({p.position.x}f, {p.position.y}f, {p.position.z}f);";
            text += $"new Quaternion({p.rotation.x}f, {p.rotation.y}f, {p.rotation.z}f, {p.rotation.w}f);\n\n";

            text += "Right Hand\n";
            p = VRRig.LocalRig.rightHand.rigTarget.transform;
            text += $"new Vector3({p.position.x}f, {p.position.y}f, {p.position.z}f);";
            text += $"new Quaternion({p.rotation.x}f, {p.rotation.y}f, {p.rotation.z}f, {p.rotation.w}f);";

            GUIUtility.systemCopyBuffer = text;
        }

        public static GameObject physicalQuitBox;
        public static void PhysicalQuitbox()
        {
            GameObject quitBox = GetObject("Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/QuitBox");
            physicalQuitBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
            physicalQuitBox.transform.position = quitBox.transform.position;
            physicalQuitBox.transform.rotation = quitBox.transform.rotation;
            physicalQuitBox.transform.localScale = quitBox.transform.localScale;
            physicalQuitBox.GetComponent<Renderer>().material = CustomBoardManager.BoardMaterial;

            quitBox.SetActive(false);
        }

        public static void DisablePhysicalQuitbox()
        {
            Object.Destroy(physicalQuitBox);
            GetObject("Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/QuitBox").SetActive(true);
        }

        public static void BlockOnMute()
        {
            bool selfTagged = VRRig.LocalRig.IsTagged();
            foreach (VRRig rig in VRRigCache.ActiveRigs.Where(rig => !rig.IsLocal() && rig.muted))
            {
                if (GameModeUtilities.InfectedList().Count <= 0 || (selfTagged ? !rig.IsTagged() : rig.IsTagged()))
                    rig.transform.position = rig.syncPos - (Vector3.up * 99999f);
            }
        }

        public static void DisablePitchScaling()
        {
            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                vrrig.voicePitchForRelativeScale = new AnimationCurve(
                    new Keyframe(0f, 1f, 0f, 0f),
                    new Keyframe(1f, 1f, 0f, 0f)
                );
            }
        }

        public static void EnablePitchScaling()
        {
            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
                vrrig.voicePitchForRelativeScale = VRRig.LocalRig.voicePitchForRelativeScale;
        }

        public static void DisableMouthMovement()
        {
            VRRig.LocalRig.shouldSendSpeakingLoudness = false;
            LoudnessPatch.enabled = true;
        }

        public static void EnableMouthMovement()
        {
            VRRig.LocalRig.shouldSendSpeakingLoudness = true;
            LoudnessPatch.enabled = false;
        }

        private static float lastTime;
        public static void CapFPS(int fps)
        {
            float targetDelta = 1f / fps;
            float elapsed = Time.realtimeSinceStartup - lastTime;

            if (elapsed < targetDelta)
            {
                int sleepMs = Mathf.FloorToInt((targetDelta - elapsed) * 1000);
                if (sleepMs > 0)
                    Thread.Sleep(sleepMs);
            }

            lastTime = Time.realtimeSinceStartup;
        }

        public static void UncapFPS()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = int.MaxValue;
        }

        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int vKey);
        private static bool wasDown;
        internal static bool mouseUnlocked;

        public static void PCButtonClick()
        {
            if (Input.GetKeyDown(KeyCode.RightShift))
                mouseUnlocked = !mouseUnlocked;

            if (!iiMenu.Menu.Main.MenuWantsCursor)
            {
                CursorLockMode desiredLock = mouseUnlocked ? CursorLockMode.None : CursorLockMode.Locked;
                if (Cursor.lockState != desiredLock)
                    Cursor.lockState = desiredLock;
                if (Cursor.visible != mouseUnlocked)
                    Cursor.visible = mouseUnlocked;
            }

            bool isDown = (GetAsyncKeyState(0x01) & 0x8000) != 0;
            bool clicked = isDown && !wasDown;
            wasDown = isDown;

            if (!clicked || GunPointer != null) return;
            
            Camera cam = null;
            foreach (Camera c in Camera.allCameras)
                if (c.isActiveAndEnabled && c.stereoTargetEye == StereoTargetEyeMask.None && c.targetTexture == null) { cam = c; break; }
            
            cam = cam ?? iiMenu.Menu.Main.MainCam ?? (Camera.allCamerasCount > 0 ? Camera.allCameras[0] : null);
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            ray.origin += ray.direction * 0.1f;

            RaycastHit[] hits = Physics.RaycastAll(ray, 1000f, Physics.AllLayers, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null) continue;

                iiMenu.Classes.Menu.ButtonCollider bc = hit.collider.GetComponent<iiMenu.Classes.Menu.ButtonCollider>();
                if (bc != null)
                {
                    bc.PressFromMouse();
                    break;
                }

                MonoBehaviour[] scripts = hit.collider.GetComponentsInParent<MonoBehaviour>();
                bool isBtn = false;

                foreach (var s in scripts)
                    if (s != null && (s.GetType().Name.Contains("Button") || s.GetType().Name.Contains("Pressable"))) { isBtn = true; break; }

                if (isBtn)
                {
                    GameObject iireborn = new GameObject("iireborn");
                    iireborn.transform.position = hit.point;
                    Collider col = iireborn.AddComponent<SphereCollider>();
                    col.isTrigger = true;
                    iireborn.AddComponent<Rigidbody>().isKinematic = true;
                    iireborn.AddComponent<GorillaTriggerColliderHandIndicator>();

                    hit.collider.SendMessageUpwards("OnTriggerEnter", col, SendMessageOptions.DontRequireReceiver);
                    foreach (var s in scripts)
                        if (s != null) s.GetType().GetMethod("OnTriggerEnter", (BindingFlags)54)?.Invoke(s, new object[] { col });

                    Object.Destroy(iireborn, 0.1f);
                    break;
                }
            }
        }

        public static void DisablePCButtonClick()
        {
            if (mouseUnlocked)
            {
                mouseUnlocked = false;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private static bool wasMenuGunPressed;

        public static void MenuGunPointer()
        {
            var (Ray, pointer) = iiMenu.Menu.Main.RenderGun(1 << 5 | 1 << 0);
            bool isPressed = iiMenu.Menu.Main.GetGunInput(true);

            if (isPressed && !wasMenuGunPressed)
            {
                if (Ray.collider != null)
                {
                    iiMenu.Classes.Menu.ButtonCollider bc = Ray.collider.GetComponent<iiMenu.Classes.Menu.ButtonCollider>();
                    if (bc != null)
                    {
                        bc.PressFromMouse();
                    }
                    else
                    {
                        MonoBehaviour[] scripts = Ray.collider.GetComponentsInParent<MonoBehaviour>();
                        bool isBtn = false;

                        foreach (var s in scripts)
                            if (s != null && (s.GetType().Name.Contains("Button") || s.GetType().Name.Contains("Pressable"))) { isBtn = true; break; }

                        if (isBtn)
                        {
                            GameObject iireborn = new GameObject("iireborn");
                            iireborn.transform.position = Ray.point;
                            Collider col = iireborn.AddComponent<SphereCollider>();
                            col.isTrigger = true;
                            iireborn.AddComponent<Rigidbody>().isKinematic = true;
                            iireborn.AddComponent<GorillaTriggerColliderHandIndicator>();

                            Ray.collider.SendMessageUpwards("OnTriggerEnter", col, SendMessageOptions.DontRequireReceiver);
                            foreach (var s in scripts)
                                if (s != null) s.GetType().GetMethod("OnTriggerEnter", (System.Reflection.BindingFlags)54)?.Invoke(s, new object[] { col });

                            UnityEngine.Object.Destroy(iireborn, 0.1f);
                        }
                    }
                }
            }
            wasMenuGunPressed = isPressed;
        }

        public static void PCControllerEmulation()
        {
            KeyCode rightPrim = Settings.pcBindings[Settings.ControllerBinding.RightPrimaryButton];
            KeyCode rightSec = Settings.pcBindings[Settings.ControllerBinding.RightSecondaryButton];
            KeyCode leftPrim = Settings.pcBindings[Settings.ControllerBinding.LeftPrimaryButton];
            KeyCode leftSec = Settings.pcBindings[Settings.ControllerBinding.LeftSecondaryButton];
            KeyCode lGrip = Settings.pcBindings[Settings.ControllerBinding.LeftGrip];
            KeyCode rGrip = Settings.pcBindings[Settings.ControllerBinding.RightGrip];
            KeyCode lTrig = Settings.pcBindings[Settings.ControllerBinding.LeftTrigger];
            KeyCode rTrig = Settings.pcBindings[Settings.ControllerBinding.RightTrigger];

            ControllerInputPoller.instance.rightControllerPrimaryButton |= Input.GetKey(rightPrim);
            ControllerInputPoller.instance.rightControllerSecondaryButton |= Input.GetKey(rightSec);

            ControllerInputPoller.instance.leftControllerPrimaryButton |= Input.GetKey(leftPrim);
            ControllerInputPoller.instance.leftControllerSecondaryButton |= Input.GetKey(leftSec);

            ControllerInputPoller.instance.leftGrab |= Input.GetKey(lGrip);
            ControllerInputPoller.instance.leftControllerGripFloat += Input.GetKey(lGrip) ? 1f : 0f;

            ControllerInputPoller.instance.rightGrab |= Input.GetKey(rGrip);
            ControllerInputPoller.instance.rightControllerGripFloat += Input.GetKey(rGrip) ? 1f : 0f;

            ControllerInputPoller.instance.rightControllerTriggerButton |= Input.GetKey(rTrig);
            ControllerInputPoller.instance.rightControllerIndexFloat += Input.GetKey(rTrig) ? 1f : 0f;

            ControllerInputPoller.instance.leftControllerTriggerButton |= Input.GetKey(lTrig);
            ControllerInputPoller.instance.leftControllerIndexFloat += Input.GetKey(lTrig) ? 1f : 0f;
        }

        public static void ConnectToRegion(string region)
        {
            string currentRegion = PhotonNetwork.CloudRegion;
            if (!string.IsNullOrEmpty(currentRegion))
                currentRegion = currentRegion.Replace("/*", "");

            if (currentRegion != region)
                PhotonNetwork.ConnectToRegion(region);

            NetworkSystem.Instance.currentRegionIndex = Array.IndexOf(NetworkSystem.Instance.regionNames, region);

            NetworkSystemPUN punNetwork = (NetworkSystemPUN)NetworkSystem.Instance;
            for (int i = 0; i < punNetwork.regionData.Length; i++)
            {
                NetworkRegionInfo regionInfo = punNetwork.regionData[i];
                regionInfo.pingToRegion = Array.IndexOf(NetworkSystem.Instance.regionNames, regionInfo) == i ? 0 : 9999;
            }
        }

        private static bool lastTagLag;
        public static void TagLagDetector()
        {
            if (PhotonNetwork.InRoom && !NetworkSystem.Instance.IsMasterClient)
            {
                VRRig masterRig = PhotonNetwork.MasterClient.VRRig();
                bool thereIsTagLag = masterRig.GetTruePing() > 1000;

                switch (thereIsTagLag)
                {
                    case true when !lastTagLag:
                        NotificationManager.SendNotification("<color=grey>[</color><color=red>TAG LAG</color><color=grey>]</color> There is currently tag lag.");
                        break;
                    case false when lastTagLag:
                        NotificationManager.SendNotification("<color=grey>[</color><color=green>TAG LAG</color><color=grey>]</color> There is no longer tag lag.");
                        break;
                }

                lastTagLag = thereIsTagLag;
            } else
            {
                if (lastTagLag)
                    NotificationManager.SendNotification("<color=grey>[</color><color=green>TAG LAG</color><color=grey>]</color> There is no longer tag lag.");
                lastTagLag = false;
            }
        }

        private static bool lastSteam;
        public static void SteamDetector()
        {
            bool playerOnSteam = VRRigCache.ActiveRigs.Any(vrrig => !vrrig.IsLocal() && vrrig.IsSteam());
            if (playerOnSteam && !lastSteam)
            {
                VRRig vrrig = VRRigCache.ActiveRigs.First(vrrig => !vrrig.IsLocal() && vrrig.IsSteam());
                NotificationManager.SendNotification($"<color=grey>[</color><color=red>STEAM</color><color=grey>]</color> {vrrig.GetName()} is on Steam.");

                Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Safety/steam.ogg", "Audio/Mods/Safety/steam.ogg"), buttonClickVolume / 10f);
            }

            lastSteam = playerOnSteam;
        }

        public static string RandomRoomName()
        {
            while (true)
            {
                string text = RandomString();
                if (GorillaComputer.instance.CheckAutoBanListForName(text))
                    return text;
            }
        }
    }
}
