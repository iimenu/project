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
using iiMenu.Mods;
using iiMenu.Utilities;
using Photon.Voice;
using Photon.Voice.Unity;
using POpusCodec.Enums;
using static iiMenu.Utilities.FileUtilities;

namespace iiMenu.Managers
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
        public static bool RigAudio = false;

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
            RigAudio && VRRig.LocalRig != null ? Mathf.Clamp01(LocalVolume * 0.4f) : Mathf.Clamp01(LocalVolume);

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

        private static readonly Dictionary<string, float> warnings = new Dictionary<string, float>();

        internal static void Warn(string message)
        {
            float now = Time.realtimeSinceStartup;
            if (warnings.TryGetValue(message, out float until) && now < until) return;
            if (warnings.Count >= 32) warnings.Clear();
            warnings[message] = now + 5f;
            LogManager.LogWarning("Soundboard: " + message);
            NotificationManager.SendNotification("Soundboard: " + message, 5000);
        }

        internal static void Warn(string message, Exception ex)
        {
            LogManager.LogError("Soundboard " + message + ". " + ex);
            Warn(message + ".");
        }

        public static void EnsureMicHighQuality()
        {
            var vm = VoiceManager.Instance;
            if (vm == null) return;
            vm.HighQualityMode = HighQuality;
            vm.SoundboardVolume = MicVolume;
        }

        public static void ApplySettings()
        {
            EnsureMicHighQuality();
            if (previewManager == null) return;
            try { ConfigurePreviewSource(previewManager.GetComponent<AudioSource>()); }
            catch (Exception ex) { Warn("Could not update preview settings", ex); }
        }

        public static bool PlayLocalPreview(AudioClip clip)
        {
            if (clip == null) { Warn("No audio clip loaded."); return false; }
            if (LocalVolume <= 0.001f) { Warn("Local volume is zero. Raise it in Soundboard Settings."); return false; }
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
                var src = previewManager.GetComponent<AudioSource>() ?? previewManager.AddComponent<AudioSource>();
                ConfigurePreviewSource(src);
                src.loop = false;
                if (Soundboard.OverlapAudio) src.PlayOneShot(clip);
                else
                {
                    src.clip = clip;
                    src.Play();
                }
                if (src.isPlaying) return true;
                Warn("Preview did not start. Check audio output and clip format.");
            }
            catch (Exception ex) { Warn("Could not play the local preview", ex); }
            return false;
        }

        public static void StopLocalPreview()
        {
            try
            {
                if (previewManager != null)
                    previewManager.GetComponent<AudioSource>()?.Stop();
            }
            catch (Exception ex) { Warn("Could not stop the local preview", ex); }
        }

        private static Guid pendingVoice;
        private static float checkVoiceAt;

        internal static void CheckVoicePlayback()
        {
            if (pendingVoice == Guid.Empty || Time.realtimeSinceStartup < checkVoiceAt) return;
            var vm = VoiceManager.Instance;
            var id = pendingVoice;
            pendingVoice = Guid.Empty;
            if (vm == null || !Photon.Pun.PhotonNetwork.InRoom) return;
            if (vm.CaptureError != null) Warn(vm.CaptureError + ". Mixing without microphone input.");
            var clip = vm.AudioClips.FirstOrDefault(c => c.Id == id);
            if (clip != null && clip.Position == 0)
            {
                vm.StopAudioClip(id);
                Warn("Voice playback stalled. Check voice chat and recorder settings.");
            }
        }

        public static Guid InjectMic(AudioClip clip, bool disableMic = false, float volume = 1f)
        {
            if (!Photon.Pun.PhotonNetwork.InRoom) return Guid.Empty;
            if (clip == null) { Warn("No audio clip loaded."); return Guid.Empty; }
            if (MicVolume <= 0.001f || volume <= 0.001f)
            {
                Warn("Mic volume is zero. Raise it in Soundboard Settings.");
                return Guid.Empty;
            }
            try
            {
                var vm = VoiceManager.Get();
                EnsureMicHighQuality();
                if (vm.CaptureError != null) Warn(vm.CaptureError + ". Mixing without microphone input.");
                Guid id = vm.AudioClip(clip, disableMic || MuteWhilePlaying, volume);
                if (id == Guid.Empty) Warn("Voice playback failed. Cannot read the clip samples.");
                else if (pendingVoice == Guid.Empty)
                {
                    pendingVoice = id;
                    checkVoiceAt = Time.realtimeSinceStartup + 2f;
                }
                return id;
            }
            catch (Exception ex) { Warn("Could not play the sound through the microphone", ex); return Guid.Empty; }
        }

        public static AudioClip PlayHighQuality(AudioClip clip, bool disableMic = false)
        {
            bool local = PlayLocalPreview(clip);
            Guid queued = InjectMic(clip, disableMic);
            return local || queued != Guid.Empty ? clip : null;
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
            yield return iiMenu.Menu.SoundboardPage.Download(mp3Url, Path.Combine("MyInstants", safe + ".mp3"));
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
                try { req.SetRequestHeader("User-Agent", AssetUtilities.BrowserUserAgent); } catch (Exception ex) { LogManager.LogWarning("Could not set the sound request header. " + ex); }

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
            catch (Exception ex) { LogManager.LogError("Could not read the sound search results. " + ex); }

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
