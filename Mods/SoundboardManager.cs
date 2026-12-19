/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json.Linq;
using iiMenu.Managers;
using iiMenu.Utilities;
using Photon.Voice;
using Photon.Voice.Unity;
using POpusCodec.Enums;
using static iiMenu.Utilities.FileUtilities;

namespace iiMenu.Mods
{
    public static class SoundboardManager
    {
        public const string MyInstantsApiBase = "https://myinstants-api-gamma.vercel.app";
        public const string MyInstantsSearchUrl = MyInstantsApiBase + "/search?q=";

        public const string MyInstantsRecentUrl = MyInstantsApiBase + "/recent";
        public const string MyInstantsTrendingUrl = MyInstantsApiBase + "/trending?q=en";
        public const string MyInstantsBestUrl = MyInstantsApiBase + "/best?q=en";
        public const int MyInstantsMinQueryLength = 2;
        public const int MyInstantsMaxResults = 60;

        public static float LocalVolume = 1f;
        public static float MicVolume = 1f;
        public static bool HighQuality = true;
        public static bool MuteWhilePlaying = false;
        public static bool RigAudio = true;

        private static GameObject previewManager;

        private sealed class PreviewTracker : MonoBehaviour
        {
            private void LateUpdate()
            {
                if (!RigAudio || VRRig.LocalRig == null) return;
                Transform target = VRRig.LocalRig.headMesh != null ? VRRig.LocalRig.headMesh.transform : VRRig.LocalRig.transform;
                if (target != null)
                    transform.position = target.position;
            }
        }

        private static float GetPreviewVolume() =>
            RigAudio ? Mathf.Clamp01(LocalVolume * 0.4f) : Mathf.Clamp01(LocalVolume);

        private static void ConfigurePreviewSource(AudioSource src)
        {
            if (src == null) return;
            bool useRig = RigAudio && VRRig.LocalRig != null;
            if (useRig)
            {
                Transform target = VRRig.LocalRig.headMesh != null ? VRRig.LocalRig.headMesh.transform : VRRig.LocalRig.transform;
                if (target != null)
                    src.transform.position = target.position;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 0.35f;
                src.maxDistance = 12f;
                src.dopplerLevel = 0f;
            }
            else
            {
                src.spatialBlend = 0f;
            }
            src.volume = GetPreviewVolume();
        }

        public static void EnsureMicHighQuality()
        {
            try
            {
                var vm = VoiceManager.Get();
                vm.HighQualityMode = HighQuality;
                vm.SoundboardVolume = MicVolume;
            }
            catch { }
        }

        public static void ApplySettings()
        {
            try
            {
                var vm = VoiceManager.Get();
                vm.SoundboardVolume = MicVolume;
                vm.HighQualityMode = HighQuality;
            }
            catch { }
            if (previewManager != null)
                ConfigurePreviewSource(previewManager.GetComponent<AudioSource>());
        }

        public static void PlayLocalPreview(AudioClip clip)
        {
            if (clip == null || LocalVolume <= 0.001f) return;
            try
            {
                if (previewManager == null)
                {
                    previewManager = new GameObject("SoundboardPreview");
                    UnityEngine.Object.DontDestroyOnLoad(previewManager);
                    previewManager.AddComponent<PreviewTracker>();
                    var a = previewManager.AddComponent<AudioSource>();
                    a.playOnAwake = false;
                }
                var src = previewManager.GetComponent<AudioSource>();
                ConfigurePreviewSource(src);
                src.clip = clip;
                src.loop = false;
                src.Play();
            }
            catch { }
        }

        public static void StopLocalPreview()
        {
            try
            {
                if (previewManager != null)
                    previewManager.GetComponent<AudioSource>()?.Stop();
            }
            catch { }
        }

        public static Guid InjectMic(AudioClip clip, bool disableMic = false, float volume = -1f)
        {
            if (clip == null || !Photon.Pun.PhotonNetwork.InRoom) return Guid.Empty;
            if (volume < 0f) volume = MicVolume;
            if (volume <= 0.001f) return Guid.Empty;
            try { return VoiceManager.Get().AudioClip(clip, disableMic || MuteWhilePlaying, volume); } catch { return Guid.Empty; }
        }

        public static AudioClip PlayHighQuality(AudioClip clip, bool disableMic = false)
        {
            if (clip == null) return null;
            EnsureMicHighQuality();
            PlayLocalPreview(clip);
            if (Photon.Pun.PhotonNetwork.InRoom)
                InjectMic(clip, disableMic, MicVolume);
            return clip;
        }

        public static IEnumerator DownloadAndPlayMyInstants(string mp3Url, string title)
        {
            mp3Url = NormalizeMp3Url(mp3Url);
            title = HtmlDecode(title);

            if (string.IsNullOrEmpty(mp3Url))
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> That sound has no download link.");
                yield break;
            }

            string safe = FileUtilities.SanitizeFileName(title);
            if (safe.Length > 32) safe = safe.Substring(0, 32);
            string rel = $"Sounds/MyInstants/{safe}.mp3";
            string abs = Path.Combine(FileUtilities.GetGamePath(), PluginInfo.BaseDirectory, rel);
            try { Directory.CreateDirectory(Path.GetDirectoryName(abs)); } catch { }

            AudioClip clip = null;
            if (File.Exists(abs))
            {
                clip = AssetUtilities.LoadSoundFromFile(rel);
            }
            else
            {
                using (var req = UnityWebRequestMultimedia.GetAudioClip(mp3Url, AudioType.MPEG))
                {
                    try { req.SetRequestHeader("User-Agent", AssetUtilities.BrowserUserAgent); } catch { }
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success)
                    {
                    try
                    {
                        clip = DownloadHandlerAudioClip.GetContent(req);
                        byte[] bytes = req.downloadHandler?.data;
                        if (clip != null && bytes != null && bytes.Length > 1024)
                        {
                            File.WriteAllBytes(abs, bytes);
                            try { Sound.LoadSoundboard(false); } catch { }
                        }
                    }
                    catch { clip = null; }
                    }

                    if (clip == null)
                        clip = AssetUtilities.LoadSoundFromURL(mp3Url, rel);
                }
            }
            if (clip != null) PlayHighQuality(clip, false);
            else NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> Download failed.");
        }

        public static bool IsValidQuery(string query) =>
            !string.IsNullOrWhiteSpace(query) && query.Trim().Length >= MyInstantsMinQueryLength;

        public static void SearchMyInstants(string query, Action<List<MyInstantEntry>> onDone)
        {
            if (!IsValidQuery(query))
            {
                onDone?.Invoke(new List<MyInstantEntry>());
                return;
            }

            string url = MyInstantsSearchUrl + UnityWebRequest.EscapeURL(query.Trim());
            CoroutineManager.instance.StartCoroutine(FetchEntries(url, onDone));
        }

        public static void FetchTrending(Action<List<MyInstantEntry>> onDone) =>
            CoroutineManager.instance.StartCoroutine(FetchEntries(MyInstantsTrendingUrl, onDone));

        public static IEnumerator FetchEntries(string url, Action<List<MyInstantEntry>> onDone, Action<string> onError = null)
        {
            List<MyInstantEntry> list = new List<MyInstantEntry>();

            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = 15;
                try { req.SetRequestHeader("User-Agent", AssetUtilities.BrowserUserAgent); } catch { }

                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    string reason = $"request failed (HTTP {(long)req.responseCode}): {req.error}";
                    onError?.Invoke(reason);
                    list = new List<MyInstantEntry>();
                }
                else
                {
                    list = ParseEntries(req.downloadHandler?.text);

                    if (list.Count == 0)
                        onError?.Invoke("MyInstants returned no sounds for that request");
                }
            }

            onDone?.Invoke(list);
        }

        public static List<MyInstantEntry> ParseEntries(string json)
        {
            List<MyInstantEntry> list = new List<MyInstantEntry>();

            if (string.IsNullOrEmpty(json))
                return list;

            try
            {
                JObject jo = JObject.Parse(json);
                JArray data = jo["data"] as JArray;
                if (data == null)
                    return list;

                foreach (JToken item in data)
                {
                    string title = HtmlDecode(item["title"]?.ToString() ?? "sound");
                    string mp3 = NormalizeMp3Url(item["mp3"]?.ToString());

                    if (string.IsNullOrEmpty(mp3))
                        continue;

                    list.Add(new MyInstantEntry
                    {
                        title = title,
                        mp3 = mp3,
                        id = item["id"]?.ToString(),
                        pageUrl = item["url"]?.ToString()
                    });

                    if (list.Count >= MyInstantsMaxResults)
                        break;
                }
            }
            catch { }

            return list;
        }

        public static string HtmlDecode(string value)
        {
            if (string.IsNullOrEmpty(value))
                return value;

            return value
                .Replace("&#x27;", "'")
                .Replace("&#39;", "'")
                .Replace("&quot;", "\"")
                .Replace("&#x2F;", "/")
                .Replace("&lt;", "<")
                .Replace("&gt;", ">")
                .Replace("&amp;", "&");
        }

        public static string NormalizeMp3Url(string mp3)
        {
            if (string.IsNullOrEmpty(mp3))
                return null;

            if (mp3.StartsWith("//"))
                return "https:" + mp3;

            if (mp3.StartsWith("/"))
                return "https://www.myinstants.com" + mp3;

            return mp3;
        }

        public class MyInstantEntry
        {
            public string title;
            public string mp3;
            public string id;
            public string pageUrl;
        }
    }
}
