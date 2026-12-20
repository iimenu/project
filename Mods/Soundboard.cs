/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using Photon.Pun;
using Photon.Voice.Unity;
using System.Collections.Generic;
using System.Collections;
using System.Diagnostics;
using System.IO.Compression;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System;
using UnityEngine.Networking;
using UnityEngine;
using Valve.Newtonsoft.Json.Linq;
using iiMenu.Classes.Menu;
using iiMenu.Extensions;
using iiMenu.Managers;
using iiMenu.Menu;
using iiMenu.Patches.Menu;
using static iiMenu.Menu.Main;
using static iiMenu.Utilities.AssetUtilities;
using static iiMenu.Utilities.FileUtilities;

namespace iiMenu.Mods
{
    public static class Soundboard
    {
        public static bool LoopAudio = false;
        public static bool OverlapAudio = false;
        public static int BindMode;
        public static string Subdirectory = "";

        public static float LocalVolume
        {
            get => SoundboardManager.LocalVolume;
            set { SoundboardManager.LocalVolume = Mathf.Clamp(value, 0f, 2f); SoundboardManager.ApplySettings(); }
        }
        public static float MicVolume
        {
            get => SoundboardManager.MicVolume;
            set { SoundboardManager.MicVolume = Mathf.Clamp(value, 0f, 2f); SoundboardManager.ApplySettings(); }
        }
        public static bool HighQuality
        {
            get => SoundboardManager.HighQuality;
            set { SoundboardManager.HighQuality = value; SoundboardManager.ApplySettings(); SoundboardManager.EnsureMicHighQuality(); }
        }
        public static bool RigAudio
        {
            get => SoundboardManager.RigAudio;
            set { SoundboardManager.RigAudio = value; SoundboardManager.ApplySettings(); }
        }

        public static void ChangeSoundboardOutput()
        {
            RigAudio = !RigAudio;
            try { Buttons.GetIndex("Soundboard Output").overlapText = $"Soundboard Output <color=grey>[</color><color=green>{(RigAudio ? "Rig" : "Speakers")}</color><color=grey>]</color>"; } catch (Exception ex) { LogManager.LogError("Could not update the soundboard output label. " + ex); }
        }

        public static void ChangeLocalVolume(bool positive = true)
        {
            float v = LocalVolume + (positive ? 0.1f : -0.1f);
            v = Mathf.Clamp(v, 0f, 2f);
            LocalVolume = v;
            try { Buttons.GetIndex("Soundboard Local Volume").overlapText = $"Soundboard Local Volume <color=grey>[</color><color=green>{Mathf.RoundToInt(v * 100)}%</color><color=grey>]</color>"; } catch (Exception ex) { LogManager.LogError("Could not update the local volume label. " + ex); }
        }

        public static void ChangeMicVolume(bool positive = true)
        {
            float v = MicVolume + (positive ? 0.1f : -0.1f);
            v = Mathf.Clamp(v, 0f, 2f);
            MicVolume = v;
            try { Buttons.GetIndex("Soundboard Mic Volume").overlapText = $"Soundboard Mic Volume <color=grey>[</color><color=green>{Mathf.RoundToInt(v * 100)}%</color><color=grey>]</color>"; } catch (Exception ex) { LogManager.LogError("Could not update the microphone volume label. " + ex); }
        }

        internal static string soundboardSettingsReturnCategory = "Settings";

        public static void LoadSoundboard(bool openCategory = true)
        {
            if (!Directory.Exists($"{PluginInfo.BaseDirectory}/Sounds" + Subdirectory))
                Directory.CreateDirectory($"{PluginInfo.BaseDirectory}/Sounds" + Subdirectory);

            List<string> enabledSounds = (from binfo in Buttons.buttons[Buttons.GetCategory("Soundboard")] where binfo.enabled select binfo.overlapText).ToList();
            List<ButtonInfo> soundButtons = new List<ButtonInfo>();
            bool atRoot = Subdirectory == "";

            if (!atRoot)
                soundButtons.Add(new ButtonInfo { buttonText = "Exit Parent Directory", overlapText = "Exit " + Subdirectory.Split("/")[^1], method = ExitParentDirectory, isTogglable = false, toolTip = "Returns you back to the last folder." });
            else
                soundButtons.Add(new ButtonInfo { buttonText = "Exit Soundboard", method = () => Buttons.CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you to the main menu." });

            soundButtons.Add(new ButtonInfo { buttonText = "Stop All Sounds", method = StopAllSounds, isTogglable = false, toolTip = "Stops all currently playing sounds." });

            if (atRoot)
            {
                soundButtons.Add(new ButtonInfo { buttonText = "Search MyInstants", method = () => SearchMyInstantsPrompt(true), isTogglable = false, toolTip = "Search MyInstants by name and download/play sounds." });
                soundButtons.Add(new ButtonInfo { buttonText = "MyInstants", method = LoadSoundLibrary, isTogglable = false, toolTip = "Browse the MyInstants library. One click downloads and plays." });
                bool hasYtDlp = File.Exists(YtDlpExePath) && File.Exists(FfmpegExePath);
                soundButtons.Add(new ButtonInfo { buttonText = "Download yt-dlp", method = ConfirmDownloadYtDlp, isTogglable = false, toolTip = hasYtDlp ? "Re-download or repair yt-dlp and ffmpeg tools." : "Downloads yt-dlp + ffmpeg so you can convert YouTube/media URLs to MP3." });
                soundButtons.Add(new ButtonInfo { buttonText = "Spotify to MP3", method = PromptSpotify, isTogglable = false, toolTip = "Enter a Spotify track link or keywords to find a matching YouTube recording." });
                soundButtons.Add(new ButtonInfo { buttonText = "YouTube to MP3", method = PromptYtDlpUrl, isTogglable = false, toolTip = "Downloads a YouTube or media link as MP3 directly into your soundboard." });
                soundButtons.Add(new ButtonInfo { buttonText = "Soundboard Settings", method = () => { soundboardSettingsReturnCategory = "Soundboard"; Buttons.CurrentCategoryName = "Soundboard Settings"; }, isTogglable = false, toolTip = "Opens settings for the soundboard." });
            }

            soundButtons.Add(new ButtonInfo { buttonText = "Open Sound Folder", method = OpenSoundFolder, isTogglable = false, toolTip = "Opens your Sounds folder — drop custom mp3/wav/ogg here." });

            string[] folders = Directory.GetDirectories($"{PluginInfo.BaseDirectory}/Sounds" + Subdirectory);
            soundButtons.AddRange(from folder in folders
                let substringLength = ($"{PluginInfo.BaseDirectory}/Sounds" + Subdirectory + "/").Length
                let folderName = folder.Replace("\\", "/")[substringLength..]
                where !(atRoot && folderName == "MyInstants")
                select new ButtonInfo
                {
                    buttonText = "SoundboardFolder" + folder.Hash(),
                    overlapText = $"<sprite name=\"Folder\">  {folderName}  ",
                    method = () => OpenFolder(folderName),
                    isTogglable = false,
                    toolTip = "Opens the " + folderName + " folder."
                });

            if (!RecorderPatch.enabled || Buttons.GetIndex("Legacy Microphone")?.enabled == true)
                NotificationManager.SendNotification("<color=grey>[</color><color=red>WARNING</color><color=grey>]</color> You are using the legacy microphone system. Modern soundboard features will not be implemented.");

            AddSoundFolderFiles($"{PluginInfo.BaseDirectory}/Sounds" + Subdirectory, $"Sounds{Subdirectory}", soundButtons, enabledSounds);

            if (atRoot)
            {
                string myInstantsPath = $"{PluginInfo.BaseDirectory}/Sounds/MyInstants";
                if (Directory.Exists(myInstantsPath))
                    AddSoundFolderFiles(myInstantsPath, "Sounds/MyInstants", soundButtons, enabledSounds);
            }

            Buttons.buttons[Buttons.GetCategory("Soundboard")] = soundButtons.ToArray();

            SoundboardPage.Invalidate();
            if (openCategory)
                Buttons.CurrentCategoryName = "Soundboard";
        }

        private static void AddSoundFolderFiles(string directoryPath, string relativeDirectory, List<ButtonInfo> soundButtons, List<string> enabledSounds)
        {
            foreach (string file in Directory.GetFiles(directoryPath))
            {
                if (!SoundboardPage.Supported(file)) continue;
                string soundName = Path.GetFileNameWithoutExtension(file).Replace("_", " ");
                string relativePath = $"{relativeDirectory}/{Path.GetFileName(file)}";

                if (RecorderPatch.enabled)
                {
                    var buttonInfo = new ButtonInfo
                    {
                        buttonText = "SoundboardSound" + relativePath.Hash(),
                        overlapText = soundName,
                        toolTip = "Instantly plays \"" + soundName + "\" locally + through mic (dual volume in Soundboard Settings)."
                    };
                    if (OverlapAudio)
                    {
                        buttonInfo.method = () => PlayAudio(relativePath);
                        buttonInfo.isTogglable = false;
                    }
                    else
                    {
                        buttonInfo.method = () => PlaySoundboardSound(relativePath, buttonInfo, LoopAudio, BindMode > 0);
                        buttonInfo.disableMethod = () => StopSoundboardSound(buttonInfo);
                    }

                    soundButtons.Add(buttonInfo);
                }
                else if (BindMode > 0)
                {
                    bool enabled = enabledSounds.Contains(soundName);
                    soundButtons.Add(new ButtonInfo { buttonText = "SoundboardSound" + relativePath.Hash(), overlapText = soundName, method = () => PrepareBindAudio(relativePath), disableMethod = StopAllSounds, enabled = enabled, toolTip = "Plays \"" + soundName + "\" through your microphone." });
                }
                else if (LoopAudio)
                {
                    bool enabled = enabledSounds.Contains(soundName);
                    soundButtons.Add(new ButtonInfo { buttonText = "SoundboardSound" + relativePath.Hash(), overlapText = soundName, enableMethod = () => PlayAudio(relativePath), disableMethod = StopAllSounds, enabled = enabled, toolTip = "Plays \"" + soundName + "\" through your microphone." });
                }
                else
                    soundButtons.Add(new ButtonInfo { buttonText = "SoundboardSound" + relativePath.Hash(), overlapText = soundName, method = () => PlayAudio(relativePath), isTogglable = false, toolTip = "Plays \"" + soundName + "\" through your microphone." });
            }
        }

        public static void ExitParentDirectory()
        {
            Subdirectory = RemoveLastDirectory(Subdirectory);
            LoadSoundboard();
        }

        public static void OpenFolder(string folder)
        {
            Subdirectory += "/" + folder;
            LoadSoundboard();
        }

        private const string MyInstantsCategory = "MyInstants";
        private static string lastMyInstantsQuery = "";

        public static void LoadSoundLibrary() =>
            LoadMyInstantsRecent();

        internal static void Trending()
        {
            ShowMyInstantsLoading("Trending Sounds");
            CoroutineManager.instance.StartCoroutine(FetchMyInstantsCo(SoundboardManager.MyInstantsTrendingUrl, "Trending Sounds"));
        }

        public static void LoadMyInstantsRecent()
        {
            ShowMyInstantsLoading("Loading Sounds...");
            try
            {
                if (CoroutineManager.instance == null)
                {
                    BuildMyInstantsButtons(null, "Recently Uploaded", "Could not start the request — rejoin a map and try again");
                    return;
                }

                CoroutineManager.instance.StartCoroutine(FetchMyInstantsCo(SoundboardManager.MyInstantsRecentUrl, "Recently Uploaded"));
            }
            catch (Exception ex) { SoundboardManager.Warn("Could not load recent sounds", ex); }
        }

        private static List<ButtonInfo> MyInstantsHeaderButtons() =>
            new List<ButtonInfo>
            {
                new ButtonInfo { buttonText = "Exit MyInstants", method = () => LoadSoundboard(), isTogglable = false, toolTip = "Returns you back to the soundboard." },
                new ButtonInfo { buttonText = "Search MyInstants", method = () => SearchMyInstantsPrompt(false), isTogglable = false, toolTip = "Search MyInstants by name." },
                new ButtonInfo { buttonText = "Recently Uploaded", method = LoadMyInstantsRecent, isTogglable = false, toolTip = "Show the newest MyInstants uploads." },
                new ButtonInfo { buttonText = "Server Library", method = LoadServerSoundLibrary, isTogglable = false, toolTip = "The original menu sound library, hosted on the menu's own server." }
            };

        private static void ShowMyInstantsLoading(string message)
        {
            int cat = Buttons.GetCategory(MyInstantsCategory);
            List<ButtonInfo> soundbuttons = MyInstantsHeaderButtons();
            soundbuttons.Add(new ButtonInfo { buttonText = message, label = true });

            Buttons.buttons[cat] = soundbuttons.ToArray();
            Buttons.CurrentCategoryName = MyInstantsCategory;
        }

        public static void SearchMyInstantsPrompt(bool returnToSoundboard = false)
        {
            PromptText("What would you like to search MyInstants for?", () =>
            {
                string q = keyboardInput?.Trim() ?? "";

                if (!SoundboardManager.IsValidQuery(q))
                {
                    NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> Type at least 2 characters to search MyInstants.");
                    if (returnToSoundboard)
                        LoadSoundboard();
                    else
                        LoadMyInstantsRecent();
                    return;
                }

                lastMyInstantsQuery = q;
                ShowMyInstantsLoading($"Searching for {q}...");

                string url = SoundboardManager.MyInstantsSearchUrl + UnityWebRequest.EscapeURL(q);
                try { CoroutineManager.instance.StartCoroutine(FetchMyInstantsCo(url, $"Results for {q}")); } catch (Exception ex) { SoundboardManager.Warn("Could not search for sounds", ex); }
            }, () => { if (returnToSoundboard) LoadSoundboard(); else LoadMyInstantsRecent(); }, "Search", "Cancel");
        }

        public static void RetryMyInstants()
        {
            if (SoundboardManager.IsValidQuery(lastMyInstantsQuery))
            {
                ShowMyInstantsLoading($"Searching for {lastMyInstantsQuery}...");
                string url = SoundboardManager.MyInstantsSearchUrl + UnityWebRequest.EscapeURL(lastMyInstantsQuery);
                try { CoroutineManager.instance.StartCoroutine(FetchMyInstantsCo(url, $"Results for {lastMyInstantsQuery}")); } catch (Exception ex) { SoundboardManager.Warn("Could not search for sounds", ex); }
                return;
            }

            lastMyInstantsQuery = "";
            LoadMyInstantsRecent();
        }

        private static bool myInstantsFetchActive;
        private static float myInstantsFetchStart;

        private static IEnumerator FetchMyInstantsCo(string url, string header)
        {
            List<SoundboardManager.MyInstantEntry> list = new List<SoundboardManager.MyInstantEntry>();
            string error = null;

            myInstantsFetchActive = true;
            myInstantsFetchStart = Time.unscaledTime;
            CoroutineManager.instance.StartCoroutine(MyInstantsWatchdog(header));

            yield return SoundboardManager.FetchEntries(url, entries => list = entries, reason => error = reason);

            myInstantsFetchActive = false;
            try { BuildMyInstantsButtons(list, header, error); }
            catch
            {
                BuildMyInstantsButtons(null, header, "Failed to process the MyInstants response");
            }
        }

        private static IEnumerator MyInstantsWatchdog(string header)
        {
            float deadline = myInstantsFetchStart + 25f;
            while (Time.unscaledTime < deadline && myInstantsFetchActive)
                yield return null;

            if (myInstantsFetchActive)
            {
                myInstantsFetchActive = false;
                BuildMyInstantsButtons(null, header, "Request timed out — check your connection and retry");
            }
        }

        private static void BuildMyInstantsButtons(List<SoundboardManager.MyInstantEntry> entries, string header, string error)
        {
            int cat = Buttons.GetCategory(MyInstantsCategory);
            List<ButtonInfo> soundbuttons = MyInstantsHeaderButtons();

            if (entries == null || entries.Count == 0)
            {
                soundbuttons.Add(new ButtonInfo { buttonText = "MyInstants Error", overlapText = string.IsNullOrEmpty(error) ? "No Results" : error, label = true });
                soundbuttons.Add(new ButtonInfo { buttonText = "Retry MyInstants", method = RetryMyInstants, isTogglable = false, toolTip = "Try the last MyInstants request again." });
                Buttons.buttons[cat] = soundbuttons.ToArray();
                Buttons.CurrentCategoryName = MyInstantsCategory;
                return;
            }

            soundbuttons.Add(new ButtonInfo { buttonText = header + " Label", overlapText = header + $" <color=grey>[{entries.Count}]</color>", label = true });

            int idx = 0;
            foreach (SoundboardManager.MyInstantEntry e in entries)
            {
                string capturedTitle = e.title;
                string capturedMp3 = e.mp3;
                string display = capturedTitle.Length > 28 ? capturedTitle.Substring(0, 28) + "…" : capturedTitle;
                idx++;

                soundbuttons.Add(new ButtonInfo
                {
                    buttonText = "MyInst" + capturedTitle.Hash() + "_" + idx,
                    overlapText = display,
                    method = () =>
                    {
                        try { CoroutineManager.instance.StartCoroutine(SoundboardManager.DownloadAndPlayMyInstants(capturedMp3, capturedTitle)); } catch (Exception ex) { SoundboardManager.Warn("Could not download the sound", ex); }
                    },
                    isTogglable = false,
                    toolTip = $"Download and play \"{capturedTitle}\". Also saved to Sounds/MyInstants so it shows up as a normal soundboard sound."
                });
            }

            Buttons.buttons[cat] = soundbuttons.ToArray();
            Buttons.CurrentCategoryName = MyInstantsCategory;
        }

        public static void LoadServerSoundLibrary()
        {
            List<ButtonInfo> soundbuttons;
            try
            {
                string library = GetHttp($"{PluginInfo.ServerResourcePath}/Audio/Mods/Fun/Soundboard/SoundLibrary.txt");
                string[] audios = AlphabetizeNoSkip(library.Split("\n"));
                soundbuttons = new List<ButtonInfo>
                {
                    new ButtonInfo { buttonText = "Exit MyInstants", method = () => LoadSoundboard(), isTogglable = false, toolTip = "Returns you back to the soundboard." },
                    new ButtonInfo { buttonText = "Back to MyInstants", method = LoadMyInstantsRecent, isTogglable = false, toolTip = "Back to the MyInstants browser." }
                };
                int index = 0;
                foreach (string audio in audios)
                {
                    if (audio.Length > 2)
                    {
                        index++;
                        string[] Data = audio.Split(";");
                        soundbuttons.Add(new ButtonInfo { buttonText = "SoundboardDownload" + index, overlapText = Data[0], method = () => DownloadSound(Data[0], $"{PluginInfo.ServerResourcePath}/Audio/Mods/Fun/Soundboard/Sounds/{Data[1]}"), isTogglable = false, toolTip = "Downloads " + Data[0] + " to your soundboard and plays it." });
                    }
                }
            }
            catch
            {
                soundbuttons = new List<ButtonInfo>
                {
                    new ButtonInfo { buttonText = "Exit MyInstants", method = () => LoadSoundboard(), isTogglable = false, toolTip = "Returns you back to the soundboard." },
                    new ButtonInfo { buttonText = "Could not reach the server library.", label = true }
                };
            }
            Buttons.buttons[Buttons.GetCategory(MyInstantsCategory)] = soundbuttons.ToArray();
            Buttons.CurrentCategoryName = MyInstantsCategory;
        }

        public static void DownloadSound(string name, string url)
        {
            string path = Path.Combine("Downloads", "Original Sounds", SanitizeFileName(name) + ".ogg");
            CoroutineManager.instance.StartCoroutine(SoundboardPage.Download(url.Trim(), path));
        }

        public static bool AudioIsPlaying;
        public static float RecoverTime = -1f;

        public static void PlayAudio(AudioClip sound, bool disableMicrophone = false) =>
            TryPlayAudio(sound, disableMicrophone);

        internal static bool TryPlayAudio(AudioClip sound, bool disableMicrophone = false)
        {
            if (!sound) { SoundboardManager.Warn("No audio clip loaded."); return false; }
            if (!PhotonNetwork.InRoom || RecorderPatch.enabled)
            {
                if (!SoundboardManager.PlayHighQuality(sound, disableMicrophone)) return false;
            }
            else
            {
                SoundboardManager.PlayLocalPreview(sound);
                GorillaTagger.Instance.myRecorder.SourceType = Recorder.InputSourceType.AudioClip;
                GorillaTagger.Instance.myRecorder.AudioClip = sound;
                GorillaTagger.Instance.myRecorder.RestartRecording(true);
            }

            if (!LoopAudio)
            {
                AudioIsPlaying = true;
                RecoverTime = Time.time + sound.length + 0.4f;
            }
            return true;
        }

        private static readonly Dictionary<ButtonInfo, (Guid id, AudioClip clip, float end)> activeSounds = new Dictionary<ButtonInfo, (Guid id, AudioClip clip, float end)>();

        public static void PlaySoundboardSound(object file, ButtonInfo info, bool loopAudio, bool bind)
        {
            bool[] bindings = {
                rightPrimary,
                rightSecondary,
                leftPrimary,
                leftSecondary,
                leftGrab,
                rightGrab,
                leftTrigger > 0.5f,
                rightTrigger > 0.5f,
                leftJoystickClick,
                rightJoystickClick
            };

            AudioClip clip = null;
            if (file is string filePath)
                clip = LoadSoundFromFile(filePath);
            else if (file is AudioClip audioClip)
                clip = audioClip;

            if (clip == null)
            {
                SoundboardManager.Warn("Could not load the selected sound.");
                return;
            }

            bool shouldPlay = true;
            if (bind && BindMode > 0)
            {
                bool bindPressed = bindings[BindMode - 1];
                shouldPlay = bindPressed && !lastBindPressed;
                lastBindPressed = bindPressed;
            }

            bool Start(ButtonInfo button, AudioClip audio)
            {
                bool local = SoundboardManager.PlayLocalPreview(audio);
                Guid id = SoundboardManager.InjectMic(audio);
                if (!local && id == Guid.Empty) return false;
                activeSounds[button] = (id, audio, Time.realtimeSinceStartup + audio.length);
                return true;
            }

            if (shouldPlay && !activeSounds.ContainsKey(info) && RecorderPatch.enabled && !Start(info, clip))
            {
                if (info.enabled) Toggle(info);
                return;
            }

            var ids = VoiceManager.Instance?.AudioClips.Select(c => c.Id).ToHashSet();
            var finished = activeSounds.Where(kvp => kvp.Value.id == Guid.Empty
                ? Time.realtimeSinceStartup >= kvp.Value.end
                : ids == null || !ids.Contains(kvp.Value.id)).ToList();

            foreach (var kvp in finished)
            {
                activeSounds.Remove(kvp.Key);
                if (loopAudio && Start(kvp.Key, kvp.Value.clip)) continue;
                if (kvp.Key.enabled) Toggle(kvp.Key);
            }
        }

        public static void StopSoundboardSound(ButtonInfo info)
        {
            SoundboardManager.StopLocalPreview();
            if (activeSounds != null)
            {
                if (activeSounds.ContainsKey(info))
                {
                    if (activeSounds[info].id != Guid.Empty) VoiceManager.Instance?.StopAudioClip(activeSounds[info].id);
                    activeSounds.Remove(info);
                }
            }
        }
        public static void PlayAudio(string file)
        {
            AudioClip sound = LoadSoundFromFile(file);
            PlayAudio(sound);
        }

        public static void StopAllSounds()
        {
            SoundboardPage.CancelPlayback();
            SoundboardManager.StopLocalPreview();

            if (PhotonNetwork.InRoom)
            {
                if (RecorderPatch.enabled)
                {
                    if (activeSounds != null)
                        foreach (ButtonInfo info in activeSounds.Keys.ToArray())
                            info.enabled = false;
                    activeSounds.Clear();
                    VoiceManager.Get()?.StopAudioClips();
                }
                else
                {
                    GorillaTagger.Instance.myRecorder.SourceType = Recorder.InputSourceType.Microphone;
                    GorillaTagger.Instance.myRecorder.AudioClip = null;
                    GorillaTagger.Instance.myRecorder.RestartRecording(true);
                }
            }

            AudioIsPlaying = false;
            RecoverTime = -1f;
        }

        public static void FixMicrophone()
        {
            GorillaTagger.Instance.myRecorder.SourceType = Recorder.InputSourceType.Microphone;
            GorillaTagger.Instance.myRecorder.AudioClip = null;
            GorillaTagger.Instance.myRecorder.RestartRecording(true);
            GorillaTagger.Instance.myRecorder.DebugEchoMode = false;
        }

        private static bool lastBindPressed;
        public static void PrepareBindAudio(string file)
        {
            bool[] bindings = {
                rightPrimary,
                rightSecondary,
                leftPrimary,
                leftSecondary,
                leftGrab,
                rightGrab,
                leftTrigger > 0.5f,
                rightTrigger > 0.5f,
                leftJoystickClick,
                rightJoystickClick
            };

            bool bindPressed = bindings[BindMode - 1];
            if (bindPressed && !lastBindPressed)
            {
                if (GorillaTagger.Instance.myRecorder.SourceType == Recorder.InputSourceType.AudioClip)
                    FixMicrophone();
                else
                    PlayAudio(file);
            }
            lastBindPressed = bindPressed;
        }

        public static void OpenSoundFolder()
        {
            string filePath = GetGamePath() + $"/{PluginInfo.BaseDirectory}/Sounds";
            Process.Start(filePath);
        }

        public static void SoundBindings(bool positive = true)
        {
            string[] names = {
                "None",
                "A",
                "B",
                "X",
                "Y",
                "Left Grip",
                "Right Grip",
                "Left Trigger",
                "Right Trigger",
                "Left Joystick",
                "Right Joystick"
            };

            if (positive)
                BindMode++;
            else
                BindMode--;

            BindMode %= names.Length;
            if (BindMode < 0)
                BindMode = names.Length - 1;

            Buttons.GetIndex("Sound Bindings").overlapText = "Sound Bindings <color=grey>[</color><color=green>" + names[BindMode] + "</color><color=grey>]</color>";
        }

        internal static ButtonInfo[] SettingsButtons() => new[]
        {
            new ButtonInfo { buttonText = "Exit Soundboard Settings", method =() => { if (soundboardSettingsReturnCategory == "Soundboard") LoadSoundboard(); else Buttons.CurrentCategoryName = "Settings"; }, isTogglable = false, toolTip = "Returns you back to the previous menu."},

            new ButtonInfo { buttonText = "Soundboard Output", overlapText = "Soundboard Output <color=grey>[</color><color=green>Speakers</color><color=grey>]</color>", method =() => ChangeSoundboardOutput(), enableMethod =() => ChangeSoundboardOutput(), disableMethod =() => ChangeSoundboardOutput(), incremental = true, isTogglable = false, toolTip = "Switches local soundboard audio between your rig position (quieter) and your speakers."},
            new ButtonInfo { buttonText = "Soundboard Local Volume", overlapText = "Soundboard Local Volume <color=grey>[</color><color=green>100%</color><color=grey>]</color>", method =() => ChangeLocalVolume(), enableMethod =() => ChangeLocalVolume(), disableMethod =() => ChangeLocalVolume(false), incremental = true, isTogglable = false, toolTip = "How loud the soundboard is to you (rig or speakers). 0-200%."},
            new ButtonInfo { buttonText = "Soundboard Mic Volume", overlapText = "Soundboard Mic Volume <color=grey>[</color><color=green>100%</color><color=grey>]</color>", method =() => ChangeMicVolume(), enableMethod =() => ChangeMicVolume(), disableMethod =() => ChangeMicVolume(false), incremental = true, isTogglable = false, toolTip = "How loud the soundboard is through your microphone to others. 0-200%."},
            new ButtonInfo { buttonText = "High Quality Soundboard", enableMethod =() => { HighQuality = true; }, disableMethod =() => { HighQuality = false; }, toolTip = "High-quality: 48kHz mixing, peak normalization, soft limiting — best quality to you and lobby."},
            new ButtonInfo { buttonText = "Loop Sounds", enableMethod =() => LoopAudio = true, disableMethod =() => LoopAudio = false, toolTip = "Makes sounds loop forever until stopped."},
            new ButtonInfo { buttonText = "Overlap Sounds", enableMethod =() => OverlapAudio = true, disableMethod =() => OverlapAudio = false, toolTip = "Makes it so you can play sounds over and over again, making them overlap eachother."},
            new ButtonInfo { buttonText = "Sound Bindings", overlapText = "Sound Bindings <color=grey>[</color><color=green>None</color><color=grey>]</color>", method =() => SoundBindings(), enableMethod =() => SoundBindings(), disableMethod =() => SoundBindings(false), incremental = true, isTogglable = false, toolTip = "Changes the button used to play sounds on the soundboard."},
        };

        public static void PromptSpotify()
        {
            if (!File.Exists(YtDlpExePath) || !File.Exists(FfmpegExePath))
            {
                ConfirmDownloadYtDlp();
                return;
            }
            PromptText("Type artist and song or paste a Spotify track link",
                () => CoroutineManager.instance.StartCoroutine(FindRecording(keyboardInput.Trim())), null, "Search", "Cancel");
        }

        private static IEnumerator FindRecording(string input)
        {
            var track = Regex.Match(input, @"^(?:spotify:track:|(?:https?://)?open\.spotify\.com/(?:intl-[a-z-]+/)?(?:embed/)?track/)([a-z0-9]{22})/?(?:[?#].*)?$", RegexOptions.IgnoreCase);
            if (track.Success)
            {
                using var web = UnityWebRequest.Get("https://open.spotify.com/track/" + track.Groups[1].Value);
                web.timeout = 12;
                yield return web.SendWebRequest();
                string html = web.result == UnityWebRequest.Result.Success ? web.downloadHandler.text : "";
                string Field(string key) => WebUtility.HtmlDecode(Regex.Match(html,
                    "<meta\\s+property=\"og:" + key + "\"\\s+content=\"([^\"]*)\"", RegexOptions.IgnoreCase).Groups[1].Value).Trim();
                string title = Field("title");
                string artist = Field("description").Split('\u00b7')[0].Trim();
                if (title.Length == 0 || artist.Length == 0 || title == "Spotify")
                {
                    NotificationManager.SendNotification("Spotify track unavailable. Type artist and song instead.");
                    yield break;
                }
                input = artist + " " + title;
            }
            else if (Regex.IsMatch(input, @"^(?:spotify:|https?://|(?:[\w-]+\.)*spotify\.(?:com|link)/|spotify\.app\.link/)", RegexOptions.IgnoreCase))
            {
                NotificationManager.SendNotification("Use a full Spotify track link or type artist and song.");
                yield break;
            }
            string query = Regex.Replace(input, @"[\s""\\\p{Cc}]+", " ").Trim();
            if (query.Length == 0 || query.Length > 200)
            {
                NotificationManager.SendNotification("Enter a song name up to 200 characters.");
                yield break;
            }
            RunMediaTool("ytsearch1:" + query + " official audio", true);
        }

        private static void ConfirmRecording(string json)
        {
            try
            {
                var video = JObject.Parse(json);
                string id = (string)video["id"];
                if (!Regex.IsMatch(id ?? "", @"\A[A-Za-z0-9_-]{11}\z")) throw new InvalidDataException();
                string Plain(string key) => Regex.Replace((string)video[key] ?? "", @"[<>\p{Cc}]", " ");
                Prompt("YouTube match\n" + Plain("title") + "\n" + Plain("channel"),
                    () => DownloadMediaWithYtDlp("https://www.youtube.com/watch?v=" + id), null, "Save MP3", "Cancel");
            }
            catch (Exception)
            {
                NotificationManager.SendNotification("No match found. Try different keywords.");
            }
        }

        private static string ToolsDirectory => $"{PluginInfo.BaseDirectory}/Tools";
        private static string YtDlpExePath => Path.Combine(ToolsDirectory, "yt-dlp.exe");
        private static string FfmpegExePath => Path.Combine(ToolsDirectory, "ffmpeg.exe");
        private static string FfprobeExePath => Path.Combine(ToolsDirectory, "ffprobe.exe");
        private static bool ytDlpBusy;
        private const string YtDlpDownloadUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";
        private const string FfmpegZipUrl = "https://github.com/yt-dlp/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip";
        private static string cachedYtDlpSizeLabel = "~17 MB";

        public static void ConfirmDownloadYtDlp()
        {
            if (ytDlpBusy)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=yellow>YT-DLP</color><color=grey>]</color> Download already in progress.");
                return;
            }

            string extraNote = File.Exists(FfmpegExePath) ? "" : " + ffmpeg (~110 MB zip for MP3)";
            Prompt($"Download yt-dlp.exe ({cachedYtDlpSizeLabel}{extraNote}) to iiReborn/Tools?", StartYtDlpToolsDownload, null, "Yes", "No");
        }

        private static void StartYtDlpToolsDownload()
        {
            if (ytDlpBusy)
                return;

            ytDlpBusy = true;
            NotificationManager.SendNotification("<color=grey>[</color><color=green>YT-DLP</color><color=grey>]</color> Downloading yt-dlp & ffmpeg in background...", 5000);

            string toolsDir = Path.GetFullPath(ToolsDirectory);
            string ytExe = Path.GetFullPath(YtDlpExePath);
            string ffExe = Path.GetFullPath(FfmpegExePath);
            string fpExe = Path.GetFullPath(FfprobeExePath);

            Task<string> task = Task.Run(async () =>
            {
                try
                {
                    Directory.CreateDirectory(toolsDir);
                    using HttpClient http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("iiReborn/1.0");

                    if (!File.Exists(ytExe))
                    {
                        byte[] ytBytes = await http.GetByteArrayAsync(YtDlpDownloadUrl);
                        File.WriteAllBytes(ytExe, ytBytes);
                    }

                    if (!File.Exists(ffExe) || !File.Exists(fpExe))
                    {
                        string tempZip = Path.Combine(toolsDir, "ffmpeg_temp.zip");
                        using (Stream netStream = await http.GetStreamAsync(FfmpegZipUrl))
                        using (FileStream fs = new FileStream(tempZip, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true))
                        {
                            await netStream.CopyToAsync(fs);
                        }

                        using (ZipArchive archive = ZipFile.OpenRead(tempZip))
                        {
                            ZipArchiveEntry ffEntry = archive.Entries.FirstOrDefault(e => e.Name.Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase));
                            if (ffEntry != null)
                            {
                                using Stream entryStream = ffEntry.Open();
                                using FileStream outFile = new FileStream(ffExe, FileMode.Create, FileAccess.Write, FileShare.None);
                                entryStream.CopyTo(outFile);
                            }

                            ZipArchiveEntry fpEntry = archive.Entries.FirstOrDefault(e => e.Name.Equals("ffprobe.exe", StringComparison.OrdinalIgnoreCase));
                            if (fpEntry != null)
                            {
                                using Stream entryStream = fpEntry.Open();
                                using FileStream outFile = new FileStream(fpExe, FileMode.Create, FileAccess.Write, FileShare.None);
                                entryStream.CopyTo(outFile);
                            }
                        }

                        if (File.Exists(tempZip))
                            File.Delete(tempZip);

                        if (!File.Exists(ffExe))
                            return "ffmpeg.exe missing from archive.";
                    }

                    return null;
                }
                catch (Exception ex)
                {
                    return ex.Message;
                }
            });

            if (CoroutineManager.instance != null)
                CoroutineManager.instance.StartCoroutine(WatchYtDlpDownloadCo(task, true));
        }

        public static void PromptYtDlpUrl()
        {
            if (ytDlpBusy)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=yellow>YT-DLP</color><color=grey>]</color> A download is already running.");
                return;
            }

            if (!File.Exists(YtDlpExePath) || !File.Exists(FfmpegExePath))
            {
                ConfirmDownloadYtDlp();
                return;
            }

            PromptText("Paste YouTube or media URL to save as MP3:", () => DownloadMediaWithYtDlp(keyboardInput), null, "Download", "Cancel");
        }

        public static void DownloadMediaWithYtDlp(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return;

            url = url.Trim();
            if (!Uri.TryCreate(url, UriKind.Absolute, out var mediaUri) ||
                (mediaUri.Scheme != Uri.UriSchemeHttp && mediaUri.Scheme != Uri.UriSchemeHttps) ||
                url.IndexOfAny(new[] { '"', '\r', '\n' }) >= 0)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>YT-DLP</color><color=grey>]</color> Invalid URL.");
                return;
            }

            RunMediaTool(url, false);
        }

        private static void RunMediaTool(string url, bool search)
        {
            if (ytDlpBusy)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=yellow>YT-DLP</color><color=grey>]</color> Download already running.");
                return;
            }

            if (!File.Exists(YtDlpExePath) || !File.Exists(FfmpegExePath))
            {
                ConfirmDownloadYtDlp();
                return;
            }

            ytDlpBusy = true;
            NotificationManager.SendNotification(search ? "Searching for a YouTube match..." : "Downloading MP3 to Soundboard...", 4000);

            string soundsDir = Path.Combine(GetGamePath(),PluginInfo.BaseDirectory,"Sounds","Downloads");
            string toolsDir = Path.GetFullPath(ToolsDirectory);
            string ytExe = Path.GetFullPath(YtDlpExePath);

            Task<string> task = Task.Run(() =>
            {
                try
                {
                    Directory.CreateDirectory(soundsDir);
                    string outTemplate = Path.Combine(soundsDir, "%(title).60s.%(ext)s");
                    string arguments = search
                        ? $"--ignore-config --flat-playlist --dump-json --encoding utf-8 --socket-timeout 8 --retries 0 -- \"{url}\""
                        : $"--ignore-config --js-runtimes node -x --audio-format mp3 --audio-quality 0 --no-playlist --ffmpeg-location \"{toolsDir}\" -o \"{outTemplate}\" \"{url}\"";

                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = ytExe,
                        Arguments = arguments,
                        StandardOutputEncoding = System.Text.Encoding.UTF8,
                        CreateNoWindow = true,
                        UseShellExecute = false,
                        RedirectStandardError = true,
                        RedirectStandardOutput = true,
                        WorkingDirectory = toolsDir
                    };

                    using Process proc = Process.Start(psi);
                    if (proc == null)
                        return "Failed to start yt-dlp.";

                    var stderrTask = proc.StandardError.ReadToEndAsync();
                    var stdoutTask = proc.StandardOutput.ReadToEndAsync();
                    proc.WaitForExit(search ? 30000 : 180000);
                    if (!proc.HasExited)
                    {
                        try { proc.Kill(); } catch { }
                        return "Download timed out.";
                    }

                    string stderr = stderrTask.GetAwaiter().GetResult();
                    string output = stdoutTask.GetAwaiter().GetResult();
                    if (!search && proc.ExitCode != 0 && stderr.Contains("HTTP Error 403"))
                        return "HTTP 403. Update yt-dlp via Download yt-dlp, then retry.";
                    if (proc.ExitCode != 0)
                        return string.IsNullOrWhiteSpace(stderr) ? $"Exit code {proc.ExitCode}" : stderr.Split('\n').LastOrDefault(l => !string.IsNullOrWhiteSpace(l)) ?? $"Exit code {proc.ExitCode}";

                    return search ? output : null;
                }
                catch (Exception ex)
                {
                    return ex.Message;
                }
            });

            if (CoroutineManager.instance != null)
                CoroutineManager.instance.StartCoroutine(WatchYtDlpDownloadCo(task, false, search));
        }

        private static IEnumerator WatchYtDlpDownloadCo(Task<string> task, bool isToolSetup, bool search = false)
        {
            WaitForSeconds wait = new WaitForSeconds(0.25f);
            while (!task.IsCompleted)
                yield return wait;

            ytDlpBusy = false;
            if (search)
            {
                ConfirmRecording(task.Result);
                yield break;
            }
            string err = task.Result;
            if (string.IsNullOrEmpty(err))
            {
                NotificationManager.SendNotification(isToolSetup
                    ? "<color=grey>[</color><color=green>YT-DLP</color><color=grey>]</color> Tools downloaded! Use YouTube to MP3."
                    : "<color=grey>[</color><color=green>YT-DLP</color><color=grey>]</color> Saved MP3 to Soundboard!", 4000);
                LoadSoundboard(false);
            }
            else
            {
                NotificationManager.SendNotification($"<color=grey>[</color><color=red>YT-DLP</color><color=grey>]</color> Failed: {err}", 5000);
            }
        }
    }
}

namespace iiMenu.Menu
{
    using TMPro;
    using UnityEngine.InputSystem;
    using iiMenu.Mods;
    using iiMenu.Utilities;
    using static iiMenu.Menu.ThemeBrowser;

    internal static class SoundboardPage
    {
        const string Prefix = "Soundboard:";
        const int Size = 5;
        static readonly string[] Tabs = { "Sounds", "Folders", "Download" };
        static readonly List<Action> actions = new List<Action>();
        static readonly List<(string label, Action tap, string path)> rows = new List<(string label, Action tap, string path)>();
        static readonly List<string> stars = new List<string>(), recent = new List<string>();
        static readonly List<string> files = new List<string>(), folders = new List<string>();
        static readonly HashSet<string> formats = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".wav", ".ogg", ".mp3", ".aiff", ".aif" };
        static string Root => Path.Combine(FileUtilities.GetGamePath(), PluginInfo.BaseDirectory, "Sounds");
        static string Data => Path.Combine(FileUtilities.GetGamePath(), PluginInfo.BaseDirectory, "Soundboard");
        static int tab, page, optionsPage, version;
        static string folder, filter, options, collection, bound;
        static bool dirty = true, initialized, pressed;
        static Color key, ink, bg, active;
        static RectTransform panel;
        static readonly List<(BoxCollider hit,string path)> pads = new List<(BoxCollider hit,string path)>();
        internal static bool Requested => !Main.clickGUI && !Main.NoticePending && !Main.isSearching &&
            !Main.inTextInput && Main.CurrentPrompt == null && Buttons.CurrentCategoryName == "Soundboard";
        internal static int Count => actions.Count;
        internal static bool Supported(string path) => formats.Contains(Path.GetExtension(path));
        internal static void Invalidate() => dirty = true;
        static string Name(string path) => Path.GetFileNameWithoutExtension(path).Replace('_',' ');
        static int Pages => Math.Max(1, (rows.Count + Size - 1) / Size);

        internal static void Open()
        {
            Soundboard.Subdirectory = "";
            Select(0);
            Buttons.CurrentCategoryName = "Soundboard";
            if (!Main.clickGUI)
                return;

            try
            {
                Soundboard.LoadSoundboard(false);
            }
            catch (Exception ex)
            {
                NotificationManager.SendNotification("Could not refresh soundboard: " + ex.Message);
                throw;
            }
        }

        static void Select(int index)
        {
            tab = index;
            folder = filter = options = collection = null;
            page = 0;
            Main.joystickButtonSelected = 0;
            dirty = true;
        }

        static void Save(string name, List<string> paths)
        {
            try
            {
                Directory.CreateDirectory(Data);
                File.WriteAllLines(Path.Combine(Data,name),paths);
            }
            catch (IOException ex) { SoundboardManager.Warn("Could not save the sound list", ex); }
            catch (UnauthorizedAccessException ex) { SoundboardManager.Warn("Could not save the sound list", ex); }
        }

        static void Scan()
        {
            dirty = false;
            files.Clear();
            folders.Clear();
            try
            {
                Directory.CreateDirectory(Root);
                var pending = new Stack<string>();
                pending.Push(Root);
                while (pending.Count > 0)
                {
                    string dir = pending.Pop();
                    try
                    {
                        foreach (var path in Directory.GetFiles(dir))
                            if (Supported(path)) files.Add(Path.GetRelativePath(Root,path));
                        foreach (var child in Directory.GetDirectories(dir))
                        {
                            if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0) continue;
                            folders.Add(Path.GetRelativePath(Root,child));
                            pending.Push(child);
                        }
                    }
                    catch (UnauthorizedAccessException ex) { LogManager.LogError("Could not read sounds in " + dir + ". " + ex); }
                    catch (IOException ex) { LogManager.LogError("Could not read sounds in " + dir + ". " + ex); }
                }
                files.Sort((a,b) => StringComparer.OrdinalIgnoreCase.Compare(Path.GetFileName(a),Path.GetFileName(b)));
                folders.Sort(StringComparer.OrdinalIgnoreCase);
                if (!initialized)
                {
                    initialized = true;
                    Load("favorites.txt",stars);
                    Load("recent.txt",recent);
                }
            }
            catch (Exception ex) { SoundboardManager.Warn("Could not scan the sounds folder", ex); }

            void Load(string name, List<string> dest)
            {
                string file = Path.Combine(Data,name);
                if (File.Exists(file)) dest.AddRange(File.ReadAllLines(file).Where(x => files.Contains(x)).Distinct());
            }
        }

        static void Back()
        {
            if (options != null) { options = null; page = optionsPage; return; }
            if (filter != null) filter = null;
            else if (collection == "Downloads") Select(2);
            else if (collection != null) collection = null;
            else if (folder != null) folder = Path.GetDirectoryName(folder) is string parent && parent.Length > 0 ? parent : null;
            else { Buttons.CurrentCategoryName = "Main"; return; }
            page = 0;
        }

        static void Search()
        {
            if (tab == 2 && options == null) { Soundboard.SearchMyInstantsPrompt(true); return; }
            Main.PromptText("Search sounds", () =>
            {
                Select(0);
                filter = Main.keyboardInput.Trim();
                if (filter.Length == 0) filter = null;
            }, null, "Search", "Cancel");
        }

        static void BuildRows()
        {
            rows.Clear();
            void Add(string title, Action call) => rows.Add((title,call,null));
            if (options != null)
            {
                string path = options;
                Add("Play", () => Play(path));
                Add("Preview locally", () => Play(path,true));
                Add(stars.Contains(path) ? "Remove from Favorites" : "Add to Favorites", () =>
                {
                    if (!stars.Remove(path)) stars.Insert(0,path);
                    Save("favorites.txt",stars);
                    Back();
                });
                Add("Open Sounds Folder",Soundboard.OpenSoundFolder);
                Add("Back", Back);
                return;
            }
            if (tab == 2)
            {
                Add("Search MyInstants", () => Soundboard.SearchMyInstantsPrompt(true));
                Add("Trending Sounds", Soundboard.Trending);
                Add("YouTube to MP3", Soundboard.PromptYtDlpUrl);
                Add("Spotify to MP3", Soundboard.PromptSpotify);
                Add("Downloads", () => { Select(1); collection = "Downloads"; });
                return;
            }
            IEnumerable<string> source = files;
            if (tab == 1 && collection == null)
            {
                if (folder == null)
                {
                    Add("Favorites", () => { collection = "Favorites"; page = 0; });
                    Add("Recently Played", () => { collection = "Recently Played"; page = 0; });
                    Add("Original Sounds", Soundboard.LoadServerSoundLibrary);
                }
                foreach (string child in folders.Where(x => Path.GetDirectoryName(x) == (folder ?? "")))
                    Add(Path.GetFileName(child), () => { folder = child; page = 0; });
                if (folder == null)
                {
                    Add("Open Sounds Folder", Soundboard.OpenSoundFolder);
                    Add("Refresh Sounds", () => dirty = true);
                    return;
                }
                source = files.Where(x => Path.GetDirectoryName(x) == folder);
            }
            if (collection == "Favorites") source = stars.Where(files.Contains);
            if (collection == "Recently Played") source = recent.Where(files.Contains);
            if (collection == "Downloads") source = files.Where(x => x.StartsWith("MyInstants" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || x.StartsWith("Downloads" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
            if (filter != null) source = source.Where(x => Name(x).IndexOf(filter,StringComparison.OrdinalIgnoreCase) >= 0);
            foreach (string path in source)
                rows.Add((Name(path), () => Play(path),path));
        }

        static void Colors()
        {
            ink = Color.white;
            switch (MenuTheme.Selected)
            {
                case ThemeId.Untitled:
                    bg = new Color32(12,12,12,255); key = new Color32(25,25,25,255); active = new Color32(62,62,62,255); break;
                case ThemeId.Hamburbur:
                    bg = new Color32(21,22,51,255); key = new Color32(12,14,33,255); active = new Color32(53,66,145,255); break;
                case ThemeId.Sakura:
                    bg = new Color32(37,18,28,255); key = new Color32(252,86,219,255); active = new Color32(139,44,106,255);
                    ink = new Color32(255,233,190,255); break;
                default:
                    bg = Main.backgroundColor.GetCurrentColor(); key = Main.buttonColors[0].GetCurrentColor();
                    ink = Main.textColors[1].GetCurrentColor(); active = Color.Lerp(key,Color.black,.34f); break;
            }
        }

        static void Text(Transform parent, string text, float x,float y,float width,float height,bool left=false)
        {
            var label = Label(parent,text,x,y,width,height,ink);
            label.richText = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.fontSizeMin = 11;
            if (left) label.alignment = TextAlignmentOptions.Left;
            if (MenuTheme.Selected == ThemeId.Original) label.fontStyle = Main.activeFontStyle;
            if (MenuTheme.Selected == ThemeId.Sakura) label.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
        }

        static void Key(string title,float x,float y,float w,float h,Action call,bool selected=false,bool row=false,string path=null)
        {
            int id = actions.Count;
            var tile = SolidPlate(panel,x,y,w,h,selected ? active : key,true);
            if (selected || (Main.joystickMenu && Main.joystickButtonSelected == id))
                Plate(tile,0,-h/2+1.5f,w,3,ink);
            var hit = tile.GetComponent<BoxCollider>();
            tile.gameObject.AddComponent<ButtonCollider>().relatedText = Prefix + id;
            Text(tile,title,0,0,w-(row?22:6),row?22:18,row);
            actions.Add(call);
            pads.Add((hit,path));
        }

        internal static GameObject Mount(Transform menu)
        {
            if (dirty) Scan();
            BuildRows();
            Colors();
            actions.Clear();
            pads.Clear();
            page = Mathf.Clamp(page,0,Pages-1);
            var carrier = new GameObject("Soundboard space").transform;
            carrier.SetParent(menu,true);
            panel = Rect(carrier,"Soundboard",0,0,316,484);
            panel.gameObject.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            panel.localRotation = Quaternion.Euler(180,90,90);
            panel.localScale = Vector3.one*.001f;
            panel.localPosition = Vector3.right*.05f;
            var background = SolidPlate(panel,0,0,316,484,bg,false);
            Key("Back",-119,211,56,37,Back);
            Text(panel,options != null ? Name(options) : collection ?? (folder != null ? Path.GetFileName(folder) : filter ?? "Soundboard"),0,211,168,24);
            Key("Search",119,211,56,37,Search);
            for(int i=0;i<3;i++)
            {
                int slot=i;
                Key(Tabs[i],(i-1)*100,164,94,38,()=>Select(slot),tab==i);
            }
            if (rows.Count == 0) Text(panel,"No sounds found",0,25,282,21);
            for(int i=0;i<Size && page*Size+i<rows.Count;i++)
            {
                var entry=rows[page*Size+i];
                Key(entry.label,0,109-i*54,294,47,entry.tap,false,true,entry.path);
            }
            Key("<",-111,-151,72,36,()=>Move(-1));
            Text(panel,$"{page+1} / {Pages}",0,-151,126,20);
            Key(">",111,-151,72,36,()=>Move(1));
            Key("Stop All",-44,-205,206,46,Soundboard.StopAllSounds);
            Key("Settings",107,-205,80,46,()=>{
                Soundboard.soundboardSettingsReturnCategory="Soundboard";
                Buttons.CurrentCategoryName="Soundboard Settings";
            });
            Main.joystickButtonSelected=Mathf.Clamp(Main.joystickButtonSelected,0,Count-1);
            Main.joystickSelectedButton=Prefix+Main.joystickButtonSelected;
            return background.gameObject;
        }

        static void Move(int delta) => page = (page+Pages+delta)%Pages;

        internal static bool Handle(string action)
        {
            if (!Requested) return false;
            if (action=="NextPage" || action=="PreviousPage") Move(action=="NextPage"?1:-1);
            else if (action=="Global Return") Back();
            else if (action != null && action.StartsWith(Prefix,StringComparison.Ordinal))
            {
                if (!int.TryParse(action.Substring(Prefix.Length),out int id) || id<0 || id>=Count) return true;
                var pad=pads[id];
                if (pad.path != null && pad.hit)
                {
                    CoroutineManager.instance.StartCoroutine(Press(pad.hit,pad.path));
                    return true;
                }
                actions[id]();
            }
            else return false;
            Main.ReloadMenu();
            return true;
        }

        static IEnumerator Press(BoxCollider hit,string path)
        {
            float start=Time.unscaledTime;
            bool mouse=Mouse.current?.leftButton.isPressed == true;
            while (hit && hit.gameObject.activeInHierarchy && Requested)
            {
                bool down=Main.joystickMenu ? Main.leftJoystickClick : mouse ? Mouse.current?.leftButton.isPressed == true :
                    Main.buttonCollider && Vector3.Distance(hit.ClosestPoint(Main.buttonCollider.bounds.center), Main.buttonCollider.bounds.center) <= Main.buttonCollider.bounds.extents.x;
                if (!down) { Play(path); yield break; }
                if (Time.unscaledTime-start>=.5f)
                {
                    optionsPage=page;
                    options=path;
                    Main.ReloadMenu();
                    yield break;
                }
                yield return null;
            }
        }

        internal static void CancelPlayback()
        {
            version++;
            bound = null;
            pressed = false;
        }

        internal static void Release()
        {
            CancelPlayback();
            actions.Clear();
            rows.Clear();
            pads.Clear();
            panel = null;
            dirty = true;
        }

        internal static void Tick()
        {
            SoundboardManager.CheckVoicePlayback();
            if (bound == null) return;
            if (Soundboard.BindMode == 0) { bound = null; return; }
            bool down = Soundboard.BindMode switch
            {
                1 => Main.rightPrimary, 2 => Main.rightSecondary,
                3 => Main.leftPrimary, 4 => Main.leftSecondary,
                5 => Main.leftGrab, 6 => Main.rightGrab,
                7 => Main.leftTrigger > .5f, 8 => Main.rightTrigger > .5f,
                9 => Main.leftJoystickClick, 10 => Main.rightJoystickClick,
                _ => false
            };
            if (down && !pressed) StartClip(bound,false);
            pressed = down;
        }

        static void Play(string path,bool preview=false)
        {
            if (!preview && Soundboard.BindMode > 0)
            {
                bound = bound == path ? null : path;
                NotificationManager.SendNotification(bound == null ? "Sound unbound" : "Bound " + Name(path));
                return;
            }
            StartClip(path,preview);
        }

        internal static IEnumerator Download(string url, string path)
        {
            int request = version;
            string absolute = Path.Combine(Root,path);
            if (!File.Exists(absolute))
            {
                using var web = UnityWebRequest.Get(url);
                web.timeout = 30;
                web.SetRequestHeader("User-Agent", AssetUtilities.BrowserUserAgent);
                yield return web.SendWebRequest();
                var data = web.downloadHandler?.data;
                if (web.result != UnityWebRequest.Result.Success || data == null || data.Length < 4 ||
                    !(data[0] == 255 && (data[1] & 224) == 224 ||
                      data[0] == 'I' && data[1] == 'D' && data[2] == '3' ||
                      data[0] == 'O' && data[1] == 'g' && data[2] == 'g' && data[3] == 'S'))
                {
                    NotificationManager.SendNotification("Download failed for " + Name(path));
                    yield break;
                }
                string temp = absolute + "." + Guid.NewGuid() + ".tmp";
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(absolute));
                    File.WriteAllBytes(temp,data);
                    File.Move(temp,absolute);
                }
                catch (Exception ex)
                {
                    LogManager.LogError("Could not save the sound. " + ex);
                    try { File.Delete(temp); } catch (Exception cleanup) { LogManager.LogError("Could not remove the temporary sound file. " + cleanup); }
                    if (!File.Exists(absolute))
                    {
                        NotificationManager.SendNotification("Could not save " + Name(path));
                        yield break;
                    }
                }
                Invalidate();
                NotificationManager.SendNotification("Downloaded " + Name(path));
                if (Requested) Main.ReloadMenu();
            }
            if (version == request) StartClip(path,false);
        }

        static void StartClip(string path,bool preview)
        {
            if (!preview && !Soundboard.OverlapAudio)
            {
                string binding = bound;
                Soundboard.StopAllSounds();
                bound = binding;
            }
            CoroutineManager.instance.StartCoroutine(Load(path,preview,version));
        }

        static IEnumerator Load(string path,bool preview,int request)
        {
            string absolute = Path.GetFullPath(Path.Combine(Root,path));
            LogManager.Log("Loading sound " + absolute);
            if (!File.Exists(absolute))
            {
                dirty = true;
                NotificationManager.SendNotification("Sound file missing. Refresh your sounds.");
                yield break;
            }
            string key = "Sounds/" + path.Replace('\\','/');
            if (!AssetUtilities.audioFilePool.TryGetValue(key,out var clip) || !clip)
            {
                string ext = FileUtilities.GetFileExtension(path);
                UnityWebRequest audioRequest;
                try
                {
                    audioRequest = UnityWebRequestMultimedia.GetAudioClip(new Uri(absolute).AbsoluteUri,
                        ext == "aif" ? AudioType.AIFF : FileUtilities.GetAudioType(ext));
                }
                catch (Exception ex)
                {
                    SoundboardManager.Warn("Could not open the sound file", ex);
                    yield break;
                }
                using var web = audioRequest;
                web.timeout=15;
                yield return web.SendWebRequest();
                if (request != version) yield break;
                if (web.result == UnityWebRequest.Result.Success)
                {
                    try { clip = DownloadHandlerAudioClip.GetContent(web); }
                    catch (Exception ex) { SoundboardManager.Warn("Could not decode the sound", ex); clip = null; }
                }
                else
                    LogManager.LogError("Could not load sound " + absolute + ". " + web.error);
                if (!clip || clip.samples == 0)
                {
                    NotificationManager.SendNotification("Could not decode " + Path.GetFileName(path));
                    yield break;
                }
                if (AssetUtilities.audioFilePool.TryGetValue(key,out var existing) && existing)
                {
                    UnityEngine.Object.Destroy(clip);
                    clip = existing;
                }
                else AssetUtilities.audioFilePool[key] = clip;
            }
            if (preview)
            {
                SoundboardManager.PlayLocalPreview(clip);
                yield break;
            }
            bool first = true;
            while (request == version && clip)
            {
                try { if (!Soundboard.TryPlayAudio(clip)) yield break; }
                catch (Exception ex)
                {
                    SoundboardManager.Warn("Could not play the sound", ex);
                    yield break;
                }
                if (first)
                {
                    first = false;
                    recent.Remove(path);
                    recent.Insert(0,path);
                    if (recent.Count > 20) recent.RemoveRange(20,recent.Count-20);
                    Save("recent.txt",recent);
                }
                if (!Soundboard.LoopAudio || clip.length <= 0) yield break;
                yield return new WaitForSecondsRealtime(clip.length);
                if (!Soundboard.LoopAudio) yield break;
            }
        }
    }
}
