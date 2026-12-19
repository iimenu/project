/*
 * ii Reborn
 * Portions Copyright (C) 2025�2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later � see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using GameObjectScheduling;
using GorillaExtensions;
using GorillaGameModes;
using GorillaLocomotion;
using GorillaNetworking;
using GorillaTag.Rendering;
using GorillaTagScripts;
using HarmonyLib;
using iiMenu.Classes.Menu;
using iiMenu.Classes.Mods;
using iiMenu.Extensions;
using iiMenu.Managers;
using iiMenu.Menu;
using iiMenu.Patches.Menu;
using iiMenu.Utilities;
using Photon.Pun;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore;
using UnityEngine.UI;
using WebSocketSharp;
using static iiMenu.Menu.Main;
using static iiMenu.Utilities.AssetUtilities;
using static iiMenu.Utilities.GameModeUtilities;
using static iiMenu.Utilities.RigUtilities;
using Object = UnityEngine.Object;

namespace iiMenu.Mods
{
    public class Visuals
    {
        private static GameObject[] alienClutters;
        private static readonly string[] alienPaths = new[]
        {
            "Environment Objects/LocalObjects_Prefab/Forest/2026_Halloween_Forest/",
            "Environment Objects/LocalObjects_Prefab/Mountain/2026_Halloween_Mountain",
            "City_Pretty/Event_Overview_AlienArrival/10_02_ArrivalExperience/Arrival_Scene/2WorldRelativeObjects/EventHierarchy/1Gameplay",
            "Environment Objects/LocalObjects_Prefab/Canyon/2026_Halloween_Canyon",
            "Environment Objects/LocalObjects_Prefab/Beach/2026_Halloween_Beach"
        };

        public static void DisableAlienClutter()
        {
            if (alienClutters == null)
            {
                alienClutters = new GameObject[alienPaths.Length];
                for (int i = 0; i < alienPaths.Length; i++)
                {
                    alienClutters[i] = GameObject.Find(alienPaths[i]);
                }
            }

            foreach (var clutter in alienClutters)
            {
                if (clutter != null)
                {
                    for (int i = 0; i < clutter.transform.childCount; i++)
                    {
                        Transform child = clutter.transform.GetChild(i);
                        if (child.name.ToLower().Contains("broom"))
                        {
                            child.gameObject.SetActive(true);
                        }
                        else
                        {
                            child.gameObject.SetActive(false);
                        }
                    }
                }
            }
        }

        public static void EnableAlienClutter()
        {
            if (alienClutters != null)
            {
                foreach (var clutter in alienClutters)
                {
                    if (clutter != null)
                    {
                        for (int i = 0; i < clutter.transform.childCount; i++)
                        {
                            clutter.transform.GetChild(i).gameObject.SetActive(true);
                        }
                    }
                }
            }
        }

        private static Shader cachedGuiTextShader;
        private static Shader cachedUberShader;
        private static Shader cachedUrpUnlitShader;
        private static Shader cachedSpritesDefaultShader;

        private static Shader GuiTextShader => cachedGuiTextShader != null ? cachedGuiTextShader : (cachedGuiTextShader = Shader.Find("GUI/Text Shader"));
        private static Shader UberShader => cachedUberShader != null ? cachedUberShader : (cachedUberShader = Shader.Find("GorillaTag/UberShader"));
        private static Shader UrpUnlitShader => cachedUrpUnlitShader != null ? cachedUrpUnlitShader : (cachedUrpUnlitShader = Shader.Find("Universal Render Pipeline/Unlit"));
        private static Shader SpritesDefaultShader => cachedSpritesDefaultShader != null ? cachedSpritesDefaultShader : (cachedSpritesDefaultShader = Shader.Find("Sprites/Default"));

        private static Shader GetVisualShader() =>
            GuiTextShader ?? UrpUnlitShader ?? SpritesDefaultShader;

        private static bool SceneReady(bool roomRequired = false)
        {
            return GorillaTagger.Instance != null && GorillaTagger.Instance.headCollider != null && GTPlayer.Instance != null && (!roomRequired || PhotonNetwork.InRoom);
        }

        public static readonly Dictionary<(long, float), GameObject> auraPool = new Dictionary<(long, float), GameObject>();
        public static void VisualizeAura(Vector3 position, float range, Color color, long? indexId = null, float alpha = 0.25f)
        {
            long index = indexId ?? BitPackUtils.PackWorldPosForNetwork(position);
            var key = (index, range);

            if (!auraPool.TryGetValue(key, out GameObject visualizeGO))
            {
                visualizeGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(visualizeGO.GetComponent<Collider>());

                auraPool.Add(key, visualizeGO);
            }

            visualizeGO.SetActive(true);

            visualizeGO.transform.position = position;
            visualizeGO.transform.localScale = new Vector3(range, range, range);

            if (Buttons.GetIndex("Hidden on Camera").enabled)
                visualizeGO.layer = 19;

            Renderer auraRenderer = visualizeGO.GetComponent<Renderer>();

            Color clr = color;
            clr.a = alpha;
            auraRenderer.material.shader = GetVisualShader();
            auraRenderer.material.color = clr;
        }

        public static readonly Dictionary<(Vector3, Quaternion, Vector3), GameObject> cubePool = new Dictionary<(Vector3, Quaternion, Vector3), GameObject>();
        public static void VisualizeCube(Vector3 position, Quaternion rotation, Vector3 scale, Color color, float alpha = 0.25f)
        {
            var key = (position, rotation, scale);

            if (!cubePool.TryGetValue(key, out GameObject visualizeGO))
            {
                visualizeGO = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(visualizeGO.GetComponent<Collider>());

                cubePool.Add(key, visualizeGO);
            }

            visualizeGO.SetActive(true);

            visualizeGO.transform.position = position;
            visualizeGO.transform.localScale = scale;
            visualizeGO.transform.rotation = rotation;

            if (Buttons.GetIndex("Hidden on Camera").enabled)
                visualizeGO.layer = 19;

            Renderer auraRenderer = visualizeGO.GetComponent<Renderer>();

            Color clr = color;
            clr.a = alpha;
            auraRenderer.material.shader = GetVisualShader();
            auraRenderer.material.color = clr;
        }

        public static GameObject VisualizeAuraObject(Vector3 position, float range, Color color, float alpha = 0.25f)
        {
            GameObject visualizeGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(visualizeGO.GetComponent<Collider>());

            visualizeGO.SetActive(true);

            visualizeGO.transform.position = position;
            visualizeGO.transform.localScale = new Vector3(range, range, range);

            if (Buttons.GetIndex("Hidden on Camera").enabled)
                visualizeGO.layer = 19;

            Renderer auraRenderer = visualizeGO.GetComponent<Renderer>();

            Color clr = color;
            clr.a = alpha;
            auraRenderer.material.shader = GetVisualShader();
            auraRenderer.material.color = clr;

            return visualizeGO;
        }

        public static GameObject VisualizeCubeObject(Vector3 position, Quaternion rotation, Vector3 scale, Color color, float alpha = 0.25f)
        {
            GameObject visualizeGO = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(visualizeGO.GetComponent<Collider>());

            visualizeGO.SetActive(true);

            visualizeGO.transform.position = position;
            visualizeGO.transform.localScale = scale;
            visualizeGO.transform.rotation = rotation;

            if (Buttons.GetIndex("Hidden on Camera").enabled)
                visualizeGO.layer = 19;

            Renderer auraRenderer = visualizeGO.GetComponent<Renderer>();

            Color clr = color;
            clr.a = alpha;
            auraRenderer.material.shader = GetVisualShader();
            auraRenderer.material.color = clr;

            return visualizeGO;
        }

        public static void ConductDebug()
        {
            string text = "";
            text += "<color=blue><b>ii Reborn </b></color>" + PluginInfo.Version + "\\n \\n";
            
            string red = "<color=red>" + MathF.Floor(PlayerPrefs.GetFloat("redValue") * 255f) + "</color>";
            string green = ", <color=green>" + MathF.Floor(PlayerPrefs.GetFloat("greenValue") * 255f) + "</color>";
            string blue = ", <color=blue>" + MathF.Floor(PlayerPrefs.GetFloat("blueValue") * 255f) + "</color>";
            string redS = "<color=red>" + MathF.Round(PlayerPrefs.GetFloat("redValue") * 9f) + "</color>";
            string greenS = ", <color=green>" + MathF.Round(PlayerPrefs.GetFloat("greenValue") * 9f) + "</color>";
            string blueS = ", <color=blue>" + MathF.Round(PlayerPrefs.GetFloat("blueValue") * 9f) + "</color>";
            text += "<color=green>Color</color><color=grey>:</color> " + red + green + blue + " <color=grey>[</color>"+ redS + greenS + blueS +"<color=grey>]</color>\\n";

            string master = PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient ? "<color=grey> [</color><color=red>Master</color><color=grey>]</color>" : "";
            text += "<color=green>Name</color><color=grey>:</color> " + PhotonNetwork.LocalPlayer?.NickName + master + "\\n";

            text += "<color=green>ID</color><color=grey>:</color> " + (Settings.hideId ? "Hidden" : PhotonNetwork.LocalPlayer?.UserId) + "\\n";
            text += "<color=green>Clip</color><color=grey>:</color> " + (GUIUtility.systemCopyBuffer?.Length > 35 ? GUIUtility.systemCopyBuffer[..35] : GUIUtility.systemCopyBuffer) + "\\n";
            text += lastDeltaTime + " <color=green>FPS</color> <color=grey>|</color> " + PhotonNetwork.GetPing() + " <color=green>Ping</color>\\n";

            string room = PhotonNetwork.InRoom ? NetworkSystem.Instance.SessionIsPrivate ? "Private" : "Public" : "Not in room";
            text += "<color=green>" + NetworkSystem.Instance.regionNames[NetworkSystem.Instance.currentRegionIndex].ToUpper() + "</color> " + PhotonNetwork.PlayerList.Length + " <color=green>Players</color> <color=grey>|</color> " + room + "\\n \\n";

            text += "<color=green>Theme</color> " + themeType + "\n";
            text += "<color=green>Preferences Directory</color><color=grey>:</color> " + $"{FileUtilities.GetGamePath()}/{PluginInfo.BaseDirectory}";

            GameObject infoObject = GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/COCBodyText_TitleData");
            TextMeshPro infoText = infoObject != null ? infoObject.GetComponent<TextMeshPro>() : null;
            if (infoText != null)
                infoText.SafeSetText(text);
        }

        private static string conductHeadingText;
        private static bool conductHeadingArchived;

        public static void ArchiveConductHeading(TextMeshPro heading)
        {
            if (conductHeadingArchived || heading == null)
                return;

            conductHeadingText = heading.text;
            conductHeadingArchived = true;
        }

        public static void RestoreConductHeading()
        {
            if (!conductHeadingArchived)
                return;

            TextMeshPro heading = GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/CodeOfConductHeadingText")?.GetComponent<TextMeshPro>();

            if (heading != null)
                heading.text = conductHeadingText;

            conductHeadingArchived = false;
        }

        public static void ToggleSnow(bool enable)
        {
            GameObject weather = GetObject("Environment Objects/LocalObjects_Prefab/Forest/Environment/WeatherDayNight");
            Transform snow = weather != null ? weather.transform.Find("snow") : null;
            if (snow == null)
                return;

            snow.gameObject.SetActive(enable);
            snow.position += Vector3.one * (enable ? 0.001f : -0.001f);

            TimeOfDayDependentAudio audio = snow.GetComponent<TimeOfDayDependentAudio>();
            if (audio != null)
                audio.enabled = !enable;

            Transform particles = snow.Find("snow partic");
            if (particles != null)
                particles.gameObject.SetActive(enable);
        }

        public static void WeatherChange(bool rain)
        {
            if (BetterDayNightManager.instance == null)
                return;

            if (rain)
                BetterDayNightManager.instance.SetFixedWeather(BetterDayNightManager.WeatherType.Raining, true);
            else
                BetterDayNightManager.instance.ClearFixedWeather(true);
        }

        public static void DisableFog()
        {
            if (ZoneShaderSettings.activeInstance != null)
                ZoneShaderSettings.activeInstance.SetGroundFogValue(Color.clear, 0f, 0f, 0f);
        }

        public static void EnableFog()
        {
            if (ZoneShaderSettings.activeInstance != null)
                ZoneShaderSettings.activeInstance.SetGroundFogValue(new Color(0.9569f, 0.6941f, 0.502f, 0.1216f), 40f, 10f, 40f);
        }

        private static readonly List<TimeOfDayDependentAudio> disabledAmbientObjects = new List<TimeOfDayDependentAudio>();
        public static void DisableAmbience()
        {
            foreach (TimeOfDayDependentAudio ambientObject in GetAllType<TimeOfDayDependentAudio>())
            {
                if (ambientObject.gameObject.activeSelf)
                {
                    disabledAmbientObjects.Add(ambientObject);
                    ambientObject.gameObject.SetActive(false);
                }
            }
        }

        public static void EnableAmbience()
        {
            foreach (TimeOfDayDependentAudio ambientObject in disabledAmbientObjects)
                ambientObject.gameObject.SetActive(true);

            disabledAmbientObjects.Clear();
        }

        public static void ResetFog()
        {
            if (ZoneShaderSettings.activeInstance != null && ZoneShaderSettings.defaultsInstance != null)
                ZoneShaderSettings.activeInstance.CopySettings(ZoneShaderSettings.defaultsInstance);
        }

        /*
        public static void SpawnLightning() =>
            ManagerRegistry.LightningManager.DoLightningStrike();

        public static float GetTimeUntilNextLightningStrike()
        {
            if (ManagerRegistry.LightningManager.lightningTimestampsRealtime == null ||
                ManagerRegistry.LightningManager.lightningTimestampsRealtime.Count == 0 ||
                ManagerRegistry.LightningManager.nextLightningTimestampIndex < 0 ||
                ManagerRegistry.LightningManager.nextLightningTimestampIndex >= ManagerRegistry.LightningManager.lightningTimestampsRealtime.Count)
                return -1f; 

            float nextStrikeTime = ManagerRegistry.LightningManager.lightningTimestampsRealtime[ManagerRegistry.LightningManager.nextLightningTimestampIndex];
            float timeUntilStrike = nextStrikeTime - Time.realtimeSinceStartup;

            return timeUntilStrike < 0f ? 0f : timeUntilStrike;
        }

        public static void StrikeTimeOverlay()
        {
            float timeUntilStrike = GetTimeUntilNextLightningStrike();
            if (timeUntilStrike < 0f)
            {
                NotificationManager.information.Remove("Lightning");
                return;
            }
            NotificationManager.information["Lightning"] = $"{timeUntilStrike:F1}s";
        }
        */

        public static void CoreESP()
        {
            if (!SceneReady(true) || global::GhostReactor.instance == null || ManagerRegistry.GhostReactor.GameEntityManager == null || Overpowered.ObjectByName == null || !Overpowered.ObjectByName.ContainsKey("GhostReactorCollectibleCore"))
                return;

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;

            Color coreESPColor = fmt ? backgroundColor.GetCurrentColor() : new Color(0.41f, 0.05f, 0.70f);
            if (tt)
                coreESPColor.a = 0.5f;

            List<GameEntity> cores = ManagerRegistry.GhostReactor.GameEntityManager.entities.Where(entity => entity != null && entity.typeId == Overpowered.ObjectByName["GhostReactorCollectibleCore"]).ToList();
            if (cores.Count <= 0)
                return;
            
            for (int i = 0; i < cores.Count; i++)
            {
                Transform corePosition = cores[i].transform;
                VisualizeAura(corePosition.position, 0.15f, coreESPColor, i + 29875, coreESPColor.a);
            }
        }

        public static void CritterESP()
        {
            if (!SceneReady(true) || CrittersManager.instance == null || CrittersManager.instance.crittersPawns == null)
                return;

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;

            Color critterESPColor = fmt ? backgroundColor.GetCurrentColor() : Color.green;
            if (tt)
                critterESPColor.a = 0.5f;

            List<CrittersPawn> actors = CrittersManager.instance.crittersPawns;
            if (actors.Count <= 0)
                return;

            for (int i = 0; i < actors.Count; i++)
            {
                Transform transform = actors[i].transform;
                VisualizeAura(transform.position, 0.15f, critterESPColor, i - 192398, critterESPColor.a);
            }
        }

        public static void CreatureESP()
        {
            if (!PhotonNetwork.InRoom)
                return;

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;

            Color critterESPColor = fmt ? backgroundColor.GetCurrentColor() : Color.green;
            if (tt)
                critterESPColor.a = 0.5f;

            ThrowableBug[] bugs = GetAllType<ThrowableBug>();
            if (bugs.Length <= 0)
                return;

            for (int i = 0; i < bugs.Length; i++)
            {
                Transform transform = bugs[i].transform;
                VisualizeAura(transform.position, 0.15f, critterESPColor, i - 201782, critterESPColor.a);
            }
        }

        public static void EnemyESP()
        {
            if (!SceneReady(true) || global::GhostReactor.instance == null || ManagerRegistry.GhostReactor.GameEntityManager == null)
                return;

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;

            Color coreESPColor = fmt ? backgroundColor.GetCurrentColor() : new Color(0.41f, 0.05f, 0.70f);
            if (tt)
                coreESPColor.a = 0.5f;

            List<GameEntity> enemies = ManagerRegistry.GhostReactor.GameEntityManager.entities.Where(entity => entity != null && entity.gameObject.name.ToLower().Contains("enemy")).ToList();
            if (enemies.Count <= 0)
                return;

            for (int i = 0; i < enemies.Count; i++)
            {
                Transform enemy = enemies[i].transform;
                VisualizeAura(enemy.position, 0.15f, coreESPColor, i + 451980, coreESPColor.a);
            }
        }

        public static void ResourceESP()
        {
            if (!SceneReady(true) || ManagerRegistry.SuperInfection.SuperInfectionManager == null || ManagerRegistry.SuperInfection.GameEntityManager == null)
                return;

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;

            Color coreESPColor = fmt ? backgroundColor.GetCurrentColor() : Color.green;
            if (tt)
                coreESPColor.a = 0.5f;

            List<GameEntity> resources = ManagerRegistry.SuperInfection.GameEntityManager.entities.Where(entity => entity != null && entity.gameObject.name.Contains("Resource")).ToList();
            if (resources.Count <= 0)
                return;

            for (int i = 0; i < resources.Count; i++)
            {
                Transform resource = resources[i].transform;
                VisualizeAura(resource.position, 0.15f, coreESPColor, i + 451961280, coreESPColor.a);
            }
        }

        private static bool fullbrightEnabled;
        private static Color previousAmbientLight;
        private static AmbientMode previousAmbientMode;
        private static GameObject fullbrightLight;

        public static void FullbrightUpdate()
        {
            if (!fullbrightEnabled)
                return;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.white;
            if (BetterDayNightManager.instance != null)
                BetterDayNightManager.instance.SetTimeOfDay(3);
        }

        public static void EnableFullbright()
        {
            fullbrightEnabled = true;
            previousAmbientMode = RenderSettings.ambientMode;
            previousAmbientLight = RenderSettings.ambientLight;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.white;

            if (fullbrightLight == null && GorillaTagger.Instance != null && GorillaTagger.Instance.headCollider != null)
            {
                fullbrightLight = new GameObject("iiMenu_FullbrightLight");
                fullbrightLight.transform.SetParent(GorillaTagger.Instance.headCollider.transform, false);
                Light l = fullbrightLight.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 100f;
                l.intensity = 25f;
                l.color = Color.white;
                l.renderMode = LightRenderMode.ForcePixel;
                l.shadows = LightShadows.None;
            }
        }

        public static void DisableFullbright()
        {
            fullbrightEnabled = false;
            RenderSettings.ambientMode = previousAmbientMode;
            RenderSettings.ambientLight = previousAmbientLight;

            if (fullbrightLight != null)
                Object.Destroy(fullbrightLight);
            fullbrightLight = null;
        }

        public static void SetFullbrightStatus(bool fullBright)
        {
            if (fullBright)
                EnableFullbright();
            else
                DisableFullbright();
        }

        private static GameObject monkeLight;
        private static GameObject monkeTargetLight;
        private static Coroutine monkeLightRoutine;
        public static void Enable_MonkeLight()
        {
            if (!SceneReady() || GorillaTagger.Instance.offlineVRRig == null)
                return;

            Transform head = GorillaLocomotion.GTPlayer.Instance.headCollider.transform;
            monkeLight = new GameObject("iiMenu_MonkeLight");
            monkeLight.transform.SetParent(head, false);
            monkeLight.transform.localPosition = Vector3.forward * 0.25f;
            monkeLight.transform.localRotation = Quaternion.identity;

            Light light = monkeLight.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 50f;
            light.intensity = 40f;
            light.color = new Color(1f, 0.9569f, 0.8941f);
            light.spotAngle = 75f;
            light.renderMode = LightRenderMode.ForcePixel;
            light.shadows = LightShadows.None;

            monkeTargetLight = new GameObject("iiMenu_MonkeTargetLight");
            Light targetLight = monkeTargetLight.AddComponent<Light>();
            targetLight.type = LightType.Spot;
            targetLight.range = 50f;
            targetLight.intensity = 40f;
            targetLight.color = new Color(1f, 0.9569f, 0.8941f);
            targetLight.spotAngle = 75f;
            targetLight.renderMode = LightRenderMode.ForcePixel;
            targetLight.shadows = LightShadows.None;
            monkeTargetLight.SetActive(false);

            monkeLightRoutine = CoroutineManager.instance.StartCoroutine(MonkeLightRoutine());
        }

        private static IEnumerator MonkeLightRoutine()
        {
            while (monkeTargetLight != null)
            {
                if (gunLocked && lockTarget != null)
                {
                    monkeTargetLight.SetActive(true);
                    monkeTargetLight.transform.position = lockTarget.headMesh.transform.position + Vector3.up * 0.5f;
                    monkeTargetLight.transform.rotation = Quaternion.LookRotation(Vector3.down);
                }
                else
                    monkeTargetLight.SetActive(false);

                yield return null;
            }
        }

        public static void Disable_MonkeLight()
        {
            if (monkeLightRoutine != null && CoroutineManager.instance != null)
                CoroutineManager.instance.StopCoroutine(monkeLightRoutine);

            monkeLightRoutine = null;

            if (monkeLight != null)
                Object.Destroy(monkeLight);

            if (monkeTargetLight != null)
                Object.Destroy(monkeTargetLight);

            monkeLight = null;
            monkeTargetLight = null;
        }

        private static float removeBlindfoldDelay;
        public static void RemoveBlindfold()
        {
            if (PhotonNetwork.InRoom && Time.time > removeBlindfoldDelay)
            {
                removeBlindfoldDelay = Time.time + 0.5f;
                GameObject mainCamera = GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/Main Camera");
                if (mainCamera == null)
                    return;

                int childCount = mainCamera.transform.childCount;
                for (int i = 0; i < childCount; i++)
                {
                    GameObject v = mainCamera.transform.GetChild(i).gameObject;
                    if (v.name == "PropHunt_Blindfold_ForCameras_Prefab(Clone)")
                        Object.Destroy(v);
                }
            }
        }

        public static void WatchOn()
        {
            if (VRRig.LocalRig == null)
                return;

            Transform watchTransform = VRRig.LocalRig.transform.Find("rig/hand.L/huntcomputer (1)");
            if (watchTransform == null)
                return;

            GameObject mainwatch = watchTransform.gameObject;
            regwatchobject = Object.Instantiate(mainwatch, rightHand ? VRRig.LocalRig.transform.Find("rig/hand.R").transform : VRRig.LocalRig.transform.Find("rig/hand.L").transform, false);
            Object.Destroy(regwatchobject.GetComponent<GorillaHuntComputer>());
            regwatchobject.SetActive(true);

            Transform thething = regwatchobject.transform.Find("HuntWatch_ScreenLocal/Canvas/Anchor");
            thething.Find("Hat").gameObject.SetActive(false);
            thething.Find("Face").gameObject.SetActive(false);
            thething.Find("Badge").gameObject.SetActive(false);
            thething.Find("Material").gameObject.SetActive(false);
            thething.Find("Left Hand").gameObject.SetActive(false);
            thething.Find("Right Hand").gameObject.SetActive(false);

            regwatchText = thething.Find("Text").gameObject;
            regwatchShell = regwatchobject.transform.Find("HuntWatch_ScreenLocal").gameObject;

            regwatchShell.GetComponent<Renderer>().material = CustomBoardManager.BoardMaterial;

            if (rightHand)
            {
                regwatchShell.transform.localRotation = Quaternion.Euler(0f, 140f, 0f);
                regwatchShell.transform.parent.localPosition += new Vector3(0.025f, 0f, 0f);
                regwatchShell.transform.localPosition += new Vector3(0.025f, 0f, -0.035f);
            }
        }

        private static TMP_SpriteAsset _infoSpriteAsset;
        public static TMP_SpriteAsset InfoSprites
        {
            get
            {
                if (_infoSpriteAsset == null)
                {
                    _infoSpriteAsset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                    _infoSpriteAsset.name = "iiMenu_InfoSprites";

                    var textureList = new List<Texture2D>();
                    var spriteDataList = new List<(string name, int index)>();

                    void AddSprite(string name, Texture2D tex)
                    {
                        spriteDataList.Add((name, textureList.Count));
                        textureList.Add(tex);
                    }

                    AddSprite("Steam", LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/steam.png", "Images/Mods/Visuals/steam.png"));
                    AddSprite("Standalone", LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/oculus.png", "Images/Mods/Visuals/oculus.png"));
                    AddSprite("PC", LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/pc.png", "Images/Mods/Visuals/pc.png"));
                    for (int i = 1; i <= 5; i++)
                        AddSprite($"Ping{i}", LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/ping{i}.png", $"Images/Mods/Visuals/ping{i}.png"));

                    int maxSize = 512;
                    Texture2D spriteSheet = new Texture2D(maxSize, maxSize);
                    Rect[] rects = spriteSheet.PackTextures(textureList.ToArray(), 2, maxSize);

                    _infoSpriteAsset.spriteSheet = spriteSheet;
                    _infoSpriteAsset.material = new Material(Shader.Find("TextMeshPro/Sprite"))
                    {
                        mainTexture = spriteSheet
                    };

                    _infoSpriteAsset.spriteInfoList = new List<TMP_Sprite>();
                    Traverse.Create(_infoSpriteAsset).Field("m_Version").SetValue("1.1.0"); // TextMeshPro kills itself unless this is set.

                    _infoSpriteAsset.spriteGlyphTable.Clear();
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
                        _infoSpriteAsset.spriteGlyphTable.Add(glyph);
                    }

                    _infoSpriteAsset.spriteCharacterTable.Clear();
                    for (int i = 0; i < spriteDataList.Count; i++)
                    {
                        var (name, _) = spriteDataList[i];

                        var character = new TMP_SpriteCharacter(0xFFFE, _infoSpriteAsset.spriteGlyphTable[i])
                        {
                            name = name,
                            scale = 1f,
                            glyphIndex = (uint)i
                        };
                        _infoSpriteAsset.spriteCharacterTable.Add(character);
                    }

                    _infoSpriteAsset.UpdateLookupTables();
                }
                return _infoSpriteAsset;
            }
        }

        public static void LeaderboardInfo()
        {
            foreach (GorillaScoreBoard scoreboard in GorillaScoreboardTotalUpdater.allScoreboards)
            {
                scoreboard.boardText.richText = true;
                scoreboard.boardText.spriteAsset ??= InfoSprites;
            }
        }

        public static bool infoWatchMenuName;
        public static bool infoWatchTime;
        public static bool infoWatchClip;
        public static bool infoWatchFPS;
        public static bool infoWatchCode;
        public static void WatchStep()
        {
            if (regwatchText == null || !regwatchText.activeInHierarchy)
                return;

            bool defaultWatch = !infoWatchMenuName && !infoWatchTime && !infoWatchClip && !infoWatchFPS && !infoWatchCode;
            string watchText = "";

            Text watchTextComponent = regwatchText.GetComponent<Text>();

            if (infoWatchMenuName || defaultWatch) watchTextComponent.text = "ii Reborn\n<color=grey>";
            if (doCustomName && (infoWatchMenuName || defaultWatch))
                watchTextComponent.text = NoRichtextTags(customMenuName) + "\n<color=grey>";
            if (!infoWatchMenuName && !defaultWatch)
                watchTextComponent.text = "<color=grey>";
            
            if (infoWatchFPS || defaultWatch) watchText += lastDeltaTime + " FPS\n";
            if (infoWatchTime || defaultWatch) watchText += DateTime.Now.ToString("hh:mm tt") + "\n";
            if (infoWatchCode) watchText += (PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : "Not in room") + "\n";
            if (infoWatchClip) watchText += "Clip: " + (GUIUtility.systemCopyBuffer.Length > 20 ? GUIUtility.systemCopyBuffer[..20] : GUIUtility.systemCopyBuffer) + "\n";

            watchText += "</color>";
            watchTextComponent.color = textColors[0].GetCurrentColor();
            watchTextComponent.text += watchText;
            if (lowercaseMode)
                watchTextComponent.text = watchTextComponent.text.ToLower();
            if (uppercaseMode)
                watchTextComponent.text = watchTextComponent.text.ToUpper();
        }

        public static void WatchOff()
        {
            if (regwatchobject != null)
                Object.Destroy(regwatchobject);

            regwatchobject = null;
            regwatchText = null;
            regwatchShell = null;
        }

        public static Material oldSkyMat;
        public static void DoCustomSkyboxColor()
        {
            GameObject sky = GetObject("Environment Objects/LocalObjects_Prefab/Standard Sky");
            Renderer renderer = sky != null ? sky.GetComponent<Renderer>() : null;
            if (renderer != null)
                oldSkyMat = renderer.material;
        }

        public static void CustomSkyboxColor()
        {
            GameObject sky = GetObject("Environment Objects/LocalObjects_Prefab/Standard Sky");
            Renderer renderer = sky != null ? sky.GetComponent<Renderer>() : null;
            if (renderer != null && CustomBoardManager.BoardMaterial != null)
                renderer.material = CustomBoardManager.BoardMaterial;
        }

        public static void UnCustomSkyboxColor()
        {
            GameObject sky = GetObject("Environment Objects/LocalObjects_Prefab/Standard Sky");
            Renderer renderer = sky != null ? sky.GetComponent<Renderer>() : null;
            if (renderer != null && oldSkyMat != null)
                renderer.material = oldSkyMat;
        }

        private static GameObject greenBox;
        private static Vector3 preGreenScreenPos;
        private static bool greenScreenActive;

        public static void GreenScreen()
        {
            if (!greenScreenActive)
            {
                preGreenScreenPos = GorillaTagger.Instance.rigidbody.transform.position;
                greenScreenActive = true;
            }

            Vector3 tpPos = new Vector3(0f, 200f, 0f);
            TeleportPlayer(tpPos);
            GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;

            if (greenBox == null)
            {
                greenBox = new GameObject("GreenScreenBox");
                greenBox.transform.position = tpPos;

                Material greenMat = new Material(GuiTextShader);
                greenMat.color = Color.green;

                Vector3[] positions = {
                    new Vector3(0, -5, 0),
                    new Vector3(0, 5, 0),
                    new Vector3(-5, 0, 0),
                    new Vector3(5, 0, 0),
                    new Vector3(0, 0, -5),
                    new Vector3(0, 0, 5)
                };

                Vector3[] scales = {
                    new Vector3(10, 1, 10),
                    new Vector3(10, 1, 10),
                    new Vector3(1, 10, 10),
                    new Vector3(1, 10, 10),
                    new Vector3(10, 10, 1),
                    new Vector3(10, 10, 1)
                };

                for (int i = 0; i < 6; i++)
                {
                    GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.transform.SetParent(greenBox.transform);
                    wall.transform.localPosition = positions[i];
                    wall.transform.localScale = scales[i];
                    wall.GetComponent<Renderer>().material = greenMat;
                    
                    if (i != 0) 
                        Object.Destroy(wall.GetComponent<Collider>());
                }
            }
        }

        public static void FixGreenScreen()
        {
            if (greenScreenActive)
            {
                TeleportPlayer(preGreenScreenPos);
                GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
                greenScreenActive = false;
            }

            if (greenBox != null)
            {
                Object.Destroy(greenBox);
                greenBox = null;
            }
        }

        public static TrailRenderer trailRenderer;
        public static void DrawGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun(GTPlayer.Instance.locomotionEnabledLayers);
                GameObject NewPointer = GunData.NewPointer;
                
                if (trailRenderer == null)
                {
                    GameObject trailHolder = new GameObject("iiMenu_DrawGunTrail");

                    trailRenderer = trailHolder.AddComponent<TrailRenderer>();
                    trailRenderer.startWidth = 0.1f;
                    trailRenderer.endWidth = 0.1f;

                    trailRenderer.minVertexDistance = 0.05f;

                    trailRenderer.material.shader = GuiTextShader;
                    trailRenderer.time = float.PositiveInfinity;
                    
                    trailRenderer.startColor = Color.black;
                    trailRenderer.endColor = Color.black;

                    if (smoothLines)
                    {
                        trailRenderer.numCapVertices = 10;
                        trailRenderer.numCornerVertices = 5;
                    }
                }

                trailRenderer.emitting = GetGunInput(true);
                trailRenderer.gameObject.transform.position = NewPointer.transform.position;
            }
        }

        public static void DisableDrawGun()
        {
            if (trailRenderer != null)
                Object.Destroy(trailRenderer.gameObject);

            trailRenderer = null;
        }

        private static Material tapMat;
        private static Texture2D tapTxt;
        private static Texture2D warningTxt;

        private static readonly Dictionary<VRRig, object[]> handTaps = new Dictionary<VRRig, object[]>();
        public static void OnHandTapGamesenseRing(VRRig rig, Vector3 position)
        {
            if (rig.isLocal)
                return;

            if (Vector3.Distance(GorillaTagger.Instance.bodyCollider.transform.position, position) > 20f)
                return;

            handTaps[rig] = new object[]
            {
                rig,
                position,
                Time.time,
                null
            };
        }

        public static void GamesenseRing()
        {
            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;

            List<VRRig> toRemove = new List<VRRig>();
            List<object[]> handTapValues = handTaps.Values.ToList();

            for (int i = 0; i < handTaps.Count; i++)
            {
                object[] handTapData = handTapValues[i];
                VRRig rig = (VRRig)handTapData[0];
                Vector3 position = (Vector3)handTapData[1];

                float timestamp = (float)handTapData[2];
                GameObject gameObject = (GameObject)handTapData[3];

                if (Time.time > timestamp + 1f)
                {
                    toRemove.Add(rig);
                    continue;
                }

                if (gameObject == null)
                {
                    gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(gameObject.GetComponent<Collider>());

                    if (tapMat == null)
                    {
                        tapMat = new Material(UrpUnlitShader);

                        if (tapTxt == null)
                            tapTxt = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/footstep.png", "Images/Mods/Visuals/footstep.png");

                        if (warningTxt == null)
                            warningTxt = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/warning.png", "Images/Mods/Visuals/warning.png");

                        tapMat.SetFloat("_Surface", 1);
                        tapMat.SetFloat("_Blend", 0);
                        tapMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        tapMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        tapMat.SetFloat("_ZWrite", 0);
                        tapMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        tapMat.renderQueue = (int)RenderQueue.Transparent;
                    }

                    Color targetColor = rig.GetColor();

                    if (hoc)
                        gameObject.layer = 19;

                    if (fmt)
                        targetColor = backgroundColor.GetCurrentColor();
                    if (tt)
                        targetColor = new Color(targetColor.r, targetColor.g, targetColor.b, 0.5f);

                    gameObject.GetComponent<Renderer>().material = tapMat;
                    gameObject.GetComponent<Renderer>().material.mainTexture = VRRig.LocalRig.IsTagged() ? rig.IsTagged() ? tapTxt : warningTxt : rig.IsTagged() ? warningTxt : tapTxt;
                    gameObject.GetComponent<Renderer>().material.color = targetColor;

                    handTaps[rig][3] = gameObject;
                }

                Renderer renderer = gameObject.GetComponent<Renderer>();

                Vector3 toTarget = position - iiMenu.Menu.Main.MainCam.transform.position;
                toTarget.Normalize();

                Vector3 camForward = iiMenu.Menu.Main.MainCam.transform.forward.normalized;
                Vector3 camRight = iiMenu.Menu.Main.MainCam.transform.right.normalized;
                Vector3 camUp = iiMenu.Menu.Main.MainCam.transform.up.normalized;

                float x = Vector3.Dot(toTarget, camRight);
                float y = Vector3.Dot(toTarget, camUp);

                Vector2 dirInPlane = new Vector2(x, y).normalized;

                float ringRadius = 0.2f;
                Vector3 ringOffset = (camRight * dirInPlane.x + camUp * dirInPlane.y) * ringRadius;
                Vector3 ringCenter = iiMenu.Menu.Main.MainCam.transform.position + camForward * 0.5f;

                Vector3 finalPos = ringCenter + ringOffset;
                gameObject.transform.position = finalPos;

                gameObject.transform.rotation = Quaternion.LookRotation(finalPos - iiMenu.Menu.Main.MainCam.transform.position, -iiMenu.Menu.Main.MainCam.transform.up);
                iiMenu.Menu.Main.MainCam.transform.forward.X_Z();

                float t = Mathf.Lerp(1f, 0f, Time.time - timestamp);

                Color color = renderer.material.color;
                color.a = Mathf.Clamp01(t);
                renderer.material.color = color;

                gameObject.transform.localScale = new Vector3(0.05f, 0.05f, 0.01f);
            }

            foreach (VRRig removal in toRemove)
            {
                if ((GameObject)handTaps[removal][3] != null)
                    Object.Destroy((GameObject)handTaps[removal][3]);

                handTaps.Remove(removal);
            }
        }

        public static void DisableGamesenseRing()
        {
            foreach (var removal in handTaps.Where(removal => removal.Value[3] != null))
            {
                Object.Destroy((GameObject)removal.Value[3]);
            }

            handTaps.Clear();

            HandTapPatch.OnHandTap -= OnHandTapGamesenseRing;
        }

        public static bool PerformanceVisuals;

        public static float PerformanceModeStep = 0.2f;
        public static int PerformanceModeStepIndex = 2;
        public static void ChangePerformanceModeVisualStep(bool positive = true)
        {
            if (positive)
                PerformanceModeStepIndex++;
            else
                PerformanceModeStepIndex--;

            PerformanceModeStepIndex %= 11;
            if (PerformanceModeStepIndex < 0)
                PerformanceModeStepIndex = 10;

            PerformanceModeStep = PerformanceModeStepIndex / 10f;
            Buttons.GetIndex("Change Performance Visuals Step").overlapText = "Change Performance Visuals Step <color=grey>[</color><color=green>" + PerformanceModeStep + "</color><color=grey>]</color>";
        }

        public static float PerformanceVisualDelay;
        public static int DelayChangeStep;

        public static readonly Dictionary<string, GameObject> labelDictionary = new Dictionary<string, GameObject>();
        public static readonly Dictionary<bool, List<int>> labelDistances = new Dictionary<bool, List<int>>();
        public static float GetLabelDistance(bool leftHand)
        {
            if (!labelDistances.TryGetValue(leftHand, out List<int> frames))
            {
                frames = new List<int> { Time.frameCount };
                labelDistances[leftHand] = frames;
                return 0.2f;
            }

            if (frames[0] == Time.frameCount)
            {
                frames.Add(Time.frameCount);
                return 0.1f + Time.frameCount * 0.1f;
            }

            frames.Clear();
            frames.Add(Time.frameCount);
            return 0.1f + frames.Count * 0.1f;
        }

        public static void GetLabel(string codeName, bool leftHand, string text, Color color)
        {
            if (!labelDictionary.TryGetValue(codeName, out GameObject go))
            {
                go = new GameObject(codeName);
                if (Buttons.GetIndex("Hidden Labels").enabled)
                    go.layer = 19;

                go.transform.localScale = Vector3.one * (0.25f * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f));

                labelDictionary.Add(codeName, go);
            }

            go.SetActive(true);
            
            TextMeshPro TextMeshPro = go.GetOrAddComponent<TextMeshPro>();
            TextMeshPro.color = color;
            TextMeshPro.fontSize = 2.4f;
            TextMeshPro.SafeSetFontStyle(activeFontStyle);
            TextMeshPro.SafeSetFont(activeFont);
            TextMeshPro.alignment = TextAlignmentOptions.Center;

            TextMeshPro.SafeSetText(text);

            go.transform.position = (leftHand ? GorillaTagger.Instance.leftHandTransform : GorillaTagger.Instance.rightHandTransform).position + Vector3.up * (GetLabelDistance(leftHand) * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f));
            go.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
            go.transform.Rotate(0f, 180f, 0f);
        }


        public static string OverallPlaytime;
        private static float playtime;
        public static void UpdatePlaytime()
        {
            CoroutineManager.instance.StartCoroutine(Updateplaytime());
        }
        private static IEnumerator Updateplaytime() 
        {
            playtime += Time.deltaTime;

            TimeSpan time = TimeSpan.FromSeconds(playtime);
            OverallPlaytime = $"{time.Hours:D2}:{time.Minutes:D2}:{time.Seconds:D2}";
            yield return new WaitForSeconds(0.1f);
        }

        public static void ExtraRoomInfo(bool? overlapInRoom = null)
        {
            if (overlapInRoom ?? PhotonNetwork.InRoom)
            {
                NetworkSystem.Instance.CurrentRoom.CustomProps.TryGetValue("platform", out var platform);
                NetworkSystem.Instance.CurrentRoom.CustomProps.TryGetValue("language", out var language);
                NetworkSystem.Instance.CurrentRoom.CustomProps.TryGetValue("mmrTier", out var mmrTier);

                NotificationManager.information["Language"] = language?.ToString() ?? "Unknown";
                NotificationManager.information["Platform"] = platform?.ToString() ?? "Unknown";
                if (mmrTier != null)
                    NotificationManager.information["MMR Tier"] = mmrTier.ToString();
            }
            else
            {
                NotificationManager.information.Remove("Language");
                NotificationManager.information.Remove("MMR Tier");
            }
        }

        public static void VelocityLabel()
        {
            if (DoPerformanceCheck())
                return;

            GetLabel
            (
                "Velocity",
                false,
                $"{GorillaTagger.Instance.rigidbody.linearVelocity.magnitude:F1}m/s",
                GorillaTagger.Instance.rigidbody.linearVelocity.magnitude >= GTPlayer.Instance.maxJumpSpeed ? Color.green : Color.white
            );
        }

        private static string FormatTimer(int seconds)
        {
            int minutes = seconds / 60;
            int remainingSeconds = seconds % 60;

            string timeString = $"{minutes:D2}:{remainingSeconds:D2}";

            return timeString;
        }

        private static float startTime;
        private static float endTime;
        private static bool lastWasTagged;
        public static void TimeLabel()
        {
            if (DoPerformanceCheck())
                return;

            if (PhotonNetwork.InRoom)
            {
                bool isThereTagged = InfectedList().Count > 0;

                if (isThereTagged)
                {
                    bool playerIsTagged = VRRig.LocalRig.IsTagged();
                    switch (playerIsTagged)
                    {
                        case true when !lastWasTagged:
                            endTime = Time.time - startTime;
                            break;
                        case false when lastWasTagged:
                            startTime = Time.time;
                            break;
                    }

                    lastWasTagged = playerIsTagged;

                    GetLabel
                    (
                        "Time",
                        false,
                        FormatTimer(Mathf.FloorToInt(playerIsTagged ? endTime : Time.time - startTime)),
                        playerIsTagged ? Color.green : Color.white
                    );
                }
                else
                    startTime = Time.time;
            }
        }

        public static void PingOverlay()
        {
            VRRig masterRig = PhotonNetwork.MasterClient?.VRRig();
            if (!PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient || masterRig == null || !playerPing.ContainsKey(masterRig))
            {
                NotificationManager.information["Ping"] = PhotonNetwork.GetPing() + "ms";
                return;
            }

            NotificationManager.information["Ping"] = (masterRig.GetPing() + PhotonNetwork.GetPing()) + "ms";
        }

        public static void NearbyTaggerOverlay()
        {
            if (DoPerformanceCheck())
                return;
            float closest = float.MaxValue;
            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (vrrig.IsTagged() != VRRig.LocalRig.IsTagged())
                {
                    float dist = Vector3.Distance(GorillaTagger.Instance.headCollider.transform.position, vrrig.headMesh.transform.position);
                    if (dist < closest)
                        closest = dist;
                }
            }
            if (!Mathf.Approximately(closest, float.MaxValue))
                NotificationManager.information["Nearby"] = $"{closest:F1}m";
            else
                NotificationManager.information.Remove("Nearby");
        }

        public static void InfoOverlayGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    NotificationManager.information["Name"] = lockTarget.GetName();
                    NotificationManager.information["Color"] = lockTarget.GetColor().ToRGBString();
                    NotificationManager.information["ID"] = lockTarget.GetPlayer().UserId;
                    NotificationManager.information["Platform"] = lockTarget.GetPlatform();
                    NotificationManager.information["Ping"] = lockTarget.GetPing().ToString();
                    NotificationManager.information["FPS"] = lockTarget.fps.ToString();
                    NotificationManager.information["Creation Date"] = lockTarget.GetCreationDate();
                    NotificationManager.information["Turn"] = $"{lockTarget.turnType.ToTitleCase()} {lockTarget.turnFactor}";
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }
            else
            {
                if (gunLocked)
                {
                    NotificationManager.information.Remove("Name");
                    NotificationManager.information.Remove("Color");
                    NotificationManager.information.Remove("ID");
                    NotificationManager.information.Remove("Platform");
                    NotificationManager.information.Remove("Ping");
                    NotificationManager.information.Remove("FPS");
                    NotificationManager.information.Remove("Creation Date");
                    NotificationManager.information.Remove("Turn");
                }
            }
        }

        public static void EnableDebugHUD()
        {
            if (iiMenu.Menu.Main.MainCam == null)
                return;

            Transform debugCanvas = iiMenu.Menu.Main.MainCam.transform.Find("DebugCanvas");
            DebugHudStats debugStats = debugCanvas != null ? debugCanvas.GetComponent<DebugHudStats>() : null;
            if (debugStats == null)
                return;

            debugStats._builder = new StringBuilder();
            debugStats._drawCallsRecorder = ProfilerRecorder.StartNew(
                ProfilerCategory.Render,
                "Draw Calls Count"
            );
            debugStats._trisRecorder = ProfilerRecorder.StartNew(
                ProfilerCategory.Render,
                "Tris Count"
            );

            debugStats.gameObject.SetActive(true);
            debugStats.text.gameObject.SetActive(true);

            debugStats.enabled = true;
        }

        public static void DisableDebugHUD()
        {
            if (iiMenu.Menu.Main.MainCam == null)
                return;

            Transform debugCanvas = iiMenu.Menu.Main.MainCam.transform.Find("DebugCanvas");
            DebugHudStats debugStats = debugCanvas != null ? debugCanvas.GetComponent<DebugHudStats>() : null;
            if (debugStats != null)
                debugStats.gameObject.SetActive(false);
        }

        public static void NearbyTaggerLabel()
        {
            if (DoPerformanceCheck())
                return;

            if (!VRRig.LocalRig.IsTagged())
            {
                float closest = float.MaxValue;
                foreach (VRRig vrrig in VRRigCache.ActiveRigs)
                {
                    if (vrrig.IsTagged() != VRRig.LocalRig.IsTagged())
                    {
                        float dist = Vector3.Distance(GorillaTagger.Instance.headCollider.transform.position, vrrig.headMesh.transform.position);
                        if (dist < closest)
                            closest = dist;
                    }
                }

                if (!Mathf.Approximately(closest, float.MaxValue))
                {
                    Color colorn = Color.green;

                    if (closest < 30f)
                        colorn = Color.yellow;
                    
                    if (closest < 20f)
                        colorn = new Color32(255, 90, 0, 255);
                    
                    if (closest < 10f)
                        colorn = Color.red;

                    GetLabel("NearbyTagger", true, $"{closest:F1}m", colorn);
                }
            }
        }

        public static void LastLabel()
        {
            if (DoPerformanceCheck())
                return;

            if (PhotonNetwork.InRoom)
            {
                bool isThereTagged = InfectedList().Count > 0;
                int left = PhotonNetwork.PlayerList.Length - InfectedList().Count;

                if (isThereTagged)
                {
                    GetLabel
                    (
                        "LastLabel",
                        true,
                        left + " left",
                        left <= 1 && !VRRig.LocalRig.IsTagged() ? Color.green : Color.white
                    );
                }
            }
        }

        public static void FakeUnbanSelf()
        {
            PhotonNetworkController.Instance.UpdateTriggerScreens();
            GorillaScoreboardTotalUpdater.instance.ClearOfflineFailureText();
            GorillaComputer.instance.screenText.DisableFailedState();
            GorillaComputer.instance.functionSelectText.DisableFailedState();
        }

        private static GameObject visualizerObject;
        private static GameObject visualizerOutline;
        public static void CreateAudioVisualizer()
        {
            visualizerObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            visualizerOutline = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(visualizerObject.GetComponent<Collider>());
            Object.Destroy(visualizerOutline.GetComponent<Collider>());
        }

        public static void AudioVisualizer()
        {
            if (!SceneReady() || visualizerObject == null || visualizerOutline == null)
                return;

            Renderer visualizerRenderer = visualizerObject.GetComponent<Renderer>();
            Renderer outlineRenderer = visualizerOutline.GetComponent<Renderer>();
            if (visualizerRenderer == null || outlineRenderer == null)
                return;

            visualizerRenderer.material.color = backgroundColor.GetCurrentColor();
            outlineRenderer.material.color = buttonColors[0].GetCurrentColor();

            Physics.Raycast(GorillaTagger.Instance.bodyCollider.transform.position - new Vector3(0f, 0.2f, 0f), Vector3.down, out var Ray, 512f, GTPlayer.Instance.locomotionEnabledLayers);
            visualizerObject.transform.position = Ray.point;
            visualizerObject.transform.rotation = Quaternion.LookRotation(Ray.normal) * Quaternion.Euler(90f, 0f, 0f);

            float size = 0f;
            GorillaSpeakerLoudness recorder = VRRig.LocalRig.GetComponent<GorillaSpeakerLoudness>();
            if (recorder != null)
                size = recorder.Loudness;

            size *= 16f;
            visualizerObject.transform.localScale = new Vector3(size, 0.05f, size);

            visualizerRenderer.enabled = size > 0.05f;
            outlineRenderer.enabled = size > 0.05f;

            visualizerOutline.transform.position = visualizerObject.transform.position;
            visualizerOutline.transform.rotation = visualizerObject.transform.rotation;
            visualizerOutline.transform.localScale = new Vector3(size + 0.05f, 0.025f, size + 0.05f);
        }

        public static void DestroyAudioVisualizer()
        {
            if (visualizerObject != null)
                Object.Destroy(visualizerObject);
            if (visualizerOutline != null)
                Object.Destroy(visualizerOutline);

            visualizerObject = null;
            visualizerOutline = null;
        }

        private static GameObject headPos;
        private static GameObject leftHandPos;
        private static GameObject rightHandPos;
        public static void ShowServerPosition()
        {
            if (headPos == null)
            {
                headPos = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(headPos.GetComponent<Collider>());
                headPos.transform.localScale = new Vector3(0.3f, 0.3f, 0.3f);
            }

            if (leftHandPos == null)
            {
                leftHandPos = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(leftHandPos.GetComponent<Collider>());
                leftHandPos.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);
            }

            if (rightHandPos == null)
            {
                rightHandPos = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(rightHandPos.GetComponent<Collider>());
                rightHandPos.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);
            }

            headPos.transform.position = ServerPos;
            leftHandPos.transform.position = ServerLeftHandPos;
            rightHandPos.transform.position = ServerRightHandPos;
        }

        public static void ShowScheduledObjects()
        {
            foreach (GameObjectScheduler scheduledObject in GetAllType<GameObjectScheduler>())
            {
                scheduledObject.gameObject.SetActive(true);
                foreach (GameObject gameObject in scheduledObject.scheduledGameObject)
                    gameObject.SetActive(true);
                foreach (Transform child in scheduledObject.gameObject.transform)
                    child.gameObject.SetActive(true);
                scheduledObject.enabled = false;
            }
        }

        public static void DisableShowServerPosition()
        {
            if (headPos != null)
                Object.Destroy(headPos);

            if (leftHandPos != null)
                Object.Destroy(leftHandPos);

            if (rightHandPos != null)
                Object.Destroy(rightHandPos);
        }

        private static readonly Dictionary<VRRig, LineRenderer> predictions = new Dictionary<VRRig, LineRenderer>();
        public static void JumpPredictions()
        {
            List<VRRig> toRemove = new List<VRRig>();

            foreach (var lines in predictions.Where(lines => !VRRigCache.ActiveRigs.Contains(lines.Key)))
            {
                toRemove.Add(lines.Key);
                Object.Destroy(lines.Value.gameObject);
            }

            foreach (VRRig rig in toRemove)
                predictions.Remove(rig);

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;
            bool thinTracers = Buttons.GetIndex("Thin Tracers").enabled;

            foreach (var rig in VRRigCache.ActiveRigs.Where(rig => !rig.isLocal))
            {
                if (!predictions.TryGetValue(rig, out LineRenderer Line))
                {
                    GameObject LineObject = new GameObject("LineObject");
                    Line = LineObject.AddComponent<LineRenderer>();
                    if (smoothLines)
                    {
                        Line.numCapVertices = 10;
                        Line.numCornerVertices = 5;
                    }
                    Line.material.shader = GuiTextShader;
                    Line.startWidth = 0.025f;
                    Line.endWidth = 0.025f;
                    Line.positionCount = 25;
                    Line.useWorldSpace = true;
                    predictions.Add(rig, Line);
                }

                if (hoc) 
                    Line.gameObject.layer = 19;

                Color color = rig.GetColor();

                if (fmt) 
                    color = backgroundColor.GetCurrentColor();
                if (tt) 
                    color = new Color(color.r, color.g, color.b, 0.5f);

                float width = thinTracers ? 0.0075f : 0.025f;
                Line.startWidth = width;
                Line.endWidth = width;

                Line.startColor = color;
                Line.endColor = color;

                Vector3 position = rig.syncPos;
                Vector3 velocity = rig.LatestVelocity();

                if (velocity.magnitude < 1.5f)
                    continue;

                DrawTrajectory(position, velocity, Line);
            }
        }

        public static void DisableJumpPredictions()
        {
            foreach (KeyValuePair<VRRig, LineRenderer> pred in predictions)
                Object.Destroy(pred.Value.gameObject);

            predictions.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> hitboxESP = new Dictionary<VRRig, GameObject>();
        public static void HitboxPredictions()
        {
            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;

            List<VRRig> toRemove = new List<VRRig>();

            foreach (var box in hitboxESP.Where(box => !VRRigCache.ActiveRigs.Contains(box.Key)))
            {
                toRemove.Add(box.Key);
                Object.Destroy(box.Value);
            }

            foreach (VRRig rig in toRemove)
                hitboxESP.Remove(rig);

            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                if (!hitboxESP.TryGetValue(vrrig, out GameObject box))
                {
                    box = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    Object.Destroy(box.GetComponent<BoxCollider>());

                    box.transform.localScale = new Vector3(0.5f, 0.5f, 0f);
                    box.GetComponent<Renderer>().material.shader = GuiTextShader;

                    hitboxESP.Add(vrrig, box);
                }

                Color color = vrrig.playerColor;
                if (fmt)
                    color = backgroundColor.GetCurrentColor();
                if (tt)
                    color.a = 0.5f;
                if (hoc)
                    box.layer = 19;

                Vector3 velocity = vrrig.LatestVelocity();
                    
                box.GetComponent<Renderer>().enabled = velocity.magnitude > 1f;
                box.GetComponent<Renderer>().material.color = color;

                box.transform.position = vrrig.transform.position + (velocity * 0.5f);
            }
        }

        public static void DisableHitboxPredictions()
        {
            foreach (KeyValuePair<VRRig, GameObject> box in hitboxESP)
                Object.Destroy(box.Value);

            hitboxESP.Clear();
        }

        // TODO: Fix the other players' slingshot trajectory prediction.
        // TODO: Fix gravity of slingshot prediction

        public static readonly Dictionary<SlingshotProjectile, LineRenderer> trajectoryPool = new Dictionary<SlingshotProjectile, LineRenderer>();
        public static LineRenderer localTrajectoryLine;

        public static void PaintbrawlTrajectories()
        {
            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;
            bool thinTracers = Buttons.GetIndex("Thin Tracers").enabled;

            List<SlingshotProjectile> toRemoveTrajectories = new List<SlingshotProjectile>();
            foreach (KeyValuePair<SlingshotProjectile, LineRenderer> key in trajectoryPool)
            {
                if (!key.Value.gameObject.activeSelf)
                {
                    toRemoveTrajectories.Add(key.Key);
                    Object.Destroy(key.Value.gameObject);
                }
                else
                    key.Value.gameObject.SetActive(false);
            }

            foreach (SlingshotProjectile item in toRemoveTrajectories)
                trajectoryPool.Remove(item);

            void LoopProjectileArray(LoopingArray<ProjectileTracker.ProjectileInfo> projectileArray)
            {
                if (projectileArray == null || projectileArray.Length <= 0) return;
                for (int index = 0; index < projectileArray.Length; index++)
                {
                    SlingshotProjectile projectileInstance = projectileArray[index].projectileInstance;
                    if (projectileInstance == null || !projectileInstance.gameObject.activeSelf) continue;

                    if ((VRRig.LocalRig.GetSlingshot() as Slingshot).dummyProjectile && (VRRig.LocalRig.GetSlingshot() as Slingshot).dummyProjectile.GetComponent<SlingshotProjectile>() == projectileInstance) continue;

                    if (!trajectoryPool.TryGetValue(projectileInstance, out LineRenderer Line))
                    {
                        GameObject LineObject = new GameObject("LineObject");
                        Line = LineObject.AddComponent<LineRenderer>();
                        if (smoothLines)
                        {
                            Line.numCapVertices = 10;
                            Line.numCornerVertices = 5;
                        }
                        Line.material.shader = GuiTextShader;
                        Line.startWidth = 0.025f;
                        Line.endWidth = 0.025f;
                        Line.positionCount = 25;
                        Line.useWorldSpace = true;
                        trajectoryPool.Add(projectileInstance, Line);
                    }

                    Line.gameObject.SetActive(true);

                    if (hoc)
                        Line.gameObject.layer = 19;

                    Color color = projectileInstance.teamColor;

                    if (fmt)
                        color = backgroundColor.GetCurrentColor();
                    if (tt)
                        color = new Color(color.r, color.g, color.b, 0.5f);

                    float width = thinTracers ? 0.0075f : 0.025f;
                    Line.startWidth = width;
                    Line.endWidth = width;

                    Line.startColor = color;
                    Line.endColor = color;

                    Vector3 position = projectileInstance.transform.position;
                    Vector3 velocity = projectileInstance.projectileRigidbody.linearVelocity;

                    Vector3 gravity = Physics.gravity + (projectileInstance.forceComponent?.force ?? Vector3.zero);

                    DrawTrajectory(position, velocity, Line, NoInvisLayerMask(), gravity);
                }
            }

            foreach (LoopingArray<ProjectileTracker.ProjectileInfo> projectileArray in ProjectileTracker.m_playerProjectiles.Values)
                LoopProjectileArray(projectileArray);

            LoopProjectileArray(ProjectileTracker.m_localProjectiles);

            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (rig.IsLocal()) continue;

                Slingshot playerSlingshot = rig.GetSlingshot() as Slingshot;
                if (playerSlingshot != null)
                {
                    if (playerSlingshot.InDrawingState() && playerSlingshot.dummyProjectile != null)
                    {
                        SlingshotProjectile projectileInstance = playerSlingshot.dummyProjectile.GetComponent<SlingshotProjectile>();
                        if (projectileInstance == null || !projectileInstance.gameObject.activeSelf) continue;

                        if (!trajectoryPool.TryGetValue(projectileInstance, out LineRenderer Line))
                        {
                            GameObject LineObject = new GameObject("LineObject");
                            Line = LineObject.AddComponent<LineRenderer>();
                            if (smoothLines)
                            {
                                Line.numCapVertices = 10;
                                Line.numCornerVertices = 5;
                            }
                            Line.material.shader = GuiTextShader;
                            Line.startWidth = 0.025f;
                            Line.endWidth = 0.025f;
                            Line.positionCount = 25;
                            Line.useWorldSpace = true;
                            trajectoryPool.Add(projectileInstance, Line);
                        }

                        Line.gameObject.SetActive(true);

                        if (hoc)
                            Line.gameObject.layer = 19;

                        Color color = rig.GetColor();

                        if (fmt)
                            color = backgroundColor.GetCurrentColor();
                        if (tt)
                            color = new Color(color.r, color.g, color.b, 0.5f);

                        float width = thinTracers ? 0.0075f : 0.025f;
                        Line.startWidth = width;
                        Line.endWidth = width;

                        Line.startColor = color;
                        Line.endColor = color;

                        Vector3 position = playerSlingshot.GetTrueLaunchPosition();
                        Vector3 velocity = playerSlingshot.GetNetworkedLaunchVelocity();

                        Vector3 gravity = Physics.gravity + (projectileInstance.forceComponent?.force ?? Vector3.zero);

                        DrawTrajectory(position, velocity, Line, NoInvisLayerMask(), gravity);
                    }
                }
            }

            if (localTrajectoryLine != null)
            {
                if (!localTrajectoryLine.gameObject.activeSelf)
                {
                    localTrajectoryLine = null;
                    Object.Destroy(localTrajectoryLine.gameObject);
                }
                else
                    localTrajectoryLine.gameObject.SetActive(false);
            }

            Slingshot localSlingshot = VRRig.LocalRig.GetSlingshot() as Slingshot;
            if (localSlingshot == null || !localSlingshot.InDrawingState())
                return;

            if (localTrajectoryLine == null)
            {
                GameObject LineObject = new GameObject("LineObject");
                localTrajectoryLine = LineObject.AddComponent<LineRenderer>();
                if (smoothLines)
                {
                    localTrajectoryLine.numCapVertices = 10;
                    localTrajectoryLine.numCornerVertices = 5;
                }
                localTrajectoryLine.material.shader = GuiTextShader;
                localTrajectoryLine.startWidth = 0.025f;
                localTrajectoryLine.endWidth = 0.025f;
                localTrajectoryLine.positionCount = 25;
                localTrajectoryLine.useWorldSpace = true;
            }

            localTrajectoryLine.gameObject.SetActive(true);

            if (hoc)
                localTrajectoryLine.gameObject.layer = 19;

            Color localColor = VRRig.LocalRig.GetColor();

            if (fmt)
                localColor = backgroundColor.GetCurrentColor();
            if (tt)
                localColor = new Color(localColor.r, localColor.g, localColor.b, 0.5f);

            float localWidth = thinTracers ? 0.0075f : 0.025f;
            localTrajectoryLine.startWidth = localWidth;
            localTrajectoryLine.endWidth = localWidth;

            localTrajectoryLine.startColor = localColor;
            localTrajectoryLine.endColor = localColor;

            Vector3 localPosition = localSlingshot.GetTrueLaunchPosition();
            Vector3 localVelocity = localSlingshot.GetLaunchVelocity();

            DrawTrajectory(localPosition, localVelocity, localTrajectoryLine, NoInvisLayerMask(), Vector3.down * 10.79f);
        }

        public static void DisablePaintbrawlTrajectories()
        {
            foreach (KeyValuePair<SlingshotProjectile, LineRenderer> pred in trajectoryPool)
                Object.Destroy(pred.Value.gameObject);

            trajectoryPool.Clear();

            if (localTrajectoryLine != null)
            {
                Object.Destroy(localTrajectoryLine.gameObject);
                localTrajectoryLine = null;
            }
        }

        public static void DrawTrajectory(Vector3 position, Vector3 velocity, LineRenderer lineRenderer, int? overrideLayerMask = null, Vector3? overrideGravity = null)
        {
            lineRenderer.enabled = true;

            int stepCount = 25;
            Vector3[] points = new Vector3[stepCount];

            VRRig hitPlayer = null;
            int i;
            for (i = 0; i < stepCount; i++)
            {
                points[i] = position;

                Vector3 nextVelocity = velocity + (overrideGravity ?? Physics.gravity) * 0.1f;
                Vector3 nextPosition = position + velocity * 0.1f;

                if (i >= 1 && Physics.Raycast(position, nextPosition - position, out RaycastHit hit, (nextPosition - position).magnitude, overrideLayerMask ?? GTPlayer.Instance.locomotionEnabledLayers))
                {
                    points[i] = hit.point;
                    i++;

                    VRRig raycastTarget = hit.collider.GetComponentInParent<VRRig>();
                    if (raycastTarget)
                        hitPlayer = raycastTarget;
                    
                    break;
                }

                position = nextPosition;
                velocity = nextVelocity;
            }

            Color lineColor = lineRenderer.startColor;

            if (hitPlayer != null)
            {
                lineColor = hitPlayer.IsLocal() ? Color.red : Color.green;
            }

            lineRenderer.startColor = lineColor;
            lineRenderer.endColor = lineColor;

            Vector3[] finalPoints = new Vector3[i];
            Array.Copy(points, finalPoints, i);

            lineRenderer.positionCount = finalPoints.Length;
            lineRenderer.SetPositions(finalPoints);
        }

        public static void VisualizeNetworkTriggers()
        {
            GameObject triggers = GetObject("Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab");
            for (int i = 0; i < triggers.transform.childCount; i++)
            {
                try
                {
                    Transform child = triggers.transform.GetChild(i);
                    if (child.gameObject.activeSelf)
                        VisualizeCube(child.position, child.rotation, child.lossyScale, Color.red);
                } catch { }
            }
        }

        public static void VisualizeWindBarriers()
        {
            foreach (ForceVolume wind in GetAllType<ForceVolume>())
            {
                try
                {
                    VisualizeCube(wind.transform.position, wind.transform.rotation, wind.transform.lossyScale, Color.blue);
                }
                catch { }
            }
        }

        public static void VisualizeMapTriggers()
        {
            GameObject triggers = GetObject("Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab");
            for (int i = 0; i < triggers.transform.childCount; i++)
            {
                try
                {
                    Transform child = triggers.transform.GetChild(i);
                    if (child.gameObject.activeSelf)
                        VisualizeCube(child.position, child.rotation, child.lossyScale, backgroundColor.GetCurrentColor());
                } catch { }
            }
        }

        private static readonly Dictionary<VRRig, List<int>> ntDistanceList = new Dictionary<VRRig, List<int>>();
        public static float GetTagDistance(VRRig rig)
        {
            if (ntDistanceList.ContainsKey(rig))
            {
                if (ntDistanceList[rig][0] == Time.frameCount)
                {
                    ntDistanceList[rig].Add(Time.frameCount);
                    return (0.25f + ntDistanceList[rig].Count * 0.15f) * rig.scaleFactor;
                }

                ntDistanceList[rig].Clear();
                ntDistanceList[rig].Add(Time.frameCount);
                return (0.25f + ntDistanceList[rig].Count * 0.15f) * rig.scaleFactor;
            }

            ntDistanceList.Add(rig, new List<int> { Time.frameCount });
            return 0.4f * rig.scaleFactor;
        }

        private static int optimizeChangeStep;
        private static float optimizeDelay;
        public static bool NameTagOptimize()
        {
            if (Time.time < optimizeDelay)
            {
                if (Time.frameCount != optimizeChangeStep)
                    return false;
            }
            else
            {
                optimizeDelay = Time.time + (PerformanceVisuals ? PerformanceVisualDelay : 0.1f);
                optimizeChangeStep = Time.frameCount;
            }

            return true;
        }

        private static readonly Dictionary<VRRig, GameObject> nametags = new Dictionary<VRRig, GameObject>();
        public static bool nameTagChams;
        public static bool anchorNameTag;
        public static bool selfNameTag;
        public static Vector3 GetNameTagPosition(VRRig rig)
        {
            Transform anchor = anchorNameTag ? rig.transform : rig.headMesh.transform;
            return anchor.position + anchor.up * GetTagDistance(rig);
        }

        public static void NameTags()
        {
            List<KeyValuePair<VRRig, GameObject>> nametagsCopy = nametags.ToList();
            foreach (var nametag in nametagsCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                nametags.Remove(nametag.Key);
            }

            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal || selfNameTag))
            {
                if (!nametags.ContainsKey(vrrig))
                {
                    GameObject go = new GameObject("iiMenu_Nametag");
                    go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                    TextMeshPro TextMeshPro = go.AddComponent<TextMeshPro>();
                    TextMeshPro.fontSize = 4.8f;
                    TextMeshPro.alignment = TextAlignmentOptions.Center;

                    nametags.Add(vrrig, go);
                }

                GameObject nameTag = nametags[vrrig];
                TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                if (NameTagOptimize())
                {
                    NetPlayer player = GetPlayerFromVRRig(vrrig);
                    if (player == null)
                        continue;

                    tmp.SafeSetText(CleanPlayerName(player.NickName));
                    tmp.color = vrrig.GetColor();
                    tmp.SafeSetFontStyle(activeFontStyle);
                    tmp.SafeSetFont(activeFont);
                }

                if (nameTagChams)
                    tmp.Chams();
                nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

                nameTag.transform.position = GetNameTagPosition(vrrig);
                nameTag.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                nameTag.transform.Rotate(0f, 180f, 0f);
            }
        }

        public static void DisableNameTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in nametags)
                Object.Destroy(nametag.Value);
            
            nametags.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> velnametags = new Dictionary<VRRig, GameObject>();
        public static void VelocityTags()
        {
            List<KeyValuePair<VRRig, GameObject>> nametagsCopy = velnametags.ToList();
            foreach (var nametag in nametagsCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                velnametags.Remove(nametag.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!velnametags.ContainsKey(vrrig))
                        {
                            GameObject go = new GameObject("iiMenu_Veltag");
                            go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                            TextMeshPro TextMeshPro = go.AddComponent<TextMeshPro>();
                            TextMeshPro.fontSize = 4.8f;
                            TextMeshPro.alignment = TextAlignmentOptions.Center;

                            velnametags.Add(vrrig, go);
                        }

                        GameObject nameTag = velnametags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText($"{vrrig.LatestVelocity().magnitude:F1}m/s");
                            tmp.color = vrrig.GetColor();
                            tmp.SafeSetFontStyle(activeFontStyle);
                            tmp.SafeSetFont(activeFont);
                        }
                        if (nameTagChams)
                            tmp.Chams();
                        nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

                        nameTag.transform.position = GetNameTagPosition(vrrig);
                        nameTag.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                        nameTag.transform.Rotate(0f, 180f, 0f);
                    }
                } catch { }
            }
        }

        public static void DisableVelocityTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in velnametags)
                Object.Destroy(nametag.Value);
            
            velnametags.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> fpsNametags = new Dictionary<VRRig, GameObject>();
        public static void FPSTags()
        {
            List<KeyValuePair<VRRig, GameObject>> nametagsCopy = fpsNametags.ToList();
            foreach (var nametag in nametagsCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                fpsNametags.Remove(nametag.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!fpsNametags.ContainsKey(vrrig))
                        {
                            GameObject go = new GameObject("iiMenu_FPStag");
                            go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                            TextMeshPro TextMeshPro = go.AddComponent<TextMeshPro>();
                            TextMeshPro.fontSize = 4.8f;
                            TextMeshPro.alignment = TextAlignmentOptions.Center;

                            fpsNametags.Add(vrrig, go);
                        }

                        GameObject nameTag = fpsNametags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText($"{vrrig.fps} FPS");
                            tmp.color = vrrig.GetColor();
                            tmp.SafeSetFontStyle(activeFontStyle);
                            tmp.SafeSetFont(activeFont);
                        }
                        if (nameTagChams)
                            tmp.Chams();
                        nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

                        nameTag.transform.position = GetNameTagPosition(vrrig);
                        nameTag.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                        nameTag.transform.Rotate(0f, 180f, 0f);
                    }
                } catch { }
            }
        }

        public static void DisableFPSTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in fpsNametags)
                Object.Destroy(nametag.Value);

            fpsNametags.Clear();
        }
        
        private static readonly Dictionary<VRRig, GameObject> idNameTags = new Dictionary<VRRig, GameObject>();
        public static void IDTags()
        {
            List<KeyValuePair<VRRig, GameObject>> nametagsCopy = idNameTags.ToList();
            foreach (var nametag in nametagsCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                idNameTags.Remove(nametag.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!idNameTags.ContainsKey(vrrig))
                        {
                            GameObject go = new GameObject("iiMenu_IDtag");
                            go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                            TextMeshPro TextMeshPro = go.AddComponent<TextMeshPro>();
                            TextMeshPro.fontSize = 4.8f;
                            TextMeshPro.alignment = TextAlignmentOptions.Center;

                            idNameTags.Add(vrrig, go);
                        }

                        GameObject nameTag = idNameTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText(GetPlayerFromVRRig(vrrig).UserId);
                            tmp.color = vrrig.GetColor();
                            tmp.SafeSetFontStyle(activeFontStyle);
                            tmp.SafeSetFont(activeFont);
                        }
                        if (nameTagChams)
                            tmp.Chams();
                        nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

                        nameTag.transform.position = GetNameTagPosition(vrrig);
                        nameTag.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                        nameTag.transform.Rotate(0f, 180f, 0f);
                    }
                } catch { }
            }
        }

        public static void DisableIDTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in idNameTags)
                Object.Destroy(nametag.Value);

            idNameTags.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> platformTags = new Dictionary<VRRig, GameObject>();
        public static void PlatformTags()
        {
            List<KeyValuePair<VRRig, GameObject>> nametagsCopy = platformTags.ToList();
            foreach (var nametag in nametagsCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                platformTags.Remove(nametag.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!platformTags.ContainsKey(vrrig))
                        {
                            GameObject go = new GameObject("iiMenu_PlatformTag");
                            go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                            TextMeshPro TextMeshPro = go.AddComponent<TextMeshPro>();
                            TextMeshPro.fontSize = 4.8f;
                            TextMeshPro.alignment = TextAlignmentOptions.Center;

                            platformTags.Add(vrrig, go);
                        }

                        GameObject nameTag = platformTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText($"{vrrig.GetPlatform()}");
                            tmp.color = vrrig.GetColor();
                            tmp.SafeSetFontStyle(activeFontStyle);
                            tmp.SafeSetFont(activeFont);
                        }
                        if (nameTagChams)
                            tmp.Chams();
                        nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

                        nameTag.transform.position = GetNameTagPosition(vrrig);
                        nameTag.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                        nameTag.transform.Rotate(0f, 180f, 0f);
                    }
                }
                catch { }
            }
        }

        public static void DisablePlatformTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in platformTags)
                Object.Destroy(nametag.Value);

            platformTags.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> kidNameTags = new Dictionary<VRRig, GameObject>();
        public static void KIDNameTags()
        {
            List<KeyValuePair<VRRig, GameObject>> kidNameTagsCopy = kidNameTags.ToList();
            foreach (KeyValuePair<VRRig, GameObject> nametag in kidNameTagsCopy)
            {
                if (!VRRigCache.ActiveRigs.Contains(nametag.Key))
                {
                    Object.Destroy(nametag.Value);
                    kidNameTags.Remove(nametag.Key);
                }
                else
                {
                    if (!nametag.Key.IsKIDRestricted())
                    {
                        Object.Destroy(nametag.Value);
                        kidNameTags.Remove(nametag.Key);
                    }
                }
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!kidNameTags.ContainsKey(vrrig))
                        {
                            if (vrrig.IsKIDRestricted())
                            {
                                GameObject go = new GameObject("iiMenu_Kidtag");
                                go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                                TextMeshPro TextMeshPro = go.GetOrAddComponent<TextMeshPro>();
                                TextMeshPro.fontSize = 4.8f;
                                TextMeshPro.alignment = TextAlignmentOptions.Center;
                                TextMeshPro.color = new Color32(56, 126, 138, 255);
                                TextMeshPro.SafeSetText("k-ID Restricted");

                                TextMeshPro.SafeSetFontStyle(activeFontStyle);
                                TextMeshPro.SafeSetFont(activeFont);

                                kidNameTags.Add(vrrig, go);
                            }
                        }

                        if (kidNameTags.TryGetValue(vrrig, out GameObject nameTag))
                        {
                            TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();
                            if (nameTagChams)
                                tmp.Chams();
                            nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

                            nameTag.transform.position = GetNameTagPosition(vrrig);
                            nameTag.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                            nameTag.transform.Rotate(0f, 180f, 0f);
                        }
                    }
                }
                catch { }
            }
        }

        public static void DisableKIDNameTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in kidNameTags)
                Object.Destroy(nametag.Value);

            kidNameTags.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> subNameTags = new Dictionary<VRRig, GameObject>();
        public static void SubscriberNameTags()
        {
            List<KeyValuePair<VRRig, GameObject>> subNameTagsCopy = subNameTags.ToList();
            foreach (KeyValuePair<VRRig, GameObject> nametag in subNameTagsCopy)
            {
                if (!VRRigCache.ActiveRigs.Contains(nametag.Key))
                {
                    Object.Destroy(nametag.Value);
                    subNameTags.Remove(nametag.Key);
                }
                else
                {
                    if (SubscriptionManager.GetSubscriptionDetails(nametag.Key).tier <= 0)
                    {
                        Object.Destroy(nametag.Value);
                        subNameTags.Remove(nametag.Key);
                    }
                }
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!subNameTags.ContainsKey(vrrig))
                        {
                            var subDetails = SubscriptionManager.GetSubscriptionDetails(vrrig);
                            if (subDetails.tier > 0)
                            {
                                GameObject go = new GameObject("iiMenu_Kidtag");
                                go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                                TextMeshPro TextMeshPro = go.GetOrAddComponent<TextMeshPro>();
                                TextMeshPro.fontSize = 4.8f;
                                TextMeshPro.alignment = TextAlignmentOptions.Center;
                                TextMeshPro.color = SubscriptionManager.SUBSCRIBER_NAME_COLOR;
                                TextMeshPro.SafeSetText($"Subscriber {subDetails.daysAccrued}d");

                                TextMeshPro.SafeSetFontStyle(activeFontStyle);
                                TextMeshPro.SafeSetFont(activeFont);

                                subNameTags.Add(vrrig, go);
                            }
                        }

                        if (subNameTags.TryGetValue(vrrig, out GameObject nameTag))
                        {
                            TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();
                            if (nameTagChams)
                                tmp.Chams();
                            nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

                            nameTag.transform.position = GetNameTagPosition(vrrig);
                            nameTag.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                            nameTag.transform.Rotate(0f, 180f, 0f);
                        }
                    }
                }
                catch { }
            }
        }

        public static void DisableSubscriberNameTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in subNameTags)
                Object.Destroy(nametag.Value);

            subNameTags.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> creationDateTags = new Dictionary<VRRig, GameObject>();
        public static void CreationDateTags()
        {
            List<KeyValuePair<VRRig, GameObject>> nametagsCopy = creationDateTags.ToList();
            foreach (var nametag in nametagsCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                creationDateTags.Remove(nametag.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!creationDateTags.ContainsKey(vrrig))
                        {
                            GameObject go = new GameObject("iiMenu_CreationTag");
                            go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                            TextMeshPro TextMeshPro = go.AddComponent<TextMeshPro>();
                            TextMeshPro.fontSize = 4.8f;
                            TextMeshPro.alignment = TextAlignmentOptions.Center;

                            creationDateTags.Add(vrrig, go);
                        }

                        GameObject nameTag = creationDateTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText(GetCreationDate(GetPlayerFromVRRig(vrrig).UserId));
                            tmp.color = vrrig.GetColor();
                            tmp.SafeSetFontStyle(activeFontStyle);
                            tmp.SafeSetFont(activeFont);
                        }
                        if (nameTagChams)
                            tmp.Chams();
                        nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

                        nameTag.transform.position = GetNameTagPosition(vrrig);
                        nameTag.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                        nameTag.transform.Rotate(0f, 180f, 0f);
                    }
                }
                catch { }
            }
        }

        public static void DisableCreationDateTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in creationDateTags)
                Object.Destroy(nametag.Value);

            creationDateTags.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> pingNameTags = new Dictionary<VRRig, GameObject>();
        public static void PingTags()
        {
            List<KeyValuePair<VRRig, GameObject>> nametagsCopy = pingNameTags.ToList();
            foreach (var nametag in nametagsCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                pingNameTags.Remove(nametag.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!pingNameTags.ContainsKey(vrrig))
                        {
                            GameObject go = new GameObject("iiMenu_Pingtag");
                            go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                            TextMeshPro TextMeshPro = go.AddComponent<TextMeshPro>();
                            TextMeshPro.fontSize = 4.8f;
                            TextMeshPro.alignment = TextAlignmentOptions.Center;

                            pingNameTags.Add(vrrig, go);
                        }

                        GameObject nameTag = pingNameTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText($"{vrrig.GetPing()}ms");
                            tmp.color = vrrig.GetColor();
                            tmp.SafeSetFontStyle(activeFontStyle);
                            tmp.SafeSetFont(activeFont);
                        }
                        if (nameTagChams)
                            tmp.Chams();
                        nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

                        nameTag.transform.position = GetNameTagPosition(vrrig);
                        nameTag.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                        nameTag.transform.Rotate(0f, 180f, 0f);
                    }
                }
                catch { }
            }
        }

        public static void DisablePingTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in pingNameTags)
                Object.Destroy(nametag.Value);

            pingNameTags.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> turnNameTags = new Dictionary<VRRig, GameObject>();
        public static void TurnTags()
        {
            List<KeyValuePair<VRRig, GameObject>> nametagsCopy = turnNameTags.ToList();
            foreach (var nametag in nametagsCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                turnNameTags.Remove(nametag.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!turnNameTags.ContainsKey(vrrig))
                        {
                            GameObject go = new GameObject("iiMenu_Turntag");
                            go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                            TextMeshPro TextMeshPro = go.AddComponent<TextMeshPro>();
                            TextMeshPro.fontSize = 4.8f;
                            TextMeshPro.alignment = TextAlignmentOptions.Center;

                            turnNameTags.Add(vrrig, go);
                        }

                        string turnType = vrrig.turnType;
                        int turnFactor = vrrig.turnFactor;

                        GameObject nameTag = turnNameTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText(turnType == "NONE" ? "None" : ToTitleCase(turnType) + " " + turnFactor);
                            tmp.color = vrrig.GetColor();
                            tmp.SafeSetFontStyle(activeFontStyle);
                            tmp.SafeSetFont(activeFont);
                        }
                        if (nameTagChams)
                            tmp.Chams();
                        nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

                        nameTag.transform.position = GetNameTagPosition(vrrig);
                        nameTag.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                        nameTag.transform.Rotate(0f, 180f, 0f);
                    }
                } catch { }
            }
        }

        public static void DisableTurnTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in turnNameTags)
                Object.Destroy(nametag.Value);

            turnNameTags.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> taggedNameTags = new Dictionary<VRRig, GameObject>();
        public static void TaggedTags()
        {
            List<KeyValuePair<VRRig, GameObject>> nametagsCopy = taggedNameTags.ToList();
            foreach (var nametag in nametagsCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                taggedNameTags.Remove(nametag.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!taggedNameTags.ContainsKey(vrrig))
                        {
                            GameObject go = new GameObject("iiMenu_Taggedtag");
                            go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                            TextMeshPro TextMeshPro = go.AddComponent<TextMeshPro>();
                            TextMeshPro.fontSize = 4.8f;
                            TextMeshPro.alignment = TextAlignmentOptions.Center;

                            taggedNameTags.Add(vrrig, go);
                        }

                        
                        GameObject nameTag = taggedNameTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            if (vrrig.IsTagged())
                            {
                                int taggedById = vrrig.taggedById;
                                NetPlayer tagger = PhotonNetwork.NetworkingClient.CurrentRoom.GetPlayer(taggedById);

                                if (tagger != null)
                                    tmp.SafeSetText("Tagged by " + tagger?.NickName);
                            }
                            else
                                tmp.SafeSetText("");

                            tmp.color = vrrig.GetColor();
                            tmp.SafeSetFontStyle(activeFontStyle);
                            tmp.SafeSetFont(activeFont);
                        }
                        if (nameTagChams)
                            tmp.Chams();
                        nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

                        nameTag.transform.position = GetNameTagPosition(vrrig);
                        nameTag.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                        nameTag.transform.Rotate(0f, 180f, 0f);
                    }
                } catch { }
            }
        }

        public static void DisableTaggedTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in taggedNameTags)
                Object.Destroy(nametag.Value);

            taggedNameTags.Clear();
        }



        public static readonly Dictionary<string, string> specialCosmetics = new Dictionary<string, string>
        {
            { "LBAAD.", "Administrator" },
            { "LBAAK.", "Forest Guide" },
            { "LBADE.", "Finger Painter" },
            { "LBAGS.", "Illustrator" },
            { "LMAPY.", "Forest Guide" },
            { "LBANI.", "AA Creator" }
        };

        private static readonly Dictionary<VRRig, GameObject> cosmeticNameTags = new Dictionary<VRRig, GameObject>();
        public static void CosmeticTags()
        {
            List<KeyValuePair<VRRig, GameObject>> nameTagsCopy = cosmeticNameTags.ToList();
            foreach (KeyValuePair<VRRig, GameObject> nameTag in nameTagsCopy.Where(nameTag => !VRRigCache.ActiveRigs.Contains(nameTag.Key)))
            {
                Object.Destroy(nameTag.Value);
                cosmeticNameTags.Remove(nameTag.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!cosmeticNameTags.ContainsKey(vrrig))
                        {
                            GameObject nameTagObject = new GameObject("iiMenu_Modtag");
                            nameTagObject.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                            TextMeshPro textMesh = nameTagObject.AddComponent<TextMeshPro>();
                            textMesh.fontSize = 4.8f;
                            textMesh.alignment = TextAlignmentOptions.Center;

                            cosmeticNameTags.Add(vrrig, nameTagObject);
                        }

                        GameObject nameTag = cosmeticNameTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();
                        if (NameTagOptimize())
                        {
                            string cosmeticString = vrrig.OwnedCosmeticsString();
                            string cosmetics = null;
                            foreach (KeyValuePair<string, string> cosmetic in specialCosmetics.Where(cosmetic => cosmeticString.Contains(cosmetic.Key)))
                            {
                                if (cosmetics == null)
                                    cosmetics = cosmetic.Value;
                                else
                                {
                                    if (cosmetics.Contains("&"))
                                        cosmetics = cosmetic.Value + ", " + cosmetics;
                                    else
                                        cosmetics += " & " + cosmetic.Value;
                                }
                            }

                            tmp.SafeSetText(cosmetics);

                            tmp.color = vrrig.GetColor();
                            tmp.SafeSetFontStyle(activeFontStyle);
                            tmp.SafeSetFont(activeFont);
                        }
                        if (nameTagChams)
                            tmp.Chams();
                        nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

                        nameTag.transform.position = GetNameTagPosition(vrrig);
                        nameTag.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                        nameTag.transform.Rotate(0f, 180f, 0f);
                    }
                }
                catch { }
            }
        }

        public static void DisableCosmeticTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in cosmeticNameTags)
                Object.Destroy(nametag.Value);

            cosmeticNameTags.Clear();
        }

        public static readonly Dictionary<string, string> verifiedDictionary = new Dictionary<string, string>
        {
            { "9DBC90CF7449EF64", "StyledSnail" },
            { "33FFCE29A8DB5BB", "Jmancurly?" },
            { "6FE5FF4D5DF68843", "Pine" },
            { "52529F0635BE0CDF", "PapaSmurf" },
            { "BAC5807405123060", "britishmonke" },
            { "A6FFC7318E1301AF", "jmancurly" },
            { "3B9FD2EEF24ACB3", "VMT" },
            { "33FFA45DBFD33B01", "will" },
            { "D6971CA01F82A975", "Elliot" },
            { "7FB16B1EDEB71A4C", "Elliot" },
            { "636D8846E76C9B5A", "Clown" },
            { "65CB0CCF1AED2BF", "Ethyb" },
            { "48437FE432DE48BE", "Rose" },
            { "61AD990FF3A423B7", "Boda 1" },
            { "AAB44BFD0BA34829", "Boda 2" },
            { "6713DA80D2E9BFB5", "AHauntedArmy" },
            { "B4A3FF01312B55B1", "Pluto" },
            { "339E0D392565DC39", "kishark" },
            { "F08CE3118F9E793E", "TurboAlligator" },
            { "5380BEF3DA4A857D", "Tuxedo" },
            { "D6E20BE9655C798", "TTTPIG 1" },
            { "71AA09D13C0F408D", "TTTPIG 2" },
            { "1D6E20BE9655C798", "TTTPIG 3" },
            { "22A7BCEFFD7A0BBA", "TTTPIG 4" },
            { "C3878B068886F6C3", "ZZEN" },
            { "6F79BE7CB34642AC", "CodyO'Quinn" },
            { "5AA1231973BE8A62", "Apollo" },
            { "7F31BEEC604AE189", "ElectronicWall 1" },
            { "42C809327652ECDD", "ElectronicWall 2" },
            { "ECDE8A2FF8510934", "Antoca" },
            { "80279945E7D3B57D", "Jolyne" },
            { "7E44E8337DF02CC1", "Nunya" },
            { "DE601BC40DB68CE0", "Graic" },
            { "F5B5C64914C13B83", "HatGirl" },
            { "660814E013F31EFA", "HOLLOWZZGT" },
            { "2E408ED946D55D51", "Haunted" },
            { "D345FE394607F946", "Bzzz the 18th" },
            { "498D4C2F23853B37", "POGTROLL" },
            { "BC9764E1EADF8BE0", "Circuit" },
            { "D0CB396539676DD8", "FrogIlla" },
            { "A1A99D33645E4A94", "STEAMVRAVTS / YEAT" },
            { "CBCCBBB6C28A94CF", "PTMstar" },
            { "6DC06EEFFE9DBD39", "Lucio" },
            { "4ACA3C76B334B17F", "Wihz" },
            { "571776944B6162F1", "CubCub" },
            { "FB5FCEBC4A0E0387", "PepsiDee" },
            { "8ED59EACCDC6BA86", "PepsiDee?" },
            { "645222265FB972B", "Chaotic Asriel" },
            { "BC99FA914F506AB8", "Lemming 1" },
            { "3A16560CA65A51DE", "Lemming 2" },
            { "59F3FE769DE93AB9", "Lemming 3" },
            { "EE9FB127CF7DBBD5", "NOTMARK" },
            { "54DCB69545BE0800", "Biffbish" },
            { "A04005517920EB0", "K9" },
            { "ABD60175B46E45C5", "Saltwater" },
            { "964C4A68F65A804C", "YottaBite" },
            { "8FECBBC89D69575E", "KyleTheScientist" },
            { "4D5EB238C8253D04", "Person" },
            { "8B047CEF4F695F3A", "AlecVR" },
            { "E5883BD27F60F99A", "AlecVR?" },
            { "70EEBA9507E8381E", "H4KPY?" },
            { "911691C9FEB63D9F", "H4KPY?" },
            { "D322FC7F6A9875DB", "DecalFree" },
            { "FBE1690495D63A05", "Azora" },
            { "3509A9A428FCD55C", "Polar" },
            { "3F179DCC75FECA1", "Polar" },
            { "450EE31CA7FBDE4C", "ProximusVR" },
            { "180E486699D14963", "Legion" },
            { "AC67B4E838EFB5D3", "PartyMonkeyGT" },
            { "4BB02313F55AA741", "Mosa?" },
            { "E61FD8B23F3264C0", "Authority" },
            { "36B456067A5E1453", "Lofiat" },
            { "FC8CB7FED6EFDC81", "CJVR" },
            { "6C85D07DC2586DC9", "Arctrie" },
            { "22CDF30B107A9BDB", "Durag" },
            { "1940CCB76316556F", "Genet1c" },
            { "6B4FB3EF97A8BB71", "Crisp" },
            { "17BCC7B56F88287A", "Vortex" },
            { "2D35DBED9A3BE6A0", "Tortise" },
            { "2D7D32651E93866", "Graze" },
            { "B4E45E48C5CE0656", "ZBR" },
            { "F7EE771EB6794ABE", "OfficialLemon" },
            { "36FD11C9FB61E50B", "Cryptik" },
            { "28579AFACDE1FB19", "Pepsi Dee" },
            { "8A062E735BBC89ED", "GLTCH" },
            { "A100E9E6C4D91E75", "Mycrafts 1" },
            { "7952F9E08FEF8E83", "Mycrafts 2" },
            { "10E12F25533C13F2", "Kirpi4" },
            { "10621E029A675705", "AA_Mike" },
            { "F8FF7B812B0B2F72", "Foggy" },
            { "1E8298E1E1F40CB2", "Faaduu" },
            { "289C8FAD58A09D6D", "Pixel" },
            { "172E4982BEE4A8AD", "H4KPY" },
            { "A339740A8ED97FC2", "Coffeeperson" },
            { "502575B001FE6FCD", "Mikeyourman" },
            { "7DC729B66A15F9DE", "TrumpGT" }
        };

        private static readonly Dictionary<VRRig, GameObject> verifiedNameTags = new Dictionary<VRRig, GameObject>();
        public static void VerifiedTags()
        {
            List<KeyValuePair<VRRig, GameObject>> nametagsCopy = verifiedNameTags.ToList();
            foreach (var nametag in nametagsCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                verifiedNameTags.Remove(nametag.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag) 
                    {
                        if (!verifiedNameTags.ContainsKey(vrrig))
                        {
                            string userId = GetPlayerFromVRRig(vrrig).UserId;
                            if (verifiedDictionary.TryGetValue(userId, out string name))
                            {
                                GameObject go = new GameObject("iiMenu_Verifiedtag");
                                go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                                TextMeshPro TextMeshPro = go.GetOrAddComponent<TextMeshPro>();
                                TextMeshPro.fontSize = 4.8f;
                                TextMeshPro.alignment = TextAlignmentOptions.Center;
                                TextMeshPro.SafeSetText(name);

                                verifiedNameTags.Add(vrrig, go);
                            }
                        }

                        if (verifiedNameTags.TryGetValue(vrrig, out GameObject nameTag))
                        {
                            TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();
                            tmp.color = vrrig.GetColor();
                            if (NameTagOptimize()) 
                            {
                                tmp.SafeSetFontStyle(activeFontStyle);
                                tmp.SafeSetFont(activeFont);
                            }
                            if (nameTagChams)
                                tmp.Chams();
                            nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

                            nameTag.transform.position = GetNameTagPosition(vrrig);
                            nameTag.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                            nameTag.transform.Rotate(0f, 180f, 0f);
                        }
                    }
                }
                catch { }
            }
        }

        public static void DisableVerifiedTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in verifiedNameTags)
                Object.Destroy(nametag.Value);

            verifiedNameTags.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> crashedNameTags = new Dictionary<VRRig, GameObject>();
        public static void CrashedTags()
        {
            List<KeyValuePair<VRRig, GameObject>> crashedNameTagsCopy = crashedNameTags.ToList();
            foreach (KeyValuePair<VRRig, GameObject> nametag in crashedNameTagsCopy)
            {
                if (!VRRigCache.ActiveRigs.Contains(nametag.Key))
                {
                    Object.Destroy(nametag.Value);
                    crashedNameTags.Remove(nametag.Key);
                }
                else
                {
                    bool crashed = nametag.Key.GetTruePing() > 500;
                    if (!crashed)
                    {
                        Object.Destroy(nametag.Value);
                        crashedNameTags.Remove(nametag.Key);
                    }
                }
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!crashedNameTags.ContainsKey(vrrig))
                        {
                            int crashPower = vrrig.GetTruePing();
                            bool crashed = crashPower > 500;

                            if (crashed)
                            {
                                Color crashedColor = Color.yellow;
                                if (crashPower > 5000)
                                    crashedColor = Color.black;
                                else if(crashPower > 2500)
                                    crashedColor = Color.red;
                                else if (crashPower > 1500)
                                    crashedColor = new Color32(255, 128, 0, 255);

                                GameObject go = new GameObject("iiMenu_Crashedtag");
                                go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                                TextMeshPro TextMeshPro = go.GetOrAddComponent<TextMeshPro>();
                                TextMeshPro.fontSize = 4.8f;
                                TextMeshPro.alignment = TextAlignmentOptions.Center;
                                TextMeshPro.color = crashedColor;
                                TextMeshPro.SafeSetText("Lagging");

                                TextMeshPro.SafeSetFontStyle(activeFontStyle);
                                TextMeshPro.SafeSetFont(activeFont);

                                crashedNameTags.Add(vrrig, go);
                            }
                        }

                        if (crashedNameTags.TryGetValue(vrrig, out GameObject nameTag))
                        {
                            double crashPower = Math.Abs(vrrig.velocityHistoryList[0].time * 1000 - PhotonNetwork.ServerTimestamp);

                            Color crashedColor = Color.yellow;
                            if (crashPower > 2500)
                                crashedColor = Color.red;
                            else if (crashPower > 1500)
                                crashedColor = new Color32(255, 128, 0, 255);

                            TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();
                            tmp.color = crashedColor;
                            if (nameTagChams)
                                tmp.Chams();
                            nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

                            nameTag.transform.position = GetNameTagPosition(vrrig);
                            nameTag.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                            nameTag.transform.Rotate(0f, 180f, 0f);
                        }
                    }
                }
                catch { }
            }
        }

        public static void DisableCrashedTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in crashedNameTags)
                Object.Destroy(nametag.Value);

            crashedNameTags.Clear();
        }


        private class CompactTagRefs
        {
            public TextMeshPro infoTm;
            public TextMeshPro nameTm;
            public LineRenderer infoBg;
            public LineRenderer nameBg;
            public string lastTagText;
            public string lastPlayerName;
            public float cachedBgHeight;
            public float cachedNameBgHeight;
        }

        private static readonly Dictionary<VRRig, GameObject> compactNameTags = new Dictionary<VRRig, GameObject>();
        private static readonly Dictionary<VRRig, GameObject> compactTagBackgrounds = new Dictionary<VRRig, GameObject>();
        private static readonly Dictionary<VRRig, CompactTagRefs> compactTagCache = new Dictionary<VRRig, CompactTagRefs>();

        public static string GetPrettyPlatform(VRRig vrrig)
        {
            string platform = vrrig.GetPlatform();

            return platform switch
            {
                "PC" => "<color=#00FFFF>PC</color>",
                "Steam" => "<color=blue>Steam</color>",
                "Standalone" => "<color=green>Standalone</color>",
                _ => platform,
            };
        }

        public static string GetPrettyPing(VRRig vrrig)
        {
            int ping = vrrig.GetPing();

            return ping < 300 ? $"<color=green>{ping}</color>" : ping < 1000 ? $"<color=yellow>{ping}</color>" : $"<color=red>{ping}</color>";
        }

        public static string GetPrettyFPS(VRRig vrrig)
        {
            int fps = vrrig.fps;

            return fps < 30 ? $"<color=red>{fps}</color>" : fps < 60 ? $"<color=yellow>{fps}</color>" : $"<color=green>{fps}</color>";
        }

        public static void CompactTags()
        {
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            List<KeyValuePair<VRRig, GameObject>> nametagsCopy = compactNameTags.ToList();
            foreach (var nametag in nametagsCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                Object.Destroy(compactTagBackgrounds[nametag.Key]);
                compactNameTags.Remove(nametag.Key);
                compactTagBackgrounds.Remove(nametag.Key);
                compactTagCache.Remove(nametag.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!compactNameTags.ContainsKey(vrrig))
                        {
                            GameObject textContainer = new GameObject("iimenu_vrctag_text");
                            if (hoc)
                                textContainer.layer = 19;

                            GameObject infoTag = new GameObject("infotag");
                            infoTag.transform.parent = textContainer.transform;
                            infoTag.transform.localPosition = new Vector3(0f, 0.5f, 0f); // change the y to make the info tag farther or closer to the nametag 
                            infoTag.transform.localScale = Vector3.one;
                            TextMeshPro infoMesh = infoTag.AddComponent<TextMeshPro>();
                            infoMesh.fontSize = 2.4f;
                            infoMesh.alignment = TextAlignmentOptions.Center;
                            infoMesh.color = Color.white;
                            infoMesh.richText = true;

                            GameObject nameTag = new GameObject("nametag");
                            nameTag.transform.parent = textContainer.transform;
                            nameTag.transform.localPosition = Vector3.zero;
                            nameTag.transform.localScale = Vector3.one;
                            TextMeshPro nameMesh = nameTag.AddComponent<TextMeshPro>();
                            nameMesh.fontSize = 3.2f;
                            nameMesh.alignment = TextAlignmentOptions.Center;
                            nameMesh.richText = true;

                            GameObject bgContainer = new GameObject("iimenu_vrctag_background");
                            if (hoc)
                                bgContainer.layer = 19;

                            GameObject infoBg = new GameObject("infobg");
                            infoBg.transform.parent = bgContainer.transform;
                            infoBg.transform.localPosition = new Vector3(0f, 0.5f, 0f);  // change the y to make the info tag farther or closer to the nametag 
                            infoBg.transform.localScale = Vector3.one;
                            infoBg.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                            Object.Destroy(infoBg.GetComponent<Collider>());
                            LineRenderer rendererInfo = infoBg.AddComponent<LineRenderer>();
                            rendererInfo.material.shader = nameTagChams ? LoadAsset<Shader>("Chams") : SpritesDefaultShader;
                            rendererInfo.material.color = new Color(0.2f, 0.2f, 0.2f, 0.6f);
                            rendererInfo.numCapVertices = 10;
                            rendererInfo.numCornerVertices = 5;
                            rendererInfo.useWorldSpace = false;
                            rendererInfo.positionCount = 2;
                            rendererInfo.startWidth = 0.05f;
                            rendererInfo.endWidth = 0.05f;

                            GameObject nameBg = new GameObject("namebg");
                            nameBg.transform.parent = bgContainer.transform;
                            nameBg.transform.localPosition = Vector3.zero;
                            nameBg.transform.localScale = Vector3.one;
                            nameBg.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                            Object.Destroy(nameBg.GetComponent<Collider>());
                            LineRenderer rendererName = nameBg.AddComponent<LineRenderer>();
                            rendererName.material.shader = nameTagChams ? LoadAsset<Shader>("Chams") : SpritesDefaultShader;
                            rendererName.material.color = new Color(0.2f, 0.2f, 0.2f, 0.6f);
                            rendererName.numCapVertices = 10;
                            rendererName.numCornerVertices = 5;
                            rendererName.useWorldSpace = false;
                            rendererName.positionCount = 2;
                            rendererName.startWidth = 0.1f;
                            rendererName.endWidth = 0.1f;

                            compactNameTags.Add(vrrig, textContainer);
                            compactTagBackgrounds.Add(vrrig, bgContainer);
                            compactTagCache[vrrig] = new CompactTagRefs
                            {
                                infoTm = infoMesh,
                                nameTm = nameMesh,
                                infoBg = rendererInfo,
                                nameBg = rendererName
                            };
                        }

                        if (!compactTagCache.TryGetValue(vrrig, out CompactTagRefs refs))
                            continue;

                        NetPlayer compactPlayer = vrrig.GetPlayer();
                        if (compactPlayer == null)
                            continue;

                        GameObject textCont = compactNameTags[vrrig];
                        GameObject bgCont = compactTagBackgrounds[vrrig];

                        string tagText = $"{(vrrig.GetTruePing() > 2500 ? "[<color=red>Crashed</color>] | " : "")}[<color=#00FFFF>{GetCreationDate(compactPlayer.UserId, null, "MMM dd, yyyy")}</color>] | [{GetPrettyPlatform(vrrig)}] | [Ping: {GetPrettyPing(vrrig)}] | [FPS: {GetPrettyFPS(vrrig)}]{(compactPlayer.IsMasterClient ? " | [<color=#00FFFF>Master</color>]" : "")}";

                        TextMeshPro tm = refs.infoTm;
                        if (NameTagOptimize())
                        {
                            tm.SafeSetText(tagText);
                            tm.SafeSetFontStyle(activeFontStyle);
                            tm.SafeSetFont(activeFont);
                        }

                        if (nameTagChams)
                            tm.Chams();

                        if (tagText != refs.lastTagText)
                        {
                            refs.lastTagText = tagText;
                            string plainText = System.Text.RegularExpressions.Regex.Replace(tagText, "<.*?>", string.Empty);
                            refs.cachedBgHeight = tm.GetPreferredValues(plainText).x * 0.65f + 0.15f;
                        }
                        float bgHeight = refs.cachedBgHeight;

                        string playerName = CleanPlayerName(compactPlayer.NickName);
                        TextMeshPro nameTm = refs.nameTm;

                        if (NameTagOptimize())
                        {
                            nameTm.SafeSetText(playerName);
                            nameTm.SafeSetFontStyle(activeFontStyle);
                            nameTm.SafeSetFont(activeFont);
                        }
                        if (nameTagChams)
                            nameTm.Chams();
                        nameTm.color = vrrig.playerColor;

                        if (playerName != refs.lastPlayerName)
                        {
                            refs.lastPlayerName = playerName;
                            refs.cachedNameBgHeight = nameTm.GetPreferredValues(playerName).x * 0.5f + 0.2f;
                        }
                        float nameBgHeight = refs.cachedNameBgHeight;

                        Color nameBgColor = DarkenColor(vrrig.playerColor);
                        nameBgColor.a = 0.6f;
                        LineRenderer nameRenderer = refs.nameBg;
                        nameRenderer.material.color = nameBgColor;

                        float finalScale = 0.15f * vrrig.scaleFactor;
                        textCont.transform.localScale = new Vector3(finalScale, finalScale, finalScale);
                        bgCont.transform.localScale = new Vector3(finalScale, finalScale, finalScale);

                        LineRenderer infoRenderer = refs.infoBg;
                        infoRenderer.startWidth = 0.05f * vrrig.scaleFactor;
                        infoRenderer.endWidth = 0.05f * vrrig.scaleFactor;
                        infoRenderer.SetPosition(0, new Vector3(0f, -bgHeight, 0f));
                        infoRenderer.SetPosition(1, new Vector3(0f, bgHeight, 0f));

                        nameRenderer.startWidth = 0.1f * vrrig.scaleFactor;
                        nameRenderer.endWidth = 0.1f * vrrig.scaleFactor;
                        nameRenderer.SetPosition(0, new Vector3(0f, -nameBgHeight, 0f));
                        nameRenderer.SetPosition(1, new Vector3(0f, nameBgHeight, 0f));

                        Vector3 tagPosition = GetNameTagPosition(vrrig);

                        textCont.transform.position = tagPosition;
                        textCont.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                        textCont.transform.Rotate(0f, 180f, 0f);

                        bgCont.transform.position = tagPosition - textCont.transform.forward * 0.01f;
                        bgCont.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                        bgCont.transform.Rotate(0f, 180f, 0f);
                    }
                }
                catch { }
            }
        }

        public static void DisableCompactTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in compactNameTags)
                Object.Destroy(nametag.Value);

            foreach (KeyValuePair<VRRig, GameObject> background in compactTagBackgrounds)
                Object.Destroy(background.Value);

            compactNameTags.Clear();
            compactTagBackgrounds.Clear();
            compactTagCache.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> minecraftNameTags = new Dictionary<VRRig, GameObject>();
        private static readonly Dictionary<VRRig, GameObject> minecraftTagBackgrounds = new Dictionary<VRRig, GameObject>();

        public static void MinecraftTags()
        {
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;

            List<KeyValuePair<VRRig, GameObject>> tagCopy = minecraftNameTags.ToList();
            foreach (var tag in tagCopy.Where(tag => !VRRigCache.ActiveRigs.Contains(tag.Key)))
            {
                Object.Destroy(tag.Value);
                Object.Destroy(minecraftTagBackgrounds[tag.Key]);
                minecraftNameTags.Remove(tag.Key);
                minecraftTagBackgrounds.Remove(tag.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (vrrig.isLocal && !selfNameTag)
                    continue;

                if (!minecraftNameTags.ContainsKey(vrrig))
                {
                    GameObject tagContainer = new GameObject("iiMenu_MinecraftTag");
                    if (hoc)
                        tagContainer.layer = 19;

                    GameObject textobj = new GameObject("text");
                    textobj.transform.SetParent(tagContainer.transform, false);
                    TextMeshPro text = textobj.AddComponent<TextMeshPro>();
                    text.fontSize = 2.6f;
                    text.alignment = TextAlignmentOptions.Center;
                    text.color = Color.white;
                    text.richText = false;

                    GameObject background = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.Destroy(background.GetComponent<Collider>());
                    background.name = "bg";
                    background.transform.SetParent(tagContainer.transform, false);
                    background.transform.localPosition = new Vector3(0, 0, 0.01f);
                    background.GetComponent<Renderer>().material.shader = GuiTextShader;
                    background.GetComponent<Renderer>().material.color = new Color32(0, 0, 0, 128);

                    minecraftNameTags.Add(vrrig, tagContainer);
                    minecraftTagBackgrounds.Add(vrrig, background);
                }

                GameObject container = minecraftNameTags[vrrig];
                GameObject bg = minecraftTagBackgrounds[vrrig];

                TextMeshPro tmp = container.transform.Find("text").GetComponent<TextMeshPro>();

                if (NameTagOptimize())
                {
                    tmp.SafeSetText(CleanPlayerName(GetPlayerFromVRRig(vrrig).NickName));
                    tmp.SafeSetFontStyle(FontStyles.Normal);
                    tmp.SafeSetFont(Minecraft);
                    tmp.margin = Vector4.zero;
                }
                if (nameTagChams)
                    tmp.Chams();

                Vector2 size = tmp.textBounds.size;
                float paddingX = 0.1f;
                float paddingY = 0.03f;

                bg.transform.localScale = new Vector3(size.x + paddingX, size.y + paddingY, 1f);
                bg.transform.localPosition = new Vector3(tmp.textBounds.center.x, tmp.textBounds.center.y, 0.01f);

                container.transform.localScale = new Vector3(0.3f, 0.3f, 0.3f) * vrrig.scaleFactor;

                Vector3 tagPosition = GetNameTagPosition(vrrig);
                container.transform.position = tagPosition;
                container.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                container.transform.Rotate(0f, 180f, 0f);

                container.layer = hoc ? 19 : container.layer; 
                bg.layer = hoc ? 19 : bg.layer;
            }
        }

        public static void DisableMinecraftTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> tag in minecraftNameTags)
                Object.Destroy(tag.Value);

            foreach (KeyValuePair<VRRig, GameObject> bg in minecraftTagBackgrounds)
                Object.Destroy(bg.Value);

            minecraftNameTags.Clear();
            minecraftTagBackgrounds.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> castingNameTags = new Dictionary<VRRig, GameObject>();

        public static void CastingTags()
        {
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;

            List<KeyValuePair<VRRig, GameObject>> nametagsCopy = castingNameTags.ToList();
            foreach (var nametag in nametagsCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                castingNameTags.Remove(nametag.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!castingNameTags.ContainsKey(vrrig))
                        {
                            GameObject go = new GameObject("iiMenu_SimplisticTag");
                            go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);

                            TextMeshPro text = go.AddComponent<TextMeshPro>();
                            text.fontSize = 4.8f;
                            text.alignment = TextAlignmentOptions.Center;
                            text.richText = true;

                            text.spriteAsset = InfoSprites;

                            castingNameTags.Add(vrrig, go);
                        }

                        GameObject nameTag = castingNameTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (hoc)
                            nameTag.layer = 19;
                        else
                            nameTag.layer = 0;

                        if (NameTagOptimize())
                        {
                            string sprite = $"<size=120%><sprite name=\"{vrrig.GetPlatform()}\"></size>";
                            string playerName = CleanPlayerName(GetPlayerFromVRRig(vrrig).NickName);

                            tmp.SafeSetText($"{sprite}<space=-0.2em>{playerName}");

                            tmp.color = Color.white;

                            tmp.SafeSetFontStyle(activeFontStyle);
                            tmp.SafeSetFont(activeFont);
                        }

                        if (nameTagChams)
                            tmp.Chams();

                        nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;
                        nameTag.transform.position = GetNameTagPosition(vrrig);
                        nameTag.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                        nameTag.transform.Rotate(0f, 180f, 0f);
                    }
                }
                catch { }
            }
        }

        public static void DisableCastingTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in castingNameTags)
                Object.Destroy(nametag.Value);

            castingNameTags.Clear();
        }

        public static void FixRigColors()
        {
            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => vrrig.mainSkin.material.name.Contains("gorilla_body") && vrrig.mainSkin.material.shader == UberShader))
                vrrig.mainSkin.material.color = vrrig.playerColor;
        }
        // Credits to me (poopoovr) for the NoLeaves fix :O
        private static string FindLeavesName(GameObject parent)
        {
            if (parent == null) return "";
            int max = Math.Min(29, parent.transform.childCount), count = 1;
            string lastName = "";
            for (int i = 15; i < max; i++)
            {
                string n = parent.transform.GetChild(i).name;
                count = n == lastName ? count + 1 : 1;
                if (count >= 3) return n;
                lastName = n;
            }
            return "";
        }

        public static readonly List<GameObject> leaves = new List<GameObject>();
        public static string mainLeavesName = "";
        public static string rankedLeavesName = "";

        private static IEnumerable<GameObject> LeavesObjects()
        {
            GameObject forest = GetObject("Environment Objects/LocalObjects_Prefab/Forest");
            if (forest != null)
            {
                if (string.IsNullOrEmpty(mainLeavesName)) mainLeavesName = FindLeavesName(forest);
                if (!string.IsNullOrEmpty(mainLeavesName))
                {
                    for (int i = 0; i < forest.transform.childCount; i++)
                    {
                        GameObject v = forest.transform.GetChild(i).gameObject;
                        if (v.name == mainLeavesName) yield return v;
                    }
                }
            }

            GameObject rankedForest = GetObject("RankedMain/Ranked_Layout/Ranked_Forest_prefab");
            if (rankedForest != null)
            {
                if (string.IsNullOrEmpty(rankedLeavesName)) rankedLeavesName = FindLeavesName(rankedForest);
                if (!string.IsNullOrEmpty(rankedLeavesName))
                {
                    for (int i = 0; i < rankedForest.transform.childCount; i++)
                    {
                        GameObject v = rankedForest.transform.GetChild(i).gameObject;
                        if (v.name == rankedLeavesName) yield return v;
                    }
                }
            }
        }

        public static void EnableRemoveLeaves()
        {
            foreach (GameObject v in LeavesObjects())
            {
                v.SetActive(false);
                v.layer = 0;
                leaves.Add(v);
            }
        }

        public static void DisableRemoveLeaves()
        {
            foreach (GameObject l in leaves)
            {
                if (l == null)
                    continue;

                l.SetActive(true);
                l.layer = 0;
            }

            leaves.Clear();
        }

        public static void EnableStreamerRemoveLeaves()
        {
            foreach (GameObject v in LeavesObjects())
            {
                v.layer = 21;
                leaves.Add(v);
            }
        }

        public static void DisableStreamerRemoveLeaves()
        {
            foreach (GameObject l in leaves)
            {
                if (l == null)
                    continue;

                l.layer = 0;
            }

            leaves.Clear();
        }

        public static readonly List<GameObject> cosmetics = new List<GameObject>();
        public static void DisableCosmetics()
        {
            try
            {
                Transform HeadCosmetics = VRRig.LocalRig.mainCamera.transform.Find("HeadCosmetics");
                Transform Head = VRRig.LocalRig.transform.Find("rig/head");
                foreach (GameObject Cosmetic in VRRig.LocalRig.cosmetics)
                {
                    if (Cosmetic.activeSelf && (Cosmetic.transform.parent == HeadCosmetics || Cosmetic.transform.parent == Head))
                    {
                        cosmetics.Add(Cosmetic);
                        Cosmetic.SetActive(false);
                    }
                }
            }
            catch { }
        }

        public static void EnableCosmetics()
        {
            foreach (GameObject c in cosmetics)
                c.SetActive(true);
            
            cosmetics.Clear();
        }

        public static readonly List<Renderer> disabledRenderers = new List<Renderer>();
        public static void Xray()
        {
            if (rightTrigger > 0.5f)
            {
                if (disabledRenderers.Count <= 0)
                {
                    foreach (Renderer renderer in GetAllType<Renderer>().Where(rend => rend != null && rend.gameObject != null && !(rend is SkinnedMeshRenderer) && rend.enabled && rend.gameObject.activeSelf))
                    {
                        renderer.enabled = false;
                        disabledRenderers.Add(renderer);
                    }
                }
            } else
            {
                if (disabledRenderers.Count > 0)
                {
                    foreach (Renderer renderer in disabledRenderers.Where(rend => rend != null && rend.gameObject != null))
                        renderer.enabled = true;

                    disabledRenderers.Clear();
                }
            }
        }

        public static void NoSmoothRigs()
        {
            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                vrrig.lerpValueBody = 2f;
                vrrig.lerpValueFingers = 1f;
            }
        }

        public static void ReSmoothRigs()
        {
            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                vrrig.lerpValueBody = VRRig.LocalRig.lerpValueBody;
                vrrig.lerpValueFingers = VRRig.LocalRig.lerpValueFingers;
            }
        }

        public static readonly Dictionary<VRRig, Coroutine> rigLerpCoroutines = new Dictionary<VRRig, Coroutine>();
        public static IEnumerator LerpRig(VRRig rig)
        {
            Quaternion headStartRot = rig.head.rigTarget.localRotation;

            Vector3 syncStartPos = rig.transform.position;
            Quaternion syncStartRot = rig.transform.rotation;

            Vector3 leftHandStartPos = rig.leftHand.rigTarget.localPosition;
            Quaternion leftHandStartRot = rig.leftHand.rigTarget.localRotation;

            Vector3 rightHandStartPos = rig.rightHand.rigTarget.localPosition;
            Quaternion rightHandStartRot = rig.rightHand.rigTarget.localRotation;

            float startTime = Time.time;
            float length = 1f / PhotonNetwork.SerializationRate;

            while (Time.time < startTime + length)
            {
                float t = (Time.time - startTime) / length;

                rig.head.rigTarget.localRotation = Quaternion.Lerp(headStartRot, rig.head.syncRotation, t);

                rig.transform.position = Vector3.Lerp(syncStartPos, rig.syncPos, t);
                rig.transform.rotation = Quaternion.Lerp(syncStartRot, rig.syncRotation, t);

                rig.leftHand.rigTarget.localPosition = Vector3.Lerp(leftHandStartPos, rig.leftHand.syncPos, t);
                rig.leftHand.rigTarget.localRotation = Quaternion.Lerp(leftHandStartRot, rig.leftHand.syncRotation, t);

                rig.rightHand.rigTarget.localPosition = Vector3.Lerp(rightHandStartPos, rig.rightHand.syncPos, t);
                rig.rightHand.rigTarget.localRotation = Quaternion.Lerp(rightHandStartRot, rig.rightHand.syncRotation, t);

                yield return null;
            }

            rigLerpCoroutines.Remove(rig);
        }
        
        public static void BetterRigLerping(VRRig rig)
        {
            if (rigLerpCoroutines.TryGetValue(rig, out Coroutine coroutine))
                CoroutineManager.instance.StopCoroutine(coroutine);

            rigLerpCoroutines[rig] = CoroutineManager.instance.StartCoroutine(LerpRig(rig));
        }

        private static readonly Dictionary<VRRig, GameObject> cosmeticIndicators = new Dictionary<VRRig, GameObject>();
        private static readonly Dictionary<string, Texture2D> cosmeticTextures = new Dictionary<string, Texture2D>();
        private static Material cosmeticMat;
        private static readonly List<(string codename, string name)> trackedCosmetics = new List<(string codename, string name)>
        {
            ("LBANI.", "aa"),
            ("LBADE.", "fingerpainter"),
            ("LBAGS.", "illustrator"),
            ("LMAPY.", "forestguide"),
            ("LBAAK.", "stick"),
            ("LBAAD.", "admin")
        };

        public static void CosmeticESP()
        {
            List<KeyValuePair<VRRig, GameObject>> indicators = cosmeticIndicators.ToList();
            foreach (KeyValuePair<VRRig, GameObject> indicatorEntry in indicators.Where(indicatorEntry => !VRRigCache.ActiveRigs.Contains(indicatorEntry.Key)))
            {
                Object.Destroy(indicatorEntry.Value);
                cosmeticIndicators.Remove(indicatorEntry.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (vrrig == null || vrrig.isLocal)
                    continue;

                string currentCosmetic = null;
                string cosmeticString = vrrig.OwnedCosmeticsString();

                foreach (var (codename, name) in trackedCosmetics)
                {
                    if (cosmeticString.Contains(codename))
                    {
                        currentCosmetic = name;
                        break;
                    }
                }

                if (currentCosmetic != null)
                {
                    if (!cosmeticIndicators.TryGetValue(vrrig, out GameObject indicator))
                    {
                        indicator = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Object.Destroy(indicator.GetComponent<Collider>());

                        if (cosmeticMat == null)
                            cosmeticMat = new Material(LoadAsset<Shader>("Chams"));
                        indicator.GetComponent<Renderer>().material = cosmeticMat;
                        cosmeticIndicators.Add(vrrig, indicator);
                    }

                    if (!cosmeticTextures.TryGetValue(currentCosmetic, out Texture2D texture))
                    {
                        texture = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/{currentCosmetic}.png", $"Images/Mods/Visuals/{currentCosmetic}.png");
                        cosmeticTextures.Add(currentCosmetic, texture);
                    }

                    indicator.GetComponent<Renderer>().material.mainTexture = texture;

                    indicator.transform.localScale = new Vector3(0.5f, 0.5f, 0.01f) * vrrig.scaleFactor;
                    indicator.transform.position = vrrig.headMesh.transform.position + vrrig.headMesh.transform.up * (GetIndicatorDistance(vrrig) * vrrig.scaleFactor);
                    indicator.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
                }
            }
        }

        public static void DisableCosmeticESP()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in cosmeticIndicators)
                Object.Destroy(nametag.Value);

            cosmeticIndicators.Clear();
        }

        // Frame-keyed: each call in the same frame stacks +0.5; first call of a frame returns 0.8.
        private static readonly Dictionary<VRRig, List<int>> indicatorDistanceList = new Dictionary<VRRig, List<int>>();

        public static float GetIndicatorDistance(VRRig rig)
        {
            if (indicatorDistanceList.TryGetValue(rig, out List<int> frames))
            {
                if (frames[0] == Time.frameCount)
                {
                    frames.Add(Time.frameCount);
                    return 0.3f + frames.Count * 0.5f;
                }

                frames.Clear();
                frames.Add(Time.frameCount);
                return 0.3f + frames.Count * 0.5f;
            }

            indicatorDistanceList.Add(rig, new List<int> { Time.frameCount });
            return 0.8f;
        }

        private static Material platformMat;
        private static Material platformEspMat;

        private static Texture2D GetPlatformTexture(VRRig rig)
        {
            return rig.GetPlatform() switch
            {
                "Steam" => LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/steam.png", "Images/Mods/Visuals/steam.png"),
                "Standalone" => LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/oculus.png", "Images/Mods/Visuals/oculus.png"),
                "PC" => LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/pc.png", "Images/Mods/Visuals/pc.png"),
                _ => LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/unknown.png", "Images/Mods/Visuals/unknown.png"),
            };
        }

        private static readonly Dictionary<VRRig, GameObject> platformIndicators = new Dictionary<VRRig, GameObject>();

        public static void PlatformIndicators()
        {
            List<KeyValuePair<VRRig, GameObject>> indicatorCopy = platformIndicators.ToList();
            foreach (var nametag in indicatorCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                platformIndicators.Remove(nametag.Key);
            }

            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal || selfNameTag))
            {
                if (!platformIndicators.TryGetValue(vrrig, out GameObject indicator))
                {
                    indicator = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(indicator.GetComponent<Collider>());

                    if (platformMat == null)
                    {
                        platformMat = new Material(UrpUnlitShader);

                        platformMat.SetFloat("_Surface", 1);
                        platformMat.SetFloat("_Blend", 0);
                        platformMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        platformMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        platformMat.SetFloat("_ZWrite", 0);
                        platformMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        platformMat.renderQueue = (int)RenderQueue.Transparent;
                    }
                    indicator.GetComponent<Renderer>().material = platformMat;
                    platformIndicators.Add(vrrig, indicator);
                }

                indicator.GetComponent<Renderer>().material.mainTexture = GetPlatformTexture(vrrig);
                indicator.GetComponent<Renderer>().material.color = vrrig.GetColor();

                indicator.transform.localScale = new Vector3(0.5f, 0.5f, 0.01f) * vrrig.scaleFactor;
                indicator.transform.position = vrrig.headMesh.transform.position + vrrig.headMesh.transform.up * (GetIndicatorDistance(vrrig) * vrrig.scaleFactor);
                indicator.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
            }
        }

        public static void PlatformESP()
        {
            List<KeyValuePair<VRRig, GameObject>> indicatorCopy = platformIndicators.ToList();
            foreach (var nametag in indicatorCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                platformIndicators.Remove(nametag.Key);
            }

            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal || selfNameTag))
            {
                if (!platformIndicators.TryGetValue(vrrig, out GameObject indicator))
                {
                    indicator = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.Destroy(indicator.GetComponent<Collider>());

                    indicator.GetComponent<Renderer>().material.shader = GuiTextShader;

                    if (platformEspMat == null)
                        platformEspMat = new Material(GuiTextShader);
                        
                    indicator.GetComponent<Renderer>().material = platformEspMat;
                    platformIndicators.Add(vrrig, indicator);
                }

                indicator.GetComponent<Renderer>().material.mainTexture = GetPlatformTexture(vrrig);
                indicator.GetComponent<Renderer>().material.color = vrrig.GetColor();

                indicator.transform.localScale = new Vector3(0.5f, 0.5f, 0.01f) * vrrig.scaleFactor;
                indicator.transform.position = vrrig.headMesh.transform.position + vrrig.headMesh.transform.up * (GetIndicatorDistance(vrrig) * vrrig.scaleFactor);
                indicator.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
            }
        }

        public static void DisablePlatformIndicators()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in platformIndicators)
                Object.Destroy(nametag.Value);

            platformIndicators.Clear();
        }

        private static Material voiceMat;
        private static Material voiceEspMat;
        private static Texture2D voiceTxt;

        private static readonly Dictionary<VRRig, GameObject> voiceIndicators = new Dictionary<VRRig, GameObject>();
        public static void VoiceIndicators()
        {
            List<KeyValuePair<VRRig, GameObject>> indicatorCopy = voiceIndicators.ToList();
            foreach (var nametag in indicatorCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                voiceIndicators.Remove(nametag.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (!vrrig.isLocal || selfNameTag)
                {
                    float size = 0f;
                    GorillaSpeakerLoudness recorder = vrrig.GetComponent<GorillaSpeakerLoudness>();
                    if (recorder != null)
                        size = recorder.Loudness * 3f;
                    
                    if (size > 0f)
                    {
                        if (!voiceIndicators.TryGetValue(vrrig, out GameObject volIndicator))
                        {
                            volIndicator = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            Object.Destroy(volIndicator.GetComponent<Collider>());
                            
                            if (voiceMat == null)
                            {
                                voiceMat = new Material(UrpUnlitShader);

                                if (voiceTxt == null)
                                    voiceTxt = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/speak.png", $"Images/Mods/Visuals/speak.png");

                                voiceMat.mainTexture = voiceTxt;

                                voiceMat.SetFloat("_Surface", 1);
                                voiceMat.SetFloat("_Blend", 0);
                                voiceMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                                voiceMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                                voiceMat.SetFloat("_ZWrite", 0);
                                voiceMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                                voiceMat.renderQueue = (int)RenderQueue.Transparent;
                            }
                            volIndicator.GetComponent<Renderer>().material = voiceMat;
                            voiceIndicators.Add(vrrig, volIndicator);
                        }

                        volIndicator.GetComponent<Renderer>().material.color = vrrig.GetColor();
                        volIndicator.transform.localScale = new Vector3(size, size, 0.01f) * vrrig.scaleFactor;
                        volIndicator.transform.position = vrrig.headMesh.transform.position + vrrig.headMesh.transform.up * (GetIndicatorDistance(vrrig) * vrrig.scaleFactor);
                        volIndicator.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
                    } else
                    {
                        if (voiceIndicators.TryGetValue(vrrig, out GameObject existing))
                        {
                            Object.Destroy(existing);
                            voiceIndicators.Remove(vrrig);
                        }
                    }
                }
            }
        }

        public static void VoiceESP()
        {
            List<KeyValuePair<VRRig, GameObject>> indicatorCopy = voiceIndicators.ToList();
            foreach (var nametag in indicatorCopy.Where(nametag => !VRRigCache.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                voiceIndicators.Remove(nametag.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (!vrrig.isLocal)
                {
                    float size = 0f;
                    GorillaSpeakerLoudness recorder = vrrig.GetComponent<GorillaSpeakerLoudness>();
                    if (recorder != null)
                        size = recorder.Loudness * 3f;

                    if (size > 0f)
                    {
                        if (!voiceIndicators.TryGetValue(vrrig, out GameObject volIndicator))
                        {
                            volIndicator = GameObject.CreatePrimitive(PrimitiveType.Quad);
                            Object.Destroy(volIndicator.GetComponent<Collider>());

                            if (voiceEspMat == null)
                                voiceEspMat = new Material(GuiTextShader);

                            if (voiceTxt == null)
                                voiceTxt = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/speak.png", $"Images/Mods/Visuals/speak.png");

                            voiceEspMat.mainTexture = voiceTxt;

                            volIndicator.GetComponent<Renderer>().material = voiceEspMat;
                            voiceIndicators.Add(vrrig, volIndicator);
                        }

                        volIndicator.GetComponent<Renderer>().material.color = vrrig.GetColor();
                        volIndicator.transform.localScale = new Vector3(size, size, 0.01f) * vrrig.scaleFactor;
                        volIndicator.transform.position = vrrig.headMesh.transform.position + vrrig.headMesh.transform.up * (GetIndicatorDistance(vrrig) * vrrig.scaleFactor);
                        volIndicator.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
                    }
                    else
                    {
                        if (voiceIndicators.TryGetValue(vrrig, out GameObject existing))
                        {
                            Object.Destroy(existing);
                            voiceIndicators.Remove(vrrig);
                        }
                    }
                }
            }
        }

        public static void DisableVoiceIndicators()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in voiceIndicators)
                Object.Destroy(nametag.Value);

            voiceIndicators.Clear();
        }

        private static GameObject l;
        private static GameObject r;

        private static void UpdateLimbColor()
        {
            Color color = VRRig.LocalRig.GetColor();

            l.GetComponent<Renderer>().material.color = color;
            r.GetComponent<Renderer>().material.color = color;
        }

        public static void StartNoLimb()
        {
            l = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(l.GetComponent<SphereCollider>());

            l.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);

            r = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(r.GetComponent<SphereCollider>());

            r.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);

            UpdateLimbColor();
        }

        public static void NoLimbMode()
        {
            l.transform.position = ControllerUtilities.GetTrueLeftHand().position;
            r.transform.position = ControllerUtilities.GetTrueRightHand().position;
            VRRig.LocalRig.mainSkin.material.shader = GuiTextShader;
            VRRig.LocalRig.mainSkin.material.color = new Color(VRRig.LocalRig.mainSkin.material.color.r, VRRig.LocalRig.mainSkin.material.color.g, VRRig.LocalRig.mainSkin.material.color.b, 0f);
            UpdateLimbColor();
        }

        public static void EndNoLimb()
        {
            Object.Destroy(l);
            Object.Destroy(r);

            VRRig.LocalRig.mainSkin.material.shader = UberShader;
            VRRig.LocalRig.mainSkin.material.color = new Color(VRRig.LocalRig.mainSkin.material.color.r, VRRig.LocalRig.mainSkin.material.color.g, VRRig.LocalRig.mainSkin.material.color.b, 1f);
        }

        private static readonly Dictionary<VRRig, List<LineRenderer>> boneESP = new Dictionary<VRRig, List<LineRenderer>>();
        public static readonly int[] bones = {
            4, 3, 5, 4, 19, 18, 20, 19, 3, 18, 21, 20, 22, 21, 25, 21, 29, 21, 31, 29, 27, 25, 24, 22, 6, 5, 7, 6, 10, 6, 14, 6, 16, 14, 12, 10, 9, 7
        };

        public static void CasualBoneESP()
        {
            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;
            bool thinTracers = Buttons.GetIndex("Thin Tracers").enabled;

            List<VRRig> toRemove = new List<VRRig>();

            foreach (var boness in boneESP.Where(boness => !VRRigCache.ActiveRigs.Contains(boness.Key)))
            {
                toRemove.Add(boness.Key);

                foreach (LineRenderer renderer in boness.Value)
                    Object.Destroy(renderer);
            }

            foreach (VRRig rig in toRemove)
                boneESP.Remove(rig);

            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                if (!boneESP.TryGetValue(vrrig, out List<LineRenderer> Lines))
                {
                    Lines = new List<LineRenderer>();

                    LineRenderer LineHead = vrrig.head.rigTarget.gameObject.GetOrAddComponent<LineRenderer>();
                    if (smoothLines)
                    {
                        LineHead.numCapVertices = 10;
                        LineHead.numCornerVertices = 5;
                    }
                    LineHead.material.shader = GuiTextShader;
                    Lines.Add(LineHead);

                    for (int i = 0; i < 19; i++)
                    {
                        LineRenderer Line = vrrig.mainSkin.bones[bones[i * 2]].gameObject.GetOrAddComponent<LineRenderer>();
                        if (smoothLines)
                        {
                            Line.numCapVertices = 10;
                            Line.numCornerVertices = 5;
                        }
                        Line.material.shader = GuiTextShader;
                        Lines.Add(Line);
                    }

                    boneESP.Add(vrrig, Lines);
                }

                LineRenderer liner = Lines[0];

                Color color = vrrig.playerColor;
                if (fmt) 
                    color = backgroundColor.GetCurrentColor();
                if (tt) 
                    color.a = 0.5f;
                if (hoc) 
                    liner.gameObject.layer = 19;

                liner.startWidth = thinTracers ? 0.0075f : 0.025f;
                liner.endWidth = thinTracers ? 0.0075f : 0.025f;

                liner.startColor = color;
                liner.endColor = color;

                liner.SetPosition(0, vrrig.head.rigTarget.transform.position + new Vector3(0f, 0.16f, 0f));
                liner.SetPosition(1, vrrig.head.rigTarget.transform.position - new Vector3(0f, 0.4f, 0f));

                for (int i = 0; i < 19; i++)
                {
                    liner = Lines[i + 1];

                    if (hoc)
                        liner.gameObject.layer = 19;

                    liner.startWidth = thinTracers ? 0.0075f : 0.025f;
                    liner.endWidth = thinTracers ? 0.0075f : 0.025f;

                    liner.startColor = color;
                    liner.endColor = color;

                    liner.material.shader = GuiTextShader;

                    liner.SetPosition(0, vrrig.mainSkin.bones[bones[i * 2]].position);
                    liner.SetPosition(1, vrrig.mainSkin.bones[bones[i * 2 + 1]].position);
                }
            }
        }

        public static void InfectionBoneESP()
        {
            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;
            bool thinTracers = Buttons.GetIndex("Thin Tracers").enabled;
            bool selfTagged = VRRig.LocalRig.IsTagged();

            List<VRRig> toRemove = new List<VRRig>();

            foreach (var boness in boneESP.Where(boness => !VRRigCache.ActiveRigs.Contains(boness.Key)))
            {
                toRemove.Add(boness.Key);

                foreach (LineRenderer renderer in boness.Value)
                    Object.Destroy(renderer);
            }

            foreach (VRRig rig in toRemove)
                boneESP.Remove(rig);

            bool noInfected = InfectedList().Count <= 0;

            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                if (!boneESP.TryGetValue(vrrig, out List<LineRenderer> Lines))
                {
                    Lines = new List<LineRenderer>();

                    LineRenderer LineHead = vrrig.head.rigTarget.gameObject.GetOrAddComponent<LineRenderer>();
                    if (smoothLines)
                    {
                        LineHead.numCapVertices = 10;
                        LineHead.numCornerVertices = 5;
                    }
                    LineHead.material.shader = GuiTextShader;
                    Lines.Add(LineHead);

                    for (int i = 0; i < 19; i++)
                    {
                        LineRenderer Line = vrrig.mainSkin.bones[bones[i * 2]].gameObject.GetOrAddComponent<LineRenderer>();
                        if (smoothLines)
                        {
                            Line.numCapVertices = 10;
                            Line.numCornerVertices = 5;
                        }
                        Line.material.shader = GuiTextShader;
                        Lines.Add(Line);
                    }

                    boneESP.Add(vrrig, Lines);
                }

                LineRenderer liner = Lines[0];

                bool playerTagged = vrrig.IsTagged();
                Color color = selfTagged ? vrrig.playerColor : vrrig.GetColor();

                if (fmt)
                    color = backgroundColor.GetCurrentColor();
                if (tt)
                    color.a = 0.5f;
                if (hoc)
                    liner.gameObject.layer = 19;

                liner.startWidth = thinTracers ? 0.0075f : 0.025f;
                liner.endWidth = thinTracers ? 0.0075f : 0.025f;

                liner.startColor = color;
                liner.endColor = color;

                liner.enabled = (selfTagged ? !playerTagged : playerTagged) || noInfected;

                liner.SetPosition(0, vrrig.head.rigTarget.transform.position + new Vector3(0f, 0.16f, 0f));
                liner.SetPosition(1, vrrig.head.rigTarget.transform.position - new Vector3(0f, 0.4f, 0f));

                for (int i = 0; i < 19; i++)
                {
                    liner = Lines[i + 1];

                    if (hoc)
                        liner.gameObject.layer = 19;

                    liner.startWidth = thinTracers ? 0.0075f : 0.025f;
                    liner.endWidth = thinTracers ? 0.0075f : 0.025f;

                    liner.startColor = color;
                    liner.endColor = color;

                    liner.material.shader = GuiTextShader;

                    liner.enabled = (selfTagged ? !playerTagged : playerTagged) || noInfected;

                    liner.SetPosition(0, vrrig.mainSkin.bones[bones[i * 2]].position);
                    liner.SetPosition(1, vrrig.mainSkin.bones[bones[i * 2 + 1]].position);
                }
            }
        }

        public static void HuntBoneESP()
        {
            if (!PhotonNetwork.InRoom || GorillaGameManager.instance.GameType() != GameModeType.HuntDown)
                return;

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;
            bool thinTracers = Buttons.GetIndex("Thin Tracers").enabled;

            List<VRRig> toRemove = new List<VRRig>();
            GorillaHuntManager hunt = (GorillaHuntManager)GorillaGameManager.instance;
            NetPlayer target = hunt.GetTargetOf(NetworkSystem.Instance.LocalPlayer);

            foreach (var boness in boneESP.Where(boness => !VRRigCache.ActiveRigs.Contains(boness.Key)))
            {
                toRemove.Add(boness.Key);

                foreach (LineRenderer renderer in boness.Value)
                    Object.Destroy(renderer);
            }

            foreach (VRRig rig in toRemove)
                boneESP.Remove(rig);

            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                if (!boneESP.TryGetValue(vrrig, out List<LineRenderer> Lines))
                {
                    Lines = new List<LineRenderer>();

                    LineRenderer LineHead = vrrig.head.rigTarget.gameObject.GetOrAddComponent<LineRenderer>();
                    if (smoothLines)
                    {
                        LineHead.numCapVertices = 10;
                        LineHead.numCornerVertices = 5;
                    }
                    LineHead.material.shader = GuiTextShader;
                    Lines.Add(LineHead);

                    for (int i = 0; i < 19; i++)
                    {
                        LineRenderer Line = vrrig.mainSkin.bones[bones[i * 2]].gameObject.GetOrAddComponent<LineRenderer>();
                        if (smoothLines)
                        {
                            Line.numCapVertices = 10;
                            Line.numCornerVertices = 5;
                        }
                        Line.material.shader = GuiTextShader;
                        Lines.Add(Line);
                    }

                    boneESP.Add(vrrig, Lines);
                }

                LineRenderer liner = Lines[0];

                NetPlayer owner = GetPlayerFromVRRig(vrrig);
                NetPlayer theirTarget = hunt.GetTargetOf(owner);
                Color color = owner == target ? vrrig.GetColor() : theirTarget == NetworkSystem.Instance.LocalPlayer ? Color.red : Color.clear;

                if (fmt)
                    color = backgroundColor.GetCurrentColor();
                if (tt)
                    color.a = 0.5f;
                if (hoc)
                    liner.gameObject.layer = 19;

                liner.startWidth = thinTracers ? 0.0075f : 0.025f;
                liner.endWidth = thinTracers ? 0.0075f : 0.025f;

                liner.startColor = color;
                liner.endColor = color;

                liner.enabled = owner == target || theirTarget == NetworkSystem.Instance.LocalPlayer;

                liner.SetPosition(0, vrrig.head.rigTarget.transform.position + new Vector3(0f, 0.16f, 0f));
                liner.SetPosition(1, vrrig.head.rigTarget.transform.position - new Vector3(0f, 0.4f, 0f));

                for (int i = 0; i < 19; i++)
                {
                    liner = Lines[i + 1];

                    if (hoc)
                        liner.gameObject.layer = 19;

                    liner.startWidth = thinTracers ? 0.0075f : 0.025f;
                    liner.endWidth = thinTracers ? 0.0075f : 0.025f;

                    liner.startColor = color;
                    liner.endColor = color;

                    liner.material.shader = GuiTextShader;

                    liner.enabled = owner == target || theirTarget == NetworkSystem.Instance.LocalPlayer;

                    liner.SetPosition(0, vrrig.mainSkin.bones[bones[i * 2]].position);
                    liner.SetPosition(1, vrrig.mainSkin.bones[bones[i * 2 + 1]].position);
                }
            }
        }

        public static void DisableBoneESP()
        {
            foreach (var renderer in boneESP.SelectMany(bones => bones.Value))
                Object.Destroy(renderer);

            boneESP.Clear();
        }

        public static void CasualSkeletonESP()
        {
            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                vrrig.skeleton.renderer.enabled = true;
                vrrig.skeleton.renderer.material.shader = GuiTextShader;
                vrrig.skeleton.renderer.material.color = vrrig.playerColor;
                if (Buttons.GetIndex("Follow Menu Theme").enabled) { vrrig.skeleton.renderer.material.color = backgroundColor.GetCurrentColor(); }
                if (Buttons.GetIndex("Transparent Theme").enabled) { vrrig.skeleton.renderer.material.color = new Color(vrrig.skeleton.renderer.material.color.r, vrrig.skeleton.renderer.material.color.g, vrrig.skeleton.renderer.material.color.b, 0.5f); }
            }
        }

        public static void InfectionSkeletonESP()
        {
            bool isInfectedPlayers = false;
            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (vrrig.IsTagged())
                {
                    isInfectedPlayers = true;
                    break;
                }
            }
            if (isInfectedPlayers)
            {
                if (!VRRig.LocalRig.IsTagged())
                {
                    foreach (VRRig vrrig in VRRigCache.ActiveRigs)
                    {
                        if (vrrig.IsTagged() && !vrrig.isLocal)
                        {
                            vrrig.skeleton.renderer.enabled = true;
                            vrrig.mainSkin.material.shader = GuiTextShader;
                            vrrig.skeleton.renderer.material.color = vrrig.GetColor();
                            if (Buttons.GetIndex("Follow Menu Theme").enabled) { vrrig.skeleton.renderer.material.color = backgroundColor.GetCurrentColor(); }
                            if (Buttons.GetIndex("Transparent Theme").enabled) { vrrig.skeleton.renderer.material.color = new Color(vrrig.skeleton.renderer.material.color.r, vrrig.skeleton.renderer.material.color.g, vrrig.skeleton.renderer.material.color.b, 0.5f); }
                        }
                        else
                        {
                            vrrig.skeleton.renderer.enabled = false;
                            vrrig.skeleton.renderer.material.shader = UberShader;
                            if (vrrig.skeleton.renderer.material.name.Contains("gorilla_body"))
                                vrrig.skeleton.renderer.material.color = vrrig.playerColor;
                        }
                    }
                }
                else
                {
                    foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.IsTagged() && !vrrig.isLocal))
                    {
                        vrrig.skeleton.renderer.enabled = true;
                        vrrig.skeleton.renderer.material.shader = GuiTextShader;
                        vrrig.skeleton.renderer.material.color = vrrig.playerColor;
                        if (Buttons.GetIndex("Follow Menu Theme").enabled) { vrrig.skeleton.renderer.material.color = backgroundColor.GetCurrentColor(); }
                        if (Buttons.GetIndex("Transparent Theme").enabled) { vrrig.skeleton.renderer.material.color = new Color(vrrig.skeleton.renderer.material.color.r, vrrig.skeleton.renderer.material.color.g, vrrig.skeleton.renderer.material.color.b, 0.5f); }
                    }
                }
            }
            else
            {
                foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
                {
                    vrrig.skeleton.renderer.enabled = true;
                    vrrig.skeleton.renderer.material.shader = GuiTextShader;
                    if (vrrig.skeleton.renderer.material.name.Contains("gorilla_body"))
                        vrrig.skeleton.renderer.material.color = vrrig.playerColor;
                }
            }
        }

        public static void HuntSkeletonESP()
        {
            if (!PhotonNetwork.InRoom || GorillaGameManager.instance.GameType() != GameModeType.HuntDown)
                return;

            GorillaHuntManager sillyComputer = (GorillaHuntManager)GorillaGameManager.instance;
            NetPlayer target = sillyComputer.GetTargetOf(PhotonNetwork.LocalPlayer);
            foreach (NetPlayer player in PhotonNetwork.PlayerList)
            {
                VRRig vrrig = GetVRRigFromPlayer(player);
                if (player == target)
                {
                    vrrig.skeleton.renderer.enabled = true;
                    vrrig.skeleton.renderer.material.shader = GuiTextShader;
                    vrrig.skeleton.renderer.material.color = vrrig.playerColor;
                    if (Buttons.GetIndex("Follow Menu Theme").enabled) { vrrig.skeleton.renderer.material.color = backgroundColor.GetCurrentColor(); }
                    if (Buttons.GetIndex("Transparent Theme").enabled) { vrrig.skeleton.renderer.material.color = new Color(vrrig.skeleton.renderer.material.color.r, vrrig.skeleton.renderer.material.color.g, vrrig.skeleton.renderer.material.color.b, 0.5f); }
                }
                else
                {
                    if (sillyComputer.GetTargetOf(player) == (NetPlayer)PhotonNetwork.LocalPlayer)
                    {
                        vrrig.skeleton.renderer.enabled = true;
                        vrrig.skeleton.renderer.material.shader = GuiTextShader;
                        vrrig.skeleton.renderer.material.color = Color.red;
                        if (Buttons.GetIndex("Transparent Theme").enabled) { vrrig.skeleton.renderer.material.color = new Color(vrrig.skeleton.renderer.material.color.r, vrrig.skeleton.renderer.material.color.g, vrrig.skeleton.renderer.material.color.b, 0.5f); }
                    }
                    else
                    {
                        vrrig.skeleton.renderer.enabled = false;
                        vrrig.skeleton.renderer.material.shader = UberShader;
                        if (vrrig.skeleton.renderer.material.name.Contains("gorilla_body"))
                            vrrig.skeleton.renderer.material.color = vrrig.playerColor;
                    }
                }
            }
        }

        public static void DisableSkeletonESP()
        {
            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                vrrig.skeleton.renderer.enabled = false;
                vrrig.skeleton.renderer.material.shader = UberShader;
                if (vrrig.skeleton.renderer.material.name.Contains("gorilla_body"))
                    vrrig.skeleton.renderer.material.color = vrrig.playerColor;
            }
        }

        private static readonly Dictionary<VRRig, SkinnedWireframeRenderer> wireframes = new Dictionary<VRRig, SkinnedWireframeRenderer>();
        public static void CasualWireframeESP()
        {
            List<VRRig> toRemove = new List<VRRig>();

            foreach (var lines in wireframes.Where(lines => !VRRigCache.ActiveRigs.Contains(lines.Key)))
            {
                toRemove.Add(lines.Key);
                Object.Destroy(lines.Value);
            }

            foreach (VRRig rig in toRemove)
                wireframes.Remove(rig);

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;

            foreach (var rig in VRRigCache.ActiveRigs.Where(rig => !rig.isLocal))
            {
                if (!wireframes.TryGetValue(rig, out SkinnedWireframeRenderer wireframe))
                {
                    wireframe = rig.mainSkin.AddComponent<SkinnedWireframeRenderer>();
                    wireframes.Add(rig, wireframe);
                }

                if (hoc)
                    wireframe.wireframeObj.layer = 19;

                Color color = rig.GetColor();

                if (fmt)
                    color = backgroundColor.GetCurrentColor();
                if (tt)
                    color = new Color(color.r, color.g, color.b, 0.5f);

                wireframe.meshRenderer.material.color = color;

                Vector3 toTarget = rig.transform.position - GorillaTagger.Instance.headCollider.transform.position;
                float angle = Vector3.Angle(GorillaTagger.Instance.headCollider.transform.forward, toTarget);

                bool enabled = angle <= iiMenu.Menu.Main.MainCam.fieldOfView / 1.75f;
                enabled &= Vector3.Distance(rig.transform.position, GorillaTagger.Instance.headCollider.transform.position) < 35f && Vector3.Distance(rig.headMesh.transform.position, GorillaTagger.Instance.headCollider.transform.position) < 35f && Vector3.Distance(rig.leftHandTransform.position, GorillaTagger.Instance.headCollider.transform.position) < 35f && Vector3.Distance(rig.rightHandTransform.position, GorillaTagger.Instance.headCollider.transform.position) < 35f;

                wireframe.enabled = enabled;
                wireframe.meshRenderer.enabled = enabled;

                if (!enabled)
                {
                    FixRigMaterialESPColors(rig);

                    rig.mainSkin.material.shader = GuiTextShader;
                    rig.mainSkin.material.color = color;
                }
                else
                {
                    rig.mainSkin.material.shader = UberShader;
                    if (rig.mainSkin.material.name.Contains("gorilla_body"))
                        rig.mainSkin.material.color = rig.playerColor;
                }
            }
        }

        public static void InfectionWireframeESP()
        {
            List<VRRig> toRemove = new List<VRRig>();

            foreach (var lines in wireframes.Where(lines => !VRRigCache.ActiveRigs.Contains(lines.Key)))
            {
                toRemove.Add(lines.Key);
                Object.Destroy(lines.Value);
            }

            foreach (VRRig rig in toRemove)
                wireframes.Remove(rig);

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;
            bool selfTagged = VRRig.LocalRig.IsTagged();

            foreach (var rig in VRRigCache.ActiveRigs.Where(rig => !rig.isLocal))
            {
                if (!wireframes.TryGetValue(rig, out SkinnedWireframeRenderer wireframe))
                {
                    wireframe = rig.mainSkin.AddComponent<SkinnedWireframeRenderer>();
                    wireframes.Add(rig, wireframe);
                }

                bool playerTagged = rig.IsTagged();
                Color color = selfTagged ? rig.playerColor : rig.GetColor();

                if (fmt)
                    color = backgroundColor.GetCurrentColor();
                if (tt)
                    color.a = 0.5f;
                if (hoc)
                    wireframe.wireframeObj.layer = 19;

                wireframe.meshRenderer.material.color = color;

                bool enabled = (selfTagged ? !playerTagged : playerTagged) || InfectedList().Count <= 0;

                Vector3 toTarget = rig.transform.position - GorillaTagger.Instance.headCollider.transform.position;
                float angle = Vector3.Angle(GorillaTagger.Instance.headCollider.transform.forward, toTarget);

                enabled &= angle <= iiMenu.Menu.Main.MainCam.fieldOfView / 1.75f;
                enabled &= Vector3.Distance(rig.transform.position, GorillaTagger.Instance.headCollider.transform.position) < 35f && Vector3.Distance(rig.headMesh.transform.position, GorillaTagger.Instance.headCollider.transform.position) < 35f && Vector3.Distance(rig.leftHandTransform.position, GorillaTagger.Instance.headCollider.transform.position) < 35f && Vector3.Distance(rig.rightHandTransform.position, GorillaTagger.Instance.headCollider.transform.position) < 35f;

                wireframe.enabled = enabled;
                wireframe.meshRenderer.enabled = enabled;

                if (!enabled)
                {
                    FixRigMaterialESPColors(rig);

                    rig.mainSkin.material.shader = GuiTextShader;
                    rig.mainSkin.material.color = color;
                }
                else
                {
                    rig.mainSkin.material.shader = UberShader;
                    if (rig.mainSkin.material.name.Contains("gorilla_body"))
                        rig.mainSkin.material.color = rig.playerColor;
                }
            }
        }

        public static void HuntWireframeESP()
        {
            if (!PhotonNetwork.InRoom || GorillaGameManager.instance.GameType() != GameModeType.HuntDown)
                return;

            List<VRRig> toRemove = new List<VRRig>();

            foreach (var lines in wireframes.Where(lines => !VRRigCache.ActiveRigs.Contains(lines.Key)))
            {
                toRemove.Add(lines.Key);
                Object.Destroy(lines.Value);
            }

            foreach (VRRig rig in toRemove)
                wireframes.Remove(rig);

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;

            GorillaHuntManager hunt = (GorillaHuntManager)GorillaGameManager.instance;
            NetPlayer target = hunt.GetTargetOf(NetworkSystem.Instance.LocalPlayer);

            foreach (var rig in VRRigCache.ActiveRigs.Where(rig => !rig.isLocal))
            {
                if (!wireframes.TryGetValue(rig, out SkinnedWireframeRenderer wireframe))
                {
                    wireframe = rig.mainSkin.AddComponent<SkinnedWireframeRenderer>();
                    wireframes.Add(rig, wireframe);
                }

                NetPlayer owner = GetPlayerFromVRRig(rig);
                NetPlayer theirTarget = hunt.GetTargetOf(owner);

                Color color = owner == target ? rig.GetColor() : theirTarget == NetworkSystem.Instance.LocalPlayer ? Color.red : Color.clear;

                if (fmt)
                    color = backgroundColor.GetCurrentColor();
                if (tt)
                    color.a = 0.5f;
                if (hoc)
                    wireframe.wireframeObj.layer = 19;

                wireframe.meshRenderer.material.color = color;

                bool enabled = owner == target || theirTarget == NetworkSystem.Instance.LocalPlayer;

                Vector3 toTarget = rig.transform.position - GorillaTagger.Instance.headCollider.transform.position;
                float angle = Vector3.Angle(GorillaTagger.Instance.headCollider.transform.forward, toTarget);

                enabled &= angle <= iiMenu.Menu.Main.MainCam.fieldOfView / 1.75f;
                enabled &= Vector3.Distance(rig.transform.position, GorillaTagger.Instance.headCollider.transform.position) < 35f && Vector3.Distance(rig.headMesh.transform.position, GorillaTagger.Instance.headCollider.transform.position) < 35f && Vector3.Distance(rig.leftHandTransform.position, GorillaTagger.Instance.headCollider.transform.position) < 35f && Vector3.Distance(rig.rightHandTransform.position, GorillaTagger.Instance.headCollider.transform.position) < 35f;

                wireframe.enabled = enabled;
                wireframe.meshRenderer.enabled = enabled;

                if (!enabled)
                {
                    FixRigMaterialESPColors(rig);

                    rig.mainSkin.material.shader = GuiTextShader;
                    rig.mainSkin.material.color = color;
                }
                else
                {
                    rig.mainSkin.material.shader = UberShader;
                    if (rig.mainSkin.material.name.Contains("gorilla_body"))
                        rig.mainSkin.material.color = rig.playerColor;
                }
            }
        }

        public static void DisableWireframeESP()
        {
            foreach (KeyValuePair<VRRig, SkinnedWireframeRenderer> pred in wireframes)
            {
                pred.Key.mainSkin.material.shader = UberShader;
                Object.Destroy(pred.Value);
            }

            wireframes.Clear();
        }

        public class SkinnedWireframeRenderer : MonoBehaviour
        {
            public SkinnedMeshRenderer skinnedMeshRenderer;
            public Mesh lineMesh;
            public MeshFilter meshFilter;
            public MeshRenderer meshRenderer;
            public GameObject wireframeObj;
            private Mesh bakedMesh;
            private readonly List<Vector3> bakedVertices = new List<Vector3>();
            private readonly List<int> bakedTriangles = new List<int>();
            private readonly List<Vector3> lineVertices = new List<Vector3>();
            private readonly List<int> lineIndices = new List<int>();

            public Color Color
            {
                get => meshRenderer.material.color;
                set => meshRenderer.material.color = value;
            }

            void Awake()
            {
                skinnedMeshRenderer = GetComponent<SkinnedMeshRenderer>();

                wireframeObj = new GameObject("Wireframe");
                wireframeObj.transform.SetParent(transform, false);

                meshFilter = wireframeObj.AddComponent<MeshFilter>();
                meshRenderer = wireframeObj.AddComponent<MeshRenderer>();
                meshRenderer.material = new Material(GuiTextShader)
                {
                    color = Color.green
                };

                bakedMesh = new Mesh();
                lineMesh = new Mesh();
                meshFilter.mesh = lineMesh;
            }

            void Update()
            {
                if (Time.frameCount % 3 > 0 || skinnedMeshRenderer == null)
                    return;

                skinnedMeshRenderer.BakeMesh(bakedMesh);
                bakedVertices.Clear();
                bakedTriangles.Clear();
                bakedMesh.GetVertices(bakedVertices);
                bakedMesh.GetTriangles(bakedTriangles, 0);

                lineVertices.Clear();
                lineIndices.Clear();

                int triCount = bakedTriangles.Count;
                for (int i = 0; i < triCount; i += 3)
                {
                    Vector3 v0 = bakedVertices[bakedTriangles[i]];
                    Vector3 v1 = bakedVertices[bakedTriangles[i + 1]];
                    Vector3 v2 = bakedVertices[bakedTriangles[i + 2]];

                    int baseIndex = lineVertices.Count;
                    lineVertices.Add(v0);
                    lineVertices.Add(v1);
                    lineVertices.Add(v1);
                    lineVertices.Add(v2);
                    lineVertices.Add(v2);
                    lineVertices.Add(v0);

                    for (int j = 0; j < 6; j++)
                        lineIndices.Add(baseIndex + j);
                }

                lineMesh.Clear();
                lineMesh.SetVertices(lineVertices);
                lineMesh.SetIndices(lineIndices, MeshTopology.Lines, 0);
            }

            void OnDestroy()
            {
                if (bakedMesh != null)
                {
                    Destroy(bakedMesh);
                    bakedMesh = null;
                }

                if (lineMesh != null)
                {
                    Destroy(lineMesh);
                    lineMesh = null;
                }

                if (wireframeObj != null)
                {
                    Destroy(wireframeObj);
                    wireframeObj = null;
                }

                if (meshRenderer != null && meshRenderer.material != null)
                {
                    Destroy(meshRenderer.material);
                    meshRenderer.material = null;
                }
            }
        }

        private static readonly List<VRRig> convertedRigs = new List<VRRig>();
        public static void FixRigMaterialESPColors(VRRig rig)
        {
            if (!convertedRigs.Contains(rig))
            {
                convertedRigs.Add(rig);

                rig.mainSkin.sharedMesh.colors32 = Enumerable.Repeat((Color32)Color.white, rig.mainSkin.sharedMesh.colors32.Length).ToArray();
                rig.mainSkin.sharedMesh.colors = Enumerable.Repeat(Color.white, rig.mainSkin.sharedMesh.colors.Length).ToArray();
            }
        }

        public static Shader uberChams;

        private static readonly Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();

        public static void Chams()
        {
            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal && vrrig.colorInitialized && vrrig.initializedCosmetics && vrrig.mainSkin.material.shader.name != "Custom/UberChams"))
            {
                if (!uberChams)
                    uberChams = LoadAsset<Shader>("UberChams");

                static void updateShader(Material target, Material src, Color color, bool isFace = false)
                {
                    target.shader = uberChams;
                    Texture2DArray atlas = src.GetTexture("_BaseMap_Atlas") as Texture2DArray;
                    float slice = src.GetFloat("_BaseMap_AtlasSlice");
                    target.SetTexture("_BaseMap_Atlas", atlas);
                    target.SetFloat("_BaseMap_AtlasSlice", slice);
                    if (src.HasProperty("_BaseMap_ST"))
                    {
                        Vector4 st = src.GetVector("_BaseMap_ST");
                        target.SetVector("_BaseMap_ST", st);
                    }
                    if (isFace)
                    {
                        target.SetFloat("_UseMouthMap", 1.0f);
                        if (src.HasProperty("_MouthMap"))
                        {
                            Texture mouthTex = src.GetTexture("_MouthMap");
                            if (mouthTex != null)
                                target.SetTexture("_MouthMap", mouthTex);
                        }
                        if (src.HasProperty("_MouthMap_ST"))
                        {
                            Vector4 mouthST = src.GetVector("_MouthMap_ST");
                            target.SetVector("_MouthMap_ST", mouthST);
                        }
                    }
                    else
                    {
                        target.SetFloat("_UseMouthMap", 0f);
                    }
                    target.SetColor("_Color", color);
                }

                SkinnedMeshRenderer bodyRenderer = vrrig.mainSkin;
                if (!originalMaterials.ContainsKey(bodyRenderer))
                {
                    Material[] originals = new Material[bodyRenderer.materials.Length];
                    for (int i = 0; i < bodyRenderer.materials.Length; i++)
                        originals[i] = new Material(bodyRenderer.materials[i]);
                    originalMaterials[bodyRenderer] = originals;
                }

                Material[] materials = bodyRenderer.materials;
                for (int i = 0; i < materials.Length; i++)
                    updateShader(materials[i], i == 0 ? vrrig.materialsToChangeTo[vrrig.setMatIndex] : originalMaterials[bodyRenderer][i], materials[i].color);

                Renderer faceRenderer = vrrig.myMouthFlap.targetFaceRenderer;
                if (!originalMaterials.ContainsKey(faceRenderer))
                    originalMaterials[faceRenderer] = new[] { new Material(faceRenderer.material) };
                updateShader(faceRenderer.material, originalMaterials[faceRenderer][0], Color.white, true);

                if (Buttons.GetIndex("Show Cosmetics").enabled)
                {
                    foreach (GameObject obj in vrrig.cosmetics)
                    {
                        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
                        foreach (Renderer renderer in renderers)
                        {
                            if (!originalMaterials.ContainsKey(renderer))
                            {
                                Material[] originals = new Material[renderer.materials.Length];
                                for (int i = 0; i < renderer.materials.Length; i++)
                                    originals[i] = new Material(renderer.materials[i]);
                                originalMaterials[renderer] = originals;
                            }
                            updateShader(renderer.material, originalMaterials[renderer][0], renderer.material.color);
                        }
                    }
                }
            }
        }

        public static void DisableShaderChams()
        {
            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (!vrrig.isLocal)
                {
                    SkinnedMeshRenderer bodyRenderer = vrrig.mainSkin;
                    if (originalMaterials.ContainsKey(bodyRenderer))
                    {
                        Material[] restoredMaterials = new Material[originalMaterials[bodyRenderer].Length];
                        for (int i = 0; i < restoredMaterials.Length; i++)
                            restoredMaterials[i] = new Material(originalMaterials[bodyRenderer][i]);
                        bodyRenderer.materials = restoredMaterials;
                        originalMaterials.Remove(bodyRenderer);
                    }

                    Renderer faceRenderer = vrrig.myMouthFlap.targetFaceRenderer;
                    if (originalMaterials.ContainsKey(faceRenderer))
                    {
                        faceRenderer.material = new Material(originalMaterials[faceRenderer][0]);
                        originalMaterials.Remove(faceRenderer);
                    }

                    foreach (GameObject obj in vrrig.cosmetics)
                    {
                        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
                        foreach (Renderer renderer in renderers)
                        {
                            if (originalMaterials.ContainsKey(renderer))
                            {
                                Material[] restoredMaterials = new Material[originalMaterials[renderer].Length];
                                for (int i = 0; i < restoredMaterials.Length; i++)
                                    restoredMaterials[i] = new Material(originalMaterials[renderer][i]);
                                renderer.materials = restoredMaterials;
                                originalMaterials.Remove(renderer);
                            }
                        }
                    }
                }
            }
        }

        public static void CasualChams()
        {
            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                FixRigMaterialESPColors(vrrig);

                vrrig.mainSkin.material.shader = GuiTextShader;
                vrrig.mainSkin.material.color = vrrig.playerColor;
                if (Buttons.GetIndex("Follow Menu Theme").enabled) { vrrig.mainSkin.material.color = backgroundColor.GetCurrentColor(); }
                if (Buttons.GetIndex("Transparent Theme").enabled) { vrrig.mainSkin.material.color = new Color(vrrig.mainSkin.material.color.r, vrrig.mainSkin.material.color.g, vrrig.mainSkin.material.color.b, 0.5f); }
            }
        }

        public static void InfectionChams()
        {
            bool isInfectedPlayers = false;
            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (vrrig.IsTagged())
                {
                    isInfectedPlayers = true;
                    break;
                }
            }
            if (isInfectedPlayers)
            {
                if (!VRRig.LocalRig.IsTagged())
                {
                    foreach (VRRig vrrig in VRRigCache.ActiveRigs)
                    {
                        if (vrrig.IsTagged() && !vrrig.isLocal)
                        {
                            FixRigMaterialESPColors(vrrig);

                            vrrig.mainSkin.material.shader = GuiTextShader;
                            vrrig.mainSkin.material.color = vrrig.GetColor();
                            if (Buttons.GetIndex("Follow Menu Theme").enabled) { vrrig.mainSkin.material.color = backgroundColor.GetCurrentColor(); }
                            if (Buttons.GetIndex("Transparent Theme").enabled) { vrrig.mainSkin.material.color = new Color(vrrig.mainSkin.material.color.r, vrrig.mainSkin.material.color.g, vrrig.mainSkin.material.color.b, 0.5f); }
                        }
                        else
                        {
                            vrrig.mainSkin.material.shader = UberShader;
                            if (vrrig.mainSkin.material.name.Contains("gorilla_body"))
                                vrrig.mainSkin.material.color = vrrig.playerColor;
                        }
                    }
                }
                else
                {
                    foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.IsTagged() && !vrrig.isLocal))
                    {
                        FixRigMaterialESPColors(vrrig);

                        vrrig.mainSkin.material.shader = GuiTextShader;
                        vrrig.mainSkin.material.color = vrrig.playerColor;
                        if (Buttons.GetIndex("Follow Menu Theme").enabled) { vrrig.mainSkin.material.color = backgroundColor.GetCurrentColor(); }
                        if (Buttons.GetIndex("Transparent Theme").enabled) { vrrig.mainSkin.material.color = new Color(vrrig.mainSkin.material.color.r, vrrig.mainSkin.material.color.g, vrrig.mainSkin.material.color.b, 0.5f); }
                    }
                }
            }
            else
            {
                foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
                {
                    FixRigMaterialESPColors(vrrig);

                    vrrig.mainSkin.material.shader = GuiTextShader;
                    if (vrrig.mainSkin.material.name.Contains("gorilla_body"))
                        vrrig.mainSkin.material.color = vrrig.playerColor;
                }
            }
        }

        public static void HuntChams()
        {
            if (!PhotonNetwork.InRoom || GorillaGameManager.instance.GameType() != GameModeType.HuntDown)
                return;

            GorillaHuntManager sillyComputer = (GorillaHuntManager)GorillaGameManager.instance;
            NetPlayer target = sillyComputer.GetTargetOf(PhotonNetwork.LocalPlayer);
            foreach (NetPlayer player in PhotonNetwork.PlayerList)
            {
                VRRig vrrig = GetVRRigFromPlayer(player);
                if (player == target)
                {
                    FixRigMaterialESPColors(vrrig);

                    vrrig.mainSkin.material.shader = GuiTextShader;
                    vrrig.mainSkin.material.color = vrrig.playerColor;
                    if (Buttons.GetIndex("Follow Menu Theme").enabled) { vrrig.mainSkin.material.color = backgroundColor.GetCurrentColor(); }
                    if (Buttons.GetIndex("Transparent Theme").enabled) { vrrig.mainSkin.material.color = new Color(vrrig.mainSkin.material.color.r, vrrig.mainSkin.material.color.g, vrrig.mainSkin.material.color.b, 0.5f); }
                } 
                else 
                {
                    if (sillyComputer.GetTargetOf(player) == (NetPlayer)PhotonNetwork.LocalPlayer)
                    {
                        vrrig.mainSkin.material.shader = GuiTextShader;
                        vrrig.mainSkin.material.color = Color.red;
                        if (Buttons.GetIndex("Transparent Theme").enabled) { vrrig.mainSkin.material.color = new Color(vrrig.mainSkin.material.color.r, vrrig.mainSkin.material.color.g, vrrig.mainSkin.material.color.b, 0.5f); }
                    }
                    else
                    {
                        vrrig.mainSkin.material.shader = UberShader;
                        if (vrrig.mainSkin.material.name.Contains("gorilla_body"))
                            vrrig.mainSkin.material.color = vrrig.playerColor;
                    }
                }
            }
        }

        public static void DisableChams()
        {
            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                foreach (Material mat in vrrig.mainSkin.materials)
                    mat.shader = UberShader;
                if (vrrig.mainSkin.material.name.Contains("gorilla_body"))
                    vrrig.mainSkin.material.color = vrrig.playerColor;
            }
        }

        private static readonly Dictionary<VRRig, GameObject> boxESP = new Dictionary<VRRig, GameObject>();
        public static void CasualBoxESP()
        {
            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;

            List<VRRig> toRemove = new List<VRRig>();

            foreach (var box in boxESP.Where(box => !VRRigCache.ActiveRigs.Contains(box.Key)))
            {
                toRemove.Add(box.Key);
                Object.Destroy(box.Value);
            }

            foreach (VRRig rig in toRemove)
                boxESP.Remove(rig);

            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                if (!boxESP.TryGetValue(vrrig, out GameObject box))
                {
                    box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(box.GetComponent<BoxCollider>());

                    box.transform.localScale = new Vector3(0.5f, 0.5f, 0f);
                    box.GetComponent<Renderer>().material.shader = GuiTextShader;

                    boxESP.Add(vrrig, box);
                }

                Color color = vrrig.playerColor;
                if (fmt)
                    color = backgroundColor.GetCurrentColor();
                if (tt)
                    color.a = 0.5f;
                if (hoc)
                    box.layer = 19;

                box.GetComponent<Renderer>().material.color = color;

                box.transform.position = vrrig.transform.position;
                box.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
            }
        }

        public static void InfectionBoxESP()
        {
            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;
            bool selfTagged = VRRig.LocalRig.IsTagged();

            List<VRRig> toRemove = new List<VRRig>();

            foreach (var box in boxESP.Where(box => !VRRigCache.ActiveRigs.Contains(box.Key)))
            {
                toRemove.Add(box.Key);
                Object.Destroy(box.Value);
            }

            foreach (VRRig rig in toRemove)
                boxESP.Remove(rig);

            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                if (!boxESP.TryGetValue(vrrig, out GameObject box))
                {
                    box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(box.GetComponent<BoxCollider>());

                    box.transform.localScale = new Vector3(0.5f, 0.5f, 0f);
                    box.GetComponent<Renderer>().material.shader = GuiTextShader;

                    boxESP.Add(vrrig, box);
                }

                Color color = selfTagged ? vrrig.playerColor : vrrig.GetColor();
                if (fmt)
                    color = backgroundColor.GetCurrentColor();
                if (tt)
                    color.a = 0.5f;
                if (hoc)
                    box.layer = 19;

                box.GetComponent<Renderer>().material.color = color;

                bool playerTagged = vrrig.IsTagged();
                box.SetActive((selfTagged ? !playerTagged : playerTagged) || InfectedList().Count <= 0);

                box.transform.position = vrrig.transform.position;
                box.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
            }
        }

        public static void HuntBoxESP()
        {
            if (!PhotonNetwork.InRoom || GorillaGameManager.instance.GameType() != GameModeType.HuntDown)
                return;

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;

            List<VRRig> toRemove = new List<VRRig>();
            GorillaHuntManager hunt = (GorillaHuntManager)GorillaGameManager.instance;
            NetPlayer target = hunt.GetTargetOf(NetworkSystem.Instance.LocalPlayer);

            foreach (var box in boxESP.Where(box => !VRRigCache.ActiveRigs.Contains(box.Key)))
            {
                toRemove.Add(box.Key);
                Object.Destroy(box.Value);
            }

            foreach (VRRig rig in toRemove)
                boxESP.Remove(rig);

            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                if (!boxESP.TryGetValue(vrrig, out GameObject box))
                {
                    box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(box.GetComponent<BoxCollider>());

                    box.transform.localScale = new Vector3(0.5f, 0.5f, 0f);
                    box.GetComponent<Renderer>().material.shader = GuiTextShader;

                    boxESP.Add(vrrig, box);
                }

                NetPlayer owner = GetPlayerFromVRRig(vrrig);
                NetPlayer theirTarget = hunt.GetTargetOf(owner);

                Color color = owner == target ? vrrig.GetColor() : theirTarget == NetworkSystem.Instance.LocalPlayer ? Color.red : Color.clear;
                if (fmt)
                    color = backgroundColor.GetCurrentColor();
                if (tt)
                    color.a = 0.5f;
                if (hoc)
                    box.layer = 19;

                box.GetComponent<Renderer>().material.color = color;

                box.SetActive(owner == target || theirTarget == NetworkSystem.Instance.LocalPlayer);

                box.transform.position = vrrig.transform.position;
                box.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
            }
        }

        public static void DisableBoxESP()
        {
            foreach (KeyValuePair<VRRig, GameObject> box in boxESP)
                Object.Destroy(box.Value);

            boxESP.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> hollowBoxESP = new Dictionary<VRRig, GameObject>();
        public static void CasualHollowBoxESP()
        {
            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;
            bool thinTracers = Buttons.GetIndex("Thin Tracers").enabled;

            List<VRRig> toRemove = new List<VRRig>();

            foreach (var box in hollowBoxESP.Where(box => !VRRigCache.ActiveRigs.Contains(box.Key)))
            {
                toRemove.Add(box.Key);
                Object.Destroy(box.Value);
            }

            foreach (VRRig rig in toRemove)
                hollowBoxESP.Remove(rig);

            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                if (!hollowBoxESP.TryGetValue(vrrig, out GameObject box))
                {
                    box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    box.transform.position = vrrig.transform.position;
                    Object.Destroy(box.GetComponent<BoxCollider>());
                    box.transform.localScale = new Vector3(0.5f, 0.5f, 0f);
                    box.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
                    Renderer boxRenderer = box.GetComponent<Renderer>();
                    boxRenderer.enabled = false;
                    boxRenderer.material.shader = GuiTextShader;

                    GameObject outl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    outl.transform.SetParent(box.transform);
                    outl.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                    Object.Destroy(outl.GetComponent<BoxCollider>());
                    outl.transform.localScale = new Vector3(1f, thinTracers ? 0.025f : 0.1f, 1f);
                    outl.transform.localRotation = Quaternion.identity;
                    outl.AddComponent<ClampColor>().targetRenderer = boxRenderer;

                    outl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    outl.transform.SetParent(box.transform);
                    outl.transform.localPosition = new Vector3(0f, -0.5f, 0f);
                    Object.Destroy(outl.GetComponent<BoxCollider>());
                    outl.transform.localScale = new Vector3(thinTracers ? 1.025f : 1.1f, thinTracers ? 0.025f : 0.1f, 1f);
                    outl.transform.localRotation = Quaternion.identity;
                    outl.AddComponent<ClampColor>().targetRenderer = boxRenderer;

                    outl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    outl.transform.SetParent(box.transform);
                    outl.transform.localPosition = new Vector3(0.5f, 0f, 0f);
                    Object.Destroy(outl.GetComponent<BoxCollider>());
                    outl.transform.localScale = new Vector3(thinTracers ? 0.025f : 0.1f, thinTracers ? 1.025f : 1.1f, 1f);
                    outl.transform.localRotation = Quaternion.identity;
                    outl.AddComponent<ClampColor>().targetRenderer = boxRenderer;

                    outl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    outl.transform.SetParent(box.transform);
                    outl.transform.localPosition = new Vector3(-0.5f, 0f, 0f);
                    Object.Destroy(outl.GetComponent<BoxCollider>());
                    outl.transform.localScale = new Vector3(thinTracers ? 0.025f : 0.1f, thinTracers ? 1.025f : 1.1f, 1f);
                    outl.transform.localRotation = Quaternion.identity;
                    outl.AddComponent<ClampColor>().targetRenderer = boxRenderer;

                    hollowBoxESP.Add(vrrig, box);
                }

                Color color = vrrig.playerColor;
                if (fmt)
                    color = backgroundColor.GetCurrentColor();
                if (tt)
                    color.a = 0.5f;
                if (hoc)
                    box.layer = 19;

                box.GetComponent<Renderer>().material.color = color;

                box.transform.position = vrrig.transform.position;
                box.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
            }
        }

        public static void HollowInfectionBoxESP()
        {
            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;
            bool thinTracers = Buttons.GetIndex("Thin Tracers").enabled;
            bool selfTagged = VRRig.LocalRig.IsTagged();

            List<VRRig> toRemove = new List<VRRig>();

            foreach (var box in hollowBoxESP.Where(box => !VRRigCache.ActiveRigs.Contains(box.Key)))
            {
                toRemove.Add(box.Key);
                Object.Destroy(box.Value);
            }

            foreach (VRRig rig in toRemove)
                hollowBoxESP.Remove(rig);

            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                if (!hollowBoxESP.TryGetValue(vrrig, out GameObject box))
                {
                    box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    box.transform.position = vrrig.transform.position;
                    Object.Destroy(box.GetComponent<BoxCollider>());
                    box.transform.localScale = new Vector3(0.5f, 0.5f, 0f);
                    box.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
                    Renderer boxRenderer = box.GetComponent<Renderer>();
                    boxRenderer.enabled = false;
                    boxRenderer.material.shader = GuiTextShader;

                    GameObject outl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    outl.transform.SetParent(box.transform);
                    outl.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                    Object.Destroy(outl.GetComponent<BoxCollider>());
                    outl.transform.localScale = new Vector3(1f, thinTracers ? 0.025f : 0.1f, 1f);
                    outl.transform.localRotation = Quaternion.identity;
                    outl.AddComponent<ClampColor>().targetRenderer = boxRenderer;

                    outl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    outl.transform.SetParent(box.transform);
                    outl.transform.localPosition = new Vector3(0f, -0.5f, 0f);
                    Object.Destroy(outl.GetComponent<BoxCollider>());
                    outl.transform.localScale = new Vector3(thinTracers ? 1.025f : 1.1f, thinTracers ? 0.025f : 0.1f, 1f);
                    outl.transform.localRotation = Quaternion.identity;
                    outl.AddComponent<ClampColor>().targetRenderer = boxRenderer;

                    outl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    outl.transform.SetParent(box.transform);
                    outl.transform.localPosition = new Vector3(0.5f, 0f, 0f);
                    Object.Destroy(outl.GetComponent<BoxCollider>());
                    outl.transform.localScale = new Vector3(thinTracers ? 0.025f : 0.1f, thinTracers ? 1.025f : 1.1f, 1f);
                    outl.transform.localRotation = Quaternion.identity;
                    outl.AddComponent<ClampColor>().targetRenderer = boxRenderer;

                    outl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    outl.transform.SetParent(box.transform);
                    outl.transform.localPosition = new Vector3(-0.5f, 0f, 0f);
                    Object.Destroy(outl.GetComponent<BoxCollider>());
                    outl.transform.localScale = new Vector3(thinTracers ? 0.025f : 0.1f, thinTracers ? 1.025f : 1.1f, 1f);
                    outl.transform.localRotation = Quaternion.identity;
                    outl.AddComponent<ClampColor>().targetRenderer = boxRenderer;

                    hollowBoxESP.Add(vrrig, box);
                }

                Color color = selfTagged ? vrrig.playerColor : vrrig.GetColor();
                if (fmt)
                    color = backgroundColor.GetCurrentColor();
                if (tt)
                    color.a = 0.5f;
                if (hoc)
                    box.layer = 19;

                box.GetComponent<Renderer>().material.color = color;

                bool playerTagged = vrrig.IsTagged();
                box.SetActive((selfTagged ? !playerTagged : playerTagged) || InfectedList().Count <= 0);

                box.transform.position = vrrig.transform.position;
                box.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
            }
        }

        public static void HollowHuntBoxESP()
        {
            if (!PhotonNetwork.InRoom || GorillaGameManager.instance.GameType() != GameModeType.HuntDown)
                return;

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;
            bool thinTracers = Buttons.GetIndex("Thin Tracers").enabled;

            List<VRRig> toRemove = new List<VRRig>();
            GorillaHuntManager hunt = (GorillaHuntManager)GorillaGameManager.instance;
            NetPlayer target = hunt.GetTargetOf(NetworkSystem.Instance.LocalPlayer);

            foreach (var box in hollowBoxESP.Where(box => !VRRigCache.ActiveRigs.Contains(box.Key)))
            {
                toRemove.Add(box.Key);
                Object.Destroy(box.Value);
            }

            foreach (VRRig rig in toRemove)
                hollowBoxESP.Remove(rig);

            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                if (!hollowBoxESP.TryGetValue(vrrig, out GameObject box))
                {
                    box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    box.transform.position = vrrig.transform.position;
                    Object.Destroy(box.GetComponent<BoxCollider>());
                    box.transform.localScale = new Vector3(0.5f, 0.5f, 0f);
                    box.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
                    Renderer boxRenderer = box.GetComponent<Renderer>();
                    boxRenderer.enabled = false;
                    boxRenderer.material.shader = GuiTextShader;

                    GameObject outl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    outl.transform.SetParent(box.transform);
                    outl.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                    Object.Destroy(outl.GetComponent<BoxCollider>());
                    outl.transform.localScale = new Vector3(1f, thinTracers ? 0.025f : 0.1f, 1f);
                    outl.transform.localRotation = Quaternion.identity;
                    outl.AddComponent<ClampColor>().targetRenderer = boxRenderer;

                    outl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    outl.transform.SetParent(box.transform);
                    outl.transform.localPosition = new Vector3(0f, -0.5f, 0f);
                    Object.Destroy(outl.GetComponent<BoxCollider>());
                    outl.transform.localScale = new Vector3(thinTracers ? 1.025f : 1.1f, thinTracers ? 0.025f : 0.1f, 1f);
                    outl.transform.localRotation = Quaternion.identity;
                    outl.AddComponent<ClampColor>().targetRenderer = boxRenderer;

                    outl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    outl.transform.SetParent(box.transform);
                    outl.transform.localPosition = new Vector3(0.5f, 0f, 0f);
                    Object.Destroy(outl.GetComponent<BoxCollider>());
                    outl.transform.localScale = new Vector3(thinTracers ? 0.025f : 0.1f, thinTracers ? 1.025f : 1.1f, 1f);
                    outl.transform.localRotation = Quaternion.identity;
                    outl.AddComponent<ClampColor>().targetRenderer = boxRenderer;

                    outl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    outl.transform.SetParent(box.transform);
                    outl.transform.localPosition = new Vector3(-0.5f, 0f, 0f);
                    Object.Destroy(outl.GetComponent<BoxCollider>());
                    outl.transform.localScale = new Vector3(thinTracers ? 0.025f : 0.1f, thinTracers ? 1.025f : 1.1f, 1f);
                    outl.transform.localRotation = Quaternion.identity;
                    outl.AddComponent<ClampColor>().targetRenderer = boxRenderer;

                    hollowBoxESP.Add(vrrig, box);
                }

                NetPlayer owner = GetPlayerFromVRRig(vrrig);
                NetPlayer theirTarget = hunt.GetTargetOf(owner);

                Color color = owner == target ? vrrig.GetColor() : theirTarget == NetworkSystem.Instance.LocalPlayer ? Color.red : Color.clear;
                if (fmt)
                    color = backgroundColor.GetCurrentColor();
                if (tt)
                    color.a = 0.5f;
                if (hoc)
                    box.layer = 19;

                box.GetComponent<Renderer>().material.color = color;
                box.SetActive(owner == target || theirTarget == NetworkSystem.Instance.LocalPlayer);

                box.transform.position = vrrig.transform.position;
                box.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
            }
        }

        public static void DisableHollowBoxESP()
        {
            foreach (KeyValuePair<VRRig, GameObject> box in hollowBoxESP)
                Object.Destroy(box.Value);

            hollowBoxESP.Clear();
        }

        private static readonly Dictionary<VRRig, TrailRenderer> breadcrumbs = new Dictionary<VRRig, TrailRenderer>();
        public static void CasualBreadcrumbs()
        {
            List<VRRig> toRemove = new List<VRRig>();

            foreach (var lines in breadcrumbs.Where(lines => !VRRigCache.ActiveRigs.Contains(lines.Key)))
            {
                toRemove.Add(lines.Key);
                Object.Destroy(lines.Value);
            }

            foreach (VRRig rig in toRemove)
                breadcrumbs.Remove(rig);

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;
            bool thinTracers = Buttons.GetIndex("Thin Tracers").enabled;
            bool shortBreadcrumbs = Buttons.GetIndex("Short Breadcrumbs").enabled;

            foreach (var rig in VRRigCache.ActiveRigs.Where(rig => !rig.isLocal))
            {
                if (!breadcrumbs.TryGetValue(rig, out TrailRenderer trail))
                {
                    trail = rig.head.rigTarget.gameObject.GetOrAddComponent<TrailRenderer>();

                    trail.minVertexDistance = 0.05f;

                    if (smoothLines)
                    {
                        trail.numCapVertices = 10;
                        trail.numCornerVertices = 5;
                    }

                    trail.material.shader = GuiTextShader;
                    trail.time = shortBreadcrumbs ? 1f : 10f;

                    breadcrumbs.Add(rig, trail);
                }

                trail.startWidth = thinTracers ? 0.0075f : 0.025f;
                trail.endWidth = thinTracers ? 0.0075f : 0.025f;

                if (hoc)
                    trail.gameObject.layer = 19;

                Color color = rig.GetColor();

                if (fmt)
                    color = backgroundColor.GetCurrentColor();
                if (tt)
                    color = new Color(color.r, color.g, color.b, 0.5f);

                trail.startColor = color;
                trail.endColor = color;
            }
        }

        public static void InfectionBreadcrumbs()
        {
            List<VRRig> toRemove = new List<VRRig>();

            foreach (var lines in breadcrumbs.Where(lines => !VRRigCache.ActiveRigs.Contains(lines.Key)))
            {
                toRemove.Add(lines.Key);
                Object.Destroy(lines.Value);
            }

            foreach (VRRig rig in toRemove)
                breadcrumbs.Remove(rig);

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;
            bool thinTracers = Buttons.GetIndex("Thin Tracers").enabled;
            bool shortBreadcrumbs = Buttons.GetIndex("Short Breadcrumbs").enabled;
            bool selfTagged = VRRig.LocalRig.IsTagged();

            foreach (var rig in VRRigCache.ActiveRigs.Where(rig => !rig.isLocal))
            {
                if (!breadcrumbs.TryGetValue(rig, out TrailRenderer trail))
                {
                    trail = rig.head.rigTarget.gameObject.GetOrAddComponent<TrailRenderer>();

                    trail.minVertexDistance = 0.05f;

                    if (smoothLines)
                    {
                        trail.numCapVertices = 10;
                        trail.numCornerVertices = 5;
                    }

                    trail.material.shader = GuiTextShader;
                    trail.time = shortBreadcrumbs ? 1f : 10f;

                    breadcrumbs.Add(rig, trail);
                }

                trail.startWidth = thinTracers ? 0.0075f : 0.025f;
                trail.endWidth = thinTracers ? 0.0075f : 0.025f;

                bool playerTagged = rig.IsTagged();
                Color color = selfTagged ? rig.playerColor : rig.GetColor();

                if (fmt)
                    color = backgroundColor.GetCurrentColor();
                if (tt)
                    color.a = 0.5f;
                if (hoc)
                    trail.gameObject.layer = 19;

                trail.startColor = color;
                trail.endColor = color;

                trail.enabled = (selfTagged ? !playerTagged : playerTagged) || InfectedList().Count <= 0;
            }
        }

        public static void HuntBreadcrumbs()
        {
            if (!PhotonNetwork.InRoom || GorillaGameManager.instance.GameType() != GameModeType.HuntDown)
                return;

            List<VRRig> toRemove = new List<VRRig>();

            foreach (var lines in breadcrumbs.Where(lines => !VRRigCache.ActiveRigs.Contains(lines.Key)))
            {
                toRemove.Add(lines.Key);
                Object.Destroy(lines.Value);
            }

            foreach (VRRig rig in toRemove)
                breadcrumbs.Remove(rig);

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;
            bool thinTracers = Buttons.GetIndex("Thin Tracers").enabled;
            bool shortBreadcrumbs = Buttons.GetIndex("Short Breadcrumbs").enabled;

            GorillaHuntManager hunt = (GorillaHuntManager)GorillaGameManager.instance;
            NetPlayer target = hunt.GetTargetOf(NetworkSystem.Instance.LocalPlayer);

            foreach (var rig in VRRigCache.ActiveRigs.Where(rig => !rig.isLocal))
            {
                if (!breadcrumbs.TryGetValue(rig, out TrailRenderer trail))
                {
                    trail = rig.head.rigTarget.gameObject.GetOrAddComponent<TrailRenderer>();

                    trail.minVertexDistance = 0.05f;

                    if (smoothLines)
                    {
                        trail.numCapVertices = 10;
                        trail.numCornerVertices = 5;
                    }

                    trail.material.shader = GuiTextShader;
                    trail.time = shortBreadcrumbs ? 1f : 10f;

                    breadcrumbs.Add(rig, trail);
                }

                trail.startWidth = thinTracers ? 0.0075f : 0.025f;
                trail.endWidth = thinTracers ? 0.0075f : 0.025f;

                NetPlayer owner = GetPlayerFromVRRig(rig);
                NetPlayer theirTarget = hunt.GetTargetOf(owner);

                Color color = owner == target ? rig.GetColor() : theirTarget == NetworkSystem.Instance.LocalPlayer ? Color.red : Color.clear;

                if (fmt)
                    color = backgroundColor.GetCurrentColor();
                if (tt)
                    color.a = 0.5f;
                if (hoc)
                    trail.gameObject.layer = 19;

                trail.startColor = color;
                trail.endColor = color;

                trail.enabled = owner == target || theirTarget == NetworkSystem.Instance.LocalPlayer;
            }
        }

        public static void DisableBreadcrumbs()
        {
            foreach (KeyValuePair<VRRig, TrailRenderer> pred in breadcrumbs)
                Object.Destroy(pred.Value);

            breadcrumbs.Clear();
        }

        // Thanks DrPerky for rewriting visual mods <@427495360517111809>
        public static bool DoPerformanceCheck()
        {
            if (PerformanceVisuals)
            {
                if (Time.time < PerformanceVisualDelay)
                {
                    if (Time.frameCount != DelayChangeStep)
                        return true;
                }
                else
                {
                    PerformanceVisualDelay = Time.time + PerformanceModeStep;
                    DelayChangeStep = Time.frameCount;
                }
            }

            return false;
        }

        static GameObject LeftSphere;
        static GameObject RightSphere;
        public static void ShowButtonColliders()
        {
            if (LeftSphere == null || RightSphere == null)
            {
                if (LeftSphere == null)
                {
                    LeftSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(LeftSphere.GetComponent<SphereCollider>());

                    LeftSphere.transform.parent = GorillaTagger.Instance.leftHandTransform;
                    LeftSphere.transform.localScale = new Vector3(0.01f, 0.01f, 0.01f);
                }

                if (RightSphere == null)
                {
                    RightSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(RightSphere.GetComponent<SphereCollider>());

                    RightSphere.transform.parent = GorillaTagger.Instance.leftHandTransform;
                    RightSphere.transform.localScale = new Vector3(0.01f, 0.01f, 0.01f);
                }
            }

            LeftSphere.GetComponent<Renderer>().material.color = backgroundColor.GetCurrentColor();
            LeftSphere.transform.localPosition = pointerOffset;

            RightSphere.GetComponent<Renderer>().material.color = backgroundColor.GetCurrentColor();
            RightSphere.transform.localPosition = pointerOffset;
        }

        public static void HideButtonColliders()
        {
            Object.Destroy(LeftSphere);
            Object.Destroy(RightSphere);

            LeftSphere = null;
            RightSphere = null;
        }

        private static readonly Dictionary<VRRig, GameObject> miniProfiles = new Dictionary<VRRig, GameObject>();

        public static void MiniprofileESP()
        {
            List<KeyValuePair<VRRig, GameObject>> cardsCopy = miniProfiles.ToList();
            foreach (var card in cardsCopy.Where(c => !VRRigCache.ActiveRigs.Contains(c.Key)))
            {
                Object.Destroy(card.Value);
                miniProfiles.Remove(card.Key);
            }

            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!miniProfiles.ContainsKey(vrrig))
                        {
                            GameObject cardObj = new GameObject("iiMenu_MiniprofileESP");
                            if (hoc)
                                cardObj.layer = 19;

                            GameObject textObj = new GameObject("CardText");
                            textObj.transform.SetParent(cardObj.transform, false);
                            TextMeshPro tmp = textObj.AddComponent<TextMeshPro>();
                            RectTransform rt = textObj.GetComponent<RectTransform>();
                            rt.sizeDelta = new Vector2(1.2f, 0.6f);
                            rt.pivot = new Vector2(0f, 0.5f);
                            rt.localPosition = Vector3.zero;
                            tmp.fontSize = 1.75f;
                            tmp.alignment = TextAlignmentOptions.MidlineLeft;
                            tmp.richText = true;
                            tmp.textWrappingMode = TextWrappingModes.NoWrap;

                            miniProfiles.Add(vrrig, cardObj);
                        }

                        GameObject card = miniProfiles[vrrig];
                        if (card != null)
                        {
                            Transform bgTr = card.transform.Find("Background");
                            if (bgTr != null)
                                Object.Destroy(bgTr.gameObject);
                            Transform borderTr = card.transform.Find("Border");
                            if (borderTr != null)
                                Object.Destroy(borderTr.gameObject);

                            Transform headTr = (vrrig.headMesh != null) ? vrrig.headMesh.transform : vrrig.transform;
                            if (vrrig.isLocal && GorillaTagger.Instance != null && GorillaTagger.Instance.headCollider != null)
                                headTr = GorillaTagger.Instance.headCollider.transform;

                            Vector3 headPos = headTr.position;
                            Vector3 camPos = (iiMenu.Menu.Main.MainCam != null) ? iiMenu.Menu.Main.MainCam.transform.position : headPos;
                            Vector3 toCam = camPos - headPos;
                            toCam.y = 0f;
                            Vector3 cardRight = toCam.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, toCam.normalized) : headTr.right;

                            float scale = 0.35f * vrrig.scaleFactor;
                            card.transform.localScale = new Vector3(scale, scale, scale);
                            card.transform.position = headPos + Vector3.up * 0.10f + cardRight * (0.35f * vrrig.scaleFactor);

                            if (iiMenu.Menu.Main.MainCam != null)
                            {
                                card.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                                card.transform.Rotate(0f, 180f, 0f);
                            }

                            try
                            {
                                if (NameTagOptimize())
                                {
                                    Transform textTr = card.transform.Find("CardText");
                                    if (textTr != null)
                                    {
                                        TextMeshPro tmp = textTr.GetComponent<TextMeshPro>();
                                        if (tmp != null)
                                        {
                                            RectTransform rt = textTr.GetComponent<RectTransform>();
                                            if (rt != null)
                                            {
                                                rt.sizeDelta = new Vector2(1.2f, 0.6f);
                                                rt.pivot = new Vector2(0f, 0.5f);
                                                rt.localPosition = Vector3.zero;
                                            }

                                            var player = GetPlayerFromVRRig(vrrig);
                                            string name = player != null && !string.IsNullOrEmpty(player.NickName) ? player.NickName : GetPlayerName(vrrig);
                                            string colorHex = ColorUtility.ToHtmlStringRGB(vrrig.GetColor());

                                            List<string> cosmeticsList = new List<string>();
                                            if (vrrig.cosmeticSet.items != null)
                                            {
                                                foreach (var c in vrrig.cosmeticSet.items)
                                                {
                                                    if (!c.isNullItem && !string.IsNullOrEmpty(c.itemName))
                                                    {
                                                        string label = c.itemName;
                                                        string withDot = label.EndsWith(".") ? label : label + ".";
                                                        if (specialCosmetics.TryGetValue(withDot, out string specialLabel))
                                                        {
                                                            if (!vrrig.IsCosmeticOwned(withDot))
                                                                continue;
                                                            label = $"<color=yellow>{specialLabel}</color>";
                                                        }
                                                        else if (!string.IsNullOrEmpty(c.displayName))
                                                            label = c.displayName;
                                                        cosmeticsList.Add(label);
                                                    }
                                                }
                                            }

                                            if (cosmeticsList.Count == 0)
                                            {
                                                var parsed = CosmeticsUtilities.ParseCosmeticsString(vrrig.OwnedCosmeticsString());
                                                foreach (string p in parsed.Take(3))
                                                {
                                                    string withDot = p.EndsWith(".") ? p : p + ".";
                                                    if (specialCosmetics.TryGetValue(withDot, out string specialLabel))
                                                        cosmeticsList.Add($"<color=yellow>{specialLabel}</color>");
                                                    else
                                                        cosmeticsList.Add(p);
                                                }
                                            }

                                            string cosmeticsText = cosmeticsList.Count > 0 ? string.Join(", ", cosmeticsList.Take(3)) : "None";
                                            bool isTagged = vrrig.IsTagged() || vrrig.setMatIndex == 1 || vrrig.setMatIndex == 2 || (vrrig.mainSkin != null && vrrig.mainSkin.material != null && (vrrig.mainSkin.material.name.Contains("fected") || vrrig.mainSkin.material.name.Contains("lava")));
                                            string statusText = isTagged ? "<color=red>TAGGED</color>" : "<color=#00FF88>CASUAL</color>";

                                            string cardContent = $"<color=#{colorHex}><b>{CleanPlayerName(name)}</b></color>\n" +
                                                                 $"<color=grey>Plat:</color> {GetPrettyPlatform(vrrig)}\n" +
                                                                 $"<color=grey>Ping:</color> {GetPrettyPing(vrrig)} <color=grey>FPS:</color> {GetPrettyFPS(vrrig)}\n" +
                                                                 $"<color=grey>Status:</color> {statusText}\n" +
                                                                 $"<color=grey>Items:</color> <color=#DDDDDD>{cosmeticsText}</color>";

                                            tmp.SafeSetText(cardContent);
                                            tmp.SafeSetFontStyle(activeFontStyle);
                                            tmp.SafeSetFont(activeFont);

                                            if (nameTagChams)
                                                tmp.Chams();
                                        }
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }
        }

        public static void DisableMiniprofileESP()
        {
            foreach (KeyValuePair<VRRig, GameObject> card in miniProfiles)
                Object.Destroy(card.Value);

            miniProfiles.Clear();
        }

        private static readonly Dictionary<VRRig, SkinnedOutlineRenderer> outlineRenderers = new Dictionary<VRRig, SkinnedOutlineRenderer>();
        private static readonly List<VRRig> outlineRemoveBuffer = new List<VRRig>();

        private static void UpdateOutlineTargets(Func<VRRig, Color?> colorSelector)
        {
            outlineRemoveBuffer.Clear();
            foreach (KeyValuePair<VRRig, SkinnedOutlineRenderer> kv in outlineRenderers)
            {
                VRRig rig = kv.Key;
                if (rig == null || !VRRigCache.ActiveRigs.Contains(rig) || kv.Value == null)
                {
                    if (kv.Value != null)
                        Object.Destroy(kv.Value);
                    outlineRemoveBuffer.Add(rig);
                }
            }

            for (int i = 0; i < outlineRemoveBuffer.Count; i++)
                outlineRenderers.Remove(outlineRemoveBuffer[i]);

            bool fmt = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool trans = Buttons.GetIndex("Transparent Theme").enabled;

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (vrrig == null || vrrig.isLocal || vrrig.mainSkin == null)
                    continue;

                Color? selected = colorSelector(vrrig);
                if (!selected.HasValue)
                {
                    if (outlineRenderers.TryGetValue(vrrig, out SkinnedOutlineRenderer existing))
                    {
                        if (existing != null)
                            Object.Destroy(existing);
                        outlineRenderers.Remove(vrrig);
                    }
                    continue;
                }

                if (!outlineRenderers.TryGetValue(vrrig, out SkinnedOutlineRenderer outline) || outline == null)
                {
                    outline = vrrig.mainSkin.AddComponent<SkinnedOutlineRenderer>();
                    outlineRenderers[vrrig] = outline;
                }

                Color c = fmt ? backgroundColor.GetCurrentColor() : selected.Value;
                outline.SetStyle(c, hoc, trans);
            }
        }

        public static void OutlineESP() =>
            UpdateOutlineTargets(vrrig => vrrig.playerColor);

        public static void InfectionOutlineESP()
        {
            bool anyTagged = false;
            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (rig != null && rig.IsTagged())
                {
                    anyTagged = true;
                    break;
                }
            }

            bool selfTagged = VRRig.LocalRig.IsTagged();
            UpdateOutlineTargets(vrrig =>
            {
                if (!anyTagged)
                    return vrrig.playerColor;

                bool targetTagged = vrrig.IsTagged();
                if (selfTagged ? targetTagged : !targetTagged)
                    return null;

                return selfTagged ? vrrig.playerColor : vrrig.GetColor();
            });
        }

        public static void HuntOutlineESP()
        {
            if (!PhotonNetwork.InRoom || GorillaGameManager.instance == null || GorillaGameManager.instance.GameType() != GameModeType.HuntDown)
            {
                DisableOutlineESP();
                return;
            }

            GorillaHuntManager hunt = (GorillaHuntManager)GorillaGameManager.instance;
            NetPlayer target = hunt.GetTargetOf(NetworkSystem.Instance.LocalPlayer);
            UpdateOutlineTargets(vrrig =>
            {
                NetPlayer owner = GetPlayerFromVRRig(vrrig);
                if (owner == null)
                    return null;

                if (owner == target)
                    return vrrig.GetColor();

                if (hunt.GetTargetOf(owner) == NetworkSystem.Instance.LocalPlayer)
                    return Color.red;

                return null;
            });
        }

        public static void DisableOutlineESP()
        {
            foreach (KeyValuePair<VRRig, SkinnedOutlineRenderer> kv in outlineRenderers)
                if (kv.Value != null)
                    Object.Destroy(kv.Value);

            outlineRenderers.Clear();
        }

        public static class OutlineInfoESP
        {
            sealed class Entry
            {
                public readonly OutlineInfoView View = new OutlineInfoView();
                public float NextData;
                public bool Visible;
            }

            static readonly Dictionary<VRRig, Entry> Players = new Dictionary<VRRig, Entry>();
            static readonly List<VRRig> Departed = new List<VRRig>();
            static readonly Plane[] Frustum = new Plane[6];
            static AssetBundle bundle;
            static Shader stroke;
            internal static Shader SkinnedStroke;
            static bool attempted;

            internal static Shader Stroke()
            {
                if (attempted) return stroke;
                attempted = true;
                try
                {
                    using var stream = typeof(Visuals).Assembly.GetManifestResourceStream("iiMenu.Resources.Bundles.outlineinfo.bundle");
                    using var reader = new System.IO.BinaryReader(stream);
                    bundle = AssetBundle.LoadFromMemory(reader.ReadBytes(checked((int)stream.Length)));
                    if (bundle) stroke = bundle.LoadAsset<Shader>("OutlineInfo");
                    if (bundle) SkinnedStroke = bundle.LoadAsset<Shader>("SkinnedStroke");
                    if (!stroke || !stroke.isSupported) stroke = null;
                }
                catch (Exception ex)
                {
                    LogManager.LogError(ex.Message);
                }
                return stroke;
            }

            static string Clean(string value)
            {
                string text = (value ?? "").Replace("\n", "").Replace("\r", "").Trim().ToUpperInvariant();
                return text.Length > 12 ? text.Substring(0, 12) : text;
            }

            static void UpdateData(VRRig rig, Entry entry)
            {
                var player = rig.GetPlayer();
                string platform = player?.Platform?.ToLowerInvariant();
                string badges = "";
                if (platform == "steam" || platform == "pc") badges = "<color=#CA82FF>[pc]</color>";
                else if (platform == "oculus" || platform == "meta" || platform == "quest" || platform == "standalone")
                    badges = "<color=#49DDFB>[oculus]</color>";
                if (rig.IsCosmeticOwned("LBAAK.")) badges += " <color=#A6F546>[stick]</color>";
                if (rig.IsCosmeticOwned("LBAAD.")) badges += " <color=#A6F546>[admin]</color>";
                string nickname = Clean(player?.SanitizedNickName ?? player?.NickName ?? rig.playerNameVisible);
                entry.View.Data(nickname, player?.UserId, badges.Trim());
            }

            public static void Tick()
            {
                var camera = Main.MainCam;
                var rigs = VRRigCache.ActiveRigs;
                if (!camera || !PhotonNetwork.InRoom || rigs == null || rigs.Count == 0)
                {
                    if (Players.Count != 0) Disable();
                    return;
                }

                foreach (var pair in Players)
                    if (!pair.Key || !pair.Value.View.Root || !pair.Key.isActiveAndEnabled || pair.Key.IsLocal() || !rigs.Contains(pair.Key))
                        Departed.Add(pair.Key);
                foreach (var rig in Departed)
                {
                    Players[rig].View.Release();
                    Players.Remove(rig);
                }
                Departed.Clear();

                var eye = camera.transform;
                GeometryUtility.CalculateFrustumPlanes(camera, Frustum);
                float now = Time.unscaledTime;
                int layer = Buttons.GetIndex("Hidden on Camera").enabled ? 19 : 0;
                foreach (var rig in rigs)
                {
                    if (!rig || rig.IsLocal() || !rig.isActiveAndEnabled) continue;
                    Players.TryGetValue(rig, out var entry);
                    var pos = rig.transform.position;
                    var head = rig.headMesh ? rig.headMesh.transform.position : pos;
                    Vector3 delta = head - eye.position;
                    float depth = Vector3.Dot(delta, eye.forward);
                    float scale = Mathf.Max(.1f, rig.scaleFactor);
                    float radius = 1.25f * scale + .18f * Mathf.Max(depth, 0f);
                    if (!GeometryUtility.TestPlanesAABB(Frustum, new Bounds(pos, Vector3.one * (2f * radius))))
                    {
                        if (entry != null && entry.Visible)
                        {
                            entry.View.Hide();
                            entry.Visible = false;
                        }
                        continue;
                    }

                    if (entry == null) Players.Add(rig, entry = new Entry());
                    if (!entry.Visible || now >= entry.NextData)
                    {
                        UpdateData(rig, entry);
                        entry.NextData = now + .35f;
                    }

                    float top = Mathf.Clamp(Vector3.Dot(head - pos, eye.up) + .2f * scale, .37f * scale, .72f * scale);
                    bool focused = Mathf.Max(Vector3.Dot(delta.normalized, eye.forward),
                        Vector3.Dot((pos - eye.position).normalized, eye.forward)) > .99027f;
                    entry.View.Draw(rig, pos + eye.up * top, eye.rotation, Mathf.Max(.68f * scale, depth * .085f), focused, layer);
                    entry.Visible = true;
                }
            }

            public static void Disable()
            {
                foreach (var entry in Players.Values) entry.View.Release();
                Players.Clear();
                Departed.Clear();
            }

            internal static void Release()
            {
                Disable();
                if (bundle) bundle.Unload(true);
                bundle = null;
                SkinnedStroke = null;
                stroke = null;
                attempted = false;
            }
        }

        public sealed class OutlineInfoView
        {
            public readonly Transform Root = new GameObject("Outline Info ESP").transform;
            readonly TextMeshPro playerId, name, tags;
            Visuals.SkinnedOutlineRenderer outline;
            float zoom = 1f;

            public OutlineInfoView()
            {
                playerId = Label(.46f, .65f, true);
                playerId.fontSizeMin = .15f;
                name = Label(.285f, 1.22f, true);
                tags = Label(.095f, .65f, false);
            }

            TextMeshPro Label(float height, float size, bool gradient)
            {
                var label = new GameObject("Label").AddComponent<TextMeshPro>();
                label.transform.SetParent(Root, false);
                label.transform.localPosition = Vector3.up * height;
                label.rectTransform.sizeDelta = new Vector2(1.55f, .2f);
                label.font = Main.Minecraft ? Main.Minecraft : Main.activeFont;
                label.isOverlay = true;
                label.Chams();
                label.fontMaterial.renderQueue = 4100;
                label.fontStyle = FontStyles.Bold;
                label.characterSpacing = 5;
                label.alignment = TextAlignmentOptions.Center;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.enableAutoSizing = true;
                label.fontSizeMin = .35f;
                label.fontSizeMax = size;
                label.richText = !gradient;
                label.enableVertexGradient = gradient;
                label.colorGradient = new VertexGradient(new Color(.4f, .61f, 1), new Color(.5f, .86f, 1), Color.white, Color.white);
                return label;
            }

            public void Data(string nickname, string userId, string badges)
            {
                name.text = nickname;
                playerId.text = string.IsNullOrEmpty(userId) ? "" : "[" + userId + "]";
                tags.text = badges;
            }

            public void Draw(VRRig rig, Vector3 anchor, Quaternion rotation, float size, bool focused, int layer)
            {
                if (!outline && rig.mainSkin && rig.mainSkin.gameObject.activeInHierarchy)
                    outline = rig.mainSkin.gameObject.AddComponent<Visuals.SkinnedOutlineRenderer>();
                if (outline) outline.ShowPlayerInfo(true, layer);
                Root.gameObject.layer = name.gameObject.layer = playerId.gameObject.layer = tags.gameObject.layer = layer;
                zoom = Mathf.MoveTowards(zoom, focused ? 1.16f : 1f, Time.unscaledDeltaTime * 2);
                Root.SetPositionAndRotation(anchor, rotation);
                Root.localScale = Vector3.one * (size * zoom);
                Root.gameObject.SetActive(true);
            }

            public void Hide()
            {
                if (Root) Root.gameObject.SetActive(false);
                if (outline) outline.ShowPlayerInfo(false, 0);
                zoom = 1;
            }

            public void Release()
            {
                Hide();
                if (outline) Object.Destroy(outline);
                if (Root) Object.Destroy(Root.gameObject);
            }
        }

        public class SkinnedOutlineRenderer : MonoBehaviour
        {
            private struct OutlineEdge
            {
                public int v0;
                public int v1;
                public int tri0;
                public int tri1;
            }

            private class OutlineTopology
            {
                public OutlineEdge[] edges;
                public int[] triV0;
                public int[] triV1;
                public int[] triV2;
                public int triCount;
            }

            private static readonly Dictionary<Mesh, OutlineTopology> topologyCache = new Dictionary<Mesh, OutlineTopology>();

            private SkinnedMeshRenderer skinnedMeshRenderer;
            private Mesh bakedMesh;
            private Mesh outerMesh;
            private Mesh innerMesh;
            private GameObject outerObj;
            private GameObject innerObj;
            private MeshRenderer outerRenderer;
            private MeshRenderer innerRenderer;
            private Camera cachedCam;

            private readonly List<Vector3> bakedVertices = new List<Vector3>();
            private readonly List<Vector3> outerVerts = new List<Vector3>();
            private readonly List<int> outerTris = new List<int>();
            private readonly List<Vector3> innerVerts = new List<Vector3>();
            private readonly List<int> innerTris = new List<int>();
            private List<Vector3> strokeUV;
            private bool infoStyle;
            private static readonly int HeightId = Shader.PropertyToID("_Height");
            private static readonly HashSet<int> usedQueues = new HashSet<int>();
            private SkinnedMeshRenderer shell;
            private Material[] passes;
            private int queue;

            private bool CreateShell()
            {
                var source = skinnedMeshRenderer;
                if (!source || !source.sharedMesh || source.sharedMesh.subMeshCount != 1 ||
                    !source.sharedMesh.HasVertexAttribute(VertexAttribute.Normal) ||
                    SystemInfo.graphicsShaderLevel < 30) return false;
                OutlineInfoESP.Stroke();
                var shader = OutlineInfoESP.SkinnedStroke;
                if (!shader || !shader.isSupported) return false;
                queue = 3600;
                while (usedQueues.Contains(queue)) queue += 4;
                if (queue >= 3996) return false;
                usedQueues.Add(queue);
                shell = new GameObject("Outline shell").AddComponent<SkinnedMeshRenderer>();
                shell.transform.SetParent(transform, false);
                shell.sharedMesh = source.sharedMesh;
                shell.bones = source.bones;
                shell.rootBone = source.rootBone;
                shell.localBounds = source.localBounds;
                shell.quality = source.quality;
                shell.shadowCastingMode = ShadowCastingMode.Off;
                shell.receiveShadows = false;
                shell.lightProbeUsage = LightProbeUsage.Off;
                shell.reflectionProbeUsage = ReflectionProbeUsage.Off;
                shell.allowOcclusionWhenDynamic = false;
                shell.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                passes = new Material[4];
                for (int i = 0; i < passes.Length; i++)
                {
                    var pass = passes[i] = new Material(shader) { renderQueue = queue + i };
                    bool draw = i == 1 || i == 2;
                    pass.SetInt("_Write", draw ? 15 : 0);
                    pass.SetInt("_Compare", (int)(draw ? CompareFunction.NotEqual : CompareFunction.Always));
                    pass.SetInt("_Op", (int)(draw ? StencilOp.Keep : i == 0 ? StencilOp.Replace : StencilOp.Zero));
                    pass.SetFloat("_Width", i == 1 ? 3.5f : i == 2 ? 2.5f : 0);
                }
                shell.sharedMaterials = passes;
                return true;
            }

            private void ShellColors(Color top, Color bottom, float opacity)
            {
                for (int i = 1; i <= 2; i++)
                {
                    top.a = bottom.a = opacity * (i == 1 ? .32f : 1f);
                    passes[i].SetColor("_Top", top);
                    passes[i].SetColor("_Bottom", bottom);
                }
            }

            internal void ShowPlayerInfo(bool visible, int layer)
            {
                if (shell)
                {
                    if (!infoStyle) ShellColors(new Color(.235f,.53f,1), new Color(.76f,.965f,1), 1f);
                    infoStyle = true;
                    shell.gameObject.layer = layer;
                    shell.enabled = enabled = visible;
                    return;
                }
                if (!infoStyle)
                {
                    infoStyle = true;
                    var shader = OutlineInfoESP.Stroke();
                    if (shader)
                    {
                        strokeUV = new List<Vector3>();
                        innerRenderer.sharedMaterial.shader = shader;
                        innerRenderer.sharedMaterial.renderQueue = 4000;
                    }
                    else
                    {
                        innerRenderer.sharedMaterial.color = new Color(.55f, .8f, 1f);
                        outerRenderer.sharedMaterial.color = new Color(.22f, .55f, 1f, .18f);
                    }
                }
                enabled = innerRenderer.enabled = visible;
                outerRenderer.enabled = visible && strokeUV == null;
                outerObj.layer = innerObj.layer = layer;
            }
            private bool[] triFacing = Array.Empty<bool>();

            private static OutlineTopology GetOutlineTopology(Mesh mesh)
            {
                if (mesh == null)
                    return null;

                if (topologyCache.TryGetValue(mesh, out OutlineTopology cached))
                    return cached;

                Vector3[] verts = mesh.vertices;
                if (verts == null || verts.Length == 0)
                    return null;

                float invCell = 2000f / Mathf.Max(0.01f, mesh.bounds.size.magnitude);
                Dictionary<Vector3Int, int> weldedMap = new Dictionary<Vector3Int, int>(verts.Length);
                int[] weldedId = new int[verts.Length];
                int nextWelded = 0;

                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 v = verts[i];
                    Vector3Int key = new Vector3Int(Mathf.RoundToInt(v.x * invCell), Mathf.RoundToInt(v.y * invCell), Mathf.RoundToInt(v.z * invCell));
                    if (!weldedMap.TryGetValue(key, out int id))
                    {
                        id = nextWelded++;
                        weldedMap[key] = id;
                    }
                    weldedId[i] = id;
                }

                List<int> allTris = new List<int>();
                for (int s = 0; s < mesh.subMeshCount; s++)
                    allTris.AddRange(mesh.GetTriangles(s));

                int rawTriCount = allTris.Count / 3;
                List<int> v0List = new List<int>(rawTriCount);
                List<int> v1List = new List<int>(rawTriCount);
                List<int> v2List = new List<int>(rawTriCount);
                Dictionary<long, int> edgeLookup = new Dictionary<long, int>(rawTriCount * 2);
                List<OutlineEdge> edgeList = new List<OutlineEdge>(rawTriCount * 2);

                for (int i = 0; i + 2 < allTris.Count; i += 3)
                {
                    int i0 = allTris[i];
                    int i1 = allTris[i + 1];
                    int i2 = allTris[i + 2];
                    int w0 = weldedId[i0];
                    int w1 = weldedId[i1];
                    int w2 = weldedId[i2];
                    if (w0 == w1 || w1 == w2 || w2 == w0)
                        continue;

                    int triIdx = v0List.Count;
                    v0List.Add(i0);
                    v1List.Add(i1);
                    v2List.Add(i2);

                    RegisterEdge(edgeLookup, edgeList, i0, i1, w0, w1, triIdx);
                    RegisterEdge(edgeLookup, edgeList, i1, i2, w1, w2, triIdx);
                    RegisterEdge(edgeLookup, edgeList, i2, i0, w2, w0, triIdx);
                }

                OutlineTopology topo = new OutlineTopology
                {
                    edges = edgeList.ToArray(),
                    triV0 = v0List.ToArray(),
                    triV1 = v1List.ToArray(),
                    triV2 = v2List.ToArray(),
                    triCount = v0List.Count
                };
                topologyCache[mesh] = topo;
                return topo;
            }

            private static void RegisterEdge(Dictionary<long, int> edgeLookup, List<OutlineEdge> edgeList, int origA, int origB, int wa, int wb, int triIdx)
            {
                int lo = wa < wb ? wa : wb;
                int hi = wa < wb ? wb : wa;
                long key = ((long)lo << 32) | (uint)hi;
                if (!edgeLookup.TryGetValue(key, out int existingIdx))
                {
                    edgeLookup[key] = edgeList.Count;
                    edgeList.Add(new OutlineEdge { v0 = origA, v1 = origB, tri0 = triIdx, tri1 = -1 });
                }
                else if (edgeList[existingIdx].tri1 < 0)
                {
                    OutlineEdge e = edgeList[existingIdx];
                    e.tri1 = triIdx;
                    edgeList[existingIdx] = e;
                }
            }

            void Awake()
            {
                skinnedMeshRenderer = GetComponent<SkinnedMeshRenderer>();
                if (CreateShell()) return;

                outerObj = new GameObject("iiMenu_OutlineOuter");
                outerObj.transform.SetParent(transform, false);
                outerRenderer = outerObj.AddComponent<MeshRenderer>();
                outerRenderer.material = new Material(GuiTextShader) { color = new Color(0f, 1f, 0f, 0.5f), renderQueue = 3999 };
                outerMesh = new Mesh();
                outerMesh.MarkDynamic();
                outerObj.AddComponent<MeshFilter>().sharedMesh = outerMesh;

                innerObj = new GameObject("iiMenu_OutlineInner");
                innerObj.transform.SetParent(transform, false);
                innerRenderer = innerObj.AddComponent<MeshRenderer>();
                innerRenderer.material = new Material(GuiTextShader) { color = Color.white, renderQueue = 4000 };
                innerMesh = new Mesh();
                innerMesh.MarkDynamic();
                innerObj.AddComponent<MeshFilter>().sharedMesh = innerMesh;

                bakedMesh = new Mesh();
            }

            public void SetStyle(Color color, bool hideOnCamera, bool transparent)
            {
                int layer = hideOnCamera ? 19 : 0;
                if (shell)
                {
                    shell.gameObject.layer = layer;
                    ShellColors(color, Color.Lerp(color, Color.white, .55f), transparent ? .55f : 1f);
                    return;
                }
                if (outerObj != null)
                    outerObj.layer = layer;
                if (innerObj != null)
                    innerObj.layer = layer;

                if (outerRenderer != null && outerRenderer.material != null)
                    outerRenderer.material.color = new Color(color.r, color.g, color.b, transparent ? 0.25f : 0.5f);

                if (innerRenderer != null && innerRenderer.material != null)
                {
                    Color innerColor = Color.Lerp(color, Color.white, 0.55f);
                    innerColor.a = transparent ? 0.55f : 1f;
                    innerRenderer.material.color = innerColor;
                }
            }

            private static void AddQuad(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 dir, Vector3 side, float halfW, float extension = .45f)
            {
                Vector3 cap = dir * (halfW * extension);
                Vector3 extA = a - cap;
                Vector3 extB = b + cap;
                Vector3 offset = side * halfW;

                int idx = verts.Count;
                verts.Add(extA - offset);
                verts.Add(extA + offset);
                verts.Add(extB + offset);
                verts.Add(extB - offset);

                tris.Add(idx);
                tris.Add(idx + 1);
                tris.Add(idx + 2);
                tris.Add(idx);
                tris.Add(idx + 2);
                tris.Add(idx + 3);
            }

            void LateUpdate()
            {
                if (skinnedMeshRenderer == null || skinnedMeshRenderer.sharedMesh == null)
                    return;

                if (cachedCam == null || !cachedCam.isActiveAndEnabled)
                {
                    cachedCam = GorillaTagger.Instance != null && GorillaTagger.Instance.mainCamera != null ? GorillaTagger.Instance.mainCamera.GetComponent<Camera>() : null;
                    if (cachedCam == null)
                        cachedCam = Camera.main;
                }
                if (cachedCam == null)
                    return;

                Camera cam = cachedCam;
                if (shell)
                {
                    if (shell.sharedMesh != skinnedMeshRenderer.sharedMesh)
                    {
                        shell.sharedMesh = skinnedMeshRenderer.sharedMesh;
                        shell.bones = skinnedMeshRenderer.bones;
                        shell.rootBone = skinnedMeshRenderer.rootBone;
                        shell.localBounds = skinnedMeshRenderer.localBounds;
                    }
                    for (int i = 0; i < shell.sharedMesh.blendShapeCount; i++)
                    {
                        float weight = skinnedMeshRenderer.GetBlendShapeWeight(i);
                        if (shell.GetBlendShapeWeight(i) != weight) shell.SetBlendShapeWeight(i, weight);
                    }
                    var bounds = skinnedMeshRenderer.bounds;
                    var up = cam.transform.up;
                    float span = Vector3.Dot(bounds.size, new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)));
                    up /= Mathf.Max(.001f, span);
                    var height = new Vector4(up.x, up.y, up.z, .5f - Vector3.Dot(up, bounds.center));
                    passes[1].SetVector(HeightId, height);
                    passes[2].SetVector(HeightId, height);
                    return;
                }

                OutlineTopology topo = GetOutlineTopology(skinnedMeshRenderer.sharedMesh);
                if (topo == null || topo.triCount == 0)
                    return;

                skinnedMeshRenderer.BakeMesh(bakedMesh);
                bakedVertices.Clear();
                bakedMesh.GetVertices(bakedVertices);
                if (bakedVertices.Count == 0)
                    return;

                if (triFacing.Length < topo.triCount)
                    triFacing = new bool[topo.triCount];

                Vector3 camLocalPos = transform.InverseTransformPoint(cam.transform.position);
                for (int t = 0; t < topo.triCount; t++)
                {
                    Vector3 p0 = bakedVertices[topo.triV0[t]];
                    Vector3 p1 = bakedVertices[topo.triV1[t]];
                    Vector3 p2 = bakedVertices[topo.triV2[t]];
                    triFacing[t] = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), camLocalPos - p0) > 0f;
                }

                float camDist = Vector3.Distance(cam.transform.position, transform.position);
                float invScale = 1f / Mathf.Max(0.05f, transform.lossyScale.x);
                float outerHalfW = Mathf.Clamp(camDist * 0.0042f, 0.014f, 0.065f) * invScale;
                float innerHalfW = outerHalfW * 0.36f;
                if (infoStyle)
                {
                    innerHalfW = Mathf.Clamp(camDist * .0016f, .005f, .025f) * invScale;
                    outerHalfW = innerHalfW * 1.6f;
                }
                strokeUV?.Clear();
                outerVerts.Clear();
                outerTris.Clear();
                innerVerts.Clear();
                innerTris.Clear();

                OutlineEdge[] edges = topo.edges;
                for (int i = 0; i < edges.Length; i++)
                {
                    OutlineEdge edge = edges[i];
                    if (edge.tri1 >= 0 && triFacing[edge.tri0] == triFacing[edge.tri1])
                        continue;

                    Vector3 a = bakedVertices[edge.v0];
                    Vector3 b = bakedVertices[edge.v1];
                    Vector3 dir = b - a;
                    float lenSq = dir.sqrMagnitude;
                    if (lenSq < 1e-8f)
                        continue;

                    float edgeLength = Mathf.Sqrt(lenSq);
                    dir /= edgeLength;
                    Vector3 mid = (a + b) * 0.5f;
                    Vector3 side = Vector3.Cross(dir, camLocalPos - mid);
                    float sideSq = side.sqrMagnitude;
                    if (sideSq < 1e-8f)
                        continue;

                    side /= Mathf.Sqrt(sideSq);
                    if (strokeUV == null)
                    {
                        AddQuad(outerVerts, outerTris, a, b, dir, side, outerHalfW);
                        AddQuad(innerVerts, innerTris, a, b, dir, side, innerHalfW);
                    }
                    else
                    {
                        AddQuad(innerVerts, innerTris, a, b, dir, side, 2.1f * innerHalfW, 1f);
                        float halfLength = edgeLength * .5f / innerHalfW;
                        float end = halfLength + 2.1f;
                        strokeUV.Add(new Vector3(-2.1f, -end, halfLength));
                        strokeUV.Add(new Vector3(2.1f, -end, halfLength));
                        strokeUV.Add(new Vector3(2.1f, end, halfLength));
                        strokeUV.Add(new Vector3(-2.1f, end, halfLength));
                    }
                }

                if (strokeUV == null)
                {
                    outerMesh.Clear(false);
                    outerMesh.SetVertices(outerVerts);
                    outerMesh.SetTriangles(outerTris, 0, true);
                }
                innerMesh.Clear(false);
                innerMesh.SetVertices(innerVerts);
                if (strokeUV != null)
                {
                    innerMesh.SetUVs(0, strokeUV);
                    var bounds = bakedMesh.bounds;
                    Vector3 up = transform.InverseTransformDirection(cam.transform.up);
                    float span = Vector3.Dot(bounds.size, new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)));
                    up /= Mathf.Max(span, .001f);
                    innerRenderer.sharedMaterial.SetVector(HeightId,
                        new Vector4(up.x, up.y, up.z, .5f - Vector3.Dot(up, bounds.center)));
                }
                innerMesh.SetTriangles(innerTris, 0, true);
            }

            void OnDestroy()
            {
                if (shell) Destroy(shell.gameObject);
                if (passes != null)
                {
                    usedQueues.Remove(queue);
                    foreach (var pass in passes) if (pass) Destroy(pass);
                }
                if (bakedMesh != null)
                    Destroy(bakedMesh);
                if (outerMesh != null)
                    Destroy(outerMesh);
                if (innerMesh != null)
                    Destroy(innerMesh);
                if (outerRenderer != null && outerRenderer.material != null)
                    Destroy(outerRenderer.material);
                if (innerRenderer != null && innerRenderer.material != null)
                    Destroy(innerRenderer.material);
                if (outerObj != null)
                    Destroy(outerObj);
                if (innerObj != null)
                    Destroy(innerObj);
            }
        }

        private class PastStepMarker
        {
            public GameObject marker;
            public Renderer renderer;
            public float spawnTime;
            public Color baseColor;
        }

        private static readonly List<PastStepMarker> pastSteps = new List<PastStepMarker>();
        private static Texture2D handprintTexture;

        private static Texture2D GetHandprintTexture()
        {
            if (handprintTexture != null)
                return handprintTexture;

            int w = 128;
            int h = 128;
            handprintTexture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            handprintTexture.filterMode = FilterMode.Bilinear;
            Color[] colors = new Color[w * h];

            Vector2 palmBase = new Vector2(64f, 44f);
            Vector2 palmTop = new Vector2(64f, 54f);

            (Vector2 basePos, Vector2 tipPos, float radius)[] fingers = new[]
            {
                (new Vector2(44f, 44f), new Vector2(20f, 32f), 8.5f),
                (new Vector2(53f, 62f), new Vector2(49f, 106f), 9.5f),
                (new Vector2(75f, 62f), new Vector2(79f, 106f), 9.5f)
            };

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Vector2 p = new Vector2(x, y);

                    Vector2 pa = p - palmBase;
                    Vector2 ba = palmTop - palmBase;
                    float t = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
                    float minDist = Vector2.Distance(p, palmBase + ba * t) - 22f;

                    foreach (var f in fingers)
                    {
                        Vector2 fpa = p - f.basePos;
                        Vector2 fba = f.tipPos - f.basePos;
                        float ft = Mathf.Clamp01(Vector2.Dot(fpa, fba) / Vector2.Dot(fba, fba));
                        float dSegment = Vector2.Distance(p, f.basePos + fba * ft) - f.radius;
                        if (dSegment < minDist)
                            minDist = dSegment;
                    }

                    float alpha = Mathf.Clamp01(1f - minDist / 2.5f);
                    colors[y * w + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            handprintTexture.SetPixels(colors);
            handprintTexture.Apply();
            return handprintTexture;
        }

        private static bool pastStepsHooked;
        public static void EnablePastStepsESP()
        {
            if (!pastStepsHooked)
            {
                HandTapPatch.OnHandTapWithHand += OnPastStepTap;
                pastStepsHooked = true;
            }
        }

        public static void OnPastStepTap(VRRig rig, Vector3 tapPos, bool isLeftHand)
        {
            if (rig == null)
                return;

            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;

            Vector3 spawnPos = tapPos;
            Vector3 normal = Vector3.up;
            if (Physics.Raycast(tapPos + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 0.6f, LayerMask.GetMask("Default", "NoMirror", "Terrain")))
            {
                spawnPos = hit.point + hit.normal * 0.015f;
                normal = hit.normal;
            }

            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Quad);
            marker.name = "iiMenu_PastHandStep";
            Object.Destroy(marker.GetComponent<Collider>());
            if (hoc)
                marker.layer = 19;

            marker.transform.position = spawnPos;
            marker.transform.rotation = Quaternion.LookRotation(-normal, rig.transform.forward);

            float scale = 0.26f * Mathf.Max(0.5f, rig.scaleFactor);
            marker.transform.localScale = new Vector3(isLeftHand ? -scale : scale, scale, 1f);

            Color stepColor = rig.playerColor;
            if (stepColor.r < 0.15f && stepColor.g < 0.15f && stepColor.b < 0.15f)
                stepColor = Color.Lerp(stepColor, Color.white, 0.35f);
            stepColor.a = 0.9f;

            Renderer rend = marker.GetComponent<Renderer>();
            rend.material = new Material(SpritesDefaultShader);
            rend.material.mainTexture = GetHandprintTexture();
            rend.material.color = stepColor;

            pastSteps.Add(new PastStepMarker { marker = marker, renderer = rend, spawnTime = Time.time, baseColor = stepColor });
        }

        public static void PastStepsESP()
        {
            if (!pastStepsHooked)
                EnablePastStepsESP();

            for (int i = pastSteps.Count - 1; i >= 0; i--)
            {
                PastStepMarker step = pastSteps[i];
                float age = Time.time - step.spawnTime;
                if (age >= 3f || step.marker == null)
                {
                    if (step.marker != null)
                        Object.Destroy(step.marker);
                    pastSteps.RemoveAt(i);
                }
                else
                {
                    float alpha = Mathf.Clamp01(1f - (age / 3f)) * 0.9f;
                    if (step.renderer != null)
                    {
                        Color c = step.baseColor;
                        c.a = alpha;
                        step.renderer.material.color = c;
                    }
                }
            }
        }

        public static void DisablePastStepsESP()
        {
            if (pastStepsHooked)
            {
                HandTapPatch.OnHandTapWithHand -= OnPastStepTap;
                pastStepsHooked = false;
            }

            foreach (PastStepMarker step in pastSteps)
            {
                if (step.marker != null)
                    Object.Destroy(step.marker);
            }
            pastSteps.Clear();
            handprintTexture = null;
        }

        private static readonly Dictionary<VRRig, GameObject> starOfDavidESP = new Dictionary<VRRig, GameObject>();
        private static Texture2D starOfDavidTexture;

        private static Texture2D GetStarOfDavidTexture()
        {
            if (starOfDavidTexture != null)
                return starOfDavidTexture;

            int w = 128;
            int h = 128;
            starOfDavidTexture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            starOfDavidTexture.filterMode = FilterMode.Bilinear;
            Color[] colors = new Color[w * h];

            float r = 46f;
            float sideH = r * 0.8660254f;
            float halfR = r * 0.5f;

            (Vector2 a, Vector2 b)[] segs = new[]
            {
                (new Vector2(64f, 64f + r), new Vector2(64f + sideH, 64f - halfR)),
                (new Vector2(64f + sideH, 64f - halfR), new Vector2(64f - sideH, 64f - halfR)),
                (new Vector2(64f - sideH, 64f - halfR), new Vector2(64f, 64f + r)),
                (new Vector2(64f, 64f - r), new Vector2(64f - sideH, 64f + halfR)),
                (new Vector2(64f - sideH, 64f + halfR), new Vector2(64f + sideH, 64f + halfR)),
                (new Vector2(64f + sideH, 64f + halfR), new Vector2(64f, 64f - r))
            };

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float minDist = 999f;
                    for (int s = 0; s < 6; s++)
                    {
                        Vector2 pa = p - segs[s].a;
                        Vector2 ba = segs[s].b - segs[s].a;
                        float t = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
                        float dist = Vector2.Distance(p, segs[s].a + ba * t);
                        if (dist < minDist)
                            minDist = dist;
                    }
                    float stroke = 4.5f;
                    float alpha = Mathf.Clamp01(1f - (minDist - stroke) / 1.5f);
                    colors[y * w + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            starOfDavidTexture.SetPixels(colors);
            starOfDavidTexture.Apply();
            return starOfDavidTexture;
        }

        public static void StarOfDavidESP()
        {
            if (DoPerformanceCheck())
                return;

            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;

            List<VRRig> toRemove = new List<VRRig>();
            foreach (var kvp in starOfDavidESP.Where(kvp => !VRRigCache.ActiveRigs.Contains(kvp.Key)))
            {
                toRemove.Add(kvp.Key);
                Object.Destroy(kvp.Value);
            }
            foreach (VRRig rig in toRemove)
                starOfDavidESP.Remove(rig);

            Transform camTr = Camera.main != null ? Camera.main.transform : (GorillaTagger.Instance.headCollider != null ? GorillaTagger.Instance.headCollider.transform : null);

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (vrrig == null || (vrrig.isLocal && !selfNameTag))
                    continue;

                if (!starOfDavidESP.TryGetValue(vrrig, out GameObject starObj))
                {
                    starObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    starObj.name = "iiMenu_StarOfDavidESP";
                    Object.Destroy(starObj.GetComponent<Collider>());

                    Renderer rend = starObj.GetComponent<Renderer>();
                    rend.material = new Material(GuiTextShader);
                    rend.material.mainTexture = GetStarOfDavidTexture();
                    rend.material.color = new Color(0.08f, 0.45f, 1f, 1f);

                    starOfDavidESP.Add(vrrig, starObj);
                }

                if (hoc)
                    starObj.layer = 19;

                Vector3 headPos = vrrig.headMesh != null ? vrrig.headMesh.transform.position : vrrig.transform.position + Vector3.up * 0.6f;
                float heightOffset = 0.42f * Mathf.Max(0.5f, vrrig.scaleFactor);
                starObj.transform.position = headPos + Vector3.up * heightOffset;

                float scale = 0.36f * Mathf.Max(0.5f, vrrig.scaleFactor);
                starObj.transform.localScale = new Vector3(scale, scale, 1f);

                if (camTr != null)
                    starObj.transform.rotation = Quaternion.LookRotation(starObj.transform.position - camTr.position);
            }
        }

        public static void DisableStarOfDavidESP()
        {
            foreach (var kvp in starOfDavidESP)
            {
                if (kvp.Value != null)
                    Object.Destroy(kvp.Value);
            }
            starOfDavidESP.Clear();
            starOfDavidTexture = null;
        }

        public static void AutomaticESP(Action infection, Action hunt, Action other)
        {
            if (!SceneReady(true) || GorillaGameManager.instance == null)
                return;

            switch (GorillaGameManager.instance.GameType())
            {
                case GameModeType.Infection:
                case GameModeType.InfectionCompetitive:
                case GameModeType.FreezeTag:
                case GameModeType.PropHunt:
                case GameModeType.Ghost:
                case GameModeType.Ambush:
                    infection.Invoke();
                    break;
                case GameModeType.HuntDown:
                    hunt.Invoke();
                    break;
                default:
                    other.Invoke();
                    break;
            }
        }

        private static Vector3 GetActiveHandPosition(bool left = false)
        {
            if (GTPlayer.Instance != null)
            {
                Transform ctrl = GTPlayer.Instance.GetControllerTransform(left);
                if (ctrl != null)
                {
                    GTPlayer.HandState handState = left ? GTPlayer.Instance.LeftHand : GTPlayer.Instance.RightHand;
                    return ctrl.position + ctrl.rotation * (handState.handOffset * GTPlayer.Instance.scale);
                }
            }

            if (GhostRig != null && GhostRig.gameObject.activeInHierarchy)
            {
                Transform ghostHand = left ? GhostRig.leftHandTransform : GhostRig.rightHandTransform;
                if (ghostHand != null)
                    return ghostHand.position;
            }

            return left ? GorillaTagger.Instance.leftHandTransform.position : GorillaTagger.Instance.rightHandTransform.position;
        }

        private static Vector3 GetActivePlayerPosition() =>
            GorillaTagger.Instance != null && GorillaTagger.Instance.headCollider != null
                ? GorillaTagger.Instance.headCollider.transform.position
                : (GTPlayer.Instance != null ? GTPlayer.Instance.transform.position : VRRig.LocalRig.transform.position);

        // Tracers
        public static void CasualTracers()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null)
                return;

            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            float lineWidth = (Buttons.GetIndex("Thin Tracers").enabled ? 0.0075f : 0.025f) * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);

            Color menuColor = backgroundColor.GetCurrentColor();

            foreach (VRRig playerRig in VRRigCache.ActiveRigs)
            {
                if (playerRig.isLocal)
                    continue;

                Color lineColor = playerRig.playerColor;

                LineRenderer line = GetLineRender();

                if (followMenuTheme)
                    lineColor = menuColor;

                if (transparentTheme)
                    lineColor.a = 0.5f;

                line.startColor = lineColor;
                line.endColor = lineColor;
                line.startWidth = lineWidth;
                line.endWidth = lineWidth;
                line.SetPosition(0, GetActiveHandPosition());
                line.SetPosition(1, playerRig.transform.position);
            }
        }
        
        public static void NearestTracer()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null)
                return;

            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            float lineWidth = (Buttons.GetIndex("Thin Tracers").enabled ? 0.0075f : 0.025f) * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);

            Color menuColor = backgroundColor.GetCurrentColor();

            Vector3 activePos = GetActivePlayerPosition();
            float distance = float.MaxValue;
            VRRig playerRig = VRRig.LocalRig;
            foreach (var rig in VRRigCache.ActiveRigs.Where(rig => distance > Vector3.Distance(rig.transform.position, activePos) && !rig.isLocal))
            {
                distance = Vector3.Distance(rig.transform.position, activePos);
                playerRig = rig;
            }

            if (!playerRig.isLocal)
            {
                Color lineColor = playerRig.playerColor;

                LineRenderer line = GetLineRender();

                if (followMenuTheme)
                    lineColor = menuColor;

                if (transparentTheme)
                    lineColor.a = 0.5f;

                line.startColor = lineColor;
                line.endColor = lineColor;
                line.startWidth = lineWidth;
                line.endWidth = lineWidth;
                line.SetPosition(0, GetActiveHandPosition());
                line.SetPosition(1, playerRig.transform.position);
            }
        }

        public static void MasterTracer()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null || NetworkSystem.Instance == null)
                return;

            NetPlayer master = NetworkSystem.Instance.MasterClient;
            if (master == null || master.IsLocal)
                return;

            VRRig masterRig = null;
            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (rig != null && !rig.isLocal && rig.Creator != null && rig.Creator.ActorNumber == master.ActorNumber)
                {
                    masterRig = rig;
                    break;
                }
            }
            if (masterRig == null)
                return;

            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            float lineWidth = (Buttons.GetIndex("Thin Tracers").enabled ? 0.0075f : 0.025f) * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);

            Color lineColor = new Color(1f, 0.8f, 0f);
            if (followMenuTheme)
                lineColor = backgroundColor.GetCurrentColor();
            if (transparentTheme)
                lineColor.a = 0.5f;

            LineRenderer line = GetLineRender();
            line.startColor = lineColor;
            line.endColor = lineColor;
            line.startWidth = lineWidth;
            line.endWidth = lineWidth;
            line.SetPosition(0, GetActiveHandPosition());
            line.SetPosition(1, masterRig.headMesh.transform.position);
        }

        public static void InfectionTracers()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null)
                return;

            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            float lineWidth = (Buttons.GetIndex("Thin Tracers").enabled ? 0.0075f : 0.025f) * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);

            bool LocalTagged = VRRig.LocalRig.IsTagged();
            bool NoInfected = InfectedList().Count == 0;

            foreach (VRRig playerRig in VRRigCache.ActiveRigs)
            {
                if (playerRig.isLocal)
                    continue;

                Color lineColor = playerRig.playerColor;

                if (!NoInfected)
                {
                    if (LocalTagged)
                    {
                        if (playerRig.IsTagged())
                            continue;
                    }
                    else
                    {
                        if (!playerRig.IsTagged())
                            continue;

                        lineColor = playerRig.GetColor();
                    }
                }

                LineRenderer line = GetLineRender();

                if (transparentTheme)
                    lineColor.a = 0.5f;

                line.startColor = lineColor;
                line.endColor = lineColor;
                line.startWidth = lineWidth;
                line.endWidth = lineWidth;
                line.SetPosition(0, GetActiveHandPosition());
                line.SetPosition(1, playerRig.transform.position);
            }
        }

        public static void HuntTracers()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null)
                return;

            if (GorillaGameManager.instance.GameType() != GameModeType.HuntDown)
                return;

            GorillaHuntManager sillyComputer = (GorillaHuntManager)GorillaGameManager.instance;

            if (sillyComputer == null)
                return;

            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            float lineWidth = (Buttons.GetIndex("Thin Tracers").enabled ? 0.0075f : 0.025f) * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);

            NetPlayer currentTarget = sillyComputer.GetTargetOf(PhotonNetwork.LocalPlayer);

            foreach (var playerRig in VRRigCache.ActiveRigs.Where(playerRig => !playerRig.isLocal))
            {
                if (GetPlayerFromVRRig(playerRig) == currentTarget)
                {
                    Color lineColor = playerRig.playerColor;

                    LineRenderer line = GetLineRender();

                    if (transparentTheme)
                        lineColor.a = 0.5f;

                    line.startColor = lineColor;
                    line.endColor = lineColor;
                    line.startWidth = lineWidth;
                    line.endWidth = lineWidth;
                    line.SetPosition(0, GetActiveHandPosition());
                    line.SetPosition(1, playerRig.transform.position);
                }
                else if (sillyComputer.IsTargetOf(GetPlayerFromVRRig(playerRig), PhotonNetwork.LocalPlayer))
                {
                    Color lineColor = Color.red;

                    LineRenderer line = GetLineRender();

                    if (transparentTheme)
                        lineColor.a = 0.5f;

                    line.startColor = lineColor;
                    line.endColor = lineColor;
                    line.startWidth = lineWidth;
                    line.endWidth = lineWidth;
                    line.SetPosition(0, GetActiveHandPosition());
                    line.SetPosition(1, playerRig.transform.position);
                }
            }
        }

        // Beacons
        public static void CasualBeacons()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null)
                return;

            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            _ = Buttons.GetIndex("Hidden on Camera").enabled;
            bool thinTracers = Buttons.GetIndex("Thin Tracers").enabled;

            Color menuColor = backgroundColor.GetCurrentColor();

            foreach (VRRig playerRig in VRRigCache.ActiveRigs)
            {
                if (playerRig.isLocal)
                    continue;

                Color lineColor = playerRig.playerColor;

                LineRenderer line = GetLineRender();

                if (followMenuTheme)
                    lineColor = menuColor;

                if (transparentTheme)
                    lineColor.a = 0.5f;

                line.startColor = lineColor;
                line.endColor = lineColor;
                float width = thinTracers ? 0.0075f : 0.025f;
                line.startWidth = width;
                line.endWidth = width;
                line.SetPosition(0, playerRig.transform.position + new Vector3(0f, 9999f, 0f));
                line.SetPosition(1, playerRig.transform.position - new Vector3(0f, 9999f, 0f));
            }
        }

        public static void InfectionBeacons()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null)
                return;

            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            _ = Buttons.GetIndex("Hidden on Camera").enabled;
            bool thinTracers = Buttons.GetIndex("Thin Tracers").enabled;

            bool LocalTagged = VRRig.LocalRig.IsTagged();
            bool NoInfected = InfectedList().Count == 0;

            Color menuColor = backgroundColor.GetCurrentColor();

            foreach (VRRig playerRig in VRRigCache.ActiveRigs)
            {
                if (playerRig.isLocal)
                    continue;

                Color lineColor = playerRig.playerColor;

                if (!NoInfected)
                {
                    if (LocalTagged)
                    {
                        if (playerRig.IsTagged())
                            continue;
                    }
                    else
                    {
                        if (!playerRig.IsTagged())
                            continue;

                        lineColor = playerRig.GetColor();
                    }
                }

                LineRenderer line = GetLineRender();

                if (followMenuTheme)
                    lineColor = menuColor;

                if (transparentTheme)
                    lineColor.a = 0.5f;

                line.startColor = lineColor;
                line.endColor = lineColor;
                float width = thinTracers ? 0.0075f : 0.025f;
                line.startWidth = width;
                line.endWidth = width;
                line.SetPosition(0, playerRig.transform.position + new Vector3(0f, 9999f, 0f));
                line.SetPosition(1, playerRig.transform.position - new Vector3(0f, 9999f, 0f));
            }
        }

        public static void HuntBeacons()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null)
                return;

            if (GorillaGameManager.instance.GameType() != GameModeType.HuntDown)
                return;

            GorillaHuntManager sillyComputer = (GorillaHuntManager)GorillaGameManager.instance;

            if (sillyComputer == null)
                return;

            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            bool thinTracers = Buttons.GetIndex("Thin Tracers").enabled;

            Color menuColor = backgroundColor.GetCurrentColor();

            NetPlayer currentTarget = sillyComputer.GetTargetOf(PhotonNetwork.LocalPlayer);

            foreach (var playerRig in VRRigCache.ActiveRigs.Where(playerRig => !playerRig.isLocal))
            {
                if (GetPlayerFromVRRig(playerRig) == currentTarget)
                {
                    Color lineColor = playerRig.playerColor;
                    LineRenderer line = GetLineRender();

                    if (followMenuTheme)
                        lineColor = menuColor;

                    if (transparentTheme)
                        lineColor.a = 0.5f;

                    line.startColor = lineColor;
                    line.endColor = lineColor;
                    float width = thinTracers ? 0.0075f : 0.025f;
                    line.startWidth = width;
                    line.endWidth = width;
                    line.SetPosition(0, playerRig.transform.position + new Vector3(0f, 9999f, 0f));
                    line.SetPosition(1, playerRig.transform.position - new Vector3(0f, 9999f, 0f));
                } 
                else if (sillyComputer.IsTargetOf(GetPlayerFromVRRig(playerRig), PhotonNetwork.LocalPlayer))
                {
                    Color lineColor = Color.red;

                    LineRenderer line = GetLineRender();

                    if (followMenuTheme)
                        lineColor = menuColor;

                    if (transparentTheme)
                        lineColor.a = 0.5f;

                    line.startColor = lineColor;
                    line.endColor = lineColor;
                    float width = thinTracers ? 0.0075f : 0.025f;
                    line.startWidth = width;
                    line.endWidth = width;
                    line.SetPosition(0, playerRig.transform.position + new Vector3(0f, 9999f, 0f));
                    line.SetPosition(1, playerRig.transform.position - new Vector3(0f, 9999f, 0f));
                }
            }
        }

        // Distance ESP
        public static void CasualDistanceESP()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null)
                return;

            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            bool hiddenOnCamera = Buttons.GetIndex("Hidden on Camera").enabled;

            Color menuColor = backgroundColor.GetCurrentColor();

            foreach (VRRig playerRig in VRRigCache.ActiveRigs)
            {
                if (playerRig.isLocal) // Skip local player
                    continue;

                Color tagColor = followMenuTheme ? textColors[0].GetCurrentColor() : Color.white;
                Color backgroundColor = playerRig.playerColor;

                if (followMenuTheme)
                    backgroundColor = menuColor;

                if (transparentTheme)
                {
                    backgroundColor.a = 0.5f;
                    tagColor.a = 0.5f;
                }

                TextMeshPro nameTagText = GetNameTag(hiddenOnCamera);

                nameTagText.gameObject.transform.position = playerRig.transform.position + new Vector3(0f, -0.2f, 0f);
                nameTagText.color = tagColor;



                foreach (Transform transform in nameTagText.gameObject.GetComponentsInChildren<Transform>()) //background color
                {
                    if (transform.gameObject.name == "bg")
                    {
                        transform.gameObject.GetComponent<Renderer>().material.color = backgroundColor;
                        transform.localScale = new Vector3(nameTagText.GetComponent<Renderer>().bounds.size.x + 0.2f, 0.2f, 0.01f);
                    }
                }
            }
        }

        public static void InfectionDistanceESP()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null)
                return;

            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            bool hiddenOnCamera = Buttons.GetIndex("Hidden on Camera").enabled;

            bool LocalTagged = VRRig.LocalRig.IsTagged();
            bool NoInfected = InfectedList().Count == 0;

            Color menuColor = backgroundColor.GetCurrentColor();

            foreach (VRRig playerRig in VRRigCache.ActiveRigs)
            {
                if (playerRig.isLocal) //skip local player
                    continue;

                Color tagColor = followMenuTheme ? textColors[0].GetCurrentColor() : Color.white;
                Color backgroundColor = playerRig.playerColor;

                if (!NoInfected)
                {
                    if (LocalTagged)
                    {
                        if (playerRig.IsTagged())
                            continue;
                    }
                    else
                    {
                        if (!playerRig.IsTagged())
                            continue;

                        backgroundColor = playerRig.GetColor();
                    }
                }

                if (followMenuTheme)
                    backgroundColor = menuColor;

                if (transparentTheme)
                {
                    backgroundColor.a = 0.5f;
                    tagColor.a = 0.5f;
                }

                TextMeshPro nameTagText = GetNameTag(hiddenOnCamera);

                nameTagText.gameObject.transform.position = playerRig.transform.position + new Vector3(0f, -0.2f, 0f);
                nameTagText.color = tagColor;



                foreach (Transform transform in nameTagText.gameObject.GetComponentsInChildren<Transform>()) //background color
                {
                    if (transform.gameObject.name == "bg")
                    {
                        transform.gameObject.GetComponent<Renderer>().material.color = backgroundColor;
                        transform.localScale = new Vector3(nameTagText.GetComponent<Renderer>().bounds.size.x + 0.2f, 0.2f, 0.01f);
                    }
                }
            }

        }

        public static void HuntDistanceESP()
        {
            if (DoPerformanceCheck())
                return;

            // Sanity checks, dont remove these

            if (GorillaGameManager.instance == null)
                return;

            if (GorillaGameManager.instance.GameType() != GameModeType.HuntDown)
                return;

            GorillaHuntManager sillyComputer = (GorillaHuntManager)GorillaGameManager.instance;
            
            if (sillyComputer == null)
                return;

            // Cache these here so your not finding the values from Buttons.GetIndex every call (Buttons.GetIndex is fucking slow)
            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            bool hiddenOnCamera = Buttons.GetIndex("Hidden on Camera").enabled;

            Color menuColor = backgroundColor.GetCurrentColor();

            NetPlayer currentTarget = sillyComputer.GetTargetOf(PhotonNetwork.LocalPlayer);

            // Color bgColor = backgroundColor.GetCurrentColor(); //dont need to call this function twice, just use a variable

            foreach (var playerRig in VRRigCache.ActiveRigs.Where(playerRig => !playerRig.isLocal))
            {
                if (GetPlayerFromVRRig(playerRig) == currentTarget) // Use ID for quick comparison
                {
                    Color tagColor = followMenuTheme ? textColors[0].GetCurrentColor() : Color.white;
                    Color backgroundColor = playerRig.playerColor;

                    if (followMenuTheme)
                        backgroundColor = menuColor;

                    if (transparentTheme)
                    {
                        backgroundColor.a = 0.5f;
                        tagColor.a = 0.5f;
                    }

                    TextMeshPro nameTagText = GetNameTag(hiddenOnCamera);

                    nameTagText.gameObject.transform.position = playerRig.transform.position + new Vector3(0f, -0.2f, 0f);
                    nameTagText.color = tagColor;



                    foreach (Transform transform in nameTagText.gameObject.GetComponentsInChildren<Transform>()) // Background color
                    {
                        if (transform.gameObject.name == "bg")
                        {
                            transform.gameObject.GetComponent<Renderer>().material.color = backgroundColor;
                            transform.localScale = new Vector3(nameTagText.GetComponent<Renderer>().bounds.size.x + 0.2f, 0.2f, 0.01f);
                        }
                    }
                } 
                else if (sillyComputer.IsTargetOf(GetPlayerFromVRRig(playerRig), PhotonNetwork.LocalPlayer))
                {
                    Color tagColor = followMenuTheme ? textColors[0].GetCurrentColor() : Color.white;
                    Color backgroundColor = Color.red;

                    if (followMenuTheme)
                        backgroundColor = menuColor;

                    if (transparentTheme)
                    {
                        backgroundColor.a = 0.5f;
                        tagColor.a = 0.5f;
                    }

                    TextMeshPro nameTagText = GetNameTag(hiddenOnCamera);

                    nameTagText.gameObject.transform.position = playerRig.transform.position + new Vector3(0f, -0.2f, 0f);
                    nameTagText.color = tagColor;



                    foreach (Transform transform in nameTagText.gameObject.GetComponentsInChildren<Transform>()) // Background color
                    {
                        if (transform.gameObject.name == "bg")
                        {
                            transform.gameObject.GetComponent<Renderer>().material.color = backgroundColor;
                            transform.localScale = new Vector3(nameTagText.GetComponent<Renderer>().bounds.size.x + 0.2f, 0.2f, 0.01f);
                        }
                    }
                }
            }
        }

        // Cache backend

        private static readonly List<TextMeshPro> nameTagPool = new List<TextMeshPro>();

        private static GameObject nameTagHolder;

        public static bool isNameTagQueued;

        private static TextMeshPro GetNameTag(bool hideOnCamera)
        {
            if (nameTagHolder == null)
                nameTagHolder = new GameObject("NameTag_Holder");

            TextMeshPro finalTextMeshPro = null;

            for (int i = 0; i < nameTagPool.Count; i++)
            {
                TextMeshPro pooled = nameTagPool[i];

                if (finalTextMeshPro != null)
                    break;

                if (pooled == null || pooled.gameObject.activeInHierarchy)
                    continue;

                pooled.gameObject.SetActive(true);
                pooled.gameObject.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                pooled.gameObject.transform.Rotate(0f, 180f, 0f);

                pooled.SafeSetFontStyle(activeFontStyle);
                pooled.SafeSetFont(activeFont);

                // Update font style of outline here

                finalTextMeshPro = pooled;
            }

            if (finalTextMeshPro == null)
            {
                GameObject MeshHolder = new GameObject("TextMeshProObject");
                MeshHolder.transform.parent = nameTagHolder.transform;
                TextMeshPro newMesh = MeshHolder.AddComponent<TextMeshPro>();

                Renderer MeshRender = newMesh.GetComponent<Renderer>();

                newMesh.fontSize = 1.8f;
                newMesh.SafeSetFontStyle(activeFontStyle);
                newMesh.alignment = TextAlignmentOptions.Center;
                newMesh.color = Color.white;

                GameObject backgroundObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(backgroundObject.GetComponent<Collider>());

                Renderer backgroundRender = backgroundObject.GetComponent<Renderer>();

                backgroundObject.name = "bg";
                backgroundObject.transform.parent = MeshHolder.transform;
                backgroundObject.transform.localPosition = Vector3.zero;
                backgroundObject.transform.localScale = new Vector3(MeshRender.bounds.size.x + 0.2f, 0.2f, 0.01f);
                backgroundRender.material.shader = GuiTextShader;
                backgroundRender.material.color = Color.white;
                MeshRender.material.renderQueue = backgroundRender.material.renderQueue + 2;

                if (newMesh.SupportsOutline())
                {
                    newMesh.outlineWidth = 0.2f;
                    newMesh.outlineColor = Color.black;
                }

                nameTagPool.Add(newMesh);

                finalTextMeshPro = newMesh;
            }

            finalTextMeshPro.gameObject.layer = hideOnCamera ? 19 : // What does 19 actually do?
                nameTagHolder.layer;

            return finalTextMeshPro;
        }

        public static void ClearNameTagPool(bool destroy = false) // Set destroy when you disable a feature that needs a lot of nameTags
        {
            if (DoPerformanceCheck())
                return;

            foreach (TextMeshPro TextMeshPro in nameTagPool)
            {
                if (destroy || isNameTagQueued)
                    Object.Destroy(TextMeshPro.gameObject);
                else
                    TextMeshPro.gameObject.SetActive(false);
            }

            if (destroy || isNameTagQueued)
                nameTagPool.Clear();

            isNameTagQueued = false;
        }


        private static readonly List<LineRenderer> linePool = new List<LineRenderer>();

        private static GameObject lineRenderHolder;

        public static bool isLineRenderQueued = false;

        public static LineRenderer GetLineRender()
        {
            bool hideOnCamera = Buttons.GetIndex("Hidden on Camera").enabled;

            if (lineRenderHolder == null)
                lineRenderHolder = new GameObject("LineRender_Holder");

            LineRenderer finalRender = null;

            for (int i = 0; i < linePool.Count; i++)
            {
                LineRenderer pooled = linePool[i];

                if (finalRender != null)
                    break;

                if (pooled == null || pooled.gameObject.activeInHierarchy)
                    continue;

                pooled.gameObject.SetActive(true);
                finalRender = pooled;
            }

            if (finalRender == null)
            {
                GameObject lineHolder = new GameObject("LineObject");
                lineHolder.transform.parent = lineRenderHolder.transform;
                LineRenderer newLine = lineHolder.AddComponent<LineRenderer>();
                if (smoothLines)
                {
                    newLine.numCapVertices = 10;
                    newLine.numCornerVertices = 5;
                }
                newLine.material.shader = GuiTextShader;
                newLine.startWidth = 0.025f;
                newLine.endWidth = 0.025f;
                newLine.positionCount = 2;
                newLine.useWorldSpace = true;

                linePool.Add(newLine);

                finalRender = newLine;
            }

            finalRender.gameObject.layer = hideOnCamera ? 19 : lineRenderHolder.layer;

            return finalRender;
        }

        public static void ClearLinePool(bool destroy = false) // Set destroy when you disable a feature that needs a lot of lines
        {
            if (DoPerformanceCheck())
                return;

            foreach (LineRenderer line in linePool)
            {
                if (destroy || isLineRenderQueued)
                    Object.Destroy(line.gameObject);
                else
                    line.gameObject.SetActive(false);
            }

            if (destroy || isLineRenderQueued)
                linePool.Clear();
        }
        
        public static void CleanupPlayerLeave(NetPlayer player)
        {
            try
            {
                VRRig rig = RigUtilities.GetVRRigFromPlayer(player.GetPlayer());
                if (rig == null) return;
                foreach (var kv in new Dictionary<VRRig, GameObject>(nametags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); nametags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(velnametags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); velnametags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(fpsNametags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); fpsNametags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(idNameTags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); idNameTags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(platformTags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); platformTags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(kidNameTags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); kidNameTags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(subNameTags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); subNameTags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(creationDateTags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); creationDateTags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(pingNameTags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); pingNameTags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(turnNameTags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); turnNameTags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(taggedNameTags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); taggedNameTags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(cosmeticNameTags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); cosmeticNameTags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(verifiedNameTags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); verifiedNameTags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(crashedNameTags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); crashedNameTags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(compactNameTags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); compactNameTags.Remove(kv.Key); compactTagCache.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(compactTagBackgrounds).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); compactTagBackgrounds.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(minecraftNameTags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); minecraftNameTags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(minecraftTagBackgrounds).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); minecraftTagBackgrounds.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(castingNameTags).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); castingNameTags.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(boxESP).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); boxESP.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(hollowBoxESP).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); hollowBoxESP.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(hitboxESP).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); hitboxESP.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(cosmeticIndicators).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); cosmeticIndicators.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(platformIndicators).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); platformIndicators.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(voiceIndicators).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); voiceIndicators.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, List<LineRenderer>>(boneESP).Where(k => k.Key == rig)) { foreach (var lr in kv.Value) if (lr != null) Object.Destroy(lr.gameObject); boneESP.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, LineRenderer>(predictions).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value.gameObject); predictions.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, TrailRenderer>(breadcrumbs).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value.gameObject); breadcrumbs.Remove(kv.Key); }
                foreach (var kv in new Dictionary<VRRig, GameObject>(micBars).Where(k => k.Key == rig)) { if (kv.Value != null) Object.Destroy(kv.Value); micBars.Remove(kv.Key); }
                ghostTrailHistory.Remove(rig.GetInstanceID());
                if (handTaps.ContainsKey(rig)) { if (handTaps[rig][3] is GameObject go && go != null) Object.Destroy(go); handTaps.Remove(rig); }
                if (rigLerpCoroutines.TryGetValue(rig, out Coroutine c)) { try { CoroutineManager.instance.StopCoroutine(c); } catch { } rigLerpCoroutines.Remove(rig); }
                ntDistanceList.Remove(rig);
                if (wireframes.TryGetValue(rig, out SkinnedWireframeRenderer wf) && wf != null) { try { Object.Destroy(wf); } catch { } wireframes.Remove(rig); }
                if (outlineRenderers.TryGetValue(rig, out SkinnedOutlineRenderer ol) && ol != null) { try { Object.Destroy(ol); } catch { } outlineRenderers.Remove(rig); }
                if (echoOutlines.TryGetValue(rig, out SkinnedOutlineRenderer eo) && eo != null) { try { Object.Destroy(eo); } catch { } echoOutlines.Remove(rig); }
                echoLastRigPulse.Remove(rig);
                convertedRigs.Remove(rig);
            } catch { }
        }

        public static void ConsoleBeacon(string id, string version, string menuName)
        {
            NetPlayer sender = GetPlayerFromID(id);
            VRRig vrrig = GetVRRigFromPlayer(sender);

            Color userColor = Color.red;

            NotificationManager.SendNotification("<color=grey>[</color><color=purple>ADMIN</color><color=grey>]</color> " + sender.NickName + " is using " + menuName + " version " + version + ".", 3000);
            VRRig.LocalRig.PlayHandTapLocal(29, false, 99999f);
            VRRig.LocalRig.PlayHandTapLocal(29, true, 99999f);
            GameObject line = new GameObject("Line");
            LineRenderer liner = line.AddComponent<LineRenderer>();
            liner.startColor = userColor; liner.endColor = userColor; liner.startWidth = 0.25f; liner.endWidth = 0.25f; liner.positionCount = 2; liner.useWorldSpace = true;

            liner.SetPosition(0, vrrig.transform.position + new Vector3(0f, 9999f, 0f));
            liner.SetPosition(1, vrrig.transform.position - new Vector3(0f, 9999f, 0f));
            liner.material.shader = GuiTextShader;
            Object.Destroy(line, 3f);
        }

        public static void LucyTracers()
        {
            if (DoPerformanceCheck()) return;
            HalloweenGhostChaser lucy = Overpowered.Lucy;
            if (lucy == null) return;
            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            float lineWidth = (Buttons.GetIndex("Thin Tracers").enabled ? 0.0075f : 0.025f) * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);
            Color lineColor = lucy.isSummoned ? Color.red : Color.cyan;
            if (followMenuTheme) lineColor = backgroundColor.GetCurrentColor();
            if (transparentTheme) lineColor.a = 0.5f;
            LineRenderer line = GetLineRender();
            line.startColor = lineColor;
            line.endColor = lineColor;
            line.startWidth = lineWidth;
            line.endWidth = lineWidth;
            line.SetPosition(0, GetActiveHandPosition());
            line.SetPosition(1, lucy.skullTransform != null ? lucy.skullTransform.position : lucy.transform.position);
        }

        public static void LucySkeletonESP()
        {
            if (DoPerformanceCheck()) return;
            HalloweenGhostChaser lucy = Overpowered.Lucy;
            if (lucy == null || lucy.ghostBody == null) return;
            
            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            float lineWidth = (Buttons.GetIndex("Thin Tracers").enabled ? 0.0075f : 0.025f) * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);
            Color lineColor = lucy.isSummoned ? Color.red : Color.cyan;
            if (followMenuTheme) lineColor = backgroundColor.GetCurrentColor();
            if (transparentTheme) lineColor.a = 0.5f;

            DrawTransformBones(lucy.ghostBody.transform, lineColor, lineWidth);
        }

        private static void DrawTransformBones(Transform parent, Color color, float width)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                LineRenderer line = GetLineRender();
                line.startColor = color;
                line.endColor = color;
                line.startWidth = width;
                line.endWidth = width;
                line.SetPosition(0, parent.position);
                line.SetPosition(1, child.position);
                DrawTransformBones(child, color, width);
            }
        }

        public static void LucyLookTracer()
        {
            if (DoPerformanceCheck()) return;
            HalloweenGhostChaser lucy = Overpowered.Lucy;
            if (lucy == null || lucy.skullTransform == null) return;
            
            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            float lineWidth = (Buttons.GetIndex("Thin Tracers").enabled ? 0.0075f : 0.025f) * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);
            Color lineColor = lucy.isSummoned ? Color.red : Color.cyan;
            if (followMenuTheme) lineColor = backgroundColor.GetCurrentColor();
            if (transparentTheme) lineColor.a = 0.5f;

            LineRenderer line = GetLineRender();
            line.startColor = lineColor;
            line.endColor = lineColor;
            line.startWidth = lineWidth;
            line.endWidth = lineWidth;
            line.SetPosition(0, lucy.skullTransform.position);
            line.SetPosition(1, lucy.skullTransform.position + lucy.skullTransform.forward * 5f);
        }

        private static GameObject lucyStateText;
        public static void LucyStateESP()
        {
            if (DoPerformanceCheck()) return;
            HalloweenGhostChaser lucy = Overpowered.Lucy;
            if (lucy == null || lucy.skullTransform == null) 
            {
                DisableLucyStateESP();
                return;
            }

            if (lucyStateText == null)
            {
                lucyStateText = new GameObject("LucyStateText");
                TextMeshPro tmpro = lucyStateText.AddComponent<TextMeshPro>();
                tmpro.fontSize = 2.4f;
                tmpro.alignment = TextAlignmentOptions.Center;
                tmpro.SafeSetFontStyle(activeFontStyle);
                tmpro.SafeSetFont(activeFont);
            }

            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            Color color = lucy.isSummoned ? Color.red : Color.cyan;
            if (followMenuTheme) color = backgroundColor.GetCurrentColor();
            if (transparentTheme) color.a = 0.5f;

            TextMeshPro tmp = lucyStateText.GetComponent<TextMeshPro>();
            tmp.color = color;
            float distance = Vector3.Distance(GorillaTagger.Instance.headCollider.transform.position, lucy.skullTransform.position);
            string state = lucy.isSummoned ? "Summoned" : lucy.currentState.ToString();
            tmp.SafeSetText($"[Lucy]\nDist: {distance:F1}m\nState: {state}");
            
            lucyStateText.transform.position = lucy.skullTransform.position + new Vector3(0f, 0.4f, 0f);
            lucyStateText.transform.LookAt(GorillaTagger.Instance.headCollider.transform);
            lucyStateText.transform.Rotate(0, 180, 0);
        }

        public static void DisableLucyStateESP()
        {
            if (lucyStateText != null)
            {
                Object.Destroy(lucyStateText);
                lucyStateText = null;
            }
        }

        public static void LucyToTargetESP()
        {
            if (DoPerformanceCheck()) return;
            HalloweenGhostChaser lucy = Overpowered.Lucy;
            if (lucy == null || lucy.skullTransform == null) return;
            
            Transform targetTransform = null;
            var targetField = Traverse.Create(lucy).Field("targetPlayer");
            if (targetField.FieldExists())
            {
                var targetPlayer = targetField.GetValue<Photon.Realtime.Player>();
                if (targetPlayer != null)
                {
                    var rig = GetVRRigFromPlayer(targetPlayer);
                    if (rig != null) targetTransform = rig.transform;
                }
            }

            if (targetTransform == null) return;

            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            float lineWidth = (Buttons.GetIndex("Thin Tracers").enabled ? 0.0075f : 0.025f) * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);
            Color lineColor = lucy.isSummoned ? Color.red : Color.cyan;
            if (followMenuTheme) lineColor = backgroundColor.GetCurrentColor();
            if (transparentTheme) lineColor.a = 0.5f;

            LineRenderer line = GetLineRender();
            line.startColor = lineColor;
            line.endColor = lineColor;
            line.startWidth = lineWidth;
            line.endWidth = lineWidth;
            line.SetPosition(0, lucy.skullTransform.position);
            line.SetPosition(1, targetTransform.position);
        }

        public static void RainbowLucy()
        {
            HalloweenGhostChaser lucy = Overpowered.Lucy;
            if (lucy != null && lucy.ghostBody != null)
            {
                Color rainbow = Color.HSVToRGB((Time.time * 0.5f) % 1f, 1f, 1f);
                foreach (var renderer in lucy.ghostBody.GetComponentsInChildren<Renderer>())
                {
                    renderer.material.shader = GuiTextShader;
                    renderer.material.color = rainbow;
                }
            }
        }

        public static void LucyHeadSpin()
        {
            HalloweenGhostChaser lucy = Overpowered.Lucy;
            if (lucy != null && lucy.skullTransform != null)
                lucy.skullTransform.Rotate(Vector3.up * (Time.deltaTime * 720f));
        }

        private static GameObject minimapObj;
        private static GameObject minimapCamObj;
        private static Camera minimapCam;
        private static RenderTexture minimapRT;
        private static Material minimapMat;
        private static RawImage minimapRawImg;
        private static GameObject minimapDangerAlert;
        private static TextMeshProUGUI minimapDangerText;
        public static void Minimap()
        {
            if (Camera.main == null) return;
            if (minimapObj == null || minimapCam == null || minimapRT == null) InitMinimap();

            Camera cam = Camera.main;
            float playerScale = scaleWithPlayer && GTPlayer.Instance != null ? GTPlayer.Instance.scale : 1f;
            minimapObj.transform.position = cam.transform.TransformPoint(new Vector3(0.42f, 0.30f, 1.25f) * playerScale);
            minimapObj.transform.rotation = cam.transform.rotation;
            minimapObj.transform.localScale = Vector3.one * (0.0012f * playerScale);
            minimapObj.layer = Buttons.GetIndex("Hidden on Camera").enabled ? 19 : 0;

            Vector3 headPos = GorillaTagger.Instance.headCollider != null ? GorillaTagger.Instance.headCollider.transform.position : cam.transform.position;
            float maxHeight = 4.8f * playerScale;
            float targetHeight = maxHeight;
            Vector3 rayOrigin = headPos + Vector3.up * 0.35f;
            int ceilingMask = GTPlayer.Instance != null ? GTPlayer.Instance.locomotionEnabledLayers.value : -1;
            if (Physics.Raycast(rayOrigin, Vector3.up, out RaycastHit ceilingHit, maxHeight - 0.35f, ceilingMask))
                targetHeight = Mathf.Max(ceilingHit.distance + 0.35f - 0.25f, 1.2f * playerScale);

            Vector3 forwardHorizontal = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (forwardHorizontal.sqrMagnitude < 0.001f) forwardHorizontal = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up).normalized;
            if (forwardHorizontal.sqrMagnitude < 0.001f) forwardHorizontal = Vector3.forward;

            Vector3 lookDir = Vector3.Lerp(Vector3.down, forwardHorizontal, 0.12f).normalized;
            minimapCamObj.transform.position = headPos + Vector3.up * targetHeight;
            minimapCamObj.transform.rotation = Quaternion.LookRotation(lookDir, forwardHorizontal);

            bool localInfected = VRRig.LocalRig != null && (VRRig.LocalRig.IsTagged() || VRRig.LocalRig.setMatIndex == 1 || VRRig.LocalRig.setMatIndex == 2 || (VRRig.LocalRig.mainSkin != null && VRRig.LocalRig.mainSkin.material != null && (VRRig.LocalRig.mainSkin.material.name.Contains("fected") || VRRig.LocalRig.mainSkin.material.name.Contains("lava"))));

            bool dangerBehind = false;
            float closestDangerDist = 999f;
            string closestDangerName = string.Empty;

            if (!localInfected)
            {
                foreach (VRRig rig in VRRigCache.ActiveRigs)
                {
                    if (rig == null || rig.isLocal) continue;
                    bool isTagged = rig.IsTagged() || rig.setMatIndex == 1 || rig.setMatIndex == 2 || (rig.mainSkin != null && rig.mainSkin.material != null && (rig.mainSkin.material.name.Contains("fected") || rig.mainSkin.material.name.Contains("lava")));
                    if (!isTagged) continue;

                    Vector3 toRig = rig.transform.position - headPos;
                    float dist = toRig.magnitude;
                    if (dist < 14f)
                    {
                        float angle = Vector3.Angle(cam.transform.forward, toRig);
                        if (angle > 75f && dist < closestDangerDist)
                        {
                            dangerBehind = true;
                            closestDangerDist = dist;
                            closestDangerName = !string.IsNullOrEmpty(rig.playerNameVisible) ? rig.playerNameVisible : (rig.creator != null && !string.IsNullOrEmpty(rig.creator.NickName) ? rig.creator.NickName : "MONKE");
                        }
                    }
                }
            }

            if (minimapDangerAlert != null)
            {
                minimapDangerAlert.SetActive(dangerBehind);
                if (dangerBehind && minimapDangerText != null)
                    minimapDangerText.text = $"<b><color=red>{closestDangerName.ToUpper()} BEHIND!</color> <color=white>- {closestDangerDist:0.0}m</color></b>";
            }
        }

        public static void DisableMinimap()
        {
            if (minimapObj != null)
            {
                Object.Destroy(minimapObj);
                minimapObj = null;
            }
            if (minimapCamObj != null)
            {
                Object.Destroy(minimapCamObj);
                minimapCamObj = null;
                minimapCam = null;
            }
            if (minimapRT != null)
            {
                minimapRT.Release();
                Object.Destroy(minimapRT);
                minimapRT = null;
            }
            if (minimapMat != null)
            {
                Object.Destroy(minimapMat);
                minimapMat = null;
            }
            minimapRawImg = null;
            minimapDangerAlert = null;
            minimapDangerText = null;
        }

        private static void InitMinimap()
        {
            if (minimapRT == null)
            {
                minimapRT = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                minimapRT.Create();
            }

            if (minimapCamObj == null)
            {
                minimapCamObj = new GameObject("iiMenu_OverheadCam");
                minimapCam = minimapCamObj.AddComponent<Camera>();
                Camera main = Camera.main ?? (GorillaTagger.Instance != null && GorillaTagger.Instance.mainCamera != null ? GorillaTagger.Instance.mainCamera.GetComponent<Camera>() : null);
                if (main != null)
                    minimapCam.CopyFrom(main);
                minimapCam.targetTexture = minimapRT;
                minimapCam.stereoTargetEye = StereoTargetEyeMask.None;
                minimapCam.depth = (main != null ? main.depth : 0f) - 10f;
                int mask = main != null && main.cullingMask != 0 ? main.cullingMask : -1;
                minimapCam.cullingMask = mask & ~(1 << 19) & ~(1 << 5);
                minimapCam.clearFlags = CameraClearFlags.Color;
                minimapCam.backgroundColor = new Color(0.08f, 0.10f, 0.14f, 1f);
                minimapCam.nearClipPlane = 0.15f;
                minimapCam.farClipPlane = 60f;
                minimapCam.fieldOfView = 80f;

                UniversalAdditionalCameraData camData = minimapCamObj.GetComponent<UniversalAdditionalCameraData>() ?? minimapCamObj.AddComponent<UniversalAdditionalCameraData>();
                if (camData != null)
                {
                    camData.renderType = CameraRenderType.Base;
                    camData.allowXRRendering = false;
                    camData.renderShadows = false;
                    camData.renderPostProcessing = false;
                }
            }

            minimapObj = new GameObject("iiMenu_Minimap");
            Canvas canvas = minimapObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            CanvasScaler scaler = minimapObj.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 2f;
            RectTransform rootRect = minimapObj.GetComponent<RectTransform>();
            rootRect.sizeDelta = new Vector2(226f, 226f);

            GameObject frame = new GameObject("Frame");
            frame.transform.SetParent(minimapObj.transform, false);
            RectTransform frameRect = frame.AddComponent<RectTransform>();
            frameRect.sizeDelta = new Vector2(222f, 222f);
            Image frameImg = frame.AddComponent<Image>();
            frameImg.color = new Color32(14, 18, 24, 240);

            CreateMinimapColorBar(frame.transform, new Vector2(0f, 110f), new Vector2(222f, 2f), new Color32(70, 160, 255, 200));
            CreateMinimapColorBar(frame.transform, new Vector2(0f, -110f), new Vector2(222f, 2f), new Color32(50, 60, 75, 255));
            CreateMinimapColorBar(frame.transform, new Vector2(-110f, 0f), new Vector2(2f, 222f), new Color32(50, 60, 75, 255));
            CreateMinimapColorBar(frame.transform, new Vector2(110f, 0f), new Vector2(2f, 222f), new Color32(50, 60, 75, 255));

            GameObject mapBox = new GameObject("MapBox");
            mapBox.transform.SetParent(minimapObj.transform, false);
            RectTransform mapBoxRect = mapBox.AddComponent<RectTransform>();
            mapBoxRect.anchoredPosition = Vector2.zero;
            mapBoxRect.sizeDelta = new Vector2(216f, 216f);

            minimapRawImg = mapBox.AddComponent<RawImage>();
            minimapMat = new Material(Shader.Find("UI/Default") ?? SpritesDefaultShader)
            {
                mainTexture = minimapRT,
                color = Color.white
            };
            minimapRawImg.material = minimapMat;
            minimapRawImg.texture = minimapRT;

            minimapDangerAlert = new GameObject("DangerAlert");
            minimapDangerAlert.transform.SetParent(mapBox.transform, false);
            RectTransform alertRect = minimapDangerAlert.AddComponent<RectTransform>();
            alertRect.anchoredPosition = new Vector2(0f, -92f);
            alertRect.sizeDelta = new Vector2(204f, 22f);
            Image alertBg = minimapDangerAlert.AddComponent<Image>();
            alertBg.color = new Color(0.6f, 0f, 0f, 0.75f);

            GameObject alertTextObj = new GameObject("Text");
            alertTextObj.transform.SetParent(minimapDangerAlert.transform, false);
            RectTransform textRect = alertTextObj.AddComponent<RectTransform>();
            textRect.sizeDelta = new Vector2(204f, 22f);
            minimapDangerText = alertTextObj.AddComponent<TextMeshProUGUI>();
            minimapDangerText.fontSize = 12;
            minimapDangerText.enableAutoSizing = true;
            minimapDangerText.fontSizeMin = 8;
            minimapDangerText.fontSizeMax = 12;
            minimapDangerText.alignment = TextAlignmentOptions.Center;
            minimapDangerText.SafeSetFont(AgencyFB);
            minimapDangerAlert.SetActive(false);
        }

        private static GameObject CreateMinimapColorBar(Transform parent, Vector2 pos, Vector2 size, Color color)
        {
            GameObject bar = new GameObject("Bar");
            bar.transform.SetParent(parent, false);
            RectTransform rt = bar.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = bar.AddComponent<Image>();
            img.color = color;
            return bar;
        }

        private static readonly Dictionary<VRRig, GameObject> fovCones = new Dictionary<VRRig, GameObject>();
        private static Mesh fovConeMesh;
        private static Material fovConeMaterial;

        public static void FOVConeESP()
        {
            if (DoPerformanceCheck()) return;

            Vector3 localPos = GorillaTagger.Instance.headCollider != null ? GorillaTagger.Instance.headCollider.transform.position : Camera.main.transform.position;
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;

            List<VRRig> activeRigList = VRRigCache.ActiveRigs.Where(r => r != null && !r.isLocal).ToList();
            List<VRRig> toRemove = fovCones.Keys.Where(k => !activeRigList.Contains(k) || k == null).ToList();
            foreach (VRRig deadRig in toRemove)
            {
                if (fovCones.TryGetValue(deadRig, out GameObject go) && go != null)
                    Object.Destroy(go);
                fovCones.Remove(deadRig);
            }

            foreach (VRRig rig in activeRigList)
            {
                Transform head = rig.headMesh != null ? rig.headMesh.transform : rig.transform;
                Vector3 origin = head.position;
                Vector3 forward = head.forward;

                if (!fovCones.TryGetValue(rig, out GameObject coneObj) || coneObj == null)
                {
                    coneObj = CreateFOVConeObject();
                    fovCones[rig] = coneObj;
                }

                Vector3 toLocal = localPos - origin;
                float dist = toLocal.magnitude;
                float angle = Vector3.Angle(forward, toLocal.normalized);
                bool inAngle = dist <= 1.1f && angle <= 25f;
                bool inLoS = false;
                if (inAngle)
                    inLoS = !Physics.Raycast(origin, toLocal.normalized, dist, GTPlayer.Instance.locomotionEnabledLayers);
                bool detected = inAngle && inLoS;

                coneObj.transform.position = origin;
                coneObj.transform.rotation = Quaternion.LookRotation(forward);
                coneObj.layer = hoc ? 19 : 0;

                Renderer r = coneObj.GetComponent<MeshRenderer>();
                LineRenderer lr = coneObj.GetComponent<LineRenderer>();

                if (detected)
                {
                    float pulse = 0.55f + 0.25f * Mathf.Sin(Time.time * 12f);
                    Color alertColor = new Color(1f, 0.05f, 0.05f, pulse);
                    r.material.color = alertColor;
                    if (lr != null)
                    {
                        lr.startColor = Color.red;
                        lr.endColor = Color.red;
                    }
                    LineRenderer tracer = GetLineRender();
                    tracer.startColor = Color.red;
                    tracer.endColor = Color.red;
                    tracer.startWidth = 0.02f;
                    tracer.endWidth = 0.02f;
                    tracer.SetPosition(0, origin);
                    tracer.SetPosition(1, localPos);
                }
                else
                {
                    Color normalColor = new Color(1f, 0.12f, 0.12f, 0.16f);
                    r.material.color = normalColor;
                    if (lr != null)
                    {
                        lr.startColor = new Color(1f, 0.2f, 0.2f, 0.35f);
                        lr.endColor = new Color(1f, 0.2f, 0.2f, 0.35f);
                    }
                }
            }
        }

        public static void DisableFOVConeESP()
        {
            foreach (KeyValuePair<VRRig, GameObject> kvp in fovCones)
            {
                if (kvp.Value != null)
                    Object.Destroy(kvp.Value);
            }
            fovCones.Clear();
            fovConeMesh = null;
        }

        private static GameObject CreateFOVConeObject()
        {
            GameObject coneObj = new GameObject("FOVCone");
            MeshFilter mf = coneObj.AddComponent<MeshFilter>();
            mf.mesh = GetOrCreateFOVConeMesh();

            if (fovConeMaterial == null)
            {
                Shader shader = UrpUnlitShader;
                if (shader == null) shader = GuiTextShader;
                fovConeMaterial = new Material(shader);
                fovConeMaterial.SetFloat("_Surface", 1);
                fovConeMaterial.SetFloat("_Blend", 0);
                fovConeMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                fovConeMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                fovConeMaterial.SetFloat("_ZWrite", 0);
                fovConeMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                fovConeMaterial.renderQueue = (int)RenderQueue.Transparent;
            }

            MeshRenderer mr = coneObj.AddComponent<MeshRenderer>();
            mr.material = new Material(fovConeMaterial);

            LineRenderer lr = coneObj.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.material = new Material(fovConeMaterial);
            lr.startWidth = 0.004f;
            lr.endWidth = 0.004f;

            float length = 1.0f;
            float radius = length * Mathf.Tan(24f * Mathf.Deg2Rad);
            int segments = 16;
            List<Vector3> pts = new List<Vector3>();
            pts.Add(Vector3.zero);
            for (int i = 0; i <= segments; i++)
            {
                float rad = ((i % segments) / (float)segments) * Mathf.PI * 2f;
                pts.Add(new Vector3(Mathf.Cos(rad) * radius, Mathf.Sin(rad) * radius, length));
            }
            pts.Add(Vector3.zero);
            lr.positionCount = pts.Count;
            lr.SetPositions(pts.ToArray());

            return coneObj;
        }

        private static Mesh GetOrCreateFOVConeMesh()
        {
            if (fovConeMesh != null) return fovConeMesh;
            fovConeMesh = new Mesh();
            float length = 1.0f;
            float radius = length * Mathf.Tan(24f * Mathf.Deg2Rad);
            int segments = 16;
            Vector3[] vertices = new Vector3[segments + 1];
            vertices[0] = Vector3.zero;
            for (int i = 0; i < segments; i++)
            {
                float rad = (i / (float)segments) * Mathf.PI * 2f;
                vertices[i + 1] = new Vector3(Mathf.Cos(rad) * radius, Mathf.Sin(rad) * radius, length);
            }
            int[] triangles = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                triangles[i * 6] = 0;
                triangles[i * 6 + 1] = i + 1;
                triangles[i * 6 + 2] = next + 1;

                triangles[i * 6 + 3] = 0;
                triangles[i * 6 + 4] = next + 1;
                triangles[i * 6 + 5] = i + 1;
            }
            fovConeMesh.vertices = vertices;
            fovConeMesh.triangles = triangles;
            fovConeMesh.RecalculateNormals();
            return fovConeMesh;
        }

        private static GameObject monkeMirrorQuad;
        private static Camera monkeMirrorCam;
        private static RenderTexture monkeMirrorTex;

        public static void Enable_MonkeMirror()
        {
            if (monkeMirrorQuad != null) return;
            Transform head = GorillaLocomotion.GTPlayer.Instance.headCollider.transform;
            monkeMirrorQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            monkeMirrorQuad.name = "iiMenu_MonkeMirror";
            Object.Destroy(monkeMirrorQuad.GetComponent<Collider>());
            monkeMirrorQuad.transform.SetPositionAndRotation(head.position + head.forward * 1.2f - head.up * 0.1f, Quaternion.LookRotation(head.forward));
            monkeMirrorQuad.transform.localScale = new Vector3(0.85f, 1.15f, 1f);

            monkeMirrorTex = new RenderTexture(512, 512, 24);
            Renderer renderer = monkeMirrorQuad.GetComponent<Renderer>();
            renderer.material = new Material(UrpUnlitShader ?? Shader.Find("Unlit/Texture")) { mainTexture = monkeMirrorTex };
            renderer.material.mainTextureScale = new Vector2(-1f, 1f);
            renderer.material.mainTextureOffset = new Vector2(1f, 0f);

            GameObject camObject = new GameObject("iiMenu_MonkeMirrorCam");
            camObject.transform.SetParent(monkeMirrorQuad.transform, false);
            camObject.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            monkeMirrorCam = camObject.AddComponent<Camera>();
            monkeMirrorCam.targetTexture = monkeMirrorTex;
            monkeMirrorCam.cullingMask = ~0;
            monkeMirrorCam.transform.LookAt(head.position);

            GameObject border = new GameObject("Outline");
            border.transform.SetParent(monkeMirrorQuad.transform, false);
            LineRenderer lr = border.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 4;
            lr.startWidth = 0.02f;
            lr.endWidth = 0.02f;
            lr.material = new Material(SpritesDefaultShader);
            lr.material.color = backgroundColor.GetCurrentColor();
            lr.SetPosition(0, new Vector3(-0.5f, -0.5f, -0.002f));
            lr.SetPosition(1, new Vector3(0.5f, -0.5f, -0.002f));
            lr.SetPosition(2, new Vector3(0.5f, 0.5f, -0.002f));
            lr.SetPosition(3, new Vector3(-0.5f, 0.5f, -0.002f));
        }

        public static void Disable_MonkeMirror()
        {
            if (monkeMirrorCam != null) Object.Destroy(monkeMirrorCam.gameObject);
            if (monkeMirrorQuad != null) Object.Destroy(monkeMirrorQuad);
            if (monkeMirrorTex != null) monkeMirrorTex.Release();
            monkeMirrorCam = null;
            monkeMirrorQuad = null;
            monkeMirrorTex = null;
        }

        private static readonly Dictionary<VRRig, GameObject> micBars = new Dictionary<VRRig, GameObject>();

        public static void Enable_MicBars()
        {
            if (micBars.Count > 0)
                Disable_MicBars();
        }

        public static void Disable_MicBars()
        {
            foreach (KeyValuePair<VRRig, GameObject> bar in micBars)
                Object.Destroy(bar.Value);

            micBars.Clear();
        }

        public static void MicBarsUpdate()
        {
            if (!SceneReady())
                return;

            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;

            List<KeyValuePair<VRRig, GameObject>> barCopy = micBars.ToList();
            foreach (var bar in barCopy.Where(bar => !VRRigCache.ActiveRigs.Contains(bar.Key)))
            {
                Object.Destroy(bar.Value);
                micBars.Remove(bar.Key);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                try
                {
                    float loudness = 0f;
                    GorillaSpeakerLoudness speaker = vrrig.GetComponent<GorillaSpeakerLoudness>();
                    if (speaker != null && speaker.IsSpeaking)
                        loudness = Mathf.Clamp01(speaker.LoudnessNormalized);

                    if (!micBars.TryGetValue(vrrig, out GameObject barObject) || barObject == null)
                    {
                        if (loudness <= 0.001f)
                            continue;

                        barObject = new GameObject("iiMenu_MicBar");

                        GameObject background = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        Object.Destroy(background.GetComponent<Collider>());
                        background.name = "bg";
                        background.transform.SetParent(barObject.transform, false);
                        background.transform.localScale = new Vector3(0.6f, 0.075f, 1f);
                        background.GetComponent<Renderer>().material.shader = GetVisualShader();
                        background.GetComponent<Renderer>().material.color = new Color(0f, 0f, 0f, 0.6f);

                        GameObject fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        Object.Destroy(fill.GetComponent<Collider>());
                        fill.name = "fill";
                        fill.transform.SetParent(barObject.transform, false);
                        fill.GetComponent<Renderer>().material.shader = GetVisualShader();

                        micBars[vrrig] = barObject;
                    }

                    if (loudness <= 0.001f)
                    {
                        barObject.SetActive(false);
                        continue;
                    }

                    barObject.SetActive(true);
                    barObject.layer = hoc ? 19 : 0;

                    Transform backgroundTransform = barObject.transform.Find("bg");
                    Transform fillTransform = barObject.transform.Find("fill");

                    backgroundTransform.gameObject.layer = hoc ? 19 : 0;
                    fillTransform.gameObject.layer = hoc ? 19 : 0;

                    fillTransform.GetComponent<Renderer>().material.color = Color.Lerp(Color.green, Color.red, loudness);
                    fillTransform.localScale = new Vector3(0.56f * loudness, 0.045f, 1f);
                    fillTransform.localPosition = new Vector3(-0.28f + 0.28f * loudness, 0f, -0.01f);

                    barObject.transform.localScale = Vector3.one * vrrig.scaleFactor;
                    barObject.transform.position = vrrig.headMesh.transform.position + Vector3.up * (0.5f * vrrig.scaleFactor);
                    barObject.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                    barObject.transform.Rotate(0f, 180f, 0f);
                }
                catch { }
            }
        }

        private static GameObject proximityCanvasObject;
        private static Image proximityImage;
        private static Material proximityMaterial;
        private static Texture2D proximityTexture;

        public static void Enable_ProximityAlert()
        {
            if (proximityCanvasObject != null)
                return;

            proximityCanvasObject = new GameObject("iiMenu_ProximityAlert");
            Canvas canvas = proximityCanvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;

            GameObject vignette = new GameObject("Vignette");
            vignette.transform.SetParent(proximityCanvasObject.transform, false);
            RectTransform rect = vignette.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            if (proximityTexture == null)
                proximityTexture = CreateVignetteTexture();

            proximityMaterial = new Material(Shader.Find("UI/Default") ?? SpritesDefaultShader)
            {
                mainTexture = proximityTexture
            };

            proximityImage = vignette.AddComponent<Image>();
            proximityImage.material = proximityMaterial;
            proximityImage.color = new Color(1f, 0f, 0f, 0f);
            proximityImage.raycastTarget = false;
        }

        public static void Disable_ProximityAlert()
        {
            if (proximityCanvasObject != null)
                Object.Destroy(proximityCanvasObject);

            if (proximityMaterial != null)
                Object.Destroy(proximityMaterial);

            if (proximityTexture != null)
                Object.Destroy(proximityTexture);

            proximityCanvasObject = null;
            proximityImage = null;
            proximityMaterial = null;
            proximityTexture = null;
        }

        private static Texture2D CreateVignetteTexture()
        {
            Texture2D texture = new Texture2D(64, 64, TextureFormat.ARGB32, false);

            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float edge = Mathf.Max(Mathf.Abs(x / 63f - 0.5f), Mathf.Abs(y / 63f - 0.5f)) * 2f;
                    texture.SetPixel(x, y, new Color(1f, 0f, 0f, Mathf.Clamp01((edge - 0.35f) / 0.65f)));
                }
            }

            texture.Apply();
            return texture;
        }

        public static void ProximityAlertUpdate()
        {
            if (!SceneReady())
                return;

            if (proximityCanvasObject == null || proximityImage == null)
                Enable_ProximityAlert();

            if (proximityImage == null)
                return;

            Transform head = GorillaTagger.Instance.headCollider.transform;
            float closest = float.MaxValue;

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (vrrig.isLocal)
                    continue;

                Vector3 toRig = vrrig.transform.position - head.position;
                float distance = toRig.magnitude;

                if (distance > 2f || distance <= 0.001f)
                    continue;

                if (Vector3.Dot(head.forward, toRig / distance) < 0f && distance < closest)
                    closest = distance;
            }

            float target = closest < float.MaxValue ? 1f - closest / 2f : 0f;
            Color color = proximityImage.color;
            color.a = Mathf.Lerp(color.a, target, Mathf.Clamp01(Time.deltaTime * 12f));
            proximityImage.color = color;
        }

        private static readonly Dictionary<int, Queue<Vector3>> ghostTrailHistory = new Dictionary<int, Queue<Vector3>>();
        private static readonly List<GameObject> ghostTrailPool = new List<GameObject>();
        private static Material ghostTrailMaterial;
        private static float ghostTrailLastRecord;

        public static void Enable_GhostTrail()
        {
            if (ghostTrailPool.Count > 0)
                Disable_GhostTrail();
        }

        public static void Disable_GhostTrail()
        {
            foreach (GameObject sphere in ghostTrailPool)
            {
                if (sphere != null)
                    Object.Destroy(sphere);
            }

            ghostTrailPool.Clear();
            ghostTrailHistory.Clear();

            if (ghostTrailMaterial != null)
                Object.Destroy(ghostTrailMaterial);

            ghostTrailMaterial = null;
            ghostTrailLastRecord = 0f;
        }

        public static void GhostTrailUpdate()
        {
            if (!SceneReady(true))
                return;

            ghostTrailPool.RemoveAll(sphere => sphere == null);

            if (Time.time - ghostTrailLastRecord >= 0.5f)
            {
                ghostTrailLastRecord = Time.time;

                foreach (VRRig vrrig in VRRigCache.ActiveRigs)
                {
                    if (vrrig.isLocal)
                        continue;

                    int rigId = vrrig.GetInstanceID();
                    if (!ghostTrailHistory.TryGetValue(rigId, out Queue<Vector3> history))
                    {
                        history = new Queue<Vector3>();
                        ghostTrailHistory.Add(rigId, history);
                    }

                    history.Enqueue(vrrig.transform.position);
                    while (history.Count > 30)
                        history.Dequeue();
                }
            }

            if (ghostTrailMaterial == null)
            {
                ghostTrailMaterial = new Material(GetVisualShader());
                ghostTrailMaterial.color = new Color(1f, 1f, 1f, 0.15f);
            }

            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            int used = 0;

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (vrrig.isLocal || used >= 60)
                    continue;

                if (!ghostTrailHistory.TryGetValue(vrrig.GetInstanceID(), out Queue<Vector3> history) || history.Count < 7)
                    continue;

                Vector3 delayedPosition = history.ToArray()[history.Count - 7];

                if (used >= ghostTrailPool.Count)
                {
                    GameObject pooled = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(pooled.GetComponent<Collider>());
                    pooled.GetComponent<Renderer>().material = ghostTrailMaterial;
                    pooled.SetActive(false);
                    ghostTrailPool.Add(pooled);
                }

                GameObject sphere = ghostTrailPool[used];
                sphere.SetActive(true);
                sphere.transform.position = delayedPosition;
                sphere.transform.localScale = Vector3.one * (0.25f * vrrig.scaleFactor);
                sphere.layer = hoc ? 19 : 0;

                used++;
            }

            for (int i = used; i < ghostTrailPool.Count; i++)
                ghostTrailPool[i].SetActive(false);
        }

        private static readonly List<Transform> beeTargets = new List<Transform>();
        private static readonly List<LineRenderer> beeLines = new List<LineRenderer>();
        private static readonly List<GameObject> beeLabels = new List<GameObject>();
        private static float nextBeeScan;

        public static void Enable_BeeESP()
        {
            nextBeeScan = 0f;
        }

        public static void Disable_BeeESP()
        {
            foreach (LineRenderer line in beeLines)
            {
                if (line != null)
                    Object.Destroy(line.gameObject);
            }

            foreach (GameObject label in beeLabels)
            {
                if (label != null)
                    Object.Destroy(label);
            }

            beeLines.Clear();
            beeLabels.Clear();
            beeTargets.Clear();
            nextBeeScan = 0f;
        }

        public static void BeeESPUpdate()
        {
            if (!SceneReady(true) || iiMenu.Menu.Main.MainCam == null)
                return;

            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool tt = Buttons.GetIndex("Transparent Theme").enabled;

            Color beeColor = Color.yellow;
            if (tt)
                beeColor.a = 0.5f;

            if (Time.time >= nextBeeScan)
            {
                nextBeeScan = Time.time + 0.5f;

                beeTargets.Clear();
                foreach (BeeSwarmManager manager in GetAllType<BeeSwarmManager>())
                {
                    List<AnimatedBee> bees = Traverse.Create(manager).Field("bees").GetValue<List<AnimatedBee>>();
                    if (bees == null)
                        continue;

                    foreach (AnimatedBee bee in bees)
                    {
                        if (bee.visual != null)
                            beeTargets.Add(bee.visual.transform);
                    }
                }

                while (beeLines.Count > beeTargets.Count)
                {
                    int last = beeLines.Count - 1;
                    Object.Destroy(beeLines[last].gameObject);
                    Object.Destroy(beeLabels[last]);
                    beeLines.RemoveAt(last);
                    beeLabels.RemoveAt(last);
                }

                while (beeLines.Count < beeTargets.Count)
                {
                    GameObject lineObject = new GameObject("iiMenu_BeeLine");
                    LineRenderer line = lineObject.AddComponent<LineRenderer>();
                    if (smoothLines)
                    {
                        line.numCapVertices = 10;
                        line.numCornerVertices = 5;
                    }
                    line.material.shader = GuiTextShader;
                    line.startWidth = 0.01f;
                    line.endWidth = 0.01f;
                    line.positionCount = 2;
                    line.useWorldSpace = true;
                    beeLines.Add(line);

                    GameObject label = new GameObject("iiMenu_BeeLabel");
                    label.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                    TextMeshPro text = label.AddComponent<TextMeshPro>();
                    text.fontSize = 2.4f;
                    text.alignment = TextAlignmentOptions.Center;
                    text.color = Color.yellow;
                    text.SafeSetText("BEES");
                    text.SafeSetFontStyle(activeFontStyle);
                    text.SafeSetFont(activeFont);
                    beeLabels.Add(label);
                }
            }

            Vector3 origin = GorillaTagger.Instance.headCollider.transform.position;

            for (int i = 0; i < beeTargets.Count; i++)
            {
                LineRenderer line = beeLines[i];
                GameObject label = beeLabels[i];
                Transform target = beeTargets[i];

                if (line == null || label == null)
                    continue;

                if (target == null)
                {
                    line.enabled = false;
                    label.SetActive(false);
                    continue;
                }

                if (hoc)
                {
                    line.gameObject.layer = 19;
                    label.layer = 19;
                }

                line.enabled = true;
                label.SetActive(true);

                line.startColor = beeColor;
                line.endColor = beeColor;

                line.SetPosition(0, origin);
                line.SetPosition(1, target.position);

                label.transform.position = target.position + Vector3.up * 0.25f;
                label.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                label.transform.Rotate(0f, 180f, 0f);
            }
        }

        private static GameObject eventLabel;
        private static string eventText;
        private static float nextEventRefresh;

        public static void Enable_EventESP()
        {
            nextEventRefresh = 0f;
        }

        public static void Disable_EventESP()
        {
            if (eventLabel != null)
                Object.Destroy(eventLabel);

            eventLabel = null;
            eventText = null;
            nextEventRefresh = 0f;

            NotificationManager.information.Remove("Scheduled Event");
        }

        public static void EventESPUpdate()
        {
            if (!SceneReady() || iiMenu.Menu.Main.MainCam == null)
                return;

            if (Time.time >= nextEventRefresh)
            {
                nextEventRefresh = Time.time + 1f;
                eventText = BuildEventInfoText();
            }

            if (string.IsNullOrEmpty(eventText))
                return;

            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;

            if (GorillaComputer.instance != null)
            {
                NotificationManager.information.Remove("Scheduled Event");

                if (eventLabel == null)
                {
                    eventLabel = new GameObject("iiMenu_EventLabel");
                    eventLabel.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                    TextMeshPro text = eventLabel.AddComponent<TextMeshPro>();
                    text.fontSize = 2.4f;
                    text.alignment = TextAlignmentOptions.Center;
                    text.color = Color.white;
                    text.SafeSetFontStyle(activeFontStyle);
                    text.SafeSetFont(activeFont);
                }

                eventLabel.layer = hoc ? 19 : 0;

                TextMeshPro label = eventLabel.GetComponent<TextMeshPro>();
                label.SafeSetText(eventText);

                eventLabel.transform.position = GorillaComputer.instance.transform.position + Vector3.up * 1.25f;
                eventLabel.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                eventLabel.transform.Rotate(0f, 180f, 0f);
            }
            else
            {
                if (eventLabel != null)
                {
                    Object.Destroy(eventLabel);
                    eventLabel = null;
                }

                NotificationManager.information["Scheduled Event"] = eventText.Replace("\n", " | ");
            }
        }

        private static string BuildEventInfoText()
        {
            GorillaNetworking.ScheduledEvents.ScheduledEventManager manager = GorillaNetworking.ScheduledEvents.ScheduledEventManager.Instance;
            if (manager == null)
                return "<color=yellow><b>Scheduled Event</b></color>\nManager unavailable";

            string eventName = Traverse.Create(manager).Field("titleDataKey").GetValue<string>();
            if (string.IsNullOrEmpty(eventName))
                eventName = "Scheduled Event";

            var phase = manager.CurrentPhase;

            string status;
            if (!manager.IsResolved || !manager.DataReady)
                status = "Waiting for data...";
            else if (phase == GorillaNetworking.ScheduledEvents.ScheduledEventPhase.During)
                status = "Event in progress";
            else if (manager.HasEvent)
                status = $"Starts in {manager.SecondsUntilEventStart:F0}s";
            else
                status = "No event scheduled";

            return $"<color=yellow><b>{eventName}</b></color>\nPhase: {phase}\n{status}";
        }

        private static Color savedImpossibleSourceColor;
        private static bool hasSavedImpossibleSourceColor;

        private static Color ComputeImpossibleColor(Color baseColor)
        {
            if (baseColor.r <= 0.05f && baseColor.g <= 0.05f && baseColor.b <= 0.05f)
                return new Color(-50f, -50f, -50f, 1f);

            float r = baseColor.r <= 0.05f ? -50f : baseColor.r * 999f;
            float g = baseColor.g <= 0.05f ? -50f : baseColor.g * 999f;
            float b = baseColor.b <= 0.05f ? -50f : baseColor.b * 999f;
            return new Color(r, g, b, 1f);
        }

        private static void ApplyLocalImpossibleColor(Color c)
        {
            if (GorillaTagger.Instance != null)
                GorillaTagger.Instance.UpdateColor(c.r, c.g, c.b);

            if (VRRig.LocalRig != null)
            {
                VRRig.LocalRig.InitializeNoobMaterialLocal(c.r, c.g, c.b);
                VRRig.LocalRig.playerColor = c;
                if (VRRig.LocalRig.mainSkin != null && VRRig.LocalRig.mainSkin.material != null)
                    VRRig.LocalRig.mainSkin.material.color = c;
            }
        }

        public static void ImpossibleColorCode()
        {
            float r = PlayerPrefs.GetFloat("redValue", VRRig.LocalRig != null ? Mathf.Clamp01(VRRig.LocalRig.playerColor.r) : 0f);
            float g = PlayerPrefs.GetFloat("greenValue", VRRig.LocalRig != null ? Mathf.Clamp01(VRRig.LocalRig.playerColor.g) : 0f);
            float b = PlayerPrefs.GetFloat("blueValue", VRRig.LocalRig != null ? Mathf.Clamp01(VRRig.LocalRig.playerColor.b) : 0f);
            Color currentPrefColor = new Color(r, g, b, 1f);

            if (!hasSavedImpossibleSourceColor || currentPrefColor != savedImpossibleSourceColor)
            {
                savedImpossibleSourceColor = currentPrefColor;
                hasSavedImpossibleSourceColor = true;
            }

            ApplyLocalImpossibleColor(ComputeImpossibleColor(savedImpossibleSourceColor));
        }

        public static void DisableImpossibleColorCode()
        {
            if (!hasSavedImpossibleSourceColor)
                return;

            ApplyLocalImpossibleColor(savedImpossibleSourceColor);
            hasSavedImpossibleSourceColor = false;
        }

        private class EchoPulse
        {
            public LineRenderer line;
            public Vector3 origin;
            public Vector3 normal;
            public float spawnTime;
            public float maxRadius;
            public Color baseColor;
            public bool active;
        }

        private static GameObject echoVeil;
        private static Material echoVeilMat;
        private static GameObject echoPoolHolder;
        private static readonly List<EchoPulse> echoPulses = new List<EchoPulse>();
        private static readonly Dictionary<VRRig, SkinnedOutlineRenderer> echoOutlines = new Dictionary<VRRig, SkinnedOutlineRenderer>();
        private static readonly Dictionary<VRRig, float> echoLastRigPulse = new Dictionary<VRRig, float>();
        private static readonly Dictionary<VRRig, AudioSource[]> echoRigAudioCache = new Dictionary<VRRig, AudioSource[]>();
        private static readonly Dictionary<VRRig, GorillaSpeakerLoudness> echoRigSpeakerCache = new Dictionary<VRRig, GorillaSpeakerLoudness>();
        private static readonly List<VRRig> echoRemoveBuffer = new List<VRRig>();
        private static bool echoLeftWasTouching;
        private static bool echoRightWasTouching;
        private static float echoLocalNextVoicePulse;
        private const int EchoRingSegments = 24;

        private static void EnsureEchoPools()
        {
            if (echoPoolHolder != null)
                return;

            echoPoolHolder = new GameObject("iiMenu_EchoPool");
            for (int i = 0; i < 24; i++)
            {
                GameObject go = new GameObject("EchoPulse");
                go.transform.SetParent(echoPoolHolder.transform, false);
                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.loop = true;
                lr.positionCount = EchoRingSegments;
                lr.startWidth = 0.035f;
                lr.endWidth = 0.035f;
                lr.material = new Material(GuiTextShader) { renderQueue = 4000 };
                go.SetActive(false);
                echoPulses.Add(new EchoPulse { line = lr });
            }
        }

        private static void EmitEchoPulse(Vector3 origin, Vector3 normal, Color color, float maxRadius, bool hoc)
        {
            EnsureEchoPools();
            int layer = hoc ? 19 : 0;

            for (int i = 0; i < echoPulses.Count; i++)
            {
                EchoPulse p = echoPulses[i];
                if (!p.active)
                {
                    p.active = true;
                    p.origin = origin;
                    p.normal = normal.sqrMagnitude > 0.01f ? normal.normalized : Vector3.up;
                    p.spawnTime = Time.time;
                    p.maxRadius = maxRadius;
                    p.baseColor = color;
                    p.line.gameObject.layer = layer;
                    p.line.gameObject.SetActive(true);
                    break;
                }
            }
        }

        private static float GetRigSoundEnergy(VRRig rig)
        {
            if (!echoRigSpeakerCache.TryGetValue(rig, out GorillaSpeakerLoudness speaker) || speaker == null)
            {
                speaker = rig.GetComponent<GorillaSpeakerLoudness>();
                echoRigSpeakerCache[rig] = speaker;
            }
            float voice = speaker != null ? speaker.Loudness : 0f;

            if (!echoRigAudioCache.TryGetValue(rig, out AudioSource[] sources) || sources == null)
            {
                sources = rig.GetComponentsInChildren<AudioSource>(false);
                echoRigAudioCache[rig] = sources;
            }

            float sfx = 0f;
            for (int i = 0; i < sources.Length; i++)
            {
                AudioSource src = sources[i];
                if (src != null && src.isPlaying && src.volume > 0.01f && (speaker == null || src.gameObject != speaker.gameObject))
                {
                    sfx = Mathf.Max(sfx, Mathf.Clamp01(src.volume));
                }
            }

            return Mathf.Clamp01(Mathf.Max(voice * 6f, sfx));
        }

        public static void Echolocation()
        {
            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            Camera mainCam = MainCam != null ? MainCam : Camera.main;

            if (mainCam != null)
            {
                if (echoVeil == null)
                {
                    echoVeil = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    echoVeil.name = "iiMenu_EchoVeil";
                    Object.Destroy(echoVeil.GetComponent<Collider>());
                    echoVeil.transform.SetParent(mainCam.transform, false);
                    echoVeil.transform.localPosition = Vector3.zero;
                    echoVeil.transform.localScale = Vector3.one * 0.7f;

                    echoVeilMat = new Material(UrpUnlitShader)
                    {
                        color = Color.black,
                        renderQueue = 2900
                    };
                    if (echoVeilMat.HasProperty("_BaseColor"))
                        echoVeilMat.SetColor("_BaseColor", Color.black);
                    if (echoVeilMat.HasProperty("_Cull"))
                        echoVeilMat.SetFloat("_Cull", 1f);

                    MeshFilter mf = echoVeil.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        Mesh inverted = Object.Instantiate(mf.sharedMesh);
                        int[] tris = inverted.triangles;
                        for (int i = 0; i + 2 < tris.Length; i += 3)
                        {
                            int tmp = tris[i + 1];
                            tris[i + 1] = tris[i + 2];
                            tris[i + 2] = tmp;
                        }
                        inverted.triangles = tris;
                        mf.sharedMesh = inverted;
                    }

                    Renderer veilRenderer = echoVeil.GetComponent<Renderer>();
                    if (veilRenderer != null)
                        veilRenderer.sharedMaterial = echoVeilMat;
                }

                echoVeil.layer = hoc ? 19 : 0;
                bool showVeil = menu == null;
                if (echoVeil.activeSelf != showVeil)
                    echoVeil.SetActive(showVeil);
            }

            if (GTPlayer.Instance != null)
            {
                bool leftTouch = GTPlayer.Instance.IsHandTouching(true);
                bool rightTouch = GTPlayer.Instance.IsHandTouching(false);
                if (leftTouch && !echoLeftWasTouching && GorillaTagger.Instance != null)
                    EmitEchoPulse(GorillaTagger.Instance.leftHandTransform.position, Vector3.up, new Color(0.25f, 0.9f, 1f), 6.5f, hoc);
                if (rightTouch && !echoRightWasTouching && GorillaTagger.Instance != null)
                    EmitEchoPulse(GorillaTagger.Instance.rightHandTransform.position, Vector3.up, new Color(0.25f, 0.9f, 1f), 6.5f, hoc);
                echoLeftWasTouching = leftTouch;
                echoRightWasTouching = rightTouch;
            }

            if (VRRig.LocalRig != null && Time.time > echoLocalNextVoicePulse)
            {
                float selfSound = GetRigSoundEnergy(VRRig.LocalRig);
                if (selfSound > 0.15f)
                {
                    echoLocalNextVoicePulse = Time.time + 0.3f;
                    EmitEchoPulse(VRRig.LocalRig.transform.position, Vector3.up, new Color(0.25f, 0.9f, 1f), Mathf.Lerp(4f, 8.5f, selfSound), hoc);
                }
            }

            echoRemoveBuffer.Clear();
            foreach (KeyValuePair<VRRig, SkinnedOutlineRenderer> kv in echoOutlines)
            {
                if (kv.Key == null || !VRRigCache.ActiveRigs.Contains(kv.Key) || kv.Value == null)
                {
                    if (kv.Value != null)
                        Object.Destroy(kv.Value);
                    echoRemoveBuffer.Add(kv.Key);
                }
            }
            for (int i = 0; i < echoRemoveBuffer.Count; i++)
            {
                echoOutlines.Remove(echoRemoveBuffer[i]);
                echoRigAudioCache.Remove(echoRemoveBuffer[i]);
                echoRigSpeakerCache.Remove(echoRemoveBuffer[i]);
                echoLastRigPulse.Remove(echoRemoveBuffer[i]);
            }

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (vrrig == null || vrrig.isLocal || vrrig.mainSkin == null)
                    continue;

                if (!echoOutlines.TryGetValue(vrrig, out SkinnedOutlineRenderer outline) || outline == null)
                {
                    outline = vrrig.mainSkin.AddComponent<SkinnedOutlineRenderer>();
                    echoOutlines[vrrig] = outline;
                }

                float energy = GetRigSoundEnergy(vrrig);
                Color rigColor = vrrig.IsTagged()
                    ? Color.Lerp(new Color(0.45f, 0.06f, 0.06f), new Color(1f, 0.25f, 0.15f), energy)
                    : Color.Lerp(new Color(0.06f, 0.32f, 0.45f), new Color(0.35f, 0.95f, 1f), energy);

                outline.SetStyle(rigColor, hoc, energy < 0.15f);

                if (energy > 0.15f && (!echoLastRigPulse.TryGetValue(vrrig, out float nextPulse) || Time.time >= nextPulse))
                {
                    echoLastRigPulse[vrrig] = Time.time + 0.3f;
                    EmitEchoPulse(vrrig.transform.position, Vector3.up, rigColor, Mathf.Lerp(4.5f, 9f, energy), hoc);
                }
            }

            float now = Time.time;
            for (int i = 0; i < echoPulses.Count; i++)
            {
                EchoPulse p = echoPulses[i];
                if (!p.active)
                    continue;

                float t = (now - p.spawnTime) / 1.1f;
                if (t >= 1f)
                {
                    p.active = false;
                    p.line.gameObject.SetActive(false);
                    continue;
                }

                float radius = Mathf.Lerp(0.25f, p.maxRadius, 1f - (1f - t) * (1f - t));
                Color c = p.baseColor;
                c.a = (1f - t) * 0.85f;
                p.line.material.color = c;

                Vector3 u = Vector3.Cross(p.normal, Vector3.right);
                if (u.sqrMagnitude < 0.01f)
                    u = Vector3.Cross(p.normal, Vector3.forward);
                u.Normalize();
                Vector3 v = Vector3.Cross(p.normal, u).normalized;

                for (int s = 0; s < EchoRingSegments; s++)
                {
                    float ang = s * (Mathf.PI * 2f / EchoRingSegments);
                    p.line.SetPosition(s, p.origin + (u * Mathf.Cos(ang) + v * Mathf.Sin(ang)) * radius);
                }
            }
        }

        public static void DisableEcholocation()
        {
            if (echoVeil != null)
                Object.Destroy(echoVeil);
            echoVeil = null;

            foreach (KeyValuePair<VRRig, SkinnedOutlineRenderer> kv in echoOutlines)
                if (kv.Value != null)
                    Object.Destroy(kv.Value);
            echoOutlines.Clear();
            echoLastRigPulse.Clear();
            echoRigAudioCache.Clear();
            echoRigSpeakerCache.Clear();

            if (echoPoolHolder != null)
                Object.Destroy(echoPoolHolder);
            echoPoolHolder = null;
            echoPulses.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> lastSeenNameTags = new Dictionary<VRRig, GameObject>();

        public static void LastSeenNameTags()
        {
            if (DoPerformanceCheck())
                return;

            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;

            List<KeyValuePair<VRRig, GameObject>> tagsCopy = lastSeenNameTags.ToList();
            foreach (var tag in tagsCopy.Where(tag => !VRRigCache.ActiveRigs.Contains(tag.Key)))
            {
                Object.Destroy(tag.Value);
                lastSeenNameTags.Remove(tag.Key);
            }

            string room = PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null
                ? PhotonNetwork.CurrentRoom.Name : "";

            foreach (VRRig vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal || selfNameTag))
            {
                try
                {
                    if (!lastSeenNameTags.ContainsKey(vrrig))
                    {
                        GameObject go = new GameObject("iiMenu_LastSeenTag");
                        go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
                        tmp.fontSize = 4.8f;
                        tmp.alignment = TextAlignmentOptions.Center;

                        lastSeenNameTags.Add(vrrig, go);
                    }

                    PlayerDatabase.RecordSeen(vrrig, room);

                    GameObject nameTag = lastSeenNameTags[vrrig];
                    nameTag.layer = hoc ? 19 : 0;
                    TextMeshPro tmp2 = nameTag.GetOrAddComponent<TextMeshPro>();

                    if (NameTagOptimize())
                    {
                        NetPlayer player = GetPlayerFromVRRig(vrrig);
                        string seen = PlayerDatabase.GetLastSeenDisplay(player != null ? player.UserId : null);
                        tmp2.SafeSetText(seen != null ? $"SEEN: {seen}" : "SEEN: -");
                        tmp2.color = vrrig.GetColor();
                        tmp2.SafeSetFontStyle(activeFontStyle);
                        tmp2.SafeSetFont(activeFont);
                    }

                    nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;
                    nameTag.transform.position = GetNameTagPosition(vrrig);
                    nameTag.transform.LookAt(Main.MainCam.transform.position);
                    nameTag.transform.Rotate(0f, 180f, 0f);
                }
                catch { }
            }
        }

        public static void DisableLastSeenNameTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> tag in lastSeenNameTags)
                Object.Destroy(tag.Value);

            lastSeenNameTags.Clear();
        }

        private static readonly List<GameObject> arrowPool = new List<GameObject>();
        private static GameObject arrowHolder;
        public static bool isArrowRenderQueued;

        private static GameObject GetArrow()
        {
            if (arrowHolder == null)
            {
                arrowHolder = new GameObject("iiMenu_ArrowHolder");
            }

            if (Main.MainCam != null && arrowHolder.transform.parent != Main.MainCam.transform)
            {
                arrowHolder.transform.SetParent(Main.MainCam.transform, false);
                arrowHolder.transform.localPosition = Vector3.zero;
                arrowHolder.transform.localRotation = Quaternion.identity;
            }

            foreach (GameObject pooled in arrowPool)
            {
                if (pooled == null || pooled.activeInHierarchy)
                    continue;

                pooled.SetActive(true);
                return pooled;
            }

            GameObject root = new GameObject("iiMenu_Arrow");
            root.transform.parent = arrowHolder.transform;

            GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(shaft.GetComponent<Collider>());
            shaft.name = "shaft";
            shaft.transform.parent = root.transform;
            shaft.transform.localPosition = new Vector3(0f, -0.01f, 0f);
            shaft.transform.localScale = new Vector3(0.014f, 0.09f, 0.008f);

            GameObject wingL = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(wingL.GetComponent<Collider>());
            wingL.name = "wingL";
            wingL.transform.parent = root.transform;
            wingL.transform.localPosition = new Vector3(-0.02f, 0.025f, 0f);
            wingL.transform.localRotation = Quaternion.Euler(0f, 0f, -38f);
            wingL.transform.localScale = new Vector3(0.014f, 0.065f, 0.008f);

            GameObject wingR = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(wingR.GetComponent<Collider>());
            wingR.name = "wingR";
            wingR.transform.parent = root.transform;
            wingR.transform.localPosition = new Vector3(0.02f, 0.025f, 0f);
            wingR.transform.localRotation = Quaternion.Euler(0f, 0f, 38f);
            wingR.transform.localScale = new Vector3(0.014f, 0.065f, 0.008f);

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
                r.material.shader = GetVisualShader();

            GameObject distObj = new GameObject("dist");
            distObj.transform.parent = root.transform;
            distObj.transform.localPosition = new Vector3(0f, -0.085f, 0f);
            distObj.transform.localScale = new Vector3(0.024f, 0.024f, 0.024f);
            TextMeshPro distTmp = distObj.AddComponent<TextMeshPro>();
            distTmp.fontSize = 9.5f;
            distTmp.alignment = TextAlignmentOptions.Center;
            distTmp.text = "0m";

            arrowPool.Add(root);
            return root;
        }

        private static void UpdateArrow(GameObject arrow, Vector3 targetPosition)
        {
            Transform cam = Main.MainCam.transform;
            Vector3 camLocal = cam.InverseTransformPoint(targetPosition);

            float x = camLocal.x;
            float y = camLocal.y;

            float length = Mathf.Sqrt(x * x + y * y);
            Vector3 screenDir = length > 0.0001f
                ? new Vector3(x / length, y / length, 0f)
                : Vector3.up;

            const float radius = 0.45f;
            const float depth = 1.4f;
            arrow.transform.localPosition = screenDir * radius + new Vector3(0f, 0f, depth);
            arrow.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(y, x) * Mathf.Rad2Deg - 90f);

            Transform distTransform = arrow.transform.Find("dist");
            if (distTransform != null)
            {
                float dist = Vector3.Distance(cam.position, targetPosition);
                TextMeshPro tmp = distTransform.GetComponent<TextMeshPro>();
                if (tmp != null)
                    tmp.SafeSetText($"{dist:F0}m");
                distTransform.rotation = cam.rotation;
            }
        }

        private static void SetArrowColor(GameObject arrow, Color color)
        {
            foreach (Renderer r in arrow.GetComponentsInChildren<Renderer>())
            {
                if (r.GetComponent<TextMeshPro>() != null) continue;
                r.material.color = color;
            }
            Transform distTransform = arrow.transform.Find("dist");
            if (distTransform != null)
            {
                TextMeshPro tmp = distTransform.GetComponent<TextMeshPro>();
                if (tmp != null)
                    tmp.color = color;
            }
        }

        private static void PlayerArrowsCore(Func<VRRig, bool> include, Func<VRRig, Color> colorFor)
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null || Main.MainCam == null)
                return;

            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            Color menuColor = backgroundColor.GetCurrentColor();

            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (rig == null || rig.isLocal || !include(rig))
                    continue;

                try
                {
                    Color color = colorFor(rig);
                    if (followMenuTheme)
                        color = menuColor;
                    if (transparentTheme)
                        color.a = 0.5f;

                    Vector3 target = rig.headMesh != null
                        ? rig.headMesh.transform.position
                        : rig.transform.position;

                    GameObject arrow = GetArrow();
                    UpdateArrow(arrow, target);
                    SetArrowColor(arrow, color);

                    int layer = hoc ? 19 : 0;
                    foreach (Transform t in arrow.GetComponentsInChildren<Transform>())
                        t.gameObject.layer = layer;
                }
                catch { }
            }
        }

        public static void CasualPlayerArrows() =>
            PlayerArrowsCore(_ => true, rig => rig.playerColor);

        public static void InfectionPlayerArrows() =>
            PlayerArrowsCore(InfectionArrowFilter, InfectionArrowColor);

        private static bool InfectionArrowFilter(VRRig rig)
        {
            bool localTagged = VRRig.LocalRig.IsTagged();
            bool noInfected = InfectedList().Count == 0;
            if (noInfected) return true;
            return localTagged ? !rig.IsTagged() : rig.IsTagged();
        }

        private static Color InfectionArrowColor(VRRig rig)
        {
            if (InfectedList().Count > 0 && !VRRig.LocalRig.IsTagged() && rig.IsTagged())
                return rig.GetColor();
            return rig.playerColor;
        }

        public static void HuntPlayerArrows()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null || Main.MainCam == null)
                return;

            if (GorillaGameManager.instance.GameType() != GameModeType.HuntDown)
                return;

            GorillaHuntManager huntManager = (GorillaHuntManager)GorillaGameManager.instance;
            if (huntManager == null)
                return;

            NetPlayer currentTarget = huntManager.GetTargetOf(PhotonNetwork.LocalPlayer);

            PlayerArrowsCore(
                rig =>
                {
                    NetPlayer player = GetPlayerFromVRRig(rig);
                    return player == currentTarget || huntManager.IsTargetOf(player, PhotonNetwork.LocalPlayer);
                },
                rig => GetPlayerFromVRRig(rig) == currentTarget ? rig.playerColor : Color.red);
        }

        public static void AutomaticPlayerArrows() =>
            AutomaticESP(InfectionPlayerArrows, HuntPlayerArrows, CasualPlayerArrows);

        public static void NearestPlayerArrows()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null || Main.MainCam == null)
                return;

            VRRig nearest = null;
            float bestDist = float.MaxValue;
            Vector3 camPos = Main.MainCam.transform.position;
            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (rig == null || rig.isLocal) continue;
                float d = Vector3.SqrMagnitude(rig.transform.position - camPos);
                if (d < bestDist)
                {
                    bestDist = d;
                    nearest = rig;
                }
            }

            if (nearest != null)
                PlayerArrowsCore(rig => rig == nearest, rig => rig.playerColor);
        }

        public static void ClearArrowPool(bool destroy = false)
        {
            if (DoPerformanceCheck())
                return;

            foreach (GameObject arrow in arrowPool)
            {
                if (arrow == null) continue;
                if (destroy || isArrowRenderQueued)
                    Object.Destroy(arrow);
                else
                    arrow.SetActive(false);
            }

            if (destroy || isArrowRenderQueued)
            {
                arrowPool.Clear();
                if (arrowHolder != null)
                    Object.Destroy(arrowHolder);
                arrowHolder = null;
            }

            isArrowRenderQueued = false;
        }

        private class JumpSample
        {
            public Vector3 Pos;
            public Vector3 Vel;
            public Vector3 SmoothLandPos;
            public Vector3 SmoothLandNormal;
            public bool HasLand;
            public float Time;
        }

        private static readonly Dictionary<VRRig, JumpSample> jumpSamples = new Dictionary<VRRig, JumpSample>();
        private static readonly Dictionary<VRRig, LineRenderer> jumpVisuals = new Dictionary<VRRig, LineRenderer>();

        public static void JumpPredictionESP()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null || GTPlayer.Instance == null)
                return;

            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            LayerMask mask = GTPlayer.Instance.locomotionEnabledLayers;
            int layer = hoc ? 19 : 0;

            var activeSet = new HashSet<VRRig>();
            float now = Time.time;

            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (rig == null || rig.isLocal) continue;
                activeSet.Add(rig);

                Vector3 curPos = rig.transform.position;
                if (!jumpSamples.TryGetValue(rig, out JumpSample sample))
                {
                    jumpSamples[rig] = new JumpSample { Pos = curPos, Vel = Vector3.zero, SmoothLandNormal = Vector3.up, Time = now };
                    continue;
                }

                float dt = now - sample.Time;
                if (dt > 0.001f && dt < 0.5f)
                {
                    Vector3 instantVel = (curPos - sample.Pos) / dt;
                    sample.Vel = Vector3.Lerp(sample.Vel, instantVel, 0.18f);
                }
                else if (dt >= 0.5f)
                {
                    sample.Vel = Vector3.zero;
                }
                sample.Pos = curPos;
                sample.Time = now;

                if (!jumpVisuals.TryGetValue(rig, out LineRenderer ring) || ring == null)
                {
                    GameObject ringObj = new GameObject("iiMenu_JumpLanding");
                    ring = ringObj.AddComponent<LineRenderer>();
                    Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
                    if (sh != null)
                        ring.material = new Material(sh);
                    ring.startWidth = 0.015f;
                    ring.endWidth = 0.015f;
                    ring.loop = true;
                    ring.useWorldSpace = true;
                    jumpVisuals[rig] = ring;
                }

                if (sample.Vel.magnitude < 2.2f && Mathf.Abs(sample.Vel.y) < 1.0f)
                {
                    sample.HasLand = false;
                    ring.gameObject.SetActive(false);
                    continue;
                }

                Vector3 simPos = curPos;
                Vector3 simVel = sample.Vel;
                const float simStep = 0.06f;
                bool landed = false;
                Vector3 landPoint = curPos;
                Vector3 landNormal = Vector3.up;

                for (int s = 0; s < 18; s++)
                {
                    Vector3 nextVel = simVel + Physics.gravity * simStep;
                    Vector3 disp = simVel * simStep + 0.5f * Physics.gravity * (simStep * simStep);
                    float dispLen = disp.magnitude;
                    if (dispLen > 0.001f && Physics.Raycast(simPos, disp / dispLen, out RaycastHit hit, dispLen, mask))
                    {
                        landPoint = hit.point + hit.normal * 0.025f;
                        landNormal = hit.normal;
                        landed = true;
                        break;
                    }
                    simPos += disp;
                    simVel = nextVel;
                }

                if (!landed)
                {
                    sample.HasLand = false;
                    ring.gameObject.SetActive(false);
                    continue;
                }

                if (!sample.HasLand)
                {
                    sample.SmoothLandPos = landPoint;
                    sample.SmoothLandNormal = landNormal;
                    sample.HasLand = true;
                }
                else
                {
                    sample.SmoothLandPos = Vector3.Lerp(sample.SmoothLandPos, landPoint, Mathf.Clamp01(Time.deltaTime * 16f));
                    sample.SmoothLandNormal = Vector3.Slerp(sample.SmoothLandNormal, landNormal, Mathf.Clamp01(Time.deltaTime * 16f)).normalized;
                }

                ring.gameObject.SetActive(true);
                ring.gameObject.layer = layer;
                Color c = Color.red;
                if (transparentTheme) c.a = 0.6f;
                ring.startColor = c;
                ring.endColor = c;

                const int ringSegs = 20;
                const float ringRadius = 0.16f;
                Vector3 tangent = Vector3.Cross(sample.SmoothLandNormal, Vector3.up);
                if (tangent.sqrMagnitude < 0.001f)
                    tangent = Vector3.Cross(sample.SmoothLandNormal, Vector3.right);
                tangent.Normalize();
                Vector3 bitangent = Vector3.Cross(sample.SmoothLandNormal, tangent).normalized;

                ring.positionCount = ringSegs;
                for (int i = 0; i < ringSegs; i++)
                {
                    float a = i * (Mathf.PI * 2f / ringSegs);
                    Vector3 offset = (tangent * Mathf.Cos(a) + bitangent * Mathf.Sin(a)) * ringRadius;
                    ring.SetPosition(i, sample.SmoothLandPos + offset);
                }
            }

            foreach (var kv in jumpVisuals.ToList())
            {
                if (!activeSet.Contains(kv.Key))
                {
                    if (kv.Value != null) Object.Destroy(kv.Value.gameObject);
                    jumpVisuals.Remove(kv.Key);
                    jumpSamples.Remove(kv.Key);
                }
            }
        }

        public static void DisableJumpPredictionESP()
        {
            foreach (var kv in jumpVisuals)
                if (kv.Value != null) Object.Destroy(kv.Value.gameObject);
            jumpVisuals.Clear();
            jumpSamples.Clear();
        }

        private static readonly Dictionary<VRRig, LineRenderer> haloLines = new Dictionary<VRRig, LineRenderer>();

        public static void HaloESP()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null)
                return;

            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            int layer = hoc ? 19 : 0;
            float alpha = transparentTheme ? 0.55f : 1f;

            var activeSet = new HashSet<VRRig>();
            float hueShift = (Time.time * 0.35f) % 1f;

            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (rig == null || rig.isLocal) continue;
                activeSet.Add(rig);

                if (!haloLines.TryGetValue(rig, out LineRenderer halo) || halo == null)
                {
                    GameObject go = new GameObject("iiMenu_HaloESP");
                    halo = go.AddComponent<LineRenderer>();
                    halo.material.shader = GetVisualShader();
                    halo.startWidth = 0.022f;
                    halo.endWidth = 0.022f;
                    halo.loop = true;
                    halo.useWorldSpace = true;
                    haloLines[rig] = halo;
                }

                halo.gameObject.layer = layer;
                Vector3 headPos = rig.headMesh != null ? rig.headMesh.transform.position : rig.transform.position + Vector3.up * 0.25f;
                Vector3 center = headPos + Vector3.up * (0.32f * rig.scaleFactor + Mathf.Sin(Time.time * 3f) * 0.02f);

                const int segs = 24;
                float radius = 0.22f * rig.scaleFactor;
                halo.positionCount = segs;
                for (int i = 0; i < segs; i++)
                {
                    float a = i * (Mathf.PI * 2f / segs);
                    halo.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                }

                Gradient grad = new Gradient();
                GradientColorKey[] cKeys = new GradientColorKey[6];
                for (int k = 0; k < 6; k++)
                {
                    float t = k / 5f;
                    cKeys[k] = new GradientColorKey(Color.HSVToRGB((hueShift + t) % 1f, 0.9f, 1f), t);
                }
                GradientAlphaKey[] aKeys = { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha, 1f) };
                grad.SetKeys(cKeys, aKeys);
                halo.colorGradient = grad;
            }

            foreach (var kv in haloLines.ToList())
            {
                if (!activeSet.Contains(kv.Key))
                {
                    if (kv.Value != null) Object.Destroy(kv.Value.gameObject);
                    haloLines.Remove(kv.Key);
                }
            }
        }

        public static void DisableHaloESP()
        {
            foreach (var kv in haloLines)
                if (kv.Value != null) Object.Destroy(kv.Value.gameObject);
            haloLines.Clear();
        }

        private static readonly Dictionary<VRRig, LineRenderer[]> cornerBoxes = new Dictionary<VRRig, LineRenderer[]>();

        public static void CornerESP()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null)
                return;

            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            Color menuColor = backgroundColor.GetCurrentColor();
            int layer = hoc ? 19 : 0;

            var activeSet = new HashSet<VRRig>();

            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (rig == null || rig.isLocal) continue;
                activeSet.Add(rig);

                if (!cornerBoxes.TryGetValue(rig, out LineRenderer[] corners) || corners == null || corners[0] == null)
                {
                    GameObject root = new GameObject("iiMenu_CornerESP");
                    Shader sh = GetVisualShader();
                    corners = new LineRenderer[8];
                    for (int i = 0; i < 8; i++)
                    {
                        GameObject cObj = new GameObject("c" + i);
                        cObj.transform.parent = root.transform;
                        LineRenderer lr = cObj.AddComponent<LineRenderer>();
                        lr.material.shader = sh;
                        lr.startWidth = 0.018f;
                        lr.endWidth = 0.018f;
                        lr.positionCount = 6;
                        lr.useWorldSpace = true;
                        corners[i] = lr;
                    }
                    cornerBoxes[rig] = corners;
                }

                Color col = followMenuTheme ? menuColor : rig.playerColor;
                if (transparentTheme) col.a = 0.55f;

                Vector3 center = rig.transform.position;
                float scale = rig.scaleFactor;
                float hx = 0.36f * scale;
                float hy = 0.62f * scale;
                float hz = 0.36f * scale;
                float len = 0.14f * scale;

                int idx = 0;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    LineRenderer lr = corners[idx++];
                    lr.gameObject.layer = layer;
                    lr.startColor = col;
                    lr.endColor = col;

                    Vector3 p = center + new Vector3(sx * hx, sy * hy, sz * hz);
                    lr.SetPosition(0, p + new Vector3(-sx * len, 0f, 0f));
                    lr.SetPosition(1, p);
                    lr.SetPosition(2, p + new Vector3(0f, -sy * len, 0f));
                    lr.SetPosition(3, p);
                    lr.SetPosition(4, p + new Vector3(0f, 0f, -sz * len));
                    lr.SetPosition(5, p);
                }
            }

            foreach (var kv in cornerBoxes.ToList())
            {
                if (!activeSet.Contains(kv.Key))
                {
                    if (kv.Value != null && kv.Value[0] != null)
                        Object.Destroy(kv.Value[0].transform.parent.gameObject);
                    cornerBoxes.Remove(kv.Key);
                }
            }
        }

        public static void DisableCornerESP()
        {
            foreach (var kv in cornerBoxes)
                if (kv.Value != null && kv.Value[0] != null)
                    Object.Destroy(kv.Value[0].transform.parent.gameObject);
            cornerBoxes.Clear();
        }

        private class HeartbeatVisual
        {
            public GameObject Root;
            public LineRenderer Ring;
            public GameObject Glow;
        }

        private static readonly Dictionary<VRRig, HeartbeatVisual> heartbeatVisuals = new Dictionary<VRRig, HeartbeatVisual>();

        public static void HeartbeatSensorESP()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null || Main.MainCam == null)
                return;

            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            int layer = hoc ? 19 : 0;
            float baseAlpha = transparentTheme ? 0.65f : 1f;

            Vector3 camPos = Main.MainCam.transform.position;
            Vector3 camRight = Main.MainCam.transform.right;
            Vector3 camUp = Main.MainCam.transform.up;
            Vector3 camForward = Main.MainCam.transform.forward;

            var activeSet = new HashSet<VRRig>();

            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (rig == null || rig.isLocal) continue;
                activeSet.Add(rig);

                if (!heartbeatVisuals.TryGetValue(rig, out HeartbeatVisual vis) || vis.Root == null)
                {
                    GameObject root = new GameObject("iiMenu_HeartbeatESP");
                    Shader sh = GetVisualShader();

                    GameObject ringObj = new GameObject("ring");
                    ringObj.transform.parent = root.transform;
                    LineRenderer ring = ringObj.AddComponent<LineRenderer>();
                    ring.material.shader = sh;
                    ring.startWidth = 0.016f;
                    ring.endWidth = 0.016f;
                    ring.loop = true;
                    ring.useWorldSpace = true;

                    GameObject glowObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(glowObj.GetComponent<Collider>());
                    glowObj.name = "glow";
                    glowObj.transform.parent = root.transform;
                    glowObj.GetComponent<Renderer>().material.shader = sh;

                    vis = new HeartbeatVisual { Root = root, Ring = ring, Glow = glowObj };
                    heartbeatVisuals[rig] = vis;
                }

                vis.Root.layer = layer;
                vis.Ring.gameObject.layer = layer;
                vis.Glow.layer = layer;

                Vector3 chestPos = rig.transform.position - Vector3.up * (0.04f * rig.scaleFactor);
                float dist = Vector3.Distance(camPos, chestPos);
                float scale = rig.scaleFactor;

                float closeness = Mathf.Clamp01(1f - dist / 28f);
                float bpmHz = Mathf.Lerp(0.9f, 2.2f, closeness);
                float cycle = (Time.time * bpmHz + Mathf.Abs(rig.GetInstanceID() % 100) * 0.01f) % 1f;
                float beat = cycle < 0.2f ? Mathf.Sin(cycle / 0.2f * Mathf.PI)
                    : (cycle >= 0.26f && cycle < 0.44f ? Mathf.Sin((cycle - 0.26f) / 0.18f * Mathf.PI) : 0f);

                Color outerCol = new Color(1f, 0.88f, 0.9f, baseAlpha);
                vis.Ring.startColor = outerCol;
                vis.Ring.endColor = outerCol;
                float ringRadius = (0.24f + beat * 0.025f) * scale;
                const int segs = 36;
                vis.Ring.positionCount = segs;
                for (int i = 0; i < segs; i++)
                {
                    float a = i * (Mathf.PI * 2f / segs);
                    Vector3 offset = (camRight * Mathf.Cos(a) + camUp * Mathf.Sin(a)) * ringRadius;
                    vis.Ring.SetPosition(i, chestPos + offset);
                }

                vis.Glow.transform.position = chestPos + camForward * 0.02f;
                float glowScale = (0.09f + beat * 0.03f) * scale;
                vis.Glow.transform.localScale = new Vector3(glowScale, glowScale, glowScale);
                vis.Glow.GetComponent<Renderer>().material.color = new Color(1f, 0.06f, 0.06f, (0.55f + beat * 0.35f) * baseAlpha);
            }

            foreach (var kv in heartbeatVisuals.ToList())
            {
                if (!activeSet.Contains(kv.Key))
                {
                    if (kv.Value.Root != null) Object.Destroy(kv.Value.Root);
                    heartbeatVisuals.Remove(kv.Key);
                }
            }
        }

        public static void DisableHeartbeatSensorESP()
        {
            foreach (var kv in heartbeatVisuals)
                if (kv.Value.Root != null) Object.Destroy(kv.Value.Root);
            heartbeatVisuals.Clear();
        }

        public static void ClearCustomESPs()
        {
            DisableJumpPredictionESP();
            DisableHaloESP();
            DisableCornerESP();
            DisableCorner2DESP();
            DisableHeartbeatSensorESP();
        }

        private static readonly Dictionary<VRRig, LineRenderer[]> corner2DBoxes = new Dictionary<VRRig, LineRenderer[]>();

        public static void Corner2DESP()
        {
            if (DoPerformanceCheck())
                return;

            if (GorillaGameManager.instance == null || Main.MainCam == null)
                return;

            bool hoc = Buttons.GetIndex("Hidden on Camera").enabled;
            bool followMenuTheme = Buttons.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Buttons.GetIndex("Transparent Theme").enabled;
            Color menuColor = backgroundColor.GetCurrentColor();
            int layer = hoc ? 19 : 0;

            Vector3 camRight = Main.MainCam.transform.right;
            Vector3 camUp = Main.MainCam.transform.up;

            var activeSet = new HashSet<VRRig>();

            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (rig == null || rig.isLocal) continue;
                activeSet.Add(rig);

                if (!corner2DBoxes.TryGetValue(rig, out LineRenderer[] corners) || corners == null || corners[0] == null)
                {
                    GameObject root = new GameObject("iiMenu_Corner2DESP");
                    Shader sh = GetVisualShader();
                    corners = new LineRenderer[4];
                    for (int i = 0; i < 4; i++)
                    {
                        GameObject cObj = new GameObject("c" + i);
                        cObj.transform.parent = root.transform;
                        LineRenderer lr = cObj.AddComponent<LineRenderer>();
                        lr.material.shader = sh;
                        lr.startWidth = 0.02f;
                        lr.endWidth = 0.02f;
                        lr.positionCount = 3;
                        lr.useWorldSpace = true;
                        corners[i] = lr;
                    }
                    corner2DBoxes[rig] = corners;
                }

                Color col = followMenuTheme ? menuColor : rig.playerColor;
                if (transparentTheme) col.a = 0.55f;

                Vector3 center = rig.transform.position;
                float scale = rig.scaleFactor;
                float hx = 0.42f * scale;
                float hy = 0.64f * scale;
                float len = 0.16f * scale;

                int idx = 0;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    LineRenderer lr = corners[idx++];
                    lr.gameObject.layer = layer;
                    lr.startColor = col;
                    lr.endColor = col;

                    Vector3 p = center + camRight * (sx * hx) + camUp * (sy * hy);
                    lr.SetPosition(0, p - camRight * (sx * len));
                    lr.SetPosition(1, p);
                    lr.SetPosition(2, p - camUp * (sy * len));
                }
            }

            foreach (var kv in corner2DBoxes.ToList())
            {
                if (!activeSet.Contains(kv.Key))
                {
                    if (kv.Value != null && kv.Value[0] != null)
                        Object.Destroy(kv.Value[0].transform.parent.gameObject);
                    corner2DBoxes.Remove(kv.Key);
                }
            }
        }

        public static void DisableCorner2DESP()
        {
            foreach (var kv in corner2DBoxes)
                if (kv.Value != null && kv.Value[0] != null)
                    Object.Destroy(kv.Value[0].transform.parent.gameObject);
            corner2DBoxes.Clear();
        }

        public static bool upsideDownMonkes;
        public static bool spinningMonkeys;
        public static bool shortMonkeys;
        public static bool tallMonkeys;
        public static bool bigHeadMonkeys;
        public static bool bigHandsMonkeys;
        public static bool smallMonkeys;
        public static bool bigMonkeys;
        public static bool flatMonkeys;
        public static bool twoDMonkeys;
        public static bool cosmeticsOnlyMonkeys;

        private static readonly Dictionary<VRRig, Vector3> rigEspOriginalScales = new Dictionary<VRRig, Vector3>();
        private static readonly Dictionary<VRRig, Vector3> rigEspOriginalHeadScales = new Dictionary<VRRig, Vector3>();
        private static readonly Dictionary<VRRig, (Transform left, Vector3 leftScale, Transform right, Vector3 rightScale)> rigEspOriginalHandScales = new Dictionary<VRRig, (Transform, Vector3, Transform, Vector3)>();
        private static readonly HashSet<VRRig> cosmeticsOnlyRigs = new HashSet<VRRig>();

        private static Quaternion GetRigEspRotation(VRRig rig)
        {
            Quaternion rot = rig.syncRotation;
            if (upsideDownMonkes)
                rot *= Quaternion.Euler(0f, 0f, 180f);
            if (spinningMonkeys)
                rot *= Quaternion.Euler(0f, (Time.time * 360f) % 360f, 0f);
            return rot;
        }

        public static void ApplyRigESP(VRRig rig)
        {
            if (!upsideDownMonkes && !spinningMonkeys && !shortMonkeys && !tallMonkeys && !bigHeadMonkeys && !bigHandsMonkeys && !smallMonkeys && !bigMonkeys && !flatMonkeys && !twoDMonkeys && !cosmeticsOnlyMonkeys)
                return;
            if (rig == null || rig == VRRig.LocalRig || rig == Main.GhostRig)
                return;

            if (upsideDownMonkes || spinningMonkeys)
                rig.transform.rotation = GetRigEspRotation(rig);

            if (shortMonkeys || tallMonkeys || smallMonkeys || bigMonkeys || flatMonkeys || twoDMonkeys)
            {
                if (!rigEspOriginalScales.TryGetValue(rig, out Vector3 baseScale))
                {
                    baseScale = rig.transform.localScale;
                    rigEspOriginalScales[rig] = baseScale;
                }

                Vector3 scale = baseScale;
                if (shortMonkeys)
                {
                    scale.y *= 0.45f;
                    scale.x *= 1.25f;
                    scale.z *= 1.25f;
                }
                if (tallMonkeys)
                {
                    scale.y *= 2f;
                    scale.x *= 0.85f;
                    scale.z *= 0.85f;
                }
                if (smallMonkeys)
                    scale *= 0.45f;
                if (bigMonkeys)
                    scale *= 1.75f;
                if (flatMonkeys)
                    scale.y *= 0.1f;
                if (twoDMonkeys)
                    scale.z *= 0.05f;

                rig.transform.localScale = scale;
            }

            if (bigHeadMonkeys && rig.headMesh != null)
            {
                Transform headTr = rig.headMesh.transform;
                if (!rigEspOriginalHeadScales.TryGetValue(rig, out Vector3 baseHeadScale))
                {
                    baseHeadScale = headTr.localScale;
                    rigEspOriginalHeadScales[rig] = baseHeadScale;
                }
                headTr.localScale = baseHeadScale * 2.75f;
            }

            if (bigHandsMonkeys)
            {
                if (!rigEspOriginalHandScales.TryGetValue(rig, out var handData))
                {
                    GorillaIK ik = rig.GetComponent<GorillaIK>();
                    if (ik != null && ik.leftHand != null && ik.rightHand != null)
                    {
                        handData = (ik.leftHand, ik.leftHand.localScale, ik.rightHand, ik.rightHand.localScale);
                        rigEspOriginalHandScales[rig] = handData;
                    }
                }
                if (handData.left != null)
                    handData.left.localScale = handData.leftScale * 2.5f;
                if (handData.right != null)
                    handData.right.localScale = handData.rightScale * 2.5f;
            }

            if (cosmeticsOnlyMonkeys)
            {
                cosmeticsOnlyRigs.Add(rig);
                if (rig.mainSkin != null)
                    rig.mainSkin.enabled = false;
                if (rig.bodyRenderer != null && rig.bodyRenderer.ActiveBody != null)
                    rig.bodyRenderer.ActiveBody.enabled = false;
                if (rig.headMesh != null && rig.headMesh.TryGetComponent<Renderer>(out Renderer headRenderer))
                    headRenderer.enabled = false;
            }
        }

        private static void RestoreRigScalesIfNeeded()
        {
            if (shortMonkeys || tallMonkeys || smallMonkeys || bigMonkeys || flatMonkeys || twoDMonkeys)
                return;

            foreach (var kv in rigEspOriginalScales)
                if (kv.Key != null)
                    kv.Key.transform.localScale = kv.Value;
            rigEspOriginalScales.Clear();
        }

        public static void DisableUpsideDownMonkes() =>
            upsideDownMonkes = false;

        public static void DisableSpinningMonkeys() =>
            spinningMonkeys = false;

        public static void ApplyRigESPLateUpdate()
        {
            if ((!upsideDownMonkes && !spinningMonkeys) || VRRigCache.ActiveRigs == null)
                return;

            foreach (VRRig rig in VRRigCache.ActiveRigs)
                if (rig != null && rig != VRRig.LocalRig && rig != Main.GhostRig)
                    rig.transform.rotation = GetRigEspRotation(rig);
        }

        public static void DisableShortMonkeys()
        {
            shortMonkeys = false;
            RestoreRigScalesIfNeeded();
        }

        public static void DisableTallMonkeys()
        {
            tallMonkeys = false;
            RestoreRigScalesIfNeeded();
        }

        public static void DisableSmallMonkeys()
        {
            smallMonkeys = false;
            RestoreRigScalesIfNeeded();
        }

        public static void DisableBigMonkeys()
        {
            bigMonkeys = false;
            RestoreRigScalesIfNeeded();
        }

        public static void DisableFlatMonkeys()
        {
            flatMonkeys = false;
            RestoreRigScalesIfNeeded();
        }

        public static void Disable2DMonkeys()
        {
            twoDMonkeys = false;
            RestoreRigScalesIfNeeded();
        }

        public static void DisableBigHeadMonkeys()
        {
            bigHeadMonkeys = false;
            foreach (var kv in rigEspOriginalHeadScales)
                if (kv.Key != null && kv.Key.headMesh != null)
                    kv.Key.headMesh.transform.localScale = kv.Value;
            rigEspOriginalHeadScales.Clear();
        }

        public static void DisableBigHandsMonkeys()
        {
            bigHandsMonkeys = false;
            foreach (var kv in rigEspOriginalHandScales)
            {
                if (kv.Value.left != null)
                    kv.Value.left.localScale = kv.Value.leftScale;
                if (kv.Value.right != null)
                    kv.Value.right.localScale = kv.Value.rightScale;
            }
            rigEspOriginalHandScales.Clear();
        }

        public static void DisableCosmeticsOnlyMonkeys()
        {
            cosmeticsOnlyMonkeys = false;
            foreach (VRRig rig in cosmeticsOnlyRigs)
            {
                if (rig == null)
                    continue;
                if (rig.mainSkin != null)
                    rig.mainSkin.enabled = true;
                if (rig.bodyRenderer != null && rig.bodyRenderer.ActiveBody != null)
                    rig.bodyRenderer.ActiveBody.enabled = true;
                if (rig.headMesh != null && rig.headMesh.TryGetComponent<Renderer>(out Renderer headRenderer))
                    headRenderer.enabled = true;
            }
            cosmeticsOnlyRigs.Clear();
        }

        private static GameObject proxHudObj;
        private static GameObject proxCamObj;
        private static Camera proxCam;
        private static RenderTexture proxCamRT;
        private static Material proxCamMat;
        private static Text proxCamLabel;
        private static float proxCamRange = 12f;
        private static int proxCamRangeIndex = 2;

        public static void ChangeProximityCamRange(bool positive = true)
        {
            float[] ranges = { 6f, 9f, 12f, 18f, 25f };
            string[] labels = { "6m", "9m", "12m", "18m", "25m" };

            proxCamRangeIndex = positive ? proxCamRangeIndex + 1 : proxCamRangeIndex - 1;
            proxCamRangeIndex %= ranges.Length;
            if (proxCamRangeIndex < 0)
                proxCamRangeIndex = ranges.Length - 1;

            proxCamRange = ranges[proxCamRangeIndex];
            Buttons.GetIndex("Change Proximity Cam Range").overlapText = "Proximity Cam Range <color=grey>[</color><color=green>" + labels[proxCamRangeIndex] + "</color><color=grey>]</color>";
        }

        private static void InitProximityPlayerCam()
        {
            if (proxCamRT == null)
            {
                proxCamRT = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                proxCamRT.Create();
            }

            if (proxCamObj == null)
            {
                proxCamObj = new GameObject("iiMenu_ProxPlayerCam");
                proxCam = proxCamObj.AddComponent<Camera>();
                Camera main = Camera.main ?? (GorillaTagger.Instance != null && GorillaTagger.Instance.mainCamera != null ? GorillaTagger.Instance.mainCamera.GetComponent<Camera>() : null);
                if (main != null)
                    proxCam.CopyFrom(main);
                proxCam.targetTexture = proxCamRT;
                proxCam.stereoTargetEye = StereoTargetEyeMask.None;
                proxCam.depth = (main != null ? main.depth : 0f) - 11f;
                int mask = main != null && main.cullingMask != 0 ? main.cullingMask : -1;
                proxCam.cullingMask = mask & ~(1 << 19) & ~(1 << 5);
                proxCam.nearClipPlane = 0.25f;
                proxCam.farClipPlane = 60f;
                proxCam.fieldOfView = 90f;

                UniversalAdditionalCameraData camData = proxCamObj.GetComponent<UniversalAdditionalCameraData>() ?? proxCamObj.AddComponent<UniversalAdditionalCameraData>();
                if (camData != null)
                {
                    camData.renderType = CameraRenderType.Base;
                    camData.allowXRRendering = false;
                    camData.renderShadows = false;
                    camData.renderPostProcessing = false;
                }
            }

            proxHudObj = new GameObject("iiMenu_ProxCamHud");
            Canvas canvas = proxHudObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            CanvasScaler scaler = proxHudObj.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 2f;
            RectTransform rootRect = proxHudObj.GetComponent<RectTransform>();
            rootRect.sizeDelta = new Vector2(210f, 232f);

            GameObject frame = new GameObject("Frame");
            frame.transform.SetParent(proxHudObj.transform, false);
            RectTransform frameRect = frame.AddComponent<RectTransform>();
            frameRect.sizeDelta = new Vector2(206f, 228f);
            Image frameImg = frame.AddComponent<Image>();
            frameImg.color = new Color32(14, 18, 24, 235);

            CreateMinimapColorBar(frame.transform, new Vector2(0f, 113f), new Vector2(206f, 2f), new Color32(70, 160, 255, 220));
            CreateMinimapColorBar(frame.transform, new Vector2(0f, -113f), new Vector2(206f, 2f), new Color32(50, 60, 75, 255));
            CreateMinimapColorBar(frame.transform, new Vector2(-102f, 0f), new Vector2(2f, 228f), new Color32(50, 60, 75, 255));
            CreateMinimapColorBar(frame.transform, new Vector2(102f, 0f), new Vector2(2f, 228f), new Color32(50, 60, 75, 255));

            GameObject viewBox = new GameObject("ViewBox");
            viewBox.transform.SetParent(proxHudObj.transform, false);
            RectTransform viewRect = viewBox.AddComponent<RectTransform>();
            viewRect.anchoredPosition = new Vector2(0f, -9f);
            viewRect.sizeDelta = new Vector2(198f, 198f);

            RawImage raw = viewBox.AddComponent<RawImage>();
            proxCamMat = new Material(Shader.Find("UI/Default") ?? SpritesDefaultShader)
            {
                mainTexture = proxCamRT,
                color = Color.white
            };
            raw.material = proxCamMat;
            raw.texture = proxCamRT;

            GameObject labelObj = new GameObject("Label");
            labelObj.transform.SetParent(proxHudObj.transform, false);
            RectTransform labelRect = labelObj.AddComponent<RectTransform>();
            labelRect.anchoredPosition = new Vector2(0f, 100f);
            labelRect.sizeDelta = new Vector2(196f, 22f);
            proxCamLabel = labelObj.AddComponent<Text>();
            proxCamLabel.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            proxCamLabel.fontSize = 15;
            proxCamLabel.alignment = TextAnchor.MiddleCenter;
            proxCamLabel.color = Color.white;
        }

        public static void ProximityPlayerCam()
        {
            Camera mainCam = Camera.main ?? (GorillaTagger.Instance != null && GorillaTagger.Instance.mainCamera != null ? GorillaTagger.Instance.mainCamera.GetComponent<Camera>() : null);
            if (mainCam == null)
                return;

            if (proxHudObj == null || proxCam == null)
                InitProximityPlayerCam();

            Vector3 myPos = mainCam.transform.position;
            VRRig nearest = null;
            float bestDist = proxCamRange;

            if (VRRigCache.ActiveRigs != null)
            {
                foreach (VRRig rig in VRRigCache.ActiveRigs)
                {
                    if (rig == null || rig == VRRig.LocalRig || rig == Main.GhostRig)
                        continue;
                    Vector3 rigPos = rig.headMesh != null ? rig.headMesh.transform.position : rig.transform.position;
                    float dist = Vector3.Distance(myPos, rigPos);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        nearest = rig;
                    }
                }
            }

            if (nearest == null)
            {
                if (proxCam != null && proxCam.enabled)
                    proxCam.enabled = false;
                if (proxHudObj != null && proxHudObj.activeSelf)
                    proxHudObj.SetActive(false);
                return;
            }

            if (!proxHudObj.activeSelf)
                proxHudObj.SetActive(true);
            if (!proxCam.enabled)
                proxCam.enabled = true;

            Transform head = nearest.headMesh != null ? nearest.headMesh.transform : nearest.transform;
            proxCam.transform.SetPositionAndRotation(head.position + head.forward * 0.22f, head.rotation);

            float playerScale = GorillaLocomotion.GTPlayer.Instance != null ? GorillaLocomotion.GTPlayer.Instance.scale : 1f;
            proxHudObj.transform.position = mainCam.transform.TransformPoint(new Vector3(0.36f, 0.27f, 1.15f) * playerScale);
            proxHudObj.transform.rotation = mainCam.transform.rotation;
            proxHudObj.transform.localScale = Vector3.one * (0.0010f * playerScale);

            int hudLayer = Buttons.GetIndex("Hidden on Camera").enabled || StreamerMode.Active ? 19 : 0;
            if (proxHudObj.layer != hudLayer)
                foreach (Transform t in proxHudObj.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = hudLayer;

            if (proxCamLabel != null)
            {
                string pName = nearest.playerNameVisible;
                if (string.IsNullOrEmpty(pName))
                    pName = "Player";
                proxCamLabel.text = $"{pName} ({bestDist:F1}m)";
            }
        }

        public static void DisableProximityPlayerCam()
        {
            if (proxHudObj != null)
                Object.Destroy(proxHudObj);
            if (proxCamObj != null)
                Object.Destroy(proxCamObj);
            if (proxCamRT != null)
            {
                proxCamRT.Release();
                Object.Destroy(proxCamRT);
            }
            if (proxCamMat != null)
                Object.Destroy(proxCamMat);
            proxHudObj = null;
            proxCamObj = null;
            proxCam = null;
            proxCamRT = null;
            proxCamMat = null;
            proxCamLabel = null;
        }

        private static SkinnedMeshRenderer lastJoinedOverlay, lastJoinedSource;
        private static Material lastJoinedSkinMaterial, lastJoinedBoxMaterial;
        private static LineRenderer lastJoinedOutline;
        private static readonly Dictionary<VRRig, TextMeshPro> colorCodeLabels = new Dictionary<VRRig, TextMeshPro>();
        private static readonly List<VRRig> staleColorCodeLabels = new List<VRRig>();
        private static readonly Vector3[] lastJoinedCorners = new Vector3[4];

        private static VRRig LatestJoinedRig()
        {
            VRRig rig = RigUtilities.GetVRRigFromPlayer(Main.latestJoinedPlayer);
            return rig && !rig.isLocal && VRRigCache.ActiveRigs.Contains(rig) ? rig : null;
        }

        private static int PlayerExtrasLayer => Buttons.GetIndex("Hidden on Camera").enabled || StreamerMode.Active ? 19 : 2;
        private static Material CreateTintMaterial() => new Material(Shader.Find("GUI/Text Shader"));

        internal static void LastJoinedChams()
        {
            VRRig rig = LatestJoinedRig();
            SkinnedMeshRenderer skin = rig ? rig.mainSkin : null;
            if (!skin) { DisableLastJoinedChams(); return; }
            if (lastJoinedSource != skin || !lastJoinedOverlay || lastJoinedOverlay.sharedMesh != skin.sharedMesh)
            {
                DisableLastJoinedChams();
                lastJoinedSource = skin;
                lastJoinedOverlay = new GameObject("Last Joined Chams").AddComponent<SkinnedMeshRenderer>();
                lastJoinedOverlay.transform.SetParent(skin.transform, false);
                lastJoinedOverlay.sharedMesh = skin.sharedMesh;
                lastJoinedOverlay.rootBone = skin.rootBone;
                lastJoinedOverlay.bones = skin.bones;
                lastJoinedOverlay.localBounds = skin.localBounds;
                lastJoinedOverlay.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lastJoinedOverlay.sharedMaterial = lastJoinedSkinMaterial = CreateTintMaterial();
            }
            lastJoinedOverlay.gameObject.layer = PlayerExtrasLayer;
            lastJoinedSkinMaterial.color = rig.playerColor;
        }

        internal static void DisableLastJoinedChams()
        {
            if (lastJoinedOverlay) Object.Destroy(lastJoinedOverlay.gameObject);
            if (lastJoinedSkinMaterial) Object.Destroy(lastJoinedSkinMaterial);
            lastJoinedSource = lastJoinedOverlay = null;
        }

        internal static void LastJoinedBoxESP()
        {
            VRRig rig = LatestJoinedRig();
            Camera cam = Main.MainCam;
            if (!rig || !cam || !rig.mainSkin) { DisableLastJoinedBoxESP(); return; }
            if (!lastJoinedOutline)
            {
                lastJoinedOutline = new GameObject("Last Joined Box").AddComponent<LineRenderer>();
                lastJoinedOutline.loop = true;
                lastJoinedOutline.useWorldSpace = true;
                lastJoinedOutline.positionCount = 4;
                lastJoinedOutline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lastJoinedOutline.sharedMaterial = lastJoinedBoxMaterial = CreateTintMaterial();
            }
            lastJoinedOutline.gameObject.layer = PlayerExtrasLayer;
            lastJoinedBoxMaterial.color = rig.playerColor;
            Vector3 center = rig.mainSkin.bounds.center;
            Vector3 side = cam.transform.right * (0.34f * rig.scaleFactor);
            Vector3 up = cam.transform.up * (0.46f * rig.scaleFactor);
            lastJoinedCorners[0] = center - side - up;
            lastJoinedCorners[1] = center - side + up;
            lastJoinedCorners[2] = center + side + up;
            lastJoinedCorners[3] = center + side - up;
            lastJoinedOutline.widthMultiplier = 0.012f * rig.scaleFactor;
            lastJoinedOutline.SetPositions(lastJoinedCorners);
        }

        internal static void DisableLastJoinedBoxESP()
        {
            if (lastJoinedOutline) Object.Destroy(lastJoinedOutline.gameObject);
            if (lastJoinedBoxMaterial) Object.Destroy(lastJoinedBoxMaterial);
            lastJoinedOutline = null;
        }

        private static int ColorCodeDigit(float c) => Mathf.Clamp(Mathf.RoundToInt(c * 9f), 0, 9);

        internal static void PlayerColorCodes()
        {
            staleColorCodeLabels.Clear();
            foreach (var pair in colorCodeLabels)
                if (!pair.Key || !pair.Value || !pair.Key.playerText1 || !VRRigCache.ActiveRigs.Contains(pair.Key))
                    staleColorCodeLabels.Add(pair.Key);
            foreach (VRRig key in staleColorCodeLabels)
            {
                if (colorCodeLabels[key]) Object.Destroy(colorCodeLabels[key].gameObject);
                colorCodeLabels.Remove(key);
            }
            int layer = PlayerExtrasLayer;
            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (!rig || rig.isLocal || !rig.playerText1) continue;
                TextMeshPro name = rig.playerText1;
                if (!colorCodeLabels.TryGetValue(rig, out TextMeshPro label) || !label)
                {
                    label = new GameObject("Player Color Code").AddComponent<TextMeshPro>();
                    label.transform.SetParent(name.transform, false);
                    label.font = name.font;
                    label.fontSharedMaterial = name.fontSharedMaterial;
                    label.alignment = TextAlignmentOptions.Center;
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                    colorCodeLabels[rig] = label;
                }
                if (label.transform.parent != name.transform) label.transform.SetParent(name.transform, false);
                label.enabled = name.enabled;
                label.gameObject.layer = layer == 19 ? 19 : name.gameObject.layer;
                label.color = name.color;
                label.fontSize = name.fontSize * 0.8f;
                Bounds bounds = name.textBounds;
                label.transform.localPosition = new Vector3(bounds.center.x + bounds.size.y * .12f, bounds.min.y - bounds.size.y * .65f, -.001f);
                Color c = rig.playerColor;
                int code = ColorCodeDigit(c.r) * 100 + ColorCodeDigit(c.g) * 10 + ColorCodeDigit(c.b);
                if (string.IsNullOrEmpty(label.text) || label.text.Length != 3 || label.text[0] - '0' != code / 100 ||
                    label.text[1] - '0' != code / 10 % 10 || label.text[2] - '0' != code % 10)
                    label.text = code.ToString("D3");
            }
        }

        internal static void DisablePlayerColorCodes()
        {
            foreach (TextMeshPro label in colorCodeLabels.Values)
                if (label) Object.Destroy(label.gameObject);
            colorCodeLabels.Clear();
            staleColorCodeLabels.Clear();
        }

        internal static void ClearPlayerExtras()
        {
            DisableLastJoinedChams();
            DisableLastJoinedBoxESP();
            DisablePlayerColorCodes();
        }
    }
}
