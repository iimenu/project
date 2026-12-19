/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using BepInEx;
using ExitGames.Client.Photon;
using GorillaExtensions;
using GorillaLocomotion;
using GorillaNetworking;
using GorillaTagScripts;
using HarmonyLib;
using iiMenu.Classes.Menu;
using iiMenu.Classes.Mods;
using iiMenu.Extensions;
using iiMenu.Managers;
using iiMenu.Mods;
using iiMenu.Patches;
using iiMenu.Patches.Menu;
using iiMenu.Utilities;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using UnityEngine.TextCore;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.XR;
using Valve.Newtonsoft.Json;
using Valve.VR;
using WebSocketSharp;
using static iiMenu.Utilities.AssetUtilities;
using static iiMenu.Utilities.FileUtilities;
using static iiMenu.Utilities.RandomUtilities;
using ButtonCollider = iiMenu.Classes.Menu.ButtonCollider;
using CommonUsages = UnityEngine.XR.CommonUsages;

using JoinType = GorillaNetworking.JoinType;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;
using Input = iiMenu.Input;

namespace iiMenu.Menu
{
    [HarmonyPatch(typeof(GTPlayer), nameof(GTPlayer.LateUpdate))]
    public class Main : MonoBehaviour // Do not get rid of this. I don't know why, the entire class kills itself.
    {
        public static GameObject TelemetryObject;

        private static Camera _mainCam;
        public static Camera MainCam
        {
            get
            {
                if (_mainCam == null)
                    _mainCam = Camera.main;
                return _mainCam;
            }
        }

        /// Runs on first frame of <see cref="GTPlayer.LateUpdate"/> after menu is launched
        public static void OnLaunch()
        {
            if (CoroutineManager.instance == null)
                LogManager.LogError("CoroutineManager instance is null on menu launch. Features may not function properly.");

            if (NotificationManager.Instance == null)
                LogManager.LogError("CoroutineManager instance is null on menu launch. Features may not function properly.");

            timeMenuStarted = Time.time;
            IsSteam = PlayFabAuthenticator.instance.platform;

            InitializeFonts();
            activeFont = AgencyFB;

            NetworkSystem ns = NetworkSystem.Instance;
            if (ns != null)
            {
                ns.OnJoinedRoomEvent += OnJoinRoom;
                ns.OnReturnedToSinglePlayer += OnLeaveRoom;
                ns.OnMasterClientSwitchedEvent += OnMasterClientSwitch;
                ns.OnPlayerJoined += OnPlayerJoin;
                ns.OnPlayerLeft += OnPlayerLeave;
            }

            WalkSimCursorPatch.Install();

            OnMenuClosed += ThrowableMenuManager.OnMenuClosed;
            OnMenuClosed += DestroyPCBackground;

            SerializePatch.OnSerialize += OnSerialize;
            PlayerSerializePatch.OnPlayerSerialize += OnPlayerSerialize;

            CrystalMaterial = GetObject("Environment Objects/LocalObjects_Prefab/ForestToCave/C_Crystal_Chunk")?.GetComponent<Renderer>()?.material;
            TryOnRoom = GetObject("NetworkTriggers/Cosmetics Room Triggers/TryOnRoom");

            fullModAmount ??= Buttons.buttons.SelectMany(list => list).ToArray().Length;

            TelemetryClient.EnsureStarted();

            try
            {
                string allButtonsPath = $"{PluginInfo.BaseDirectory}/AllButtons.txt";

                string[] newButtonNames = Buttons.buttons
                        .SelectMany(list => list)
                        .Select(button => button.buttonText)
                        .ToArray();

                if (File.Exists(allButtonsPath))
                {
                    string[] oldButtonNames = File.ReadAllText(allButtonsPath).Split("\n");

                    foreach (string name in newButtonNames)
                    {
                        if (oldButtonNames.Contains(name)) continue;
                        ButtonInfo button = Buttons.GetIndex(name);
                        string buttonText = button.overlapText ?? button.buttonText;
                        button.overlapText ??= buttonText + " <color=grey>[</color><color=green>New</color><color=grey>]</color>";
                    }
                }

                File.WriteAllText(allButtonsPath, string.Join("\n", newButtonNames));
            }
            catch { }

            try
            {
                Sound.LoadSoundboard(false);
            }
            catch (Exception exc)
            {
                LogManager.LogError(
                $"Error with Sound.LoadSoundboard() at {exc.StackTrace}: {exc.Message}");
            }

            try
            {
                Movement.LoadMacros();
            }
            catch (Exception exc)
            {
                LogManager.LogError(
                $"Error with Movement.LoadMacros() at {exc.StackTrace}: {exc.Message}");
            }

            try
            {
                VoiceAssistant.Load();
            }
            catch (Exception exc)
            {
                LogManager.LogError(
                $"Error with VoiceAssistant.Load() at {exc.StackTrace}: {exc.Message}");
            }

            loadPreferencesTime = Time.time;
            if (File.Exists($"{PluginInfo.BaseDirectory}/iiMenu_Preferences.txt"))
            {
                try
                {
                    Settings.LoadPreferences();
                }
                catch (Exception exc)
                {
                    LogManager.LogError(
                    $"Error with Settings.LoadPreferences() at {exc.StackTrace}: {exc.Message}");

                    CoroutineManager.instance.StartCoroutine(DelayLoadPreferences());
                }
            }
            else
            {
                Settings.SetTheme(70);
            }

            try
            {
                Settings.LoadPCControls();
            }
            catch (Exception exc)
            {
                LogManager.LogError(
                $"Error with Settings.LoadPCControls() at {exc.StackTrace}: {exc.Message}");
            }

            var menuDirectory = new DirectoryInfo(Path.Combine(GetGamePath(), PluginInfo.BaseDirectory));
            if (menuDirectory.Exists && menuDirectory.CreationTime <= DateTime.Now.AddYears(-1))
                AchievementManager.UnlockAchievement(new AchievementManager.Achievement
                {
                    name = "Veteran",
                    description = "Use the menu for over a year.",
                    icon = "Images/Achievements/veteran.png"
                });


            if (PatchHandler.PatchErrors > 0)
            {
                if (PatchHandler.CriticalPatchFailed)
                {
                    string message = "A critical patch has failed, and you have been blocked from joining rooms for safety reasons. Please report this as an issue to the GitHub repository."; 
                    NotificationManager.SendNotification($"<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> {message}", 10000);
                    GorillaComputer.instance.GeneralFailureMessage(message);
                    if (NetworkSystem.Instance.InRoom)
                        NetworkSystem.Instance.ReturnToSinglePlayer();
                }
                else
                    NotificationManager.SendNotification($"<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> {PatchHandler.PatchErrors} patch{(PatchHandler.PatchErrors > 1 ? "es" : "")} failed to initialize. Please report this as an issue to the GitHub repository.", 10000);
            }
                
        }

        private static SmtcReader.Snapshot lastMusicTrack;
        private static TextMeshPro musicTitle, musicArtist;
        private static Material musicPlayIcon;
        private static float musicRefresh;

        private static readonly Dictionary<int, bool> leftInputs = new Dictionary<int, bool>();
        private static readonly Dictionary<int, bool> rightInputs = new Dictionary<int, bool>();
        private static readonly Dictionary<string, bool> Inputs = new Dictionary<string, bool>();
        private static readonly List<(long, float)> toRemoveAura = new List<(long, float)>();
        private static readonly List<(Vector3, Quaternion, Vector3)> toRemoveCube = new List<(Vector3, Quaternion, Vector3)>();
        private static readonly List<string> toRemoveLabel = new List<string>();

        public static void Prefix()
        {
            if (!Plugin.MenuReady) return;
            FrameProfiler.Begin("Menu");

            RefreshLivePage();
            if (menu && musicTitle && Time.unscaledTime >= musicRefresh)
            {
                musicRefresh = Time.unscaledTime + .08f;
                SmtcReader.ShowControls();
                var musicTrack = SmtcReader.Current();
                if (!ReferenceEquals(lastMusicTrack, musicTrack))
                {
                    musicTitle.SafeSetText(musicTrack.HasData ? musicTrack.Title : "No media playing");
                    musicArtist.SafeSetText(musicTrack.HasData ? musicTrack.Artist : "");
                    if (musicCoverMat && (lastMusicTrack == null || lastMusicTrack.Art != musicTrack.Art))
                    {
                        musicCoverMat.mainTexture = Important.Icon;
                        musicCoverMat.color = musicCoverMat.mainTexture ? Color.white : Color.black;
                    }
                    if (musicPlayIcon && (lastMusicTrack == null || lastMusicTrack.Paused != musicTrack.Paused))
                        musicPlayIcon.mainTexture = RebornPanels.MusicIcon(1, musicTrack.Paused);
                    lastMusicTrack = musicTrack;
                }
            }

            WalkSimCursorPatch.EnsureInstalled();

            if (gunLocked && (lockTarget == null || !RigUtilities.IsUsableRig(lockTarget)))
            {
                gunLocked = false;
                lockTarget = null;
            }

            Important.RunMicMode();

            #region Diagnostics
            if (!xrStateLogged)
            {
                try
                {
                    xrStateLogged = true;
                    LogManager.Log($"XR state — isDeviceActive={XRSettings.isDeviceActive}, XRSettings.enabled={XRSettings.enabled} (cursor control is keyboard-driven, not XR-driven)");
                }
                catch { }
            }
            #endregion

            #region Controls
            try
            {
                rightPrimary = ControllerInputPoller.instance.rightControllerPrimaryButton || Input.GetKey(Settings.pcBindings[Settings.ControllerBinding.RightPrimaryButton]);
                rightSecondary = ControllerInputPoller.instance.rightControllerSecondaryButton || Input.GetKey(Settings.pcBindings[Settings.ControllerBinding.RightSecondaryButton]);
                leftPrimary = ControllerInputPoller.instance.leftControllerPrimaryButton || Input.GetKey(Settings.pcBindings[Settings.ControllerBinding.LeftPrimaryButton]);
                leftSecondary = ControllerInputPoller.instance.leftControllerSecondaryButton || Input.GetKey(Settings.pcBindings[Settings.ControllerBinding.LeftSecondaryButton]);
                leftGrab = ControllerInputPoller.instance.leftGrab || Input.GetKey(Settings.pcBindings[Settings.ControllerBinding.LeftGrip]);
                rightGrab = ControllerInputPoller.instance.rightGrab || Input.GetKey(Settings.pcBindings[Settings.ControllerBinding.RightGrip]);
                leftTrigger = ControllerInputPoller.TriggerFloat(XRNode.LeftHand);
                rightTrigger = ControllerInputPoller.TriggerFloat(XRNode.RightHand);

                if (Input.GetKey(Settings.pcBindings[Settings.ControllerBinding.LeftTrigger]))
                    leftTrigger = 1f;

                if (Input.GetKey(Settings.pcBindings[Settings.ControllerBinding.RightTrigger]))
                    rightTrigger = 1f;

                if (IsSteam)
                {
                    leftJoystick = SteamVR_Actions.gorillaTag_LeftJoystick2DAxis.GetAxis(SteamVR_Input_Sources.LeftHand);
                    rightJoystick = SteamVR_Actions.gorillaTag_RightJoystick2DAxis.GetAxis(SteamVR_Input_Sources.RightHand);

                    leftJoystickClick = SteamVR_Actions.gorillaTag_LeftJoystickClick.GetState(SteamVR_Input_Sources.LeftHand);
                    rightJoystickClick = SteamVR_Actions.gorillaTag_RightJoystickClick.GetState(SteamVR_Input_Sources.RightHand);
                }
                else
                {
                    ControllerInputPoller.instance.leftControllerDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out leftJoystick);
                    ControllerInputPoller.instance.rightControllerDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out rightJoystick);

                    ControllerInputPoller.instance.leftControllerDevice.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out leftJoystickClick);
                    ControllerInputPoller.instance.rightControllerDevice.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out rightJoystickClick);
                }

                bool upArrowPressed = Input.GetKey(KeyCode.UpArrow);
                bool downArrowPressed = Input.GetKey(KeyCode.DownArrow);
                bool leftArrowPressed = Input.GetKey(KeyCode.LeftArrow);
                bool rightArrowPressed = Input.GetKey(KeyCode.RightArrow);
                bool arrowKeysPressed = upArrowPressed || downArrowPressed || leftArrowPressed || rightArrowPressed;

                if (arrowKeysPressed)
                    leftJoystick = new Vector2((rightArrowPressed ? 1f : 0f) + (leftArrowPressed ? -1f : 0f), (upArrowPressed ? 1f : 0f) + (downArrowPressed ? -1f : 0f));

                if (Input.GetKey(Settings.pcBindings[Settings.ControllerBinding.JoystickClick]))
                    leftJoystickClick = true;

                if (Input.GetKey(Settings.pcBindings[Settings.ControllerBinding.RightJoystickClick]))
                    rightJoystickClick = true;

                if (adaptiveButtons)
                {
                    switch (ControllerUtilities.GetLeftControllerType())
                    {
                        case ControllerUtilities.ControllerType.ValveIndex:
                            leftGrab = ControllerInputPoller.instance.leftControllerGripFloat > 0.75f;
                            break;
                        case ControllerUtilities.ControllerType.VIVE:
                            leftPrimary = leftJoystickClick;
                            break;
                    }

                    switch (ControllerUtilities.GetRightControllerType())
                    {
                        case ControllerUtilities.ControllerType.ValveIndex:
                            rightGrab = ControllerInputPoller.instance.rightControllerGripFloat > 0.75f;
                            break;
                        case ControllerUtilities.ControllerType.VIVE:
                            rightPrimary = rightJoystickClick;
                            break;
                    }
                }

                bool anyBindingPressed = false;
                foreach (KeyCode key in Settings.pcBindings.Values)
                {
                    if (Input.GetKey(key))
                    {
                        anyBindingPressed = true;
                        break;
                    }
                }

                shouldBePC = anyBindingPressed
                            || Mouse.current.leftButton.isPressed
                            || Mouse.current.rightButton.isPressed
                            || arrowKeysPressed;
            }
            catch { }
            #endregion

            try
            {
                #region First Load Condition
                if (!HasLoaded)
                {
                    HasLoaded = true;
                    OnLaunch();
                }
                #endregion

                #region Menu Spawn Condition
                leftInputs.Clear();
                leftInputs.Add(0, leftPrimary);
                leftInputs.Add(1, leftSecondary);
                leftInputs.Add(2, leftGrab);
                leftInputs.Add(3, leftTrigger > 0.5f);
                leftInputs.Add(4, leftJoystickClick);

                rightInputs.Clear();
                rightInputs.Add(0, rightPrimary);
                rightInputs.Add(1, rightSecondary);
                rightInputs.Add(2, rightGrab);
                rightInputs.Add(3, rightTrigger > 0.5f);
                rightInputs.Add(4, rightJoystickClick);

                bool qHeld = Input.GetKey(KeyCode.Q) || (Keyboard.current != null && Keyboard.current.qKey.isPressed);

                bool isKeyboardCondition = qHeld || (inTextInput && isKeyboardPc);
                bool buttonCondition = rightHand ? rightInputs[menuButtonIndex] : leftInputs[menuButtonIndex];

                if (oneHand)
                    buttonCondition = rightHand ? leftInputs[menuButtonIndex] : rightInputs[menuButtonIndex];

                if (bothHands)
                {
                    buttonCondition = rightInputs[menuButtonIndex] || leftInputs[menuButtonIndex];
                    if (buttonCondition)
                        openedwithright = rightInputs[menuButtonIndex];
                }

                if (!XRSettings.isDeviceActive)
                    buttonCondition = false;

                if (wristMenu)
                {
                    bool shouldOpen = Vector3.Distance(GorillaTagger.Instance.leftHandTransform.position + GorillaTagger.Instance.leftHandTransform.forward * 0.1f, ControllerUtilities.GetTrueRightHand().position) < 0.1f;
                    if (rightHand)
                        shouldOpen = Vector3.Distance(ControllerUtilities.GetTrueLeftHand().position, GorillaTagger.Instance.rightHandTransform.position + GorillaTagger.Instance.rightHandTransform.forward * 0.1f) < 0.1f;

                    if (shouldOpen && !lastChecker)
                        wristOpen = !wristOpen;

                    lastChecker = shouldOpen;

                    buttonCondition = wristOpen;
                }

                if (joystickMenu)
                {
                    bool shouldOpen = rightJoystickClick;

                    if (shouldOpen && !lastChecker)
                    {
                        joystickOpen = !joystickOpen;
                        joystickDelay = Time.time + 0.2f;
                    }
                    lastChecker = shouldOpen;

                    buttonCondition = joystickOpen;
                } else
                    joystickButtonSelected = 0;

                if (physicalMenu)
                {
                    if (buttonCondition)
                        physicalOpenPosition = Vector3.zero;

                    buttonCondition = true;
                }

                if (toggleButton)
                {
                    if ((buttonCondition || isKeyboardCondition) && !toggleButtonHeld)
                    {
                        toggleButtonActive = !toggleButtonActive;
                        keyboardWithToggleButton = isKeyboardCondition;
                    }

                    toggleButtonHeld = buttonCondition || isKeyboardCondition;
                    buttonCondition = toggleButtonActive;
                    isKeyboardCondition = toggleButtonActive && keyboardWithToggleButton;
                }

                buttonCondition |= isKeyboardCondition;
                buttonCondition |= inTextInput;

                if (MenuDisabled)
                {
                    if (buttonCondition && Time.time > nextDisabledNoticeTime)
                    {
                        nextDisabledNoticeTime = Time.time + 5f;
                        NotificationManager.SendNotification("<color=red>[</color><color=white>ALERT</color><color=red>]</color> <color=white>The menu is currently disabled by the developers. Check </color><color=red>discord.gg/iidk</color><color=white> for updates.</color>", 5000);
                    }

                    buttonCondition = false;
                }

                if (watchMenu)
                    buttonCondition = isKeyboardCondition;

                if (barkMenu)
                    buttonCondition = isKeyboardCondition || barkMenuOpen;

                bool throwableHandled = ThrowableMenuManager.Tick(buttonCondition, isKeyboardCondition || inTextInput);
                if (throwableHandled)
                    buttonCondition = false;

                isMenuButtonHeld = buttonCondition;
                if (!throwableHandled)
                {
                    switch (buttonCondition)
                    {
                        case true when menu == null:
                            OpenMenu();
                            break;
                        case false when menu != null:
                            CloseMenu();
                            break;
                    }

                    if (buttonCondition && menu != null)
                    {
                        RecenterMenu();
                    }
                }

                ProcessFirstPersonMouseClick();

                if (MenuWantsCursor)
                {
                    if (Cursor.lockState != CursorLockMode.None)
                        Cursor.lockState = CursorLockMode.None;
                    if (!Cursor.visible)
                        Cursor.visible = true;
                    cursorFreedByMenu = true;
                }
                else if (cursorFreedByMenu)
                {
                    cursorFreedByMenu = false;
                    if (!Important.mouseUnlocked)
                    {
                        Cursor.lockState = CursorLockMode.Locked;
                        Cursor.visible = false;
                    }
                }
                #endregion

                #region Get Camera
                try
                {
                    if (TPC == null)
                    {
                        try
                        {
                            TPC = GetObject("Player Objects/Third Person Camera/Shoulder Camera").GetComponent<Camera>();
                        }
                        catch
                        {
                            TPC = GetObject("Shoulder Camera").GetComponent<Camera>();
                        }
                    }
                }
                catch { }
                #endregion

                #region Menu Animations
                if (fpsCountAverage)
                {
                    fpsAverageNumber *= 99f;
                    fpsAverageNumber += 1f / Time.unscaledDeltaTime;
                    fpsAverageNumber /= 100f;
                }
                else
                    fpsAverageNumber = 1f / Time.unscaledDeltaTime;
                
                if (Time.time > fpsAvgTime || !fpsCountTimed)
                {
                    lastDeltaTime = Mathf.Ceil(fpsAverageNumber);
                    fpsAvgTime = Time.time + 1f;
                }

                if (fpsCount != null)
                {
                    string textToSet = ftCount ? $"FT: {Mathf.Floor(1f / lastDeltaTime * 10000f) / 10f} ms" : $"FPS: {lastDeltaTime}";
                    if (hidetitle && !noPageNumber) textToSet += "      ";
                    if (disableFpsCounter) textToSet = "";
                    if (hidetitle && !noPageNumber) textToSet += "Page " + (pageNumber + 1);

                    string fpsText = FollowMenuSettings(textToSet, false);
                    if (fpsCount.text != fpsText)
                        fpsCount.text = fpsText;
                }

                if (potatoTime != null)
                {
                    if (1f / Time.unscaledDeltaTime < 15f)
                    {
                        potatoTime += Time.unscaledDeltaTime;
                        if (potatoTime > 60f)
                        {
                            potatoTime = null;
                            AchievementManager.UnlockAchievement(new AchievementManager.Achievement
                            {
                                name = "Potato",
                                description = "Have 15 FPS for over a minute.",
                                icon = "Images/Achievements/potato.png"
                            });
                        }
                    }
                    else
                        potatoTime = 0f;
                }

                if (watermarkImage != null)
                {
                    if (watermarkRectTransform == null)
                        watermarkRectTransform = watermarkImage.GetComponent<RectTransform>();
                    Quaternion watermarkRotation = Quaternion.Euler(new Vector3(0f, 90f, 90f - ((rockWatermark && themeType != 69) ? (Mathf.Sin(Time.time * 2f) * 10f) : 0f)));
                    if (watermarkRectTransform.localRotation != watermarkRotation)
                        watermarkRectTransform.localRotation = watermarkRotation;
                }

                if (animatedTitle && title != null)
                {
                    string targetString = doCustomName ? NoRichtextTags(customMenuName) : "ii Reborn";
                    int length = (int)Mathf.PingPong(Time.time / 0.25f, targetString.Length + 1);
                    title.text = length > 0 ? targetString[..length] : "";
                }

                if (gradientTitle && title != null)
                    title.text = RichtextGradient(NoRichtextTags(title.text),
                        new[]
                        {
                            new GradientColorKey(BrightenColor(buttonColors[0].GetColor(0)), 0f),
                            new GradientColorKey(BrightenColor(buttonColors[0].GetColor(0), 0.95f), 0.5f),
                            new GradientColorKey(BrightenColor(buttonColors[0].GetColor(0)), 1f)
                        });

                if (keyboardInputObject != null)
                {
                    string keyboardDisplay = FollowMenuSettings(keyboardInput, false) + (Time.frameCount / 45 % 2 == 0 ? "|" : " ");
                    if (keyboardInputObject.text != keyboardDisplay)
                        keyboardInputObject.text = keyboardDisplay;
                }
                #endregion

                #region Menu Features
                // Fix for long menu
                if (themed == null && longmenu && pageNumber != 0)
                {
                    pageNumber = 0;
                    ReloadMenu();
                }

                // Remove physical menu reference if too far away
                if (physicalMenu && menu != null)
                {
                    try
                    {
                        if (Vector3.Distance(GorillaTagger.Instance.bodyCollider.transform.position, menu.transform.position) < 1.5f)
                        {
                            if (reference == null)
                                CreateReference();
                        }
                        else
                        {
                            if (reference != null)
                            {
                                Destroy(reference);
                                reference = null;
                            }
                        }
                    }
                    catch { }
                }

                // Bad apple theme
                if (themeType == 63)
                {
                    if (menu != null)
                    {
                        badAppleTime += Time.deltaTime;
                        badAppleTime %= 203f;
                    }

                    if (videoPlayer != null)
                    {
                        if (videoPlayer.isPlaying && menu == null)
                            videoPlayer.Stop();

                        if (!videoPlayer.isPlaying && menu != null)
                            videoPlayer.Play();
                    }
                }
                else
                {
                    if (videoPlayer != null)
                    {
                        Destroy(videoPlayer.gameObject);
                        videoPlayer = null;
                    }
                }

                // Gun sounds
                try
                {
                    if (GunSounds)
                    {
                        if (GunSpawned)
                        {
                            if (!lastGunSpawned)
                            {
                                AudioSource audioSource = SwapGunHand ? VRRig.LocalRig.leftHandPlayer : VRRig.LocalRig.rightHandPlayer;
                                audioSource.volume = buttonClickVolume / 10f;
                                audioSource.PlayOneShot(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Guns/grip-press.ogg", "Audio/Guns/grip-press.ogg"));
                            }

                            if (GetGunInput(true) && (!lastGunTrigger || (handAudioManager != null && !handAudioManager.GetComponent<AudioSource>().isPlaying)))
                            {
                                AudioSource audioSource = SwapGunHand ? VRRig.LocalRig.leftHandPlayer : VRRig.LocalRig.rightHandPlayer;
                                audioSource.volume = buttonClickVolume / 10f;
                                audioSource.PlayOneShot(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Guns/trigger-press.ogg", "Audio/Guns/trigger-press.ogg"));

                                PlayHandAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Guns/trigger-hold.ogg", "Audio/Guns/trigger-hold.ogg"), buttonClickVolume / 10f, SwapGunHand);
                            }

                            if (!GetGunInput(true) && lastGunTrigger)
                            {
                                AudioSource audioSource = SwapGunHand ? VRRig.LocalRig.leftHandPlayer : VRRig.LocalRig.rightHandPlayer;
                                audioSource.volume = buttonClickVolume / 10f;
                                audioSource.PlayOneShot(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Guns/trigger-release.ogg", "Audio/Guns/trigger-release.ogg"));

                                handAudioManager?.GetComponent<AudioSource>().Stop();
                            }
                        }
                        else
                        {
                            if (lastGunSpawned)
                            {
                                AudioSource audioSource = SwapGunHand ? VRRig.LocalRig.leftHandPlayer : VRRig.LocalRig.rightHandPlayer;
                                audioSource.volume = buttonClickVolume / 10f;
                                audioSource.PlayOneShot(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Guns/grip-release.ogg", "Audio/Guns/grip-release.ogg"));
                            }

                            if (handAudioManager != null && handAudioManager.GetComponent<AudioSource>().isPlaying)
                            {
                                handAudioManager.GetComponent<AudioSource>().Stop();

                                AudioSource audioSource = SwapGunHand ? VRRig.LocalRig.leftHandPlayer : VRRig.LocalRig.rightHandPlayer;
                                audioSource.volume = buttonClickVolume / 10f;
                                audioSource.PlayOneShot(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Guns/trigger-release.ogg", "Audio/Guns/trigger-release.ogg"));
                            }
                        }

                        lastGunSpawned = GunSpawned;
                        lastGunTrigger = GetGunInput(true);
                    }
                }
                catch { }

                // Gun Vibrations
                try
                {
                    if (GunVibrations)
                    {
                        if (GunSpawned)
                        {
                            if (!lastGunSpawnedVibration)
                                GorillaTagger.Instance.StartVibration(SwapGunHand, GorillaTagger.Instance.tagHapticStrength / 2f, 0.05f);

                            if (GetGunInput(true))
                                GorillaTagger.Instance.StartVibration(SwapGunHand, GorillaTagger.Instance.tagHapticStrength / 2f, GorillaTagger.Instance.tagHapticDuration / 2f);
                        }
                        else
                        {
                            if (lastGunSpawnedVibration)
                                GorillaTagger.Instance.StartVibration(SwapGunHand, GorillaTagger.Instance.tagHapticStrength / 2f, 0.015f);
                        }

                        lastGunSpawnedVibration = GunSpawned;
                    }
                }
                catch { }

                GunSpawned = false;

                UpdateKeyboard();

                if (annoyingMode)
                {
                    int randomChance = Random.Range(1, 400);
                    if (randomChance == 21)
                    {
                        PlayLocalTap(84, true, 0.4f);
                        PlayLocalTap(84, false, 0.4f);
                        NotificationManager.SendNotification("<color=grey>[</color><color=#FF00FF>FUN FACT</color><color=grey>]</color> " + facts[Random.Range(0, facts.Length - 1)] + "");
                    }
                }

                // Party kick code (to return back to the main lobby when you're done)
                if (PhotonNetwork.InRoom)
                {
                    if (partyKickReconnecting)
                    {
                        partyLastCode = null;
                        partyKickReconnecting = false;
                        NotificationManager.SendNotification("<color=grey>[</color><color=green>SUCCESS</color><color=grey>]</color> Successfully " + (waitForPlayerJoin ? "banned" : "kicked") + " " + amountPartying + " party member.");
                        FriendshipGroupDetection.Instance.LeaveParty();
                    }
                    else
                    {
                        if (partyLastCode != null && Time.time > partyTime && (!waitForPlayerJoin || PhotonNetwork.PlayerListOthers.Length > 0))
                        {
                            if (Buttons.GetIndex("Rejoin on Kick").enabled)
                            {
                                LogManager.Log("Attempting rejoin");
                                NetworkSystem.Instance.ReturnToSinglePlayer();
                                partyKickReconnecting = true;
                            } else
                            {
                                NotificationManager.SendNotification("<color=grey>[</color><color=green>SUCCESS</color><color=grey>]</color> Successfully " + (waitForPlayerJoin ? "banned" : "kicked") + " " + amountPartying + " party member.");
                                partyKickReconnecting = false;
                                partyLastCode = null;
                            }
                        }
                    }
                }
                else
                {
                    if (partyKickReconnecting)
                    {
                        if (partyLastCode != null && Time.time > partyTime && (!waitForPlayerJoin || PhotonNetwork.PlayerListOthers.Length > 0))
                        {
                            LogManager.Log("Attempting rejoin");
                            PhotonNetworkController.Instance.AttemptToJoinSpecificRoom(partyLastCode, JoinType.Solo);
                            partyTime = Time.time + Important.reconnectDelay;
                        }
                    }
                }

                // Recover from playing sound on soundboard code
                try
                {
                    if (!RecorderPatch.enabled)
                    {
                        if (Sound.AudioIsPlaying)
                        {
                            if (Time.time > Sound.RecoverTime)
                            {
                                Sound.StopAllSounds();
                            }
                        }
                    }
                }
                catch { }

                if (CurrentPrompt != null && CurrentPrompt.IsText && !inTextInput)
                    Settings.SpawnKeyboard();
                #endregion

                #region Menu Navigation Features
                if (menu != null)
                {
                    if (pageButtonType == 3 || pageButtonType == 4)
                    {
                        bool previousButton = pageButtonType == 3 ? leftGrab : leftTrigger > 0.5f;
                        bool nextButton = pageButtonType == 3 ? rightGrab : rightTrigger > 0.5f;

                        if (Time.time > pageButtonChangeDelay)
                        {
                            if (previousButton)
                            {
                                pageButtonChangeDelay = Time.time + 0.2f;
                                PlayButtonSound("PreviousPage", true, true);
                                Toggle("PreviousPage");
                            }

                            if (nextButton)
                            {
                                pageButtonChangeDelay = Time.time + 0.2f;
                                PlayButtonSound("NextPage", true);
                                Toggle("NextPage");
                            }
                        }

                        if (!previousButton && !nextButton)
                            pageButtonChangeDelay = -1f;
                    }
                }

                if (!leftJoystickClick) noticeStickHeld = false;
                if (joystickMenu && joystickOpen)
                {
                    Vector2 js = leftJoystick;
                    if (Time.time > joystickDelay)
                    {
                        int lastButton = NoticePending ? noticeStage + 1 : VisibleButtons;

                        if (!NoticePending && !ThemeBrowser.Requested && joystickMenuSearching)
                            lastButton++;

                        if (js.x > 0.5f)
                        {
                            if (dynamicSounds)
                                Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/next.ogg", "Audio/Menu/next.ogg"), buttonClickVolume / 10f);

                            Toggle("NextPage");
                            joystickDelay = Time.time + 0.2f;
                        }
                        if (js.x < -0.5f)
                        {
                            if (dynamicSounds)
                                Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/prev.ogg", "Audio/Menu/prev.ogg"), buttonClickVolume / 10f);

                            Toggle("PreviousPage");
                            joystickDelay = Time.time + 0.2f;
                        }

                        if (js.y > 0.5f)
                        {
                            if (dynamicSounds)
                                Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/open.ogg", "Audio/Menu/up.ogg"), buttonClickVolume / 10f);

                            joystickButtonSelected--;
                            if (joystickButtonSelected < 0)
                                joystickButtonSelected = Math.Max(0, lastButton - 1);

                            ReloadMenu();
                            joystickDelay = Time.time + 0.2f;
                        }
                        if (js.y < -0.5f)
                        {
                            if (dynamicSounds)
                                Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/close.ogg", "Audio/Menu/down.ogg"), buttonClickVolume / 10f);

                            joystickButtonSelected++;
                            joystickButtonSelected %= Math.Max(1, lastButton);

                            ReloadMenu();
                            joystickDelay = Time.time + 0.2f;
                        }

                        if (leftJoystickClick && !noticeStickHeld && (themed == null || lastButton > 0))
                        {
                            noticeStickHeld = NoticePending;
                            if (dynamicSounds)
                                Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/select.ogg", "Audio/Menu/select.ogg"), buttonClickVolume / 10f);

                            ButtonInfo button = Buttons.GetIndex(joystickSelectedButton);
                            if (button?.incremental == true)
                                ToggleIncremental(joystickSelectedButton, leftTrigger < 0.5f);
                            else if (button != null)
                                Toggle(joystickSelectedButton, true);
                            if (!ThemeBrowser.Requested) ReloadMenu();
                            joystickDelay = Time.time + 0.2f;
                        }
                    }
                }

                if (barkMenu)
                {
                    if (barkMenuOpen)
                    {
                        if (barkMenuGrabbed == null)
                        {
                            if (menuBackground != null)
                            {
                                bool leftGrabbing = Vector3.Distance(GorillaTagger.Instance.leftHandTransform.position, menuBackground.transform.position) < 0.4f && leftGrab;
                                bool rightGrabbing = Vector3.Distance(GorillaTagger.Instance.rightHandTransform.position, menuBackground.transform.position) < 0.4f && rightGrab;

                                if (leftGrabbing || rightGrabbing)
                                {
                                    barkMenuGrabbed = leftGrabbing;
                                    rightHand = rightGrabbing;
                                    
                                    if (reference != null)
                                    {
                                        Destroy(reference);
                                        reference = null;

                                        CreateReference();
                                    }
                                }
                            }
                        }
                        else
                        {
                            bool gripping = barkMenuGrabbed.Value ? leftGrab : rightGrab;

                            if (!gripping)
                            {
                                barkMenuGrabbed = null;
                                barkMenuOpen = false;
                            }
                        }
                    } else
                    {
                        static bool IsBangingPosition(Vector3 position)
                        {
                            Vector3 closestPoint = GorillaTagger.Instance.bodyCollider.ClosestPoint(position);
                            return closestPoint.Distance(position) <= 0.1f;
                        }

                        bool bangingChest = IsBangingPosition(ControllerUtilities.GetTrueLeftHand().position) || IsBangingPosition(ControllerUtilities.GetTrueRightHand().position);

                        if (bangingChest && !previousBarkBangState)
                        {
                            if (Time.time > barkBangDelay)
                                barkBangCount = 0;

                            barkBangDelay = Time.time + 0.5f;
                            barkBangCount++;

                            if (barkBangCount >= 3)
                                barkMenuOpen = true;
                        }

                        previousBarkBangState = bangingChest;
                    }
                }

                if (themed == null && pageScrolling)
                {
                    bool shouldReload = false;
                    if (pageNumber != 0)
                    {
                        pageNumber = 0;
                        shouldReload = true;
                    }

                    Vector2 js = rightHand ? leftJoystick : rightJoystick;
                    if (Time.time > scrollDelay)
                    {
                        if (js.y > 0.5f)
                        {
                            pageOffset = Mathf.Clamp(pageOffset - 1, 0, Mathf.Max(0, DisplayedItemCount - PageSize));

                            shouldReload = true;
                            scrollDelay = Time.time + 0.1f;
                        }

                        if (js.y < -0.5f)
                        {
                            pageOffset = Mathf.Clamp(pageOffset + 1, 0, Mathf.Max(0, DisplayedItemCount - PageSize));

                            shouldReload = true;
                            scrollDelay = Time.time + 0.1f;
                        }
                    }

                    if (shouldReload)
                        ReloadMenu();
                }

                try
                {
                    if (watchMenu)
                    {
                        if (watchShellRenderer == null)
                            watchShellRenderer = watchShell.GetComponent<Renderer>();
                        if (watchShellRenderer.sharedMaterial != CustomBoardManager.BoardMaterial)
                            watchShellRenderer.material = CustomBoardManager.BoardMaterial;

                        if (watchTextComponent == null)
                            watchTextComponent = watchText.GetComponent<Text>();
                        Text watchTextText = watchTextComponent;

                        if (watchIndicatorImage == null)
                            watchIndicatorImage = watchEnabledIndicator.GetComponent<Image>();

                        if (watchSortCache == null || watchMenuIndex != lastWatchMenuIndex || Buttons.CurrentCategoryIndex != lastWatchCategoryIndex || Time.time >= watchRefreshTime)
                        {
                            lastWatchMenuIndex = watchMenuIndex;
                            lastWatchCategoryIndex = Buttons.CurrentCategoryIndex;
                            watchRefreshTime = Time.time + 0.5f;

                            watchSortCache = Buttons.buttons[Buttons.CurrentCategoryIndex];

                            if (Buttons.CurrentCategoryName == "Favorite Mods")
                                watchSortCache = StringsToInfos(favorites.ToArray());

                            if (Buttons.CurrentCategoryName == "Enabled Mods")
                            {
                                List<ButtonInfo> enabledMods = new List<ButtonInfo>();
                                int categoryIndex = 0;
                                foreach (ButtonInfo[] buttonList in Buttons.buttons)
                                {
                                    if (categoryIndex < Buttons.categoryNames.Length)
                                    {
                                        string catName = Buttons.categoryNames[categoryIndex];
                                        enabledMods.AddRange(buttonList.Where(v => v.enabled && !v.hideFromArraylist && (!hideSettings || !catName.Contains("Settings")) && (!onlyModsArraylist || Buttons.IsModCategory(categoryIndex)) && (!hideMacros || !catName.Contains("Macro"))));
                                    }
                                    categoryIndex++;
                                }
                                enabledMods = enabledMods.OrderBy(v => v.overlapText ?? v.buttonText).ToList();
                                ButtonInfo exitBtn = Buttons.GetIndex("Exit Enabled Mods");
                                if (exitBtn != null)
                                    enabledMods.Insert(0, exitBtn);
                                watchSortCache = enabledMods.ToArray();
                            }

                            watchTextText.text = watchSortCache[watchMenuIndex].buttonText;
                            if (watchSortCache[watchMenuIndex].overlapText != null)
                                watchTextText.text = watchSortCache[watchMenuIndex].overlapText;

                            watchTextText.text += $"\n<color=grey>[{watchMenuIndex + 1}/{watchSortCache.Length}]\n{DateTime.Now:hh:mm tt}</color>";
                            watchTextText.text = FollowMenuSettings(watchTextText.text, false);

                            if (watchIndicatorMat == null)
                                watchIndicatorMat = new Material(Shader.Find("GorillaTag/UberShader"));

                            watchIndicatorMat.color = watchSortCache[watchMenuIndex].enabled ? buttonColors[1].GetCurrentColor() : buttonColors[0].GetCurrentColor();
                            if (watchIndicatorImage.material != watchIndicatorMat)
                                watchIndicatorImage.material = watchIndicatorMat;
                        }

                        watchTextText.color = textColors[0].GetCurrentColor();

                        ButtonInfo[] toSortOf = watchSortCache;

                        Vector2 js = rightHand ? rightJoystick : leftJoystick;
                        if (Time.time > wristMenuDelay)
                        {
                            if (js.x > 0.5f || (rightHand ? js.y < -0.5f : js.y > 0.5f))
                            {
                                watchMenuIndex++;
                                if (watchMenuIndex > toSortOf.Length - 1)
                                    watchMenuIndex = 0;

                                wristMenuDelay = Time.time + 0.2f;
                            }
                            if (js.x < -0.5f || (rightHand ? js.y > 0.5f : js.y < -0.5f))
                            {
                                watchMenuIndex--;
                                if (watchMenuIndex < 0)
                                    watchMenuIndex = toSortOf.Length - 1;

                                wristMenuDelay = Time.time + 0.2f;
                            }
                            if (rightHand ? rightJoystickClick : leftJoystickClick)
                            {
                                int archive = Buttons.CurrentCategoryIndex;
                                Toggle(toSortOf[watchMenuIndex].buttonText, true);
                                if (Buttons.CurrentCategoryIndex != archive)
                                    watchMenuIndex = 0;

                                wristMenuDelay = Time.time + 0.2f;
                            }
                        }
                    }
                }
                catch { }
                #endregion

                #region Preferences
                try
                {
                    if (!hasLoadedPreferences && Time.time > loadPreferencesTime + 5f)
                    {
                        loadPreferencesTime = Time.time;

                        try {
                            LogManager.Log("Loading preferences due to load errors");
                            Settings.LoadPreferences();
                        } catch
                        {
                            LogManager.Log("Could not load preferences");
                        }
                    }
                } catch { }

                try
                {
                    if (Time.time > autoSaveDelay)
                    {
                        autoSaveDelay = Time.time + 60f;
                        Settings.SavePreferences();
                        LogManager.Log("Automatically saved preferences");

                        if (backupPreferences)
                        {
                            if (preferenceBackupCount >= 5)
                            {
                                File.WriteAllText($"{PluginInfo.BaseDirectory}/Backups/{CurrentTimestamp().Replace(":", ".")}.txt", Settings.SavePreferencesToText());
                                preferenceBackupCount = 0;
                            }

                            preferenceBackupCount++;
                        }
                    }
                }
                catch { }
                #endregion

                #region Ghostview
                try
                {
                    if (!legacyGhostview && GhostRig == null)
                    {
                        GameObject ghostRigHolder = new GameObject("ghostRigHolder");
                        ghostRigHolder.SetActive(false);

                        GhostRig = Instantiate(VRRig.LocalRig, GTPlayer.Instance.transform.position, GTPlayer.Instance.transform.rotation, ghostRigHolder.transform);
                        GhostRig.enabled = false;
                        GhostRig.headBodyOffset = VRRig.LocalRig.headBodyOffset;
                        GhostRig.gameObject.name = "GhostRig";

                        GhostRig.gameObject.SetActive(false);
                        GhostRig.transform.SetParent(VRRig.LocalRig.transform.parent);

                        Destroy(ghostRigHolder);

                        GhostRig.transform.Find("VR Constraints/LeftArm/Left Arm IK/SlideAudio").gameObject.SetActive(false);
                        GhostRig.transform.Find("VR Constraints/RightArm/Right Arm IK/SlideAudio").gameObject.SetActive(false);
                        GhostRig.transform.Find("rig/body_pivot/SlideAudio").gameObject.SetActive(false);
                        GhostRig.GetComponent<OwnershipGaurd>().enabled = false;

                        if (GhostRig.playerText1 != null)
                            GhostRig.playerText1.gameObject.SetActive(false);
                        if (GhostRig.bodyRenderer != null)
                        {
                            GhostRig.bodyRenderer.enabled = false;
                            foreach (SkinnedMeshRenderer smr in GhostRig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                            {
                                if (smr != null && smr != GhostRig.mainSkin && smr.gameObject.name.IndexOf("gorilla", StringComparison.OrdinalIgnoreCase) >= 0)
                                    smr.enabled = false;
                            }
                        }

                        foreach (Collider col in GhostRig.GetComponentsInChildren<Collider>(true))
                            Destroy(col);
                        foreach (Rigidbody rb in GhostRig.GetComponentsInChildren<Rigidbody>(true))
                            Destroy(rb);
                        foreach (Transform t in GhostRig.GetComponentsInChildren<Transform>(true))
                            t.gameObject.layer = 2;

                        Visuals.FixRigMaterialESPColors(GhostRig);

                        GhostRig.transform.position = Vector3.one * float.MaxValue;
                    }

                    if (GhostMaterial == null)
                        GhostMaterial = new Material(Shader.Find("GUI/Text Shader"));

                    if (legacyGhostViewLeft == null)
                    {
                        legacyGhostViewLeft = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Destroy(legacyGhostViewLeft.GetComponent<SphereCollider>());

                        legacyGhostViewLeft.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);
                    }

                    if (legacyGhostViewRight == null)
                    {
                        legacyGhostViewRight = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Destroy(legacyGhostViewRight.GetComponent<SphereCollider>());

                        legacyGhostViewRight.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);
                    }

                    if ((!VRRig.LocalRig.enabled || ghostException) && !disableGhostview)
                    {
                        Color themeColor = Buttons.GetIndex("Swap Ghostview Colors").enabled ? buttonColors[1].GetCurrentColor() : backgroundColor.GetCurrentColor();
                        Color color = ghostViewUseRigColor && VRRig.LocalRig != null ? VRRig.LocalRig.playerColor : themeColor;
                        color.a = 1f;

                        if (legacyGhostview)
                        {
                            if (GhostRig != null && GhostRig.gameObject.activeSelf)
                            {
                                GhostRig.gameObject.SetActive(false);
                                GhostRig.transform.position = Vector3.one * float.MaxValue;
                            }

                            legacyGhostViewLeft.SetActive(true);
                            legacyGhostViewLeft.transform.position = ControllerUtilities.GetTrueLeftHand().position;
                            legacyGhostViewLeft.GetComponent<Renderer>().material.color = color;

                            legacyGhostViewRight.SetActive(true);
                            legacyGhostViewRight.transform.position = ControllerUtilities.GetTrueRightHand().position;
                            legacyGhostViewRight.GetComponent<Renderer>().material.color = color;
                        }
                        else
                        {
                            if (legacyGhostViewLeft != null && legacyGhostViewLeft.activeSelf)
                                legacyGhostViewLeft.SetActive(false);
                            if (legacyGhostViewRight != null && legacyGhostViewRight.activeSelf)
                                legacyGhostViewRight.SetActive(false);

                            bool wasInactive = !GhostRig.gameObject.activeSelf;
                            GhostRig.gameObject.SetActive(true);
                            GhostRig.enabled = false;

                            if (ghostViewStyle == 1)
                            {
                                if (ghostWireframe == null)
                                    ghostWireframe = GhostRig.mainSkin.gameObject.GetComponent<Visuals.SkinnedWireframeRenderer>() ?? GhostRig.mainSkin.gameObject.AddComponent<Visuals.SkinnedWireframeRenderer>();
                                ghostWireframe.enabled = true;
                                if (ghostWireframe.wireframeObj != null && !ghostWireframe.wireframeObj.activeSelf)
                                    ghostWireframe.wireframeObj.SetActive(true);
                                ghostWireframe.Color = color;
                                GhostRig.mainSkin.enabled = false;
                                if (GhostRig.bodyRenderer?.faceRenderer != null)
                                    GhostRig.bodyRenderer.faceRenderer.enabled = false;
                            }
                            else
                            {
                                if (ghostWireframe != null)
                                {
                                    ghostWireframe.enabled = false;
                                    if (ghostWireframe.wireframeObj != null && ghostWireframe.wireframeObj.activeSelf)
                                        ghostWireframe.wireframeObj.SetActive(false);
                                }
                                GhostRig.mainSkin.enabled = true;
                                if (GhostRig.bodyRenderer?.faceRenderer != null)
                                    GhostRig.bodyRenderer.faceRenderer.enabled = true;

                                Material chosenMat;
                                if (ghostViewStyle == 2)
                                {
                                    if (GhostTranslucentMaterial == null)
                                        GhostTranslucentMaterial = new Material(Shader.Find("Sprites/Default"));

                                    int matIdx = VRRig.LocalRig != null ? VRRig.LocalRig.setMatIndex : 0;
                                    Material srcMat = VRRig.LocalRig != null && VRRig.LocalRig.materialsToChangeTo != null && matIdx >= 0 && matIdx < VRRig.LocalRig.materialsToChangeTo.Length
                                        ? VRRig.LocalRig.materialsToChangeTo[matIdx]
                                        : null;
                                    Texture furTex = srcMat != null
                                        ? (srcMat.HasProperty("_BaseMap") ? srcMat.GetTexture("_BaseMap") : srcMat.mainTexture)
                                        : null;
                                    if (GhostTranslucentMaterial.mainTexture != furTex)
                                        GhostTranslucentMaterial.mainTexture = furTex;

                                    Color furCol = (matIdx == 0 && VRRig.LocalRig != null) ? VRRig.LocalRig.playerColor : Color.white;
                                    furCol.a = 0.72f;
                                    GhostTranslucentMaterial.color = furCol;
                                    chosenMat = GhostTranslucentMaterial;
                                }
                                else
                                {
                                    Color ghm = color;
                                    ghm.a = 0.5f;
                                    GhostMaterial.color = ghm;
                                    chosenMat = GhostMaterial;
                                }

                                Material[] slots = GhostRig.mainSkin.sharedMaterials;
                                if (slots != null && slots.Length > 1)
                                {
                                    bool needsUpdate = false;
                                    for (int i = 0; i < slots.Length; i++)
                                    {
                                        if (slots[i] != chosenMat)
                                        {
                                            slots[i] = chosenMat;
                                            needsUpdate = true;
                                        }
                                    }
                                    if (needsUpdate)
                                        GhostRig.mainSkin.sharedMaterials = slots;
                                }
                                else if (GhostRig.mainSkin.sharedMaterial != chosenMat)
                                    GhostRig.mainSkin.sharedMaterial = chosenMat;

                                if (GhostRig.bodyRenderer?.faceRenderer != null && GhostRig.bodyRenderer.faceRenderer.sharedMaterial != chosenMat)
                                    GhostRig.bodyRenderer.faceRenderer.sharedMaterial = chosenMat;
                            }

                            Transform headTr = GorillaTagger.Instance.headCollider.transform;
                            float headYaw = headTr.eulerAngles.y;
                            if (wasInactive)
                                ghostBodyYaw = headYaw;
                            else
                            {
                                float deltaYaw = Mathf.DeltaAngle(ghostBodyYaw, headYaw);
                                if (Mathf.Abs(deltaYaw) > 40f)
                                    ghostBodyYaw = Mathf.MoveTowardsAngle(ghostBodyYaw, headYaw - Mathf.Sign(deltaYaw) * 40f, 360f * Time.deltaTime);
                            }

                            float ghostScale = VRRig.LocalRig != null ? VRRig.LocalRig.scaleFactor : 1f;
                            Vector3 bodyUp = GorillaTagger.Instance.bodyCollider != null ? GorillaTagger.Instance.bodyCollider.transform.up : Vector3.up;
                            Quaternion bodyRot = Quaternion.FromToRotation(Vector3.up, bodyUp) * Quaternion.Euler(0f, ghostBodyYaw, 0f);
                            Vector3 headTrackOff = GhostRig.head != null ? GhostRig.head.trackingPositionOffset : Vector3.zero;
                            GhostRig.transform.position = headTr.position + headTr.rotation * headTrackOff * ghostScale + bodyRot * GhostRig.headBodyOffset * ghostScale;
                            GhostRig.transform.rotation = bodyRot;

                            if (GhostRig.head != null && GhostRig.head.rigTarget != null)
                                GhostRig.head.rigTarget.SetPositionAndRotation(headTr.position + headTr.rotation * headTrackOff * ghostScale, headTr.rotation * Quaternion.Euler(GhostRig.head.trackingRotationOffset));
                            else if (GhostRig.headConstraint != null)
                                GhostRig.headConstraint.rotation = headTr.rotation;

                            (Vector3 lPos, Quaternion lRot, _, _, _) = ControllerUtilities.GetTrueLeftHand();
                            (Vector3 rPos, Quaternion rRot, _, _, _) = ControllerUtilities.GetTrueRightHand();

                            Quaternion lTargetRot = GhostRig.leftHand != null ? lRot * Quaternion.Euler(GhostRig.leftHand.trackingRotationOffset) : lRot;
                            Vector3 lTargetPos = GhostRig.leftHand != null ? lPos + lTargetRot * GhostRig.leftHand.trackingPositionOffset * ghostScale : lPos;
                            Quaternion rTargetRot = GhostRig.rightHand != null ? rRot * Quaternion.Euler(GhostRig.rightHand.trackingRotationOffset) : rRot;
                            Vector3 rTargetPos = GhostRig.rightHand != null ? rPos + rTargetRot * GhostRig.rightHand.trackingPositionOffset * ghostScale : rPos;

                            if (GhostRig.leftHand != null && GhostRig.leftHand.rigTarget != null)
                            {
                                GhostRig.leftHand.rigTarget.position = lTargetPos;
                                GhostRig.leftHand.rigTarget.rotation = lTargetRot;
                            }
                            if (GhostRig.rightHand != null && GhostRig.rightHand.rigTarget != null)
                            {
                                GhostRig.rightHand.rigTarget.position = rTargetPos;
                                GhostRig.rightHand.rigTarget.rotation = rTargetRot;
                            }

                            if (GhostRig.leftHandTransform != null)
                            {
                                GhostRig.leftHandTransform.position = lTargetPos;
                                GhostRig.leftHandTransform.rotation = lTargetRot;
                            }
                            if (GhostRig.rightHandTransform != null)
                            {
                                GhostRig.rightHandTransform.position = rTargetPos;
                                GhostRig.rightHandTransform.rotation = rTargetRot;
                            }

                            GorillaIK ghostIK = GhostRig.GetComponent<GorillaIK>();
                            if (ghostIK != null)
                            {
                                ghostIK.OverrideTargetPos(true, lTargetPos);
                                ghostIK.OverrideTargetPos(false, rTargetPos);
                                ghostIK.leftElbowDirection = IKPatch.DefaultLeftElbowDir;
                                ghostIK.rightElbowDirection = IKPatch.DefaultRightElbowDir;
                                ghostIK.lerpLeftElbowDirection = IKPatch.DefaultLeftElbowDir;
                                ghostIK.lerpRightElbowDirection = IKPatch.DefaultRightElbowDir;
                            }

                            GhostRig.leftIndex?.MapMyFinger(GhostRig.lerpValueFingers);
                            GhostRig.leftMiddle?.MapMyFinger(GhostRig.lerpValueFingers);
                            GhostRig.leftThumb?.MapMyFinger(GhostRig.lerpValueFingers);
                            GhostRig.rightIndex?.MapMyFinger(GhostRig.lerpValueFingers);
                            GhostRig.rightMiddle?.MapMyFinger(GhostRig.lerpValueFingers);
                            GhostRig.rightThumb?.MapMyFinger(GhostRig.lerpValueFingers);
                        }
                    }
                    else
                    {
                        if (GhostRig != null)
                        {
                            if (ghostWireframe != null)
                            {
                                ghostWireframe.enabled = false;
                                if (ghostWireframe.wireframeObj != null && ghostWireframe.wireframeObj.activeSelf)
                                    ghostWireframe.wireframeObj.SetActive(false);
                            }
                            if (GhostRig.mainSkin != null)
                                GhostRig.mainSkin.enabled = true;
                            GhostRig.gameObject.SetActive(false);
                            GhostRig.transform.position = Vector3.one * float.MaxValue;
                        }

                        legacyGhostViewLeft.SetActive(false);
                        legacyGhostViewRight.SetActive(false);
                    }
                }
                catch { }
                #endregion

                #region Miscellaneous
                frameCount++;
                playTime += Time.unscaledDeltaTime;

                try { Sound.UpdateOldOst(); } catch { }
                try { Fun.UpdateTalkThroughSpeaker(); } catch { }

                #region Button Panic
                try
                {
                    bool allButtonsHeld = leftPrimary && rightPrimary && leftSecondary && rightSecondary &&
                                          leftGrab && rightGrab && leftTrigger > 0.5f && rightTrigger > 0.5f &&
                                          leftJoystickClick && rightJoystickClick;

                    if (allButtonsHeld)
                    {
                        if (buttonPanicStart < 0f)
                        {
                            buttonPanicStart = Time.time;
                            NotificationManager.SendNotification("<color=grey>[</color><color=red>PANIC</color><color=grey>]</color> Keep holding every button for 5 seconds to disable all mods.");
                        }
                        else if (Time.time >= buttonPanicStart + 5f)
                        {
                            buttonPanicStart = -1f;
                            Settings.Panic();
                            NotificationManager.SendNotification("<color=grey>[</color><color=red>PANIC</color><color=grey>]</color> Button Panic triggered. All mods disabled (settings kept).");
                        }
                    }
                    else
                        buttonPanicStart = -1f;
                }
                catch { }
                #endregion


                if (Settings.TutorialObject != null)
                    Settings.UpdateTutorial();

                ServerPos = ServerPos == Vector3.zero ? ServerSyncPos : Vector3.Lerp(ServerPos, VRRig.LocalRig.SanitizeVector3(ServerSyncPos), VRRig.LocalRig.lerpValueBody * 0.66f);
                ServerLeftHandPos = ServerLeftHandPos == Vector3.zero ? ServerSyncLeftHandPos : Vector3.Lerp(ServerLeftHandPos, VRRig.LocalRig.SanitizeVector3(ServerSyncLeftHandPos), VRRig.LocalRig.lerpValueBody);
                ServerRightHandPos = ServerRightHandPos == Vector3.zero ? ServerSyncRightHandPos : Vector3.Lerp(ServerRightHandPos, VRRig.LocalRig.SanitizeVector3(ServerSyncRightHandPos), VRRig.LocalRig.lerpValueBody);
                #endregion

                #region Mod Bindings
                try
                {
                    Inputs.Clear();
                    Inputs.Add("A", rightPrimary);
                    Inputs.Add("B", rightSecondary);
                    Inputs.Add("X", leftPrimary);
                    Inputs.Add("Y", leftSecondary);
                    Inputs.Add("LG", leftGrab);
                    Inputs.Add("RG", rightGrab);
                    Inputs.Add("LT", leftTrigger > 0.5f);
                    Inputs.Add("RT", rightTrigger > 0.5f);
                    Inputs.Add("LJ", leftJoystickClick);
                    Inputs.Add("RJ", rightJoystickClick);

                    if (!string.IsNullOrEmpty(pendingBindMod))
                    {
                        if (Time.unscaledTime > pendingBindTime)
                        {
                            NotificationManager.SendNotification($"<color=grey>[</color><color=purple>BINDS</color><color=grey>]</color> Keybind timed out for <color=white>{pendingBindMod}</color>.");
                            pendingBindMod = null;
                        }
                        else if (!inTextInput && !isSearching)
                        {
                            bool bPressed = (Keyboard.current != null && Keyboard.current.bKey.isPressed) || Input.GetKey(KeyCode.B);
                            bool triggerHeld = leftJoystickClick || rightJoystickClick || bPressed;
                            if (!triggerHeld)
                                pendingBindTriggerReleased = true;

                            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                            {
                                NotificationManager.SendNotification($"<color=grey>[</color><color=purple>BINDS</color><color=grey>]</color> Cancelled keybind for <color=white>{pendingBindMod}</color>.");
                                pendingBindMod = null;
                            }
                            else
                            {
                                string detectedKey = null;

                                if (Keyboard.current != null)
                                {
                                    foreach (var keyControl in Keyboard.current.allKeys)
                                    {
                                        if (keyControl.wasPressedThisFrame)
                                        {
                                            if (keyControl.keyCode == Key.Escape)
                                            {
                                                NotificationManager.SendNotification($"<color=grey>[</color><color=purple>BINDS</color><color=grey>]</color> Cancelled keybind for <color=white>{pendingBindMod}</color>.");
                                                pendingBindMod = null;
                                                detectedKey = null;
                                                break;
                                            }
                                            if (keyControl.keyCode == Key.B && !pendingBindTriggerReleased)
                                                continue;
                                            if (keyControl.keyCode == Key.Q && IsMenuOpenButton("Q"))
                                                continue;
                                            detectedKey = keyControl.keyCode.ToString();
                                            break;
                                        }
                                    }
                                }

                                if (string.IsNullOrEmpty(detectedKey) && (pendingBindTriggerReleased || (!leftJoystickClick && !rightJoystickClick)))
                                {
                                    if (rightPrimary && !IsMenuOpenButton("A")) detectedKey = "A";
                                    else if (rightSecondary && pendingBindTriggerReleased && !IsMenuOpenButton("B")) detectedKey = "B";
                                    else if (leftPrimary && !IsMenuOpenButton("X")) detectedKey = "X";
                                    else if (leftSecondary && !IsMenuOpenButton("Y")) detectedKey = "Y";
                                    else if (leftGrab && !IsMenuOpenButton("LG")) detectedKey = "LG";
                                    else if (rightGrab && !IsMenuOpenButton("RG")) detectedKey = "RG";
                                    else if (leftTrigger > 0.65f && !IsMenuOpenButton("LT")) detectedKey = "LT";
                                    else if (rightTrigger > 0.65f && !IsMenuOpenButton("RT")) detectedKey = "RT";
                                    else if (leftJoystickClick && pendingBindTriggerReleased && !IsMenuOpenButton("LJ")) detectedKey = "LJ";
                                    else if (rightJoystickClick && pendingBindTriggerReleased && !IsMenuOpenButton("RJ")) detectedKey = "RJ";
                                }

                                if (!string.IsNullOrEmpty(detectedKey) && !IsMenuOpenButton(detectedKey))
                                {
                                    BindModToInput(pendingBindMod, detectedKey);
                                    pendingBindMod = null;
                                }
                            }
                        }
                    }

                    if (!inTextInput && !isSearching)
                    {
                        foreach (KeyValuePair<string, List<string>> binding in ModBindings)
                        {
                            string bindInput = binding.Key;
                            List<string> boundMods = binding.Value;

                            if (boundMods.Count <= 0 || IsMenuOpenButton(bindInput)) continue;

                            bool bindValue = false;
                            if (XRSettings.isDeviceActive && Inputs.TryGetValue(bindInput, out bool vrVal) && vrVal)
                                bindValue = true;
                            else if (Keyboard.current != null && Enum.TryParse<Key>(bindInput, true, out Key keyVal) && Keyboard.current[keyVal].isPressed)
                                bindValue = true;
                            else if (Enum.TryParse<KeyCode>(bindInput, true, out KeyCode kcVal) && Input.GetKey(kcVal))
                                bindValue = true;
                            else if (Inputs.TryGetValue(bindInput, out bool fallbackVal) && fallbackVal)
                                bindValue = true;

                            BindStates.TryGetValue(bindInput, out bool lastBindState);

                            foreach (string modName in boundMods)
                            {
                                ButtonInfo buttonInfo = Buttons.GetIndex(modName);
                                if (buttonInfo == null) continue;
                                buttonInfo.customBind = bindInput;

                                if (ToggleBindings || !buttonInfo.isTogglable)
                                {
                                    if (bindValue && !lastBindState)
                                        Toggle(modName, true, true);
                                }

                                if (ToggleBindings) continue;
                                if ((bindValue && !buttonInfo.enabled) || (!bindValue && buttonInfo.enabled))
                                    Toggle(modName, true, true);
                            }

                            BindStates[bindInput] = bindValue;
                        }
                    }
                } catch { }
                #endregion

                #region Visual Clean Up
                try
                {
                    Visuals.ClearLinePool();
                    Visuals.ClearNameTagPool();
                    Visuals.ClearArrowPool();

                    if (GunPointer != null)
                    {
                        if (!GunPointer.activeSelf)
                            Destroy(GunPointer);
                        else
                            GunPointer.SetActive(false);
                    }

                    if (GunLine != null)
                    {
                        if (!GunLine.gameObject.activeSelf)
                        {
                            Destroy(GunLine.gameObject);
                            GunLine = null;
                        }
                        else
                            GunLine.gameObject.SetActive(false);
                    }

                    toRemoveAura.Clear();
                    foreach (KeyValuePair<(long, float), GameObject> key in Visuals.auraPool)
                    {
                        if (!key.Value.activeSelf)
                        {
                            toRemoveAura.Add(key.Key);
                            Destroy(key.Value);
                        }
                        else
                            key.Value.SetActive(false);
                    }

                    foreach ((long, float) item in toRemoveAura)
                        Visuals.auraPool.Remove(item);

                    toRemoveCube.Clear();
                    foreach (KeyValuePair<(Vector3, Quaternion, Vector3), GameObject> key in Visuals.cubePool)
                    {
                        if (!key.Value.activeSelf)
                        {
                            toRemoveCube.Add(key.Key);
                            Destroy(key.Value);
                        }
                        else
                            key.Value.SetActive(false);
                    }

                    foreach ((Vector3, Quaternion, Vector3) item in toRemoveCube)
                        Visuals.cubePool.Remove(item);

                    toRemoveLabel.Clear();
                    foreach (KeyValuePair<string, GameObject> label in Visuals.labelDictionary)
                    {
                        if (!label.Value.activeSelf)
                        {
                            toRemoveLabel.Add(label.Key);
                            Destroy(label.Value);
                        }
                        else
                            label.Value.SetActive(false);
                    }

                    foreach (string item in toRemoveLabel)
                        Visuals.labelDictionary.Remove(item);
                } catch { }
                #endregion

                #region Execute Mods
                // Menu
                for (int categoryIndex = 0; categoryIndex < Buttons.buttons.Length; categoryIndex++)
                {
                    ButtonInfo[] categoryList = Buttons.buttons[categoryIndex];

                    for (int buttonIndex = 0; buttonIndex < categoryList.Length; buttonIndex++)
                    {
                        ButtonInfo button = categoryList[buttonIndex];

                        if (!button.enabled || (button.method == null && button.postMethod == null) || TelemetryClient.IsModDisabled(button, out _))
                            continue;

                        try
                        {
                            bool _leftPrimary = leftPrimary;
                            bool _leftSecondary = leftSecondary;
                            bool _rightPrimary = rightPrimary;
                            bool _rightSecondary = rightSecondary;
                            bool _leftGrab = leftGrab;
                            bool _rightGrab = rightGrab;
                            float _leftTrigger = leftTrigger;
                            float _rightTrigger = rightTrigger;
                            bool _leftJoystickClick = leftJoystickClick;
                            bool _rightJoystickClick = rightJoystickClick;

                            if (OverwriteKeybinds && button.customBind != null)
                            {
                                leftPrimary = true;
                                leftSecondary = true;
                                rightPrimary = true;
                                rightSecondary = true;
                                leftGrab = true;
                                rightGrab = true;
                                leftTrigger = 1f;
                                rightTrigger = 1f;
                                leftJoystickClick = true;
                                rightJoystickClick = true;
                            }

                            try
                            {
                                if (button.rebindKey != null)
                                {
                                    float buttonAmount = 0f;
                                    switch (button.rebindKey)
                                    {
                                        case "A":
                                            buttonAmount = _rightPrimary ? 1f : 0f;
                                            break;
                                        case "B":
                                            buttonAmount = _rightSecondary ? 1f : 0f;
                                            break;
                                        case "X":
                                            buttonAmount = _leftPrimary ? 1f : 0f;
                                            break;
                                        case "Y":
                                            buttonAmount = _leftSecondary ? 1f : 0f;
                                            break;
                                        case "LG":
                                            buttonAmount = _leftGrab ? 1f : 0f;
                                            break;
                                        case "RG":
                                            buttonAmount = _rightGrab ? 1f : 0f;
                                            break;
                                        case "LT":
                                            buttonAmount = _leftTrigger;
                                            break;
                                        case "RT":
                                            buttonAmount = _rightTrigger;
                                            break;
                                        case "LJ":
                                            buttonAmount = _leftJoystickClick ? 1f : 0f;
                                            break;
                                        case "RJ":
                                            buttonAmount = _rightJoystickClick ? 1f : 0f;
                                            break;
                                    }
                                    leftPrimary = buttonAmount > 0.5f;
                                    leftSecondary = buttonAmount > 0.5f;
                                    rightPrimary = buttonAmount > 0.5f;
                                    rightSecondary = buttonAmount > 0.5f;
                                    leftGrab = buttonAmount > 0.5f;
                                    rightGrab = buttonAmount > 0.5f;
                                    leftTrigger = buttonAmount;
                                    rightTrigger = buttonAmount;
                                    leftJoystickClick = buttonAmount > 0.5f;
                                    rightJoystickClick = buttonAmount > 0.5f;
                                }
                                if (button.postMethod != null)
                                    postActions.Add(button.buttonText);
                                button.method?.Invoke();
                                if (button.rebindKey != null)
                                {
                                    leftPrimary = _leftPrimary;
                                    leftSecondary = _leftSecondary;
                                    rightPrimary = _rightPrimary;
                                    rightSecondary = _rightSecondary;
                                    leftGrab = _leftGrab;
                                    rightGrab = _rightGrab;
                                    leftTrigger = _leftTrigger;
                                    rightTrigger = _rightTrigger;
                                    leftJoystickClick = _leftJoystickClick;
                                    rightJoystickClick = _rightJoystickClick;
                                }
                            }
                            catch (Exception exc)
                            {
                                LogManager.LogError(
                                    $"Error with mod method {button.buttonText} at {exc.StackTrace}: {exc.Message}");
                            }

                            if (!OverwriteKeybinds || button.customBind == null) continue;
                            leftPrimary = _leftPrimary;
                            leftSecondary = _leftSecondary;
                            rightPrimary = _rightPrimary;
                            rightSecondary = _rightSecondary;
                            leftGrab = _leftGrab;
                            rightGrab = _rightGrab;
                            leftTrigger = _leftTrigger;
                            rightTrigger = _rightTrigger;
                            leftJoystickClick = _leftJoystickClick;
                            rightJoystickClick = _rightJoystickClick;
                        } catch { }
                    }
                }
                #endregion
            }
            catch (Exception exc)
            {
                LogManager.LogError($"Error with prefix at {exc.StackTrace}: {exc.Message}");
            }

            if (!GunSpawned || RebornGun.PointerOnly) RebornGun.Hide();
            FrameProfiler.End();
        }

        private static readonly List<string> postActions = new List<string>();
        public static void Postfix()
        {
            if (!HasLoaded || !Plugin.MenuReady) return;
            try
            {
                foreach (string buttonName in postActions)
                {
                    try
                    {
                        ButtonInfo button = Buttons.GetIndex(buttonName);
                        if (button == null || TelemetryClient.IsModDisabled(button, out _))
                            continue;
                        bool _leftPrimary = leftPrimary;
                        bool _leftSecondary = leftSecondary;
                        bool _rightPrimary = rightPrimary;
                        bool _rightSecondary = rightSecondary;
                        bool _leftGrab = leftGrab;
                        bool _rightGrab = rightGrab;
                        float _leftTrigger = leftTrigger;
                        float _rightTrigger = rightTrigger;
                        bool _leftJoystickClick = leftJoystickClick;
                        bool _rightJoystickClick = rightJoystickClick;

                        if (OverwriteKeybinds && button.customBind != null)
                        {
                            leftPrimary = true;
                            leftSecondary = true;
                            rightPrimary = true;
                            rightSecondary = true;
                            leftGrab = true;
                            rightGrab = true;
                            leftTrigger = 1f;
                            rightTrigger = 1f;
                            leftJoystickClick = true;
                            rightJoystickClick = true;
                        }

                        try
                        {
                            if (button.rebindKey != null)
                            {
                                float buttonAmount = 0f;
                                switch (button.rebindKey)
                                {
                                    case "A":
                                        buttonAmount = _rightPrimary ? 1f : 0f;
                                        break;
                                    case "B":
                                        buttonAmount = _rightSecondary ? 1f : 0f;
                                        break;
                                    case "X":
                                        buttonAmount = _leftPrimary ? 1f : 0f;
                                        break;
                                    case "Y":
                                        buttonAmount = _leftSecondary ? 1f : 0f;
                                        break;
                                    case "LG":
                                        buttonAmount = _leftGrab ? 1f : 0f;
                                        break;
                                    case "RG":
                                        buttonAmount = _rightGrab ? 1f : 0f;
                                        break;
                                    case "LT":
                                        buttonAmount = _leftTrigger;
                                        break;
                                    case "RT":
                                        buttonAmount = _rightTrigger;
                                        break;
                                    case "LJ":
                                        buttonAmount = _leftJoystickClick ? 1f : 0f;
                                        break;
                                    case "RJ":
                                        buttonAmount = _rightJoystickClick ? 1f : 0f;
                                        break;
                                }
                                leftPrimary = buttonAmount > 0.5f;
                                leftSecondary = buttonAmount > 0.5f;
                                rightPrimary = buttonAmount > 0.5f;
                                rightSecondary = buttonAmount > 0.5f;
                                leftGrab = buttonAmount > 0.5f;
                                rightGrab = buttonAmount > 0.5f;
                                leftTrigger = buttonAmount;
                                rightTrigger = buttonAmount;
                                leftJoystickClick = buttonAmount > 0.5f;
                                rightJoystickClick = buttonAmount > 0.5f;
                            }
                            button.postMethod.Invoke();
                            if (button.rebindKey != null)
                            {
                                leftPrimary = _leftPrimary;
                                leftSecondary = _leftSecondary;
                                rightPrimary = _rightPrimary;
                                rightSecondary = _rightSecondary;
                                leftGrab = _leftGrab;
                                rightGrab = _rightGrab;
                                leftTrigger = _leftTrigger;
                                rightTrigger = _rightTrigger;
                                leftJoystickClick = _leftJoystickClick;
                                rightJoystickClick = _rightJoystickClick;
                            }
                        }
                        catch (Exception exc)
                        {
                            LogManager.LogError(
                                $"Error with mod postMethod {button.buttonText} at {exc.StackTrace}: {exc.Message}");
                        }

                        if (!OverwriteKeybinds || button.customBind == null) continue;
                        leftPrimary = _leftPrimary;
                        leftSecondary = _leftSecondary;
                        rightPrimary = _rightPrimary;
                        rightSecondary = _rightSecondary;
                        leftGrab = _leftGrab;
                        rightGrab = _rightGrab;
                        leftTrigger = _leftTrigger;
                        rightTrigger = _rightTrigger;
                        leftJoystickClick = _leftJoystickClick;
                        rightJoystickClick = _rightJoystickClick;
                    }
                    catch { }
                }
            }
            catch (Exception exc)
            {
                LogManager.LogError($"Error with postfix at {exc.StackTrace}: {exc.Message}");
            }

            postActions.Clear();
        }

        public static List<KeyCode> lastPressedKeys = new List<KeyCode>();
        private static readonly List<KeyCode> keysPressedBufferA = new List<KeyCode>();
        private static readonly List<KeyCode> keysPressedBufferB = new List<KeyCode>();
        public static readonly Dictionary<KeyCode, (float, float)> keyPressedTimes = new Dictionary<KeyCode, (float, float)>();
        public static readonly KeyCode[] detectedKeyCodes = {
            KeyCode.A, KeyCode.B, KeyCode.C, KeyCode.D, KeyCode.E,
            KeyCode.F, KeyCode.G, KeyCode.H, KeyCode.I, KeyCode.J,
            KeyCode.K, KeyCode.L, KeyCode.M, KeyCode.N, KeyCode.O,
            KeyCode.P, KeyCode.Q, KeyCode.R, KeyCode.S, KeyCode.T,
            KeyCode.U, KeyCode.V, KeyCode.W, KeyCode.X, KeyCode.Y,
            KeyCode.Z,

            KeyCode.Alpha0, KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3,
            KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7,
            KeyCode.Alpha8, KeyCode.Alpha9,

            KeyCode.Comma, KeyCode.Period, KeyCode.Slash, KeyCode.Backslash,
            KeyCode.Minus, KeyCode.Equals,KeyCode.Semicolon, KeyCode.Quote,
            KeyCode.LeftBracket, KeyCode.RightBracket,

            KeyCode.Space, KeyCode.Backspace, KeyCode.Return, KeyCode.Escape
        };

        private static void KeyboardRebuildRequested()
        {
            float now = Time.unscaledTime;
            if (lastKeyboardRebuildAt < 0f || now - lastKeyboardRebuildAt >= KeyboardRebuildInterval)
            {
                lastKeyboardRebuildAt = now;
                nextKeyboardRebuildAt = -1f;
                ReloadMenu();
                return;
            }

            nextKeyboardRebuildAt = lastKeyboardRebuildAt + KeyboardRebuildInterval;
        }

        private static void UpdateKeyboard()
        {
            if (VRKeyboard != null)
                KeyboardSettings.UpdatePosition(VRKeyboard);

            if (nextKeyboardRebuildAt >= 0f && Time.unscaledTime >= nextKeyboardRebuildAt)
            {
                nextKeyboardRebuildAt = -1f;
                lastKeyboardRebuildAt = Time.unscaledTime;
                ReloadMenu();
            }

            if (!inTextInput || !isKeyboardPc) return;
            List<KeyCode> keysPressed = ReferenceEquals(lastPressedKeys, keysPressedBufferA) ? keysPressedBufferB : keysPressedBufferA;
            keysPressed.Clear();
            foreach (KeyCode keyCode in detectedKeyCodes)
            {
                if (Input.GetKey(keyCode))
                {
                    if (keyPressedTimes.TryGetValue(keyCode, out (float, float) delay))
                    {
                        float newDelay = Mathf.Max(delay.Item2 * 0.75f, 0.05f);

                        if (Time.time > delay.Item1)
                            keyPressedTimes[keyCode] = (Time.time + newDelay, newDelay);
                        else
                            continue;
                    }
                    else
                        keyPressedTimes[keyCode] = (Time.time + 0.5f, 0.5f);

                    keysPressed.Add(keyCode);

                    if (lastPressedKeys.Contains(keyCode)) continue;
                    if (Input.GetKey(KeyCode.LeftControl))
                    {
                        switch (keyCode)
                        {
                            case KeyCode.A:
                                keyboardInput = "";
                                break;
                            case KeyCode.C:
                                GUIUtility.systemCopyBuffer = keyboardInput;
                                break;
                            case KeyCode.V:
                                keyboardInput += GUIUtility.systemCopyBuffer;
                                break;
                            case KeyCode.Backspace:
                                keyboardInput = keyboardInput[..^1];
                                break;
                        }
                    }
                    else
                    {
                        switch (keyCode)
                        {
                            case KeyCode.Backspace:
                                if (keyboardInput.Length > 0)
                                    keyboardInput = keyboardInput[..^1];
                                break;
                            case KeyCode.Escape:
                                Toggle(isSearching ? "Search" : "Decline Prompt");

                                break;
                            case KeyCode.Return:
                                if (isSearching)
                                {
                                    List<ButtonInfo> searchedMods = new List<ButtonInfo>();
                                    if (nonGlobalSearch && Buttons.CurrentCategoryName != "Main")
                                    {
                                        foreach (ButtonInfo v in Buttons.buttons[Buttons.CurrentCategoryIndex])
                                        {
                                            try
                                            {
                                                List<string> texts = v.aliases == null ? new List<string>() : v.aliases.ToList();
                                                texts.Add(v.overlapText ?? v.buttonText);

                                                if (texts.Any(buttonText => buttonText.ClearTags().Replace(" ", "").ToLower().Contains(keyboardInput.Replace(" ", "").ToLower())))
                                                    searchedMods.Add(v);
                                            }
                                            catch { }
                                        }
                                    }
                                    else
                                    {
                                        int categoryIndex = 0;
                                        foreach (ButtonInfo[] buttonInfos in Buttons.buttons)
                                        {
                                            foreach (ButtonInfo v in buttonInfos)
                                            {
                                                try
                                                {
                                                    if ((v.detected && !allowDetected)
                                                        || (categoryIndex < Buttons.categoryNames.Length && Buttons.categoryNames[categoryIndex] == "Admin Cosmetics" && !Admin.IsAdmin())
                                                        || (v.buttonText.Contains("Admin Cosmetics") && !Admin.IsAdmin()))
                                                        continue;

                                                    List<string> texts = v.aliases == null ? new List<string>() : v.aliases.ToList();
                                                    texts.Add(v.overlapText ?? v.buttonText);

                                                    if (texts.Any(buttonText => buttonText.ClearTags().Replace(" ", "").ToLower().Contains(keyboardInput.Replace(" ", "").ToLower())))
                                                        searchedMods.Add(v);
                                                }
                                                catch { }
                                            }
                                            categoryIndex++;
                                        }
                                    }

                                    ButtonInfo[] buttons = StringsToInfos(Alphabetize(InfosToStrings(searchedMods.ToArray())));

                                    if (buttons.Length > 0)
                                    {
                                        ButtonInfo button = buttons[0];

                                        if (button.incremental)
                                            ToggleIncremental(button.buttonText, Input.GetKey(KeyCode.LeftShift));
                                        else
                                            Toggle(buttons[0].buttonText, true);
                                    }
                                }
                                else if (CurrentPrompt != null && CurrentPrompt.IsText)
                                    Toggle("Accept Prompt");

                                break;
                            default:
                                keyboardInput +=
                                    Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ?
                                        keyCode.ShiftedKey().ToUpper() : keyCode.Key().ToLower();
                                break;
                        }
                    }

                    if (pcKeyboardSounds)
                        PlayLocalTap(66, false, buttonClickVolume / 10f);
                    pageNumber = 0;

                    if (!clickGUI)
                        KeyboardRebuildRequested();
                    else
                        Settings.UpdateSearch();
                }
                else
                    keyPressedTimes.Remove(keyCode);
            }

            lastPressedKeys = keysPressed;
        }

        public static void PressKeyboardKey(string key)
        {
            switch (key)
            {
                case "Space":
                    keyboardInput += " ";
                    break;
                case "Backspace":
                    if (keyboardInput.Length > 0)
                        keyboardInput = keyboardInput[..^1];
                    break;
                case "Shift":
                    shift = !shift;
                    break;
                case "CapsLock":
                    lockShift = !lockShift;
                    break;

                case "Clear":
                    keyboardInput = "";
                    break;
                case "Copy":
                    GUIUtility.systemCopyBuffer = keyboardInput;
                    break;
                case "Paste":
                    keyboardInput += GUIUtility.systemCopyBuffer;
                    break;

                default:
                    Dictionary<string, string> shiftMap = new Dictionary<string, string>
                    {
                        { "1", "!" }, { "2", "@" }, { "3", "#" }, { "4", "$" }, { "5", "%" },
                        { "6", "^" }, { "7", "&" }, { "8", "*" }, { "9", "(" }, { "0", ")" },
                        { "-", "_" }, { "=", "+" }, { "[", "{" }, { "]", "}" }, { "\\", "|" },
                        { ";", ":" }, { "'", "\"" }, { ",", "<" }, { ".", ">" }, { "/", "?" },
                        { "`", "~" }
                    };

                    bool isShifted = lockShift ^ shift;
                    string keyStr = key.ToLower();

                    if (isShifted)
                    {
                        if (shiftMap.TryGetValue(keyStr, out var value))
                            keyboardInput += value;
                        else
                            keyboardInput += keyStr.ToUpper();
                    }
                    else
                        keyboardInput += keyStr.ToLower();

                    shift = false;
                    break;

            }

            KeyboardKey.keyLookupDictionary["CapsLock"].gameObject.GetOrAddComponent<ColorChanger>().colors = buttonColors[lockShift ? 1 : 0];
            KeyboardKey.keyLookupDictionary["Shift"].gameObject.GetOrAddComponent<ColorChanger>().colors = buttonColors[shift ? 1 : 0];

            pageNumber = 0;

            if (!clickGUI)
                KeyboardRebuildRequested();
        }

        private static RebornLayout layout;
        private static ThemedMenu themed;

        private sealed class LiveRow
        {
            internal ButtonInfo Method;
            internal ThemedMenu.Row Skin;
            internal TextMeshPro Label;
            internal GameObject Face;
            internal ButtonCollider Input;
            internal string Text;
            internal bool Enabled;
            internal int Revision;

            internal void Refresh(bool force = false)
            {
                if (!Label) return;
                string current = Method.overlapText ?? Method.buttonText;
                if (force || Text != current)
                {
                    Text = current;
                    SetButtonLabel(this);
                }
                if (!force && Enabled == Method.enabled) return;
                if (Skin != null)
                {
                    Enabled = Method.enabled;
                    Skin.Refresh(Method);
                    return;
                }
                Enabled = Method.enabled;
                var ink = Label.GetComponent<UIColorChanger>() ?? Label.gameObject.AddComponent<UIColorChanger>();
                ink.colors = textColors[Enabled ? 2 : 1];
                if (!Face) return;
                var tint = Face.GetComponent<ColorChanger>() ?? Face.AddComponent<ColorChanger>();
                tint.colors = buttonColors[Enabled ? 1 : 0];
                if (shouldRound) tint.overrideTransparency = false;
            }
        }

        private static readonly List<LiveRow> liveRows = new List<LiveRow>(16);
        private static float nextLiveRefresh;
        private static int liveCategory, livePage, liveOffset;
        private static ButtonInfo[] liveSource;
        private static bool liveSearch;
        private static int liveListHash;

        private static int ListHash()
        {
            int hash = 17;
            if (Buttons.CurrentCategoryName == "Enabled Mods")
            {
                foreach (var group in Buttons.buttons)
                    foreach (var item in group)
                        if (item != null && item.enabled) hash = unchecked(hash * 31 + item.buttonText.GetHashCode());
            }
            else if (Buttons.CurrentCategoryName == "Favorite Mods")
                foreach (var key in favorites) hash = unchecked(hash * 31 + key.GetHashCode());
            return hash;
        }

        private static bool SamePage => menu && !clickGUI && CurrentPrompt == null &&
            liveCategory == Buttons.CurrentCategoryIndex && livePage == pageNumber && liveOffset == pageOffset &&
            liveSearch == isSearching && ReferenceEquals(liveSource, Buttons.buttons[liveCategory]);

        private static void RefreshLivePage()
        {
            if (!menu || clickGUI || CurrentPrompt != null || Time.unscaledTime < nextLiveRefresh) return;
            nextLiveRefresh = Time.unscaledTime + .15f;
            if (!isSearching && Buttons.CurrentCategoryName == "Players") Settings.RefreshRoster();
            if (!isSearching && RebornLayout.IsInspection(Buttons.CurrentCategoryIndex)) Settings.RefreshInspection();
            if (!SamePage || liveListHash != ListHash())
            {
                ReloadMenu();
                return;
            }
            foreach (var row in liveRows) row.Refresh();
        }

        private static bool RefreshToggle(ButtonInfo target)
        {
            if (!SamePage || !Buttons.IsModCategory(liveCategory) || joystickMenu || isSearching ||
                shouldRound || shouldOutline || checkMode || annoyingMode || dynamicGradients ||
                Buttons.CurrentCategoryName == "Enabled Mods" || Buttons.CurrentCategoryName == "Favorite Mods") return false;
            bool found = false;
            foreach (var row in liveRows)
                if (row.Method == target && row.Face && row.Enabled != target.enabled) found = true;
            if (!found) return false;
            foreach (var row in liveRows) row.Refresh();
            return true;
        }

        private static bool RebindPage()
        {
            if (!menu || clickGUI || CurrentPrompt != null || liveCategory != Buttons.CurrentCategoryIndex ||
                livePage == pageNumber || pageOffset != 0 || liveOffset != 0 || liveSearch || isSearching ||
                !ReferenceEquals(liveSource, Buttons.buttons[liveCategory]) || joystickMenu || pageScrolling ||
                !Buttons.IsModCategory(liveCategory) || checkMode || shouldRound || shouldOutline || dynamicGradients ||
                annoyingMode || longmenu || animatedTitle || gradientTitle || Buttons.GetIndex("Alphabetize Menu").enabled ||
                Buttons.CurrentCategoryName == "Room Mods" || Buttons.CurrentCategoryName == "Music Player" ||
                Buttons.CurrentCategoryName == "Enabled Mods" || Buttons.CurrentCategoryName == "Favorite Mods") return false;

            int count = themed != null ? ThemedMenu.Capacity : layout?.Limit ?? PageSize;
            int first = pageNumber * count;
            if (count <= 0 || liveRows.Count != count || first < 0 || first + count > liveSource.Length ||
                livePage < 0 || (livePage + 1) * count > liveSource.Length ||
                (layout != null && (layout.Count != liveSource.Length || layout.Intro != 0))) return false;
            for (int i = 0; i < count; i++)
            {
                var row = liveRows[i];
                var next = liveSource[first + i];
                if (!row.Label || !row.Face || !row.Input || row.Method.incremental || next.incremental || next.label ||
                    row.Method != liveSource[livePage * count + i]) return false;
            }
            for (int i = 0; i < count; i++)
            {
                var row = liveRows[i];
                row.Method = liveSource[first + i];
                row.Input.relatedText = row.Method.buttonText;
                row.Refresh(true);
            }
            if (title && !hidetitle && !noPageNumber)
                title.text = title.text.Replace($"<color=white>{livePage + 1}</color>", $"<color=white>{pageNumber + 1}</color>");
            themed?.UpdatePage();
            livePage = pageNumber;
            lastClickedName = "";
            return true;
        }


        private static void SetButtonLabel(LiveRow row)
        {
            var method = row.Method;
            var buttonText = row.Label;
            var preferredFont = row.Skin?.Font ?? activeFont;
            int revision = ++row.Revision;
            string targetButtonText = method.overlapText ?? method.buttonText;
            if (row.Skin != null && !isSearching && method.buttonText.StartsWith("Exit ", StringComparison.Ordinal))
                targetButtonText = "Back";

            if (TelemetryClient.IsModDisabled(method, out _))
                targetButtonText = $"<color=red>{targetButtonText} [DISABLED]</color>";
            else if (method.detected)
                targetButtonText = $"<color=red>{targetButtonText}</color>";

            if (adaptiveButtons)
            {
                switch (ControllerUtilities.GetLeftControllerType())
                {
                    case ControllerUtilities.ControllerType.ValveIndex:
                        {
                            Dictionary<string, string> replacements = new Dictionary<string, string>
                            {
                                { "x", "la" },
                                { "y", "lb" }
                            };

                            foreach (var replacement in replacements)
                                targetButtonText = targetButtonText.Replace($"<color=green>{replacement.Key.ToUpper()}</color>", $"<color=green>{replacement.Value.ToUpper()}</color>");

                            break;
                        }
                    case ControllerUtilities.ControllerType.VIVE:
                        {
                            Dictionary<string, string> replacements = new Dictionary<string, string>
                            {
                                { "x", "ltp" }
                            };

                            foreach (var replacement in replacements)
                                targetButtonText = targetButtonText.Replace($"<color=green>{replacement.Key.ToUpper()}</color>", $"<color=green>{replacement.Value.ToUpper()}</color>");

                            break;
                        }
                }

                switch (ControllerUtilities.GetRightControllerType())
                {
                    case ControllerUtilities.ControllerType.ValveIndex:
                        {
                            Dictionary<string, string> replacements = new Dictionary<string, string>
                            {
                                { "a", "ra" },
                                { "b", "rb" }
                            };

                            foreach (var replacement in replacements)
                                targetButtonText = targetButtonText.Replace($"<color=green>{replacement.Key.ToUpper()}</color>", $"<color=green>{replacement.Value.ToUpper()}</color>");

                            break;
                        }
                    case ControllerUtilities.ControllerType.VIVE:
                        {
                            Dictionary<string, string> replacements = new Dictionary<string, string>
                            {
                                { "a", "rtp" }
                            };

                            foreach (var replacement in replacements)
                                targetButtonText = targetButtonText.Replace($"<color=green>{replacement.Key.ToUpper()}</color>", $"<color=green>{replacement.Value.ToUpper()}</color>");

                            break;
                        }
                }
            }
            
            if (method.rebindKey != null)
            {
                if (targetButtonText.Contains("</color><color=grey>]</color>"))
                    targetButtonText = targetButtonText.Split("<color=grey>[</color><color=green>")[0] + "<color=grey>[</color><color=green>" + method.rebindKey + "</color><color=grey>]</color>";
            }
            
            if (method.customBind != null)
            {
                if (targetButtonText.Contains("</color><color=grey>]</color>"))
                    targetButtonText = targetButtonText.Replace("</color><color=grey>]</color>", $"/{method.customBind}</color><color=grey>]</color>");
                else
                    targetButtonText += $" <color=grey>[</color><color=green>{method.customBind}</color><color=grey>]</color>";
            }

            if (inputTextColor != "green")
                targetButtonText = targetButtonText.Replace(" <color=grey>[</color><color=green>", $" <color=grey>[</color><color={inputTextColor}>");

            targetButtonText = FixTMProTags(targetButtonText);
            if (translate && method.buttonText != MenuTheme.Key && !method.buttonText.StartsWith("PlayerButton", StringComparison.Ordinal) &&
                !method.buttonText.StartsWith("Debug", StringComparison.Ordinal) && !RebornLayout.IsInspection(Buttons.CurrentCategoryIndex))
                targetButtonText = TranslationManager.MenuLabel(targetButtonText, Settings.langInd, translated =>
                {
                    if (!buttonText || revision != row.Revision) return;
                    var updated = FollowMenuSettings(translated, false);
                    if (favorites.Contains(method.buttonText)) updated = $"    {updated}    <sprite name=\"Favorite\">";
                    buttonText.font = TranslationManager.LabelFont(preferredFont, updated);
                    buttonText.SafeSetText(updated);
                });
            targetButtonText = FollowMenuSettings(targetButtonText, false);

            buttonText.spriteAsset = ButtonSpriteSheet;

            if (favorites.Contains(method.buttonText))
                targetButtonText = $"    {targetButtonText}    <sprite name=\"Favorite\">";

            buttonText.font = translate ? TranslationManager.LabelFont(preferredFont, targetButtonText) : preferredFont;
            if (row.Skin != null && MenuTheme.Selected == ThemeId.Sakura && method.buttonText != MenuTheme.Key &&
                !method.buttonText.StartsWith("PlayerButton", StringComparison.Ordinal) && !targetButtonText.Contains("<"))
                targetButtonText = targetButtonText.ToUpperInvariant();
            buttonText.SafeSetText(targetButtonText);
        }

        private static void AddButton(float offset, int buttonIndex, ButtonInfo method, RebornLayout.Slot fixedSlot = null)
        {
            var liveRow = new LiveRow { Method = method, Text = method.overlapText ?? method.buttonText, Enabled = method.enabled };
            if (themed != null && buttonIndex >= 0)
            {
                var skin = themed.Bind(buttonIndex, method);
                liveRow.Skin = skin;
                liveRow.Label = skin.Label;
                liveRow.Input = skin.Input;
                liveRow.Face = skin.Face.gameObject;
                liveRows.Add(liveRow);
                liveRow.Refresh(true);
                return;
            }
            var slot = fixedSlot;
            bool grid = buttonIndex >= 0 && layout?.Grid == true;
            if (grid)
            {
                slot = layout.Row(buttonIndex);
                if (method.label)
                {
                    slot.Face.SetActive(false);
                    slot.Root.GetComponent<BoxCollider>().enabled = false;
                }
                else if (method.incremental && incrementalButtons)
                {
                    RebornLayout.AddStepper(slot, method, false, buttonIndex);
                    RebornLayout.AddStepper(slot, method, true, buttonIndex);
                    slot.Root.GetComponent<BoxCollider>().enabled = false;
                    slot.Face.transform.localScale = new Vector3(.071f, .0306f, .009f);
                    slot.Label.rectTransform.sizeDelta = new Vector2(.068f, .026f);
                }
            }
            else if (buttonIndex >= 0 && !method.label && !(method.incremental && incrementalButtons))
                slot = layout?.Row(buttonIndex);

            if (!method.label)
            {
                GameObject buttonObject = slot?.Face ?? GameObject.CreatePrimitive(PrimitiveType.Cube);
                if (slot == null)
                {
                    buttonObject.layer = 2;

                    buttonObject.GetComponent<BoxCollider>().isTrigger = true;
                    buttonObject.transform.parent = menu.transform;
                    buttonObject.transform.rotation = Quaternion.identity;

                    buttonObject.transform.localScale = thinMenu ? new Vector3(0.09f, 0.9f, ButtonDistance * 0.8f) : new Vector3(0.09f, 1.3f, ButtonDistance * 0.8f);

                    if (longmenu && buttonIndex >= PageSize)
                    {
                        menuBackground.transform.localScale += new Vector3(0f, 0f, 0.1f);
                        menuBackground.transform.localPosition += new Vector3(0f, 0f, -0.05f);
                    }

                    buttonObject.transform.localPosition = new Vector3(0.56f, 0f, 0.28f - offset);
                    if (checkMode && buttonIndex > -1)
                    {
                        // The Checkbox Theorem ; TO BE THE SQUARE, YOU MUST circumvent the inconvenient menu localScale parameter
                        // Variable calculations: (menu scale y)0.3825 / (menu scale z)0.3 = 1.275 = Y
                        // 0.08 x Y = 0.102

                        buttonObject.transform.localScale = new Vector3(0.09f, 0.102f, 0.08f);
                        buttonObject.transform.localPosition = thinMenu ? new Vector3(0.56f, 0.399f, 0.28f - offset) : new Vector3(0.56f, 0.599f, 0.28f - offset);
                    }
                }

                ButtonCollider Button = (slot?.Root ?? buttonObject).AddComponent<ButtonCollider>();
                Button.relatedText = method.buttonText;
                liveRow.Face = buttonObject;
                liveRow.Input = Button;

                if (incrementalButtons && !grid)
                {
                    if (method.incremental)
                    {
                        if (checkMode && buttonIndex > -1)
                        {
                            Button.incremental = true;
                            Button.positive = false;

                            RenderIncrementalText(false, offset);
                            RenderIncrementalButton(true, offset, buttonIndex, method);
                        } else
                        {
                            buttonObject.transform.localScale -= new Vector3(0f, 0.254f, 0f);
                            if (method.buttonText != MenuTheme.Key) Destroy(Button);

                            RenderIncrementalButton(false, offset, buttonIndex, method);
                            RenderIncrementalButton(true, offset, buttonIndex, method);
                        }
                    }
                }

                bool shouldSwap = swapButtonColors && buttonIndex < 0;

                if (lastClickedName != method.buttonText)
                {
                    ColorChanger colorChanger = buttonObject.AddComponent<ColorChanger>();
                    colorChanger.colors = buttonColors[shouldSwap ^ method.enabled ? 1 : 0];

                    if (joystickMenu && buttonIndex == joystickButtonSelected)
                    {
                        joystickSelectedButton = method.buttonText;

                        if (!colorChanger.colors.transparent)
                        {
                            ExtGradient gradient = colorChanger.colors.Clone();
                            gradient.SetColor(0, Color.red);

                            colorChanger.colors = gradient;
                        }
                    }
                }
                else
                    CoroutineManager.instance.StartCoroutine(ButtonClick(buttonIndex, buttonObject.GetComponent<Renderer>()));

                FollowMenuSettings(buttonObject, shouldSwap ? method.enabled : !method.enabled);
            }

            TextMeshPro buttonText = slot?.Label ?? new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<TextMeshPro>();

            liveRow.Label = buttonText;
            if (buttonIndex >= 0) liveRows.Add(liveRow);
            SetButtonLabel(liveRow);

            buttonText.richText = true;
            buttonText.fontSize = 1;

            if (joystickMenu && buttonIndex == joystickButtonSelected && themeType == 30)
                buttonText.color = Color.red;
            else
                buttonText.AddComponent<UIColorChanger>().colors = textColors[method.enabled ? 2 : 1];

            buttonText.alignment = checkMode ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            buttonText.fontStyle = activeFontStyle;
            buttonText.enableAutoSizing = true;
            buttonText.fontSizeMin = 0;

            if (slot == null)
            {
                RectTransform textTransform = buttonText.GetComponent<RectTransform>();
                textTransform.localPosition = Vector3.zero;
                textTransform.sizeDelta = new Vector2(method.incremental && incrementalButtons ? .18f : .2f, .03f * (ButtonDistance / 0.1f));
                if (NoAutoSizeText)
                    textTransform.sizeDelta = new Vector2(9f, 0.015f);

                textTransform.localPosition = new Vector3(.064f, 0, .111f - offset / 2.6f);
                textTransform.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));
            }

            FollowMenuSettings(buttonText);
        }

        private static void AddStandardNavigation()
        {
            float hkbStartTime = -0.3f;
            if (!disableDisconnectButton)
            {
                AddButton(-0.3f, -1, Buttons.GetIndex("Disconnect"), layout?.Disconnect.Show());
                hkbStartTime -= ButtonDistance;
            }

            if (quickActions.Count > 0)
            {
                foreach (string action in quickActions.ToList())
                {
                    ButtonInfo button = Buttons.GetIndex(action);
                    if (button == null)
                    {
                        quickActions.Remove(action);
                        continue;
                    }

                    AddButton(hkbStartTime, -1, button);
                    hkbStartTime -= ButtonDistance;
                }
            }

            // Search button
            if (!disableSearchButton)
            {
                if (layout == null) AddSearchButton();
                if (!disableReturnButton && Buttons.CurrentCategoryName != "Main")
                    AddReturnButton(true);
            }
            else
            {
                if (!disableReturnButton && Buttons.CurrentCategoryName != "Main")
                    AddReturnButton(false);
            }

            if (enableDebugButton)
                AddDebugButton();
            else
            {
                if (TelemetryClient.OutdatedVersion && !Plugin.LoadedByLoader)
                    AddUpdateButton();
            }
        }

        private static void AddSearchButton()
        {
            var slot = layout?.Search.Show();
            layout?.SearchField();
            GameObject buttonObject = slot?.Face ?? GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (slot == null)
            {
                buttonObject.layer = 2;

                buttonObject.GetComponent<BoxCollider>().isTrigger = true;
                buttonObject.transform.parent = menu.transform;
                buttonObject.transform.rotation = Quaternion.identity;

                buttonObject.transform.localScale = new Vector3(0.09f, 0.102f, 0.08f);
                buttonObject.transform.localPosition = thinMenu ? new Vector3(0.56f, -0.450f, -0.58f) : new Vector3(0.56f, -0.7f, -0.58f);
            }

            (slot?.Root ?? buttonObject).AddComponent<ButtonCollider>().relatedText = "Search";

            ColorChanger colorChanger = buttonObject.AddComponent<ColorChanger>();
            colorChanger.colors = buttonColors[isSearching ^ !swapButtonColors ? 0 : 1];

            if (joystickMenuSearching && joystickButtonSelected == VisibleButtons)
            {
                joystickSelectedButton = "Search";

                ExtGradient gradient = colorChanger.colors.Clone();
                gradient.SetColor(0, Color.red);

                colorChanger.colors = gradient;
            }

            FollowMenuSettings(buttonObject, isSearching ^ !swapButtonColors);

            if (slot != null) return;

            Image searchImage = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<Image>();
            if (searchIcon == null)
                searchIcon = LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.search.png");

            if (searchMat == null)
                searchMat = new Material(searchImage.material);

            searchImage.material = searchMat;
            searchImage.material.SetTexture("_MainTex", searchIcon);
            searchImage.AddComponent<UIColorChanger>().colors = textColors[isSearching ? 2 : 1];

            RectTransform imageTransform = searchImage.GetComponent<RectTransform>();
            imageTransform.localPosition = Vector3.zero;
            imageTransform.sizeDelta = new Vector2(.03f, .03f);

            imageTransform.localPosition = thinMenu ? new Vector3(.064f, -0.35f / 2.6f, -0.58f / 2.6f) : new Vector3(.064f, -0.54444444444f / 2.6f, -0.58f / 2.6f);

            imageTransform.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            FollowMenuSettings(searchImage);
        }

        private static TMP_SpriteAsset buttonSpriteSheet;
        public static TMP_SpriteAsset ButtonSpriteSheet
        {
            get
            {
                if (buttonSpriteSheet != null) return buttonSpriteSheet;
                buttonSpriteSheet = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                buttonSpriteSheet.name = "iiMenu_SpriteSheet";

                var textureList = new List<Texture2D>();
                var spriteDataList = new List<(string name, int index)>();

                void AddSprite(string name, Texture2D tex)
                {
                    spriteDataList.Add((name, textureList.Count));
                    textureList.Add(tex);
                }

                AddSprite("Favorite", LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.favorite.png"));
                AddSprite("Folder", LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.folder.png"));
                AddSprite("Forward", LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.forward.png"));
                AddSprite("Backward", LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.backward.png"));
                AddSprite("Play", LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.play.png"));
                AddSprite("PauseBtn", LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.pause.png"));

                for (int i = 1; i <= 3; i++)
                {
                    AddSprite("Left" + i, LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.left{i}.png"));
                    AddSprite("Right" + i, LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.right{i}.png"));
                }

                int maxSize = 512;
                Texture2D spriteSheet = new Texture2D(maxSize, maxSize);
                Rect[] rects = spriteSheet.PackTextures(textureList.ToArray(), 2, maxSize);

                buttonSpriteSheet.spriteSheet = spriteSheet;
                buttonSpriteSheet.material = new Material(Shader.Find("TextMeshPro/Sprite"))
                {
                    mainTexture = spriteSheet
                };

                buttonSpriteSheet.spriteInfoList = new List<TMP_Sprite>();
                Traverse.Create(buttonSpriteSheet).Field("m_Version").SetValue("1.1.0"); // TextMeshPro kills itself unless this is set.

                buttonSpriteSheet.spriteGlyphTable.Clear();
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
                    buttonSpriteSheet.spriteGlyphTable.Add(glyph);
                }

                buttonSpriteSheet.spriteCharacterTable.Clear();
                for (int i = 0; i < spriteDataList.Count; i++)
                {
                    var (name, _) = spriteDataList[i];

                    var character = new TMP_SpriteCharacter(0xFFFE, buttonSpriteSheet.spriteGlyphTable[i])
                    {
                        name = name,
                        scale = 1f,
                        glyphIndex = (uint)i
                    };
                    buttonSpriteSheet.spriteCharacterTable.Add(character);
                }

                buttonSpriteSheet.UpdateLookupTables();
                return buttonSpriteSheet;
            }
        }

        private static void AddDebugButton()
        {
            bool infoScreenEnabled = Buttons.GetIndex("Info Screen").enabled;
            GameObject buttonObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            buttonObject.layer = 2;

            buttonObject.GetComponent<BoxCollider>().isTrigger = true;
            buttonObject.transform.parent = menu.transform;
            buttonObject.transform.rotation = Quaternion.identity;

            buttonObject.transform.localScale = new Vector3(0.09f, 0.102f, 0.08f);
            buttonObject.transform.localPosition = thinMenu ? new Vector3(0.56f, 0.450f, -0.58f) : new Vector3(0.56f, 0.7f, -0.58f);

            buttonObject.AddComponent<ButtonCollider>().relatedText = "Info Screen";

            ColorChanger colorChanger = buttonObject.AddComponent<ColorChanger>();
            colorChanger.colors = buttonColors[infoScreenEnabled ^ swapButtonColors ? 0 : 1];

            FollowMenuSettings(buttonObject, infoScreenEnabled ^ swapButtonColors);

            Image debugImage = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<Image>();
            if (debugIcon == null)
                debugIcon = LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.debug.png");

            if (debugMat == null)
                debugMat = new Material(debugImage.material);

            debugImage.material = debugMat;
            debugImage.material.SetTexture("_MainTex", debugIcon);
            debugImage.AddComponent<UIColorChanger>().colors = textColors[1];

            RectTransform imageTransform = debugImage.GetComponent<RectTransform>();
            imageTransform.localPosition = Vector3.zero;
            imageTransform.sizeDelta = new Vector2(.03f, .03f);

            imageTransform.localPosition = thinMenu ? new Vector3(.064f, 0.35f / 2.6f, -0.58f / 2.6f) : new Vector3(.064f, 0.54444444444f / 2.6f, -0.58f / 2.6f);

            imageTransform.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            FollowMenuSettings(debugImage);
        }

        private static void AddUpdateButton()
        {
            if (Plugin.LoadedByLoader) return;
            GameObject buttonObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            buttonObject.layer = 2;

            buttonObject.GetComponent<BoxCollider>().isTrigger = true;
            buttonObject.transform.parent = menu.transform;
            buttonObject.transform.rotation = Quaternion.identity;

            buttonObject.transform.localScale = new Vector3(0.09f, 0.102f, 0.08f);
            buttonObject.transform.localPosition = thinMenu ? new Vector3(0.56f, 0.450f, -0.58f) : new Vector3(0.56f, 0.7f, -0.58f);

            buttonObject.AddComponent<ButtonCollider>().relatedText = "Update Button";

            ColorChanger colorChanger = buttonObject.AddComponent<ColorChanger>();
            colorChanger.colors = buttonColors[swapButtonColors ? 1 : 0];

            FollowMenuSettings(buttonObject, !swapButtonColors);

            Image updateImage = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<Image>();
            if (updateIcon == null)
                updateIcon = LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.update.png");

            if (updateMat == null)
                updateMat = new Material(updateImage.material);

            updateImage.material = updateMat;
            updateImage.material.SetTexture("_MainTex", updateIcon);
            updateImage.AddComponent<UIColorChanger>().colors = textColors[1];

            RectTransform imageTransform = updateImage.GetComponent<RectTransform>();
            imageTransform.localPosition = Vector3.zero;
            imageTransform.sizeDelta = new Vector2(.03f, .03f);

            imageTransform.localPosition = thinMenu ? new Vector3(.064f, 0.35f / 2.6f, -0.58f / 2.6f) : new Vector3(.064f, 0.54444444444f / 2.6f, -0.58f / 2.6f);

            imageTransform.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            FollowMenuSettings(updateImage);
        }

        private static void AddReturnButton(bool offcenteredPosition)
        {
            var slot = layout?.Return.Show();
            GameObject buttonObject = slot?.Face ?? GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (slot == null)
            {
                buttonObject.layer = 2;

                buttonObject.GetComponent<BoxCollider>().isTrigger = true;
                buttonObject.transform.parent = menu.transform;
                buttonObject.transform.rotation = Quaternion.identity;

                buttonObject.transform.localScale = new Vector3(0.09f, 0.102f, 0.08f);
                buttonObject.transform.localPosition = thinMenu ? new Vector3(0.56f, -0.450f, -0.58f) : new Vector3(0.56f, -0.7f, -0.58f);

                if (offcenteredPosition)
                    buttonObject.transform.localPosition += new Vector3(0f, 0.16f, 0f);
            }

            (slot?.Root ?? buttonObject).AddComponent<ButtonCollider>().relatedText = "Global Return";

            if (lastClickedName != "Global Return")
            {
                ColorChanger colorChanger = buttonObject.AddComponent<ColorChanger>();
                colorChanger.colors = colorChanger.colors = buttonColors[swapButtonColors ? 1 : 0];
            }
            else
                CoroutineManager.instance.StartCoroutine(ButtonClick(-99, buttonObject.GetComponent<Renderer>()));

            FollowMenuSettings(buttonObject, !swapButtonColors);

            if (slot != null) return;

            Image returnImage = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<Image>();

            if (returnIcon == null)
                returnIcon = LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.return.png");

            if (returnMat == null)
                returnMat = new Material(returnImage.material);

            returnImage.material = returnMat;
            returnImage.material.SetTexture("_MainTex", returnIcon);
            returnImage.AddComponent<UIColorChanger>().colors = textColors[1];

            RectTransform imageTransform = returnImage.GetComponent<RectTransform>();
            imageTransform.localPosition = Vector3.zero;
            imageTransform.sizeDelta = new Vector2(.03f, .03f);

            imageTransform.localPosition = thinMenu ? new Vector3(.064f, -0.35f / 2.6f, -0.58f / 2.6f) : new Vector3(.064f, -0.54444444444f / 2.6f, -0.58f / 2.6f);

            if (offcenteredPosition)
                imageTransform.localPosition += new Vector3(0f, 0.0475f, 0f);

            imageTransform.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            FollowMenuSettings(returnImage);
        }

        private static void RenderIncrementalButton(bool increment, float offset, int buttonIndex, ButtonInfo method)
        {
            if (!method.label)
            {
                GameObject buttonObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                buttonObject.layer = 2;

                buttonObject.GetComponent<BoxCollider>().isTrigger = true;
                buttonObject.transform.parent = menu.transform;
                buttonObject.transform.rotation = Quaternion.identity;

                buttonObject.transform.localScale = new Vector3(0.09f, 0.102f, ButtonDistance * 0.8f);
                buttonObject.transform.localPosition = thinMenu ? new Vector3(0.56f, 0.399f, 0.28f - offset) : new Vector3(0.56f, 0.599f, 0.28f - offset);

                ButtonCollider button = buttonObject.AddComponent<ButtonCollider>();
                button.relatedText = method.buttonText;
                button.incremental = true;
                button.positive = increment;

                if (increment)
                    buttonObject.transform.localPosition = new Vector3(buttonObject.transform.localPosition.x, -buttonObject.transform.localPosition.y, buttonObject.transform.localPosition.z);

                if (lastClickedName != method.buttonText + (increment ? "+" : "-"))
                {
                    ColorChanger colorChanger = buttonObject.AddComponent<ColorChanger>();
                    colorChanger.colors = buttonColors[0];
                }
                else
                    CoroutineManager.instance.StartCoroutine(ButtonClick(buttonIndex, buttonObject.GetComponent<Renderer>()));

                FollowMenuSettings(buttonObject);
            }

            RenderIncrementalText(increment, offset);
        }

        public static void RenderIncrementalText(bool increment, float offset)
        {
            TextMeshPro buttonText = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<TextMeshPro>();

            buttonText.font = activeFont;
            buttonText.text = increment ? "+" : "-";
            buttonText.richText = true;
            buttonText.fontSize = 1;
            buttonText.AddComponent<UIColorChanger>().colors = textColors[1];

            buttonText.alignment = TextAlignmentOptions.Center;
            buttonText.fontStyle = activeFontStyle;
            buttonText.enableAutoSizing = true;
            buttonText.fontSizeMin = 0;

            RectTransform textTransform = buttonText.GetComponent<RectTransform>();
            textTransform.localPosition = Vector3.zero;
            textTransform.sizeDelta = new Vector2(.2f, .03f * (ButtonDistance / 0.1f));
            if (NoAutoSizeText)
                textTransform.sizeDelta = new Vector2(9f, 0.015f);

            textTransform.localPosition = thinMenu ? new Vector3(.064f, increment ? -0.12f : 0.12f, .111f - offset / 2.6f) : new Vector3(.064f, increment ? -0.18f : 0.18f, .111f - offset / 2.6f);
            textTransform.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            FollowMenuSettings(buttonText);
        }

        public static void CreateReference(bool? rightHandOverride = null)
        {
            reference = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            reference.transform.parent = rightHandOverride ?? (rightHand || (bothHands && ControllerInputPoller.instance.rightControllerSecondaryButton)) ? GorillaTagger.Instance.leftHandTransform : GorillaTagger.Instance.rightHandTransform;
            reference.transform.localPosition = pointerOffset;
            reference.transform.localScale = new Vector3(0.01f, 0.01f, 0.01f);
            buttonCollider = reference.GetComponent<SphereCollider>();

            if (hidePointer)
                reference.GetComponent<Renderer>().enabled = false;
            else
            {
                ColorChanger colorChanger = reference.AddComponent<ColorChanger>();
                colorChanger.colors = backgroundColor;
            }
        }

        private static GameObject liveRoot;

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i);
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                Destroy(child.gameObject);
            }
        }

        public static GameObject CreateMenu() => BuildMenu(false);

        private static void PrepareMenuCanvas(bool reuse)
        {
            if (!reuse)
            {
                canvasObj = new GameObject("Menu canvas");
                canvasObj.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                canvasObj.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2500f;
                canvasObj.AddComponent<GraphicRaycaster>();
            }
            canvasObj.layer = hideTextOnCamera ? 19 : 0;
            canvasObj.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            canvasObj.transform.localScale = Vector3.one;
            canvasObj.transform.SetParent(menu.transform, true);
        }

        private static void RememberMenuPage()
        {
            liveCategory = Buttons.CurrentCategoryIndex;
            livePage = pageNumber;
            liveOffset = pageOffset;
            liveSource = Buttons.buttons[liveCategory];
            liveSearch = isSearching;
            liveListHash = ListHash();
            RecenterMenu();
        }

        private static GameObject BuildMenu(bool reuse)
        {
            liveRows.Clear();
            liveSource = null;
            musicTitle = musicArtist = null;
            musicPlayIcon = null;
            lastMusicTrack = null;
            if (!noticeStarted)
            {
                noticeStarted = true;
                if (File.Exists(NoticeAcceptedPath))
                    noticeStage = 2;
            }
            layout = null;
            themed = null;
            keyboardInputObject = null;
            if (clickGUI)
            {
                menu = LoadObject<GameObject>("ClickGUI");
                menu.transform.localScale *= (menuScale * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f));

                Settings.InitializeClickGUI();

                RecenterMenu();

                return menu;
            }

            if (reuse)
            {
                canvasObj.transform.SetParent(null, false);
                ClearChildren(canvasObj.transform);
                ClearChildren(menu.transform);
                menu.transform.SetParent(null, false);
                menu.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            else menu = liveRoot = new GameObject("ii Reborn");

            menu.transform.localScale = new Vector3(0.1f, 0.3f, 0.3825f);

            if (annoyingMode)
            {
                menu.transform.localScale = new Vector3(0.1f, Random.Range(10f, 40f) / 100f, 0.3825f);
                backgroundColor = new ExtGradient { colors = ExtGradient.GetSimpleGradient(RandomColor(), RandomColor()) };

                buttonColors[0] = new ExtGradient { colors = ExtGradient.GetSimpleGradient(RandomColor(), RandomColor()) };
                buttonColors[1] = new ExtGradient { colors = ExtGradient.GetSimpleGradient(RandomColor(), RandomColor()) };

                textColors[0] = new ExtGradient { colors = ExtGradient.GetSimpleGradient(RandomColor(), RandomColor()) };
                textColors[1] = new ExtGradient { colors = ExtGradient.GetSimpleGradient(RandomColor(), RandomColor()) };
                textColors[2] = new ExtGradient { colors = ExtGradient.GetSimpleGradient(RandomColor(), RandomColor()) };
            }

            if (ThemeBrowser.Requested)
            {
                PrepareMenuCanvas(reuse);
                title = fpsCount = null;
                pageNumber = pageOffset = 0;
                menuBackground = ThemeBrowser.Mount(menu.transform);
                RememberMenuPage();
                menu.transform.localScale *= scaleWithPlayer && XRSettings.isDeviceActive ? GTPlayer.Instance.scale * menuScale : menuScale;
                return menu;
            }
            themed = ThemedMenu.Open(menu.transform);
            if (themed == null) layout = RebornLayout.TryOpen(menu.transform);
            if (themed != null)
            {
                menuBackground = themed.Background;
                title = hidetitle ? null : themed.Title;
                if (MenuTheme.Selected != ThemeId.Untitled) fpsCount = null;
            }
            else if (themeType == 7)
            {
                GameObject coneBackground = LoadObject<GameObject>("Cone");

                coneBackground.transform.parent = menu.transform;
                coneBackground.transform.localPosition = Vector3.zero;
                coneBackground.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            }
            else
            {
                menuBackground = layout?.Background ?? GameObject.CreatePrimitive(PrimitiveType.Cube);
                if (layout == null)
                {
                    Destroy(menuBackground.GetComponent<BoxCollider>());

                    menuBackground.transform.parent = menu.transform;
                    menuBackground.transform.localPosition = new Vector3(0.50f, 0f, 0f);
                    menuBackground.transform.rotation = Quaternion.identity;

                    // Size is calculated in depth, width, height
                    menuBackground.transform.localScale = thinMenu ? new Vector3(0.1f, 1f, 1f) : new Vector3(0.1f, 1.5f, 1f);
                }

                if (innerOutline || themeType == 34)
                {
                    GameObject innerOutlineSegment = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(innerOutlineSegment.GetComponent<BoxCollider>());
                    innerOutlineSegment.transform.parent = menuBackground.transform;
                    innerOutlineSegment.transform.rotation = Quaternion.identity;
                    innerOutlineSegment.transform.localPosition = new Vector3(0f, -0.4840625f, 0f);
                    innerOutlineSegment.transform.localScale = new Vector3(1.025f, 0.0065f, 0.98f);

                    ColorChanger colorChanger = innerOutlineSegment.AddComponent<ColorChanger>();
                    colorChanger.colors = buttonColors[1];

                    innerOutlineSegment = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(innerOutlineSegment.GetComponent<BoxCollider>());
                    innerOutlineSegment.transform.parent = menuBackground.transform;
                    innerOutlineSegment.transform.rotation = Quaternion.identity;
                    innerOutlineSegment.transform.localPosition = new Vector3(0f, 0.4840625f, 0f);
                    innerOutlineSegment.transform.localScale = new Vector3(1.025f, 0.0065f, 0.98f);

                    colorChanger = innerOutlineSegment.AddComponent<ColorChanger>();
                    colorChanger.colors = buttonColors[1];

                    innerOutlineSegment = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(innerOutlineSegment.GetComponent<BoxCollider>());
                    innerOutlineSegment.transform.parent = menuBackground.transform;
                    innerOutlineSegment.transform.rotation = Quaternion.identity;
                    innerOutlineSegment.transform.localPosition = new Vector3(0f, 0f, -0.4875f);
                    innerOutlineSegment.transform.localScale = new Vector3(1.025f, 0.968125f, 0.005f);

                    colorChanger = innerOutlineSegment.AddComponent<ColorChanger>();
                    colorChanger.colors = buttonColors[1];

                    innerOutlineSegment = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(innerOutlineSegment.GetComponent<BoxCollider>());
                    innerOutlineSegment.transform.parent = menuBackground.transform;
                    innerOutlineSegment.transform.rotation = Quaternion.identity;
                    innerOutlineSegment.transform.localPosition = new Vector3(0f, 0f, 0.4875f);
                    innerOutlineSegment.transform.localScale = new Vector3(1.025f, 0.968125f, 0.005f);

                    colorChanger = innerOutlineSegment.AddComponent<ColorChanger>();
                    colorChanger.colors = buttonColors[1];
                }

                if (themeType == 25 || themeType == 26 || themeType == 27 || themeType == 63)
                {
                    Renderer menuBackgroundRenderer = menuBackground.GetComponent<Renderer>();
                    switch (themeType)
                    {
                        case 25:
                            if (pride == null)
                            {
                                pride = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Themes/pride.png", "Images/Themes/pride.png");
                                pride.filterMode = FilterMode.Point;
                                pride.wrapMode = TextureWrapMode.Clamp;
                            }
                            menuBackgroundRenderer.material.shader = Shader.Find("Universal Render Pipeline/Unlit");
                            menuBackgroundRenderer.material.color = Color.white;
                            menuBackgroundRenderer.material.mainTexture = pride;
                            break;
                        case 26:
                            if (trans == null)
                            {
                                trans = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Themes/trans.png", "Images/Themes/trans.png");
                                trans.filterMode = FilterMode.Point;
                                trans.wrapMode = TextureWrapMode.Clamp;
                            }
                            menuBackgroundRenderer.material.shader = Shader.Find("Universal Render Pipeline/Unlit");
                            menuBackgroundRenderer.material.color = Color.white;
                            menuBackgroundRenderer.material.mainTexture = trans;
                            break;
                        case 27:
                            if (gay == null)
                            {
                                gay = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Themes/mlm.png", "Images/Themes/mlm.png");
                                gay.filterMode = FilterMode.Point;
                                gay.wrapMode = TextureWrapMode.Clamp;
                            }
                            menuBackgroundRenderer.material.shader = Shader.Find("Universal Render Pipeline/Unlit");
                            menuBackgroundRenderer.material.color = Color.white;
                            menuBackgroundRenderer.material.mainTexture = gay;
                            break;
                        case 63:
                            if (videoPlayer == null)
                            {
                                videoPlayer = new GameObject("iiMenu_VideoPlayer").AddComponent<VideoPlayer>();
                                videoPlayer.playOnAwake = true;
                                videoPlayer.isLooping = true;
                                videoPlayer.url = $"{PluginInfo.ServerResourcePath}/Videos/Themes/badapple.mp4";

                                RenderTexture rt = new RenderTexture(192, 144, 0);
                                rt.Create();

                                videoPlayer.targetTexture = rt;
                            }

                            menuBackgroundRenderer.material.shader = Shader.Find("Universal Render Pipeline/Unlit");
                            menuBackgroundRenderer.material.color = Color.white;
                            menuBackgroundRenderer.material.SetTexture("_BaseMap", videoPlayer.targetTexture);

                            videoPlayer.time = badAppleTime;

                            break;
                    }
                }
                else
                {
                    if (doCustomMenuBackground)
                    {
                        menuBackground.GetComponent<Renderer>().material.shader = Shader.Find("Universal Render Pipeline/Unlit");
                        menuBackground.GetComponent<Renderer>().material.color = Color.white;
                        menuBackground.GetComponent<Renderer>().material.mainTexture = customMenuBackgroundImage;
                    }
                    else
                    {
                        ColorChanger colorChanger = menuBackground.AddComponent<ColorChanger>();
                        colorChanger.colors = backgroundColor;
                    }
                }

                FollowMenuSettings(menuBackground, false);
            }

            PrepareMenuCanvas(reuse);
            if (themed == null && !hidetitle && !NoticePending)
            {
                title = layout?.Title ?? new GameObject
                {
                    transform =
                    {
                        parent = canvasObj.transform
                    }
                }.AddComponent<TextMeshPro>();
                title.font = activeFont;
                title.text = "ii <b>Reborn</b>";

                if (doCustomName)
                    title.text = customMenuName;

                if (annoyingMode)
                {
                    string[] randomMenuNames = {
                    "ModderX",
                    "ShibaGT Gold",
                    "Kman Menu",
                    "WM TROLLING MENU",
                    "ShibaGT Dark",
                    "ShibaGT-X v5.5",
                    "ii stupid",
                    "bvunt menu",
                    "GorillaTaggingKid Menu",
                    "fart",
                    "steal.lol",
                    "Unttile menu"
                };

                    if (Random.Range(1, 5) == 2)
                        title.text = randomMenuNames[Random.Range(0, randomMenuNames.Length)] + " v" + Random.Range(8, 159);
                }

                title.text = FollowMenuSettings(title.text, false);

                if (!noPageNumber)
                    title.text += $" <color=grey>[</color><color=white>{(pageScrolling ? pageOffset : pageNumber) + 1}</color><color=grey>]</color>";

                if (gradientTitle)
                    title.text = RichtextGradient(NoRichtextTags(title.text),
                        new[]
                        {
                            new GradientColorKey(BrightenColor(buttonColors[0].GetColor(0)), 0f),
                            new GradientColorKey(BrightenColor(buttonColors[0].GetColor(0), 0.95f), 0.5f),
                            new GradientColorKey(BrightenColor(buttonColors[0].GetColor(0)), 1f)
                        });

                if (animatedTitle)
                {
                    string targetString = doCustomName ? NoRichtextTags(customMenuName) : "ii Reborn";
                    int length = (int)Mathf.PingPong(Time.time / 0.25f, targetString.Length);
                    title.text = length > 0 ? targetString[..length] : "";
                }

                title.fontSize = 1;
                title.AddComponent<UIColorChanger>().colors = textColors[0];

                title.richText = true;
                title.fontStyle = activeFontStyle;
                title.alignment = TextAlignmentOptions.Center;
                title.enableAutoSizing = true;
                title.fontSizeMin = 0;
                if (layout == null)
                {
                    RectTransform component = title.GetComponent<RectTransform>();
                    component.localPosition = Vector3.zero;
                    component.sizeDelta = new Vector2(0.28f, 0.05f);
                    if (NoAutoSizeText)
                        component.sizeDelta = new Vector2(0.28f, 0.015f);

                    component.localPosition = new Vector3(0.06f, 0f, 0.165f);
                    component.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));
                }

                FollowMenuSettings(title);
            }

            if (themed == null && !backgroundColor.transparent)
            {
                TextMeshPro buildLabel = new GameObject
                {
                    transform =
                    {
                        parent = canvasObj.transform
                    }
                }.AddComponent<TextMeshPro>();
                buildLabel.font = activeFont;
                buildLabel.text = $"Build {PluginInfo.Version}";

                buildLabel.text = FollowMenuSettings(buildLabel.text);

                buildLabel.fontSize = 1;
                buildLabel.AddComponent<UIColorChanger>().colors = textColors[0];
                buildLabel.richText = true;
                buildLabel.fontStyle = activeFontStyle;
                buildLabel.alignment = TextAlignmentOptions.Right;
                buildLabel.enableAutoSizing = true;
                buildLabel.fontSizeMin = 0;

                RectTransform component = buildLabel.GetComponent<RectTransform>();
                component.localPosition = Vector3.zero;
                component.sizeDelta = new Vector2(0.28f, 0.02f);
                component.position = thinMenu ? new Vector3(0.04f, 0.0f, -0.17f) : new Vector3(0.04f, 0.07f, -0.17f);
                component.rotation = Quaternion.Euler(new Vector3(0f, 90f, 90f));

                FollowMenuSettings(buildLabel);

                if (!disableWatermark)
                {
                    watermarkImage = new GameObject
                    {
                        transform =
                        {
                            parent = canvasObj.transform
                        }
                    }.AddComponent<Image>();

                    if (watermarkMat == null)
                        watermarkMat = new Material(watermarkImage.material);

                    watermarkImage.material = watermarkMat;
                    watermarkImage.material.SetTexture("_MainTex", customWatermark ?? LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.icon.png"));

                    RectTransform imageTransform = watermarkImage.GetComponent<RectTransform>();
                    imageTransform.localPosition = Vector3.zero;
                    if (themeType == 69)
                    {
                        imageTransform.sizeDelta = new Vector2(.05f, .05f);
                        imageTransform.localPosition = new Vector3(0.060f, -0.114f, 0.161f);
                    }
                    else
                    {
                        imageTransform.sizeDelta = new Vector2(.15f, .15f);
                        imageTransform.localPosition = new Vector3(0.04f, 0f, 0f);
                    }

                    FollowMenuSettings(watermarkImage);

                    imageTransform.localRotation = Quaternion.Euler(new Vector3(0f, 90f, 90f - ((rockWatermark && themeType != 69) ? (Mathf.Sin(Time.time * 2f) * 10f) : 0f)));

                    if (customWatermark == null)
                        watermarkImage.AddComponent<UIColorChanger>().colors = textColors[0];
                    else
                        watermarkImage.material.color = Color.white;
                }
            }

            if (themed == null && !disableFpsCounter && !NoticePending)
            {
                TextMeshPro fps = layout?.Fps ?? new GameObject
                {
                    transform =
                    {
                        parent = canvasObj.transform
                    }
                }.AddComponent<TextMeshPro>();
                fps.font = activeFont;

                string textToSet = ftCount ? $"FT: {Mathf.Floor(1f / lastDeltaTime * 10000f) / 10f} ms" : $"FPS: {lastDeltaTime}";
                if (hidetitle && !noPageNumber) textToSet += "      ";
                if (hidetitle && !noPageNumber) textToSet += "Page " + (pageNumber + 1);

                fps.text = FollowMenuSettings(textToSet, false);

                fps.AddComponent<UIColorChanger>().colors = textColors[0];
                fpsCount = fps;
                fps.fontSize = 1;
                fps.richText = true;
                fps.fontStyle = activeFontStyle;
                fps.alignment = TextAlignmentOptions.Center;
                fps.overflowMode = TextOverflowModes.Overflow;
                fps.enableAutoSizing = true;
                fps.fontSizeMin = 0;
                if (layout == null)
                {
                    RectTransform fpsTransform = fps.GetComponent<RectTransform>();
                    fpsTransform.sizeDelta = NoAutoSizeText ? new Vector2(9f, 0.015f) : new Vector2(0.28f, 0.02f);
                    fpsTransform.localPosition = new Vector3(0.06f, 0f, hidetitle ? 0.175f : 0.135f);
                    fpsTransform.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));
                }

                FollowMenuSettings(fps);
            }

            if (NoticePending)
            {
                joystickButtonSelected = Mathf.Clamp(joystickButtonSelected, 0, noticeStage);
                joystickSelectedButton = joystickButtonSelected == 1 ? "Decline Prompt" : "Accept Prompt";
                RenderPrompt();
                RecenterMenu();
                menu.transform.localScale *= scaleWithPlayer && XRSettings.isDeviceActive ? GTPlayer.Instance.scale * menuScale : menuScale;
                return menu;
            }

            if (themed == null) AddStandardNavigation();


            if (themed == null && layout == null && CurrentPrompt == null && !pageScrolling)
                AddPageButtons();

            if (inTextInput && themed == null && layout == null)
            {
                GameObject searchBoxObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    searchBoxObject.layer = 2;

                searchBoxObject.GetComponent<BoxCollider>().isTrigger = true;
                searchBoxObject.transform.parent = menu.transform;
                searchBoxObject.transform.rotation = Quaternion.identity;

                searchBoxObject.transform.localScale = thinMenu ? new Vector3(0.09f, 0.9f, ButtonDistance * 0.8f) : new Vector3(0.09f, 1.3f, ButtonDistance * 0.8f);

                searchBoxObject.transform.localPosition = new Vector3(0.56f, 0f, (CurrentPrompt != null ? 0.342f : 0.28f) - buttonOffset * ButtonDistance);

                ColorChanger colorChanger = searchBoxObject.AddComponent<ColorChanger>();
                colorChanger.colors = buttonColors[0];

                FollowMenuSettings(searchBoxObject);

                keyboardInputObject = new GameObject
                {
                    transform =
                        {
                            parent = canvasObj.transform
                        }
                }.AddComponent<TextMeshPro>();

                keyboardInputObject.font = activeFont;
                keyboardInputObject.text = FollowMenuSettings(keyboardInput, false) + ((Time.time % 1f) > 0.5f ? "|" : "");

                keyboardInputObject.richText = true;
                keyboardInputObject.fontSize = 1;

                if (joystickMenu && joystickButtonSelected == 0 && themeType == 30)
                    keyboardInputObject.color = Color.red;
                else
                    keyboardInputObject.AddComponent<UIColorChanger>().colors = textColors[1];

                keyboardInputObject.alignment = TextAlignmentOptions.Center;
                keyboardInputObject.fontStyle = activeFontStyle;
                keyboardInputObject.enableAutoSizing = true;
                keyboardInputObject.fontSizeMin = 0;

                RectTransform textTransform = keyboardInputObject.GetComponent<RectTransform>();
                textTransform.localPosition = Vector3.zero;
                textTransform.sizeDelta = new Vector2(.2f, .03f * (ButtonDistance / 0.1f));
                if (NoAutoSizeText)
                    textTransform.sizeDelta = new Vector2(9f, 0.015f);

                textTransform.localPosition = new Vector3(.064f, 0, (CurrentPrompt != null ? 0.135f : 0.111f) - buttonOffset * ButtonDistance / 2.6f);
                textTransform.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

                FollowMenuSettings(keyboardInputObject);
            }

            if (promptVideoPlayer != null)
            {
                promptVideoPlayer.Stop();
                promptVideoPlayer.gameObject.Destroy();
                promptVideoPlayer = null;
            }

            if (CurrentPrompt != null)
                RenderPrompt();
            else
            {
                // Button render code
                int buttonIndexOffset = 0;
                ButtonInfo[] renderButtons;

                try
                {
                    if (isSearching)
                    {
                        List<ButtonInfo> searchedMods = new List<ButtonInfo>();
                        if (nonGlobalSearch && Buttons.CurrentCategoryName != "Main")
                        {
                            foreach (ButtonInfo v in Buttons.buttons[Buttons.CurrentCategoryIndex])
                            {
                                try
                                {
                                    if (v.buttonText.Contains("Admin Cosmetics") && !Admin.IsAdmin())
                                        continue;
                                    List<string> texts = v.aliases == null ? new List<string>() : v.aliases.ToList();
                                    texts.Add(v.overlapText ?? v.buttonText);

                                    if (texts.Any(buttonText => buttonText.ClearTags().Replace(" ", "").ToLower().Contains(keyboardInput.Replace(" ", "").ToLower())))
                                        searchedMods.Add(v);
                                }
                                catch { }
                            }
                        }
                        else
                        {
                            int categoryIndex = 0;
                            foreach (ButtonInfo[] buttonlist in Buttons.buttons)
                            {
                                foreach (ButtonInfo v in buttonlist)
                                {
                                    try
                                    {
                                        if ((v.detected && !allowDetected)
                                            || (categoryIndex < Buttons.categoryNames.Length && Buttons.categoryNames[categoryIndex] == "Admin Cosmetics" && !Admin.IsAdmin())
                                            || (v.buttonText.Contains("Admin Cosmetics") && !Admin.IsAdmin()))
                                            continue;

                                        List<string> texts = v.aliases == null ? new List<string>() : v.aliases.ToList();
                                        texts.Add(v.overlapText ?? v.buttonText);

                                        if (texts.Any(buttonText => buttonText.ClearTags().Replace(" ", "").ToLower().Contains(keyboardInput.Replace(" ", "").ToLower())))
                                            searchedMods.Add(v);
                                    }
                                    catch { }
                                }
                                categoryIndex++;
                            }
                        }

                        if (layout == null && themed == null) buttonIndexOffset += 1;
                        renderButtons = searchedMods.ToArray();
                    }
                    else if (annoyingMode && Random.Range(1, 5) == 3)
                    {
                        ButtonInfo disconnectButton = Buttons.GetIndex("Disconnect");
                        renderButtons = Enumerable.Repeat(disconnectButton, 15).ToArray();
                    }
                    else switch (Buttons.CurrentCategoryName)
                    {
                        case "Main":
                        {
                            List<ButtonInfo> buttons = new List<ButtonInfo>();
                            foreach (var button in Buttons.buttons[Buttons.CurrentCategoryIndex])
                            {
                                if (button.buttonText.Contains("Admin Cosmetics") && !Admin.IsAdmin())
                                    continue;
                                if (!skipButtons.Contains(button.buttonText))
                                    buttons.Add(button);
                            }
                            renderButtons = buttons.ToArray();
                            break;
                        }
                        case "Favorite Mods":
                        {
                            foreach (var favoriteMod in favorites.Where(favoriteMod => Buttons.GetIndex(favoriteMod) == null).ToList())
                                favorites.Remove(favoriteMod);

                            renderButtons = StringsToInfos(favorites.ToArray());
                            break;
                        }
                        case "Enabled Mods":
                        {
                            List<ButtonInfo> enabledMods = new List<ButtonInfo>();
                            int categoryIndex = 0;
                            foreach (ButtonInfo[] buttonList in Buttons.buttons)
                            {
                                if (categoryIndex < Buttons.categoryNames.Length)
                                {
                                    string catName = Buttons.categoryNames[categoryIndex];
                                    enabledMods.AddRange(buttonList.Where(v => v.enabled && !v.hideFromArraylist && (!hideSettings || !catName.Contains("Settings")) && (!onlyModsArraylist || Buttons.IsModCategory(categoryIndex)) && (!hideMacros || !catName.Contains("Macro"))));
                                }
                                categoryIndex++;
                            }
                            enabledMods = enabledMods.OrderBy(v => v.buttonText).ToList();
                            ButtonInfo exitBtn = Buttons.GetIndex("Exit Enabled Mods");
                            if (exitBtn != null)
                                enabledMods.Insert(0, exitBtn);

                            renderButtons = enabledMods.ToArray();
                            break;
                        }
                        default:
                            if (Buttons.CurrentCategoryName == "Music Player")
                            {
                                renderButtons = Buttons.buttons[Buttons.CurrentCategoryIndex]
                                    .Where(b => !b.hideFromArraylist)
                                    .ToArray();
                            }
                            else if (Buttons.CurrentCategoryName == "Admin Cosmetics" && !Admin.IsAdmin())
                            {
                                Buttons.CurrentCategoryName = "Main";
                                renderButtons = Buttons.buttons[0].Where(b => !b.buttonText.Contains("Admin Cosmetics")).ToArray();
                            }
                            else
                            {
                                renderButtons = Buttons.buttons[Buttons.CurrentCategoryIndex];
                            }
                            break;
                    }

                    if (Buttons.GetIndex("Alphabetize Menu").enabled || isSearching)
                    {
                        renderButtons = StringsToInfos(Alphabetize(InfosToStrings(renderButtons)));
                        if (!isSearching && Buttons.CurrentCategoryName == "Menu Settings")
                        {
                            int slot = Array.FindIndex(renderButtons, b => b?.buttonText == MenuTheme.Key);
                            if (slot > 1)
                            {
                                var entry = renderButtons[slot];
                                Array.Copy(renderButtons, 1, renderButtons, 2, slot - 1);
                                renderButtons[1] = entry;
                            }
                        }
                    }

                    bool showPlayer = Buttons.CurrentCategoryName == "Music Player" && !isSearching;
                    if (showPlayer && layout != null)
                    {
                        RebornPanels.Open(layout).Music();
                        renderButtons = Array.Empty<ButtonInfo>();
                    }
                    else if (showPlayer)
                    {
                        Important.EnsureIntegrationProgram();
                        SmtcReader.ShowControls();

                        float GetTextZ(float menuZ) => 0.109f - (0.28f - menuZ) / 2.55f;

                        float coverSizeZ = 0.40f;
                        float coverSizeY = coverSizeZ;
                        float coverZ = 0.28f - (buttonOffset * ButtonDistance) - (coverSizeZ / 2f) + 0.19f;

                        GameObject coverObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Object.Destroy(coverObj.GetComponent<BoxCollider>());
                            coverObj.layer = 2;
                        coverObj.transform.parent = menu.transform;
                        coverObj.transform.localRotation = Quaternion.Euler(90f, 180f, 180f);
                        coverObj.transform.localScale = new Vector3(0.01f, coverSizeY, coverSizeZ);
                        coverObj.transform.localPosition = new Vector3(0.56f, 0f, coverZ);

                        if (musicCoverMat == null)
                            musicCoverMat = new Material(LoadAsset<Shader>("Chams"));
                        if (Important.ValidData && Important.Icon != null)
                        {
                            musicCoverMat.color = Color.white;
                            musicCoverMat.SetTexture("_MainTex", Important.Icon);
                        }
                        else
                        {
                            musicCoverMat.SetTexture("_MainTex", null);
                            musicCoverMat.color = Color.black;
                        }
                        coverObj.GetComponent<Renderer>().material = musicCoverMat;

                        FollowMenuSettings(coverObj);

                        float textBaseZ = coverZ - (coverSizeZ / 2f) - 0.02f;

                        TextMeshPro titleText = new GameObject { transform = { parent = canvasObj.transform } }.AddComponent<TextMeshPro>();
                        titleText.font = activeFont;
                        titleText.text = Important.Title;
                        titleText.fontSize = 1;
                        titleText.AddComponent<UIColorChanger>().colors = textColors[0];
                        titleText.fontStyle = activeFontStyle;
                        titleText.alignment = TextAlignmentOptions.Center;
                        titleText.enableAutoSizing = true;
                        titleText.fontSizeMin = 0;
                        RectTransform titleTransform = titleText.GetComponent<RectTransform>();
                        titleTransform.sizeDelta = new Vector2(0.28f, 0.03f);
                        titleTransform.localPosition = new Vector3(0.064f, 0f, GetTextZ(textBaseZ));
                        titleTransform.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));
                        FollowMenuSettings(titleText);

                        TextMeshPro artistText = new GameObject { transform = { parent = canvasObj.transform } }.AddComponent<TextMeshPro>();
                        artistText.font = activeFont;
                        artistText.text = Important.Artist;
                        musicTitle = titleText;
                        musicArtist = artistText;
                        artistText.fontSize = 1;
                        artistText.AddComponent<UIColorChanger>().colors = textColors[0];
                        artistText.fontStyle = activeFontStyle;
                        artistText.alignment = TextAlignmentOptions.Center;
                        artistText.enableAutoSizing = true;
                        artistText.fontSizeMin = 0;
                        RectTransform artistTransform = artistText.GetComponent<RectTransform>();
                        artistTransform.sizeDelta = new Vector2(0.28f, 0.02f);
                        artistTransform.localPosition = new Vector3(0.064f, 0f, GetTextZ(textBaseZ - 0.07f));
                        artistTransform.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));
                        FollowMenuSettings(artistText);

                        float controlZ = textBaseZ - 0.16f;
                        float btnSizeZ = 0.07f;
                        float btnSizeY = btnSizeZ * 1.275f;
                        float spacingY = 0.19f;
                        float[] yOffsets = { btnSizeY + spacingY, 0f, -(btnSizeY + spacingY) };
                        
                        string[] controlNames = { "Previous Track", "Play / Pause", "Skip Track" };

                        for (int c = 0; c < 3; c++)
                        {
                            float btnY = yOffsets[c];

                            GameObject btn = GameObject.CreatePrimitive(PrimitiveType.Cube);
                                btn.layer = 2;
                            btn.GetComponent<BoxCollider>().isTrigger = true;
                            btn.transform.parent = menu.transform;
                            btn.transform.rotation = Quaternion.identity;
                            btn.transform.localScale = new Vector3(0.09f, btnSizeY, btnSizeZ);
                            btn.transform.localPosition = new Vector3(0.56f, btnY, controlZ);

                            ButtonCollider bc = btn.AddComponent<ButtonCollider>();
                            bc.relatedText = controlNames[c];

                            if (lastClickedName != controlNames[c])
                            {
                                ColorChanger cc = btn.AddComponent<ColorChanger>();
                                cc.colors = buttonColors[0];
                            }
                            else
                                CoroutineManager.instance.StartCoroutine(ButtonClick(-99, btn.GetComponent<Renderer>()));

                            FollowMenuSettings(btn);

                            GameObject logoQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                            Object.Destroy(logoQuad.GetComponent<Collider>());
                            logoQuad.transform.parent = menu.transform;
                            logoQuad.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.forward);
                            
                            float logoScaleX = 0.05f;
                            float logoScaleY = logoScaleX * (0.3f / 0.3825f);
                            logoQuad.transform.localScale = new Vector3(logoScaleX, logoScaleY, 1f);
                            logoQuad.transform.localPosition = new Vector3(0.606f, btnY, controlZ);
                            
                            Material logoMat = new Material(Shader.Find("Sprites/Default"));
                            logoMat.mainTexture = RebornPanels.MusicIcon(c, Important.Paused);
                            if (c == 1) musicPlayIcon = logoMat;
                            logoMat.mainTextureScale = new Vector2(-1, 1);
                            logoMat.mainTextureOffset = new Vector2(1, 0);
                            logoMat.color = Color.white;
                            logoQuad.GetComponent<Renderer>().material = logoMat;
                            FollowMenuSettings(logoQuad);
                        }

                        buttonIndexOffset = Math.Max(0, PageSize - 1);
                    }

                    int visiblePageSize = Math.Max(1, PageSize - buttonIndexOffset);
                    if (themed != null)
                    {
                        themed.Arrange(renderButtons.Length);
                        visiblePageSize = ThemedMenu.Capacity;
                    }
                    else if (layout != null)
                    {
                        bool inspecting = layout.Inspecting;
                        int exit = !isSearching && !disableReturnButton
                            ? Array.FindIndex(renderButtons, b => b.buttonText.StartsWith("Exit ", StringComparison.Ordinal))
                            : -1;
                        bool grid = RebornLayout.Eligible(Buttons.CurrentCategoryName, isSearching, inspecting,
                            renderButtons.Length - (exit >= 0 ? 1 : 0));
                        if (grid && exit >= 0)
                            renderButtons = renderButtons.Where((_, index) => index != exit).ToArray();
                        layout.Arrange(renderButtons.Length, grid);
                        visiblePageSize = layout.Limit;
                        if (!pageScrolling)
                        {
                            int previous = pageNumber;
                            pageNumber = Mathf.Clamp(pageNumber, 0, LastPage);
                            if (previous != pageNumber && !hidetitle && !noPageNumber && title)
                                title.text = title.text.Replace($"<color=white>{previous + 1}</color>", $"<color=white>{pageNumber + 1}</color>");
                            if (layout.Intro == 1 && pageNumber == 0)
                            {
                                layout.RoomArrows();
                                var panel = RebornPanels.Open(layout);
                                if (inspecting)
                                {
                                    if (joystickMenu) joystickSelectedButton = "Exit PlayerInspect";
                                    panel.Player(Settings.InspectedPlayer);
                                }
                                else panel.Room();
                                renderButtons = Array.Empty<ButtonInfo>();
                            }
                            AddPageButtons();
                        }
                        if (joystickMenu)
                            joystickButtonSelected = Mathf.Clamp(joystickButtonSelected, 0,
                                Math.Max(0, VisibleButtons - (joystickMenuSearching ? 0 : 1)));
                        if (!disableSearchButton || isSearching) AddSearchButton();
                    }

                    if (themed != null || !longmenu)
                    {
                        renderButtons = renderButtons
                            .Skip(Math.Max(0, pageNumber - (layout?.Intro ?? 0)) * visiblePageSize + pageOffset)
                            .Take(visiblePageSize)
                            .ToArray();
                    }


                    for (int i = 0; i < renderButtons.Length; i++)
                        if (themed != null && !isSearching && !joystickMenu && renderButtons[i].buttonText == "Change World Scale")
                            RebornSlider.WorldScale(themed.SliderSlot(i));
                        else if (layout == null || layout.Grid || isSearching || joystickMenu ||
                            (!incrementalButtons && renderButtons[i].buttonText != "Change World Scale") ||
                            !RebornSlider.Setting(layout, i, renderButtons[i].buttonText))
                            AddButton((i + buttonIndexOffset + buttonOffset) * ButtonDistance, i, renderButtons[i]);
                }
                catch (Exception exc)
                {
                    LogManager.LogError($"Menu draw failed in category {Buttons.CurrentCategoryName} ({Buttons.CurrentCategoryIndex}): {exc.Message}");
                }
            }

            RememberMenuPage();

            if (themed == null && themeType == 50)
            {
                for (int i = 0; i < 15; i++)
                {
                    GameObject particle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    particle.transform.position = menuBackground.transform.position;
                    particle.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);

                    Destroy(particle.GetComponent<BoxCollider>());
                    Destroy(particle, 2f);

                    particle.GetComponent<Renderer>().material.shader = Shader.Find("Universal Render Pipeline/Unlit");
                    particle.GetComponent<Renderer>().material.color = Color.white;

                    if (cannabisMat == null)
                    {
                        cannabisMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
                        {
                            color = Color.white
                        };

                        if (cann == null)
                            cann = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Themes/cannabis.png", "Images/Themes/cannabis.png");

                        cannabisMat.mainTexture = cann;

                        cannabisMat.SetFloat("_Surface", 1);
                        cannabisMat.SetFloat("_Blend", 0);
                        cannabisMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        cannabisMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        cannabisMat.SetFloat("_ZWrite", 0);
                        cannabisMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        cannabisMat.renderQueue = (int)RenderQueue.Transparent;
                    }
                    particle.GetComponent<Renderer>().material = cannabisMat;

                    Rigidbody comp = particle.AddComponent(typeof(Rigidbody)) as Rigidbody;
                    comp.position = menuBackground.transform.position;
                    comp.linearVelocity = new Vector3(Random.Range(-3f, 3f), Random.Range(3f, 5f), Random.Range(-3f, 3f));
                    comp.angularVelocity = new Vector3(Random.Range(-3f, 3f), Random.Range(-3f, 3f), Random.Range(-3f, 3f));
                }
            }

            if (themed == null && themeType == 70 && menuBackground != null)
                CreateThemeEffects(menuBackground);

            menu.transform.localScale *= scaleWithPlayer && XRSettings.isDeviceActive ? GTPlayer.Instance.scale * menuScale : menuScale;
            return menu;
        }

        private class ThemeEffects : MonoBehaviour
        {
            public Renderer[] lightRenderers;
            public Color[] baseColors;
            public Transform[] snowTransforms;
            public Renderer[] snowRenderers;
            public float[] snowSpeeds;
            public float[] snowPhases;
            public float[] snowBaseY;
            public float snowTop;
            public float snowBottom;
            public float snowHalfW;
            public float snowX;
            private MaterialPropertyBlock propBlock;

            void Awake()
            {
                propBlock = new MaterialPropertyBlock();
            }

            void Update()
            {
                if (lightRenderers != null && baseColors != null)
                {
                    float phase = Time.time * 3.2f;
                    for (int i = 0; i < lightRenderers.Length; i++)
                    {
                        Renderer r = lightRenderers[i];
                        if (r == null)
                            continue;

                        float wave = 0.5f + 0.5f * Mathf.Sin(phase + i * 1.15f);
                        Color core = baseColors[i];
                        Color bright = Color.Lerp(core, Color.white, 0.35f) * 1.25f;
                        Color c = Color.Lerp(core * 0.78f, bright, wave);
                        c.a = 1f;
                        r.GetPropertyBlock(propBlock);
                        propBlock.SetColor("_Color", c);
                        propBlock.SetColor("_BaseColor", c);
                        r.SetPropertyBlock(propBlock);
                    }
                }

                if (snowTransforms != null)
                {
                    float dt = Time.deltaTime;
                    float time = Time.time;
                    float span = Mathf.Max(0.05f, snowTop - snowBottom);

                    for (int i = 0; i < snowTransforms.Length; i++)
                    {
                        Transform tr = snowTransforms[i];
                        if (tr == null)
                            continue;

                        Vector3 pos = tr.localPosition;
                        pos.z -= snowSpeeds[i] * dt;
                        if (pos.z < snowBottom)
                            pos.z = snowTop;

                        float sway = Mathf.Sin(time * 1.4f + snowPhases[i]) * 0.008f;
                        pos.y = Mathf.Clamp(snowBaseY[i] + sway, -snowHalfW, snowHalfW);
                        pos.x = snowX;
                        tr.localPosition = pos;

                        if (snowRenderers != null && i < snowRenderers.Length && snowRenderers[i] != null)
                        {
                            float norm = (pos.z - snowBottom) / span;
                            float edgeFade = Mathf.Clamp01(Mathf.Min(norm, 1f - norm) * 6f);
                            Color sc = new Color(1f, 1f, 1f, edgeFade * 0.52f);
                            snowRenderers[i].GetPropertyBlock(propBlock);
                            propBlock.SetColor("_Color", sc);
                            snowRenderers[i].SetPropertyBlock(propBlock);
                        }
                    }
                }
            }
        }

        private static Shader themeShader;
        private static Material borderMat;
        private static Material lightMat;
        private static Material snowMat;
        private static Texture2D snowTex;
        private static Mesh borderMesh;
        private static Vector2 borderSize;

        private static Texture2D CreateSnowTexture()
        {
            if (snowTex != null)
                return snowTex;

            const int size = 16;
            snowTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color[] pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.7f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            snowTex.SetPixels(pixels);
            snowTex.Apply(false, true);
            return snowTex;
        }

        private static Mesh CreateBorderMesh(float uHalfW, float uHalfH, float frontX)
        {
            Vector2 extents = new Vector2(uHalfW, uHalfH);
            if (borderMesh != null && (borderSize - extents).sqrMagnitude < 1e-6f)
                return borderMesh;

            List<Vector3> pts = new List<Vector3>(140);
            int topSteps = 28;
            int sideSteps = 34;
            float offset = 0.0022f;
            float waveAmp = 0.0026f;

            for (int i = 0; i < topSteps; i++)
            {
                float t = i / (float)topSteps;
                float y = Mathf.Lerp(-uHalfW, uHalfW, t);
                float w = Mathf.Sin(t * Mathf.PI * 6f) * waveAmp;
                pts.Add(new Vector3(frontX, y, uHalfH + offset + w));
            }
            for (int i = 0; i < sideSteps; i++)
            {
                float t = i / (float)sideSteps;
                float z = Mathf.Lerp(uHalfH, -uHalfH, t);
                float w = Mathf.Sin(t * Mathf.PI * 8f) * waveAmp;
                pts.Add(new Vector3(frontX, uHalfW + offset + w, z));
            }
            for (int i = 0; i < topSteps; i++)
            {
                float t = i / (float)topSteps;
                float y = Mathf.Lerp(uHalfW, -uHalfW, t);
                float w = Mathf.Sin(t * Mathf.PI * 6f) * waveAmp;
                pts.Add(new Vector3(frontX, y, -uHalfH - offset - w));
            }
            for (int i = 0; i < sideSteps; i++)
            {
                float t = i / (float)sideSteps;
                float z = Mathf.Lerp(-uHalfH, uHalfH, t);
                float w = Mathf.Sin(t * Mathf.PI * 8f) * waveAmp;
                pts.Add(new Vector3(frontX, -uHalfW - offset - w, z));
            }

            int n = pts.Count;
            Vector3[] verts = new Vector3[(n + 1) * 2];
            int[] tris = new int[n * 6];
            float halfThick = 0.0019f;

            for (int i = 0; i <= n; i++)
            {
                Vector3 prev = pts[(i - 1 + n) % n];
                Vector3 curr = pts[i % n];
                Vector3 next = pts[(i + 1) % n];
                Vector3 tan = next - prev;
                tan.x = 0f;
                if (tan.sqrMagnitude < 1e-8f)
                    tan = Vector3.up;
                tan.Normalize();
                Vector3 norm = new Vector3(0f, -tan.z, tan.y);

                verts[i * 2] = curr - norm * halfThick;
                verts[i * 2 + 1] = curr + norm * halfThick;
            }

            for (int i = 0; i < n; i++)
            {
                int v = i * 2;
                int tIdx = i * 6;
                tris[tIdx] = v;
                tris[tIdx + 1] = v + 2;
                tris[tIdx + 2] = v + 1;
                tris[tIdx + 3] = v + 1;
                tris[tIdx + 4] = v + 2;
                tris[tIdx + 5] = v + 3;
            }

            if (borderMesh != null)
                Destroy(borderMesh);

            borderMesh = new Mesh();
            borderMesh.SetVertices(verts);
            borderMesh.SetTriangles(tris, 0);
            borderMesh.RecalculateNormals();
            borderSize = extents;
            return borderMesh;
        }

        private static void CreateThemeEffects(GameObject bg)
        {
            if (themeShader == null)
                themeShader = Shader.Find("Universal Render Pipeline/Unlit");

            if (borderMat == null)
                borderMat = new Material(Shader.Find("Sprites/Default") ?? themeShader) { color = new Color32(34, 175, 58, 255) };

            if (lightMat == null)
            {
                lightMat = new Material(themeShader) { color = Color.white };
                if (lightMat.HasProperty("_BaseColor"))
                    lightMat.SetColor("_BaseColor", Color.white);
            }

            GameObject root = new GameObject("ThemeEffects");
            root.transform.SetParent(menu.transform, false);
            root.transform.localPosition = bg.transform.localPosition;
            root.transform.localScale = new Vector3(1f / 0.1f, 1f / 0.3f, 1f / 0.3825f);

            Vector3 bgScale = bg.transform.localScale;
            float uDepth = bgScale.x * 0.1f;
            float uHalfW = bgScale.y * 0.3f * 0.5f;
            float uHalfH = bgScale.z * 0.3825f * 0.5f;
            float frontX = uDepth * 0.5f + 0.0006f;

            GameObject borderObj = new GameObject("Border");
            borderObj.transform.SetParent(root.transform, false);
            borderObj.AddComponent<MeshFilter>().sharedMesh = CreateBorderMesh(uHalfW, uHalfH, frontX);
            borderObj.AddComponent<MeshRenderer>().sharedMaterial = borderMat;

            Color[] palette =
            {
                new Color(1f, 0.14f, 0.22f),
                new Color(0.15f, 1f, 0.38f),
                new Color(1f, 0.88f, 0.16f),
                new Color(0.16f, 0.90f, 1f),
                new Color(1f, 0.24f, 0.92f)
            };

            List<Vector3> lightPos = new List<Vector3>(24);
            List<float> lightAngles = new List<float>(24);
            float wireR = uHalfW + 0.003f;
            float wireT = uHalfH + 0.003f;

            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f;
                float y = Mathf.Lerp(-uHalfW * 0.84f, uHalfW * 0.84f, t);
                lightPos.Add(new Vector3(0f, y, wireT));
                lightAngles.Add((i % 2 == 0 ? 18f : -18f) + 45f);
                lightPos.Add(new Vector3(0f, -y, -wireT));
                lightAngles.Add((i % 2 == 0 ? -18f : 18f) + 45f);
            }
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f;
                float z = Mathf.Lerp(-uHalfH * 0.85f, uHalfH * 0.85f, t);
                lightPos.Add(new Vector3(0f, wireR, z));
                lightAngles.Add((i % 2 == 0 ? 16f : -16f) + 45f);
                lightPos.Add(new Vector3(0f, -wireR, -z));
                lightAngles.Add((i % 2 == 0 ? -16f : 16f) + 45f);
            }

            Renderer[] lightRenderers = new Renderer[lightPos.Count];
            Color[] lightColors = new Color[lightPos.Count];

            for (int i = 0; i < lightPos.Count; i++)
            {
                GameObject lightObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(lightObj.GetComponent<Collider>());
                lightObj.transform.SetParent(root.transform, false);
                lightObj.transform.localPosition = lightPos[i];
                lightObj.transform.localRotation = Quaternion.Euler(lightAngles[i], 0f, 0f);
                lightObj.transform.localScale = new Vector3(uDepth + 0.002f, 0.0068f, 0.0115f);
                Renderer r = lightObj.GetComponent<Renderer>();
                r.sharedMaterial = lightMat;
                lightRenderers[i] = r;
                lightColors[i] = palette[i % palette.Length];
            }

            if (snowMat == null)
                snowMat = new Material(Shader.Find("Sprites/Default") ?? themeShader) { mainTexture = CreateSnowTexture(), color = Color.white };

            const int snowCount = 26;
            Transform[] snowTransforms = new Transform[snowCount];
            Renderer[] snowRenderers = new Renderer[snowCount];
            float[] snowSpeeds = new float[snowCount];
            float[] snowPhases = new float[snowCount];
            float[] snowBaseY = new float[snowCount];
            float snowHalfW = Mathf.Max(0.02f, uHalfW - 0.018f);
            float snowTop = uHalfH - 0.014f;
            float snowBottom = -uHalfH + 0.014f;
            float snowX = uDepth * 0.5f + 0.0004f;

            for (int i = 0; i < snowCount; i++)
            {
                GameObject flake = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(flake.GetComponent<Collider>());
                flake.transform.SetParent(root.transform, false);
                float baseY = Random.Range(-snowHalfW, snowHalfW);
                float startZ = Mathf.Lerp(snowBottom, snowTop, (i + 0.5f) / snowCount);
                float sz = Random.Range(0.0045f, 0.0085f);
                flake.transform.localPosition = new Vector3(snowX, baseY, startZ);
                flake.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                flake.transform.localScale = new Vector3(sz, sz, 1f);
                Renderer fr = flake.GetComponent<Renderer>();
                fr.sharedMaterial = snowMat;
                snowTransforms[i] = flake.transform;
                snowRenderers[i] = fr;
                snowSpeeds[i] = Random.Range(0.045f, 0.095f);
                snowPhases[i] = Random.Range(0f, Mathf.PI * 2f);
                snowBaseY[i] = baseY;
            }

            ThemeEffects fx = root.AddComponent<ThemeEffects>();
            fx.lightRenderers = lightRenderers;
            fx.baseColors = lightColors;
            fx.snowTransforms = snowTransforms;
            fx.snowRenderers = snowRenderers;
            fx.snowSpeeds = snowSpeeds;
            fx.snowPhases = snowPhases;
            fx.snowBaseY = snowBaseY;
            fx.snowTop = snowTop;
            fx.snowBottom = snowBottom;
            fx.snowHalfW = snowHalfW;
            fx.snowX = snowX;
        }

        private static Vector3? recenterPosition;
        private static Quaternion? recenterRotation;
        private static Transform cmVcam1;

        public static void RecenterMenu()
        {
            bool isKeyboardCondition = Input.GetKey(KeyCode.Q) || (inTextInput && isKeyboardPc);
            if (clickGUI)
            {
                if (recenterPosition == null || Vector3.Distance(recenterPosition.Value, GorillaTagger.Instance.bodyCollider.transform.TransformPoint(new Vector3(0f, 0f, 1.5f))) > 1f)
                {
                    menu.transform.position = GorillaTagger.Instance.bodyCollider.transform.TransformPoint(new Vector3(0f, 0f, 1.5f));
                    menu.transform.position = new Vector3(menu.transform.position.x, GorillaTagger.Instance.headCollider.transform.position.y + 0.15f, menu.transform.position.z);
                    menu.transform.LookAt(GorillaTagger.Instance.bodyCollider.transform);
                    menu.transform.rotation = Quaternion.Euler(0f, menu.transform.eulerAngles.y + 180f, 0f);

                    recenterPosition = menu.transform.position;
                    recenterRotation = menu.transform.rotation;
                }

                menu.transform.position = clickGUI && !XRSettings.isDeviceActive ? Vector3.zero : recenterPosition.Value;
                menu.transform.rotation = clickGUI && !XRSettings.isDeviceActive ? Quaternion.identity : (recenterRotation ?? menu.transform.rotation);
            }
            else if (joystickMenu)
            {
                menu.transform.position = GorillaTagger.Instance.headCollider.transform.TransformPoint(joystickMenuPositions[joystickMenuPosition]);
                menu.transform.LookAt(GorillaTagger.Instance.headCollider.transform);
                Vector3 rotModify = menu.transform.rotation.eulerAngles;
                rotModify += new Vector3(-90f, 0f, -90f);
                menu.transform.rotation = Quaternion.Euler(rotModify);
            }
            else
            {
                if (!wristMenu)
                {
                    if (oneHand)
                    {
                        menu.transform.position = GorillaTagger.Instance.headCollider.transform.TransformPoint(new Vector3(0f, -0.1f, 0.5f));
                        menu.transform.LookAt(GorillaTagger.Instance.headCollider.transform);
                        Vector3 rotModify = menu.transform.rotation.eulerAngles;
                        rotModify += new Vector3(-90f, 0f, -90f);
                        menu.transform.rotation = Quaternion.Euler(rotModify);
                    }
                    else if (barkMenu && barkMenuOpen)
                    {
                        if (barkMenuGrabbed != null)
                        {
                            if (barkMenuGrabbed.Value)
                            {
                                menu.transform.position = GorillaTagger.Instance.leftHandTransform.position;
                                menu.transform.rotation = GorillaTagger.Instance.leftHandTransform.rotation;
                            }
                            else
                            {
                                menu.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                                Vector3 rotation = GorillaTagger.Instance.rightHandTransform.rotation.eulerAngles;
                                rotation += new Vector3(0f, 0f, 180f);
                                menu.transform.rotation = Quaternion.Euler(rotation);
                            }
                        } else
                        {
                            menu.transform.position = GorillaTagger.Instance.bodyCollider.transform.TransformPoint(new Vector3(0f, 0f, 0.5f));
                            menu.transform.position = new Vector3(menu.transform.position.x, GorillaTagger.Instance.headCollider.transform.position.y, menu.transform.position.z);
                            menu.transform.LookAt(GorillaTagger.Instance.bodyCollider.transform);
                            menu.transform.rotation = Quaternion.Euler(0f, menu.transform.eulerAngles.y, 0f);
                            Vector3 rotModify = menu.transform.rotation.eulerAngles;
                            rotModify += new Vector3(-90f, 0f, -90f);
                            menu.transform.rotation = Quaternion.Euler(rotModify);
                        }
                    } else
                    {
                        if (rightHand || (bothHands && ControllerInputPoller.instance.rightControllerSecondaryButton))
                        {
                            menu.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                            Vector3 rotation = GorillaTagger.Instance.rightHandTransform.rotation.eulerAngles;
                            rotation += new Vector3(0f, 0f, 180f);
                            menu.transform.rotation = Quaternion.Euler(rotation);
                        }
                        else
                        {
                            menu.transform.position = GorillaTagger.Instance.leftHandTransform.position;
                            menu.transform.rotation = GorillaTagger.Instance.leftHandTransform.rotation;
                        }
                        if (flipMenu)
                        {
                            Vector3 rotation = menu.transform.rotation.eulerAngles;
                            rotation += new Vector3(0f, 0f, 180f);
                            menu.transform.rotation = Quaternion.Euler(rotation);
                        }
                    }
                }
                else
                {
                    menu.transform.localPosition = Vector3.zero;
                    menu.transform.localRotation = Quaternion.identity;
                    menu.transform.position = rightHand
                        ? GorillaTagger.Instance.rightHandTransform.position + new Vector3(0f, 0.3f, 0f)
                        : GorillaTagger.Instance.leftHandTransform.position + new Vector3(0f, 0.3f, 0f);

                    menu.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
                    Vector3 rotModify = menu.transform.rotation.eulerAngles;
                    rotModify += new Vector3(-90f, 0f, -90f);
                    menu.transform.rotation = Quaternion.Euler(rotModify);
                }
            }
            if (inTextInput && !isKeyboardPc && !clickGUI)
            {
                menu.transform.position = menuSpawnPosition.transform.position;
                menu.transform.rotation = menuSpawnPosition.transform.rotation;
                Vector3 rotModify = menu.transform.rotation.eulerAngles;
                rotModify += new Vector3(-90f, 90f, -90f);
                menu.transform.rotation = Quaternion.Euler(rotModify);
            }
            if (isKeyboardCondition)
            {
                if (cmVcam1 == null)
                    cmVcam1 = GetObject("Shoulder Camera").transform.Find("CM vcam1");
                cmVcam1.gameObject.SetActive(false);
                if (TPC != null)
                {
                    isOnPC = true;

                    if (!XRSettings.isDeviceActive)
                        PrivateUIRoom.instance.ToggleLevelVisibility(true);

                    if (joystickMenu)
                        Toggle("Joystick Menu");

                    if (watchMenu)
                        Toggle("Watch Menu");

                    if (physicalMenu)
                        Toggle("Physical Menu");

                    Vector3[] pcPositions = {
                        new Vector3(10f, 10f, 10f),
                        new Vector3(10f, 10f, 10f),
                        new Vector3(-67.9299f, 11.9144f, -84.2019f),
                        new Vector3(-63f, 3.634f, -65f),
                        VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.forward * 1.2f,
                        TPC?.transform.position ?? GorillaTagger.Instance.headCollider.transform.position
                    };

                    TPC.transform.position = pcPositions[pcbg];
                    if (pcbg != 4 && pcbg != 5)
                        TPC.transform.rotation = Quaternion.identity;

                    if (pcbg == 0)
                    {
                        if (pcBackground == null)
                        {
                            pcBackground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            pcBackground.transform.localScale = new Vector3(10f, 10f, 0.01f);
                            pcBackground.transform.transform.position = TPC.transform.position + TPC.transform.forward;

                            Destroy(pcBackground.GetComponent<Collider>());
                        }

                        Color realcolor = backgroundColor.GetCurrentColor();
                        pcBackground.GetComponent<Renderer>().material.color = new Color32((byte)(realcolor.r * 50), (byte)(realcolor.g * 50), (byte)(realcolor.b * 50), 255);
                    }
                    else
                        DestroyPCBackground();

                    menu.transform.parent = TPC.transform;
                    menu.transform.position = TPC.transform.position + TPC.transform.forward * 0.5f;
                    menu.transform.rotation = clickGUI && !XRSettings.isDeviceActive ? Quaternion.identity : TPC.transform.rotation * Quaternion.Euler(-90f, 90f, 0f);

                    if (Mouse.current != null)
                    {
                        if (reference == null)
                            CreateReference();

                        if (Mouse.current.leftButton.isPressed && !isMouseDown)
                        {
                            PressFromScreenPoint(Mouse.current.position.ReadValue());
                        }
                        else if (reference != null)
                            reference.transform.position = new Vector3(999f, -999f, -999f);

                        isMouseDown = Mouse.current.leftButton.isPressed;
                    }
                }
            } else
                isOnPC = false;

            if (physicalMenu)
            {
                if (physicalOpenPosition == Vector3.zero)
                {
                    physicalOpenPosition = menu.transform.position;
                    physicalOpenRotation = menu.transform.rotation;
                }

                menu.transform.position = physicalOpenPosition;
                menu.transform.rotation = physicalOpenRotation;
            }

            if (smoothMenuPosition)
            {
                smoothTargetPosition = smoothTargetPosition == Vector3.zero ? menu.transform.position : Vector3.Lerp(smoothTargetPosition, menu.transform.position, Time.deltaTime * 10f);

                menu.transform.position = smoothTargetPosition;
            }

            if (!smoothMenuRotation) return;
            smoothTargetRotation = smoothTargetRotation == Quaternion.identity ? menu.transform.rotation : Quaternion.Lerp(smoothTargetRotation, menu.transform.rotation, Time.deltaTime * 10f);

            menu.transform.rotation = smoothTargetRotation;
        }

        private static void DestroyPCBackground()
        {
            if (pcBackground == null)
                return;

            Destroy(pcBackground);
            pcBackground = null;
        }

        private static void PressFromScreenPoint(Vector2 screenPoint)
        {
            Camera clickCamera = TPC != null ? TPC : Camera.main;
            if (clickCamera == null || menu == null)
                return;

            Physics.SyncTransforms();
            Ray ray = clickCamera.ScreenPointToRay(screenPoint);
            RaycastHit[] hits = Physics.RaycastAll(ray, 512f, ~0, QueryTriggerInteraction.Collide);

            ButtonCollider clickedButton = null;
            float nearestButtonDistance = float.MaxValue;
            foreach (RaycastHit hit in hits)
            {
                if (hit.transform.TryGetComponent<RebornSlider>(out var slider))
                {
                    slider.StartMouse(clickCamera);
                    return;
                }
                ButtonCollider candidate = hit.transform.GetComponent<ButtonCollider>()
                    ?? hit.transform.GetComponentInParent<ButtonCollider>();
                if (candidate != null && hit.distance < nearestButtonDistance)
                {
                    clickedButton = candidate;
                    nearestButtonDistance = hit.distance;
                }
            }

            clickedButton?.PressFromMouse();
        }

        private static void ProcessFirstPersonMouseClick()
        {
            if (!FirstPersonMouseMode || menu == null || Mouse.current == null)
                return;

            bool mousePressed = Mouse.current.leftButton.isPressed;
            if (mousePressed && !isMouseDown)
                PressFromScreenPoint(Mouse.current.position.ReadValue());

            isMouseDown = Mouse.current.leftButton.isPressed;
        }

        private static Material musicCoverMat;
        private static int menuOpenCount;

        public static event Action OnMenuOpened;
        public static void OpenMenu()
        {
            try
            {
                OnMenuOpened?.Invoke();
            } catch { }
            
            if (dynamicSounds)
                Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/open.ogg", "Audio/Menu/open.ogg"), buttonClickVolume / 10f);

            CreateMenu();

            if (dynamicAnimations)
            {
                CoroutineManager.instance.StartCoroutine(GrowCoroutine());
            }

            if (particleSpawnEffect)
            {
                for (int i = 0; i < 25; i++)
                {
                    GameObject Particle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Particle.transform.position = menu.transform.position;
                    Particle.transform.localScale = Vector3.one * (0.025f * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f));
                    Particle.AddComponent<CustomParticle>();
                    Destroy(Particle.GetComponent<Collider>());
                }
            }

            menuOpenCount++;
            if (menuOpenCount == 100)
                AchievementManager.UnlockAchievement(new AchievementManager.Achievement
                {
                    name = "Persistent",
                    description = "Open the menu 100 times.",
                    icon = "Images/Achievements/persistent.png"

                });

            if (MenuWantsCursor || (menu == null && Input.GetKey(KeyCode.Q)))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                cursorFreedByMenu = true;

                if (!desktopHintShown)
                {
                    desktopHintShown = true;
                    NotificationManager.SendNotification("<color=grey>[</color><color=white>INFO</color><color=grey>]</color> Desktop mode: hold Q to open the menu, click buttons with the mouse.", 10000);
                }
            }

            if (joystickMenu) return;
            if (reference == null)
                CreateReference();
        }

        public static event Action OnMenuClosed;
        public static void CloseMenu()
        {
            try
            {
                OnMenuClosed?.Invoke();
            } catch { }

            if (cursorFreedByMenu)
            {
                // Hand the cursor back to the game
                cursorFreedByMenu = false;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            GetObject("Shoulder Camera").transform.Find("CM vcam1").gameObject.SetActive(true);
            if (dynamicSounds)
                Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/close.ogg", "Audio/Menu/close.ogg"), buttonClickVolume / 10f);

            try
            {
                if ((isOnPC || keyboardWithToggleButton || isKeyboardPc) && TPC != null && TPC.transform.parent.gameObject.name.Contains("CameraTablet"))
                {
                    isOnPC = false;
                    TPC.transform.position = TPC.transform.parent.position;
                    TPC.transform.rotation = TPC.transform.parent.rotation;
                }
            }
            catch { }

            promptVideoPlayer?.Stop();

            smoothTargetPosition = Vector3.zero;
            smoothTargetRotation = Quaternion.identity;

            recenterPosition = null;

            if (!dynamicAnimations || explodeMenu)
            {
                if (!dropOnRemove)
                {
                    Destroy(menu);
                    menu = null;

                    Destroy(reference);
                    reference = null;

                    return;
                }

                if (explodeMenu)
                {
                    try
                    {
                        if (dynamicSounds)
                            Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/explosion.ogg", "Audio/Menu/explosion.ogg"), buttonClickVolume / 10f);

                        foreach (GameObject gameObject in menu.transform.Children().Select(transform => transform.gameObject))
                        {
                            gameObject.transform.SetParent(null, true);
                            Rigidbody comp = gameObject.GetOrAddComponent<Rigidbody>();

                            if (zeroGravityMenu)
                                comp.useGravity = false;

                            if (menuCollisions)
                            {
                                GameObject collision = new GameObject("Collision");
                                collision.transform.SetParent(gameObject.transform, false);
                                collision.layer = 3;
                                collision.AddComponent<BoxCollider>();
                            }

                            comp.linearVelocity = RandomVector3(5f);
                            comp.angularVelocity = RandomVector3(50f);

                            Destroy(gameObject, 5f);
                        }
                    } catch { }
                } else
                {
                    try
                    {
                        Rigidbody comp = menu.GetOrAddComponent<Rigidbody>();

                        if (zeroGravityMenu)
                            comp.useGravity = false;

                        if (menuCollisions)
                        {
                            GameObject collision = new GameObject("Collision");
                            collision.transform.SetParent(menuBackground.transform, false);
                            collision.layer = 3;
                            collision.AddComponent<BoxCollider>();
                        }

                        if (rightHand || (bothHands && openedwithright))
                        {
                            comp.linearVelocity = GTPlayer.Instance.RightHand.velocityTracker.GetAverageVelocity(true, 0);
                            comp.angularVelocity = GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/RightHand Controller").GetOrAddComponent<GorillaVelocityEstimator>().angularVelocity;
                        }
                        else
                        {
                            comp.linearVelocity = GTPlayer.Instance.LeftHand.velocityTracker.GetAverageVelocity(true, 0);
                            comp.angularVelocity = GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/LeftHand Controller").GetOrAddComponent<GorillaVelocityEstimator>().angularVelocity;
                        }

                        if (annoyingMode)
                        {
                            comp.linearVelocity = RandomVector3(5f);
                            comp.angularVelocity = RandomVector3(50f);
                        }
                    }
                    catch { }

                    if (menuTrail)
                    {
                        try
                        {
                            TrailRenderer trail = menu.AddComponent<TrailRenderer>();

                            trail.startColor = backgroundColor.GetColor(0);
                            trail.endColor = backgroundColor.GetColor(1);
                            trail.startWidth = 0.025f;
                            trail.endWidth = 0f;
                            trail.minVertexDistance = 0.05f;

                            if (smoothLines)
                            {
                                trail.numCapVertices = 10;
                                trail.numCornerVertices = 5;
                            }

                            trail.material.shader = Shader.Find("Sprites/Default");
                            trail.time = 2f;
                        }
                        catch { }
                    }
                }


                Destroy(menu, 5f);
                menu = null;

                Destroy(reference);
                reference = null;
            }
            else
            {
                CoroutineManager.instance.StartCoroutine(ShrinkCoroutine());

                Destroy(reference);
                reference = null;
            }
        }

        private static void AddPageButtons()
        {
            ExtGradient Gradient = buttonColors[swapButtonColors ? 1 : 0];

            if (Buttons.CurrentCategoryName != "Music Player")
            switch (pageButtonType == 3 || pageButtonType == 4 ? 1 : pageButtonType)
            {
                case 1:
                    CreatePageButtonPair(
                        "PreviousPage", "NextPage",
                        new Vector3(0.09f, thinMenu ? 0.9f : 1.3f, ButtonDistance * 0.8f),
                        new Vector3(0.56f, 0f, 0.28f - ButtonDistance * (buttonOffset - 2)),
                        new Vector3(0.56f, 0f, 0.28f - ButtonDistance * (buttonOffset - 1)),
                        new Vector3(0.064f, 0f, 0.109f - ButtonDistance * (buttonOffset - 2) / 2.55f),
                        new Vector3(0.064f, 0f, 0.109f - ButtonDistance * (buttonOffset - 1) / 2.55f),
                        Gradient
                    );
                    break;

                case 2:
                    CreatePageButtonPair(
                        "PreviousPage", "NextPage",
                        new Vector3(0.09f, 0.2f, 0.9f),
                        new Vector3(0.56f, thinMenu ? 0.65f : 0.9f, 0f),
                        new Vector3(0.56f, thinMenu ? -0.65f : -0.9f, 0f),
                        new Vector3(0.064f, thinMenu ? 0.195f : 0.267f, 0f),
                        new Vector3(0.064f, thinMenu ? -0.195f : -0.267f, 0f),
                        Gradient
                    );
                    break;

                case 5:
                    CreatePageButtonPair(
                        "PreviousPage", "NextPage",
                        new Vector3(0.09f, hidetitle ? 0.1f : 0.3f, 0.05f),
                        new Vector3(0.56f, (thinMenu ? 0.299f : 0.499f) + (hidetitle ? 0.1f : 0f), 0.355f + (hidetitle ? 0.1f : 0f)),
                        new Vector3(0.56f, (thinMenu ? -0.299f : -0.499f) - (hidetitle ? 0.1f : 0f), 0.355f + (hidetitle ? 0.1f : 0f)),
                        new Vector3(0.064f, (thinMenu ? 0.09f : 0.15f) + (hidetitle ? 0.035f : 0f), 0.135f + (hidetitle ? 0.0375f : 0f)),
                        new Vector3(0.064f, (thinMenu ? -0.09f : -0.15f) - (hidetitle ? 0.035f : 0f), 0.135f + (hidetitle ? 0.0375f : 0f)),
                        Gradient
                    );
                    break;

                case 6:
                    CreatePageButtonPair(
                        "PreviousPage", "NextPage",
                        new Vector3(0.09f, 0.102f, 0.08f),
                        new Vector3(0.56f, thinMenu ? 0.450f : 0.7f, -0.58f),
                        new Vector3(0.56f, thinMenu ? 0.450f : 0.7f, -0.58f) - new Vector3(0f, 0.16f, 0f),
                        new Vector3(0.064f, thinMenu ? 0.35f / 2.6f : 0.54444444444f / 2.6f, -0.58f / 2.7f),
                        new Vector3(0.064f, thinMenu ? 0.35f / 2.6f : 0.54444444444f / 2.6f, -0.58f / 2.7f) - new Vector3(0f, 0.0475f, 0f),
                        Gradient,
                        new Vector2(0.03f, 0.03f)
                    );
                    break;
            }

        }

        private static void StyleNoticeAction(GameObject button, bool accept)
        {
            Color panel = backgroundColor.GetCurrentColor();
            bool light = panel.grayscale > .48f;
            Color face = accept
                ? (light ? new Color32(26, 83, 42, 255) : new Color32(49, 116, 66, 255))
                : (light ? new Color32(134, 32, 40, 255) : new Color32(164, 49, 50, 255));
            if (Mathf.Abs(face.r - panel.r) + Mathf.Abs(face.g - panel.g) + Mathf.Abs(face.b - panel.b) < .38f)
                face = accept ? new Color32(149, 206, 135, 255) : new Color32(255, 156, 145, 255);
            if (joystickMenu && joystickButtonSelected != (accept ? 0 : 1))
                face = Color.Lerp(face, Color.black, .38f);
            button.AddComponent<ColorChanger>().colors = new ExtGradient { colors = ExtGradient.GetSolidGradient(face) };
        }

        private static void RenderPrompt()
        {
            TextMeshPro promptText = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<TextMeshPro>();
            promptText.font = activeFont;
            promptText.text = CurrentPrompt.Message;

            string promptImageUrl = ExtractPromptImage(CurrentPrompt.Message);
            if (promptImageUrl != null)
                promptText.text = promptText.text.Replace($"<{promptImageUrl}>", "");

            if (!NoticePending) promptText.text = FollowMenuSettings(promptText.text, true);

            promptText.fontSize = 1;
            promptText.lineSpacing = 0.8f;
            promptText.AddComponent<UIColorChanger>().colors = textColors[0];

            promptText.richText = true;
            promptText.fontStyle = activeFontStyle;
            promptText.alignment = TextAlignmentOptions.Center;
            promptText.enableAutoSizing = true;
            promptText.fontSizeMin = 0;
            RectTransform component = promptText.GetComponent<RectTransform>();
            component.sizeDelta = new Vector2(0.24f, CurrentPrompt.IsText ? 0.1f : 0.2f);

            component.localPosition = new Vector3(0.06f, 0f, CurrentPrompt.IsText ? -0.025f : 0f);
            component.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            if (promptImageUrl != null)
            {
                string fileName = promptImageUrl.Split("/")[^1];
                string fileExtension = GetFileExtension(fileName);

                Image promptImage = new GameObject
                {
                    transform =
                    {
                        parent = canvasObj.transform
                    }
                }.AddComponent<Image>();

                component.sizeDelta = new Vector2(component.sizeDelta.x, 0.03f);
                component.localPosition = new Vector3(0.06f, 0f, 0.1f);

                if (promptMat == null)
                    promptMat = new Material(promptImage.material);

                promptImage.material = promptMat;

                RectTransform imageTransform = promptImage.GetComponent<RectTransform>();
                imageTransform.localPosition = Vector3.zero;
                imageTransform.sizeDelta = new Vector2(.2f, .2f);

                imageTransform.localPosition = new Vector3(0.06f, 0f, promptText.text.IsNullOrEmpty() ? 0f : -0.03f);
                imageTransform.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

                FollowMenuSettings(promptImage);

                switch (fileExtension)
                {
                    case "png":
                    case "jpg":
                        {
                            promptImage.material.SetTexture("_MainTex", LoadTextureFromURL(promptImageUrl, fileName));
                            promptImage.material.color = Color.white;
                        }
                        break;
                    case "mp4":
                    case "webm":
                    case "mov":
                        {
                            promptVideoPlayer = new GameObject("iiMenu_PromptVideoPlayer").AddComponent<VideoPlayer>();
                            promptVideoPlayer.playOnAwake = true;
                            promptVideoPlayer.isLooping = true;
                            promptVideoPlayer.url = promptImageUrl;

                            RenderTexture rt = new RenderTexture(192, 144, 0);
                            rt.Create();

                            promptVideoPlayer.targetTexture = rt;

                            promptImage.material = promptMat;
                            promptImage.material.color = Color.white;
                            promptImage.material.SetTexture("_MainTex", rt);
                        }
                        break;
                    case "mat":
                        {
                            promptImage.material = promptMaterial;
                            break;
                        }
                }
            }

            if (NoticePending)
            {
                promptText.font = AgencyFB ? AgencyFB : activeFont;
                promptText.fontStyle = FontStyles.Normal;
                promptText.lineSpacing = 0;
                promptText.fontSizeMin = .05f;
                promptText.fontSizeMax = noticeStage == 0 ? .24f : .55f;
                component.sizeDelta = new Vector2(.274f, .307f);
                component.localPosition = new Vector3(.06f, 0f, .018f);
            }
            else FollowMenuSettings(promptText);

            joystickButtonSelected %= 2;

            {
                GameObject button = GameObject.CreatePrimitive(PrimitiveType.Cube);

                    button.layer = 2;

                button.GetComponent<BoxCollider>().isTrigger = true;
                button.transform.parent = menu.transform;
                button.transform.rotation = Quaternion.identity;
                button.transform.localScale = new Vector3(0.09f, CurrentPrompt.DeclineText == null ? 0.9f : 0.4375f, 0.08f);
                button.transform.localPosition = new Vector3(0.56f, CurrentPrompt.DeclineText == null ? 0f : 0.2375f, -0.43f);

                button.AddComponent<ButtonCollider>().relatedText = "Accept Prompt";

                if (NoticePending) StyleNoticeAction(button, true);
                else if (lastClickedName != "Accept Prompt")
                {
                    ColorChanger colorChanger = button.AddComponent<ColorChanger>();
                    colorChanger.colors = buttonColors[0];

                    if (joystickMenu && joystickButtonSelected == 0)
                    {
                        joystickSelectedButton = "Accept Prompt";

                        ExtGradient gradient = colorChanger.colors.Clone();
                        gradient.SetColor(0, Color.red);

                        colorChanger.colors = gradient;
                    }
                }
                else
                    CoroutineManager.instance.StartCoroutine(ButtonClick(0, button.GetComponent<Renderer>()));

                TextMeshPro text = new GameObject { transform = { parent = canvasObj.transform } }.AddComponent<TextMeshPro>();
                text.font = activeFont;
                text.fontStyle = activeFontStyle;
                text.text = NoticePending ? "Accept" : FollowMenuSettings(CurrentPrompt.AcceptText, true);
                text.fontSize = 1;
                text.alignment = TextAlignmentOptions.Center;
                text.enableAutoSizing = true;
                text.fontSizeMin = 0;

                if (NoticePending) text.color = button.GetComponent<ColorChanger>().colors.GetColor(0).grayscale > .48f ? Color.black : Color.white;
                else text.AddComponent<UIColorChanger>().colors = textColors[1];

                RectTransform textRect = text.GetComponent<RectTransform>();
                textRect.sizeDelta = new Vector2(0.2f, 0.03f);

                if (arrowType == 11)
                    textRect.sizeDelta = new Vector2(textRect.sizeDelta.x, textRect.sizeDelta.y * 6f);

                if (NoAutoSizeText)
                    textRect.sizeDelta = new Vector2(9f, 0.015f);

                textRect.localPosition = new Vector3(0.064f, CurrentPrompt.DeclineText != null ? 0.075f : 0f, -0.16f);
                textRect.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

                if (NoticePending)
                {
                    text.font = promptText.font;
                    text.fontStyle = FontStyles.Bold;
                    text.fontSizeMax = .2f;
                    textRect.sizeDelta = new Vector2(CurrentPrompt.DeclineText == null ? .25f : .12f, .029f);
                }
                else FollowMenuSettings(text);
                if (!NoticePending) FollowMenuSettings(button);
                else if (shouldRound) RoundMenuObject(button);
            }

            if (CurrentPrompt.DeclineText == null) return;
            {
                GameObject button = GameObject.CreatePrimitive(PrimitiveType.Cube);

                    button.layer = 2;

                button.GetComponent<BoxCollider>().isTrigger = true;
                button.transform.parent = menu.transform;
                button.transform.rotation = Quaternion.identity;
                button.transform.localScale = new Vector3(0.09f, 0.4375f, 0.08f);
                button.transform.localPosition = new Vector3(0.56f, -0.2375f, -0.43f);

                button.AddComponent<ButtonCollider>().relatedText = "Decline Prompt";

                if (NoticePending) StyleNoticeAction(button, false);
                else if (lastClickedName != "Decline Prompt")
                {
                    ColorChanger colorChanger = button.AddComponent<ColorChanger>();
                    colorChanger.colors = buttonColors[0];

                    if (joystickMenu && joystickButtonSelected == 1)
                    {
                        joystickSelectedButton = "Decline Prompt";

                        ExtGradient gradient = colorChanger.colors.Clone();
                        gradient.SetColor(0, Color.red);

                        colorChanger.colors = gradient;
                    }
                }
                else
                    CoroutineManager.instance.StartCoroutine(ButtonClick(1, button.GetComponent<Renderer>()));

                TextMeshPro text = new GameObject { transform = { parent = canvasObj.transform } }.AddComponent<TextMeshPro>();
                text.font = activeFont;
                text.fontStyle = activeFontStyle;
                text.text = NoticePending ? CurrentPrompt.DeclineText : FollowMenuSettings(CurrentPrompt.DeclineText, true);
                text.fontSize = 1;
                text.alignment = TextAlignmentOptions.Center;
                text.enableAutoSizing = true;
                text.fontSizeMin = 0;

                if (NoticePending) text.color = button.GetComponent<ColorChanger>().colors.GetColor(0).grayscale > .48f ? Color.black : Color.white;
                else text.AddComponent<UIColorChanger>().colors = textColors[1];

                RectTransform textRect = text.GetComponent<RectTransform>();
                textRect.sizeDelta = new Vector2(0.2f, 0.03f);

                if (arrowType == 11)
                    textRect.sizeDelta = new Vector2(textRect.sizeDelta.x, textRect.sizeDelta.y * 6f);

                if (NoAutoSizeText)
                    textRect.sizeDelta = new Vector2(9f, 0.015f);

                textRect.localPosition = new Vector3(0.064f, -0.075f, -0.16f);
                textRect.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

                if (NoticePending)
                {
                    text.font = promptText.font;
                    text.fontStyle = FontStyles.Bold;
                    text.fontSizeMax = .2f;
                    textRect.sizeDelta = new Vector2(.12f, .029f);
                }
                else FollowMenuSettings(text);
                if (!NoticePending) FollowMenuSettings(button);
                else if (shouldRound) RoundMenuObject(button);
            }
        }

        private static void CreatePageButtonPair(string prevButtonName, string nextButtonName, Vector3 buttonScale, Vector3 prevButtonPos, Vector3 nextButtonPos, Vector3 prevTextPos, Vector3 nextTextPos, ExtGradient color, Vector2? textSize = null)
        {
            bool canTurnPage = LastPage > 0;

            AdvancedAddButton(prevButtonName, buttonScale, prevButtonPos, prevTextPos, color, textSize, 0, canTurnPage);
            AdvancedAddButton(nextButtonName, buttonScale, nextButtonPos, nextTextPos, color, textSize, 1, canTurnPage);
        }

        private static ExtGradient DimGradient(ExtGradient source)
        {
            GradientColorKey[] keys = new GradientColorKey[source.colors.Length];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = new GradientColorKey(DarkenColor(source.colors[i].color, 0.45f), source.colors[i].time);

            return new ExtGradient { colors = keys };
        }

        public static string ExtractPromptImage(string input)
        {
            if (string.IsNullOrEmpty(input))
                return null;

            var match = Regex.Match(input, @"<(?<url>https?://[^>]+)>");
            return match.Success ? match.Groups["url"].Value : null;
        }

        private static GameObject AdvancedAddButton(string buttonName, Vector3 scale, Vector3 position, Vector3 textPosition, ExtGradient color, Vector2? textSize, int arrowIndex, bool interactable = true)
        {
            var slot = layout == null ? null : (arrowIndex == 0 ? layout.Previous : layout.Next).Show();
            GameObject button = slot?.Face ?? GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (slot == null)
            {
                button.layer = 2;
                button.GetComponent<BoxCollider>().isTrigger = true;
                button.transform.parent = menu.transform;
                button.transform.rotation = Quaternion.identity;
                button.transform.localScale = scale;
                button.transform.localPosition = position;
            }

            ButtonCollider buttonCollider = (slot?.Root ?? button).AddComponent<ButtonCollider>();
            buttonCollider.relatedText = buttonName;
            buttonCollider.interactable = interactable;

            if (lastClickedName != buttonName)
            {
                ColorChanger colorChanger = button.AddComponent<ColorChanger>();
                colorChanger.colors = interactable ? color : DimGradient(color);
            }
            else
                CoroutineManager.instance.StartCoroutine(ButtonClick(-99, button.GetComponent<Renderer>()));

            TextMeshPro text = slot?.Label ?? new GameObject { transform = { parent = canvasObj.transform } }.AddComponent<TextMeshPro>();
            text.font = activeFont;
            text.text = arrowTypes[arrowType][arrowIndex];
            text.fontSize = 1;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0;
            text.spriteAsset = ButtonSpriteSheet;

            text.AddComponent<UIColorChanger>().colors = interactable ? textColors[1] : DimGradient(textColors[1]);

            RectTransform textRect = text.GetComponent<RectTransform>();
            textRect.sizeDelta = textSize ?? new Vector2(0.2f, 0.03f);

            if (arrowType == 11)
                textRect.sizeDelta = new Vector2(textRect.sizeDelta.x, textRect.sizeDelta.y * 6f);

            if (NoAutoSizeText)
                textRect.sizeDelta = new Vector2(9f, 0.015f);

            if (slot == null)
            {
                textRect.localPosition = textPosition;
                textRect.rotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));
            }

            FollowMenuSettings(text);
            FollowMenuSettings(button, !swapButtonColors);

            return button;
        }

        /// Applies or removes an outline effect to the specified menu object, adjusting its appearance based on the
        /// provided state.
        /// <remarks>If the specified object is not a direct child of the menu, the outline effect is
        /// applied using a general method. For menu child objects, a new primitive is created and styled to visually
        /// represent the outline. The appearance of the outline may vary depending on the value of shouldBeEnabled and
        /// the configuration of the menu. This method does not modify the original object's geometry or
        /// components.</remarks>
        /// <param name="toOut">The GameObject to which the outline effect will be applied or removed. Must not be null.</param>
        /// <param name="shouldBeEnabled">A value indicating whether the outline effect should be enabled (<see langword="true"/>) or removed (<see
        /// langword="false"/>).</param>
        public static void OutlineMenuObject(GameObject toOut, bool shouldBeEnabled)
        {
            if (toOut.transform.parent != menu?.transform)
            {
                OutlineObject(toOut, shouldBeEnabled);
                return;
            }

            GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);

            Destroy(gameObject.GetComponent<BoxCollider>());
            gameObject.transform.parent = menu.transform;
            gameObject.transform.rotation = Quaternion.identity;
            gameObject.transform.localPosition = toOut.transform.localPosition;
            gameObject.transform.localScale = toOut.transform.localScale + new Vector3(-0.01f, 0.01f, 0.0075f);

            ColorChanger colorChanger = gameObject.AddComponent<ColorChanger>();
            colorChanger.colors = buttonColors[shouldBeEnabled ? 1 : 0];

            if (shouldRound)
                RoundMenuObject(gameObject, 0.024f);
        }

        /// Creates an outline effect around the specified GameObject to visually indicate its enabled or disabled
        /// state.
        /// <remarks>The outline is created as a separate GameObject, matching the position, rotation, and
        /// scale of the target object. The outline color reflects the enabled or disabled state as determined by the
        /// application's color settings. This method does not modify the original GameObject.</remarks>
        /// <param name="toOut">The GameObject to outline. Cannot be null.</param>
        /// <param name="shouldBeEnabled">A value indicating whether the outline should represent the enabled (<see langword="true"/>) or disabled
        /// (<see langword="false"/>) state.</param>
        public static void OutlineObject(GameObject toOut, bool shouldBeEnabled)
        {
            GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);

            Destroy(gameObject.GetComponent<BoxCollider>());
            gameObject.transform.parent = toOut.transform.parent;
            gameObject.transform.parent = toOut.transform.parent;
            gameObject.transform.rotation = toOut.transform.rotation;
            gameObject.transform.localPosition = toOut.transform.localPosition;
            gameObject.transform.localScale = toOut.transform.localScale + new Vector3(0.005f, 0.005f, -0.001f);

            ColorChanger colorChanger = gameObject.AddComponent<ColorChanger>();
            colorChanger.colors = buttonColors[shouldBeEnabled ? 1 : 0];
        }

        /// Adds a black outline effect to the specified UI canvas object.
        /// <remarks>This method adds a Unity UI Outline component to the target object's GameObject,
        /// configuring it with a thin black outline. If the object already has an Outline component, an additional one
        /// will be added, which may result in multiple outlines. The outline uses the graphic's alpha
        /// channel.</remarks>
        /// <param name="canvasObject">The UI element to which the outline effect will be applied. Must not be null.</param>
        public static void OutlineCanvasObject(MaskableGraphic canvasObject)
        {
            // Creds: libyyyreal for optimization tech
            Outline outline = canvasObject.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(0.001f, 0.001f);
            outline.useGraphicAlpha = true;
        }

        /// Replaces a menu object's appearance with a rounded version by constructing beveled edges and rounded corners
        /// around the specified GameObject.
        /// <remarks>If the specified GameObject is not a direct child of the menu, only a basic rounding
        /// operation is performed. When applied to a menu child, the method disables the original renderer and
        /// constructs new primitives to visually represent a rounded, beveled menu item. The method also ensures that
        /// color and transparency settings are preserved by copying relevant components.</remarks>
        /// <param name="toRound">The GameObject to be visually rounded. Must be a child of the menu GameObject to receive the full rounded
        /// treatment; otherwise, a standard rounding is applied.</param>
        /// <param name="Bevel">The width of the bevel applied to the edges and corners, in Unity units. Must be a positive value. The
        /// default is 0.02.</param>
        public static void RoundMenuObject(GameObject toRound, float Bevel = 0.02f)
        {
            if (toRound.transform.parent != menu?.transform)
            {
                RoundObject(toRound, Bevel);
                return;
            }

            Renderer ToRoundRenderer = toRound.GetComponent<Renderer>();
            GameObject BaseA = GameObject.CreatePrimitive(PrimitiveType.Cube);
            BaseA.GetComponent<Renderer>().enabled = ToRoundRenderer.enabled;
            Destroy(BaseA.GetComponent<Collider>());

            BaseA.transform.parent = menu.transform;
            BaseA.transform.rotation = Quaternion.identity;
            BaseA.transform.localPosition = toRound.transform.localPosition;
            BaseA.transform.localScale = toRound.transform.localScale + new Vector3(0f, Bevel * -2.55f, 0f);

            GameObject BaseB = GameObject.CreatePrimitive(PrimitiveType.Cube);
            BaseB.GetComponent<Renderer>().enabled = ToRoundRenderer.enabled;
            Destroy(BaseB.GetComponent<Collider>());

            BaseB.transform.parent = menu.transform;
            BaseB.transform.rotation = Quaternion.identity;
            BaseB.transform.localPosition = toRound.transform.localPosition;
            BaseB.transform.localScale = toRound.transform.localScale + new Vector3(0f, 0f, -Bevel * 2f);

            GameObject RoundCornerA = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            RoundCornerA.GetComponent<Renderer>().enabled = ToRoundRenderer.enabled;
            Destroy(RoundCornerA.GetComponent<Collider>());

            RoundCornerA.transform.parent = menu.transform;
            RoundCornerA.transform.rotation = Quaternion.identity * Quaternion.Euler(0f, 0f, 90f);

            RoundCornerA.transform.localPosition = toRound.transform.localPosition + new Vector3(0f, toRound.transform.localScale.y / 2f - Bevel * 1.275f, toRound.transform.localScale.z / 2f - Bevel);
            RoundCornerA.transform.localScale = new Vector3(Bevel * 2.55f, toRound.transform.localScale.x / 2f, Bevel * 2f);

            GameObject RoundCornerB = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            RoundCornerB.GetComponent<Renderer>().enabled = ToRoundRenderer.enabled;
            Destroy(RoundCornerB.GetComponent<Collider>());

            RoundCornerB.transform.parent = menu.transform;
            RoundCornerB.transform.rotation = Quaternion.identity * Quaternion.Euler(0f, 0f, 90f);

            RoundCornerB.transform.localPosition = toRound.transform.localPosition + new Vector3(0f, -(toRound.transform.localScale.y / 2f) + Bevel * 1.275f, toRound.transform.localScale.z / 2f - Bevel);
            RoundCornerB.transform.localScale = new Vector3(Bevel * 2.55f, toRound.transform.localScale.x / 2f, Bevel * 2f);

            GameObject RoundCornerC = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            RoundCornerC.GetComponent<Renderer>().enabled = ToRoundRenderer.enabled;
            Destroy(RoundCornerC.GetComponent<Collider>());

            RoundCornerC.transform.parent = menu.transform;
            RoundCornerC.transform.rotation = Quaternion.identity * Quaternion.Euler(0f, 0f, 90f);

            RoundCornerC.transform.localPosition = toRound.transform.localPosition + new Vector3(0f, toRound.transform.localScale.y / 2f - Bevel * 1.275f, -(toRound.transform.localScale.z / 2f) + Bevel);
            RoundCornerC.transform.localScale = new Vector3(Bevel * 2.55f, toRound.transform.localScale.x / 2f, Bevel * 2f);

            GameObject RoundCornerD = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            RoundCornerD.GetComponent<Renderer>().enabled = ToRoundRenderer.enabled;
            Destroy(RoundCornerD.GetComponent<Collider>());

            RoundCornerD.transform.parent = menu.transform;
            RoundCornerD.transform.rotation = Quaternion.identity * Quaternion.Euler(0f, 0f, 90f);

            RoundCornerD.transform.localPosition = toRound.transform.localPosition + new Vector3(0f, -(toRound.transform.localScale.y / 2f) + Bevel * 1.275f, -(toRound.transform.localScale.z / 2f) + Bevel);
            RoundCornerD.transform.localScale = new Vector3(Bevel * 2.55f, toRound.transform.localScale.x / 2f, Bevel * 2f);

            GameObject[] ToChange = {
                BaseA,
                BaseB,
                RoundCornerA,
                RoundCornerB,
                RoundCornerC,
                RoundCornerD
            };

            foreach (GameObject Changed in ToChange)
            {
                ClampColor TargetChanger = Changed.AddComponent<ClampColor>();
                TargetChanger.targetRenderer = ToRoundRenderer;
            }

            ToRoundRenderer.enabled = false;

            ColorChanger colorChanger = ToRoundRenderer.GetComponent<ColorChanger>();
            if (colorChanger)
                colorChanger.overrideTransparency = false;
        }

        /// Replaces the specified GameObject with a visually rounded version by constructing a composite of primitive
        /// shapes with beveled edges.
        /// <remarks>This method disables the original object's Renderer and creates new child primitives
        /// to approximate a rounded appearance. The original object's ColorChanger component, if present, will have its
        /// overrideTransparency property set to false. The method does not modify the original object's collider or
        /// mesh, and is intended for visual effects only.</remarks>
        /// <param name="toRound">The GameObject to be visually rounded. Must have a Renderer component attached.</param>
        /// <param name="bevel">The width, in world units, of the bevel applied to the object's edges. Must be non-negative. The default
        /// value is 0.02.</param>
        public static void RoundObject(GameObject toRound, float bevel = 0.02f)
        {
            static GameObject CreatePrimitive(PrimitiveType type, Transform parent, bool rendererEnabled)
            {
                GameObject obj = GameObject.CreatePrimitive(type);
                obj.GetComponent<Renderer>().enabled = rendererEnabled;

                Collider collider = obj.GetComponent<Collider>();
                if (collider != null)
                    Destroy(collider);

                obj.transform.SetParent(parent, false);
                return obj;
            }

            Renderer renderer = toRound.GetComponent<Renderer>();
            if (renderer == null) return;

            Transform parent = toRound.transform;
            Vector3 scale = parent.localScale;
            bool rendererEnabled = renderer.enabled;

            GameObject baseA = CreatePrimitive(PrimitiveType.Cube, parent, rendererEnabled);
            baseA.transform.localPosition = Vector3.zero;
            baseA.transform.localRotation = Quaternion.identity;
            baseA.transform.localScale = new Vector3(scale.x, scale.y - bevel * 2f, scale.z);

            GameObject baseB = CreatePrimitive(PrimitiveType.Cube, parent, rendererEnabled);
            baseB.transform.localPosition = Vector3.zero;
            baseB.transform.localRotation = Quaternion.identity;
            baseB.transform.localScale = new Vector3(scale.x, scale.y, scale.z - bevel * 2f);

            GameObject[] corners = new GameObject[4];
            Vector3[] cornerOffsets = {
                new Vector3(0f, scale.y / 2f - bevel, scale.z / 2f - bevel),
                new Vector3(0f, -scale.y / 2f + bevel, scale.z / 2f - bevel),
                new Vector3(0f, scale.y / 2f - bevel, -scale.z / 2f + bevel),
                new Vector3(0f, -scale.y / 2f + bevel, -scale.z / 2f + bevel)
            };

            for (int i = 0; i < 4; i++)
            {
                corners[i] = CreatePrimitive(PrimitiveType.Cylinder, parent, rendererEnabled);
                corners[i].transform.localPosition = cornerOffsets[i];
                corners[i].transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                corners[i].transform.localScale = new Vector3(bevel * 2f, scale.x / 2f, bevel * 2f);
            }

            GameObject[] allObjects = { baseA, baseB, corners[0], corners[1], corners[2], corners[3] };
            foreach (GameObject obj in allObjects)
            {
                ClampColor clampColor = obj.AddComponent<ClampColor>();
                clampColor.targetRenderer = renderer;
            }

            renderer.enabled = false;

            ColorChanger colorChanger = renderer.GetComponent<ColorChanger>();
            if (colorChanger != null)
                colorChanger.overrideTransparency = false;
        }

        public class PromptData
        {
            public bool IsText;
            public string Message;

            public string AcceptText;
            public string DeclineText;

            public Action AcceptAction;
            public Action DeclineAction;
        }

        public static List<PromptData> prompts = new List<PromptData>();
        private static readonly string NoticeAcceptedPath = $"{PluginInfo.BaseDirectory}/iiMenu_NoticeAccepted.txt";
        private static bool noticeStarted;
        private static bool noticeStickHeld;
        private static int noticeStage;
        private static float nextNoticeClick;
        internal static bool NoticePending => noticeStarted && noticeStage < 2;
        private static readonly PromptData[] notices =
        {
            new PromptData
            {
                AcceptText = "Accept",
                Message = @"<b><size=130%>THIS IS ii Reborn</size></b>
<line-height=45%>
</line-height>We are not iiDk² (iidk² or ii²).
Another team runs it. Stay away.
<line-height=45%>
</line-height>We release only on GitHub.
Other downloads are not ours.
<line-height=45%>
</line-height>Despite what some videos say,
we are not ""ii's stupid menu"".
<line-height=45%>
</line-height><b>discord.gg/iidk</b>"
            },
            new PromptData { AcceptText = "Accept", DeclineText = "Return", Message = "Are you sure?" }
        };

        public static PromptData CurrentPrompt
        {
            get 
            {
                return NoticePending ? notices[noticeStage] : prompts.Count > 0 ? prompts[0] : null;
            }
        }

        public static Material promptMaterial;

        /// Prompts the user with a message. They can choose to accept or deny it.
        /// <remarks>
        /// Prompts stack. If multiple prompts are added before the user responds to the first one, they will be shown in order.
        /// </remarks>
        /// <remarks>
        /// You may add images or videos to the prompt by encasing them in &lt;&gt; brackets. For example, "&lt;https://example.com/image.png&gt;" or "&lt;https://example.com/video.mp4&gt;"
        /// </remarks>
        /// <param name="Message">Title</param>
        /// <param name="Accept">Accept Action</param>
        /// <param name="Decline">Decline Action</param>
        /// <param name="AcceptButton">Accept Text</param>
        /// <param name="DeclineButton">Decline Text</param>
        public static void Prompt(string Message, Action Accept = null, Action Decline = null, string AcceptButton = "Yes", string DeclineButton = "No")
        {
            prompts.Add(new PromptData { Message = Message, AcceptAction = Accept, DeclineAction = Decline, AcceptText = AcceptButton, DeclineText = DeclineButton, IsText = false });

            if (menu != null && prompts.Count <= 1)
                ReloadMenu();
        }

        /// Prompts the user with a message. They can choose to accept it.
        /// <remarks>
        /// Prompts stack. If multiple prompts are added before the user responds to the first one, they will be shown in order.
        /// </remarks>
        /// <remarks>
        /// You may add images or videos to the prompt by encasing them in &lt;&gt; brackets. For example, "&lt;https://example.com/image.png&gt;" or "&lt;https://example.com/video.mp4&gt;"
        /// </remarks>
        /// <param name="Message">Title</param>
        /// <param name="Accept">Accept Action</param>
        /// <param name="AcceptButton">Accept Text</param>
        public static void PromptSingle(string Message, Action Accept = null, string AcceptButton = "Yes")
        {
            prompts.Add(new PromptData { Message = Message, AcceptAction = Accept, DeclineAction = null, AcceptText = AcceptButton, DeclineText = null, IsText = false });

            if (menu != null && prompts.Count <= 1)
                ReloadMenu();
        }

        /// Prompts the user with a message. This allows for keyboard input from the user. They may choose to accept or deny the prompt. To use the user's input, use the "keyboardInput" variable.
        /// <remarks>
        /// Prompts stack. If multiple prompts are added before the user responds to the first one, they will be shown in order.
        /// </remarks>
        /// <remarks>
        /// You may add images or videos to the prompt by encasing them in &lt;&gt; brackets. For example, "&lt;https://example.com/image.png&gt;" or "&lt;https://example.com/video.mp4&gt;"
        /// </remarks>
        /// <param name="Message">Title</param>
        /// <param name="Accept">Accept Action</param>
        /// <param name="Decline">Decline Action</param>
        /// <param name="AcceptButton">Accept Text</param>
        /// <param name="DeclineButton">Decline Text</param>
        public static void PromptText(string Message, Action Accept = null, Action Decline = null, string AcceptButton = "Yes", string DeclineButton = "No")
        {
            prompts.Add(new PromptData { Message = Message, AcceptAction = Accept, DeclineAction = Decline, AcceptText = AcceptButton, DeclineText = DeclineButton, IsText = true });

            if (menu != null && prompts.Count <= 1)
                ReloadMenu();
        }

        /// Prompts the user with a message. This allows for keyboard input from the user. They may choose to accept the prompt. To use the user's input, use the "keyboardInput" variable.
        /// <remarks>
        /// Prompts stack. If multiple prompts are added before the user responds to the first one, they will be shown in order.
        /// </remarks>
        /// <remarks>
        /// You may add images or videos to the prompt by encasing them in &lt;&gt; brackets. For example, "&lt;https://example.com/image.png&gt;" or "&lt;https://example.com/video.mp4&gt;"
        /// </remarks>
        /// <param name="Message">Title</param>
        /// <param name="Accept">Accept Action</param>
        /// <param name="AcceptButton">Accept Text</param>
        public static void PromptSingleText(string Message, Action Accept = null, string AcceptButton = "Yes")
        {
            prompts.Add(new PromptData { Message = Message, AcceptAction = Accept, DeclineAction = null, AcceptText = AcceptButton, DeclineText = null, IsText = true });

            if (menu != null && prompts.Count <= 1)
                ReloadMenu();
        }

        private static string versionArchive;
        public static void UpdatePrompt(string newVersion = null)
        {
            if (Plugin.LoadedByLoader)
            {
                PromptSingle("A new version is available. Restart the game to apply it.", null, "OK");
                return;
            }

            Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/Notifications/win7-exc.ogg", "Audio/Menu/Notifications/win7-exc.ogg"), buttonClickVolume / 10f);

            versionArchive = string.IsNullOrEmpty(newVersion) ? TelemetryClient.LatestVersion : newVersion;

            string versionText = string.IsNullOrEmpty(versionArchive) ? "" : $" (v{versionArchive})";
            Prompt($"A new version of the menu is available{versionText}. Would you like to download it now?", Settings.UpdateMenu);
        }

        public static readonly Dictionary<(Color, Color), Texture2D> cacheGradients = new Dictionary<(Color, Color), Texture2D>();
        private const int MaxCachedGradients = 64;
        private static void EvictGradientsIfNeeded()
        {
            if (cacheGradients.Count <= MaxCachedGradients) return;
            int toRemove = cacheGradients.Count - MaxCachedGradients;
            foreach (var key in cacheGradients.Keys.Take(toRemove).ToList())
            {
                Texture2D tex = cacheGradients[key];
                if (tex != null) Destroy(tex);
                cacheGradients.Remove(key);
            }
        }

        public static Texture2D GetGradientTexture(Color colorA, Color colorB)
        {
            var key = (colorA, colorB);
            if (cacheGradients.TryGetValue(key, out Texture2D cachedTexture))
                return cachedTexture;

            Texture2D txt2d = new Texture2D(128, 128);
            Color[] pixels = new Color[128 * 128];

            if (horizontalGradients)
            {
                for (int y = 0; y < 128; y++)
                {
                    Color rowColor = Color.Lerp(colorA, colorB, y / 128f);
                    for (int x = 0; x < 128; x++)
                        pixels[y * 128 + x] = rowColor;
                }
            } else
            {
                for (int i = 0; i < 128; i++)
                {
                    Color rowColor = Color.Lerp(colorA, colorB, i / 128f);
                    for (int j = 0; j < 128; j++)
                        pixels[j * 128 + i] = rowColor;
                }
            }

            txt2d.SetPixels(pixels);
            txt2d.wrapMode = TextureWrapMode.Mirror;

            txt2d.Apply();

            EvictGradientsIfNeeded();
            cacheGradients.Add(key, txt2d);
            return txt2d;
        }

        /// Flushes/sends any queued RPCs to the server to prevent disconnection from RPC limits.
        public static void RPCProtection()
        {
            if (!PhotonNetwork.InRoom)
                return;

            try
            {
                MonkeAgent.instance.rpcErrorMax = int.MaxValue;
                MonkeAgent.instance.rpcCallLimit = int.MaxValue;
                MonkeAgent.instance.logErrorMax = int.MaxValue;

                PhotonNetwork.MaxResendsBeforeDisconnect = int.MaxValue;
                PhotonNetwork.QuickResends = int.MaxValue;

                PhotonNetwork.SendAllOutgoingCommands();
            } catch { LogManager.Log("RPC protection failed, are you in a lobby?"); }
        }

        /// Returns the given URL's raw output as a string.
        /// <param name="url">URL</param>
        /// <returns>Website Data</returns>
        public static string GetHttp(string url)
        {
            try
            {
                using HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
                http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0");
                return http.GetStringAsync(url).GetAwaiter().GetResult();
            }
            catch (Exception e)
            {
                LogManager.LogError($"GetHttp failed for {url}: {e.Message}");
                return "";
            }
        }

        private static readonly List<float> volumeArchive = new List<float>();
        private static Vector3 GunPositionSmoothed = Vector3.zero;

        public static GameObject GunPointer;
        internal static LineRenderer GunLine;

        /// Renders a gun pointer and line from the player's target gun position.
        /// <param name="overrideLayerMask">Layer Mask</param>
        /// <returns>Raycast and Pointer object</returns>
        public static (RaycastHit Ray, GameObject NewPointer) RenderGun(int? overrideLayerMask = null)
        {
            GunSpawned = true;
            Transform GunTransform = SwapGunHand ? GorillaTagger.Instance.leftHandTransform : GorillaTagger.Instance.rightHandTransform;

            Vector3 StartPosition = GunTransform.position;
            Vector3 Direction = GunTransform.forward;

            Vector3 Up = -GunTransform.up;
            Vector3 Right = GunTransform.right;

            switch (GunDirection)
            {
                case 1:
                    Up = GunTransform.forward;
                    Direction = -GunTransform.up;
                    break;
                case 2:
                    Up = GunTransform.forward;
                    Right = -GunTransform.up;
                    Direction = GunTransform.right * (SwapGunHand ? 1f : -1f);
                    break;
                case 3:
                    var (_, _, up, forward, right) = SwapGunHand ? ControllerUtilities.GetTrueLeftHand() : ControllerUtilities.GetTrueRightHand();

                    Up = up;
                    Right = right;
                    Direction = forward;
                    break;
                case 4:
                    Up = GorillaTagger.Instance.headCollider.transform.up;
                    Right = GorillaTagger.Instance.headCollider.transform.right;
                    Direction = GorillaTagger.Instance.headCollider.transform.forward;
                    StartPosition = GorillaTagger.Instance.headCollider.transform.position + Up * 0.1f;
                    break;
            }

            if (GiveGunTarget != null)
            {
                GunTransform = SwapGunHand ? GiveGunTarget.leftHandTransform : GiveGunTarget.rightHandTransform;

                StartPosition = GunTransform.position;
                Direction = GunTransform.up;

                Up = GunTransform.forward;
                Right = GunTransform.right;
            }

            int rayMask = overrideLayerMask ?? NoInvisLayerMask();
            Ray worldRay = shouldBePC && TPC != null
                ? TPC.ScreenPointToRay(Mouse.current.position.ReadValue())
                : new Ray(StartPosition + Direction / 4f * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f), Direction);

            if (shouldBePC && TPC != null)
                Direction = worldRay.direction;

            if (shouldBePC && Mouse.current != null)
            {
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    gunAirDistance = Mathf.Clamp(gunAirDistance + Mathf.Sign(scroll) * Mathf.Clamp(gunAirDistance * 0.15f, 0.75f, 15f), 2f, 250f);
            }

            RaycastHit[] allHits = Physics.RaycastAll(worldRay, 512f, shouldBePC ? NoInvisLayerMask() : rayMask, QueryTriggerInteraction.Collide);
            RaycastHit Ray = default;
            float bestDist = float.MaxValue;
            Transform localRigTr = VRRig.LocalRig != null ? VRRig.LocalRig.transform : null;
            Transform offlineRigTr = GorillaTagger.Instance != null && GorillaTagger.Instance.offlineVRRig != null ? GorillaTagger.Instance.offlineVRRig.transform : null;
            Transform playerTurnTr = GorillaTagger.Instance != null ? GorillaTagger.Instance.transform : null;

            for (int i = 0; i < allHits.Length; i++)
            {
                RaycastHit h = allHits[i];
                Collider col = h.collider;
                if (col == null)
                    continue;

                if (col.isTrigger && col.GetComponentInParent<VRRig>() == null)
                    continue;

                Transform colTr = col.transform;
                if (menu != null && (colTr == menu.transform || colTr.IsChildOf(menu.transform)))
                    continue;

                if (localRigTr != null && (colTr == localRigTr || colTr.IsChildOf(localRigTr)))
                    continue;

                if (offlineRigTr != null && (colTr == offlineRigTr || colTr.IsChildOf(offlineRigTr)))
                    continue;

                if (playerTurnTr != null && (colTr == playerTurnTr || colTr.IsChildOf(playerTurnTr)))
                    continue;

                if (h.distance < bestDist)
                {
                    Ray = h;
                    bestDist = h.distance;
                }
            }

            if (gunLocked && (lockTarget == null || !lockTarget.gameObject.activeInHierarchy))
            {
                gunLocked = false;
                lockTarget = null;
            }

            Vector3 EndPosition = gunLocked
                ? lockTarget.transform.position
                : (Ray.collider != null ? Ray.point : worldRay.origin + Direction * gunAirDistance);

            if (SmoothGunPointer)
            {
                GunPositionSmoothed = GunPositionSmoothed == Vector3.zero
                    ? EndPosition
                    : Vector3.Lerp(GunPositionSmoothed, EndPosition, Time.deltaTime * 6f);

                EndPosition = GunPositionSmoothed;
            }

            if (GunPointer == null)
                GunPointer = GameObject.CreatePrimitive(PrimitiveType.Sphere);

            GunPointer.SetActive(true);
            GunPointer.transform.localScale = (smallGunPointer ? new Vector3(0.1f, 0.1f, 0.1f) : new Vector3(0.2f, 0.2f, 0.2f)) * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);
            GunPointer.transform.position = EndPosition;

            Renderer PointerRenderer = GunPointer.GetComponent<Renderer>();

            if (PointerRenderer.material.shader.name != "GUI/Text Shader")
                PointerRenderer.material.shader = Shader.Find("GUI/Text Shader");
            
            PointerRenderer.material.color = gunLocked || GetGunInput(true) ? buttonColors[1].GetCurrentColor() : buttonColors[0].GetCurrentColor();

            if (disableGunPointer)
                PointerRenderer.enabled = false;

            if (GunParticles && (GetGunInput(true) || gunLocked))
            {
                GameObject Particle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Particle.transform.position = EndPosition;
                Particle.transform.localScale = Vector3.one * (0.025f * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f));
                Particle.GetComponent<Renderer>().material.shader = Shader.Find("GUI/Text Shader");
                Particle.AddComponent<CustomParticle>();
                Destroy(Particle.GetComponent<Collider>());
            }

            Collider gunPointerCollider = GunPointer.GetComponent<Collider>();
            if (gunPointerCollider != null)
                Destroy(gunPointerCollider);

            float visualScale = scaleWithPlayer ? GTPlayer.Instance.scale : 1f;
            Vector3 gripCenter = GunTransform.position;
            if (!RebornGun.PointerOnly && GiveGunTarget == null)
            {
                var local = VRRig.LocalRig;
                var palm = local ? (SwapGunHand ? local.leftHandTransform : local.rightHandTransform) : null;
                gripCenter = local && local.enabled && palm ? palm.position :
                    ControllerUtilities.GetTrueHandPosition(SwapGunHand).position;
            }
            StartPosition = RebornGun.Pose(gripCenter, Up, EndPosition, visualScale, StartPosition);
            if (disableGunLine) return (Ray, GunPointer);
            if (GunLine == null)
            {
                GameObject line = new GameObject("iiMenu_GunLine");
                GunLine = line.AddComponent<LineRenderer>();
            }

            GunLine.gameObject.SetActive(true);
            if (GunLine.material.shader.name != "GUI/Text Shader")
                GunLine.material.shader = Shader.Find("GUI/Text Shader");
            GunLine.startColor = backgroundColor.GetCurrentColor();
            GunLine.endColor = backgroundColor.GetCurrentColor(0.5f);
            GunLine.startWidth = 0.025f * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);
            GunLine.endWidth = 0.025f * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);
            GunLine.useWorldSpace = true;
            if (smoothLines)
            {
                GunLine.numCapVertices = 10;
                GunLine.numCornerVertices = 5;
            }
            if (gunVariation != 9)
            {
                GunLine.positionCount = 2;
                GunLine.SetPosition(0, StartPosition);
                GunLine.SetPosition(1, EndPosition);
            }
            int Step = GunLineQuality;
            switch (gunVariation)
            {
                case 1: // Lightning
                    if (GetGunInput(true) || gunLocked)
                    {
                        GunLine.positionCount = Step;
                        GunLine.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            GunLine.SetPosition(i, Position + (Random.Range(0f, 1f) > 0.75f ? new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f)) : Vector3.zero));
                        }

                        GunLine.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 2: // Wavy
                    if (GetGunInput(true) || gunLocked)
                    {
                        GunLine.positionCount = Step;
                        GunLine.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            float value = i / (float)Step * 50f;

                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            GunLine.SetPosition(i, Position + Up * (Mathf.Sin(Time.time * -10f + value) * 0.1f));
                        }

                        GunLine.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 3: // Blocky
                    if (GetGunInput(true) || gunLocked)
                    {
                        GunLine.positionCount = Step;
                        GunLine.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            GunLine.SetPosition(i, new Vector3(Mathf.Round(Position.x * 25f) / 25f, Mathf.Round(Position.y * 25f) / 25f, Mathf.Round(Position.z * 25f) / 25f));
                        }

                        GunLine.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 4: // Sinewave
                    Step = GunLineQuality / 2;

                    if (GetGunInput(true) || gunLocked)
                    {
                        GunLine.positionCount = Step;
                        GunLine.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            GunLine.SetPosition(i, Position + Up * (Mathf.Sin(Time.time * 10f) * (i % 2 == 0 ? 0.1f : -0.1f)));
                        }

                        GunLine.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 5: // Spring
                    if (GetGunInput(true) || gunLocked)
                    {
                        GunLine.positionCount = Step;
                        GunLine.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            float value = i / (float)Step * 50f;

                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            GunLine.SetPosition(i, Position + Right * (Mathf.Cos(Time.time * -10f + value) * 0.1f) + Up * (Mathf.Sin(Time.time * -10f + value) * 0.1f));
                        }

                        GunLine.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 6: // Bouncy
                    if (GetGunInput(true) || gunLocked)
                    {
                        GunLine.positionCount = Step;
                        GunLine.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            float value = i / (float)Step * 15f;
                            GunLine.SetPosition(i, Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f)) + Up * (Mathf.Abs(Mathf.Sin(Time.time * -10f + value)) * 0.3f));
                        }

                        GunLine.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 7: // Audio
                    if (GetGunInput(true) || gunLocked)
                    {
                        float audioSize = 0f;

                        if (gunLocked)
                        {
                            GorillaSpeakerLoudness targetRecorder = lockTarget.GetComponent<GorillaSpeakerLoudness>();
                            if (targetRecorder != null)
                                audioSize += targetRecorder.Loudness * 3f;
                        }

                        GorillaSpeakerLoudness localRecorder = VRRig.LocalRig.GetComponent<GorillaSpeakerLoudness>();
                        if (localRecorder != null)
                            audioSize += localRecorder.Loudness * 3f;

                        volumeArchive.Insert(0, volumeArchive.Count == 0 ? 0 : audioSize - volumeArchive[0] * 0.1f);

                        if (volumeArchive.Count > Step)
                            volumeArchive.Remove(Step);

                        GunLine.positionCount = Step;
                        GunLine.SetPosition(0, StartPosition);

                        for (int i = 1; i < Step - 1; i++)
                        {
                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            GunLine.SetPosition(i, Position + Up * ((i >= volumeArchive.Count ? 0 : volumeArchive[i]) * (i % 2 == 0 ? 1f : -1f)));
                        }

                        GunLine.SetPosition(Step - 1, EndPosition);
                    }
                    break;
                case 8: // Bezier, credits to Crisp / Kman / Steal / Untitled One of those 4 I don't really know who
                    Vector3 BaseMid = Vector3.Lerp(StartPosition, EndPosition, 0.5f);

                    float angle = Time.time * 3f;
                    Vector3 wobbleOffset = Up * (Mathf.Sin(angle) * 0.15f) + Right * (Mathf.Cos(angle * 1.3f) * 0.15f);
                    Vector3 targetMid = BaseMid + wobbleOffset;

                    if (MidPosition == Vector3.zero) MidPosition = targetMid;

                    Vector3 force = (targetMid - MidPosition) * 40f;
                    MidVelocity += force * Time.deltaTime;
                    MidVelocity *= Mathf.Exp(-6f * Time.deltaTime);
                    MidPosition += MidVelocity * Time.deltaTime;

                    GunLine.positionCount = Step;
                    GunLine.SetPosition(0, StartPosition);

                    Vector3[] points = new Vector3[Step];
                    for (int i = 0; i < Step; i++)
                    {
                        float t = (float)i / (Step - 1);
                        points[i] = Mathf.Pow(1 - t, 2) * StartPosition +
                                    2 * (1 - t) * t * MidPosition +
                                    Mathf.Pow(t, 2) * EndPosition;
                    }

                    GunLine.positionCount = Step;
                    GunLine.SetPositions(points);
                    break;
                case 9: // Rope
                    GunLine.positionCount = Step;

                    RopePhysics physics = GunLine.gameObject.GetComponent<RopePhysics>();
                    if (physics == null)
                    {
                        for (int i = 0; i < Step; i++)
                        {
                            Vector3 Position = Vector3.Lerp(StartPosition, EndPosition, i / (Step - 1f));
                            GunLine.SetPosition(i, Position);
                        }

                        physics = GunLine.gameObject.AddComponent<RopePhysics>();
                    }

                    physics.segmentLength = Vector3.Distance(StartPosition, EndPosition) / (Step - 1) * (GetGunInput(true) || gunLocked ? 1.1f : 1.2f);
                    physics.SetStartPosition(StartPosition);
                    physics.SetEndPosition(EndPosition);
                    break;
            }

            return (Ray, GunPointer);
        }

        private static VRRig _giveGunTarget;
        public static VRRig GiveGunTarget
        {
            get
            {
                if (!VRRigCache.ActiveRigs.Contains(_giveGunTarget))
                    _giveGunTarget = null;

                return _giveGunTarget;
            }
            set => _giveGunTarget = value;
        }

        /// Returns the gun input state.
        /// <param name="isShooting">Trigger</param>
        /// <returns>Holding Button</returns>
        public static bool GetGunInput(bool isShooting)
        {
            return GiveGunTarget != null
                ? isShooting
                    ? TriggerlessGuns || (SwapGunHand ? GiveGunTarget.leftIndex.calcT > 0.5f : GiveGunTarget.rightIndex.calcT > 0.5f)
                    : GriplessGuns || (SwapGunHand ? GiveGunTarget.leftMiddle.calcT > 0.5f : GiveGunTarget.rightMiddle.calcT > 0.5f)
                : isShooting
                ? TriggerlessGuns || (SwapGunHand ? leftTrigger > 0.5f : rightTrigger > 0.5f) || Mouse.current.leftButton.isPressed
                : GriplessGuns || (SwapGunHand ? leftGrab : rightGrab) || (HardGunLocks && gunLocked && !rightSecondary) || Mouse.current.rightButton.isPressed;
        }

        /// Returns the gun direction vector based on the specified transform and the current GunDirection setting.
        /// <param name="transform">The transform used to determine the gun's orientation.</param>
        /// <returns>A Vector3 representing the selected gun direction.</returns>
        public static Vector3 GetGunDirection(Transform transform) =>
            new[] { transform.forward, - transform.up, transform == GorillaTagger.Instance.rightHandTransform ? ControllerUtilities.GetTrueRightHand().forward : ControllerUtilities.GetTrueLeftHand().forward, GorillaTagger.Instance.headCollider.transform.forward } [GunDirection];

        private const string FreeTtsEndpoint = "https://lazypy.ro/tts";
        private const string FreeTtsFallbackVoice = "Google Translate|en-us";
        private const string BrowserUserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0.0.0 Safari/537.36";

        private static string GetFreeTtsVoice(int voiceIndex)
        {
            switch (voiceIndex)
            {
                case 1: return "Streamlabs|Kimberly";
                case 2: return "Streamlabs|Brian";
                case 3: return "Streamlabs|Matthew";
                case 4: return "Streamlabs|Joey";
                case 5: return "Streamlabs|Justin";
                case 6: return "Streamlabs|Cristiano";
                case 7: return "Streamlabs|Giorgio";
                case 8: return "Streamlabs|Ewa";
                case 9: return "TikTok|en_us_001";
                case 10: return "TikTok|en_female_grandma";
                case 11: return "TikTok|en_male_grinch";
                case 12: return "TikTok|en_male_ukneighbor";
                case 13: return "TikTok|en_us_ghostface";
                case 14: return "TikTok|en_female_zombie";
                case 15: return "TikTok|en_male_narration";
                case 16: return "TikTok|en_male_pirate";
                case 17: return "TikTok|en_male_m03_sunshine_soon";
                case 18: return "TikTok|en_us_006";
                case 19: return "TikTok|en_male_david_gingerman";
                case 20: return "TikTok|en_male_chris";
                case 21: return "TikTok|en_male_sing_funny_thanksgiving";
                case 22: return "TikTok|en_male_santa_effect";
                case 23: return "Google Translate|en-us";
                case 24: return "Google Translate|en-gb";
                case 25: return "VoiceForge|Dog";
                case 26: return "VoiceForge|Jerkface";
                case 27: return "VoiceForge|Robot";
                case 28: return "VoiceForge|Vlad";
                case 29: return "VoiceForge|Obama";
                default: return FreeTtsFallbackVoice;
            }
        }

        private static IEnumerator RequestFreeTtsAudio(string text, string voice, Action<byte[], string> onComplete)
        {
            string[] voiceParts = voice.Split(new[] { '|' }, 2);
            string service = voiceParts.Length > 0 ? voiceParts[0] : "Google Translate";
            string voiceName = voiceParts.Length > 1 ? voiceParts[1] : "en-us";
            string requestUrl = $"{FreeTtsEndpoint}/request_tts.php?service={UnityWebRequest.EscapeURL(service)}&voice={UnityWebRequest.EscapeURL(voiceName)}&text={UnityWebRequest.EscapeURL(text)}";

            using UnityWebRequest request = new UnityWebRequest(requestUrl, "POST");
            request.uploadHandler = new UploadHandlerRaw(Array.Empty<byte>());
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("User-Agent", BrowserUserAgent);
            request.SetRequestHeader("Accept", "application/json, text/plain, */*");
            request.timeout = 20;

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                onComplete?.Invoke(null, request.error);
                yield break;
            }

            byte[] responseBytes = request.downloadHandler.data;
            string contentType = request.GetResponseHeader("Content-Type") ?? string.Empty;
            if (responseBytes != null && responseBytes.Length > 0 && !contentType.Contains("json"))
            {
                onComplete?.Invoke(responseBytes, null);
                yield break;
            }

            string responseText = request.downloadHandler.text;
            Dictionary<string, object> responseData = null;
            try
            {
                responseData = JsonConvert.DeserializeObject<Dictionary<string, object>>(responseText);
            }
            catch (Exception exception)
            {
                onComplete?.Invoke(null, $"Invalid TTS response: {exception.Message}");
                yield break;
            }

            if (responseData == null)
            {
                onComplete?.Invoke(null, "TTS returned an empty response.");
                yield break;
            }

            string audioUrl = responseData.TryGetValue("audio_url", out object audioUrlValue) ? audioUrlValue?.ToString() : null;
            audioUrl ??= responseData.TryGetValue("url", out object urlValue) ? urlValue?.ToString() : null;
            audioUrl = audioUrl?.Trim().Trim('"').Replace("\\\\", "");

            if (string.IsNullOrEmpty(audioUrl) && responseData.TryGetValue("file_id", out object fileIdValue) && fileIdValue != null)
                audioUrl = $"{FreeTtsEndpoint}/audio/{UnityWebRequest.EscapeURL(fileIdValue.ToString())}";

            if (string.IsNullOrEmpty(audioUrl))
            {
                onComplete?.Invoke(null, "TTS response did not contain an audio URL or file ID.");
                yield break;
            }

            using UnityWebRequest audioRequest = UnityWebRequest.Get(audioUrl);
            audioRequest.downloadHandler = new DownloadHandlerBuffer();
            audioRequest.SetRequestHeader("User-Agent", BrowserUserAgent);
            audioRequest.timeout = 20;
            yield return audioRequest.SendWebRequest();

            if (audioRequest.result != UnityWebRequest.Result.Success)
                onComplete?.Invoke(null, audioRequest.error);
            else
                onComplete?.Invoke(audioRequest.downloadHandler.data, null);
        }

        /// Generates a text-to-speech audio clip from the provided text using various TTS services and invokes a
        /// callback with the resulting AudioClip.
        /// <param name="text">The text to be converted to speech.</param>
        /// <param name="onComplete">Callback invoked with the generated AudioClip or null if the operation fails.</param>
        /// <param name="customFileName">Optional custom file name for the generated audio file.</param>
        /// <param name="customPath">Optional custom directory path for storing the generated audio file.</param>
        /// <returns>An enumerator for coroutine-based asynchronous execution.</returns>
        public static IEnumerator TranscribeText(string text, Action<AudioClip> onComplete, string customFileName = null, string customPath = null)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                onComplete?.Invoke(null);
                yield break;
            }

            if (Time.time < timeMenuStarted + 5f)
            {
                onComplete?.Invoke(null);
                yield break;
            }

            string fileName = !string.IsNullOrEmpty(customPath)
                ? SanitizeFileName(customFileName) + ".mp3"
                : $"{GetSHA256(text)}.mp3";
            string directoryPath = !string.IsNullOrEmpty(customPath) ? customPath : $"{PluginInfo.BaseDirectory}/TTS";
            string filePath = directoryPath + "/" + fileName;

            if (!Directory.Exists(directoryPath))
                Directory.CreateDirectory(directoryPath);

            if (string.IsNullOrEmpty(customPath))
                fileName = $"{GetSHA256(text + "|" + GetFreeTtsVoice(narratorIndex))}.mp3";
            filePath = directoryPath + "/" + fileName;

            if (!File.Exists(filePath))
            {
                {
                            byte[] audioData = null;
                            string primaryError = null;
                            string selectedVoice = GetFreeTtsVoice(narratorIndex);
                            if (text.Length > 550)
                                text = text[..550];

                            yield return RequestFreeTtsAudio(text, selectedVoice, (data, error) =>
                            {
                                audioData = data;
                                primaryError = error;
                            });

                            if (audioData == null && selectedVoice != FreeTtsFallbackVoice)
                            {
                                yield return RequestFreeTtsAudio(text, FreeTtsFallbackVoice, (data, error) =>
                                {
                                    audioData = data;
                                    if (audioData == null)
                                        primaryError = error;
                                });
                            }

                            if (audioData == null)
                            {
                                LogManager.LogError($"TTS unavailable for voice {selectedVoice}; fallback also failed: {primaryError ?? "unknown error"}");
                                onComplete?.Invoke(null);
                                yield break;
                            }

                    File.WriteAllBytes(filePath, audioData);
                }

                /*
                    // Streamlabs TTS voices
                    case 1:
                    case 2:
                    case 3:
                    case 4:
                    case 5:
                    case 6:
                    case 7:
                    case 8:
                        {
                            if (text.Length > 550)
                                text = text[..550];

                            using UnityWebRequest request = new UnityWebRequest("https://lazypy.ro/tts/request_tts.php?service=Streamlabs&voice=" + narratorName + "&text=" + UnityWebRequest.EscapeURL(text), "POST");
                            request.downloadHandler = new DownloadHandlerBuffer();
                            yield return request.SendWebRequest();

                            if (request.result != UnityWebRequest.Result.Success)
                            {
                                LogManager.LogError("Error getting TTS: " + request.error);
                                onComplete?.Invoke(null);
                                yield break;
                            }

                            string jsonResponse = request.downloadHandler.text;
                            var responseData = JsonConvert.DeserializeObject<Dictionary<string, object>>(jsonResponse);
                            if (responseData == null || !responseData.TryGetValue("audio_url", out object audioUrl) || audioUrl == null)
                            {
                                LogManager.LogError("TTS response did not contain an audio URL.");
                                onComplete?.Invoke(null);
                                yield break;
                            }

                            using UnityWebRequest dataRequest = UnityWebRequest.Get(audioUrl.ToString().Replace("\\", ""));
                            yield return dataRequest.SendWebRequest();

                            if (dataRequest.result != UnityWebRequest.Result.Success)
                                LogManager.LogError("Error downloading TTS: " + responseData["audio_url"]);
                            else
                                File.WriteAllBytes(filePath, dataRequest.downloadHandler.data);

                            break;
                        }

                    // Tiktok TTS Voices
                    case 9:
                    case 10:
                    case 11:
                    case 12:
                    case 13:
                    case 14:
                    case 15:
                    case 16:
                    case 17:
                    case 18:
                    case 19:
                    case 20:
                    case 21:
                    case 22:
                        {
                            Dictionary<int, string> voiceCodenames = new Dictionary<int, string>
                            {
                                { 9, "en_us_001" },
                                { 10, "en_female_grandma" },
                                { 11, "en_male_grinch" },
                                { 12, "en_male_ukneighbor" },
                                { 13, "en_us_ghostface" },
                                { 14, "en_female_zombie" },
                                { 15, "en_male_narration" },
                                { 16, "en_male_pirate" },
                                { 17, "en_male_m03_sunshine_soon" },
                                { 18, "en_us_006" },
                                { 19, "en_male_david_gingerman" },
                                { 20, "en_male_chris" },
                                { 21, "en_male_sing_funny_thanksgiving" },
                                { 22, "en_male_santa_effect" }
                            };

                            if (text.Length > 300)
                                text = text[..300];

                            using UnityWebRequest request = new UnityWebRequest("https://lazypy.ro/tts/request_tts.php?service=TikTok&voice=" + voiceCodenames[narratorIndex] + "&text=" + UnityWebRequest.EscapeURL(text), "POST");
                            request.downloadHandler = new DownloadHandlerBuffer();
                            yield return request.SendWebRequest();

                            if (request.result != UnityWebRequest.Result.Success)
                            {
                                LogManager.LogError("Error getting TTS: " + request.error);
                                onComplete?.Invoke(null);
                                yield break;
                            }

                            string jsonResponse = request.downloadHandler.text;
                            var responseData = JsonConvert.DeserializeObject<Dictionary<string, object>>(jsonResponse);
                            if (responseData == null || !responseData.TryGetValue("audio_url", out object audioUrl) || audioUrl == null)
                            {
                                LogManager.LogError("TTS response did not contain an audio URL.");
                                onComplete?.Invoke(null);
                                yield break;
                            }

                            using UnityWebRequest dataRequest = UnityWebRequest.Get(audioUrl.ToString().Replace("\\", ""));
                            yield return dataRequest.SendWebRequest();

                            if (dataRequest.result != UnityWebRequest.Result.Success)
                                LogManager.LogError("Error downloading TTS: " + responseData["audio_url"]);
                            else
                                File.WriteAllBytes(filePath, dataRequest.downloadHandler.data);

                            break;
                        }

                    case 23:
                    case 24:
                        {
                            Dictionary<int, string> voiceCodenames = new Dictionary<int, string>
                            {
                                { 23, "en-us" },
                                { 24, "en-gb" }
                            };

                            if (text.Length > 300)
                                text = text[..300];

                            using UnityWebRequest request = new UnityWebRequest("https://lazypy.ro/tts/request_tts.php?service=Google%20Translate&voice=" + voiceCodenames[narratorIndex] + "&text=" + UnityWebRequest.EscapeURL(text), "POST");
                            request.downloadHandler = new DownloadHandlerBuffer();
                            yield return request.SendWebRequest();

                            if (request.result != UnityWebRequest.Result.Success)
                            {
                                LogManager.LogError("Error getting TTS: " + request.error);
                                onComplete?.Invoke(null);
                                yield break;
                            }

                            string jsonResponse = request.downloadHandler.text;
                            var responseData = JsonConvert.DeserializeObject<Dictionary<string, object>>(jsonResponse);
                            if (responseData == null || !responseData.TryGetValue("audio_url", out object audioUrl) || audioUrl == null)
                            {
                                LogManager.LogError("TTS response did not contain an audio URL.");
                                onComplete?.Invoke(null);
                                yield break;
                            }

                            using UnityWebRequest dataRequest = UnityWebRequest.Get(audioUrl.ToString().Replace("\\", ""));
                            yield return dataRequest.SendWebRequest();

                            if (dataRequest.result != UnityWebRequest.Result.Success)
                                LogManager.LogError("Error downloading TTS: " + responseData["audio_url"]);
                            else
                                File.WriteAllBytes(filePath, dataRequest.downloadHandler.data);

                            break;
                        }

                    case 25:
                    case 26:
                    case 27:
                    case 28:
                    case 29:
                        {
                            Dictionary<int, string> voiceCodenames = new Dictionary<int, string>
                            {
                                { 25, "Dog" },
                                { 26, "Jerkface" },
                                { 27, "Robot" },
                                { 28, "Vlad" },
                                { 29, "Obama" }
                            };

                            if (text.Length > 300)
                                text = text[..300];

                            using UnityWebRequest request = new UnityWebRequest("https://lazypy.ro/tts/request_tts.php?service=VoiceForge&voice=" + voiceCodenames[narratorIndex] + "&text=" + UnityWebRequest.EscapeURL(text), "POST");
                            request.downloadHandler = new DownloadHandlerBuffer();
                            yield return request.SendWebRequest();

                            if (request.result != UnityWebRequest.Result.Success)
                            {
                                LogManager.LogError("Error getting TTS: " + request.error);
                                onComplete?.Invoke(null);
                                yield break;
                            }

                            string jsonResponse = request.downloadHandler.text;
                            var responseData = JsonConvert.DeserializeObject<Dictionary<string, object>>(jsonResponse);
                            if (responseData == null || !responseData.TryGetValue("audio_url", out object audioUrl) || audioUrl == null)
                            {
                                LogManager.LogError("TTS response did not contain an audio URL.");
                                onComplete?.Invoke(null);
                                yield break;
                            }

                            using UnityWebRequest dataRequest = UnityWebRequest.Get(audioUrl.ToString().Replace("\\", ""));
                            yield return dataRequest.SendWebRequest();

                            if (dataRequest.result != UnityWebRequest.Result.Success)
                                LogManager.LogError("Error downloading TTS: " + responseData["audio_url"]);
                            else
                                File.WriteAllBytes(filePath, dataRequest.downloadHandler.data);

                            break;
                        }
                */
            }

            AudioClip audio = File.Exists(filePath)
                ? LoadSoundFromFile($"{directoryPath[$"{PluginInfo.BaseDirectory}/".Length..]}/{fileName}")
                : null;
            onComplete?.Invoke(audio);
        }

        /// Initiates narration of the specified text by transcribing it to audio and playing it with adjusted volume.
        /// <param name="text">The text to be narrated.</param>
        public static void NarrateText(string text) =>
            CoroutineManager.instance.StartCoroutine(TranscribeText(text, (audio) => Play2DAudio(audio, buttonClickSound / 10f)));


        /// Initiates narration of the specified text by transcribing it to audio and playing it through your microphone.
        /// <param name="text">The text to be narrated.</param>
        public static void SpeakText(string text)
        {
            SpeakText(text, false);
        }

        /// Initiates narration of the specified text by transcribing it to audio and playing it through your microphone.
        /// <param name="text">The text to be narrated.</param>
        /// <param name="disableMicrophone">If you'd like the microphone to stop recording while the audio is being played.</param>
        public static void SpeakText(string text, bool disableMicrophone = false) =>
            CoroutineManager.instance.StartCoroutine(TranscribeText(text, t => Sound.PlayAudio(t, disableMicrophone)));

        public static string[] InfosToStrings(ButtonInfo[] array) =>
            array.Select(button => button.buttonText).ToArray();

        public static ButtonInfo[] StringsToInfos(string[] array) =>
            array.Select(Buttons.GetIndex).ToArray();

        public static string[] Alphabetize(string[] array)
        {
            if (array.Length <= 1)
                return array;

            string first = array[0];
            string[] others = array.Skip(1).OrderBy(s => s).ToArray();
            return new[] { first }.Concat(others).ToArray();
        }

        public static string[] AlphabetizeNoSkip(string[] array)
        {
            if (array.Length <= 1)
                return array;

            string[] others = array.OrderBy(s => s).ToArray();
            return others.ToArray();
        }

        public static IEnumerator GrowCoroutine()
        {
            GameObject menuObject = menu;

            float elapsedTime = 0f;
            Vector3 target = menu.transform.localScale;
            while (elapsedTime < (slowDynamicAnimations ? 0.1f : 0.05f))
            {
                if (menuObject == null)
                    yield break;

                menuObject.transform.localScale = Vector3.Lerp(Vector3.zero, target, elapsedTime / (slowDynamicAnimations ? 0.1f : 0.05f));
                elapsedTime += Time.deltaTime;
                yield return null;
            }

            if (menuObject == null)
                yield break;

            menuObject.transform.localScale = target;
        }

        public static IEnumerator ShrinkCoroutine()
        {
            Transform menuTransform = menu.transform;
            menu = null;

            Vector3 before = menuTransform.localScale;
            float elapsedTime = 0f;
            while (elapsedTime < (slowDynamicAnimations ? 0.1f : 0.05f))
            {
                menuTransform.localScale = Vector3.Lerp(before, Vector3.zero, elapsedTime / (slowDynamicAnimations ? 0.1f : 0.05f));
                elapsedTime += Time.deltaTime;
                yield return null;
            }

            Destroy(menuTransform.gameObject);
        }

        public static IEnumerator ButtonClick(int buttonIndex, Renderer render)
        {
            lastClickedName = "";
            float elapsedTime = 0f;
            while (elapsedTime < 0.1f)
            {
                if (!render || !render.gameObject.activeInHierarchy) yield break;
                int from = buttonIndex < 0 && swapButtonColors ? 0 : 1;
                int to = 1 - from;

                render.material.color = Color.Lerp(
                    buttonColors[from].GetCurrentColor(),
                    buttonColors[to].GetCurrentColor(),
                    elapsedTime / 0.1f
                );

                elapsedTime += Time.deltaTime;
                yield return null;
            }

            if (!render || !render.gameObject.activeInHierarchy) yield break;
            ColorChanger colorChanger = render.gameObject.AddComponent<ColorChanger>();
            colorChanger.colors = buttonColors[buttonIndex < 0 && swapButtonColors ? 1 : 0];

            if (shouldRound)
            {
                render.enabled = false;
                colorChanger.overrideTransparency = false;
            }

            if (!joystickMenu || buttonIndex != joystickButtonSelected) yield break;
            ExtGradient gradient = colorChanger.colors.Clone();
            gradient.SetColor(0, Color.red);

            colorChanger.colors = gradient;
        }

        public static Dictionary<string, SnowballThrowable> snowballDict;
        private static bool allSnowballsInitialized;
        private static bool snowballDictComplete;

        /// Retrieves a SnowballThrowable instance by its projectile name.
        /// <param name="projectileName">The name of the projectile to retrieve.</param>
        /// <returns>The matching SnowballThrowable instance if found; otherwise, null.</returns>
        public static SnowballThrowable GetProjectile(string projectileName)
        {
            if (!snowballDictComplete)
            {
                if (!CosmeticsV2Spawner_Dirty.isPrepared)
                    return null;

                if (!GorillaComputer.instance.isConnectedToMaster)
                    return null;

                if (!allSnowballsInitialized &&
                    (CosmeticsV2Spawner_Dirty.materialIndexToSnowballThrowablePlayfabIdStringLeft.Count >= 1 &&
                     CosmeticsV2Spawner_Dirty.materialIndexToSnowballThrowablePlayfabIdStringRight.Count >= 1))
                {
                    allSnowballsInitialized = true;

                    foreach (var v in CosmeticsV2Spawner_Dirty.materialIndexToSnowballThrowablePlayfabIdStringLeft)
                    {
                        if (string.IsNullOrWhiteSpace(v.Value)) continue;
                        try { VRRig.LocalRig.cosmeticsObjectRegistry.Cosmetic(v.Value); }
                        catch (Exception e) { LogManager.LogError($"Projectile pre-warm failed for id {v.Value}: {e.Message}"); }
                    }

                    foreach (var v in CosmeticsV2Spawner_Dirty.materialIndexToSnowballThrowablePlayfabIdStringRight)
                    {
                        if (string.IsNullOrWhiteSpace(v.Value)) continue;
                        try { VRRig.LocalRig.cosmeticsObjectRegistry.Cosmetic(v.Value); }
                        catch (Exception e) { LogManager.LogError($"Projectile pre-warm failed for id {v.Value}: {e.Message}"); }
                    }

                    return null;
                }

                SnowballMaker[] makers = { SnowballMaker.leftHandInstance, SnowballMaker.rightHandInstance };
                if (makers.Any(m => m == null || m.snowballs == null))
                    return null;

                bool allValid = true;
                foreach (SnowballMaker Maker in makers)
                {
                    foreach (SnowballThrowable Throwable in Maker.snowballs)
                    {
                        if (Throwable == null || Throwable.transform == null || Throwable.transform.parent == null)
                        {
                            allValid = false;
                            continue;
                        }

                        snowballDict ??= new Dictionary<string, SnowballThrowable>();
                        snowballDict[Throwable.transform.parent.gameObject.name] = Throwable;
                    }
                }

                snowballDictComplete = allValid;
            }

            if (snowballDict == null)
                return null;

            projectileName += "(Clone)";
            if (!snowballDict.TryGetValue(projectileName, out var projectile))
            {
                if (snowballDictComplete)
                    LogManager.LogWarning($"Projectile not found: {projectileName}");
                return null;
            }

            return projectile;
        }

        public static readonly Dictionary<Type, object[]> typePool = new Dictionary<Type, object[]>();
        private static readonly Dictionary<Type, float> receiveTypeDelay = new Dictionary<Type, float>();

        /// Gets all objects of type <typeparamref name="T"/> in the scene using
        /// <see cref="UnityEngine.Object.FindObjectsByType{T}
        /// (UnityEngine.FindObjectsInactive, UnityEngine.FindObjectsSortMode)"/>
        /// with caching to reduce performance overhead.
        /// <typeparam name="T">The Unity object type to find</typeparam>
        /// <param name="decayTime">How long the cached results remain valid</param>
        /// <returns>An array of all instances of <typeparamref name="T"/></returns>
        public static T[] GetAllType<T>(float decayTime = 5f) where T : Object
        {
            Type type = typeof(T);

            float lastReceivedTime = receiveTypeDelay.GetValueOrDefault(type, -1f);

            if (Time.time > lastReceivedTime)
            {
                typePool.Remove(type);
                receiveTypeDelay[type] = Time.time + decayTime;
            }

            if (!typePool.ContainsKey(type))
                typePool.Add(type, FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None));

            return (T[])typePool[type];
        }

        private static float randomIndex;
        private static float randomDecayTime;

        /// Returns a random instance of <typeparamref name="T"/> from the scene,
        /// using the cached results from <see cref="GetAllType{T}(float)"/>.
        /// <typeparam name="T">The Unity object type to retrieve</typeparam>
        /// <param name="decayTime">How long the random selection remains unchanged</param>
        /// <returns>A random instance of <typeparamref name="T"/></returns>
        public static T GetRandomType<T>(float decayTime = 0f) where T : Object
        {
            T[] allOfType = GetAllType<T>();
            if (allOfType.Length == 0)
                return null;

            if (!(Time.time > randomDecayTime)) return allOfType[(int)(randomIndex * allOfType.Length)];
            randomIndex = Random.Range(0f, 1f);
            randomDecayTime = Time.time + decayTime;

            return allOfType[(int)(randomIndex * allOfType.Length)];
        }

        /// Clears the cached results created by <see cref="GetAllType{T}(float)"/>
        /// for the specified type.
        /// <typeparam name="T">The Unity object type to clear from the cache</typeparam>
        public static void ClearType<T>() where T : Object
        {
            Type type = typeof(T);

            typePool.Remove(type);
        }

        private static readonly Dictionary<string, GameObject> objectPool = new Dictionary<string, GameObject>();
        private static readonly Dictionary<string, float> missingObjectRetryAt = new Dictionary<string, float>();

        public static GameObject GetObject(string find)
        {
            if (objectPool.TryGetValue(find, out GameObject go))
            {
                if (go != null)
                    return go;
                objectPool.Remove(find);
            }

            if (missingObjectRetryAt.TryGetValue(find, out float retryAt) && Time.unscaledTime < retryAt)
                return null;

            GameObject tgo = GameObject.Find(find);
            if (tgo != null)
            {
                objectPool[find] = tgo;
                missingObjectRetryAt.Remove(find);
            }
            else
                missingObjectRetryAt[find] = Time.unscaledTime + 1.5f;

            return tgo;
        }

        public static bool ShouldBypassChecks(NetPlayer Player) =>
             Player == NetworkSystem.Instance.LocalPlayer;

        [Obsolete("PlayerIsTagged is obsolete. Use VRRigExtensions.IsTagged instead.")]
        public static bool PlayerIsTagged(VRRig Player) =>
            Player.IsTagged();

        [Obsolete("PlayerIsLocal is obsolete. Use VRRigExtensions.IsLocal instead.")]
        public static bool PlayerIsLocal(VRRig Player) =>
            Player.IsLocal();

        [Obsolete("PlayerIsSteam is obsolete. Use VRRigExtensions.IsSteam instead.")]
        public static bool PlayerIsSteam(VRRig Player) =>
            Player.IsSteam();

        [Obsolete("GetPlayerColor is obsolete. Use VRRigExtensions.GetColor instead.")]
        public static Color GetPlayerColor(VRRig Player) =>
            Player.GetColor();

        [Obsolete("TrueLeftHand is obsolete. Use ControllerUtilities.GetTrueLeftHand instead.")]
        public static (Vector3 position, Quaternion rotation, Vector3 up, Vector3 forward, Vector3 right) TrueLeftHand() =>
            ControllerUtilities.GetTrueLeftHand();

        [Obsolete("TrueRightHand is obsolete. Use ControllerUtilities.GetTrueRightHand instead.")]
        public static (Vector3 position, Quaternion rotation, Vector3 up, Vector3 forward, Vector3 right) TrueRightHand() =>
            ControllerUtilities.GetTrueRightHand();

        /// Converts a position from world coordinates to the player's local coordinate space.
        /// <remarks>This method is useful for determining the position of an object or point in relation
        /// to the player's current location and orientation within the game world.</remarks>
        /// <param name="world">The position in world coordinates to convert.</param>
        /// <returns>A <see cref="Vector3"/> representing the input position relative to the player's local coordinate system.</returns>
        public static Vector3 World2Player(Vector3 world) =>
            world - GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.transform.position;

        /// Sets the world-scale of a GameObject to a specified value, 
        /// taking into account the scale of its parent.
        /// <param name="obj">The GameObject whose scale will be adjusted.</param>
        /// <param name="targetWorldScale">
        /// The desired scale of the GameObject in world space.
        /// Each component (x, y, z) represents the target size along that axis.
        /// </param>
        /// <remarks>
        /// This method adjusts the localScale of the GameObject so that its
        /// effective world scale matches the targetWorldScale, regardless of
        /// the parent's scale. It uses the parent's lossyScale to calculate
        /// the required localScale.
        /// </remarks>
        public static void WorldScale(GameObject obj, Vector3 targetWorldScale)
        {
            Vector3 parentScale = obj.transform.parent.lossyScale;
            obj.transform.localScale = new Vector3(targetWorldScale.x / parentScale.x, targetWorldScale.y / parentScale.y, targetWorldScale.z / parentScale.z);
        }

        public static void FixStickyColliders(GameObject platform)
        {
            Vector3[] localPositions = {
                new Vector3(0, 1f, 0),
                new Vector3(0, -1f, 0),
                new Vector3(1f, 0, 0),
                new Vector3(-1f, 0, 0),
                new Vector3(0, 0, 1f),
                new Vector3(0, 0, -1f)
            };
            Quaternion[] localRotations = {
                Quaternion.Euler(90, 0, 0),
                Quaternion.Euler(-90, 0, 0),
                Quaternion.Euler(0, -90, 0),
                Quaternion.Euler(0, 90, 0),
                Quaternion.identity,
                Quaternion.Euler(0, 180, 0)
            };
            for (int i = 0; i < localPositions.Length; i++)
            {
                GameObject side = GameObject.CreatePrimitive(PrimitiveType.Cube);
                float size = 0.025f * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);
                side.transform.SetParent(platform.transform);
                side.transform.position = localPositions[i] * (size / 2);
                side.transform.rotation = localRotations[i];
                WorldScale(side, new Vector3(size, size, 0.01f * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f)));
                side.GetComponent<Renderer>().enabled = false;
            }
        }

        public static GameObject audioManager;

        /// Plays a 2D audio clip at the specified volume using a singleton audio manager.
        /// <param name="sound">The audio clip to play.</param>
        /// <param name="volume">The volume at which to play the audio clip. Defaults to 1f.</param>
        public static void Play2DAudio(AudioClip sound, float volume = 1f)
        {
            if (sound == null)
                return;

            if (audioManager == null)
            {
                audioManager = new GameObject("2DAudioMgr");
                AudioSource temp = audioManager.AddComponent<AudioSource>();
                temp.spatialBlend = 0f;
            }
            AudioSource ausrc = audioManager.GetComponent<AudioSource>();
            ausrc.volume = volume;
            ausrc.PlayOneShot(sound);
        }

        /// Plays an audio clip at a specified world position with configurable volume and spatial blend.
        /// <param name="sound">The audio clip to play.</param>
        /// <param name="position">The world position where the audio should be played.</param>
        /// <param name="volume">The volume at which to play the audio clip. Defaults to 1f.</param>
        /// <param name="spatialBlend">The spatial blend value for 3D audio. Defaults to 1f.</param>
        public static void PlayPositionAudio(AudioClip sound, Vector3 position, float volume = 1f, float spatialBlend = 1f)
        {
            if (sound == null)
                return;

            GameObject audioManager = new GameObject("AudioMgr");
            audioManager.transform.position = position;

            AudioSource temp = audioManager.AddComponent<AudioSource>();
            temp.spatialBlend = spatialBlend;

            AudioSource ausrc = audioManager.GetComponent<AudioSource>();
            ausrc.volume = volume;
            ausrc.PlayOneShot(sound);

            Destroy(audioManager, sound.length);
        }

        public static GameObject handAudioManager;

        /// Plays a looping audio clip at the specified volume from either the left or right hand in the VR rig.
        /// <param name="sound">The audio clip to play.</param>
        /// <param name="volume">The playback volume for the audio clip.</param>
        /// <param name="left">True to play audio from the left hand; false for the right hand.</param>
        public static void PlayHandAudio(AudioClip sound, float volume, bool left)
        {
            if (handAudioManager == null)
            {
                handAudioManager = new GameObject("2DAudioMgr-hand");
                AudioSource temp = handAudioManager.AddComponent<AudioSource>();
                temp.spatialBlend = 1f;
                temp.rolloffMode = AudioRolloffMode.Logarithmic;
                temp.minDistance = 1f;
                temp.maxDistance = 15f;
                temp.spatialize = true;
            }
            handAudioManager.transform.SetParent(left ? VRRig.LocalRig.leftHandPlayer.gameObject.transform : VRRig.LocalRig.rightHandPlayer.gameObject.transform, false);

            AudioSource ausrc = handAudioManager.GetComponent<AudioSource>();
            ausrc.volume = volume;
            ausrc.clip = sound;
            ausrc.loop = true;
            ausrc.Play();
        }

        public static string ToTitleCase(string text) =>
            CultureInfo.CurrentCulture.TextInfo.ToTitleCase(text.ToLower());

        /// Applies configured menu text transformations to the specified input string, including optional translation
        /// and case adjustments.
        /// <remarks>The transformations applied depend on the current values of the menu settings, such
        /// as translation, lowercase, and uppercase modes. If both lowercase and uppercase modes are enabled, the
        /// uppercase transformation takes precedence.</remarks>
        /// <param name="input">The input string to be processed and transformed according to the current menu settings.</param>
        /// <param name="translateText">true to translate the input string before applying case transformations; otherwise, false. The default is
        /// true.</param>
        /// <returns>A string containing the transformed input, with translation and case modifications applied as specified by
        /// the current settings.</returns>
        public static string FollowMenuSettings(string input, bool translateText = true, bool reloadOnTranslate = false)
        {
            Action<string> onTranslate = null;
            if (reloadOnTranslate)
                onTranslate = (_) => TranslationReloadDelay();

            if (translateText && translate)
                input = TranslationManager.TranslateText(input, onTranslate);

            if (lowercaseMode)
                input = input.ToLower();

            if (uppercaseMode)
                input = input.ToUpper();

            if (!redactText) return input;
            var result = new char[input.Length];

            for (int i = 0; i < input.Length; i++)
                result[i] = input[i] == ' ' ? ' ' : '█';

            input = new string(result);

            return input;
        }

        private static Coroutine translationCoroutine;
        public static void TranslationReloadDelay()
        {
            if (translationCoroutine != null)
            {
                CoroutineManager.instance.StopCoroutine(translationCoroutine);
                translationCoroutine = null;
            }

            translationCoroutine = CoroutineManager.instance.StartCoroutine(TranslationReloadCoroutine());
        }

        public static IEnumerator TranslationReloadCoroutine()
        {
            yield return new WaitForSeconds(0.5f);
            ReloadMenu();
        }

        /// Applies menu appearance settings to the specified game object, such as outlining and rounding, based on
        /// current configuration.
        /// <param name="gameObject">The game object to which the menu appearance settings will be applied.</param>
        /// <param name="shouldBeEnabled">A value indicating whether outlining should be enabled for the game object. The default is <see
        /// langword="true"/>.</param>
        public static void FollowMenuSettings(GameObject gameObject, bool shouldBeEnabled = true)
        {
            if (shouldOutline)
                OutlineMenuObject(gameObject, shouldBeEnabled);

            if (shouldRound)
                RoundMenuObject(gameObject);
        }

        /// Applies menu appearance settings to the specified canvas object, such as outlining, based on
        /// current configuration.
        /// <param name="tmp">The canvas object to which the menu appearance settings will be applied.</param>
        public static void FollowMenuSettings(TMP_Text tmp, float? overlapTargetSpacing = null)
        {
            if (tmp == null)
                return;

            float targetSpacing = overlapTargetSpacing ?? (-8f + characterDistance);
            if (redactText)
                targetSpacing -= 3f;

            if (!Mathf.Approximately(tmp.characterSpacing, targetSpacing))
                tmp.characterSpacing = targetSpacing;

            if (outlineText && tmp.SupportsOutline())
            {
                const float outlineWidth = 0.2f;

                if (!Mathf.Approximately(tmp.outlineWidth, outlineWidth))
                    tmp.outlineWidth = outlineWidth;

                if (tmp.outlineColor != Color.black)
                    tmp.outlineColor = Color.black;
            }
            else if (tmp.SupportsOutline() && !Mathf.Approximately(tmp.outlineWidth, 0f))
                tmp.outlineWidth = 0f;

            FontStyles targetStyle = tmp.fontStyle;

            if (underlineText)
                targetStyle |= FontStyles.Underline;

            if (smallCapsText)
                targetStyle |= FontStyles.SmallCaps;

            if (strikethroughText)
                targetStyle |= FontStyles.Strikethrough;

            if (tmp.fontStyle != targetStyle)
                tmp.fontStyle = targetStyle;
        }

        /// Applies menu appearance settings to the specified canvas object, such as outlining, based on
        /// current configuration.
        /// <param name="canvasObject">The canvas object to which the menu appearance settings will be applied.</param>
        public static void FollowMenuSettings(MaskableGraphic canvasObject)
        {
            if (outlineText)
                OutlineCanvasObject(canvasObject);
        }

        /// Hashes the input string using SHA256 and returns the hexadecimal representation.
        /// <param name="input">Input string to be hashed.</param>
        /// <returns>Output hashed string.</returns>
        public static string GetSHA256(string input)
        {
            using SHA256 sha256 = SHA256.Create();
            byte[] bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(input));
            StringBuilder stringBuilder = new StringBuilder();

            foreach (byte b in bytes)
                stringBuilder.Append(b.ToString("x2"));

            return stringBuilder.ToString();
        }

        /// Returns the current UTC timestamp formatted as an ISO 8601 string.
        /// <returns>A string representing the current UTC date and time in ISO 8601 format.</returns>
        public static string CurrentTimestamp()
        {
            DateTime utcNow = DateTime.UtcNow;
            return utcNow.ToString("o");
        }

        public static string ColorToHex(Color color) =>
            ColorUtility.ToHtmlStringRGB(color);

        public static Color HexToColor(string hex)
        {
            return !ColorUtility.TryParseHtmlString(hex, out var color) ? Color.black : color;
        }

        private static readonly Regex noRichtextTagsRegex = new Regex("<.*?>", RegexOptions.IgnoreCase);
        public static string NoRichtextTags(string input, string replace = "")
        {
            return noRichtextTagsRegex.Replace(input, replace);
        }

        public static bool vibrantColors;
        public static string FixTMProTags(string input)
        {
            if (vibrantColors)
                return input;

            input = input.Replace("<color=green>", "<color=#008000>");
            input = input.Replace("<color=purple>", "<color=#800080>");

            return input;
        }

        private static readonly Regex noColorTagsRegex = new Regex(@"<color=.*?>|</color>", RegexOptions.IgnoreCase);
        public static string NoColorTags(string input, string replace = "")
        {
            return noColorTagsRegex.Replace(input, replace);
        }

        public static string RowDescription(ButtonInfo info)
        {
            string source = TelemetryClient.IsModDisabled(info, out string disabledReason)
                ? $"Disabled: {disabledReason}"
                : info.toolTip;

            if (string.IsNullOrWhiteSpace(source))
                return string.Empty;

            if (source.StartsWith("This button doesn't have a tooltip", StringComparison.OrdinalIgnoreCase))
                return string.Empty;

            string text = NoColorTags(source).Replace("\r", " ").Replace("\n", " ").Trim();

            while (text.Contains("  "))
                text = text.Replace("  ", " ");

            if (text.EndsWith("."))
                text = text.Substring(0, text.Length - 1);

            const int limit = 68;

            if (text.Length > limit)
            {
                int cut = text.LastIndexOf(' ', limit);

                if (cut < limit / 2)
                    cut = limit;

                text = text.Substring(0, cut).TrimEnd() + "…";
            }

            return text;
        }

        public static bool SetButtonEnabled(string buttonText, bool value)
        {
            ButtonInfo target = Buttons.GetIndex(buttonText);

            if (target == null || target.label || !target.isTogglable)
                return false;

            if (target.enabled == value)
                return true;

            Toggle(buttonText, false);
            return true;
        }

        public static ButtonInfo[] SearchedRowSource()
        {
            List<ButtonInfo> found = new List<ButtonInfo>();

            if (nonGlobalSearch && Buttons.CurrentCategoryName != "Main")
            {
                foreach (ButtonInfo info in Buttons.buttons[Buttons.CurrentCategoryIndex])
                {
                    try
                    {
                        List<string> texts = info.aliases == null ? new List<string>() : info.aliases.ToList();
                        texts.Add(info.overlapText ?? info.buttonText);

                        if (texts.Any(text => text.ClearTags().Replace(" ", "").ToLower()
                            .Contains(keyboardInput.Replace(" ", "").ToLower())))
                            found.Add(info);
                    }
                    catch { }
                }

                return found.ToArray();
            }

            foreach (ButtonInfo[] list in Buttons.buttons)
            {
                foreach (ButtonInfo info in list)
                {
                    try
                    {
                        if ((info.detected && !allowDetected) || (info.buttonText.Contains("Admin Cosmetics") && !Admin.IsAdmin()))
                            continue;

                        List<string> texts = info.aliases == null ? new List<string>() : info.aliases.ToList();
                        texts.Add(info.overlapText ?? info.buttonText);

                        if (texts.Any(text => text.ClearTags().Replace(" ", "").ToLower()
                            .Contains(keyboardInput.Replace(" ", "").ToLower())))
                            found.Add(info);
                    }
                    catch { }
                }
            }

            return found.ToArray();
        }

        private static Gradient richtextGradientGradient = new Gradient();
        public static string RichtextGradient(string input, GradientColorKey[] Colors)
        {
            richtextGradientGradient ??= new Gradient();
            richtextGradientGradient.colorKeys = Colors;

            char[] chars = input.ToCharArray();
            StringBuilder finalOutput = new StringBuilder();
            for (int i = 0; i < chars.Length; i++)
            {
                char character = chars[i];
                Color characterColor = richtextGradientGradient.Evaluate((Time.time / 2f + i / 25f) % 1f);
                finalOutput.Append("<color=#").Append(ColorToHex(characterColor)).Append('>').Append(character).Append("</color>");
            }

            return finalOutput.ToString();
        }

        public static Color BrightenColor(Color color, float intensity = 0.5f)
        {
            Color.RGBToHSV(color, out float h, out float s, out float v);
            v = Mathf.Clamp01(v + (1f - v) * intensity * 1.2f);
            s = Mathf.Clamp01(s * (1f - intensity * 0.3f));
            return Color.HSVToRGB(h, s, v);
        }

        public static Color DarkenColor(Color color, float intensity = 0.5f) =>
            new Color(color.r * intensity, color.g * intensity, color.b * intensity, color.a);

        public static bool inRoomStatus;
        public static string lastRoom;

        public static string CleanPlayerName(string input, int length = 12)
        {
            input = NoRichtextTags(input);

            if (input.Length > length)
                input = input[..(length - 1)];

            return input;
        }

        private static void OnJoinRoom()
        {
            if (inRoomStatus)
                return;

            inRoomStatus = true;
            lastRoom = PhotonNetwork.CurrentRoom.Name;

            SessionLog.NotifyJoined();
            RoomHistory.OnJoinRoom(lastRoom);

            if (!disableRoomNotifications)
                NotificationManager.SendNotification($"<color=grey>[</color><color=blue>JOIN ROOM</color><color=grey>]</color> Room Code: {lastRoom}");

            OnMasterClientSwitch(NetworkSystem.Instance.MasterClient);
            PublicRoomGuard.OnJoinRoom();
            RPCProtection();
        }

        private static void OnLeaveRoom()
        {
            latestJoinedPlayer = null;
            Movement.ResetAutoHide();
            Movement.ResetSinkingRig();
            Visuals.ClearPlayerExtras();
            if (!inRoomStatus)
                return;

            inRoomStatus = false;

            SessionLog.LogSessionEnd();
            RoomHistory.RoomLog.EndRoom();

            if (clearNotificationsOnDisconnect)
                NotificationManager.ClearAllNotifications();

            if (!disableRoomNotifications)
                NotificationManager.SendNotification($"<color=grey>[</color><color=blue>LEAVE ROOM</color><color=grey>]</color> Room Code: {lastRoom}");

            RPCProtection();
            try
            {
                foreach (var rig in playerPing.Keys.ToList())
                {
                    if (rig == null || !rig.Active())
                        playerPing.Remove(rig);
                }
            } catch { }
        }

        private static void OnMasterClientSwitch(NetPlayer masterClient)
        {
            if (disableMasterClientNotifications)
                return;

            ButtonInfo masterLabel = Buttons.GetIndex("MasterLabel");
            if (masterLabel == null)
                return;

            if (NetworkSystem.Instance.IsMasterClient)
            {
                masterLabel.overlapText = "You are master client.";
                NotificationManager.SendNotification("<color=grey>[</color><color=purple>MASTER</color><color=grey>]</color> You are now master client.");
            }
            else
                masterLabel.overlapText = "You are not master client.";
        }

        private static void OnPlayerJoin(NetPlayer Player)
        {
            if (Player != NetworkSystem.Instance.LocalPlayer)
            {
                latestJoinedPlayer = Player;
                try { RoomHistory.RoomLog.PlayerJoined(Player.GetPlayer()); } catch { }
                if (!disablePlayerNotifications)
                    NotificationManager.SendNotification($"<color=grey>[</color><color=green>JOIN</color><color=grey>]</color> Name: {CleanPlayerName(Player.NickName)}");
            }
        }

        private static void OnPlayerLeave(NetPlayer Player)
        {
            try { RoomHistory.RoomLog.PlayerLeft(Player.GetPlayer()); } catch { }
            if (Player != NetworkSystem.Instance.LocalPlayer && !disablePlayerNotifications)
                NotificationManager.SendNotification($"<color=grey>[</color><color=red>LEAVE</color><color=grey>]</color> Name: {CleanPlayerName(Player.NickName)}");

            if (latestJoinedPlayer == Player)
                latestJoinedPlayer = null;

            /// we can't use GetPlayer if they already left so clean up instead
            List<VRRig> keysToRemove = new List<VRRig>();
            foreach (var key in playerPing.Keys)
            {
                if (key == null) keysToRemove.Add(key);
            }
            foreach (var key in keysToRemove)
            {
                playerPing.Remove(key);
            }
            try
            {
                Visuals.CleanupPlayerLeave(Player);
            } catch { }
        }

        public static Vector3 ServerSyncPos;
        public static Vector3 ServerSyncLeftHandPos;
        public static Vector3 ServerSyncRightHandPos;

        public static Vector3 ServerPos;
        public static Vector3 ServerLeftHandPos;
        public static Vector3 ServerRightHandPos;

        private static void OnSerialize()
        {
            ServerSyncPos = VRRig.LocalRig?.transform.position ?? ServerSyncPos;
            ServerSyncLeftHandPos = VRRig.LocalRig?.leftHand?.rigTarget?.transform.position ?? ServerSyncLeftHandPos;
            ServerSyncRightHandPos = VRRig.LocalRig?.rightHand?.rigTarget?.transform.position ?? ServerSyncRightHandPos;
        }

        public static readonly Dictionary<VRRig, int> playerPing = new Dictionary<VRRig, int>();
        private static void OnPlayerSerialize(VRRig rig) =>
            playerPing[rig] = rig.GetTruePing();

        /// Serializes multiple PhotonViews owned by the local player, with optional filtering and timing adjustments.
        /// <param name="exclude">If true, serializes all owned PhotonViews except those in the viewFilter; if false, serializes only those in
        /// the viewFilter.</param>
        /// <param name="viewFilter">An array of PhotonViews to include or exclude from serialization, depending on the exclude parameter.</param>
        /// <param name="timeOffset">An integer offset to apply to the serialization time.</param>
        /// <param name="delay">A delay in seconds before serialization is sent.</param>
        public static void MassSerialize(bool exclude = false, PhotonView[] viewFilter = null, int timeOffset = 0, float delay = 0f)
        {
            if (!PhotonNetwork.InRoom)
                return;

            viewFilter ??= Array.Empty<PhotonView>();

            NonAllocDictionary<int, PhotonView> photonViewList = PhotonNetwork.photonViewList;
            List<PhotonView> viewsToSerialize = new List<PhotonView>();

            List<int> filteredViewIDs = viewFilter.Select(view => view.ViewID).ToList();

            foreach (PhotonView photonView in photonViewList.Values)
            {
                if (!photonView.IsMine || photonView.Synchronization == ViewSynchronization.Off || !photonView.isActiveAndEnabled || PhotonNetwork.blockedSendingGroups.Contains(photonView.Group))
                    continue;

                if (exclude)
                {
                    if (!filteredViewIDs.Contains(photonView.ViewID))
                        viewsToSerialize.Add(photonView);
                }
                else
                {
                    if (filteredViewIDs.Contains(photonView.ViewID))
                        viewsToSerialize.Add(photonView);
                }
            }

            foreach (PhotonView view in viewsToSerialize)
                SendSerialize(view, null, timeOffset, delay);
        }

        /// Serializes and sends the state of a PhotonView to other clients in the room, with optional event options,
        /// time offset, and delay.
        /// <param name="pv">The PhotonView to serialize and send.</param>
        /// <param name="options">Optional RaiseEventOptions to customize event sending.</param>
        /// <param name="timeOffset">Optional time offset to apply to the event timestamp.</param>
        /// <param name="delay">Optional delay in seconds before sending the event.</param>
        public static void SendSerialize(PhotonView pv, RaiseEventOptions options = null, int timeOffset = 0, float delay = 0f)
        {
            if (!PhotonNetwork.InRoom)
                return;

            if (pv == null)
            {
                LogManager.LogError("PhotonView is null. Cannot serialize.");
                return;
            }

            List<object> serializedData = PhotonNetwork.OnSerializeWrite(pv);

            PhotonNetwork.RaiseEventBatch raiseEventBatch = new PhotonNetwork.RaiseEventBatch();

            bool mixedReliable = pv.mixedModeIsReliable;
            raiseEventBatch.Reliable = pv.Synchronization == ViewSynchronization.ReliableDeltaCompressed || mixedReliable;
            raiseEventBatch.Group = pv.Group;

            IDictionary dictionary = PhotonNetwork.serializeViewBatches;

            PhotonNetwork.SerializeViewBatch serializeViewBatch = new PhotonNetwork.SerializeViewBatch(raiseEventBatch, 2);

            if (!dictionary.Contains(raiseEventBatch))
                dictionary[raiseEventBatch] = serializeViewBatch;

            serializeViewBatch.Add(serializedData);

            RaiseEventOptions sendOptions = PhotonNetwork.serializeRaiseEvOptions;
            RaiseEventOptions finalOptions = options != null ? new RaiseEventOptions
            {
                CachingOption = sendOptions.CachingOption,
                Flags = sendOptions.Flags,
                InterestGroup = sendOptions.InterestGroup,
                TargetActors = options.TargetActors,
                Receivers = options.Receivers
            } : sendOptions;

            bool reliable = serializeViewBatch.Batch.Reliable;
            List<object> objectUpdate = serializeViewBatch.ObjectUpdates;
            byte currentLevelPrefix = PhotonNetwork.currentLevelPrefix;

            objectUpdate[0] = PhotonNetwork.ServerTimestamp + timeOffset;
            objectUpdate[1] = currentLevelPrefix != 0 ? (object)currentLevelPrefix : null;

            if (delay <= 0f)
                PhotonNetwork.NetworkingClient.OpRaiseEvent((byte)(reliable ? 206 : 201), objectUpdate, finalOptions,
                    reliable ? SendOptions.SendReliable : SendOptions.SendUnreliable);
            else
            {
                objectUpdate = new List<object>(objectUpdate);
                CoroutineManager.instance.StartCoroutine(SerializationDelay(() =>
                    PhotonNetwork.NetworkingClient.OpRaiseEvent((byte)(reliable ? 206 : 201), objectUpdate, finalOptions,
                        reliable ? SendOptions.SendReliable : SendOptions.SendUnreliable), delay));
            }

            serializeViewBatch.Clear();
        }

        public static IEnumerator SerializationDelay(Action action, float delay)
        {
            yield return new WaitForSeconds(delay);
            action?.Invoke();
        }

        public static void TeleportPlayer(Vector3 pos, bool keepVelocity = false) // Prevents your hands from getting stuck on trees
        {
            GTPlayer.Instance.TeleportTo(World2Player(pos), GTPlayer.Instance.transform.rotation, keepVelocity);
            VRRig.LocalRig.transform.position = pos;

            closePosition = Vector3.zero;
            Movement.lastPosition = Vector3.zero;
            if (VRKeyboard == null) return;
            VRKeyboard.transform.position = GorillaTagger.Instance.bodyCollider.transform.position;
            VRKeyboard.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;
        }

        public static void TeleportPlayer(Transform transform, bool matchDestinationRotation = true, bool maintainVelocity = true)
        {
            GTPlayer.Instance.TeleportTo(transform, matchDestinationRotation, maintainVelocity);
            closePosition = Vector3.zero;
            Movement.lastPosition = Vector3.zero;
            if (VRKeyboard == null) return;
            VRKeyboard.transform.position = GorillaTagger.Instance.bodyCollider.transform.position;
            VRKeyboard.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;
        }

        public static void SetRotation(Quaternion rotation) =>
            SetRotation(rotation.y);

        public static void SetRotation(float rotation) =>
           GTPlayer.Instance.Turn(rotation - GTPlayer.Instance.mainCamera.transform.eulerAngles.y);

        [Obsolete("GetIndex is obsolete. Use Buttons.GetIndex instead.")]
        public static ButtonInfo GetIndex(string buttonText) =>
            Buttons.GetIndex(buttonText);

        [Obsolete("GetCategory is obsolete. Use Buttons.GetCategory instead.")]
        public static int GetCategory(string categoryName) =>
            Buttons.GetCategory(categoryName);

        [Obsolete("AddCategory is obsolete. Use Buttons.AddCategory instead.")]
        public static int AddCategory(string categoryName) =>
            Buttons.AddCategory(categoryName);

        [Obsolete("RemoveCategory is obsolete. Use Buttons.RemoveCategory instead.")]
        public static void RemoveCategory(string categoryName) =>
            Buttons.RemoveCategory(categoryName);

        [Obsolete("AddButton is obsolete. Use Buttons.AddButton instead.")]
        public static void AddButton(int category, ButtonInfo button, int index = -1) =>
            Buttons.AddButton(category, button, index);

        [Obsolete("AddButtons is obsolete. Use Buttons.AddButtons instead.")]
        public static void AddButtons(int category, ButtonInfo[] buttons, int index = -1) =>
            Buttons.AddButtons(category, buttons, index);

        [Obsolete("RemoveButton is obsolete. Use Buttons.RemoveButton instead.")]
        public static void RemoveButton(int category, string name, int index = -1) =>
            Buttons.RemoveButton(category, name, index);

        public static void ReloadMenu()
        {
            if (menu != null)
            {
                if (!clickGUI && liveRoot == menu && canvasObj && canvasObj.transform.parent == menu.transform)
                    BuildMenu(true);
                else
                {
                    Destroy(menu);
                    menu = null;
                    CreateMenu();
                }
            }

            if (reference == null) return;
            Destroy(reference);
            reference = null;

            CreateReference();
        }

        public static void ChangeName(string PlayerName, bool noColor = false)
        {
            GorillaComputer.instance.currentName = PlayerName;

            GorillaComputer.instance.SetLocalNameTagText(GorillaComputer.instance.currentName);
            GorillaComputer.instance.savedName = GorillaComputer.instance.currentName;
            PlayerPrefs.SetString("playerName", GorillaComputer.instance.currentName);
            PlayerPrefs.Save();

            PhotonNetwork.LocalPlayer.NickName = PlayerName;

            if (noColor) return;
            try
            {
                if (!GorillaComputer.instance.friendJoinCollider.playerIDsCurrentlyTouching.Contains(PhotonNetwork
                        .LocalPlayer.UserId) &&
                    !CosmeticWardrobeProximityDetector.IsUserNearWardrobe(PhotonNetwork.LocalPlayer.ActorNumber)) return;
                GorillaTagger.Instance.myVRRig.SendRPC("RPC_InitializeNoobMaterial", RpcTarget.All, VRRig.LocalRig.playerColor.r, VRRig.LocalRig.playerColor.g, VRRig.LocalRig.playerColor.b);
                RPCProtection();
            }
            catch { }
        }

        public static void ChangeColor(Color color, object target = null)
        {
            PlayerPrefs.SetFloat("redValue", Mathf.Clamp(color.r, 0f, 1f));
            PlayerPrefs.SetFloat("greenValue", Mathf.Clamp(color.g, 0f, 1f));
            PlayerPrefs.SetFloat("blueValue", Mathf.Clamp(color.b, 0f, 1f));

            GorillaTagger.Instance.UpdateColor(color.r, color.g, color.b);
            PlayerPrefs.Save();

            try
            {
                switch (target)
                {
                    case null:
                        GorillaTagger.Instance.myVRRig.SendRPC("RPC_InitializeNoobMaterial", RpcTarget.All, color.r, color.g, color.b);
                        break;
                    case NetPlayer player:
                        GorillaTagger.Instance.myVRRig.SendRPC("RPC_InitializeNoobMaterial", player, color.r, color.g, color.b);
                        break;
                    case RpcTarget targets:
                        GorillaTagger.Instance.myVRRig.SendRPC("RPC_InitializeNoobMaterial", targets, color.r, color.g, color.b);
                        break;
                }

                RPCProtection();
            } catch { }
        }

        public static void PlayLocalTap(int soundIndex, bool isLeft, float volume)
        {
            if (VRRig.LocalRig != null && VRRig.LocalRig.enabled)
            {
                try
                {
                    VRRig.LocalRig.PlayHandTapLocal(soundIndex, isLeft, volume);
                    return;
                }
                catch { }
            }

            try
            {
                if (GTPlayer.Instance?.materialData != null && soundIndex >= 0 && soundIndex < GTPlayer.Instance.materialData.Count)
                {
                    AudioClip clip = GTPlayer.Instance.materialData[soundIndex].audio;
                    if (clip != null) Play2DAudio(clip, volume);
                }
            }
            catch { }
        }

        public static void PlayButtonSound(string buttonText = null, bool overlapHand = false, bool leftOverlap = false)
        {
            bool archiveRightHand = rightHand;
            if (overlapHand)
                rightHand = leftOverlap;
            try
            {
                if (doButtonsVibrate)
                    GorillaTagger.Instance.StartVibration(rightHand, GorillaTagger.Instance.tagHapticStrength / 2f, GorillaTagger.Instance.tagHapticDuration / 2f);

                VRRig rig = VRRig.LocalRig ?? GorillaTagger.Instance?.offlineVRRig;
                bool rigActive = rig != null && rig.enabled;

                if (MenuTheme.Selected != ThemeId.Original)
                {
                    rightHand = archiveRightHand;
                    if (MenuTheme.Selected == ThemeId.Sakura)
                        Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/Notifications/pop.ogg",
                            "Audio/Menu/Notifications/pop.ogg"), buttonClickVolume / 10f);
                    else
                        PlayLocalTap(8, overlapHand ? leftOverlap : rightHand, buttonClickVolume / 10f);
                    return;
                }

                if (themeType == 69)
                {
                    AudioSource audioSource = rigActive ? (rightHand ? rig.leftHandPlayer : rig.rightHandPlayer) : null;
                    if (audioSource != null && audioSource.isActiveAndEnabled)
                    {
                        audioSource.volume = buttonClickVolume / 10f;
                        audioSource.PlayOneShot(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/Buttons/poopsound.ogg", "Audio/Menu/Buttons/poopsound.ogg"), 5f);
                    }
                    else
                        Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/Buttons/poopsound.ogg", "Audio/Menu/Buttons/poopsound.ogg"), buttonClickVolume / 10f);
                    rightHand = archiveRightHand;
                    return;
                }

                if (exclusivePageSounds && buttonText != null && (buttonText == "PreviousPage" || buttonText == "NextPage"))
                {
                    string url = buttonText == "PreviousPage" ? "prev.ogg" : buttonText == "NextPage" ? "next.ogg" : null;
                    if (url != null) Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/{url}", $"Audio/Menu/{url}"), buttonClickVolume / 10f);
                    rightHand = archiveRightHand;
                    return;
                }

                if (buttonClickIndex <= 3 || buttonClickIndex == 11 || buttonClickIndex == 25)
                {
                    PlayLocalTap(buttonClickSound, rightHand, buttonClickVolume / 10f);
                    if (PhotonNetwork.InRoom && serversidedButtonSounds && rigActive && GorillaTagger.Instance?.myVRRig != null)
                    {
                        GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", RpcTarget.Others, buttonClickSound, rightHand, buttonClickVolume / 10f);
                        RPCProtection();
                    }
                }
                else
                {
                    Dictionary<int, string> namesToIds = new Dictionary<int, string>
                    {
                        { 4, "creamy" },
                        { 5, "anthrax" },
                        { 6, "leverdown" },
                        { 7, "click" },
                        { 8, "rr" },
                        { 9, "watch" },
                        { 10, "membrane" },
                        { 12, "wall" },
                        { 13, "slider" },
                        { 14, "can" },
                        { 15, "cut" },
                        { 16, "creamy2" },
                        { 17, "robloxbutton" },
                        { 18, "robloxtick" },
                        { 19, "mouse" },
                        { 20, "valve" },
                        { 21, "nintendo" },
                        { 22, "windows" },
                        { 23, "destiny" },
                        { 24, "untitled" },
                        { 26, "dog" },
                        { 27, "gmod" },
                        { 28, "undo" },
                        { 29, "hl1" },
                        { 30, "mine" },
                        { 31, "sensation" },
                        { 32, "poopsound" },
                    };

                    try
                    {
                        ButtonInfo button = Buttons.GetIndex(buttonText);
                        if (button != null)
                        {
                            if (button.isTogglable)
                                namesToIds[6] = button.enabled ? "leverup" : "leverdown";
                        }
                    }
                    catch { }

                    if (namesToIds.TryGetValue(buttonClickIndex, out string soundName))
                    {
                        AudioSource audioSource = rightHand ? rig?.leftHandPlayer : rig?.rightHandPlayer;
                        float volumeScale = (buttonClickIndex == 32) ? 5f : 1f;
                        if (audioSource != null && audioSource.isActiveAndEnabled)
                        {
                            audioSource.volume = buttonClickVolume / 10f;
                            audioSource.PlayOneShot(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/Buttons/{soundName}.ogg", $"Audio/Menu/Buttons/{soundName}.ogg"), volumeScale);
                        }
                        else
                            Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/Buttons/{soundName}.ogg", $"Audio/Menu/Buttons/{soundName}.ogg"), buttonClickVolume / 10f);
                    }
                }
            } catch { }
            rightHand = archiveRightHand;
        }

        private static int? noInvisLayerMask;
        public static int NoInvisLayerMask()
        {
            if (noInvisLayerMask == null)
            {
                int mask = 0;
                string[] ignored = { "TransparentFX", "Ignore Raycast", "Zone", "Gorilla Trigger", "Gorilla Boundary", "GorillaCosmetics", "GorillaParticle", "UI" };
                for (int i = 0; i < ignored.Length; i++)
                {
                    int layer = LayerMask.NameToLayer(ignored[i]);
                    if (layer >= 0)
                        mask |= 1 << layer;
                }
                noInvisLayerMask = ~mask;
            }

            return noInvisLayerMask ?? GTPlayer.Instance.locomotionEnabledLayers;
        }

        /// Toggles the state or performs the associated action for the specified button, such as navigating pages,
        /// toggling mods, or updating quick actions and favorites.
        /// <remarks>This method supports a variety of button actions, including page navigation
        /// ("PreviousPage", "NextPage"), toggling mod states, managing quick actions and favorites, and handling custom
        /// bindings. Some actions may trigger notifications or require specific permissions, especially when invoked
        /// from the menu. If the specified button text does not correspond to a known button, an error is
        /// logged.</remarks>
        /// <param name="buttonText">The text identifier of the button to toggle or activate. This determines which action or toggle operation is
        /// performed.</param>
        /// <param name="fromMenu">true to indicate the toggle was initiated from the menu interface; otherwise, false. Affects notification
        /// display and certain toggle behaviors.</param>
        /// <param name="ignoreForce">true to bypass force-related checks and restrictions during the toggle operation; otherwise, false.</param>
        public static void Toggle(string buttonText, bool fromMenu = false, bool ignoreForce = false)
        {
            if (NoticePending && (fromMenu || buttonText == "Accept Prompt" || buttonText == "Decline Prompt" || buttonText == "Global Return"))
            {
                bool reread = noticeStage == 1 && buttonText == "Decline Prompt";
                if (!fromMenu || (!reread && buttonText != "Accept Prompt") || !menu || Time.unscaledTime < nextNoticeClick) return;
                nextNoticeClick = Time.unscaledTime + .45f;
                noticeStage = reread ? 0 : noticeStage + 1;
                if (noticeStage >= 2)
                    try { Directory.CreateDirectory(PluginInfo.BaseDirectory); File.WriteAllText(NoticeAcceptedPath, "accepted"); } catch { }
                joystickButtonSelected = 0;
                if (!clickGUI) ReloadMenu();
                return;
            }
            if (ThemeBrowser.Handle(buttonText)) return;
            ButtonInfo changedToggle = null;
            switch (buttonText)
            {
                case RebornPanels.MasterButton:
                    RebornPanels.InspectMaster();
                    break;
                case "PreviousPage":
                {
                    if (dynamicAnimations)
                        lastClickedName = "PreviousPage";

                    pageNumber--;
                    if (pageNumber < 0)
                        pageNumber = LastPage;
                    break;
                }
                case "NextPage":
                {
                    if (dynamicAnimations)
                        lastClickedName = "NextPage";

                    pageNumber++;
                    pageNumber %= LastPage + 1;
                    break;
                }
                default:
                {
                    ButtonInfo target = Buttons.GetIndex(buttonText);
                    if (target != null)
                    {
                        string newIndicator = " <color=grey>[</color><color=green>New</color><color=grey>]</color>";
                        if (target.overlapText != null && target.overlapText.Contains(newIndicator))
                        {
                            target.overlapText = target.overlapText.Replace(newIndicator, "");
                            if (target.overlapText == target.buttonText)
                                target.overlapText = target.buttonText;
                        }

                        if (target.label)
                            return;

                        switch (fromMenu)
                        {
                            case true when !inTextInput && !isSearching && !ignoreForce && ((menuButtonIndex != 4 && (leftJoystickClick || rightJoystickClick)) || (!IsMenuOpenButton("B") && ((Keyboard.current != null && Keyboard.current.bKey.isPressed) || Input.GetKey(KeyCode.B)))) && !target.buttonText.StartsWith("Exit ") && !target.buttonText.StartsWith("Keybind ") && target.buttonText != "Clear All Keybinds" && target.buttonText != "Non-Toggle Keybinds" && target.buttonText != "Overwrite Keybinds" && target.buttonText != "Keybind Settings":
                            {
                                HandleKeybindTrigger(target);
                                break;
                            }
                            case true when !ignoreForce && IsFavoriteInput():
                            {
                                if (IsRebinding)
                                {
                                    if (target.rebindKey != null)
                                    {
                                        target.rebindKey = null;
                                        PlayLocalTap(48, rightHand, 0.4f);
                                        NotificationManager.SendNotification("<color=grey>[</color><color=purple>REBINDS</color><color=grey>]</color> Successfully rebinded mod to default.");
                                    }
                                    else
                                    {
                                        target.rebindKey = BindInput;
                                        PlayLocalTap(50, rightHand, 0.4f);
                                        NotificationManager.SendNotification($"<color=grey>[</color><color=purple>BINDS</color><color=grey>]</color> Successfully rebinded mod to {BindInput}.");
                                    }
                                }
                                else
                                {
                                    if (target.buttonText != "Exit Favorite Mods")
                                    {
                                        if (favorites.Contains(target.buttonText))
                                        {
                                            favorites.Remove(target.buttonText);
                                            PlayLocalTap(48, rightHand, 0.4f);

                                            NotificationManager.SendNotification("<color=grey>[</color><color=yellow>FAVORITES</color><color=grey>]</color> Removed from favorites.");
                                        }
                                        else
                                        {
                                            favorites.Add(target.buttonText);
                                            PlayLocalTap(50, rightHand, 0.4f);

                                            NotificationManager.SendNotification("<color=grey>[</color><color=yellow>FAVORITES</color><color=grey>]</color> Added to favorites.");
                                        }
                                    }
                                }

                                break;
                            }
                            case true when !ignoreForce && menuButtonIndex != 3 && leftTrigger > 0.5f && !joystickMenu:
                            {
                                if (!quickActions.Contains(target.buttonText))
                                {
                                    quickActions.Add(target.buttonText);
                                    PlayLocalTap(50, rightHand, 0.4f);

                                    NotificationManager.SendNotification("<color=grey>[</color><color=purple>QUICK ACTIONS</color><color=grey>]</color> Added quick action button.");
                                } else
                                {
                                    quickActions.Remove(target.buttonText);
                                    PlayLocalTap(48, rightHand, 0.4f);
                                    
                                    NotificationManager.SendNotification("<color=grey>[</color><color=purple>QUICK ACTIONS</color><color=grey>]</color> Removed quick action button.");
                                }

                                break;
                            }
                            case true when target.detected && !allowDetected:
                            {
                                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> This mod is detected and requires permission to run.");
                                break;
                            }
                            default:
                            {
                                if ((!target.enabled || !target.isTogglable) && TelemetryClient.IsModDisabled(target, out string disabledReason))
                                {
                                    target.enabled = false;
                                    NotificationManager.SendNotification($"<color=grey>[</color><color=red>DISABLED</color><color=grey>]</color> {NoRichtextTags(target.buttonText)}: {disabledReason}");
                                    return;
                                }
                                if (target.isTogglable)
                                {
                                    changedToggle = target;
                                    target.enabled = !target.enabled;
                                    Safety.LogModuleEvent(target.enabled ? "ENABLED" : "DISABLED", target.buttonText);
                                    if (target.enabled)
                                    {
                                        if (fromMenu)
                                            NotificationManager.SendNotification($"<color=grey>[</color><color=green>ENABLE</color><color=grey>]</color> {target.toolTip}");
                                        
                                        if (target.enableMethod != null)
                                            try { target.enableMethod.Invoke(); } catch (Exception exc) { LogManager.LogError(
                                                $"Error with mod enableMethod {target.buttonText} at {exc.StackTrace}: {exc.Message}"); }
                                    }
                                    else
                                    {
                                        if (fromMenu)
                                            NotificationManager.SendNotification($"<color=grey>[</color><color=red>DISABLE</color><color=grey>]</color> {target.toolTip}");
                                        
                                        if (target.disableMethod != null)
                                            try { target.disableMethod.Invoke(); } catch (Exception exc) { LogManager.LogError(
                                                $"Error with mod disableMethod {target.buttonText} at {exc.StackTrace}: {exc.Message}"); }
                                    }

                                    int enabledButtons = Buttons.buttons
                                        .SelectMany(list => list).Count(button => button.enabled);

                                    if (enabledButtons >= 50)
                                        AchievementManager.UnlockAchievement(new AchievementManager.Achievement
                                        {
                                            name = "Dedicated",
                                            description = "Enable 50 mods at the same time.",
                                            icon = "Images/Achievements/award.png"
                                        });

                                    if (enabledButtons >= 100)
                                        AchievementManager.UnlockAchievement(new AchievementManager.Achievement
                                        {
                                            name = "Too Dedicated",
                                            description = "Enable 100 mods at the same time.",
                                            icon = "Images/Achievements/red-award.png"
                                        });
                                }
                                else
                                {
                                    if (dynamicAnimations)
                                        lastClickedName = target.buttonText;

                                    Safety.LogModuleEvent("TRIGGERED", target.buttonText);

                                    if (fromMenu)
                                        NotificationManager.SendNotification("<color=grey>[</color><color=green>ENABLE</color><color=grey>]</color> " + target.toolTip);

                                    if (target.method != null)
                                        try { target.method.Invoke(); } catch (Exception exc) { LogManager.LogError(
                                            $"Error with mod {target.buttonText} at {exc.StackTrace}: {exc.Message}"); }
                                }

                                break;
                            }
                        }
                    }
                    else
                        LogManager.LogError($"{buttonText} does not exist");

                    break;
                }
            }

            if (isSearching && (themed != null || layout != null) && (themed?.Category ?? layout.Category) != Buttons.CurrentCategoryIndex)
                Settings.Search();
            if (changedToggle != null && RefreshToggle(changedToggle)) return;
            if ((buttonText == "NextPage" || buttonText == "PreviousPage") && RebindPage()) return;
            if (SamePage && Buttons.CurrentCategoryName == "Music Player" &&
                (buttonText == "Skip Track" || buttonText == "Previous Track" || buttonText == "Play / Pause"))
            {
                lastClickedName = "";
                return;
            }
            if (!clickGUI)
                ReloadMenu();
        }

        /// Toggles the state of the specified button using the provided button information.
        /// <param name="buttonInfo">An object containing information about the button to toggle. Cannot be null.</param>
        /// <param name="fromMenu">Indicates whether the toggle action was initiated from a menu. Set to <see langword="true"/> if triggered
        /// from a menu; otherwise, <see langword="false"/>.</param>
        /// <param name="ignoreForce">Indicates whether to ignore any force constraints when toggling the button. Set to <see langword="true"/> to
        /// ignore force constraints; otherwise, <see langword="false"/>.</param>
        private static bool IsFavoriteInput()
        {
            if (Mouse.current != null && Mouse.current.rightButton.isPressed && Mouse.current.leftButton.isPressed)
                return true;

            if (joystickMenu)
                return rightJoystick.y > 0.5f && leftTrigger > 0.5f;

            if (menuButtonIndex == 2)
                return false;

            bool menuHandIsRight = bothHands ? openedwithright : rightHand;
            return menuHandIsRight ? rightGrab : leftGrab;
        }

        public static void Toggle(ButtonInfo buttonInfo, bool fromMenu = false, bool ignoreForce = false) =>
            Toggle(buttonInfo.buttonText, fromMenu, ignoreForce);

        /// Toggles the incremental or decremental state of a button and updates its associated UI and behavior
        /// accordingly.
        /// <remarks>This method updates the button's visual indicator and triggers the corresponding
        /// enable or disable method for the button. If certain boost conditions are met, the action may be performed
        /// multiple times. A notification is displayed to inform the user of the action taken.</remarks>
        /// <param name="buttonText">The text label of the button to be toggled. This is used to identify the target button.</param>
        /// <param name="increment">true to apply the incremental action; false to apply the decremental action.</param>
        public static void ToggleIncremental(string buttonText, bool increment, bool reload = true)
        { 
            if (NoticePending) return;
            ButtonInfo target = Buttons.GetIndex(buttonText);
            if (target != null)
            {
                string newIndicator = " <color=grey>[</color><color=green>New</color><color=grey>]</color>";
                if (target.overlapText != null && target.overlapText.Contains(newIndicator))
                {
                    target.overlapText = target.overlapText.Replace(newIndicator, "");
                    if (target.overlapText == target.buttonText)
                        target.overlapText = target.buttonText;
                }

                if (target.label)
                    return;

                switch (true)
                {
                    case true when !inTextInput && !isSearching && ((menuButtonIndex != 4 && (leftJoystickClick || rightJoystickClick)) || (!IsMenuOpenButton("B") && ((Keyboard.current != null && Keyboard.current.bKey.isPressed) || Input.GetKey(KeyCode.B)))) && !target.buttonText.StartsWith("Exit ") && !target.buttonText.StartsWith("Keybind ") && target.buttonText != "Clear All Keybinds" && target.buttonText != "Non-Toggle Keybinds" && target.buttonText != "Overwrite Keybinds" && target.buttonText != "Keybind Settings":
                    {
                        HandleKeybindTrigger(target);
                        break;
                    }
                    case true when IsFavoriteInput():
                    {
                        if (IsRebinding)
                        {
                            if (target.rebindKey != null)
                            {
                                target.rebindKey = null;
                                PlayLocalTap(48, rightHand, 0.4f);
                                NotificationManager.SendNotification("<color=grey>[</color><color=purple>REBINDS</color><color=grey>]</color> Successfully rebinded mod to default.");
                            }
                            else
                            {
                                target.rebindKey = BindInput;
                                PlayLocalTap(50, rightHand, 0.4f);
                                NotificationManager.SendNotification($"<color=grey>[</color><color=purple>BINDS</color><color=grey>]</color> Successfully rebinded mod to {BindInput}.");
                            }
                        }
                        else
                        {
                            if (target.buttonText != "Exit Favorite Mods")
                            {
                                if (favorites.Contains(target.buttonText))
                                {
                                    favorites.Remove(target.buttonText);
                                    PlayLocalTap(48, rightHand, 0.4f);

                                    NotificationManager.SendNotification("<color=grey>[</color><color=yellow>FAVORITES</color><color=grey>]</color> Removed from favorites.");
                                }
                                else
                                {
                                    favorites.Add(target.buttonText);
                                    PlayLocalTap(50, rightHand, 0.4f);

                                    NotificationManager.SendNotification("<color=grey>[</color><color=yellow>FAVORITES</color><color=grey>]</color> Added to favorites.");
                                }
                            }
                        }

                        break;
                    }
                    case true when menuButtonIndex != 3 && leftTrigger > 0.5f && !joystickMenu:
                        {
                            if (!quickActions.Contains(target.buttonText))
                            {
                                quickActions.Add(target.buttonText);
                                PlayLocalTap(50, rightHand, 0.4f);

                                NotificationManager.SendNotification("<color=grey>[</color><color=purple>QUICK ACTIONS</color><color=grey>]</color> Added quick action button.");
                            }
                            else
                            {
                                quickActions.Remove(target.buttonText);
                                PlayLocalTap(48, rightHand, 0.4f);

                                NotificationManager.SendNotification("<color=grey>[</color><color=purple>QUICK ACTIONS</color><color=grey>]</color> Removed quick action button.");
                            }

                            break;
                        }
                    case true when target.detected && !allowDetected:
                        {
                            NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> This mod is detected and requires permission to run.");
                            break;
                        }
                    default:
                        {
                            if (TelemetryClient.IsModDisabled(target, out string disabledReason))
                            {
                                target.enabled = false;
                                NotificationManager.SendNotification($"<color=grey>[</color><color=red>DISABLED</color><color=grey>]</color> {NoRichtextTags(target.buttonText)}: {disabledReason}");
                                return;
                            }
                            if (dynamicAnimations)
                                lastClickedName = buttonText + (increment ? "+" : "-");

                            Safety.LogModuleEvent(increment ? "INCREMENT" : "DECREMENT", target.buttonText);

                            bool boost = incrementalBoost && rightGrab && buttonText != MenuTheme.Key;
                            if (increment)
                            {
                                NotificationManager.SendNotification($"<color=grey>[</color><color=green>INCREMENT</color><color=grey>]</color> {target.toolTip}");

                                if (boost)
                                    for (int i = 0; i < 5; i++)
                                    {
                                        if (target.enableMethod == null) continue;
                                        try { target.enableMethod.Invoke(); }
                                        catch (Exception exc)
                                        {
                                            LogManager.LogError(
                                                $"Error with mod enableMethod {target.buttonText} at {exc.StackTrace}: {exc.Message}");
                                        }
                                    }
                                else
                                    if (target.enableMethod != null)
                                    try { target.enableMethod.Invoke(); }
                                    catch (Exception exc)
                                    {
                                        LogManager.LogError(
                                        $"Error with mod enableMethod {target.buttonText} at {exc.StackTrace}: {exc.Message}");
                                    }
                            }
                            else
                            {
                                NotificationManager.SendNotification($"<color=grey>[</color><color=red>DECREMENT</color><color=grey>]</color> {target.toolTip}");

                                if (boost)
                                    for (int i = 0; i < 5; i++)
                                    {
                                        if (target.enableMethod == null) continue;
                                        if (target.disableMethod == null) continue;
                                        try { target.disableMethod.Invoke(); }
                                        catch (Exception exc)
                                        {
                                            LogManager.LogError(
                                                $"Error with mod disableMethod {target.buttonText} at {exc.StackTrace}: {exc.Message}");
                                        }
                                    }
                                else
                                    if (target.disableMethod != null)
                                    try { target.disableMethod.Invoke(); }
                                    catch (Exception exc)
                                    {
                                        LogManager.LogError(
                                        $"Error with mod disableMethod {target.buttonText} at {exc.StackTrace}: {exc.Message}");
                                    }
                            }

                            break;
                        }
                }
            }
            else
                LogManager.LogError($"{buttonText} does not exist");

            if (!clickGUI && reload)
                ReloadMenu();
        }

        public static IEnumerator DelayLoadPreferences()
        {
            yield return new WaitForSeconds(1);
            Settings.LoadPreferences();
        }

        public static void UnloadMenu()
        {
            liveRoot = null;
            liveRows.Clear();
            liveSource = null;
            layout = null;
            themed = null;
            RebornGun.Release();
            RebornNotices.Release();
            TranslationManager.Release();
            RebornPanels.ReleaseIcons();
            Fun.StopRandomMods();
            Movement.ResetAutoHide();
            Movement.ResetSinkingRig();
            Visuals.ClearPlayerExtras();
            ThemeBrowser.Release();
            ThemedMenu.Release();
            RebornLayout.Release();
            Visuals.OutlineInfoESP.Release();
            // Release the microphone and dispose the speech recognizers before the engine tears down,
            // leaving them alive through shutdown is what crashes the game on exit
            try { Settings.DictationOff(); }
            catch (Exception exception) { LogManager.LogError($"Failed to stop the voice assistant: {exception.Message}"); }

            Settings.Panic();
            CustomBoardManager.CustomBoardsEnabled = false;
            CustomBoardManager.CustomBoardFonts = false;

            if (NetworkSystem.Instance != null)
            {
                try { NetworkSystem.Instance.OnJoinedRoomEvent -= OnJoinRoom; } catch { }
                try { NetworkSystem.Instance.OnReturnedToSinglePlayer -= OnLeaveRoom; } catch { }
                try { NetworkSystem.Instance.OnMasterClientSwitchedEvent -= OnMasterClientSwitch; } catch { }
                try { NetworkSystem.Instance.OnPlayerJoined -= OnPlayerJoin; } catch { }
                try { NetworkSystem.Instance.OnPlayerLeft -= OnPlayerLeave; } catch { }
            }
            try { SerializePatch.OnSerialize -= OnSerialize; } catch { }
            try { PlayerSerializePatch.OnPlayerSerialize -= OnPlayerSerialize; } catch { }
            if (GorillaTagger.Instance != null)
            {
                try { GorillaTagger.OnPlayerSpawned(null); } catch { }
            }

            if (TelemetryObject != null)
                Destroy(TelemetryObject);

            if (NotificationManager.Instance != null)
            {
                Destroy(NotificationManager.Instance.canvas);
                Destroy(NotificationManager.arraylistText);
                Destroy(NotificationManager.notificationText);
                Destroy(NotificationManager.Instance.gameObject);
            }

            if (VRKeyboard != null)
            {
                Destroy(VRKeyboard);
                VRKeyboard = null;
            }

            if (CustomBoardManager.instance != null && CustomBoardManager.instance.motdTitle != null)
            {
                Destroy(CustomBoardManager.instance.motdTitle);
                CustomBoardManager.instance.motdTitle = null;
            }

            if (CustomBoardManager.instance != null && CustomBoardManager.instance.motdText != null)
            {
                Destroy(CustomBoardManager.instance.motdText);
                CustomBoardManager.instance.motdText = null;
            }

            if (menuBackground != null)
            {
                Destroy(menuBackground);
                menuBackground = null;
            }

            if (menu != null)
            {
                Destroy(menu);
                menu = null;
            }

            if (reference != null)
            {
                Destroy(reference);
                reference = null;
            }

            if (lKeyReference != null)
            {
                Destroy(lKeyReference);
                lKeyReference = null;
            }

            if (rKeyReference != null)
            {
                Destroy(rKeyReference);
                rKeyReference = null;
            }

            try
            {
                Visuals.ClearLinePool(true);
                Visuals.ClearNameTagPool(true);
                Visuals.ClearArrowPool(true);
                Visuals.ClearCustomESPs();
            }
            catch { }
            try
            {
                foreach (KeyValuePair<(long, float), GameObject> kv in Visuals.auraPool.ToList())
                {
                    if (kv.Value != null) Destroy(kv.Value);
                }
                Visuals.auraPool.Clear();
                foreach (KeyValuePair<(Vector3, Quaternion, Vector3), GameObject> kv in Visuals.cubePool.ToList())
                {
                    if (kv.Value != null) Destroy(kv.Value);
                }
                Visuals.cubePool.Clear();
                foreach (KeyValuePair<string, GameObject> kv in Visuals.labelDictionary.ToList())
                {
                    if (kv.Value != null) Destroy(kv.Value);
                }
                Visuals.labelDictionary.Clear();
            } catch { }
            try { cacheGradients.Clear(); } catch { }
            try { objectPool.Clear(); } catch { }
            try { typePool.Clear(); receiveTypeDelay.Clear(); } catch { }
            try { playerPing.Clear(); } catch { }
            try
            {
                if (GunPointer != null) Destroy(GunPointer);
                GunPointer = null;
                if (GunLine != null) { Destroy(GunLine.gameObject); GunLine = null; }
            } catch { }

            HasLoaded = false;
            hasLoadedPreferences = false;
            loadPreferencesTime = -1;

            if (Plugin.instance != null)
                Destroy(Plugin.instance);

            PatchHandler.UnpatchAll();
            try { WalkSimCursorPatch.Uninstall(); } catch { }
        }

        public static void InitializeFonts()
        {
            AgencyFB ??= LoadAsset<TMP_FontAsset>("Agency");
            FreeSans ??= LoadAsset<TMP_FontAsset>("FreeSans");
            Candara ??= LoadAsset<TMP_FontAsset>("Candara");
            ComicSans ??= LoadAsset<TMP_FontAsset>("ComicSans");
            CascadiaMono ??= LoadAsset<TMP_FontAsset>("CascadiaMono");
            Anton ??= LoadAsset<TMP_FontAsset>("Anton");
            Minecraft ??= LoadAsset<TMP_FontAsset>("Minecraft");
            MSGothic ??= LoadAsset<TMP_FontAsset>("MSGothic");
            OpenDyslexic ??= LoadAsset<TMP_FontAsset>("OpenDyslexic");
            SimSun ??= LoadAsset<TMP_FontAsset>("SimSun");
            Taiko ??= LoadAsset<TMP_FontAsset>("Taiko");
            Terminal ??= LoadAsset<TMP_FontAsset>("Terminal");
            Utopium ??= LoadAsset<TMP_FontAsset>("Utopium");
            DejaVuSans ??= LoadAsset<TMP_FontAsset>("DejaVuSans");

            foreach (TMP_FontAsset font in new[] { AgencyFB, FreeSans, Candara, ComicSans, 
                CascadiaMono, Anton, Minecraft, MSGothic, OpenDyslexic, SimSun, Taiko, 
                Terminal, Utopium, DejaVuSans })
            {
                if (!font || !LiberationSans || font == LiberationSans) continue;
                font.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                if (!font.fallbackFontAssetTable.Contains(LiberationSans))
                    font.fallbackFontAssetTable.Add(LiberationSans);
            }
        }

        // ReSharper disable once StaticMemberInitializerReferesToMemberBelow
        public static TMP_FontAsset activeFont = LiberationSans;
        public static FontStyles activeFontStyle = FontStyles.Italic;

        public static TMP_FontAsset AgencyFB;
        public static TMP_FontAsset FreeSans;
        public static TMP_FontAsset Candara;
        public static TMP_FontAsset ComicSans;
        public static TMP_FontAsset CascadiaMono;
        public static TMP_FontAsset Anton;
        public static TMP_FontAsset Minecraft;
        public static TMP_FontAsset MSGothic;
        public static TMP_FontAsset OpenDyslexic;
        public static TMP_FontAsset SimSun;
        public static TMP_FontAsset Taiko;
        public static TMP_FontAsset Terminal;
        public static TMP_FontAsset Utopium;
        public static TMP_FontAsset DejaVuSans;
        public static TMP_FontAsset LiberationSans = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

        // The variable warehouse
        public static string rat = @"
     _   _
    (q\_/p)
.-.  |. .|
   \ =\,/=
    )/ _ \  |\
   (/\):(/\  )\
jgs \_   _/ |Oo\
    `\""^""` `""`
";

        public static bool isOnPC;
        public static bool IsSteam = true;

        // Remote kill-switch (GET /menustatus). When the server reports menustatus=false
        // the menu refuses to open for everyone and shows why.
        public static bool MenuDisabled;
        private static float nextDisabledNoticeTime;

        public static bool HasLoaded;
        public static bool hasLoadedPreferences;
        public static bool allowDetected;
        public static float loadPreferencesTime;
        public static float playTime;
        public static int frameCount;
        public static float badAppleTime;

        public static bool thinMenu = true;
        public static bool longmenu;
        public static bool hidetitle;
        public static bool disorganized;
        public static bool flipMenu;
        public static bool shinyMenu;
        public static bool transparentMenu;
        public static bool crystallizeMenu;
        public static bool zeroGravityMenu;
        public static bool menuCollisions;
        public static bool dropOnRemove = true;
        public static bool shouldOutline;
        public static bool outlineText;
        public static bool underlineText;
        public static bool strikethroughText;
        public static bool smallCapsText;
        public static bool innerOutline;
        public static bool smoothLines;
        public static bool shouldRound;
        public static bool isMouseDown;
        public static bool openedwithright;
        public static bool oneHand;
        public static bool clickGUI;


        public static int _pageSize = 8;
        public static int PageSize
        {
            get => _pageSize - buttonOffset;
            set => _pageSize = value;
        }

        public static int DisplayedItemCount
        {
            get
            {
                int count = Buttons.buttons[Buttons.CurrentCategoryIndex].Length;

                if (Buttons.CurrentCategoryName == "Favorite Mods")
                    count = favorites.Count;

                if (Buttons.CurrentCategoryName == "Enabled Mods")
                {
                    var enabledMods = new List<string> { "Exit Enabled Mods" };

                    for (int i = 0; i < Buttons.buttons.Length && i < Buttons.categoryNames.Length; i++)
                    {
                        var buttonList = Buttons.buttons[i];
                        var category = Buttons.categoryNames[i];

                        bool skipSettings = hideSettings && category.Contains("Settings");
                        bool skipMacros = hideMacros && category.Contains("Macro");

                        if (skipSettings || skipMacros)
                            continue;

                        enabledMods.AddRange(from v in buttonList where v.enabled select v.buttonText);
                    }

                    count = enabledMods.Count;
                }

                if (Buttons.CurrentCategoryName == "Main")
                {
                    foreach (var button in Buttons.buttons[Buttons.CurrentCategoryIndex])
                    {
                        if (button.buttonText.Contains("Admin Cosmetics") && !Admin.IsAdmin())
                            count--;
                        else if (skipButtons.Contains(button.buttonText))
                            count--;
                    }
                }

                if (!isSearching) return count;
                {
                    List<ButtonInfo> searchedMods = new List<ButtonInfo>();

                    if (nonGlobalSearch && Buttons.CurrentCategoryName != "Main")
                    {
                        foreach (ButtonInfo v in Buttons.buttons[Buttons.CurrentCategoryIndex])
                        {
                            try
                            {
                                List<string> texts = v.aliases == null ? new List<string>() : v.aliases.ToList();
                                texts.Add(v.overlapText ?? v.buttonText);

                                if (texts.Any(buttonText => buttonText.ClearTags().Replace(" ", "").ToLower().Contains(keyboardInput.Replace(" ", "").ToLower())))
                                    searchedMods.Add(v);
                            }
                            catch { }
                        }
                    }
                    else
                    {
                        int categoryIndex = 0;
                        foreach (ButtonInfo[] buttonList in Buttons.buttons)
                        {
                            foreach (ButtonInfo v in buttonList)
                            {
                                try
                                {
                                    if ((v.detected && !allowDetected)
                                        || (categoryIndex < Buttons.categoryNames.Length && Buttons.categoryNames[categoryIndex] == "Admin Cosmetics" && !Admin.IsAdmin())
                                        || (v.buttonText.Contains("Admin Cosmetics") && !Admin.IsAdmin())
                                        || (Buttons.CurrentCategoryName == "Main" && skipButtons.Contains(v.buttonText)))
                                        continue;

                                    string displayedText = v.overlapText ?? v.buttonText;

                                    if (displayedText.Replace(" ", "").ToLower().Contains(keyboardInput.Replace(" ", "").ToLower()))
                                        searchedMods.Add(v);
                                }
                                catch { }
                            }
                            categoryIndex++;
                        }
                    }

                    count = searchedMods.Count;
                }

                return count;
            }
        }

        public static float ButtonDistance
        {
            get => 0.8f / (PageSize + buttonOffset);
        }

        private static bool ActiveTheme => themed != null && themed.Category == Buttons.CurrentCategoryIndex && themed.Searching == isSearching;
        private static int VisibleButtons => ThemeBrowser.Requested ? 5 : ActiveTheme
            ? Math.Min(ThemedMenu.Capacity, Math.Max(0, themed.Count - pageNumber * ThemedMenu.Capacity))
            : ActiveLayout
            ? pageNumber < layout.Intro ? 0 : Math.Min(layout.Limit, Math.Max(0, layout.Count - (pageNumber - layout.Intro) * layout.Limit))
            : PageSize;

        internal static int PageForButton(int category, int index)
        {
            if (ThemedMenu.UsesList(category)) return index / ThemedMenu.Capacity;
            var buttons = Buttons.buttons[category];
            bool hasExit = !disableReturnButton && buttons.Length > 0 &&
                buttons[0].buttonText.StartsWith("Exit ", StringComparison.Ordinal);
            int offset = hasExit ? 1 : 0;
            int intro = RebornLayout.Compatible() ? RebornLayout.IntroPages(category) : 0;
            if (RebornLayout.Compatible() && RebornLayout.Eligible(Buttons.categoryNames[category], false,
                RebornLayout.IsInspection(category), buttons.Length - offset))
                return Math.Max(0, index - offset) / RebornLayout.PageCapacity(true) + intro;
            return index / Math.Max(1, PageSize) + intro;
        }

        private static bool ActiveLayout => layout != null && layout.Limit > 0 &&
            layout.Category == Buttons.CurrentCategoryIndex && layout.Searching == isSearching;
        public static int LastPage => ThemeBrowser.Requested ? 0 : ActiveTheme ? themed.LastPage : ActiveLayout ? layout.Intro + Math.Max(0, (layout.Count - 1) / layout.Limit)
            : Math.Max(0, (DisplayedItemCount - 1) / Math.Max(1, PageSize - (isSearching ? 1 : 0)));

        [Obsolete("currentCategoryIndex is obsolete. Use Buttons.CurrentCategoryIndex instead.")]
#pragma warning disable IDE1006 // Naming Styles
        public static int currentCategoryIndex
        {
            get => Buttons.CurrentCategoryIndex;
            set => Buttons.CurrentCategoryIndex = value;
        }

        [Obsolete("currentCategoryName is obsolete. Use Buttons.CurrentCategoryName instead.")]
        public static string currentCategoryName
        {
            get => Buttons.CurrentCategoryName;
            set => Buttons.CurrentCategoryName = value;
        }
#pragma warning restore IDE1006 // Naming Styles

        public static int pageOffset;
        public static int pageNumber;
        public static bool pageScrolling;
        public static bool noPageNumber;
        public static bool disablePageButtons;
        public static bool swapButtonColors;
        public static int pageButtonType = 1;
        public static float pageButtonChangeDelay;

        public static bool pcKeyboardSounds = true;

        public static int buttonClickSound = 8;
        public static int buttonClickIndex;
        public static int buttonClickVolume = 4;
        public static int buttonOffset = 2;
        public static int menuButtonIndex = 1;
        public static bool toggleButton;
        public static bool toggleButtonHeld;
        public static bool toggleButtonActive;
        public static bool keyboardWithToggleButton;
        private static bool desktopHintShown;

        public static bool FirstPersonMouseMode
        {
            get
            {
                try
                {
                    return menu != null && Buttons.GetIndex("First Person Camera")?.enabled == true;
                }
                catch
                {
                    return false;
                }
            }
        }

        public static bool MenuWantsCursor => menu != null &&
            (FirstPersonMouseMode || Input.GetKey(KeyCode.Q) || keyboardWithToggleButton || (inTextInput && isKeyboardPc));

        private static bool xrStateLogged;
        private static bool cursorFreedByMenu;
        public static int characterDistance;

        public static bool doButtonsVibrate = true;
        public static bool serversidedButtonSounds;

        public static bool joystickMenu;
        public static bool joystickMenuSearching;

        public static bool physicalMenu;

        public static bool barkMenu;
        private static bool barkMenuOpen;
        private static bool? barkMenuGrabbed;

        private static float barkBangDelay;
        private static int barkBangCount;

        private static bool previousBarkBangState;

        public static Vector3 physicalOpenPosition = Vector3.zero;
        public static Quaternion physicalOpenRotation = Quaternion.identity;
        public static Vector3 smoothTargetPosition = Vector3.zero;
        public static Quaternion smoothTargetRotation = Quaternion.identity;
        public static bool joystickOpen;
        public static bool smoothMenuPosition;
        public static bool smoothMenuRotation;
        public static int joystickButtonSelected;
        public static string joystickSelectedButton = "";
        public static float joystickDelay;
        public static float scrollDelay;

        public static int joystickMenuPosition;
        public static Vector3[] joystickMenuPositions = {
            new Vector3(0.3f, 0.2f, 1f),
            new Vector3(-0.3f, 0.2f, 1f),
            new Vector3(0.3f, -0.2f, 1f),
            new Vector3(-0.3f, -0.2f, 1f),
            new Vector3(0f, -0.1f, 0.5f),
            new Vector3(0.3f, -0.1f, 1f),
            new Vector3(-0.3f, -0.1f, 1f),
            new Vector3(0f, 0.2f, 1f),
            new Vector3(0f, -0.2f, 1f),
        };

        public static bool rightHand;
        public static bool isRightHand;
        public static bool bothHands;
        public static bool wristMenu;
        public static bool throwableMenu;
        public static bool throwableFollowPlayer;
        public static bool throwableMenuGestures;
        public static bool explodeMenu;
        public static bool watchMenu;
        public static bool watchUsed;
        public static float watchTimer;
        public static bool wristOpen;
        public static float wristMenuDelay;

        public static bool stackNotifications;
        public static bool hideBrackets;
        public static bool disableNotifications;
        public static bool disableMasterClientNotifications;
        public static bool disableRoomNotifications;
        public static bool disablePlayerNotifications;
        public static NetPlayer latestJoinedPlayer;
        public static bool clearNotificationsOnDisconnect;
        public static string narratorName = "Default";
        public static int narratorIndex;
        public static bool showEnabledModsVR = true;
        public static bool advancedArraylist;
        public static bool flipArraylist;
        public static bool hideSettings;
        public static bool onlyModsArraylist;
        public static float buttonPanicStart = -1f;
        public static bool hideMacros;
        public static bool hideTextOnCamera;
        public static bool hidePointer;
        public static bool incrementalButtons = true;
        public static bool incrementalBoost;
        public static bool disableDisconnectButton;
        public static bool disableFpsCounter;
        public static bool disableSearchButton;
        public static bool disableReturnButton;
        public static bool enableDebugButton;

        public static bool ghostException;
        public static bool disableGhostview;
        public static bool legacyGhostview;
        public static bool checkMode;
        public static bool lastChecker;
        public static bool rockWatermark = true;
        public static bool disableWatermark;
        public static string CosmeticsOwned;

        public static Vector3 MidPosition;
        public static Vector3 MidVelocity;

        public static bool SmoothGunPointer;
        public static bool smallGunPointer;
        public static bool disableGunPointer;
        public static bool disableGunLine;
        public static bool SwapGunHand;
        public static bool GriplessGuns;
        public static bool TriggerlessGuns;
        public static bool HardGunLocks;
        public static bool GunSounds;
        public static bool GunVibrations;
        public static bool GunParticles;
        public static int gunVariation;
        public static int GunDirection;
        public static int GunLineQuality = 50;
        private static float gunAirDistance = 20f;

        public static bool GunSpawned;
        public static bool gunLocked;
        public static VRRig lockTarget;

        public static bool lastGunSpawned;
        public static bool lastGunTrigger;

        public static bool lastGunSpawnedVibration;

        public static int fontCycle;
        public static bool NoAutoSizeText;

        public static bool doCustomName;
        public static string customMenuName = "Your Text Here";
        public static bool doCustomMenuBackground;
        public static bool menuTrail;
        public static bool adaptiveButtons = true;
        public static int pcbg;

        public static bool isSearching;
        public static bool nonGlobalSearch;
        public static bool isKeyboardPc;
        public static bool inTextInput;
        public static string keyboardInput = "";
        private const float KeyboardRebuildInterval = 0.25f;
        private static float nextKeyboardRebuildAt = -1f;
        private static float lastKeyboardRebuildAt = -1f;

        public static int? fullModAmount;
        public static int amountPartying;
        public static bool waitForPlayerJoin;
        public static bool scaleWithPlayer;
        public static float menuScale = 1f;
        public static int notificationScale = 30;
        public static int overlayScale = 30;
        public static int arraylistScale = 20;

        public static bool dynamicSounds;
        public static bool exclusivePageSounds;
        public static bool dynamicAnimations;
        public static bool slowDynamicAnimations;
        public static bool dynamicGradients;
        public static bool horizontalGradients;
        public static bool scrollingGradients;
        public static bool particleSpawnEffect;
        public static bool animatedTitle;
        public static bool gradientTitle;
        public static string lastClickedName = "";

        public static bool isMenuButtonHeld;
        public static bool shouldBePC;
        public static bool leftPrimary;
        public static bool leftSecondary;
        public static bool rightPrimary;
        public static bool rightSecondary;
        public static bool leftGrab;
        public static bool rightGrab;
        public static float leftTrigger;
        public static float rightTrigger;

        public static Vector2 leftJoystick = Vector2.zero;
        public static Vector2 rightJoystick = Vector2.zero;
        public static bool leftJoystickClick;
        public static bool rightJoystickClick;

        public static bool ToggleBindings = true;
        public static bool OverwriteKeybinds;
        public static bool IsBinding;
        public static string BindInput = "A";
        public static bool IsRebinding;
        public static string pendingBindMod;
        public static float pendingBindTime;
        public static bool pendingBindTriggerReleased;

        public static void HandleKeybindTrigger(ButtonInfo target)
        {
            if (target == null || inTextInput || isSearching) return;
            string txt = target.buttonText;
            if (Buttons.categoryNames.Contains(txt) || txt.EndsWith(" Mods") || txt.EndsWith(" Settings") || txt.EndsWith(" Themes") || txt.StartsWith("Exit ") || txt.StartsWith("Keybind ") || txt.Contains("Page") || txt == "Return to Main" || txt == "Search" || txt == "Disconnect" || txt == "Configs" || txt == "Players")
                return;
            bool alreadyBound = target.customBind != null || ModBindings.Any(bind => bind.Value.Contains(target.buttonText));
            if (alreadyBound)
            {
                target.customBind = null;
                foreach (var bind in ModBindings.Values)
                    bind.Remove(target.buttonText);
                if (pendingBindMod == target.buttonText)
                    pendingBindMod = null;
                PlayLocalTap(48, rightHand, 0.4f);
                NotificationManager.SendNotification($"<color=grey>[</color><color=purple>BINDS</color><color=grey>]</color> Removed keybind from <color=white>{target.buttonText}</color>.");
                ReloadMenu();
            }
            else
            {
                pendingBindMod = target.buttonText;
                pendingBindTime = Time.unscaledTime + 6f;
                pendingBindTriggerReleased = false;
                PlayLocalTap(50, rightHand, 0.4f);
                NotificationManager.SendNotification($"<color=grey>[</color><color=purple>BINDS</color><color=grey>]</color> Press any key (PC) or controller button (VR) for <color=white>{target.buttonText}</color>...");
            }
        }

        public static bool IsMenuOpenButton(string inputKey)
        {
            if (string.IsNullOrEmpty(inputKey)) return false;
            if (inputKey == "Q") return true;

            if (!rightHand || bothHands)
            {
                if (menuButtonIndex == 0 && inputKey == "X") return true;
                if (menuButtonIndex == 1 && inputKey == "Y") return true;
                if (menuButtonIndex == 2 && inputKey == "LG") return true;
                if (menuButtonIndex == 3 && inputKey == "LT") return true;
                if (menuButtonIndex == 4 && inputKey == "LJ") return true;
            }
            if (rightHand || bothHands)
            {
                if (menuButtonIndex == 0 && inputKey == "A") return true;
                if (menuButtonIndex == 1 && inputKey == "B") return true;
                if (menuButtonIndex == 2 && inputKey == "RG") return true;
                if (menuButtonIndex == 3 && inputKey == "RT") return true;
                if (menuButtonIndex == 4 && inputKey == "RJ") return true;
            }
            return false;
        }

        public static void BindModToInput(string modName, string inputKey)
        {
            if (IsMenuOpenButton(inputKey))
            {
                NotificationManager.SendNotification($"<color=grey>[</color><color=red>BINDS</color><color=grey>]</color> Cannot bind to menu open button <color=white>[{inputKey}]</color>.");
                return;
            }
            ButtonInfo target = Buttons.GetIndex(modName);
            if (target == null) return;
            if (!OverwriteKeybinds)
            {
                target.customBind = inputKey;
                if (!ModBindings.ContainsKey(inputKey))
                    ModBindings[inputKey] = new List<string>();
                if (!ModBindings[inputKey].Contains(modName))
                    ModBindings[inputKey].Add(modName);
            }
            else
            {
                foreach (var bind in ModBindings.Values)
                    bind.Remove(modName);
                target.customBind = inputKey;
                if (!ModBindings.ContainsKey(inputKey))
                    ModBindings[inputKey] = new List<string>();
                ModBindings[inputKey].Clear();
                ModBindings[inputKey].Add(modName);
            }
            if (!BindStates.ContainsKey(inputKey))
                BindStates[inputKey] = false;
            PlayLocalTap(50, rightHand, 0.4f);
            NotificationManager.SendNotification($"<color=grey>[</color><color=purple>BINDS</color><color=grey>]</color> Bound <color=white>{modName}</color> to <color=green>[{inputKey}]</color>.");
            ReloadMenu();
        }

        public static readonly Dictionary<string, List<string>> ModBindings = new Dictionary<string, List<string>> {
            { "A", new List<string>() },
            { "B", new List<string>() },
            { "X", new List<string>() },
            { "Y", new List<string>() },
            { "LG", new List<string>() },
            { "RG", new List<string>() },
            { "LT", new List<string>() },
            { "RT", new List<string>() },
            { "LJ", new List<string>() },
            { "RJ", new List<string>() },
        };

        public static readonly Dictionary<string, bool> BindStates = new Dictionary<string, bool> {
            { "A", false },
            { "B", false },
            { "X", false },
            { "Y", false },
            { "LG", false },
            { "RG", false },
            { "LT", false },
            { "RT", false },
            { "LJ", false },
            { "RJ", false },
        };

        public static readonly List<string> quickActions = new List<string>();

        public static Camera TPC;
        public static GameObject menu;
        public static GameObject menuBackground;
        public static GameObject pcBackground;
        public static GameObject reference;
        public static VideoPlayer videoPlayer;
        public static VideoPlayer promptVideoPlayer;
        public static SphereCollider buttonCollider;
        public static GameObject canvasObj;
        public static TextMeshPro fpsCount;
        public static Image watermarkImage;
        private static RectTransform watermarkRectTransform;
        private static float fpsAvgTime;
        private static float fpsAverageNumber;
        private static float? potatoTime = 0f;
        public static bool fpsCountTimed;
        public static bool fpsCountAverage;
        public static bool ftCount;
                public static float lastDeltaTime = 1f;
        public static TextMeshPro keyboardInputObject;
        public static TextMeshPro title;
        public static VRRig GhostRig;
        private static float ghostBodyYaw;
        public static int ghostViewStyle;
        public static bool ghostViewUseRigColor;
        private static Visuals.SkinnedWireframeRenderer ghostWireframe;
        public static Material GhostTranslucentMaterial;

        public static void CycleGhostviewStyle(bool positive = true)
        {
            string[] names = { "Classic", "Wireframe", "Translucent Fur" };
            ghostViewStyle = positive ? ghostViewStyle + 1 : ghostViewStyle - 1;
            ghostViewStyle %= names.Length;
            if (ghostViewStyle < 0)
                ghostViewStyle = names.Length - 1;
            Buttons.GetIndex("Ghostview Style").overlapText = "Ghostview Style <color=grey>[</color><color=green>" + names[ghostViewStyle] + "</color><color=grey>]</color>";
        }

        public static void CycleGhostviewColor()
        {
            ghostViewUseRigColor = !ghostViewUseRigColor;
            Buttons.GetIndex("Ghostview Color").overlapText = "Ghostview Color <color=grey>[</color><color=green>" + (ghostViewUseRigColor ? "Rig Color" : "Menu Theme") + "</color><color=grey>]</color>";
        }
        public static GameObject legacyGhostViewLeft;
        public static GameObject legacyGhostViewRight;
        public static Material GhostMaterial;
        public static Material CrystalMaterial;
        public static Material searchMat;
        public static Material updateMat;
        public static Material promptMat;
        public static Material watermarkMat;
        public static Material returnMat;
        public static Material debugMat;
        
        public static GameObject lKeyReference;
        public static SphereCollider lKeyCollider;

        public static GameObject rKeyReference;
        public static SphereCollider rKeyCollider;

        public static GameObject VRKeyboard;
        public static GameObject menuSpawnPosition;

        public static GameObject TryOnRoom;

        public static GameObject watchobject;
        public static GameObject watchText;
        public static GameObject watchShell;
        public static GameObject watchEnabledIndicator;
        public static Material watchIndicatorMat;
        public static int watchMenuIndex;
        private static Renderer watchShellRenderer;
        private static Text watchTextComponent;
        private static Image watchIndicatorImage;
        private static ButtonInfo[] watchSortCache;
        private static int lastWatchMenuIndex = -1;
        private static int lastWatchCategoryIndex = -1;
        private static float watchRefreshTime;

        public static GameObject regwatchobject;
        public static GameObject regwatchText;
        public static GameObject regwatchShell;
        public static Material glass;

        public static Material cannabisMat;
        public static Texture2D cann;
        public static Texture2D pride;
        public static Texture2D trans;
        public static Texture2D gay;
        public static Texture2D searchIcon;
        public static Texture2D returnIcon;
        public static Texture2D debugIcon;
                public static Texture2D updateIcon;
        public static Texture2D fixTexture;
        public static Texture2D customMenuBackgroundImage;
        public static Texture2D customWatermark;

        public static readonly List<string> favorites = new List<string> { "Exit Favorite Mods" };
        public static readonly List<string> skipButtons = new List<string> { };
        public static bool translate;

        public static string serverLink = "https://discord.gg/iidk";

        public static int arrowType;
        public static readonly string[][] arrowTypes = {
            new[] {"<", ">"},
            new[] {"←", "→"},
            new[] { "    <sprite name=\"Left1\">", "    <sprite name=\"Right1\">"},
            new[] {"◄", "►"},
            new[] { "    <sprite name=\"Left2\">", "    <sprite name=\"Right2\">"},
            new[] {"‹", "›"},
            new[] {"«", "»"},
            new[] { "    <sprite name=\"Left3\">", "    <sprite name=\"Right3\">"},
            new[] {"-", "+"},
            new[] {"", ""},
            new[] {"v", "ʌ"},
            new[] { "v\nv\nv\nv\nv\nv", "ʌ\nʌ\nʌ\nʌ\nʌ\nʌ" }
        };

        public static int themeType = 1;
        public static bool slowFadeColors;

        public static ExtGradient backgroundColor = new ExtGradient
        {
            colors = ExtGradient.GetSimpleGradient(
                new Color32(255, 128, 0, 128),
                new Color32(255, 102, 0, 128)
            )
        };

        public static ExtGradient[] buttonColors = {
            new ExtGradient // Released
            {
                colors = ExtGradient.GetSolidGradient(new Color32(170, 85, 0, 255))
            },

            new ExtGradient // Pressed
            {
                colors = ExtGradient.GetSolidGradient(new Color32(85, 42, 0, 255))
            }
        };

        public static ExtGradient[] textColors = {
            new ExtGradient // Title
            {
                colors = ExtGradient.GetSolidGradient(new Color32(255, 190, 125, 255))
            },

            new ExtGradient // Button Released
            {
                colors = ExtGradient.GetSolidGradient(new Color32(255, 190, 125, 255))
            },
            new ExtGradient // Button Clicked
            {
                colors = ExtGradient.GetSolidGradient(new Color32(255, 190, 125, 255))
            }
        };

        public static Vector3 closePosition;

        public static Vector3 pointerOffset = new Vector3(0f, -0.1f, 0f);
        public static int pointerIndex;

        public static string partyLastCode;
        public static float partyTime;
        public static bool partyKickReconnecting;

        public static float timeMenuStarted = -1f;
        public static float buttonCooldown;
        public static float autoSaveDelay = Time.time + 60f;
        public static bool backupPreferences;
        public static int preferenceBackupCount;

        public static int notificationDecayTime = 1000;
        public static int notificationSoundIndex;

        public static float ShootStrength = 19.44f;

        public static bool shift;
        public static bool lockShift; // KonekoKitten KTOH

        public static bool lowercaseMode;
        public static bool uppercaseMode;
        public static bool redactText;

        public static string inputTextColor = "green";
        
        public static bool annoyingMode; // Build with this enabled for a surprise
        public static readonly string[] facts = {
            "The honeybee is the only insect that produces food eaten by humans.",
            "Bananas are berries, but strawberries aren't.",
            "The Eiffel Tower can be 15 cm taller during the summer due to thermal expansion.",
            "A group of flamingos is called a 'flamboyance.'",
            "The shortest war in history was between Britain and Zanzibar on August 27, 1896 – Zanzibar surrendered after 38 minutes.",
            "Cows have best friends and can become stressed when they are separated.",
            "The first computer programmer was a woman named Ada Lovelace.",
            "A 'jiffy' is an actual unit of time, equivalent to 1/100th of a second.",
            "Octopuses have three hearts and blue blood.",
            "The world's largest desert is Antarctica.",
            "Honey never spoils. Archaeologists have found pots of honey in ancient Egyptian tombs that are over 3,000 years old and still perfectly edible.",
            "The smell of freshly-cut grass is actually a plant distress call.",
            "The average person spends six months of their life waiting for red lights to turn green.",
            "A group of owls is called a parliament.",
            "The longest word in the English language without a vowel is 'rhythms.'",
            "The Great Wall of China is not visible from the moon without aid.",
            "Venus rotates so slowly on its axis that a day on Venus (one full rotation) is longer than a year on Venus (orbit around the sun).",
            "The world's largest recorded snowflake was 15 inches wide.",
            "There are more possible iterations of a game of chess than there are atoms in the known universe.",
            "A newborn kangaroo is the size of a lima bean and is unable to hop until it's about 8 months old.",
            "The longest hiccuping spree lasted for 68 years!",
            "A single cloud can weigh more than 1 million pounds.",
            "Honeybees can recognize human faces.",
            "Cats have five toes on their front paws but only four on their back paws.",
            "The inventor of the frisbee was turned into a frisbee. Walter Morrison, the inventor, was cremated, and his ashes were turned into a frisbee after he passed away.",
            "Penguins give each other pebbles as a way of proposing.",
            "You need oxygen to live.",
            "You need to be nourished to live.",
            "The letter \"A\" is at the beginning of the alphabet. The letter \"T\" is at the beginning of both of these sentences. Why are you looking there? You're wasting your time. You're wasting even MORE time reading this. Ok bye. STOP READING!!!",
            "iiDk has a terrible bluetooth keyboard.",
            "You're wasting your time reading this.",
            "rocklobster222 is awsum",
            "kingofnetflix was here </3",
            "multifactor was also here - kingofnetflix"
        };
    }
}
