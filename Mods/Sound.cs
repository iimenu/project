/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using ExitGames.Client.Photon;
using GorillaLocomotion;
using iiMenu.Classes.Menu;
using iiMenu.Extensions;
using iiMenu.Managers;
using iiMenu.Menu;
using iiMenu.Patches.Menu;
using Photon.Pun;
using Photon.Realtime;
using Photon.Voice.Unity;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Menu.Main;
using static iiMenu.Utilities.AssetUtilities;
using static iiMenu.Utilities.FileUtilities;
using Random = UnityEngine.Random;

namespace iiMenu.Mods
{
    public static class Sound
    {
        public static bool oldOst;
        private static AudioSource ostSource;
        private static string ostRoom;
        private static string currentOstZone = "";
        private static float ostMusicMuteScan;
        private static bool isLoadingOst;
        private static readonly List<AudioSource> mutedMusicSources = new List<AudioSource>();

        public static void EnableOldOst()
        {
            oldOst = true;
            ostRoom = null;
            currentOstZone = "";
            UpdateOldOst();
        }

        public static void DisableOldOst()
        {
            oldOst = false;
            currentOstZone = "";
            StopOldOst();
        }

        public static void UpdateOldOst()
        {
            if (!oldOst) return;

            try
            {
                string zone = GetCurrentZoneName();
                string room = NetworkSystem.Instance != null ? NetworkSystem.Instance.RoomName : "";

                if (zone != currentOstZone || room != ostRoom)
                {
                    currentOstZone = zone;
                    ostRoom = room;
                    StopOldOst();
                    CoroutineManager.instance.StartCoroutine(LoadOldOst(zone));
                }

                if (Time.time > ostMusicMuteScan)
                {
                    ostMusicMuteScan = Time.time + 0.5f;
                    MuteVanillaMusic();
                }
            }
            catch { }
        }

        private static string GetCurrentZoneName()
        {
            try
            {
                GTZone zone = Important.GetCurrentZone();
                if (zone != GTZone.none)
                {
                    string zn = zone.ToString();
                    return char.ToUpper(zn[0]) + zn.Substring(1);
                }
            }
            catch { }

            try
            {
                if (ZoneManagement.instance != null && ZoneManagement.instance.activeZones != null && ZoneManagement.instance.activeZones.Count > 0)
                {
                    string zn = ZoneManagement.instance.activeZones[ZoneManagement.instance.activeZones.Count - 1].ToString();
                    return char.ToUpper(zn[0]) + zn.Substring(1);
                }
            }
            catch { }

            return "Forest";
        }

        private static string FindOstFile(string zoneName)
        {
            if (string.IsNullOrEmpty(zoneName))
                return null;

            string clean = zoneName.ToLower().Trim();
            string cleanNoS = clean.TrimEnd('s');

            List<string> dirs = new List<string>();
            try
            {
                string gamePath = GetGamePath();
                if (!string.IsNullOrEmpty(gamePath))
                {
                    dirs.Add(Path.Combine(gamePath, PluginInfo.BaseDirectory));
                    dirs.Add(Path.Combine(gamePath, "iiReborn"));
                    dirs.Add(Path.Combine(gamePath, "BepInEx", "plugins", PluginInfo.BaseDirectory));
                    dirs.Add(Path.Combine(gamePath, "BepInEx", "plugins"));
                    dirs.Add(gamePath);

                    string parent = Directory.GetParent(gamePath)?.FullName;
                    if (!string.IsNullOrEmpty(parent))
                    {
                        dirs.Add(Path.Combine(parent, "Gorilla Tag", "iiReborn"));
                        dirs.Add(Path.Combine(parent, "GorillaTag", "iiReborn"));
                    }
                }
            }
            catch { }

            dirs.Add(PluginInfo.BaseDirectory);
            dirs.Add(Path.Combine("BepInEx", "plugins", PluginInfo.BaseDirectory));
            dirs.Add(Path.Combine("BepInEx", "plugins"));

            string[] candidates = new[]
            {
                $"OG{zoneName}OST.mp3",
                $"OG{clean}OST.mp3",
                $"OG{cleanNoS}OST.mp3",
                $"OG{clean}sOST.mp3",
                $"OG{char.ToUpper(clean[0]) + clean.Substring(1)}OST.mp3",
                $"OG{char.ToUpper(cleanNoS[0]) + cleanNoS.Substring(1)}OST.mp3",
                $"OG{char.ToUpper(cleanNoS[0]) + cleanNoS.Substring(1)}sOST.mp3",
                $"OG{zoneName}OST.ogg",
                $"OG{clean}OST.ogg",
                $"OG{cleanNoS}OST.ogg",
                $"OG{zoneName}OST.wav",
                $"OG{clean}OST.wav",
                $"OG{cleanNoS}OST.wav",
                $"{clean}.mp3"
            };

            foreach (string dir in dirs.Distinct())
            {
                if (!Directory.Exists(dir)) continue;

                foreach (string name in candidates)
                {
                    string p = Path.Combine(dir, name);
                    if (File.Exists(p)) return p;
                }

                try
                {
                    foreach (string file in Directory.GetFiles(dir))
                    {
                        string fName = Path.GetFileName(file).ToLower();
                        if ((fName.Contains(clean) || fName.Contains(cleanNoS)) &&
                            (fName.EndsWith(".mp3") || fName.EndsWith(".ogg") || fName.EndsWith(".wav")))
                            return file;
                    }
                }
                catch { }
            }

            return null;
        }

        private static Transform FindMapSpeaker()
        {
            try
            {
                foreach (AudioSource source in Menu.Main.GetAllType<AudioSource>(2f))
                {
                    if (source == null || source == ostSource || !source.gameObject.activeInHierarchy) continue;
                    if (source.GetComponentInParent<VRRig>() != null) continue;

                    if (source.outputAudioMixerGroup != null && source.outputAudioMixerGroup.name.ToLower().Contains("music"))
                        return source.transform;
                }

                GorillaSpeakerLoudness gsl = Menu.Main.GetAllType<GorillaSpeakerLoudness>(2f)
                    .FirstOrDefault(s => s != null && s.GetComponent<VRRig>() == null && s.gameObject.activeInHierarchy && s.speaker != null);
                if (gsl != null)
                    return gsl.transform;
            }
            catch { }
            return null;
        }

        private static IEnumerator LoadOldOst(string zone)
        {
            if (isLoadingOst)
                yield break;

            isLoadingOst = true;
            string path = FindOstFile(zone);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                NotificationManager.SendNotification($"<color=grey>[</color><color=purple>OLD OST</color><color=grey>]</color> Missing {zone} OST (place OG{zone}OST.mp3 in iiReborn)", 4000);
                isLoadingOst = false;
                yield break;
            }

            AudioType audioType = AudioType.MPEG;
            if (path.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)) audioType = AudioType.OGGVORBIS;
            else if (path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) audioType = AudioType.WAV;

            using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip("file://" + path, audioType))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    isLoadingOst = false;
                    yield break;
                }

                AudioClip clip = DownloadHandlerAudioClip.GetContent(request);
                if (clip == null)
                {
                    isLoadingOst = false;
                    yield break;
                }

                GameObject host = new GameObject("iiMenu OldOST");
                UnityEngine.Object.DontDestroyOnLoad(host);
                ostSource = host.AddComponent<AudioSource>();
                ostSource.clip = clip;
                ostSource.loop = true;
                ostSource.volume = 0.6f;

                Transform speakerTr = FindMapSpeaker();
                if (speakerTr != null)
                {
                    ostSource.transform.position = speakerTr.position;
                    ostSource.transform.SetParent(speakerTr, true);
                    ostSource.spatialBlend = 1f;
                    ostSource.minDistance = 4f;
                    ostSource.maxDistance = 55f;
                    ostSource.rolloffMode = AudioRolloffMode.Logarithmic;
                    ostSource.dopplerLevel = 0f;
                }
                else
                {
                    ostSource.spatialBlend = 0f;
                }

                ostSource.Play();
                NotificationManager.SendNotification($"<color=grey>[</color><color=purple>OLD OST</color><color=grey>]</color> Playing {zone} OST ({Path.GetFileName(path)})", 4000);
            }
            isLoadingOst = false;
        }

        private static void StopOldOst()
        {
            if (ostSource != null)
            {
                ostSource.Stop();
                UnityEngine.Object.Destroy(ostSource.gameObject);
                ostSource = null;
            }

            foreach (AudioSource source in mutedMusicSources)
            {
                if (source != null)
                    source.mute = false;
            }
            mutedMusicSources.Clear();
            ostMusicMuteScan = 0f;
        }

        private static void MuteVanillaMusic()
        {
            foreach (AudioSource source in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            {
                if (source == null || source == ostSource || source.outputAudioMixerGroup == null) continue;
                if (!source.outputAudioMixerGroup.name.ToLower().Contains("music")) continue;

                if (!mutedMusicSources.Contains(source))
                {
                    mutedMusicSources.Add(source);
                    source.mute = true;
                }
            }
        }

        public static float sendEffectDelay;
        public static void BetaPlayTag(int id, float volume)
        {
            int lowest = int.MaxValue;
            foreach (Player player in PhotonNetwork.PlayerList)
            {
                if (player.ActorNumber < lowest)
                    lowest = player.ActorNumber;
            }

            bool isLowest = PhotonNetwork.LocalPlayer.ActorNumber == lowest;

            if (!isLowest)
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not the lowest actor number.");
            else
            {
                if (Time.time > sendEffectDelay)
                {
                    object[] soundSendData = { id, volume, false };
                    object[] sendEventData = { PhotonNetwork.ServerTimestamp, (byte)3, soundSendData };

                    try
                    {
                        PhotonNetwork.RaiseEvent(3, sendEventData, new RaiseEventOptions { Receivers = ReceiverGroup.All }, SendOptions.SendUnreliable);
                    }
                    catch { }
                    RPCProtection();

                    sendEffectDelay = Time.time + 0.2f;
                }
            }
        }

        private static float soundSpamDelay;
        public static void SoundSpam(int soundId, bool constant = false)
        {
            if (rightGrab || constant)
            {
                if (Time.time > soundSpamDelay)
                    soundSpamDelay = Time.time + 0.1f;
                else
                    return;

                if (PhotonNetwork.InRoom)
                {
                    GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", RpcTarget.All, soundId, false, 999999f);
                    RPCProtection();
                }
                else
                    VRRig.LocalRig.PlayHandTapLocal(soundId, false, 999999f);
            }
        }

        public static void JmancurlySoundSpam() =>
            SoundSpam(Random.Range(336, 338));

        public static void RandomSoundSpam() =>
            SoundSpam(Random.Range(0, GTPlayer.Instance.materialData.Count));

        public static void CrystalSoundSpam()
        {
            int[] sounds = {
                Random.Range(40,54),
                Random.Range(214,221)
            };
            SoundSpam(sounds[Random.Range(0, 1)]);
        }

        private static bool squeakToggle;
        public static void SqueakSoundSpam()
        {
            if (Time.time > soundSpamDelay)
                squeakToggle = !squeakToggle;
            
            SoundSpam(squeakToggle ? 75 : 76);
        }

        private static bool sirenToggle;
        public static void SirenSoundSpam()
        {
            if (Time.time > soundSpamDelay)
                sirenToggle = !sirenToggle;

            SoundSpam(sirenToggle ? 48 : 50);
        }

        public static int soundId;
        public static void DecreaseSoundID()
        {
            soundId--;
            if (soundId < 0)
                soundId = GTPlayer.Instance.materialData.Count - 1;

            Buttons.GetIndex("Custom Sound Spam").overlapText = "Custom Sound Spam <color=grey>[</color><color=green>" + soundId + "</color><color=grey>]</color>";
        }

        public static void IncreaseSoundID()
        {
            soundId++;
            soundId %= GTPlayer.Instance.materialData.Count;

            Buttons.GetIndex("Custom Sound Spam").overlapText = "Custom Sound Spam <color=grey>[</color><color=green>" + soundId + "</color><color=grey>]</color>";
        }

        public static void CustomSoundSpam() => SoundSpam(soundId);

        public static void BetaSoundSpam(int id)
        {
            if (rightGrab)
                BetaPlayTag(id, 999999f);
        }
    }
}
