/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using System;
using System.Collections.Generic;
using System.Reflection;
using iiMenu.Classes.Menu;
using iiMenu.Menu;
using UnityEngine;

namespace iiMenu.Managers
{

    public static class StreamerMode
    {
        public const int HiddenLayer = 19;

        public static bool Active { get; private set; }

        private static GameObject lastMenu;
        private static float nextMenuScan;
        private static readonly Dictionary<GameObject, int> originalLayers = new Dictionary<GameObject, int>();
        private static readonly Dictionary<string, bool> priorFlagStates = new Dictionary<string, bool>();
        private static bool priorGuiDisabled;

        private static readonly string[] managedFlags =
        {
            "Hidden on Camera",
            "Hidden Labels",
            "Hide Notifications on Camera",
            "Hide Text on Camera"
        };

        public static void SetEnabled(bool enabled)
        {
            Active = enabled;

            ButtonInfo disableGui = Buttons.GetIndex("Disable GUI");
            if (disableGui != null)
            {
                if (enabled)
                {
                    priorGuiDisabled = disableGui.enabled;
                    SetFlagState(disableGui, true);
                }
                else
                {
                    SetFlagState(disableGui, priorGuiDisabled);
                }
            }

            foreach (string flag in managedFlags)
            {
                ButtonInfo button = Buttons.GetIndex(flag);
                if (button == null) continue;

                if (enabled)
                {
                    if (!priorFlagStates.ContainsKey(flag))
                        priorFlagStates[flag] = button.enabled;
                    SetFlagState(button, true);
                }
                else
                {
                    bool prior;
                    SetFlagState(button, priorFlagStates.TryGetValue(flag, out prior) ? prior : false);
                }
            }

            if (!enabled)
            {
                Main.hideTextOnCamera = false;
                priorFlagStates.Clear();
                RestoreLayers();
                lastMenu = null;
                originalLayers.Clear();
                if (Main.menu != null)
                    Main.ReloadMenu();
            }
            else
            {
                nextMenuScan = 0f;
            }
        }

        private static void SetFlagState(ButtonInfo button, bool enabled)
        {
            try
            {
                bool changed = button.enabled != enabled;
                button.enabled = enabled;
                if (enabled)
                {
                    if (changed) try { button.enableMethod?.Invoke(); } catch { }
                }
                else
                {
                    try { button.disableMethod?.Invoke(); } catch { }
                }
            }
            catch { }
        }

        public static void ApplyToMenu(GameObject menu)
        {
            if (!Active || menu == null) return;
            lastMenu = menu;
            foreach (Transform t in menu.GetComponentsInChildren<Transform>(true))
                if (t != null && t.gameObject.layer != HiddenLayer)
                    t.gameObject.layer = HiddenLayer;
        }

        public static void Tick()
        {
            if (!Active) return;

            try
            {
                if (UnityEngine.InputSystem.Keyboard.current != null &&
                    UnityEngine.InputSystem.Keyboard.current.nKey.wasPressedThisFrame)
                {
                    ButtonInfo streamerButton = Buttons.GetIndex("Streamer Mode");
                    if (streamerButton != null)
                        streamerButton.enabled = false;
                    SetEnabled(false);
                    Main.ReloadMenu();
                    return;
                }

                GameObject menu = Main.menu;
                if (menu == null)
                    lastMenu = null;

                bool rescan = (menu != null && menu != lastMenu) || Time.unscaledTime >= nextMenuScan;
                if (!rescan) return;

                nextMenuScan = Time.unscaledTime + 2f;
                if (menu != null)
                    ApplyToMenu(menu);

                HideGunOverlay();
                HideBoardOverlays();
            }
            catch { }
        }

        private static void HideObject(GameObject go)
        {
            if (go == null || go.layer == HiddenLayer) return;
            if (!originalLayers.ContainsKey(go))
                originalLayers[go] = go.layer;
            go.layer = HiddenLayer;
        }

        private static void HideGunOverlay()
        {
            try
            {
                if (Main.GunPointer != null)
                    SetLayerRecursive(Main.GunPointer, HiddenLayer);

                FieldInfo gunLineField = typeof(Main).GetField("GunLine",
                    BindingFlags.NonPublic | BindingFlags.Static);
                if (gunLineField?.GetValue(null) is LineRenderer gunLine && gunLine != null)
                    SetLayerRecursive(gunLine.gameObject, HiddenLayer);
            }
            catch { }
        }

        private static void HideBoardOverlays()
        {
            try
            {
                var instanceField = typeof(CustomBoardManager).GetField("instance",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                CustomBoardManager manager = instanceField?.GetValue(null) as CustomBoardManager;
                if (manager == null) return;

                foreach (GameObject board in manager.objectBoards.Values)
                    if (board != null)
                        SetLayerRecursive(board, HiddenLayer);

                if (manager.motdTitle != null)
                    SetLayerRecursive(manager.motdTitle, HiddenLayer);
                if (manager.motdText != null)
                    SetLayerRecursive(manager.motdText, HiddenLayer);
            }
            catch { }
        }

        private static void SetLayerRecursive(GameObject root, int layer)
        {
            if (root == null) return;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                HideObject(t.gameObject);
            }
        }

        private static void RestoreLayers()
        {
            try
            {
                var keys = new List<GameObject>(originalLayers.Keys);
                foreach (GameObject go in keys)
                {
                    if (go == null) continue;
                    int original;
                    if (originalLayers.TryGetValue(go, out original) && go.layer == HiddenLayer)
                        go.layer = original;
                }
            }
            catch { }
        }

    }
}
