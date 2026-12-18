/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using BepInEx;
using GorillaNetworking;
using iiMenu.Classes.Menu;
using iiMenu.Extensions;
using iiMenu.Managers;
using iiMenu.Mods;
using Photon.Pun;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using Input = iiMenu.Input;
using static iiMenu.Menu.Main;
using static iiMenu.Utilities.AssetUtilities;

namespace iiMenu.Menu
{
    public class UI : MonoBehaviour
    {
        public static UI Instance;
        public static Texture2D watermarkImage;

        private void Awake()
        {
            Instance = this;
            TelemetryClient.EnsureStarted();

            SceneManager.sceneLoaded -= OnLegacyPanelSceneLoaded;
            SceneManager.sceneLoaded += OnLegacyPanelSceneLoaded;

            RoomSystem.LeftRoomEvent += OnLeftRoom;

            if (File.Exists(hideGUIPath))
                isOpen = false;

            ButtonInfo disableGuiButton = Buttons.GetIndex("Disable GUI");
            if (disableGuiButton != null)
                disableGuiButton.enabled = !isOpen;

            uiPrefab = LoadObject<GameObject>("UI");

            Transform canvas = uiPrefab.transform.Find("Canvas");
            prefabCanvas = canvas.GetComponent<Canvas>();
            prefabRaycaster = canvas.GetComponent<GraphicRaycaster>();
            watermark = canvas.Find("Watermark").GetComponent<Image>();
            versionLabel = canvas.Find("VersionLabel").GetComponent<TextMeshProUGUI>();
            roomStatus = canvas.Find("RoomStatus").GetComponent<TextMeshProUGUI>();
            arraylist = canvas.Find("Arraylist").GetComponent<TextMeshProUGUI>();
            controlBackground = canvas.Find("ControlUI").GetComponent<Image>();

            debugUI = canvas.Find("DebugUI")?.gameObject;

            if (debugUI != null)
            {
                debugUI.AddComponent<UIDragWindow>();
                templateLine = debugUI.transform.Find("Lines/Line")?.gameObject;
            }

            r = canvas.Find("ControlUI/R").GetComponent<TMP_InputField>();
            g = canvas.Find("ControlUI/G").GetComponent<TMP_InputField>();
            b = canvas.Find("ControlUI/B").GetComponent<TMP_InputField>();
            textInput = canvas.Find("ControlUI/TextInput").GetComponent<TMP_InputField>();

            WatchControlField(r, true);
            WatchControlField(g, true);
            WatchControlField(b, true);
            WatchControlField(textInput, false);
            textInput.text = "iiReborn";
            TMP_Text placeholderText = textInput.placeholder as TMP_Text;
            if (placeholderText != null)
                placeholderText.text = "iiReborn";
            LogManager.Log(canvas.Find("ControlUI/QueueButton"));
            canvas.Find("ControlUI/QueueButton").GetComponent<Button>().onClick.AddListener(() =>
            {
                Mods.Important.QueueRoom(textInput.text);
            });

            canvas.Find("ControlUI/JoinButton").GetComponent<Button>().onClick.AddListener(() =>
            {
                PhotonNetworkController.Instance.AttemptToJoinSpecificRoom(textInput.text, JoinType.Solo);
            });

            canvas.Find("ControlUI/ColorButton").GetComponent<Button>().onClick.AddListener(() =>
            {
                ChangeColor(new Color32(byte.Parse(r.text), byte.Parse(g.text), byte.Parse(b.text), 255));
            });

            canvas.Find("ControlUI/NameButton").GetComponent<Button>().onClick.AddListener(() =>
            {
                ChangeName(textInput.text);
            });

            if (debugUI != null)
            {
                TMP_InputField inputField = debugUI.transform.Find("TextInput").gameObject.GetComponent<TMP_InputField>();

                inputField.onSelect.AddListener(_ => focusedOnDebug = true);
                inputField.onDeselect.AddListener(_ => focusedOnDebug = false);

                inputField.onEndEdit.AddListener((string text) =>
                {
                    if (focusedOnDebug && !inputField.text.IsNullOrEmpty())
                        HandleDebugCommand(text);

                    inputField.text = string.Empty;
                });
            }

            textObjects = new List<TextMeshProUGUI>
            {
                canvas.Find("ControlUI/TextInput/Text Area/Text").GetComponent<TextMeshProUGUI>(),
                canvas.Find("ControlUI/R/Text Area/Text").GetComponent<TextMeshProUGUI>(),
                canvas.Find("ControlUI/G/Text Area/Text").GetComponent<TextMeshProUGUI>(),
                canvas.Find("ControlUI/B/Text Area/Text").GetComponent<TextMeshProUGUI>(),
                canvas.Find("ControlUI/QueueButton/Text").GetComponent<TextMeshProUGUI>(),
                canvas.Find("ControlUI/JoinButton/Text").GetComponent<TextMeshProUGUI>(),
                canvas.Find("ControlUI/ColorButton/Text").GetComponent<TextMeshProUGUI>(),
                canvas.Find("ControlUI/NameButton/Text").GetComponent<TextMeshProUGUI>()
            };

            imageObjects = new List<Image>
            {
                canvas.Find("ControlUI/TextInput").GetComponent<Image>(),
                canvas.Find("ControlUI/R").GetComponent<Image>(),
                canvas.Find("ControlUI/G").GetComponent<Image>(),
                canvas.Find("ControlUI/B").GetComponent<Image>(),
                canvas.Find("ControlUI/QueueButton").GetComponent<Image>(),
                canvas.Find("ControlUI/JoinButton").GetComponent<Image>(),
                canvas.Find("ControlUI/ColorButton").GetComponent<Image>(),
                canvas.Find("ControlUI/NameButton").GetComponent<Image>()
            };

            if (debugUI != null)
            {
                imageObjects.Add(debugUI.transform.Find("TextInput").GetComponent<Image>());
                imageObjects.Add(debugUI.transform.Find("Lines").GetComponent<Image>());
            }

            watermark.material = new Material(watermark.material);
            watermarkImage = LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.icon.png");

            GameObject closeMessage = uiPrefab.transform.Find("Canvas")?.Find("HideMessage")?.gameObject;
            closeMessage?.SetActive(false);
            HideLegacyLtsPanel();

            Update();
        }

        private static readonly List<Transform> legacyPanels = new List<Transform>();
        private static bool legacyPanelsDirty = true;
        private static float legacyRescanTime;
        private static float legacyRescanDelay = 2f;

        private static void OnLegacyPanelSceneLoaded(Scene scene, LoadSceneMode mode) =>
            legacyPanelsDirty = true;

        private void OnLeftRoom()
        {
            try
            {
                Visuals.ClearCustomESPs();
            }
            catch { }
        }

        private void OnDestroy()
        {
            RoomSystem.LeftRoomEvent -= OnLeftRoom;
        }

        private void HideLegacyLtsPanel()
        {
            if (uiPrefab == null)
                return;

            Transform canvas = uiPrefab.transform.Find("Canvas");
            canvas?.Find("HideMessage")?.gameObject.SetActive(false);

            FrameProfiler.Begin("Legacy");

            bool removedAny = false;

            for (int i = legacyPanels.Count - 1; i >= 0; i--)
            {
                Transform panel = legacyPanels[i];

                if (panel == null)
                {
                    legacyPanels.RemoveAt(i);
                    removedAny = true;
                    continue;
                }

                if (panel.gameObject.activeSelf)
                    panel.gameObject.SetActive(false);
            }

            if (removedAny)
                legacyPanelsDirty = true;

            if (legacyPanelsDirty || (legacyPanels.Count == 0 && Time.time >= legacyRescanTime))
                RescanLegacyPanels();

            FrameProfiler.End();
        }

        private static void RescanLegacyPanels()
        {
            legacyPanelsDirty = false;

            if (legacyPanels.Count == 0)
            {
                legacyRescanDelay = Mathf.Min(legacyRescanDelay * 2f, 60f);
                legacyRescanTime = Time.time + legacyRescanDelay;
            }

            TMP_Text[] tmpTexts = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            UnityEngine.UI.Text[] uiTexts = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            for (int i = 0; i < tmpTexts.Length; i++)
            {
                TMP_Text text = tmpTexts[i];

                if (text != null)
                    HideLegacyTextPanel(text.transform, text.text);
            }

            for (int i = 0; i < uiTexts.Length; i++)
            {
                UnityEngine.UI.Text text = uiTexts[i];

                if (text != null)
                    HideLegacyTextPanel(text.transform, text.text);
            }
        }

        private static bool legacyPanelWarningLogged;
        private static void HideLegacyTextPanel(Transform textTransform, string value)
        {
            value ??= string.Empty;
            if (value.IndexOf("LTS", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                value.IndexOf("Why LTS", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                value.IndexOf("Welcome to the ii", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                value.IndexOf("Sounds good", System.StringComparison.OrdinalIgnoreCase) < 0)
                return;

            Transform panel = textTransform;
            while (panel.parent != null && panel.parent.name != "Canvas" && !panel.name.Contains("Message"))
                panel = panel.parent;

            if (panel.parent == null)
            {
                if (!legacyPanelWarningLogged)
                {
                    legacyPanelWarningLogged = true;
                    LogManager.Log($"HideLegacyTextPanel: refused to hide the scene root {panel.name} for text \"{value}\"");
                }

                return;
            }

            if (!legacyPanels.Contains(panel))
                legacyPanels.Add(panel);

            panel.gameObject.SetActive(false);
        }

        private bool isOpen = true;
        private bool focusedOnDebug;

        private GameObject uiPrefab;
        private GameObject debugUI;

        private Image watermark;
        private TextMeshProUGUI versionLabel;
        private TextMeshProUGUI roomStatus;
        private TextMeshProUGUI arraylist;

        private TMP_InputField r;
        private TMP_InputField g;
        private TMP_InputField b;
        private TMP_InputField textInput;
        private static TMP_InputField focusedControlField;

        public static Canvas prefabCanvas;

        public static GraphicRaycaster prefabRaycaster;

        public static void FocusControlField(TMP_InputField field)
        {
            if (focusedControlField == field)
                return;

            focusedControlField = field;

            caretIndex = field.text != null ? field.text.Length : 0;
            ClearSelection();
            SyncSelection(field);
        }

        private static void BlurControlField()
        {
            TMP_InputField field = focusedControlField;

            if (field != null)
            {
                try { field.DeactivateInputField(); }
                catch (System.Exception) { }
            }

            focusedControlField = null;
            ClearSelection();
        }

        private static void SyncSelection(TMP_InputField field)
        {
            field.caretPosition = caretIndex;
            field.selectionStringAnchorPosition = HasSelection() ? selectionAnchor : caretIndex;
            field.selectionStringFocusPosition = caretIndex;
        }

        private static void WatchControlField(TMP_InputField field, bool numeric)
        {
            if (numeric)
            {
                numericControlFields.Add(field);
                field.characterLimit = 3;
                field.contentType = TMP_InputField.ContentType.IntegerNumber;
                field.onValueChanged.AddListener(v =>
                {
                    if (v.Length > 0 && int.TryParse(v, out int number) && number > 255)
                        field.text = "255";
                });
            }

            field.onSelect.AddListener(_ => focusedControlField = field);
            field.onDeselect.AddListener(_ =>
            {
                if (focusedControlField == field)
                    focusedControlField = null;
            });
        }

        private static readonly HashSet<TMP_InputField> numericControlFields = new HashSet<TMP_InputField>();

        private static bool IsNumeric(TMP_InputField field) => numericControlFields.Contains(field);

        private static int caretIndex;
        private static int selectionAnchor = -1;

        private static bool HasSelection() => selectionAnchor >= 0;

        private static int SelectionStart() => Mathf.Min(caretIndex, selectionAnchor);

        private static int SelectionEnd() => Mathf.Max(caretIndex, selectionAnchor);

        private static void ClearSelection() => selectionAnchor = -1;

        private static void ApplyValue(TMP_InputField field, string value, int caret)
        {
            if (IsNumeric(field))
            {
                if (value.Length > 3)
                    return;

                if (value.Length > 0 && int.TryParse(value, out int number) && number > 255)
                    value = "255";
            }

            if (field.text != value)
                field.text = value;

            caretIndex = Mathf.Clamp(caret, 0, value.Length);
            ClearSelection();
            SyncSelection(field);
        }

        private static void DeleteSelection(TMP_InputField field)
        {
            if (!HasSelection())
                return;

            string value = field.text ?? "";
            int start = SelectionStart();

            ApplyValue(field, value.Substring(0, start) + value.Substring(SelectionEnd()), start);
        }

        private static void CopySelection(TMP_InputField field)
        {
            if (!HasSelection())
                return;

            string value = field.text ?? "";
            string selected = value.Substring(SelectionStart(), SelectionEnd() - SelectionStart());

            try { GUIUtility.systemCopyBuffer = selected; }
            catch (System.Exception exception)
            {
                LogManager.LogError($"Could not write to the clipboard: {exception.Message}");
            }
        }

        private static void SelectAll(TMP_InputField field)
        {
            string value = field.text ?? "";
            selectionAnchor = 0;
            caretIndex = value.Length;
            SyncSelection(field);
        }

        private static void MoveCaret(TMP_InputField field, int direction, bool extend)
        {
            string value = field.text ?? "";

            if (extend)
            {
                if (!HasSelection())
                    selectionAnchor = Mathf.Clamp(caretIndex, 0, value.Length);
            }
            else
            {
                ClearSelection();
            }

            caretIndex = Mathf.Clamp(caretIndex + direction, 0, value.Length);
            SyncSelection(field);
        }

        private static readonly (Key key, string plain, string shifted)[] textKeys =
        {
            (Key.A, "a", "A"), (Key.B, "b", "B"), (Key.C, "c", "C"), (Key.D, "d", "D"),
            (Key.E, "e", "E"), (Key.F, "f", "F"), (Key.G, "g", "G"), (Key.H, "h", "H"),
            (Key.I, "i", "I"), (Key.J, "j", "J"), (Key.K, "k", "K"), (Key.L, "l", "L"),
            (Key.M, "m", "M"), (Key.N, "n", "N"), (Key.O, "o", "O"), (Key.P, "p", "P"),
            (Key.Q, "q", "Q"), (Key.R, "r", "R"), (Key.S, "s", "S"), (Key.T, "t", "T"),
            (Key.U, "u", "U"), (Key.V, "v", "V"), (Key.W, "w", "W"), (Key.X, "x", "X"),
            (Key.Y, "y", "Y"), (Key.Z, "z", "Z"),

            (Key.Digit1, "1", "!"), (Key.Digit2, "2", "\""), (Key.Digit3, "3", "#"), (Key.Digit4, "4", "$"),
            (Key.Digit5, "5", "%"), (Key.Digit6, "6", "&"), (Key.Digit7, "7", "'"), (Key.Digit8, "8", "("),
            (Key.Digit9, "9", ")"), (Key.Digit0, "0", ")"),

            (Key.Space, " ", " "), (Key.Period, ".", ">"), (Key.Comma, ",", "<"),
            (Key.Slash, "/", "?"), (Key.Semicolon, ";", ":"), (Key.Quote, "'", "\""),
            (Key.Minus, "-", "_"), (Key.Equals, "=", "+"), (Key.LeftBracket, "[", "{"),
            (Key.RightBracket, "]", "}"), (Key.Backslash, "\\", "|"), (Key.Backquote, "`", "~")
        };

        private const float repeatDelay = 0.35f;
        private const float repeatInterval = 0.05f;

        private static Key heldKey = Key.None;
        private static string heldText;
        private static float nextRepeatTime;

        private static void InsertText(TMP_InputField field, string text)
        {
            string value = field.text ?? "";
            int start = HasSelection() ? SelectionStart() : Mathf.Clamp(caretIndex, 0, value.Length);
            int end = HasSelection() ? SelectionEnd() : start;

            ApplyValue(field, value.Substring(0, start) + text + value.Substring(end), start + text.Length);
        }

        private static bool capsLockActive;
        private static bool capsLockSeen;

        private static bool ReadCapsLock(Keyboard keyboard)
        {
            if (!capsLockSeen)
            {
                capsLockActive = keyboard.capsLockKey.isPressed;
                capsLockSeen = true;
            }
            else if (keyboard.capsLockKey.wasPressedThisFrame)
            {
                capsLockActive = !capsLockActive;
            }

            return capsLockActive;
        }

        private static void UpdateTypedText(Keyboard keyboard, bool shift)
        {
            TMP_InputField field = focusedControlField;

            bool caps = ReadCapsLock(keyboard);

            foreach ((Key key, string plain, string shifted) in textKeys)
            {
                KeyControl control = keyboard[key];

                if (control.wasPressedThisFrame)
                {
                    bool numeric = IsNumeric(field);
                    string text;

                    if (numeric)
                    {
                        text = plain;
                    }
                    else if (char.IsLetter(plain[0]))
                    {
                        text = shift ^ caps ? shifted : plain;
                    }
                    else
                    {
                        text = shift ? shifted : plain;
                    }

                    if (numeric && !char.IsDigit(text[0]))
                        continue;

                    InsertText(field, text);
                    heldKey = key;
                    heldText = text;
                    nextRepeatTime = Time.time + repeatDelay;
                }
                else if (control.isPressed && key == heldKey && heldText != null && Time.time >= nextRepeatTime)
                {
                    if (IsNumeric(field) && !char.IsDigit(heldText[0]))
                    {
                        heldKey = Key.None;
                        heldText = null;
                        return;
                    }

                    InsertText(field, heldText);
                    nextRepeatTime = Time.time + repeatInterval;
                }
                else if (!control.isPressed && key == heldKey)
                {
                    heldKey = Key.None;
                    heldText = null;
                }
            }
        }

        private static void UpdateControlField()
        {
            TMP_InputField field = focusedControlField;

            if (field == null || field.isFocused || inTextInput || Instance == null || !Instance.isOpen)
                return;

            Keyboard keyboard = Keyboard.current;

            if (keyboard == null)
                return;

            bool control = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
            bool shift = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;

            if (control)
            {
                if (keyboard.aKey.wasPressedThisFrame)
                {
                    SelectAll(field);
                    return;
                }

                if (keyboard.cKey.wasPressedThisFrame)
                {
                    CopySelection(field);
                    return;
                }

                if (keyboard.xKey.wasPressedThisFrame)
                {
                    CopySelection(field);
                    DeleteSelection(field);
                    return;
                }

                if (keyboard.vKey.wasPressedThisFrame)
                {
                    string clipboard = null;

                    try { clipboard = GUIUtility.systemCopyBuffer; }
                    catch (System.Exception exception)
                    {
                        LogManager.LogError($"Could not read the clipboard: {exception.Message}");
                    }

                    if (!string.IsNullOrEmpty(clipboard))
                    {
                        if (IsNumeric(field))
                            clipboard = new string(clipboard.Where(char.IsDigit).ToArray());

                        if (clipboard.Length > 0)
                            InsertText(field, clipboard);
                    }

                    return;
                }

                return;
            }

            UpdateTypedText(keyboard, shift);

            RepeatKey(keyboard.backspaceKey, () => Backspace(field));
            RepeatKey(keyboard.deleteKey, () => DeleteForward(field));
            RepeatKey(keyboard.leftArrowKey, () => MoveCaret(field, -1, shift));
            RepeatKey(keyboard.rightArrowKey, () => MoveCaret(field, 1, shift));

            if (keyboard.homeKey.wasPressedThisFrame)
            {
                MoveCaretTo(field, 0, shift);
                return;
            }

            if (keyboard.endKey.wasPressedThisFrame)
                MoveCaretTo(field, (field.text ?? "").Length, shift);
        }

        private static void RepeatKey(KeyControl key, Action action)
        {
            if (key.wasPressedThisFrame)
            {
                action();
                nextEditRepeat = Time.time + repeatDelay;
            }
            else if (key.isPressed && Time.time >= nextEditRepeat)
            {
                action();
                nextEditRepeat = Time.time + repeatInterval;
            }
        }

        private static float nextEditRepeat;

        private static void Backspace(TMP_InputField field)
        {
            if (HasSelection())
            {
                DeleteSelection(field);
                return;
            }

            string value = field.text ?? "";
            int caret = Mathf.Clamp(caretIndex, 0, value.Length);

            if (caret > 0)
                ApplyValue(field, value.Remove(caret - 1, 1), caret - 1);
        }

        private static void DeleteForward(TMP_InputField field)
        {
            if (HasSelection())
            {
                DeleteSelection(field);
                return;
            }

            string value = field.text ?? "";
            int caret = Mathf.Clamp(caretIndex, 0, value.Length);

            if (caret < value.Length)
                ApplyValue(field, value.Remove(caret, 1), caret);
        }

        private static void MoveCaretTo(TMP_InputField field, int position, bool extend)
        {
            if (extend)
            {
                if (!HasSelection())
                    selectionAnchor = Mathf.Clamp(caretIndex, 0, (field.text ?? "").Length);
            }
            else
            {
                ClearSelection();
            }

            caretIndex = Mathf.Clamp(position, 0, (field.text ?? "").Length);
            SyncSelection(field);
        }

        private void LateUpdate()
        {
            UpdateControlField();
        }

        private static void UpdateControlUiPointer()
        {
            if (prefabRaycaster == null || Instance == null || !Instance.isOpen)
                return;

            try
            {
                if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
                    return;

                var pointer = new PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                {
                    position = Mouse.current.position.ReadValue()
                };

                controlHits.Clear();
                prefabRaycaster.Raycast(pointer, controlHits);

                for (int i = 0; i < controlHits.Count; i++)
                {
                    TMP_InputField field = controlHits[i].gameObject.GetComponent<TMP_InputField>()
                        ?? controlHits[i].gameObject.GetComponentInParent<TMP_InputField>();

                    if (field != null)
                    {
                        FocusControlField(field);
                        return;
                    }
                }

                if (focusedControlField != null)
                    BlurControlField();
            }
            catch (System.Exception exception)
            {
                LogManager.LogError($"Control UI pointer handling failed: {exception.Message}");
            }
        }

        private static readonly List<RaycastResult> controlHits = new List<RaycastResult>();
        private static readonly List<TextMeshProUGUI> debugTextObjects = new List<TextMeshProUGUI>();
        private static readonly List<string> enabledModsBuffer = new List<string>();
        private static readonly List<string> sortedModsCache = new List<string>();
        private static readonly System.Text.StringBuilder modListBuilder = new System.Text.StringBuilder();

        private Image debugBackground;
        private TextMeshProUGUI debugTitle;
        private Transform debugLinesTransform;
        private bool debugTextsDirty = true;
        private TMP_FontAsset lastUiFont;
        private FontStyles lastUiFontStyle;
        private bool wasRockWatermark;
        private string lastArraylistKey = string.Empty;
        private ButtonInfo swapGuiColorsButton;

        private Image controlBackground;
        private List<TextMeshProUGUI> textObjects;
        private List<Image> imageObjects = new List<Image>();

        private float uiUpdateDelay;
        private float legacyPanelCheckTime;

        private static readonly string serverLinkNoHttps = serverLink.Replace("https://", "");

        private void RebuildDebugTextCache()
        {
            debugTextsDirty = false;
            debugTextObjects.Clear();
            if (debugUI == null)
                return;

            if (debugBackground == null)
                debugBackground = debugUI.GetComponent<Image>();

            if (debugTitle == null)
                debugTitle = debugUI.transform.Find("Title")?.GetComponent<TextMeshProUGUI>();

            if (debugTitle != null)
                debugTextObjects.Add(debugTitle);

            TMP_Text textComp = debugUI.transform.Find("TextInput/Text Area/Text")?.GetComponent<TMP_Text>();
            if (textComp is TextMeshProUGUI textTmp)
                debugTextObjects.Add(textTmp);

            TMP_Text placeholderComp = debugUI.transform.Find("TextInput/Text Area/Placeholder")?.GetComponent<TMP_Text>();
            if (placeholderComp is TextMeshProUGUI placeholderTmp)
                debugTextObjects.Add(placeholderTmp);

            if (debugLinesTransform == null)
                debugLinesTransform = debugUI.transform.Find("Lines");

            if (debugLinesTransform != null)
                debugTextObjects.AddRange(debugLinesTransform.GetComponentsInChildren<TextMeshProUGUI>());
        }

        private void Update()
        {
            UpdateControlUiPointer();

            if (Time.time >= legacyPanelCheckTime)
            {
                legacyPanelCheckTime = Time.time + 1f;
                HideLegacyLtsPanel();

                FrameProfiler.Begin("TickRoom");
                Managers.IiServersManager.TickRoom();
                FrameProfiler.End();
            }

            if (Input.GetKeyDown(KeyCode.Backslash))
                ToggleGUI();

            if (isOpen)
            {
                if (!uiPrefab.activeSelf)
                    uiPrefab.SetActive(true);

                if (Input.GetKeyDown(KeyCode.BackQuote))
                    ToggleDebug();

                swapGuiColorsButton ??= Buttons.GetIndex("Swap GUI Colors");
                Color guiColor = swapGuiColorsButton != null && swapGuiColorsButton.enabled
                    ? textColors[1].GetCurrentColor()
                    : backgroundColor.GetCurrentColor();

                var skin = MenuTheme.Selected;
                bool customSkin = skin != ThemeId.Original;
                bool pink = skin == ThemeId.Sakura, blue = skin == ThemeId.Hamburbur;
                Color shell = pink ? new Color32(31,14,22,255) : blue ? new Color32(22,23,53,255) : new Color32(12,12,12,255);
                Color key = pink ? new Color32(152,137,224,255) : blue ? new Color32(53,66,145,255) : new Color32(38,38,38,255);
                Color ink = pink ? (Color)new Color32(255,233,190,255) : Color.white;
                Color accent = pink ? (Color)new Color32(255,147,201,255) : blue ? (Color)new Color32(173,185,255,255) : Color.white;
                if (customSkin) guiColor = swapGuiColorsButton?.enabled == true ? ink : accent;

                if (versionLabel.color != guiColor) versionLabel.color = guiColor;
                if (roomStatus.color != guiColor) roomStatus.color = guiColor;
                if (arraylist.color != guiColor) arraylist.color = guiColor;
                if (watermark.color != guiColor) watermark.color = guiColor;

                var uiFont = ThemedMenu.CurrentFont;
                var uiStyle = customSkin ? FontStyles.Normal : activeFontStyle;
                bool fontChanged = uiFont != lastUiFont || uiStyle != lastUiFontStyle;
                if (fontChanged)
                {
                    lastUiFont = uiFont;
                    lastUiFontStyle = uiStyle;

                    versionLabel.SafeSetFont(uiFont);
                    roomStatus.SafeSetFont(uiFont);
                    arraylist.SafeSetFont(uiFont);

                    versionLabel.SafeSetFontStyle(uiStyle);
                    roomStatus.SafeSetFontStyle(uiStyle);
                    arraylist.SafeSetFontStyle(uiStyle);
                }

                Color controlColor = customSkin ? shell : backgroundColor.GetCurrentColor();
                if (controlBackground.color != controlColor) controlBackground.color = controlColor;

                Color textColor = customSkin ? ink : textColors[1].GetCurrentColor();
                for (int i = 0; i < textObjects.Count; i++)
                {
                    TextMeshProUGUI textObject = textObjects[i];
                    if (textObject == null)
                        continue;

                    if (textObject.color != textColor) textObject.color = textColor;
                    if (fontChanged)
                    {
                        textObject.SafeSetFont(uiFont);
                        textObject.SafeSetFontStyle(uiStyle);
                    }
                }

                if (rockWatermark)
                {
                    wasRockWatermark = true;
                    watermark.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 2f) * 10f);
                }
                else if (wasRockWatermark)
                {
                    wasRockWatermark = false;
                    watermark.transform.rotation = Quaternion.identity;
                }

                Color imageColor = customSkin ? key : buttonColors[0].GetCurrentColor();
                for (int i = 0; i < imageObjects.Count; i++)
                    if (imageObjects[i].color != imageColor) imageObjects[i].color = imageColor;

                if (debugUI != null && debugUI.activeSelf)
                {
                    bool rebuiltDebug = false;
                    if (debugTextsDirty || debugBackground == null)
                    {
                        RebuildDebugTextCache();
                        rebuiltDebug = true;
                    }

                    if (debugBackground != null && debugBackground.color != controlColor) debugBackground.color = controlColor;

                    for (int i = 0; i < debugTextObjects.Count; i++)
                    {
                        TextMeshProUGUI textObject = debugTextObjects[i];
                        if (textObject == null)
                            continue;

                        if (textObject.color != textColor) textObject.color = textColor;
                        if (fontChanged || rebuiltDebug)
                        {
                            textObject.SafeSetFont(uiFont);
                            textObject.SafeSetFontStyle(uiStyle);
                        }
                    }

                    if (debugTitle != null)
                    {
                        Color debugTitleColor = customSkin ? accent : textColors[0].GetCurrentColor();
                        if (debugTitle.color != debugTitleColor) debugTitle.color = debugTitleColor;
                    }
                }

                if (!(Time.time > uiUpdateDelay)) return;

                versionLabel.SafeSetText(FollowMenuSettings("Build") + " " + PluginInfo.Version + "\n" +
                                    serverLinkNoHttps);

                roomStatus.SafeSetText(FollowMenuSettings(!PhotonNetwork.InRoom ? "Not connected to room" : "Connected to room ") +
                   (PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : ""));

                Texture2D watermarkTexture = customWatermark ?? watermarkImage;

                if (watermark.sprite == null || watermark.sprite.texture == null || watermark.sprite.texture != watermarkTexture)
                {
                    Sprite sprite = Sprite.Create(
                        watermarkTexture,
                        new Rect(0, 0, watermarkTexture.width, watermarkTexture.height),
                        new Vector2(0.5f, 0.5f),
                        100f
                    );

                    watermark.sprite = sprite;
                }
                   
                if (flipArraylist)
                {
                    controlBackground.rectTransform.anchoredPosition = new Vector2(10f, -10f);
                    controlBackground.rectTransform.anchorMin = new Vector2(0f, 1f);
                    controlBackground.rectTransform.anchorMax = new Vector2(0f, 1f);

                    arraylist.rectTransform.anchoredPosition = new Vector2(-837.5001f, -523f);
                    arraylist.rectTransform.anchorMin = new Vector2(1f, 1f);
                    arraylist.rectTransform.anchorMax = new Vector2(1f, 1f);

                    arraylist.alignment = TextAlignmentOptions.TopRight;
                }
                else
                {
                    controlBackground.rectTransform.anchoredPosition = new Vector2(-250f, -10f);
                    controlBackground.rectTransform.anchorMin = new Vector2(1f, 1f);
                    controlBackground.rectTransform.anchorMax = new Vector2(1f, 1f);

                    arraylist.rectTransform.anchoredPosition = new Vector2(837.5001f, -523f);
                    arraylist.rectTransform.anchorMin = new Vector2(0f, 1f);
                    arraylist.rectTransform.anchorMax = new Vector2(0f, 1f);

                    arraylist.alignment = TextAlignmentOptions.TopLeft;
                }

                uiUpdateDelay = Time.time + (advancedArraylist ? 0.1f : 0.5f);

                enabledModsBuffer.Clear();
                modListBuilder.Clear();
                int categoryIndex = 0;

                foreach (ButtonInfo[] buttonList in Buttons.buttons)
                {
                    bool isSettingsCat = categoryIndex >= Buttons.categoryNames.Length || Buttons.categoryNames[categoryIndex].Contains("Settings");
                    if ((hideSettings && isSettingsCat) || (onlyModsArraylist && !Buttons.IsModCategory(categoryIndex)))
                    {
                        categoryIndex++;
                        continue;
                    }

                    foreach (ButtonInfo button in buttonList)
                    {
                        try
                        {
                            if (!button.enabled || button.hideFromArraylist)
                                continue;

                            string buttonText = button.overlapText ?? button.buttonText;

                            if (inputTextColor != "green")
                                buttonText = buttonText.Replace(" <color=grey>[</color><color=green>", " <color=grey>[</color><color=" + inputTextColor + ">");

                            buttonText = FixTMProTags(buttonText);
                            buttonText = FollowMenuSettings(buttonText);
                            enabledModsBuffer.Add(buttonText);
                            modListBuilder.Append(buttonText).Append('|');
                        }
                        catch { }
                    }
                    categoryIndex++;
                }

                string arraylistKey = modListBuilder.ToString();
                if (arraylistKey != lastArraylistKey || fontChanged)
                {
                    lastArraylistKey = arraylistKey;
                    sortedModsCache.Clear();
                    sortedModsCache.AddRange(enabledModsBuffer.OrderByDescending(s => arraylist.GetPreferredValues(NoRichtextTags(s)).x));
                }

                modListBuilder.Clear();
                for (int i = 0; i < sortedModsCache.Count; i++)
                {
                    if (advancedArraylist)
                        modListBuilder.Append(flipArraylist ?
                            $"<mark=#{ColorToHex(customSkin ? shell : backgroundColor.GetCurrentColor(i * -0.1f))}C0> {sortedModsCache[i]} </mark><mark=#{ColorToHex(customSkin ? accent : buttonColors[1].GetCurrentColor(i * -0.1f))}> </mark>" :
                            $"<mark=#{ColorToHex(customSkin ? accent : buttonColors[1].GetCurrentColor(i * -0.1f))}> </mark><mark=#{ColorToHex(customSkin ? shell : backgroundColor.GetCurrentColor(i * -0.1f))}C0> {sortedModsCache[i]} </mark>").Append('\n');
                    else
                        modListBuilder.Append(sortedModsCache[i]).Append('\n');
                }

                arraylist.SafeSetText(modListBuilder.ToString());
            } else if (uiPrefab.activeSelf)
                uiPrefab.SetActive(false);
        }

        private readonly string hideGUIPath = $"{PluginInfo.BaseDirectory}/iiMenu_HideGUI.txt";

        public static bool IsGUIOpen() =>
            Instance != null ? Instance.isOpen : !File.Exists($"{PluginInfo.BaseDirectory}/iiMenu_HideGUI.txt");

        public static void SetGUIOpen(bool open)
        {
            if (Instance != null && Instance.isOpen != open)
                Instance.ToggleGUI();
        }

        private void ToggleGUI()
        {
            isOpen = !isOpen;
            if (isOpen)
            {
                if (File.Exists(hideGUIPath))
                    File.Delete(hideGUIPath);
            }
            else
            {
                if (!File.Exists(hideGUIPath))
                    File.WriteAllText(hideGUIPath, "Text file generated with ii Reborn");
            }

            ButtonInfo disableGuiButton = Buttons.GetIndex("Disable GUI");
            if (disableGuiButton != null)
                disableGuiButton.enabled = !isOpen;

            GameObject closeMessage = uiPrefab.transform.Find("Canvas")?.Find("HideMessage")?.gameObject;
            closeMessage?.SetActive(false);
        }

        private void ToggleDebug()
        {
            if (debugUI != null && debugUI.activeSelf)
                debugUI.SetActive(false);
            else
            {
                if (dynamicSounds)
                    LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/console.ogg", "Audio/Menu/console.ogg").Play(buttonClickVolume / 10f);

                debugUI.SetActive(true);
            }
        }

        private GameObject templateLine;
        public void DebugPrint(string text)
        {
            if (debugUI != null && !debugUI.activeSelf)
                return;

            Transform linesTr = debugLinesTransform ?? debugUI.transform.Find("Lines");
            GameObject line = Instantiate(templateLine, linesTr, false);
            line.SetActive(true);
            line.GetComponent<TextMeshProUGUI>().text = text;

            if (linesTr.childCount > 14)
                Destroy(linesTr.GetChild(1).gameObject);

            debugTextsDirty = true;
        }

        public void HandleDebugCommand(string command)
        {
            string[] args = command.Split(' ');
            string commandName = args[0].ToLower();
            switch (commandName)
            {
                case "print":
                    {
                        DebugPrint(args.Skip(1).Join(" "));
                        break;
                    }
                case "admin":
                    {
                        DebugPrint("The admin system has been removed from this build.");
                        break;
                    }
                case "beta":
                    {
                        PluginInfo.BetaBuild = args.Length > 1 && args[1].ToLower() == "true";
                        DebugPrint($"PluginInfo.BetaBuild is now {PluginInfo.BetaBuild}");
                        break;
                    }
                case "telemetry":
                    {
                        TelemetryClient.DisableTelemetry = args.Length < 2 || args[1].ToLower() == "false";
                        DebugPrint($"Telemetry is now {(TelemetryClient.DisableTelemetry ? "disabled" : "enabled")}");
                        break;
                    }
                case "prompt":
                    {
                        MatchCollection matches = Regex.Matches(args.Skip(1).Join(" "), @"\[(.*?)\]");
                        List<string> results = matches.Select(matches => matches.Groups).SelectMany(group => group).Select(group => group.Value).ToList();

                        string promptText = args.Length > 1 ? args[1] : "Prompt text";
                        string acceptText = args.Length > 2 ? args[2] : "Accept";
                        string declineText = args.Length > 3 ? args[3] : "Decline";

                        Prompt(promptText, () => DebugPrint("Prompt accepted"), () => DebugPrint("Prompt declined"), acceptText, declineText);
                        DebugPrint($"Propted user {promptText} {acceptText} {declineText}");

                        break;
                    }
                case "exit":
                case "quit":
                case "close":
                    {
                        Application.Quit();
                        break;
                    }
                default:
                    {
                        DebugPrint($"Unknown command: '{commandName}'");
                        break;
                    }
            }
        }

    }
}
