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
using GorillaLocomotion.Climbing;
using GorillaLocomotion.Swimming;
using iiMenu.Classes.Menu;
using iiMenu.Classes.Mods;
using iiMenu.Extensions;
using iiMenu.Managers;
using iiMenu.Menu;
using iiMenu.Patches.Menu;
using iiMenu.Utilities;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.XR;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Menu.Main;
using static iiMenu.Utilities.AssetUtilities;
using static iiMenu.Utilities.RandomUtilities;
using static iiMenu.Utilities.RigUtilities;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;
using Input = iiMenu.Input;

namespace iiMenu.Mods
{
    public static class Movement
    {
        public static int platformMode;
        public static void ChangePlatformType(bool positive = true)
        {
            string[] platformNames = {
                "Normal",
                "Invisible",
                "Rainbow",
                "Random Color",
                "Noclip",
                "Glass",
                "Projectile"
            };

            if (positive)
                platformMode++;
            else
                platformMode--;

            platformMode %= platformNames.Length;
            if (platformMode < 0)
                platformMode = platformNames.Length - 1;

            Buttons.GetIndex("Change Platform Type").overlapText = "Change Platform Type <color=grey>[</color><color=green>" + platformNames[platformMode] + "</color><color=grey>]</color>";
        }

        public static int platformShape;
        public static void ChangePlatformShape(bool positive = true)
        {
            string[] platformShapes = {
                "Sphere",
                "Cube",
                "Cylinder",
                "Legacy",
                "Small",
                "Long",
                "1x1",
                "Massive"
            };

            if (positive)
                platformShape++;
            else
                platformShape--;

            platformShape %= platformShapes.Length;
            if (platformShape < 0)
                platformShape = platformShapes.Length - 1;

            Buttons.GetIndex("Change Platform Shape").overlapText = "Change Platform Shape <color=grey>[</color><color=green>" + platformShapes[platformShape] + "</color><color=grey>]</color>";
        }

        public static PrimitiveType GetPlatformPrimitiveType()
        {
            return platformShape switch
            {
                0 => PrimitiveType.Sphere,
                1 => PrimitiveType.Cube,
                2 => PrimitiveType.Cylinder,
                _ => PrimitiveType.Cube,
            };
        }

        public static Vector3 GetPlatformScale()
        {
            return new[]
            {
                new Vector3(0.333f, 0.333f, 0.333f),
                new Vector3(0.333f, 0.333f, 0.333f),
                new Vector3(0.333f, 0.333f, 0.333f),
                new Vector3(0.025f, 0.3f, 0.4f),
                new Vector3(0.025f, 0.15f, 0.2f),
                new Vector3(0.025f, 0.3f, 0.8f),
                new Vector3(0.1f, 0.1f, 0.1f),
                new Vector3(0.025f, 1f, 1f)
            }[platformShape] * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);
        }

        private static readonly HashSet<Transform> platformRoots = new HashSet<Transform>();
        private static readonly List<Collider> disabledClipColliders = new List<Collider>();
        private static bool platformClipDisabled;
        private static bool worldClipDisabled;

        private static void RegisterPlatformRoot(GameObject platform)
        {
            if (platform == null)
                return;
            platformRoots.RemoveWhere(t => t == null);
            platformRoots.Add(platform.transform);
        }

        private static bool IsProtectedClipCollider(Collider col)
        {
            if (col == null || !col.enabled || col.isTrigger)
                return true;

            Transform tr = col.transform;
            if (platformRoots.Contains(tr.root))
                return true;

            if (GTPlayer.Instance != null && tr.IsChildOf(GTPlayer.Instance.transform))
                return true;

            if (GorillaTagger.Instance != null && tr.IsChildOf(GorillaTagger.Instance.transform))
                return true;

            if (VRRig.LocalRig != null && tr.IsChildOf(VRRig.LocalRig.transform))
                return true;

            if (menu != null && tr.IsChildOf(menu.transform))
                return true;

            return false;
        }

        private static void SyncWorldClipColliders()
        {
            bool shouldDisable = noclip || platformClipDisabled;
            if (shouldDisable == worldClipDisabled)
                return;

            worldClipDisabled = shouldDisable;
            if (shouldDisable)
            {
                platformRoots.RemoveWhere(t => t == null);
                disabledClipColliders.Clear();
                Collider[] allColliders = Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < allColliders.Length; i++)
                {
                    Collider col = allColliders[i];
                    if (IsProtectedClipCollider(col))
                        continue;

                    col.enabled = false;
                    disabledClipColliders.Add(col);
                }
            }
            else
            {
                for (int i = 0; i < disabledClipColliders.Count; i++)
                {
                    Collider col = disabledClipColliders[i];
                    if (col != null)
                        col.enabled = true;
                }
                disabledClipColliders.Clear();
            }
        }

        public static GameObject CreatePlatform()
        {
            GameObject platform = GameObject.CreatePrimitive(GetPlatformPrimitiveType());
            RegisterPlatformRoot(platform);
            platform.transform.localScale = GetPlatformScale();

            Renderer platformRenderer = platform.GetComponent<Renderer>();

            switch (platformMode)
            {
                case 1:
                case 6:
                    platformRenderer.enabled = false;
                    break;
                case 4:
                    UpdateClipColliders(false);
                    break;
                case 5:
                    platform.AddComponent<GorillaSurfaceOverride>().overrideIndex = 29;
                    if (glass == null)
                        glass = new Material(Shader.Find("GUI/Text Shader"));

                    platformRenderer.material = glass;
                    break;
            }

            if (!Buttons.GetIndex("Non-Sticky Platforms").enabled)
                FixStickyColliders(platform);

            if (platformRenderer.enabled && platform)
            {
                ColorChanger colorChanger = platform.AddComponent<ColorChanger>();
                colorChanger.colors = backgroundColor;

                if (platformMode == 2 || platformMode == 3)
                {
                    colorChanger.colors = colorChanger.colors.Clone();
                    colorChanger.colors.rainbow |= platformMode == 2;
                    colorChanger.colors.epileptic |= platformMode == 3;
                }
            }

            if (Buttons.GetIndex("Platform Outlines").enabled)
            {
                GameObject gameObject = GameObject.CreatePrimitive(GetPlatformPrimitiveType());
                Object.Destroy(gameObject.GetComponent<Collider>());
                gameObject.transform.parent = platform.transform;
                gameObject.transform.localPosition = Vector3.zero;
                gameObject.transform.localRotation = Quaternion.identity;
                gameObject.transform.localScale = new Vector3(0.95f, 1.05f, 1.05f);

                ColorChanger outlineColorChanger = gameObject.AddComponent<ColorChanger>();
                outlineColorChanger.colors = buttonColors[0];
            }
            return platform;
        }

        public static void SetPlatformPosition(GameObject platform, bool left)
        {
            var (position, rotation, _, _, right) = left ? ControllerUtilities.GetTrueLeftHand() : ControllerUtilities.GetTrueRightHand();

            platform.transform.position = position;
            platform.transform.rotation = rotation;

            if (Buttons.GetIndex("Non-Sticky Platforms").enabled)
                platform.transform.position += right * ((left ? 1f : -1f) * ((0.025f + platform.transform.localScale.x / 2f) * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f)));
        }

        public static int flySpeedCycle = 1;
        public static float _flySpeed = 10f;

        public static float FlySpeed
        {
            get => _flySpeed * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);
            set => _flySpeed = value;
        }

        public static int speedboostCycle = 1;
        public static float jspeed = 7.5f;
        public static float jmulti = 1.1f;

        public static int longarmCycle = 2;
        public static float armlength = 1.25f;

        public static GameObject leftplat;
        public static GameObject rightplat;
        public static void ProcessPlatform(bool left, bool value)
        {
            GameObject platform = left ? leftplat : rightplat;
            switch (value)
            {
                case true when platform == null:
                    {
                        GameObject newPlatform = CreatePlatform();
                        SetPlatformPosition(newPlatform, left);
                        if (left)
                            leftplat = newPlatform;
                        else
                            rightplat = newPlatform;

                        break;
                    }
                case false when platform != null:
                    {
                        platformRoots.Remove(platform.transform);
                        if (Buttons.GetIndex("Platform Gravity").enabled)
                        {
                            platform.AddComponent(typeof(Rigidbody));
                            Object.Destroy(platform.GetComponent<Collider>());
                            Object.Destroy(platform, 2f);
                        }
                        else
                            Object.Destroy(platform);

                        if (left)
                            leftplat = null;
                        else
                            rightplat = null;
                        if (platformMode == 4 && leftplat == null && rightplat == null)
                            UpdateClipColliders(true);

                        break;
                    }
            }
        }

        public static void Platforms(bool? left = null, bool? right = null)
        {
            if (platformMode == 6)
                Projectiles.GrabProjectile();

            ProcessPlatform(true, left ?? leftGrab);
            ProcessPlatform(false, right ?? rightGrab);
        }

        private static readonly Dictionary<bool, List<GameObject>> frozonicPlatforms = new Dictionary<bool, List<GameObject>>();
        private static readonly Dictionary<bool, int> platformIndex = new Dictionary<bool, int>();
        public static void HandleFrozone(bool left)
        {
            bool grip = left ? leftGrab : rightGrab;

            frozonicPlatforms.TryGetValue(left, out List<GameObject> frozonicPlatformList);
            if (frozonicPlatformList == null)
            {
                frozonicPlatformList = new List<GameObject>();
                frozonicPlatforms.Add(left, frozonicPlatformList);
            }

            platformIndex.TryGetValue(left, out int index);

            if (grip)
            {
                GameObject platform;
                if (frozonicPlatformList.Count >= 72)
                    platform = frozonicPlatformList[index];
                else
                {
                    platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    platform.GetComponent<Renderer>().material.color = backgroundColor.GetCurrentColor();
                    platform.transform.localScale = new Vector3(0.025f, 0.3f, 0.4f) * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);
                    platform.AddComponent<GorillaSurfaceOverride>().overrideIndex = 61;
                    RegisterPlatformRoot(platform);
                    frozonicPlatformList.Add(platform);
                }

                var (position, rotation, _, _, right) = left ? ControllerUtilities.GetTrueLeftHand() : ControllerUtilities.GetTrueRightHand();

                platform.transform.position = position + (right * ((left ? 1f : -1f) * ((0.025f + platform.transform.localScale.x / 2f) * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f))));
                platform.transform.rotation = rotation;

                index = (index + 1) % 72;
            }

            platformIndex[left] = index;

            if (!grip && frozonicPlatformList.Count > 0)
            {
                int platformIndex = frozonicPlatformList.Count - 1;

                Object.Destroy(frozonicPlatformList[platformIndex]);
                frozonicPlatformList.RemoveAt(platformIndex);
            }
        }

        public static void Frozone()
        {
            HandleFrozone(true);
            HandleFrozone(false);

            GorillaTagger.Instance.bodyCollider.enabled = !(leftGrab || rightGrab);
        }

        public static void ChangeSpeedBoostAmount(bool positive = true)
        {
            float[] jspeedamounts = { 2f, 7.5f, 8f, 9f, 200f };
            float[] jmultiamounts = { 0.5f, 1.1f, 1.5f, 2f, 10f };
            string[] speedNames = { "Slow", "Normal", "Middle", "Fast", "Ultra Fast" };

            if (positive)
                speedboostCycle++;
            else
                speedboostCycle--;

            speedboostCycle %= jspeedamounts.Length;
            if (speedboostCycle < 0)
                speedboostCycle = jspeedamounts.Length - 1;

            jspeed = jspeedamounts[speedboostCycle];
            jmulti = jmultiamounts[speedboostCycle];
            
            Buttons.GetIndex("Change Speed Boost Amount").overlapText = "Change Speed Boost Amount <color=grey>[</color><color=green>" + speedNames[speedboostCycle] + "</color><color=grey>]</color>";
        }

        public static void PlatformSpam()
        {
            if (rightGrab)
            {
                GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(platform.GetComponent<BoxCollider>());
                platform.GetComponent<Renderer>().material.color = backgroundColor.GetCurrentColor();
                platform.GetComponent<Renderer>().material.shader = Shader.Find("GorillaTag/UberShader");
                platform.transform.localScale = new Vector3(0.025f, 0.3f, 0.4f);
                platform.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                platform.transform.rotation = GorillaTagger.Instance.rightHandTransform.rotation;
                Object.Destroy(platform, 1f);
            }
        }

        public static void PlatformGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(platform.GetComponent<BoxCollider>());
                    platform.GetComponent<Renderer>().material.color = backgroundColor.GetCurrentColor();
                    platform.GetComponent<Renderer>().material.shader = Shader.Find("GorillaTag/UberShader");
                    platform.transform.localScale = new Vector3(0.025f, 0.3f, 0.4f);
                    platform.transform.position = NewPointer.transform.position;
                    platform.transform.rotation = Quaternion.Euler(Random.Range(0, 360), Random.Range(0, 360), Random.Range(0, 360));
                    Object.Destroy(platform, 1f);
                }
            }
        }

        public static void ChangeFlySpeed(bool positive = true)
        {
            float[] speedamounts = { 5f, 10f, 30f, 60f, 0.5f };
            string[] speedNames = { "Slow", "Normal", "Fast", "Extra Fast", "Extra Slow" };

            if (positive)
                flySpeedCycle++;
            else
                flySpeedCycle--;

            flySpeedCycle %= speedamounts.Length;
            if (flySpeedCycle < 0)
                flySpeedCycle = speedamounts.Length - 1;

            FlySpeed = speedamounts[flySpeedCycle];

            Buttons.GetIndex("Change Fly Speed").overlapText = "Change Fly Speed <color=grey>[</color><color=green>" + speedNames[flySpeedCycle] + "</color><color=grey>]</color>";
        }

        public static int autoBranchSpeedCycle = 1;
        public static float autoBranchSpeed = 10f;
        public static void ChangeAutoBranchSpeed(bool positive = true)
        {
            float[] speedamounts = { 5f, 10f, 15f, 20f, 30f };
            string[] speedNames = { "Slow", "Normal", "Fast", "Faster", "Extreme" };

            if (positive)
                autoBranchSpeedCycle++;
            else
                autoBranchSpeedCycle--;

            autoBranchSpeedCycle %= speedamounts.Length;
            if (autoBranchSpeedCycle < 0)
                autoBranchSpeedCycle = speedamounts.Length - 1;

            autoBranchSpeed = speedamounts[autoBranchSpeedCycle];
            Buttons.GetIndex("Change Auto Branch Speed").overlapText = "Change Auto Branch Speed <color=grey>[</color><color=green>" + speedNames[autoBranchSpeedCycle] + "</color><color=grey>]</color>";
        }

        public static int playspaceAbuseIndex;
        public static void ChangePlayspaceAbuseSpeed(bool positive = true)
        {
            float[] speedamounts = { 0.004f, 0.01f, 0.1f, 0.001f, 0.002f };
            string[] speedNames = { "Normal", "Fast", "Extra Fast", "Extra Slow", "Slow" };

            if (positive)
                playspaceAbuseIndex++;
            else
                playspaceAbuseIndex--;

            playspaceAbuseIndex %= speedamounts.Length;
            if (playspaceAbuseIndex < 0)
                playspaceAbuseIndex = speedamounts.Length - 1;

            playspaceAbusePower = speedamounts[playspaceAbuseIndex];

            Buttons.GetIndex("Change Playspace Abuse Speed").overlapText = "Change Playspace Abuse Speed <color=grey>[</color><color=green>" + speedNames[playspaceAbuseIndex] + "</color><color=grey>]</color>";
        }

        public static void ChangeArmLength(bool positive = true)
        {
            float[] lengthAmounts = { 0.75f, 1.1f, 1.25f, 1.5f, 2f };
            string[] lengthNames = { "Shorter", "Unnoticable", "Normal", "Long", "Extreme" };

            if (positive)
                longarmCycle++;
            else
                longarmCycle--;

            longarmCycle %= lengthAmounts.Length;
            if (longarmCycle < 0)
                longarmCycle = lengthAmounts.Length - 1;

            armlength = lengthAmounts[longarmCycle];
            Buttons.GetIndex("Change Arm Length").overlapText = "Change Arm Length <color=grey>[</color><color=green>" + lengthNames[longarmCycle] + "</color><color=grey>]</color>";
        }

        public static void Fly()
        {
            if (rightPrimary)
            {
                GTPlayer.Instance.transform.position += GorillaTagger.Instance.headCollider.transform.forward * (Time.deltaTime * FlySpeed);
                GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
            }
        }

        public static void TriggerFly()
        {
            if (rightTrigger > 0.5f)
            {
                GTPlayer.Instance.transform.position += GorillaTagger.Instance.headCollider.transform.forward * (Time.deltaTime * FlySpeed);
                GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
            }
        }

        private static bool alwaysZiplineActive;

        public static void Enable_AlwaysZipline() =>
            alwaysZiplineActive = true;

        public static void Disable_AlwaysZipline() =>
            alwaysZiplineActive = false;

        private static void AlwaysZiplineUpdate()
        {
            if (!leftGrab)
                return;

            Vector3 direction = GorillaTagger.Instance.headCollider.transform.forward;
            direction.y = 0f;
            direction.Normalize();

            GorillaTagger.Instance.rigidbody.linearVelocity = direction * 15f + Vector3.down * 1f;
        }

        public static void AlwaysZiplineToggle()
        {
            if (!alwaysZiplineActive || GTPlayer.Instance == null)
                return;

            AlwaysZiplineUpdate();
        }

        public static bool noclip;
        private static bool noclipHeld;
        private static bool noclipFlyHeld;

        private static void SetNoclip(bool noclipHeldNow, bool noclipFlyHeldNow)
        {
            noclipHeld = noclipHeldNow;
            noclipFlyHeld = noclipFlyHeldNow;

            bool shouldNoclip = noclipHeld || noclipFlyHeld;
            if (shouldNoclip == noclip || GTPlayer.Instance == null)
                return;

            noclip = shouldNoclip;
            SyncWorldClipColliders();
            if (!noclip)
                GTPlayer.Instance.ForceRigidBodySync();
        }

        public static void DisableNoclip()
        {
            SetNoclip(false, noclipFlyHeld);
        }

        public static void DisableConstantNoclip()
        {
            SetNoclip(false, noclipFlyHeld);
        }

        public static void ConstantNoclip()
        {
            SetNoclip(true, noclipFlyHeld);
            if (GTPlayer.Instance == null)
                return;
            Vector3 moveDir = Vector3.zero;
            Transform head = GorillaTagger.Instance?.headCollider != null ? GorillaTagger.Instance.headCollider.transform : GTPlayer.Instance.transform;
            if (Mathf.Abs(leftJoystick.x) > 0.2f || Mathf.Abs(leftJoystick.y) > 0.2f || Mathf.Abs(rightJoystick.y) > 0.2f)
                moveDir += head.forward * leftJoystick.y + head.right * leftJoystick.x + Vector3.up * rightJoystick.y;
            if (Input.GetKey(KeyCode.W)) moveDir += head.forward;
            if (Input.GetKey(KeyCode.S)) moveDir -= head.forward;
            if (Input.GetKey(KeyCode.D)) moveDir += head.right;
            if (Input.GetKey(KeyCode.A)) moveDir -= head.right;
            if (Input.GetKey(KeyCode.Space)) moveDir += Vector3.up;
            if (Input.GetKey(KeyCode.LeftControl)) moveDir -= Vector3.up;
            if (moveDir != Vector3.zero)
            {
                GTPlayer.Instance.transform.position += moveDir.normalized * (Time.deltaTime * FlySpeed);
                if (GorillaTagger.Instance?.rigidbody != null)
                    GorillaTagger.Instance.rigidbody.transform.position = GTPlayer.Instance.transform.position;
                GTPlayer.Instance.lastPosition = GTPlayer.Instance.transform.position;
                if (GorillaTagger.Instance?.headCollider != null)
                    GTPlayer.Instance.lastHeadPosition = GorillaTagger.Instance.headCollider.transform.position;
                GTPlayer.Instance.ForceRigidBodySync();
            }
        }

        public static void DisableNoclipFly()
        {
            SetNoclip(noclipHeld, false);
        }

        public static void NoclipFly()
        {
            if (rightPrimary)
            {
                GTPlayer.Instance.transform.position += GorillaTagger.Instance.headCollider.transform.forward * (Time.deltaTime * FlySpeed);
                if (GorillaTagger.Instance?.rigidbody != null)
                    GorillaTagger.Instance.rigidbody.transform.position = GTPlayer.Instance.transform.position;
                GTPlayer.Instance.lastPosition = GTPlayer.Instance.transform.position;
                if (GorillaTagger.Instance?.headCollider != null)
                    GTPlayer.Instance.lastHeadPosition = GorillaTagger.Instance.headCollider.transform.position;
                GTPlayer.Instance.ForceRigidBodySync();
            }

            SetNoclip(noclipHeld, rightPrimary);
        }

        public static void JoystickFly()
        {
            Vector2 joy = leftJoystick;

            if (Mathf.Abs(joy.x) > 0.3 || Mathf.Abs(joy.y) > 0.3)
            {
                GTPlayer.Instance.transform.position += GorillaTagger.Instance.headCollider.transform.forward * (Time.deltaTime * (joy.y * FlySpeed)) + GorillaTagger.Instance.headCollider.transform.right * (Time.deltaTime * (joy.x * FlySpeed));
                GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
            }
        }

        public static void BarkFly()
        {
            Vector3 inputDirection = new Vector3(leftJoystick.x, rightJoystick.y, leftJoystick.y);

            Vector3 playerForward = GTPlayer.Instance.bodyCollider.transform.forward.X_Z();
            Vector3 playerRight = GTPlayer.Instance.bodyCollider.transform.right.X_Z();

            Vector3 velocity = inputDirection.x * playerRight + inputDirection.y * Vector3.up + inputDirection.z * playerForward;
            velocity *= FlySpeed;
            GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.Lerp(GorillaTagger.Instance.rigidbody.linearVelocity, velocity, 0.12875f);

            // Our brains are thinking
            ZeroGravity();
        }

        public static void VelocityBarkFly()
        {
            if (Mathf.Abs(leftJoystick.x) > 0.3 || Mathf.Abs(leftJoystick.y) > 0.3 || Mathf.Abs(rightJoystick.x) > 0.3 || Mathf.Abs(rightJoystick.y) > 0.3)
                BarkFly();
        }

        public static void HandFly()
        {
            if (rightPrimary)
            {
                GTPlayer.Instance.transform.position += ControllerUtilities.GetTrueRightHand().forward * (Time.deltaTime * FlySpeed);
                GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
            }
        }

        public static void FlyTowardsGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    GTPlayer.Instance.transform.position += (lockTarget.transform.position - GorillaTagger.Instance.bodyCollider.transform.position) * (Time.deltaTime * FlySpeed);
                    GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = GetRigFromHit(Ray);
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
                    gunLocked = false;
            }
        }

        public static void SlingshotFly()
        {
            if (rightPrimary)
                GorillaTagger.Instance.rigidbody.linearVelocity += GTPlayer.Instance.headCollider.transform.forward * (Time.deltaTime * (FlySpeed * 2));
        }

        public static void ZeroGravitySlingshotFly()
        {
            if (rightPrimary)
            {
                ZeroGravity();
                GorillaTagger.Instance.rigidbody.linearVelocity += GTPlayer.Instance.headCollider.transform.forward * (Time.deltaTime * FlySpeed);
            }
        }

        public static float startX = -1f;
        public static float startY = -1f;

        public static float subThingy;
        public static float subThingyZ;

        public static Vector3 lastPosition = Vector3.zero;
        public static void WASDFly()
        {
            bool stationary = !Buttons.GetIndex("Disable Stationary WASD Fly").enabled;

            bool W = Input.GetKey(KeyCode.W);
            bool A = Input.GetKey(KeyCode.A);
            bool S = Input.GetKey(KeyCode.S);
            bool D = Input.GetKey(KeyCode.D);
            bool Space = Input.GetKey(KeyCode.Space);
            bool Ctrl = Input.GetKey(KeyCode.LeftControl);
            bool Shift = Input.GetKey(KeyCode.LeftShift);
            bool Alt = Input.GetKey(KeyCode.LeftAlt);

            bool LeftArrow = Input.GetKey(KeyCode.LeftArrow);
            bool RightArrow = Input.GetKey(KeyCode.RightArrow);
            bool UpArrow = Input.GetKey(KeyCode.UpArrow);
            bool DownArrow = Input.GetKey(KeyCode.DownArrow);

            if (stationary || W || A || S || D || Space || Ctrl)
                GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;

            if (!menu && GTPlayer.Instance != null)
            {
                Transform parentTransform = GTPlayer.Instance.GetControllerTransform(false).parent;

                float turnSpeed = 250f;
                
                if (LeftArrow)
                    parentTransform.eulerAngles += new Vector3(0, -turnSpeed, 0) * Time.deltaTime;
                if (RightArrow)
                    parentTransform.eulerAngles += new Vector3(0, turnSpeed, 0) * Time.deltaTime;
                if (UpArrow)
                    parentTransform.eulerAngles += new Vector3(-turnSpeed, 0, 0) * Time.deltaTime;
                if (DownArrow)
                    parentTransform.eulerAngles += new Vector3(turnSpeed, 0, 0) * Time.deltaTime;
                
                Mouse mouse = Mouse.current;
                if (mouse?.rightButton.isPressed ?? false)
                {
                    const float mouseLookSensitivity = 0.2f;
                    Vector2 delta = mouse.delta.ReadValue();
                    Vector3 euler = parentTransform.eulerAngles;
                    float pitch = euler.x > 180f ? euler.x - 360f : euler.x;
                    float yaw = euler.y + delta.x * mouseLookSensitivity;

                    pitch = Mathf.Clamp(pitch - delta.y * mouseLookSensitivity, -90f, 90f);
                    parentTransform.rotation = Quaternion.Euler(pitch, yaw, euler.z);
                }
                else
                {
                    startX = -1f;
                    startY = -1f;
                }

                float speed = FlySpeed;
                if (Shift)
                    speed *= 2f;
                else if (Alt)
                    speed /= 2;

                if (W)
                    GorillaTagger.Instance.rigidbody.transform.position += GTPlayer.Instance.GetControllerTransform(false).parent.forward * (Time.deltaTime * speed);

                if (S)
                    GorillaTagger.Instance.rigidbody.transform.position += GTPlayer.Instance.GetControllerTransform(false).parent.forward * (Time.deltaTime * -speed);

                if (A)
                    GorillaTagger.Instance.rigidbody.transform.position += GTPlayer.Instance.GetControllerTransform(false).parent.right * (Time.deltaTime * -speed);

                if (D)
                    GorillaTagger.Instance.rigidbody.transform.position += GTPlayer.Instance.GetControllerTransform(false).parent.right * (Time.deltaTime * speed);

                if (Space)
                    GorillaTagger.Instance.rigidbody.transform.position += new Vector3(0f, Time.deltaTime * speed, 0f);

                if (Ctrl)
                    GorillaTagger.Instance.rigidbody.transform.position += new Vector3(0f, Time.deltaTime * -speed, 0f);

                VRRig.LocalRig.head.rigTarget.transform.rotation = GorillaTagger.Instance.headCollider.transform.rotation;
            }

            if (!W && !A && !S && !D && !Space && !Ctrl && lastPosition != Vector3.zero && stationary)
                GorillaTagger.Instance.rigidbody.transform.position = lastPosition;
            else
                lastPosition = GorillaTagger.Instance.rigidbody.transform.position;
        }


        private static float driveSpeed;
        public static int driveInt;
        public static void ChangeDriveSpeed(bool positive = true)
        {
            float[] speedamounts = { 10f, 30f, 50f, 100f, 3f };
            string[] speedNames = { "Normal", "Fast", "Ultra Fast", "The Flash", "Slow",  };

            if (positive)
                driveInt++;
            else
                driveInt--;

            driveInt %= speedamounts.Length;
            if (driveInt < 0)
                driveInt = speedamounts.Length - 1;

            driveSpeed = speedamounts[driveInt];
            Buttons.GetIndex("cdSpeed").overlapText = "Change Drive Speed <color=grey>[</color><color=green>" + speedNames[driveInt] + "</color><color=grey>]</color>";
        }

        public static int fastRopesInt;
        public static void ChangeFastRopesSpeed(bool positive = true)
        {
            float[] speedamounts = { 5f, 10f, 30f };
            string[] speedNames = { "Normal", "Fast", "Ultra Fast", };

            if (positive)
                fastRopesInt++;
            else
                fastRopesInt--;

            fastRopesInt %= speedamounts.Length;
            if (fastRopesInt < 0)
                fastRopesInt = speedamounts.Length - 1;

            RopePatch.amplifier = speedamounts[fastRopesInt];
            Buttons.GetIndex("Change Fast Ropes Speed").overlapText = "Change Fast Ropes Speed <color=grey>[</color><color=green>" + speedNames[fastRopesInt] + "</color><color=grey>]</color>";
        }



        public static Vector2 driveLerpDirection = Vector2.zero;
        public static void Drive()
        {
            Vector2 joy = leftJoystick;
            driveLerpDirection = Vector2.Lerp(driveLerpDirection, joy, 0.05f);

            Vector3 addition = GorillaTagger.Instance.bodyCollider.transform.forward * driveLerpDirection.y + GorillaTagger.Instance.bodyCollider.transform.right * driveLerpDirection.x;
            Physics.Raycast(GorillaTagger.Instance.bodyCollider.transform.position - new Vector3(0f, 0.2f, 0f), Vector3.down, out var Ray, 512f, GTPlayer.Instance.locomotionEnabledLayers);
            Vector3 targetVelocity = addition * driveSpeed;

            if (Ray.distance < 0.2f && (Mathf.Abs(driveLerpDirection.x) > 0.05f || Mathf.Abs(driveLerpDirection.y) > 0.05f))
                GorillaTagger.Instance.rigidbody.linearVelocity = new Vector3(targetVelocity.x, GorillaTagger.Instance.rigidbody.linearVelocity.y, targetVelocity.z);
        }

        public static void HardDrive()
        {
            bool elevatedStickyDrive = Buttons.GetIndex("Elevated Sticky Drive").enabled;
            if ((Mathf.Abs(leftJoystick.x) > 0.05f || Mathf.Abs(leftJoystick.y) > 0.05f) && closePosition == Vector3.zero)
            {
                Vector3 direction = GorillaTagger.Instance.bodyCollider.transform.forward * leftJoystick.y
                                  + GorillaTagger.Instance.bodyCollider.transform.right * leftJoystick.x;

                Vector3 raycastPosition = GorillaTagger.Instance.bodyCollider.transform.position
                    + Vector3.up * 5f
                    + direction * (Time.deltaTime * driveSpeed);
                Physics.Raycast(raycastPosition, Vector3.down, out var Ray, 50f, GTPlayer.Instance.locomotionEnabledLayers);

                Vector3 targetPosition = Ray.point == Vector3.zero ? raycastPosition : Ray.point;

                TeleportPlayer(targetPosition + Vector3.up * (elevatedStickyDrive ? 0.7f : 0.2f));
                GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
            }
        }

        private static bool previousDash;
        public static void Dash()
        {
            if (rightPrimary && !previousDash)
                GorillaTagger.Instance.rigidbody.linearVelocity += GTPlayer.Instance.headCollider.transform.forward * FlySpeed;
            
            previousDash = rightPrimary;
        }
        
        private static readonly float revCooldown = 0.5f;
        private static float nextrevTime = 0f;
        public static void ReverseVelocity()
        {
            if (Time.time < nextrevTime)
                return;

            if (rightPrimary)
            {
                GorillaTagger.Instance.rigidbody.linearVelocity = -GorillaTagger.Instance.rigidbody.linearVelocity;

                nextrevTime = Time.time + revCooldown;
            }
        }

        private static float flapTime;
        public static void BirdFly()
        {
            if (Vector3.Distance(GorillaTagger.Instance.leftHandTransform.position, GorillaTagger.Instance.headCollider.transform.position) < 0.63f || Vector3.Distance(GorillaTagger.Instance.rightHandTransform.position, GorillaTagger.Instance.headCollider.transform.position) < 0.63f)
                return;

            if (Vector3.Distance(GorillaTagger.Instance.leftHandTransform.position, GorillaTagger.Instance.rightHandTransform.position) < 1f)
                return;
            if (Physics.Raycast(GorillaTagger.Instance.bodyCollider.attachedRigidbody.position, Vector3.down, hitInfo: out _, Physics.AllLayers))
                return;

            UnityEngine.XR.InputDevice LeftHand = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            UnityEngine.XR.InputDevice RightHand = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

            if (LeftHand.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceVelocity, out Vector3 leftVel) && RightHand.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceVelocity, out Vector3 rightVel))
            {
                if (Time.time - flapTime < 0.4f) return;

                if (leftVel.y < -1.2f && rightVel.y < -1.2f)
                {
                    float force = Mathf.Min(6f * ((Mathf.Abs(leftVel.y) + Mathf.Abs(rightVel.y)) / 2f) / 1.2f, 9f);
                    GorillaTagger.Instance.bodyCollider.attachedRigidbody.AddForce(Vector3.up * force, ForceMode.VelocityChange);
                        
                    flapTime = Time.time;
                }
            }
        }

        public static void IronMan()
        {
            Rigidbody rb = GorillaTagger.Instance.rigidbody;

            if (leftPrimary)
            {
                Vector3 leftForce = FlySpeed * -GorillaTagger.Instance.leftHandTransform.right;
                rb.AddForce(leftForce * Time.deltaTime, ForceMode.VelocityChange);

                float hapticStrength = GorillaTagger.Instance.tapHapticStrength / 50f * rb.linearVelocity.magnitude;
                GorillaTagger.Instance.StartVibration(true, hapticStrength, GorillaTagger.Instance.tapHapticDuration);
            }

            if (rightPrimary)
            {
                Vector3 rightForce = FlySpeed * GorillaTagger.Instance.rightHandTransform.right;
                rb.AddForce(rightForce * Time.deltaTime, ForceMode.VelocityChange);

                float hapticStrength = GorillaTagger.Instance.tapHapticStrength / 50f * rb.linearVelocity.magnitude;
                GorillaTagger.Instance.StartVibration(false, hapticStrength, GorillaTagger.Instance.tapHapticDuration);
            }
        }


        private static float loaoalsode;
        private static BalloonHoldable GetTargetBalloon()
        {
            foreach (BalloonHoldable balloo in GetAllType<BalloonHoldable>())
            {
                if (balloo.IsMyItem())
                    return balloo;
            }
            if (Time.time > loaoalsode)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You must equip a balloon.");
                loaoalsode = Time.time + 1f;
            }
            return null;
        }

        public static Vector3 rightgrapplePoint;
        public static Vector3 leftgrapplePoint;
        public static SpringJoint rightjoint;
        public static SpringJoint leftjoint;
        public static bool isLeftGrappling;
        public static bool isRightGrappling;

        public static void SpiderMan()
        {
            if (leftGrab)
            {
                if (!isLeftGrappling)
                {
                    isLeftGrappling = true;
                    GorillaTagger.Instance.rigidbody.linearVelocity += GorillaTagger.Instance.leftHandTransform.forward * 5f;
                    if (PhotonNetwork.InRoom)
                    {
                        GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", RpcTarget.All, 89, true, 999999f);
                    } else
                        VRRig.LocalRig.PlayHandTapLocal(89, true, 999999f);
                    
                    RPCProtection();

                    leftgrapplePoint = GorillaTagger.Instance.leftHandTransform.position + GorillaTagger.Instance.leftHandTransform.forward * 16f;

                    leftjoint = GorillaTagger.Instance.gameObject.AddComponent<SpringJoint>();
                    leftjoint.autoConfigureConnectedAnchor = false;
                    leftjoint.connectedAnchor = leftgrapplePoint;

                    float leftdistanceFromPoint = Vector3.Distance(GorillaTagger.Instance.rigidbody.position, leftgrapplePoint);

                    leftjoint.maxDistance = leftdistanceFromPoint * 0.8f;
                    leftjoint.minDistance = leftdistanceFromPoint * 0.25f;

                    leftjoint.spring = 10f;
                    leftjoint.damper = 50f;
                    leftjoint.massScale = 12f;
                }

                GameObject line = new GameObject("Line");
                LineRenderer liner = line.AddComponent<LineRenderer>();
                if (smoothLines)
                {
                    liner.numCapVertices = 10;
                    liner.numCornerVertices = 5;
                }
                Color thecolor = Color.red;
                liner.startColor = thecolor; liner.endColor = thecolor; liner.startWidth = 0.025f; liner.endWidth = 0.025f; liner.positionCount = 2; liner.useWorldSpace = true;
                liner.SetPosition(0, GorillaTagger.Instance.leftHandTransform.position);
                liner.SetPosition(1, leftgrapplePoint);
                liner.material.shader = Shader.Find("GorillaTag/UberShader");
                Object.Destroy(line, Time.deltaTime);
            }
            else
            {
                Vector3 EndPosition = GorillaTagger.Instance.leftHandTransform.position + GorillaTagger.Instance.leftHandTransform.forward * 16f;

                GameObject line = new GameObject("Line");
                LineRenderer liner = line.AddComponent<LineRenderer>();
                if (smoothLines)
                {
                    liner.numCapVertices = 10;
                    liner.numCornerVertices = 5;
                }
                liner.material.shader = Shader.Find("Sprites/Default");
                liner.startColor = backgroundColor.GetCurrentColor() - new Color32(0, 0, 0, 128);
                liner.endColor = backgroundColor.GetCurrentColor(0.5f) - new Color32(0, 0, 0, 128);
                liner.startWidth = 0.025f;
                liner.endWidth = 0.025f;
                liner.positionCount = 2;
                liner.useWorldSpace = true;
                liner.SetPosition(0, GorillaTagger.Instance.leftHandTransform.position);
                liner.SetPosition(1, EndPosition);
                Object.Destroy(line, Time.deltaTime);

                isLeftGrappling = false;
                Object.Destroy(leftjoint);
            }

            if (rightGrab)
            {
                if (!isRightGrappling)
                {
                    isRightGrappling = true;
                    GorillaTagger.Instance.rigidbody.linearVelocity += GorillaTagger.Instance.rightHandTransform.forward * 5f;
                    if (PhotonNetwork.InRoom)
                    {
                        GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", RpcTarget.All, 89, false, 999999f);
                        RPCProtection();
                    }
                    else
                        VRRig.LocalRig.PlayHandTapLocal(89, false, 999999f);

                    rightgrapplePoint = GorillaTagger.Instance.rightHandTransform.position + GorillaTagger.Instance.rightHandTransform.forward * 16f;

                    if (rightgrapplePoint == Vector3.zero)
                        rightgrapplePoint = GorillaTagger.Instance.rightHandTransform.position + GorillaTagger.Instance.rightHandTransform.forward * 512f;

                    rightjoint = GorillaTagger.Instance.gameObject.AddComponent<SpringJoint>();
                    rightjoint.autoConfigureConnectedAnchor = false;
                    rightjoint.connectedAnchor = rightgrapplePoint;

                    float rightdistanceFromPoint = Vector3.Distance(GorillaTagger.Instance.rigidbody.position, rightgrapplePoint);

                    rightjoint.maxDistance = rightdistanceFromPoint * 0.8f;
                    rightjoint.minDistance = rightdistanceFromPoint * 0.25f;

                    rightjoint.spring = 10f;
                    rightjoint.damper = 50f;
                    rightjoint.massScale = 12f;
                }

                GameObject line = new GameObject("Line");
                LineRenderer liner = line.AddComponent<LineRenderer>();
                if (smoothLines)
                {
                    liner.numCapVertices = 10;
                    liner.numCornerVertices = 5;
                }
                Color thecolor = Color.red;
                liner.startColor = thecolor; liner.endColor = thecolor; liner.startWidth = 0.025f; liner.endWidth = 0.025f; liner.positionCount = 2; liner.useWorldSpace = true;
                liner.SetPosition(0, GorillaTagger.Instance.rightHandTransform.position);
                liner.SetPosition(1, rightgrapplePoint);
                liner.material.shader = Shader.Find("GorillaTag/UberShader");
                Object.Destroy(line, Time.deltaTime);
            }
            else
            {
                Vector3 EndPosition = GorillaTagger.Instance.rightHandTransform.position + GorillaTagger.Instance.rightHandTransform.forward * 16f;

                GameObject line = new GameObject("Line");
                LineRenderer liner = line.AddComponent<LineRenderer>();
                if (smoothLines)
                {
                    liner.numCapVertices = 10;
                    liner.numCornerVertices = 5;
                }
                liner.material.shader = Shader.Find("Sprites/Default");
                liner.startColor = backgroundColor.GetCurrentColor() - new Color32(0, 0, 0, 128);
                liner.endColor = backgroundColor.GetCurrentColor(0.5f) - new Color32(0, 0, 0, 128);
                liner.startWidth = 0.025f;
                liner.endWidth = 0.025f;
                liner.positionCount = 2;
                liner.useWorldSpace = true;
                liner.SetPosition(0, GorillaTagger.Instance.rightHandTransform.position);
                liner.SetPosition(1, EndPosition);
                Object.Destroy(line, Time.deltaTime);

                isRightGrappling = false;
                Object.Destroy(rightjoint);
            }
        }

        public static void GrapplingHooks()
        {
            if (leftGrab)
            {
                if (!isLeftGrappling)
                {
                    isLeftGrappling = true;
                    GorillaTagger.Instance.rigidbody.linearVelocity += GorillaTagger.Instance.leftHandTransform.forward * 5f;
                    if (PhotonNetwork.InRoom)
                    {
                        GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", RpcTarget.All, 89, true, 999999f);
                    }
                    else
                        VRRig.LocalRig.PlayHandTapLocal(89, true, 999999f);

                    RPCProtection();
                    leftgrapplePoint = GorillaTagger.Instance.leftHandTransform.position + GorillaTagger.Instance.leftHandTransform.forward * 16f;
                }
                else
                    GorillaTagger.Instance.rigidbody.linearVelocity += Vector3.Normalize(leftgrapplePoint - GorillaTagger.Instance.leftHandTransform.position) * 0.5f;

                GameObject line = new GameObject("Line");
                LineRenderer liner = line.AddComponent<LineRenderer>();
                if (smoothLines)
                {
                    liner.numCapVertices = 10;
                    liner.numCornerVertices = 5;
                }
                Color thecolor = Color.red;
                liner.startColor = thecolor; liner.endColor = thecolor; liner.startWidth = 0.025f; liner.endWidth = 0.025f; liner.positionCount = 2; liner.useWorldSpace = true;
                liner.SetPosition(0, GorillaTagger.Instance.leftHandTransform.position);
                liner.SetPosition(1, leftgrapplePoint);
                liner.material.shader = Shader.Find("GorillaTag/UberShader");
                Object.Destroy(line, Time.deltaTime);
            }
            else
            {
                Vector3 EndPosition = GorillaTagger.Instance.leftHandTransform.position + GorillaTagger.Instance.leftHandTransform.forward * 16f;

                GameObject line = new GameObject("Line");
                LineRenderer liner = line.AddComponent<LineRenderer>();
                if (smoothLines)
                {
                    liner.numCapVertices = 10;
                    liner.numCornerVertices = 5;
                }
                liner.material.shader = Shader.Find("Sprites/Default");
                liner.startColor = backgroundColor.GetCurrentColor() - new Color32(0, 0, 0, 128);
                liner.endColor = backgroundColor.GetCurrentColor(0.5f) - new Color32(0, 0, 0, 128);
                liner.startWidth = 0.025f;
                liner.endWidth = 0.025f;
                liner.positionCount = 2;
                liner.useWorldSpace = true;
                liner.SetPosition(0, GorillaTagger.Instance.leftHandTransform.position);
                liner.SetPosition(1, EndPosition);
                Object.Destroy(line, Time.deltaTime);

                isLeftGrappling = false;
                Object.Destroy(leftjoint);
            }

            if (rightGrab)
            {
                if (!isRightGrappling)
                {
                    isRightGrappling = true;
                    GorillaTagger.Instance.rigidbody.linearVelocity += GorillaTagger.Instance.rightHandTransform.forward * 5f;
                    if (PhotonNetwork.InRoom)
                    {
                        GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", RpcTarget.All, 89, false, 999999f);
                        RPCProtection();
                    }
                    else
                        VRRig.LocalRig.PlayHandTapLocal(89, false, 999999f);

                    rightgrapplePoint = GorillaTagger.Instance.rightHandTransform.position + GorillaTagger.Instance.rightHandTransform.forward * 16f;
                } else
                    GorillaTagger.Instance.rigidbody.linearVelocity += Vector3.Normalize(rightgrapplePoint - GorillaTagger.Instance.rightHandTransform.position) * 0.5f;

                GameObject line = new GameObject("Line");
                LineRenderer liner = line.AddComponent<LineRenderer>();
                if (smoothLines)
                {
                    liner.numCapVertices = 10;
                    liner.numCornerVertices = 5;
                }
                Color thecolor = Color.red;
                liner.startColor = thecolor; liner.endColor = thecolor; liner.startWidth = 0.025f; liner.endWidth = 0.025f; liner.positionCount = 2; liner.useWorldSpace = true;
                liner.SetPosition(0, GorillaTagger.Instance.rightHandTransform.position);
                liner.SetPosition(1, rightgrapplePoint);
                liner.material.shader = Shader.Find("GorillaTag/UberShader");
                Object.Destroy(line, Time.deltaTime);
            }
            else
            {
                Vector3 EndPosition = GorillaTagger.Instance.rightHandTransform.position + GorillaTagger.Instance.rightHandTransform.forward * 16f;

                GameObject line = new GameObject("Line");
                LineRenderer liner = line.AddComponent<LineRenderer>();
                if (smoothLines)
                {
                    liner.numCapVertices = 10;
                    liner.numCornerVertices = 5;
                }
                liner.material.shader = Shader.Find("Sprites/Default");
                liner.startColor = backgroundColor.GetCurrentColor() - new Color32(0, 0, 0, 128);
                liner.endColor = backgroundColor.GetCurrentColor(0.5f) - new Color32(0, 0, 0, 128);
                liner.startWidth = 0.025f;
                liner.endWidth = 0.025f;
                liner.positionCount = 2;
                liner.useWorldSpace = true;
                liner.SetPosition(0, GorillaTagger.Instance.rightHandTransform.position);
                liner.SetPosition(1, EndPosition);
                Object.Destroy(line, Time.deltaTime);

                isRightGrappling = false;
            }
        }

        public static void DisableSpiderMan()
        {
            isLeftGrappling = false;
            Object.Destroy(leftjoint);
            isRightGrappling = false;
            Object.Destroy(rightjoint);
        }

        public static void NetworkedGrappleMods()
        {
            if (Buttons.GetIndex("Spider Man").enabled || Buttons.GetIndex("Grappling Hooks").enabled)
            {
                if (isLeftGrappling || isRightGrappling)
                {
                    BalloonHoldable tb = GetTargetBalloon();

                    tb.balloonState = BalloonHoldable.BalloonStates.Normal;
                    tb.maxDistanceFromOwner = float.MaxValue;

                    tb.rigidbodyInstance.isKinematic = true;
                    tb.gameObject.GetComponent<BalloonDynamics>().stringLength = 512f;
                    tb.gameObject.GetComponent<BalloonDynamics>().stringStrength = 512f;
                    tb.gameObject.GetComponent<BalloonDynamics>().enableDynamics = false;

                    if (tb != null)
                    {
                        if (isLeftGrappling || isRightGrappling)
                        {
                            if (!tb.lineRenderer.enabled)
                                tb.currentState = TransferrableObject.PositionState.InLeftHand;
                        }

                        if (isLeftGrappling)
                        {
                            tb.transform.position = leftgrapplePoint;
                            tb.transform.LookAt(GorillaTagger.Instance.leftHandTransform.position);
                        }
                        else
                        {
                            tb.transform.position = rightgrapplePoint;
                            tb.transform.LookAt(GorillaTagger.Instance.rightHandTransform.position);
                            tb.transform.Rotate(Vector3.left, 90f, Space.Self);
                        }
                    }
                }
                else
                {
                    BalloonHoldable tb = GetTargetBalloon();
                    BalloonHoldable.BalloonStates balloonState = tb.balloonState;

                    if (balloonState != BalloonHoldable.BalloonStates.Pop && balloonState != BalloonHoldable.BalloonStates.Waiting && balloonState != BalloonHoldable.BalloonStates.Refilling && balloonState != BalloonHoldable.BalloonStates.Returning)
                        tb.balloonState = BalloonHoldable.BalloonStates.Normal;
                    
                    tb.rigidbodyInstance.isKinematic = false;
                    tb.gameObject.GetComponent<BalloonDynamics>().stringLength = 0.5f;
                    tb.gameObject.GetComponent<BalloonDynamics>().stringStrength = 0.9f;
                    tb.gameObject.GetComponent<BalloonDynamics>().enableDynamics = true;

                    if (tb != null)
                        tb.currentState = TransferrableObject.PositionState.Dropped;
                }
            }
        }

        // We present to you: *misery*
            // -- ii & kingofnetflix

        // TODO: Add parallax to cameras to simulate 3D views
        // TODO: Calculate proper velocity, rotation, and position when going through portals instead of cheating and just giving some basic stuff

        public static GameObject portalGun;
        public static GameObject bluePortal;
        public static GameObject orangePortal;
        public static GameObject crosshair;

        public static bool playedOpen;
        public static bool flipped;
        public static bool inPortal;

        public static float portalDelay;
        public static float flipDelay;

        public static bool IsOverlapping(Collider collider, Vector3 center, float radius)
        {
            Vector3 closest = collider.ClosestPoint(center);
            bool centerInside = closest == center;

            float distSqr = (closest - center).sqrMagnitude;
            bool overlaps = distSqr <= radius * radius;

            return centerInside || overlaps;
        }

        public static bool IsOverlapping(Collider colliderA, Collider colliderB, float radius)
        {
            Vector3 center = colliderB.ClosestPoint(colliderA.transform.position);

            Vector3 closest = colliderA.ClosestPoint(colliderB.transform.position);
            bool centerInside = closest == center;

            float distSqr = (closest - center).sqrMagnitude;
            bool overlaps = distSqr <= radius * radius;

            return centerInside || overlaps;
        }

        public static void PortalGun()
        {
            if (portalGun == null)
            {
                portalGun = LoadObject<GameObject>("PortalGun");
                portalGun.transform.SetParent(VRRig.LocalRig.rightHandTransform.parent, false);
                Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Movement/PortalGun/portalgun_powerup.ogg", "Audio/Mods/Movement/PortalGun/portalgun_powerup.ogg"), buttonClickVolume / 10f);
            }

            if (portalGun)
            {
                Transform RayPoint = portalGun.transform.Find("PortalGun/Ray");
                Physics.Raycast(RayPoint.position, RayPoint.forward, out var ray, 512f, GTPlayer.Instance.locomotionEnabledLayers);

                if (crosshair == null)
                {
                    crosshair = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    crosshair.transform.localScale = new Vector3(0.025f, 0.025f, 0.025f);
                    crosshair.GetComponent<Renderer>().material.color = Color.white;
                    Object.Destroy(crosshair.GetComponent<Collider>());
                }

                if (crosshair)
                    crosshair.transform.position = ray.point == Vector3.zero ? (RayPoint.transform.position + (RayPoint.transform.forward * 20f)) : ray.point;

                if (rightTrigger > 0.5f && Time.time > portalDelay)
                {
                    var portalNotToUse = flipped ? bluePortal : orangePortal;
                    if (portalNotToUse && (Vector3.Distance(ray.point, portalNotToUse.transform.position) < 1f || ray.point == Vector3.zero))
                    {
                        Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Movement/PortalGun/portal_invalid.ogg", "Audio/Mods/Movement/PortalGun/portal_invalid.ogg"), buttonClickVolume / 10f);
                        portalDelay = Time.time + 0.5f;
                        return;
                    }
                    Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Movement/PortalGun/portalgun_blue.ogg", "Audio/Mods/Movement/PortalGun/portalgun_blue.ogg"), buttonClickVolume / 10f);
                    GameObject portalToUse;
                    if (flipped)
                    {
                        if (orangePortal == null)
                            orangePortal = GetPortal(true);
                        portalToUse = orangePortal;
                    }
                    else
                    {
                        if (bluePortal == null)
                            bluePortal = GetPortal(false);
                        portalToUse = bluePortal;
                    }
                    portalToUse.transform.position = ray.point + ray.normal * 0.075f;
                    portalToUse.transform.rotation = Quaternion.LookRotation(ray.normal, Vector3.up) * Quaternion.Euler(90, 0, 0);
                    CoroutineManager.instance.StartCoroutine(AnimatePortalScale(portalToUse, 0.3f));
                    portalDelay = Time.time + 0.5f;
                }
                if (rightGrab && Time.time > flipDelay)
                {
                    flipped = !flipped;
                    Color32 color = flipped ? new Color32(255, 150, 0, 1) : new Color32(0, 183, 255, 1);
                    portalGun.transform.Find("PortalGun/Light").GetComponent<Renderer>().material.color = color;
                    portalGun.transform.Find("PortalGun/Light/Tube").GetComponent<Renderer>().material.color = color;

                    Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Movement/PortalGun/portalgun_fizzle.ogg", "Audio/Mods/Movement/PortalGun/portalgun_fizzle.ogg"), buttonClickVolume / 10f);
                    flipDelay = Time.time + 0.5f;
                }
                if (bluePortal && orangePortal)
                {
                    GameObject blueView = bluePortal.transform.Find("Rim/View").gameObject;
                    GameObject orangeView = orangePortal.transform.Find("Rim/View").gameObject;

                    if (!blueView.activeSelf)
                    {
                        blueView.SetActive(true);
                        bluePortal.transform.Find("Rim/Static").gameObject.SetActive(false);
                        if (Buttons.GetIndex("High Quality Portals").enabled)
                            UpdateCameraRes(bluePortal.transform.Find("Rim/Camera/Eye").GetComponent<Camera>());
                    }
                        
                    if (!orangeView.activeSelf)
                    {
                        orangeView.SetActive(true);
                        orangePortal.transform.Find("Rim/Static").gameObject.SetActive(false);
                        if (Buttons.GetIndex("High Quality Portals").enabled)
                            UpdateCameraRes(orangePortal.transform.Find("Rim/Camera/Eye").GetComponent<Camera>());
                    }

                    if (blueView.activeSelf && orangeView.activeSelf && !playedOpen)
                    {
                        string sound = flipped ? "portal_open1.ogg" : "portal_open2.ogg";
                        Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Movement/PortalGun/{sound}", $"Audio/Mods/Movement/PortalGun/{sound}"), buttonClickVolume / 10f);

                        PortalTrigger blueTrigger = blueView.GetOrAddComponent<PortalTrigger>();
                        PortalTrigger orangeTrigger = orangeView.GetOrAddComponent<PortalTrigger>();

                        blueTrigger.destination = orangePortal;
                        orangeTrigger.destination = bluePortal;
                        
                        playedOpen = true;
                    }
                }
                if (rightPrimary && (bluePortal || orangePortal))
                {
                    Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Movement/PortalGun/portal_close.ogg", "Audio/Mods/Movement/PortalGun/portal_close.ogg"), buttonClickVolume / 10f);
                    Object.Destroy(bluePortal);
                    Object.Destroy(orangePortal);
                    playedOpen = false;
                }
            }

            if (bluePortal && orangePortal)
            {
                bool goingThrough = false;
                foreach (GameObject portal in new[] { bluePortal, orangePortal })
                {
                    if (Vector3.Distance(portal.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 0.6f)
                    {
                        goingThrough = true;
                        break;
                    }
                }

                switch (goingThrough)
                {
                    case true when !inPortal:
                        Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Movement/PortalGun/portal_enter1.ogg", "Audio/Mods/Movement/PortalGun/portal_enter1.ogg"), buttonClickVolume / 10f);
                        break;
                    case false when inPortal:
                        Play2DAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Movement/PortalGun/portal_exit1.ogg", "Audio/Mods/Movement/PortalGun/portal_exit1.ogg"), buttonClickVolume / 10f);
                        break;
                }

                inPortal = goingThrough;

                GTPlayer.Instance.leftHand.isHolding = false;
                foreach (GameObject _ in new[] { bluePortal, orangePortal })
                {
                    if (IsOverlapping(_.transform.Find("Rim/View").GetComponent<Collider>(), ControllerUtilities.GetTrueLeftHand().position, 0.1f))
                    {
                        GTPlayer.Instance.leftHand.isHolding = true;
                        break;
                    }
                }

                GTPlayer.Instance.rightHand.isHolding = false;
                foreach (GameObject _ in new[] { bluePortal, orangePortal })
                {
                    if (IsOverlapping(_.transform.Find("Rim/View").GetComponent<Collider>(), ControllerUtilities.GetTrueRightHand().position, 0.1f))
                    {
                        GTPlayer.Instance.rightHand.isHolding = true;
                        break;
                    } 
                }

                GorillaTagger.Instance.bodyCollider.enabled = true;
                foreach (GameObject _ in new[] { bluePortal, orangePortal })
                {
                    if (IsOverlapping(_.transform.Find("Rim/View").GetComponent<Collider>(), GTPlayer.Instance.bodyCollider.transform.position, 0.05f))
                    {
                        GTPlayer.Instance.bodyCollider.enabled = false;
                        break;
                    }
                }
            }
        }

        public static GameObject GetPortal(bool orange)
        {
            GameObject mainObject = LoadObject<GameObject>(orange ? "OrangePortal" : "BluePortal").transform.Find("Portal").gameObject;
            return mainObject;
        }
        
        public static IEnumerator TeleportPortal(GameObject portal)
        {
            Vector3 velocity = portal.transform.up * GorillaTagger.Instance.rigidbody.linearVelocity.magnitude * 1.2f;
            TeleportPlayer(portal.transform.position + portal.transform.up);
            SetRotation(portal.transform.rotation.eulerAngles.y);
            GorillaTagger.Instance.rigidbody.linearVelocity = velocity;

            float timer = 0f;
            while (timer < 0.1f)
            {
                GorillaTagger.Instance.bodyCollider.enabled = false;
                GorillaTagger.Instance.headCollider.enabled = false;

                GTPlayer.Instance.leftHand.isHolding = true;
                GTPlayer.Instance.rightHand.isHolding = true;

                timer += Time.deltaTime;
                yield return null;
            }

            GorillaTagger.Instance.bodyCollider.enabled = true;
            GorillaTagger.Instance.headCollider.enabled = true;

            GTPlayer.Instance.leftHand.isHolding = false;
            GTPlayer.Instance.rightHand.isHolding = false;

            yield break;
        }

        public static IEnumerator TeleportObject(GameObject obj, GameObject portal)
        {
            LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Movement/PortalGun/portal_exit1.ogg", "Audio/Mods/Movement/PortalGun/portal_exit1.ogg").PlayAt(obj.transform.position, buttonClickSound / 20f);

            if (obj.TryGetComponent(out Rigidbody rigidbody) || obj.TryGetComponentInParent(out rigidbody))
                rigidbody.linearVelocity = portal.transform.up * rigidbody.linearVelocity.magnitude * 1.2f;
            obj.transform.position = portal.transform.position;
            obj.transform.rotation = Quaternion.LookRotation(portal.transform.up);

            if (!obj.TryGetComponent<Collider>(out var collider))
                yield break;

            float timer = 0f;
            while (timer < 0.1f)
            {
                collider.enabled = false;

                timer += Time.deltaTime;
                yield return null;
            }

            collider.enabled = true;

            yield break;
        }

        public static IEnumerator AnimatePortalScale(GameObject portal, float duration)
        {
            Vector3 originalScale = portal.transform.localScale;
            portal.transform.localScale = Vector3.zero;

            float timer = 0f;

            while (timer < duration)
            {
                float t = timer / duration;
                float sinT = Mathf.Sin(t * Mathf.PI * 0.5f);

                portal.transform.localScale = Vector3.LerpUnclamped(Vector3.zero, originalScale, sinT);

                timer += Time.deltaTime;
                yield return null;
            }

            portal.transform.localScale = originalScale;
        }

        public static void UpdateCameraRes(Camera cam)
        {
            cam.targetTexture.width = cam.targetTexture.width * 5;
            cam.targetTexture.height = cam.targetTexture.height * 5;
        }

        public static void DisablePortalGun()
        {
            Object.Destroy(portalGun);
            Object.Destroy(bluePortal);
            Object.Destroy(orangePortal);
            Object.Destroy(crosshair);
            playedOpen = false;
        }
        public static void UpAndDown()
        {
            if (rightTrigger > 0.5f || rightGrab)
                ZeroGravity();
            
            if (rightTrigger > 0.5f)
                GorillaTagger.Instance.rigidbody.linearVelocity += Vector3.up * (Time.deltaTime * FlySpeed * 3f);

            if (rightGrab)
                GorillaTagger.Instance.rigidbody.linearVelocity += Vector3.up * (Time.deltaTime * FlySpeed * -3f);
        }

        public static void LeftAndRight()
        {
            if (rightTrigger > 0.5f || rightGrab)
                ZeroGravity();

            if (rightTrigger > 0.5f)
                GorillaTagger.Instance.rigidbody.linearVelocity += GorillaTagger.Instance.bodyCollider.transform.right * (Time.deltaTime * FlySpeed * -3f);

            if (rightGrab)
                GorillaTagger.Instance.rigidbody.linearVelocity += GorillaTagger.Instance.bodyCollider.transform.right * (Time.deltaTime * FlySpeed * 3f);
        }

        public static void ForwardsAndBackwards()
        {
            if (rightTrigger > 0.5f || rightGrab)
                ZeroGravity();
            
            if (rightTrigger > 0.5f)
                GorillaTagger.Instance.rigidbody.linearVelocity += GorillaTagger.Instance.bodyCollider.transform.forward * (Time.deltaTime * FlySpeed * 3f);

            if (rightGrab)
                GorillaTagger.Instance.rigidbody.linearVelocity += GorillaTagger.Instance.bodyCollider.transform.forward * (Time.deltaTime * FlySpeed * -3f);
        }

        public static void AutoWalk()
        {
            Vector2 joy = leftJoystick;

            float armLength = 0.45f;
            float animSpeed = 9f;

            if (leftJoystickClick)
                animSpeed *= 1.5f;

            if (Mathf.Abs(joy.y) > 0.05f || Mathf.Abs(joy.x) > 0.05f)
            {
                GorillaTagger.Instance.leftHandTransform.position = GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.bodyCollider.transform.forward * (Mathf.Sin(Time.time * animSpeed) * (joy.y * armLength)) + GorillaTagger.Instance.bodyCollider.transform.right * (Mathf.Sin(Time.time * animSpeed) * (joy.x * armLength) - 0.2f) + new Vector3(0f, -0.3f + Mathf.Cos(Time.time * animSpeed) * 0.2f, 0f);
                GorillaTagger.Instance.rightHandTransform.position = GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.bodyCollider.transform.forward * (-Mathf.Sin(Time.time * animSpeed) * (joy.y * armLength)) + GorillaTagger.Instance.bodyCollider.transform.right * (-Mathf.Sin(Time.time * animSpeed) * (joy.x * armLength) + 0.2f) + new Vector3(0f, -0.3f + Mathf.Cos(Time.time * animSpeed) * -0.2f, 0f);
            }
        }

        public static void AutoFunnyRun()
        {
            if (rightGrab)
            {
                if (bothHands)
                {
                    float time = Time.frameCount;
                    GorillaTagger.Instance.rightHandTransform.position = GorillaTagger.Instance.headCollider.transform.position + GorillaTagger.Instance.headCollider.transform.forward * MathF.Cos(time) / 10 + new Vector3(0, -0.5f - MathF.Sin(time) / 7, 0) + GorillaTagger.Instance.headCollider.transform.right * -0.05f;
                    GorillaTagger.Instance.leftHandTransform.position = GorillaTagger.Instance.headCollider.transform.position + GorillaTagger.Instance.headCollider.transform.forward * MathF.Cos(time + 180) / 10 + new Vector3(0, -0.5f - MathF.Sin(time + 180) / 7, 0) + GorillaTagger.Instance.headCollider.transform.right * 0.05f;
                }
                else
                {
                    float time = Time.frameCount;
                    GorillaTagger.Instance.rightHandTransform.position = GorillaTagger.Instance.headCollider.transform.position + GorillaTagger.Instance.headCollider.transform.forward * MathF.Cos(time) / 10 + new Vector3(0, -0.5f - MathF.Sin(time) / 7, 0);
                }
            }
        }

        public static void AutoPinchClimb()
        {
            if (rightGrab)
            {
                float time = Time.frameCount / 3f;
                GorillaTagger.Instance.rightHandTransform.position = GorillaTagger.Instance.headCollider.transform.position + GorillaTagger.Instance.headCollider.transform.right * (0.4f + MathF.Cos(time) * 0.4f) + GorillaTagger.Instance.headCollider.transform.up * (MathF.Sin(time) * 0.6f) + GorillaTagger.Instance.headCollider.transform.forward * 0.75f;
                GorillaTagger.Instance.leftHandTransform.position = GorillaTagger.Instance.headCollider.transform.position + GorillaTagger.Instance.headCollider.transform.right * -(0.4f + MathF.Cos(time) * 0.4f) + GorillaTagger.Instance.headCollider.transform.up * (MathF.Sin(time) * 0.6f) + GorillaTagger.Instance.headCollider.transform.forward * 0.75f;
            }
        }

        public static void AutoElevatorClimb()
        {
            if (rightGrab)
            {
                float time = Time.frameCount / 3f;
                GorillaTagger.Instance.rightHandTransform.position = GorillaTagger.Instance.headCollider.transform.position + GorillaTagger.Instance.headCollider.transform.right * (0.4f + MathF.Cos(time) * 0.4f) + GorillaTagger.Instance.headCollider.transform.up * (MathF.Sin(time) * 0.6f) + GorillaTagger.Instance.headCollider.transform.forward * 0.75f;
            }
        }

        private static List<Vector3> posArchive;
        public static Vector3[] GetAllTreeBranchPositions()
        {
            if (cachedBranchPositions != null && cachedBranchPositions.Length > 0)
                return cachedBranchPositions;

            posArchive = new List<Vector3>();

            Vector3[] TreeBranchOffsets = {
                new Vector3(-2.383f, 3.784f, 0.738f),
                new Vector3(1.55f, 5.559f, -1.56f),
                new Vector3(-2.225f, 7.214f, 0.063f),
                new Vector3(1.365f, 6.62f, 0.82f),
                new Vector3(0.405f, 8.865f, -2.759f),
                new Vector3(-2.227f, 9.763f, 2.071f),
                new Vector3(2.421f, 10.91f, 1.313f),
                new Vector3(1.618f, 13.169f, -1.216f),
                new Vector3(2.175f, 12.959f, -0.229f),
                new Vector3(1.855f, 13.837f, 1.215f),
                new Vector3(-0.265f, 14.953f, 2.935f),
                new Vector3(-2.049f, 14.962f, -1.708f),
                new Vector3(-1.249f, 18.93f, -1.62f),
            };

            string[] SmallTreeTargets = {
                "Environment Objects/LocalObjects_Prefab/Forest/Terrain/SmallTrees/Group1",
                "Environment Objects/LocalObjects_Prefab/Forest/Terrain/SmallTrees/Group2"
            };

            foreach (string SmallTreeTarget in SmallTreeTargets)
            {
                GameObject TreeGroupGO = GetObject(SmallTreeTarget);
                if (TreeGroupGO == null)
                    continue;

                for (int i = 0; i < TreeGroupGO.transform.childCount; i++)
                {
                    GameObject v = TreeGroupGO.transform.GetChild(i).gameObject;

                    Vector3 oldlocalscale = v.transform.localScale;
                    v.transform.localScale *= 5;

                    foreach (Vector3 TreeBranchOffset in TreeBranchOffsets)
                        posArchive.Add(v.transform.TransformPoint(TreeBranchOffset));
                    
                    v.transform.localScale = oldlocalscale;
                }
            }

            if (posArchive.Count > 0)
                cachedBranchPositions = posArchive.ToArray();
            return cachedBranchPositions ?? Array.Empty<Vector3>();
        }

        public static Vector3 leftPos = Vector3.zero;
        public static Vector3 rightPos = Vector3.zero;
        public static bool lastOnBranch;
        private static float autoBranchCooldown;

        private static bool IsLeafHit(Collider col)
        {
            if (col == null)
                return false;
            string n = col.gameObject.name;
            return !string.IsNullOrEmpty(n) && n.IndexOf("leaf", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool FindNextHumanBranch(Vector3 fromPos, Vector3 lookDir, Vector3 excludeBranch, out Vector3 nextBranch)
        {
            nextBranch = Vector3.zero;
            Vector3[] branches = GetAllTreeBranchPositions();
            LayerMask mask = GTPlayer.Instance.locomotionEnabledLayers;
            float bestScore = float.MaxValue;
            bool found = false;

            if (branches != null && branches.Length > 0)
            {
                Vector3 castStart = fromPos + Vector3.up * 0.6f;
                for (int i = 0; i < branches.Length; i++)
                {
                    Vector3 bp = branches[i];
                    if ((bp - excludeBranch).sqrMagnitude < 0.35f)
                        continue;

                    Vector3 delta = bp - fromPos;
                    float dist = delta.magnitude;
                    if (dist < 1.6f || dist > 8.0f || delta.y < -3.2f || delta.y > 4.0f)
                        continue;

                    Vector3 dir = delta / dist;
                    float dot = Vector3.Dot(dir, lookDir);
                    if (dot < 0.2f)
                        continue;

                    if (Physics.SphereCast(castStart, 0.18f, dir, out RaycastHit hit, dist - 0.5f, mask, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.distance > 0.7f && !IsLeafHit(hit.collider) && (hit.point - bp).sqrMagnitude > 2.25f)
                            continue;
                    }

                    float score = dist * (1.35f - dot);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        nextBranch = bp;
                        found = true;
                    }
                }
            }

            if (!found)
            {
                Vector3 probeOrigin = fromPos + lookDir * 3.8f + Vector3.up * 2.2f;
                if (Physics.SphereCast(probeOrigin, 0.45f, Vector3.down, out RaycastHit surfHit, 4.5f, mask, QueryTriggerInteraction.Ignore) &&
                    !IsLeafHit(surfHit.collider) && surfHit.normal.y > 0.4f && (surfHit.point - fromPos).sqrMagnitude > 2.5f)
                {
                    nextBranch = surfHit.point;
                    found = true;
                }
            }

            return found;
        }

        public static void AutoBranch()
        {
            if (GTPlayer.Instance == null || GorillaTagger.Instance?.rigidbody == null || GorillaTagger.Instance.headCollider == null)
                return;

            if (!rightGrab)
            {
                lastOnBranch = false;
                return;
            }

            Vector3 bodyPos = GorillaTagger.Instance.bodyCollider.transform.position;
            Vector3 lookDir = GTPlayer.Instance.headCollider.transform.forward;
            Vector3[] branches = GetAllTreeBranchPositions();

            float closestDist = float.MaxValue;
            Vector3 closestBranch = Vector3.zero;
            if (branches != null)
            {
                for (int i = 0; i < branches.Length; i++)
                {
                    float d = Vector3.Distance(bodyPos, branches[i]);
                    if (d < closestDist)
                    {
                        closestDist = d;
                        closestBranch = branches[i];
                    }
                }
            }

            bool touching = GTPlayer.Instance.IsHandTouching(true) || GTPlayer.Instance.IsHandTouching(false);
            bool groundedBelow = Physics.SphereCast(bodyPos, 0.25f, Vector3.down, out RaycastHit groundHit, 0.9f, GTPlayer.Instance.locomotionEnabledLayers, QueryTriggerInteraction.Ignore) && groundHit.normal.y > 0.35f;
            bool onSurface = closestDist < 1.35f || touching || groundedBelow;

            if (onSurface && Time.time >= autoBranchCooldown)
            {
                if (FindNextHumanBranch(bodyPos, lookDir, closestBranch, out Vector3 target))
                {
                    Vector3 delta = target - bodyPos;
                    float horizDist = new Vector2(delta.x, delta.z).magnitude;
                    float speed = Mathf.Max(autoBranchSpeed, 5.8f);
                    float t = Mathf.Clamp(horizDist / speed, 0.26f, 0.65f);

                    Vector3 launchVel = (delta - 0.5f * Physics.gravity * (t * t)) / t;
                    float maxVel = Mathf.Max(speed * 1.15f, 11.5f);
                    if (launchVel.magnitude > maxVel)
                        launchVel = launchVel.normalized * maxVel;

                    launchVel.x *= Random.Range(0.96f, 1.04f);
                    launchVel.z *= Random.Range(0.96f, 1.04f);
                    GorillaTagger.Instance.rigidbody.linearVelocity = launchVel;
                    autoBranchCooldown = Time.time + Random.Range(0.24f, 0.34f);
                }
            }

            lastOnBranch = onSurface;
        }

        public static void ForceTagFreeze() =>
            GTPlayer.Instance.disableMovement = true;

        public static void NoTagFreeze() =>
            GTPlayer.Instance.disableMovement = false;
        public static void FeatherFalling()
        {
            Rigidbody rb = GorillaTagger.Instance.rigidbody;

            if (rb.linearVelocity.magnitude > 0.1f || !GorillaTagger.Instance.IsGrounded(0.2f))
            {
                Vector3 velocityAdjustment = rb.linearVelocity * 4;
                rb.linearVelocity -= velocityAdjustment * Time.fixedDeltaTime;

                if (GorillaTagger.Instance.IsGrounded() && rb.linearVelocity.y < 0)
                {
                    rb.linearVelocity = new Vector3(rb.linearVelocity.x,
                                                Mathf.Max(rb.linearVelocity.y, -2f),
                                                rb.linearVelocity.z);
                }
            }
        }
        public static void LowGravity() =>
            GorillaTagger.Instance.rigidbody.AddForce(Vector3.up * 6.66f, ForceMode.Acceleration);

        public static void ZeroGravity() =>
            GorillaTagger.Instance.rigidbody.AddForce(-Physics.gravity, ForceMode.Acceleration);

        public static void HighGravity() =>
            GorillaTagger.Instance.rigidbody.AddForce(Vector3.down * 7.77f, ForceMode.Acceleration);

        private static bool flipRigHooked;

        private static void EnsureFlipRigHook()
        {
            if (flipRigHooked)
                return;
            flipRigHooked = true;
            Patches.Menu.TorsoPatch.VRRigLateUpdate += FlipRigWithTurnParent;
        }

        public static void FlipRigWithTurnParent()
        {
            if (GTPlayer.Instance == null || GorillaTagger.Instance == null || GorillaTagger.Instance.headCollider == null || VRRig.LocalRig == null || !VRRig.LocalRig.enabled)
                return;

            Transform ctrl = GTPlayer.Instance.GetControllerTransform(false);
            if (ctrl == null || ctrl.parent == null)
                return;

            Quaternion flipRot = ctrl.parent.rotation;
            if (Quaternion.Angle(flipRot, Quaternion.identity) < 0.01f)
                return;

            VRRig rig = VRRig.LocalRig;
            Transform headTr = GorillaTagger.Instance.headCollider.transform;
            Vector3 headPos = headTr.position;
            Vector3 localHeadToRig = Quaternion.Inverse(rig.transform.rotation) * (rig.transform.position - headPos);

            Vector3 localHeadFwd = Quaternion.Inverse(flipRot) * headTr.forward;
            localHeadFwd.y = 0f;
            if (localHeadFwd.sqrMagnitude <= 0.0001f)
            {
                localHeadFwd = Quaternion.Inverse(flipRot) * rig.transform.forward;
                localHeadFwd.y = 0f;
            }
            float localYaw = localHeadFwd.sqrMagnitude > 0.0001f ? Mathf.Atan2(localHeadFwd.x, localHeadFwd.z) * Mathf.Rad2Deg : 0f;

            Quaternion targetRigRot = flipRot * Quaternion.Euler(0f, localYaw, 0f);
            rig.transform.rotation = targetRigRot;
            rig.transform.position = headPos + targetRigRot * localHeadToRig;

            if (rig.headConstraint != null)
                rig.headConstraint.rotation = headTr.rotation;

            rig.head.MapMine(rig.scaleFactor, rig.playerOffsetTransform);
            rig.leftHand.MapMine(rig.scaleFactor, rig.playerOffsetTransform);
            rig.rightHand.MapMine(rig.scaleFactor, rig.playerOffsetTransform);
        }

        public static void ReverseGravity()
        {
            EnsureFlipRigHook();
            GorillaTagger.Instance.rigidbody.AddForce(Vector3.up * 19.62f, ForceMode.Acceleration);
            if (GTPlayer.Instance != null)
                GTPlayer.Instance.GetControllerTransform(false).parent.rotation = Quaternion.Euler(180f, 0f, 0f);
        }

        public static void UnflipCharacter()
        {
            if (flipRigHooked)
            {
                flipRigHooked = false;
                Patches.Menu.TorsoPatch.VRRigLateUpdate -= FlipRigWithTurnParent;
            }

            walkPos = Vector3.zero;
            walkNormal = Vector3.zero;

            if (GTPlayer.Instance != null)
                GTPlayer.Instance.GetControllerTransform(false).parent.rotation = Quaternion.identity;

            if (VRRig.LocalRig != null && GorillaTagger.Instance != null && GorillaTagger.Instance.headCollider != null)
            {
                Vector3 headFwd = GorillaTagger.Instance.headCollider.transform.forward;
                headFwd.y = 0f;
                float yaw = headFwd.sqrMagnitude > 0.0001f ? Mathf.Atan2(headFwd.x, headFwd.z) * Mathf.Rad2Deg : VRRig.LocalRig.transform.rotation.eulerAngles.y;
                VRRig.LocalRig.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                VRRig.LocalRig.head.MapMine(VRRig.LocalRig.scaleFactor, VRRig.LocalRig.playerOffsetTransform);
                VRRig.LocalRig.leftHand.MapMine(VRRig.LocalRig.scaleFactor, VRRig.LocalRig.playerOffsetTransform);
                VRRig.LocalRig.rightHand.MapMine(VRRig.LocalRig.scaleFactor, VRRig.LocalRig.playerOffsetTransform);
            }
        }

        private static readonly List<object[]> playerPositions = new List<object[]>();
        public static void Rewind()
        {
            if (rightTrigger > 0.5f)
            {
                if (playerPositions.Count > 0)
                {
                    object[] targetPos = playerPositions[^1];

                    TeleportPlayer((Vector3)targetPos[0]);

                    GorillaTagger.Instance.leftHandTransform.position = (Vector3)targetPos[1];
                    GorillaTagger.Instance.leftHandTransform.rotation = (Quaternion)targetPos[2];

                    GorillaTagger.Instance.rightHandTransform.position = (Vector3)targetPos[3];
                    GorillaTagger.Instance.rightHandTransform.rotation = (Quaternion)targetPos[4];

                    GorillaTagger.Instance.rigidbody.linearVelocity = (Vector3)targetPos[5] * -1f;

                    playerPositions.RemoveAt(playerPositions.Count - 1);
                }
            } else
            {
                playerPositions.Add(new object[] {
                    GorillaTagger.Instance.bodyCollider.transform.position,

                    GorillaTagger.Instance.leftHandTransform.position,
                    GorillaTagger.Instance.leftHandTransform.rotation,

                    GorillaTagger.Instance.rightHandTransform.position,
                    GorillaTagger.Instance.rightHandTransform.rotation,

                    GorillaTagger.Instance.rigidbody.linearVelocity
                });

                if (playerPositions.Count > 8640)
                    playerPositions.RemoveAt(0);
            }
        }

        public static void ClearRewind() => playerPositions.Clear();

        public static float macroPlaybackRange = 1f;
        public static int macroPlaybackRangeIndex = 1;
        public static void ChangeMacroPlaybackRange(bool positive = true)
        {
            float[] rangeAmounts = { 0.5f, 1f, 2f, 3f, 0.25f };
            string[] rangeNames = { "Small", "Normal", "Large", "Extra Large", "Extra Small", };

            if (positive)
                macroPlaybackRangeIndex++;
            else
                macroPlaybackRangeIndex--;

            macroPlaybackRangeIndex %= rangeNames.Length;
            if (macroPlaybackRangeIndex < 0)
                macroPlaybackRangeIndex = rangeNames.Length - 1;

            macroPlaybackRange = rangeAmounts[macroPlaybackRangeIndex];

            ButtonInfo rangeButton = Buttons.GetIndex("Change Macro Playback Range");
            if (rangeButton != null)
                rangeButton.overlapText = "Change Macro Playback Range <color=grey>[</color><color=green>" + rangeNames[macroPlaybackRangeIndex] + "</color><color=grey>]</color>";
        }

        public struct PlayerPosition
        {
            public Vector3 position;
            public Vector3 velocity;

            public (Vector3 position, Quaternion rotation) leftHand;
            public (Vector3 position, Quaternion rotation) rightHand;

            public bool leftGrip;
            public bool rightGrip;

            public bool leftTrigger;
            public bool rightTrigger;

            public readonly void MoveTo()
            {
                TeleportPlayer(position);
                GorillaTagger.Instance.rigidbody.linearVelocity = velocity;

                GorillaTagger.Instance.leftHandTransform.position = leftHand.position;
                GorillaTagger.Instance.leftHandTransform.rotation = leftHand.rotation;

                GorillaTagger.Instance.rightHandTransform.position = rightHand.position;
                GorillaTagger.Instance.rightHandTransform.rotation = rightHand.rotation;

                ControllerInputPoller.instance.leftControllerGripFloat = leftGrip ? 1f : 0f;
                ControllerInputPoller.instance.rightControllerGripFloat = rightGrip ? 1f : 0f;

                ControllerInputPoller.instance.leftControllerIndexFloat = leftTrigger ? 1f : 0f;
                ControllerInputPoller.instance.rightControllerIndexFloat = rightTrigger ? 1f : 0f;
            }

            public static PlayerPosition CurrentPosition() =>
                new PlayerPosition
                {
                    position = GorillaTagger.Instance.bodyCollider.transform.position,
                    velocity = GorillaTagger.Instance.rigidbody.linearVelocity,

                    leftHand = (GorillaTagger.Instance.leftHandTransform.position, GorillaTagger.Instance.leftHandTransform.rotation),
                    rightHand = (GorillaTagger.Instance.rightHandTransform.position, GorillaTagger.Instance.rightHandTransform.rotation),

                    leftGrip = leftGrab,
                    rightGrip = rightGrab,

                    leftTrigger = false, // Main.leftTrigger > 0.5f, Disable due to being macro button
                    rightTrigger = Main.rightTrigger > 0.5f
                };

            public readonly JObject ToJObject() => new JObject
            {
                ["position"] = Vec3ToJObject(position),
                ["velocity"] = Vec3ToJObject(velocity),

                ["leftHand"] = new JObject
                {
                    ["position"] = Vec3ToJObject(leftHand.position),
                    ["rotation"] = QuatToJObject(leftHand.rotation)
                },
                ["rightHand"] = new JObject
                {
                    ["position"] = Vec3ToJObject(rightHand.position),
                    ["rotation"] = QuatToJObject(rightHand.rotation)
                },
                ["leftGrip"] = leftGrip,
                ["rightGrip"] = rightGrip,
                ["leftTrigger"] = leftTrigger,
                ["rightTrigger"] = rightTrigger
            };

            public static PlayerPosition FromJObject(JObject obj)
            {
                var position = new PlayerPosition
                {
                    position = JObjectToVec3((JObject)obj["position"]),
                    velocity = JObjectToVec3((JObject)obj["velocity"]),

                    leftHand = (
                        JObjectToVec3((JObject)obj["leftHand"]["position"]),
                        JObjectToQuat((JObject)obj["leftHand"]["rotation"])
                    ),
                    rightHand = (
                        JObjectToVec3((JObject)obj["rightHand"]["position"]),
                        JObjectToQuat((JObject)obj["rightHand"]["rotation"])
                    )
                };

                if (obj["leftGrip"] != null)
                    position.leftGrip = (bool)obj["leftGrip"];

                if (obj["rightGrip"] != null)
                    position.rightGrip = (bool)obj["rightGrip"];

                if (obj["leftTrigger"] != null)
                    position.leftTrigger = (bool)obj["leftTrigger"];

                if (obj["rightTrigger"] != null)
                    position.rightTrigger = (bool)obj["rightTrigger"];

                return position;
            }

            private static JObject Vec3ToJObject(Vector3 v) =>
                new JObject { ["x"] = v.x, ["y"] = v.y, ["z"] = v.z };

            private static Vector3 JObjectToVec3(JObject obj) =>
                new Vector3((float)obj["x"], (float)obj["y"], (float)obj["z"]);

            private static JObject QuatToJObject(Quaternion q) =>
                new JObject { ["x"] = q.x, ["y"] = q.y, ["z"] = q.z, ["w"] = q.w };

            private static Quaternion JObjectToQuat(JObject obj) =>
                new Quaternion((float)obj["x"], (float)obj["y"], (float)obj["z"], (float)obj["w"]);
        }

        public struct Macro
        {
            public List<PlayerPosition> positions;
            public float macroStepDuration;
            public string name;
            public bool enabled;

            public readonly string DumpJSON()
            {
                var obj = new JObject
                {
                    ["name"] = name,
                    ["enabled"] = enabled,
                    ["positions"] = new JArray(positions.ConvertAll(p => p.ToJObject())),
                    ["step-time"] = macroStepDuration
                };

                return obj.ToString();
            }

            public static Macro LoadJSON(string json)
            {
                JObject obj = JObject.Parse(json);

                var macro = new Macro
                {
                    name = obj.TryGetValue("name", out JToken nameToken) ? (string)nameToken : null,
                    enabled = obj.TryGetValue("enabled", out JToken enabledToken) && (bool?)enabledToken == true,
                    positions = new List<PlayerPosition>()
                };

                JArray positionArray = obj["positions"] as JArray;
                if (positionArray != null)
                {
                    foreach (JToken token in positionArray)
                    {
                        if (token is JObject positionObject)
                            macro.positions.Add(PlayerPosition.FromJObject(positionObject));
                    }
                }

                float stepDuration = obj.TryGetValue("step-time", out JToken stepTimeToken) ? ((float?)stepTimeToken ?? defaultMacroStep) : defaultMacroStep;
                macro.macroStepDuration = stepDuration > 0f ? stepDuration : defaultMacroStep;

                return macro;
            }
        }

        public static string FormatMacroName(string input)
        {
            if (string.IsNullOrEmpty(input))
                return input;

            StringBuilder result = new StringBuilder();
            foreach (char c in input)
                result.Append(char.IsLetterOrDigit(c) ? c : '-');

            return result.ToString();
        }

        public static Dictionary<string, Macro> macros = new Dictionary<string, Macro>();

        public static string MacrosDirectory =>
            Path.GetFullPath($"{PluginInfo.BaseDirectory}/Macros");

        private static int failedMacroLoads;

        public static void LoadMacros()
        {
            macros.Clear();
            failedMacroLoads = 0;

            string directory = MacrosDirectory;
            if (!Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            string[] files = Directory.GetFiles(directory);
            for (int i = 0; i < files.Length; i++)
            {
                string file = files[i];
                if (!file.EndsWith(".json")) continue;

                string fileName = Path.GetFileNameWithoutExtension(file);
                try
                {
                    Macro loadedMacro = Macro.LoadJSON(File.ReadAllText(file));
                    if (string.IsNullOrEmpty(loadedMacro.name))
                        loadedMacro.name = fileName;

                    macros[fileName] = loadedMacro;
                }
                catch (Exception exception)
                {
                    failedMacroLoads++;
                    LogManager.LogError($"Failed to load macro {fileName}: {exception.Message}");
                }
            }

            List<ButtonInfo> buttons = new List<ButtonInfo>
            {
                new ButtonInfo { buttonText = "Exit Macros", method =() => Buttons.CurrentCategoryName = "Movement Mods", isTogglable = false, toolTip = "Returns you back to the movement mods."},
            };

            if (macros.Count == 0)
                buttons.Add(new ButtonInfo { buttonText = "No Macros Found", overlapText = failedMacroLoads > 0 ? $"{failedMacroLoads} macro file(s) failed to load" : "Record one with the Record button", label = true });

            foreach (KeyValuePair<string, Macro> macroData in macros)
            {
                Macro macro = macroData.Value;
                string macroName = macroData.Key;
                
                buttons.Add(new ButtonInfo { buttonText = $"Macro{macroName}", overlapText = macro.name, enabled = macro.enabled, enableMethod =() => ToggleMacro(macroName, true), method =() => ExecuteMacroButton(macro), disableMethod = () => ToggleMacro(macroName, false), toolTip = $"Toggles on and off the {macro.name} macro. Hold <color=green>right trigger</color> near where the recording started to play it." });
            }

            buttons.AddRange(new[]
            {
                new ButtonInfo { buttonText = "Record <color=grey>[</color><color=green>T</color><color=grey>]</color>", method = RecordMacro, toolTip = "Record your macros with your <color=green>left trigger</color>." },
                new ButtonInfo { buttonText = "Open Macros Folder", method = OpenMacrosFolder, isTogglable = false, toolTip = "Opens the folder your macros are saved in." },
                new ButtonInfo { buttonText = "Reload Macros", method = LoadMacros, isTogglable = false, toolTip = "Reloads your macros." },
                new ButtonInfo { buttonText = "Disable Macros", enableMethod =() => disableMacros = true, disableMethod =() => disableMacros = false, toolTip = "Disables all macros." }
            });
            Buttons.buttons[Buttons.GetCategory("Macros")] = buttons.ToArray();

            if (failedMacroLoads > 0)
                NotificationManager.SendNotification($"<color=grey>[</color><color=red>MACROS</color><color=grey>]</color> {failedMacroLoads} macro file(s) could not be loaded. Check the console for details.", 5000);
        }

        public static void OpenMacrosFolder()
        {
            string filePath = MacrosDirectory;
            if (!Directory.Exists(filePath))
                Directory.CreateDirectory(filePath);

            Process.Start(filePath);
        }

        public static void ToggleMacro(string macroName, bool enabled)
        {
            if (!macros.TryGetValue(macroName, out Macro macro))
                return;

            macro.enabled = enabled;
            macros[macroName] = macro;

            string filePath = Path.Combine(MacrosDirectory, macroName + ".json");
            try
            {
                File.WriteAllText(filePath, macro.DumpJSON());
            }
            catch (Exception exception)
            {
                LogManager.LogError($"Failed to save macro {macroName}: {exception.Message}");
            }
        }

        public static bool recordingMacro;
        public static float positionDelay;
        public const float defaultMacroStep = 0.05f;
        public static List<PlayerPosition> recordingData = new List<PlayerPosition>();

        public static void RecordMacro()
        {
            if (leftTrigger > 0.5f)
            {
                if (!recordingMacro)
                {
                    recordingData.Clear();
                    recordingMacro = true;

                    NotificationManager.SendNotification("<color=grey>[</color><color=green>RECORDING</color><color=grey>]</color> Started recording...");
                }

                ControllerInputPoller.instance.leftControllerIndexFloat = 0f;

                if (recordingMacro && Time.time > positionDelay)
                {
                    positionDelay = Time.time + defaultMacroStep;
                    recordingData.Add(PlayerPosition.CurrentPosition());
                }

                if (recordingMacro && recordingData.Count > 0)
                    VisualizePlayerPosition(recordingData[0], Color.green);
            } else
            {
                if (recordingMacro)
                {
                    recordingMacro = false;

                    NotificationManager.SendNotification("<color=grey>[</color><color=green>RECORDING</color><color=grey>]</color> Stopped recording.");
                    FinalizeRecording();
                }
            }
        }

        public static void FinalizeRecording()
        {
            List<PlayerPosition> savedRecordingData = recordingData;
            recordingData = new List<PlayerPosition>();

            if (savedRecordingData.Count == 0)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>RECORDING</color><color=grey>]</color> That recording was too short to save.", 5000);
                return;
            }

            Prompt("Would you like to save your macro?", () =>
            {
                PromptText("Please name your macro:", () =>
                {
                    string name = keyboardInput;
                    if (name.IsNullOrEmpty())
                        name = $"Macro #{macros.Count + 1}";

                    Macro macro = new Macro
                    {
                        name = name,
                        positions = savedRecordingData,
                        enabled = true,
                        macroStepDuration = defaultMacroStep
                    };

                    string filePath = Path.Combine(MacrosDirectory, FormatMacroName(name) + ".json");

                    try
                    {
                        File.WriteAllText(filePath, macro.DumpJSON());
                        LoadMacros();

                        NotificationManager.SendNotification($"<color=grey>[</color><color=green>RECORDING</color><color=grey>]</color> Saved {name} to your macros folder.", 5000);
                    }
                    catch (Exception exception)
                    {
                        LogManager.LogError($"Failed to save macro {name}: {exception.Message}");
                        NotificationManager.SendNotification("<color=grey>[</color><color=red>RECORDING</color><color=grey>]</color> Could not save your macro. Check the console for details.", 5000);
                    }
                }, null, "Done", "Cancel");
            });
        }

        public static Coroutine activeMacro;
        public static IEnumerator PlayMacro(Macro macro, int startFromPosition = 0)
        {
            if (macro.positions == null || macro.positions.Count == 0 || macro.macroStepDuration <= 0f)
                yield break;

            List<PlayerPosition> positions = macro.positions;
            PlayerPosition startPosition = PlayerPosition.CurrentPosition();

            if (startFromPosition > 0 && startFromPosition < positions.Count)
                positions = positions.GetRange(startFromPosition, positions.Count - startFromPosition);

            if (positions.Count == 0)
                yield break;

            float macroStartTime = Time.time;
            float macroEndTime = positions.Count * macro.macroStepDuration;

            while (Time.time < macroStartTime + macroEndTime)
            {
                if (rightTrigger < 0.5f)
                {
                    StopMacro();
                    yield break;
                }

                float elapsed = Time.time - macroStartTime;
                float stepElapsed = elapsed % macro.macroStepDuration;

                int currentMacroPosition = Mathf.FloorToInt(elapsed / macro.macroStepDuration);

                currentMacroPosition = Mathf.Clamp(currentMacroPosition, 0, positions.Count - 1);

                PlayerPosition lastPosition = currentMacroPosition - 1 < 0 ? startPosition : positions[currentMacroPosition - 1];
                PlayerPosition currentPosition = positions[currentMacroPosition];

                float t = stepElapsed / macro.macroStepDuration;
                Vector3 position = lastPosition.position.Lerp(currentPosition.position, t);
                TeleportPlayer(position);
                VRRig.LocalRig.transform.position = position;

                GorillaTagger.Instance.rigidbody.linearVelocity = lastPosition.velocity.Lerp(currentPosition.velocity, t);

                GorillaTagger.Instance.leftHandTransform.position = lastPosition.leftHand.position.Lerp(currentPosition.leftHand.position, t);
                GorillaTagger.Instance.leftHandTransform.rotation = lastPosition.leftHand.rotation.Lerp(currentPosition.leftHand.rotation, t);

                GorillaTagger.Instance.rightHandTransform.position = lastPosition.rightHand.position.Lerp(currentPosition.rightHand.position, t);
                GorillaTagger.Instance.rightHandTransform.rotation = lastPosition.rightHand.rotation.Lerp(currentPosition.rightHand.rotation, t);

                ControllerInputPoller.instance.leftControllerGripFloat = Mathf.Lerp(lastPosition.leftGrip ? 1f : 0f, currentPosition.leftGrip ? 1f : 0f, t);
                ControllerInputPoller.instance.rightControllerGripFloat = Mathf.Lerp(lastPosition.rightGrip ? 1f : 0f, currentPosition.rightGrip ? 1f : 0f, t);
                ControllerInputPoller.instance.leftControllerIndexFloat = Mathf.Lerp(lastPosition.leftTrigger ? 1f : 0f, currentPosition.leftTrigger ? 1f : 0f, t);
                // Unity race condition bug. Fuck you. ControllerInputPoller.instance.rightControllerIndexFloat = Mathf.Lerp(lastPosition.rightTrigger ? 1f : 0f, currentPosition.rightTrigger ? 1f : 0f, t);

                NotificationManager.information["Macro Time"] = $"{macroEndTime - elapsed:F1}s";
                NotificationManager.information["Macro Name"] = macro.name;

                yield return null;

                if (currentMacroPosition + (int)(1 / macro.macroStepDuration) < positions.Count)
                {
                    PlayerPosition futurePosition = positions[currentMacroPosition + (int)(1 / macro.macroStepDuration)];
                    VisualizePositionCoroutine(futurePosition, Color.cyan);
                }
                else
                    RemovePosition(Color.cyan);

                VisualizePositionCoroutine(positions[^1], Color.red);
            }

            StopMacro();
            yield break;
        }

        public static void StopMacro()
        {
            if (activeMacro != null)
            {
                CoroutineManager.instance.StopCoroutine(activeMacro);
                activeMacro = null;
            }

            NotificationManager.information.Remove("Macro Time");
            NotificationManager.information.Remove("Macro Name");

            RemovePosition(Color.cyan);
            RemovePosition(Color.red);
        }

        public static void VisualizePlayerPosition(PlayerPosition position, Color color, float alpha = 0.15f)
        {
            Visuals.VisualizeCube(position.position, Quaternion.LookRotation(position.velocity), new Vector3(0.1f, 0.1f, 0.25f), color, alpha);
            Visuals.VisualizeCube(position.position + position.velocity.normalized * 0.125f, Quaternion.LookRotation(position.velocity), new Vector3(0.15f, 0.15f, 0.05f), color, alpha);
            Visuals.VisualizeAura(position.leftHand.position, 0.15f, color, null, alpha);
            Visuals.VisualizeAura(position.rightHand.position, 0.15f, color, null, alpha);
        }

        // Unity decided to vomit on my day and not let me run my VisualizeCube or VisualizeAura methods properly, so here's my bad workaround.
        public static Dictionary<Color, (GameObject head, GameObject leftHand, GameObject rightHand)> positions = new Dictionary<Color, (GameObject head, GameObject leftHand, GameObject rightHand)>();
        public static void VisualizePositionCoroutine(PlayerPosition position, Color color)
        {
            if (!positions.TryGetValue(color, out var data))
            {
                data = (Visuals.VisualizeCubeObject(position.position, Quaternion.LookRotation(position.velocity), new Vector3(0.1f, 0.1f, 0.25f), color), Visuals.VisualizeAuraObject(position.leftHand.position, 0.15f, color), Visuals.VisualizeAuraObject(position.rightHand.position, 0.15f, color));
                positions[color] = data;
            }

            data.head.transform.position = position.position;
            data.head.transform.rotation = Quaternion.LookRotation(position.velocity);
            data.leftHand.transform.position = position.leftHand.position;
            data.rightHand.transform.position = position.rightHand.position;
        }

        public static void RemovePosition(Color color)
        {
            if (positions.TryGetValue(color, out var data))
            {
                Object.Destroy(data.head);
                Object.Destroy(data.leftHand);
                Object.Destroy(data.rightHand);

                positions.Remove(color);
            }
        }

        public static bool midpointMacros;
        public static bool didMacro;
        public static bool directionBased;
        public static bool disableMacros;
        public static void ExecuteMacroButton(Macro macro)
        {
            if (disableMacros)
                return;

            if (macro.positions == null || macro.positions.Count == 0)
            {
                activeMacro = null;
                didMacro = false;
                return;
            }

            Vector3 currentPosition = GorillaTagger.Instance.bodyCollider.transform.position;

            didMacro = midpointMacros && (didMacro
                ? rightTrigger >= 0.5f
                : activeMacro != null);

            if (rightTrigger < 0.5f || activeMacro != null || didMacro)
                return;

            int position = 0;
            if (midpointMacros)
            {
                position = macro.positions
                    .Select((position, index) => new { position, index, distance = Vector3.Distance(currentPosition, position.position) })
                    .OrderBy(x => x.distance)
                    .FirstOrDefault()
                    .index;
            }

            PlayerPosition startPosition = macro.positions[position];
            bool doMacro = !directionBased || (GorillaTagger.Instance.rigidbody.linearVelocity.magnitude > 2f && Vector3.Angle(startPosition.velocity.normalized, GorillaTagger.Instance.rigidbody.linearVelocity.normalized) < 70f);

            VisualizePlayerPosition(startPosition, doMacro ? buttonColors[1].GetCurrentColor() : Color.white, doMacro ? 0.15f : 0.05f);
            switch (doMacro)
            {
                case true:
                    Visuals.VisualizeAura(startPosition.position, 1f, buttonColors[1].GetCurrentColor(), null, 0.05f);
                    break;
                case false:
                    return;
            }

            if (Vector3.Distance(currentPosition, startPosition.position) < macroPlaybackRange)
                activeMacro = CoroutineManager.instance.StartCoroutine(PlayMacro(macro, position));
        }

        private static Vector3 walkPos;
        private static Vector3 walkNormal;

        public static int wallWalkStrengthIndex = 2;
        private static float wallWalkStrength = 9.81f;

        public static bool leftWallWalk;
        public static bool bothWallWalk;

        public static void ChangeWallWalkStrength(bool positive = true)
        {
            float[] strengthAmounts = { 2f, 5f, 9.81f, 15f, 50f };
            string[] strengthNames = { "Very Weak", "Weak", "Normal", "Strong", "Very Strong" };

            if (positive)
                wallWalkStrengthIndex++;
            else
                wallWalkStrengthIndex--;

            wallWalkStrengthIndex %= strengthAmounts.Length;
            if (wallWalkStrengthIndex < 0)
                wallWalkStrengthIndex = strengthAmounts.Length - 1;

            wallWalkStrength = strengthAmounts[wallWalkStrengthIndex];

            Buttons.GetIndex("Change Wall Walk Strength").overlapText = "Change Wall Walk Strength <color=grey>[</color><color=green>" + strengthNames[wallWalkStrengthIndex] + "</color><color=grey>]</color>";
        }

        public static void WallWalk()
        {
            if (GTPlayer.Instance.IsHandTouching(true) || GTPlayer.Instance.IsHandTouching(false))
            {
                RaycastHit ray = GTPlayer.Instance.lastHitInfoHand;
                walkPos = ray.point;
                walkNormal = ray.normal;
            }

            bool wallWalkKey = 
                bothWallWalk ? leftGrab || rightGrab :
                leftWallWalk ? leftGrab : rightGrab;

            if (walkPos != Vector3.zero && wallWalkKey)
            {
                GorillaTagger.Instance.rigidbody.AddForce(walkNormal * -wallWalkStrength, ForceMode.Acceleration);
                ZeroGravity();
            }
        }

        // Credits to Intelligence for the idea (You can't code a mod menu, but you are insanely good at making competitive cheats)
        public static void LegitimateWallWalk()
        {
            float range = 0.2f;
            float power = -2f;

            if (leftGrab && (leftWallWalk || bothHands))
            {
                RaycastHit ray = GTPlayer.Instance.lastHitInfoHand;

                if (Physics.Raycast(ControllerUtilities.GetTrueLeftHand().position, -ray.normal, out var Ray, range, GTPlayer.Instance.locomotionEnabledLayers))
                    GorillaTagger.Instance.rigidbody.AddForce(Ray.normal * power, ForceMode.Acceleration);
            }

            if (rightGrab && (!leftWallWalk || bothHands))
            {
                RaycastHit ray = GTPlayer.Instance.lastHitInfoHand;

                if (Physics.Raycast(ControllerUtilities.GetTrueRightHand().position, -ray.normal, out var Ray, range, GTPlayer.Instance.locomotionEnabledLayers))
                    GorillaTagger.Instance.rigidbody.AddForce(Ray.normal * power, ForceMode.Acceleration);
            }
        }

        public static void SpiderWalk()
        {
            EnsureFlipRigHook();
            if (GTPlayer.Instance.IsHandTouching(true) || GTPlayer.Instance.IsHandTouching(false))
            {
                RaycastHit ray = GTPlayer.Instance.lastHitInfoHand;
                walkPos = ray.point;
                walkNormal = ray.normal;
            }

            if (walkPos != Vector3.zero)
            {
                GorillaTagger.Instance.rigidbody.AddForce(walkNormal * -9.81f, ForceMode.Acceleration);
                GTPlayer.Instance.GetControllerTransform(false).parent.rotation = Quaternion.Lerp(GTPlayer.Instance.GetControllerTransform(false).parent.rotation, Quaternion.LookRotation(walkNormal) * Quaternion.Euler(90f, 0f, 0f), Time.deltaTime);
                ZeroGravity();
            }
        }

        public static void TeleportToRandom()
        {
            closePosition = Vector3.zero;
            TeleportPlayer(GetRandomVRRig(false).transform.position);
            GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
        }

        public static void TeleportToPlayer(NetPlayer plr) => TeleportPlayer(GetVRRigFromPlayer(plr).headMesh.transform.position);

        public static void ExitTeleportToMap()
        {
            Buttons.CurrentCategoryName = "Movement Mods";
            pageNumber = rememberPageNumber;
        }

        private static int rememberPageNumber;
        public static readonly string[][] mapData = {
            new[] // Forest
            {
                "Forest",
                "Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/Regional Transition/TreeRoomSpawnForestZone",
                "Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab/JoinPublicRoom - Forest, Tree Exit"
            },
            new[] // City
            {
                "City",
                "Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/Regional Transition/ForestToCity",
                "Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab/JoinPublicRoom - City Front"
            },
            new[] // Canyons
            {
                "Canyons",
                "Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/Regional Transition/ForestCanyonTransition",
                "Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab/JoinPublicRoom - Canyon"
            },
            new[] // Clouds
            {
                "Clouds",
                "Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/Regional Transition/CityToSkyJungle",
                "Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab/JoinPublicRoom - Clouds From Computer"
            },
            new[] // Caves
            {
                "Caves",
                "Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/Regional Transition/ForestToCave",
                "Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab/JoinPublicRoom - Cave"
            },
            new[] // Beach
            {
                "Beach",
                "Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/Regional Transition/BeachToForest",
                "Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab/JoinPublicRoom - Beach for Computer"
            },
            new[] // Mountains
            {
                "Mountains",
                "Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/Regional Transition/CityToMountain",
                "Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab/JoinPublicRoom - Mountain"
            },
            new[] // Basement
            {
                "Basement",
                "Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/Regional Transition/CityToBasement",
                "Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab/JoinPublicRoom - Basement For Computer"
            },
            new[] // Metropolis
            {
                "Metropolis",
                "Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/Regional Transition/MetropolisOnly",
                "Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab/JoinPublicRoom - Metropolis from Computer"
            },
            new[] // Arcade
            {
                "Arcade",
                "Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/Regional Transition/CityToArcade",
                "Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab/JoinPublicRoom - City frm Arcade"
            },
            new []
            {
                "Critters",
                "Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/Regional Transition/CityCrittersTransition",
                "Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab/JoinPublicRoom - City from Critters"
            },
            new[] // Rotating
            {
                "Rotating",
                "Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/Regional Transition/CityToRotating",
                "Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab/JoinPublicRoom - Rotating Map"
            },
            new[] // Bayou
            {
                "Bayou",
                "Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab/Regional Transition/BayouOnly",
                "Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab/JoinPublicRoom - BayouComputer2"
            },
            new[] // Virtual Stump
            {
                "Virtual Stump",
                "VSTUMP",
                "VSTUMP"
            },
        };

        public static void EnterTeleportToMap() // Credits to Malachi for the positions
        {
            rememberPageNumber = pageNumber;
            
            List<ButtonInfo> tpbuttons = new List<ButtonInfo> { new ButtonInfo { buttonText = "Exit Teleport to Map", method = ExitTeleportToMap, isTogglable = false, toolTip = "Returns you back to the movement mods." } };

            foreach (string[] Data in mapData)
                tpbuttons.Add(new ButtonInfo { buttonText = "TeleportMap" + tpbuttons.Count, overlapText = Data[0], method = () => TeleportToMap(Data[1], Data[2]), isTogglable = false, toolTip = "Teleports you to the " + Data[0] + " map." });
            
            Buttons.buttons[Buttons.GetCategory("Temporary Category")] = tpbuttons.ToArray();

            Buttons.CurrentCategoryName = "Temporary Category";
        }

        public static void TeleportToMap(string zone, string pos)
        {
            if (zone == "VSTUMP")
            {
                VirtualStumpTeleporter tele = GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/VirtualStump_HeadsetTeleporter/TeleporterTrigger").GetComponent<VirtualStumpTeleporter>();

                tele.gameObject.transform.parent.parent.parent.parent.parent.parent.gameObject.SetActive(true); // wtf
                tele.gameObject.transform.parent.parent.parent.parent.gameObject.SetActive(true); 

                tele.TeleportPlayer();
            } else
            {
                GetObject(zone).GetComponent<GorillaSetZoneTrigger>().OnBoxTriggered();
                TeleportPlayer(GetObject(pos).transform.position);
            }
        }

        public static bool previousTeleportTrigger;
        public static void TeleportGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true) && !previousTeleportTrigger)
                {
                    closePosition = Vector3.zero;
                    TeleportPlayer(NewPointer.transform.position + Vector3.up);
                    GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
                }

                previousTeleportTrigger = GetGunInput(true);
            }
        }

        public static void Airstrike()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true) && !previousTeleportTrigger)
                {
                    GorillaTagger.Instance.rigidbody.linearVelocity = new Vector3(0f, -20f, 0f);
                    TeleportPlayer(NewPointer.transform.position + new Vector3(0f, 30f, 0f));
                    GorillaTagger.Instance.rigidbody.linearVelocity = new Vector3(0f, -20f, 0f);
                }

                previousTeleportTrigger = GetGunInput(true);
            }
        }

        public static GameObject CheckPoint;
        public static void Checkpoint()
        {
            if (rightGrab)
            {
                if (CheckPoint == null)
                {
                    CheckPoint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(CheckPoint.GetComponent<SphereCollider>());
                    CheckPoint.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
                }
                CheckPoint.transform.position = GorillaTagger.Instance.rightHandTransform.position;
            }
            if (CheckPoint != null)
            {
                if (rightPrimary)
                {
                    CheckPoint.GetComponent<Renderer>().material.color = backgroundColor.GetColor(0);
                    TeleportPlayer(CheckPoint.transform.position);
                    GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
                }
                else
                    CheckPoint.GetComponent<Renderer>().material.color = buttonColors[0].GetColor(0);
            }
        }

        public static void DisableCheckpoint()
        {
            if (CheckPoint != null)
            {
                Object.Destroy(CheckPoint);
                CheckPoint = null;
            }
        }

        public static int selectedCheckpoint = -1;
        public static float selectedCheckpointDelay;
        public static readonly List<GameObject> checkpoints = new List<GameObject>();
        public static void AdvancedCheckpoints()
        {
            if (rightGrab)
            {
                bool isNearCheckpoint = false;
                foreach (var checkpoint in checkpoints.Where(checkpoint => Vector3.Distance(GorillaTagger.Instance.rightHandTransform.position, checkpoint.transform.position) < 0.2f))
                {
                    isNearCheckpoint = true;
                    checkpoint.transform.position = GorillaTagger.Instance.rightHandTransform.transform.position;
                    break;
                }

                if (!isNearCheckpoint)
                {
                    GameObject newCheckpoint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(newCheckpoint.GetComponent<SphereCollider>());
                    newCheckpoint.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
                    newCheckpoint.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                    newCheckpoint.GetComponent<Renderer>().material.shader = Shader.Find("GUI/Text Shader");
                    newCheckpoint.GetComponent<Renderer>().material.color = backgroundColor.GetCurrentColor();

                    GameObject MeshHolder = new GameObject("Label");
                    MeshHolder.transform.parent = newCheckpoint.transform;
                    MeshHolder.transform.localPosition = Vector3.zero;
                    TextMeshPro newMesh = MeshHolder.AddComponent<TextMeshPro>();

                    Renderer MeshRender = newMesh.GetComponent<Renderer>();
                    MeshRender.GetComponent<Renderer>().material.shader = Shader.Find("GUI/Text Shader");
                    newMesh.fontSize = 1.2f;
                    newMesh.SafeSetFont(activeFont);
                    newMesh.SafeSetFontStyle(activeFontStyle);
                    newMesh.alignment = TextAlignmentOptions.Center;
                    newMesh.Chams();
                    newMesh.color = Color.white;
                    newMesh.text = (checkpoints.Count + 1).ToString();

                    MeshRender.material.renderQueue = newCheckpoint.GetComponent<Renderer>().material.renderQueue + 2;
                    checkpoints.Add(newCheckpoint);
                }
            }

            if (rightTrigger > 0.5f)
            {
                foreach (var checkpoint in checkpoints.ToList().Where(checkpoint => Vector3.Distance(GorillaTagger.Instance.rightHandTransform.position, checkpoint.transform.position) < 0.2f))
                {
                    checkpoints.Remove(checkpoint);
                    Object.Destroy(checkpoint);
                }
            }

            if (rightPrimary)
                TeleportPlayer(checkpoints[selectedCheckpoint].transform.position);

            foreach (GameObject checkpoint in checkpoints)
            {
                checkpoint.GetComponent<Renderer>().material.color = backgroundColor.GetCurrentColor();

                GameObject textObject = checkpoint.transform.Find("Label").gameObject;
                textObject.transform.LookAt(iiMenu.Menu.Main.MainCam.transform.position);
                textObject.transform.Rotate(0f, 180f, 0f);
            }

            if (Mathf.Abs(rightJoystick.y) > 0.5f && Time.time > selectedCheckpointDelay)
            {
                selectedCheckpointDelay = Time.time + 0.2f;
                selectedCheckpoint += rightJoystick.y > 0 ? 1 : -1;

                if (selectedCheckpoint < 0)
                    selectedCheckpoint = checkpoints.Count - 1;
            }

            if (selectedCheckpoint < 0 && checkpoints.Count > 0)
                selectedCheckpoint = 0;

            if (selectedCheckpoint > checkpoints.Count - 1)
                selectedCheckpoint = 0;

            Visuals.GetLabel("CheckpointLabel", false, (selectedCheckpoint + 1).ToString(), Color.white);
        }

        public static void DisableAdvancedCheckpoints()
        {
            selectedCheckpoint = 0;

            foreach (GameObject checkpoint in checkpoints)
                Object.Destroy(checkpoint);
            
            checkpoints.Clear();
        }

        public static GameObject BombObject;
        public static void Bomb()
        {
            if (rightGrab)
            {
                if (BombObject == null)
                {
                    BombObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(BombObject.GetComponent<SphereCollider>());
                    BombObject.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
                }
                BombObject.transform.position = GorillaTagger.Instance.rightHandTransform.position;
            }
            if (BombObject != null)
            {
                if (rightPrimary)
                {
                    Vector3 dir = GorillaTagger.Instance.bodyCollider.transform.position - BombObject.transform.position;
                    dir.Normalize();
                    GorillaTagger.Instance.rigidbody.linearVelocity += 25f * dir;
                    Object.Destroy(BombObject);
                    BombObject = null;
                }
                else
                    BombObject.GetComponent<Renderer>().material.color = buttonColors[0].GetColor(0);
            }
        }

        public static void DisableBomb()
        {
            if (BombObject != null)
            {
                Object.Destroy(BombObject);
                BombObject = null;
            }
        }

        private static GameObject pearl;
        private static Texture2D pearltxt;
        private static Material pearlmat;
        private static bool isrighthandedpearl;
        public static void EnderPearl()
        {
            if (rightGrab || leftGrab)
            {
                if (pearl == null)
                {
                    pearl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(pearl.GetComponent<Collider>());

                    pearl.transform.localScale = new Vector3(0.1f, 0.1f, 0.01f);
                    if (pearlmat == null)
                    {
                        pearlmat = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
                        {
                            color = Color.white
                        };
                        if (pearltxt == null)
                        {
                            pearltxt = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Movement/pearl.png", "Images/Mods/Movement/pearl.png");
                            pearltxt.filterMode = FilterMode.Point;
                            pearltxt.wrapMode = TextureWrapMode.Clamp;
                        }
                        pearlmat.mainTexture = pearltxt;

                        pearlmat.SetFloat("_Surface", 1);
                        pearlmat.SetFloat("_Blend", 0);
                        pearlmat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        pearlmat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        pearlmat.SetFloat("_ZWrite", 0);
                        pearlmat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        pearlmat.renderQueue = (int)RenderQueue.Transparent;
                    }
                    pearl.GetComponent<Renderer>().material = pearlmat;
                }

                if (pearl.GetComponent<Rigidbody>() != null)
                    Object.Destroy(pearl.GetComponent<Rigidbody>());
                
                isrighthandedpearl = rightGrab;
                pearl.transform.position = rightGrab ? GorillaTagger.Instance.rightHandTransform.position : GorillaTagger.Instance.leftHandTransform.position;
            } else
            {
                if (pearl != null)
                {
                    if (pearl.GetComponent<Rigidbody>() == null)
                    {
                        Rigidbody comp = pearl.AddComponent(typeof(Rigidbody)) as Rigidbody;
                        comp.linearVelocity = isrighthandedpearl ? GTPlayer.Instance.RightHand.velocityTracker.GetAverageVelocity(true, 0) : GTPlayer.Instance.LeftHand.velocityTracker.GetAverageVelocity(true, 0);
                    }
                    Physics.Raycast(pearl.transform.position, pearl.GetComponent<Rigidbody>().linearVelocity, out var Ray, 0.25f, GTPlayer.Instance.locomotionEnabledLayers);
                    if (Ray.collider != null)
                    {
                        TeleportPlayer(pearl.transform.position);
                        if (PhotonNetwork.InRoom)
                            GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", RpcTarget.All, 84, true, 999999f);
                        else
                            VRRig.LocalRig.PlayHandTapLocal(84, true, 999999f);
                        
                        RPCProtection();
                        Object.Destroy(pearl);
                    }
                }
            }
            if (pearl != null)
            {
                pearl.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
                pearl.GetComponent<Rigidbody>()?.AddForce(Vector3.up * (Time.deltaTime * (6.66f / Time.deltaTime)), ForceMode.Acceleration);
            }
        }

        public static void DestroyEnderPearl()
        {
            if (pearl != null)
                Object.Destroy(pearl);
        }

        public static void SpeedBoost()
        {
            float jspt = jspeed;
            float jmpt = jmulti;

            if (Buttons.GetIndex("Factored Speed Boost").enabled)
            {
                jspt = jspt / 6.5f * GTPlayer.Instance.maxJumpSpeed;
                jmpt = jmpt / 1.1f * GTPlayer.Instance.jumpMultiplier;
            }

            if (!Buttons.GetIndex("Disable Max Speed Modification").enabled)
                GTPlayer.Instance.maxJumpSpeed = jspt;

            GTPlayer.Instance.jumpMultiplier = jmpt;
        }

        public static void FunMove() =>
            GorillaTagger.Instance.rigidbody.linearVelocity += GorillaTagger.Instance.rigidbody.linearVelocity * Time.deltaTime;

        public static void DynamicSpeedBoost()
        {
            bool isTagged = VRRig.LocalRig.IsTagged();

            VRRig closestRig = VRRigCache.ActiveRigs
                .Where(rig => rig != null && !rig.isLocal && 
                                  (isTagged ? !rig.IsTagged() : rig.IsTagged()))
                .OrderBy(rig => Vector3.Distance(rig.transform.position, GorillaTagger.Instance.bodyCollider.transform.position))
                .FirstOrDefault();

            float rigDistance = closestRig == null ? float.MaxValue :
                          Vector3.Distance(GorillaTagger.Instance.bodyCollider.transform.position, closestRig.transform.position);

            if (rigDistance < 15f)
            {
                float jspt = jspeed;
                float jmpt = jmulti;

                if (Buttons.GetIndex("Factored Speed Boost").enabled)
                {
                    jspt = jspt / 6.5f * GTPlayer.Instance.maxJumpSpeed;
                    jmpt = jmpt / 1.1f * GTPlayer.Instance.jumpMultiplier;
                }

                jspt = Mathf.Lerp(GTPlayer.Instance.maxJumpSpeed, jspt, Mathf.Clamp(rigDistance, 1f, 15f) / 15f);
                jmpt = Mathf.Lerp(GTPlayer.Instance.jumpMultiplier, jmpt, Mathf.Clamp(rigDistance, 1f, 15f) / 15f);

                if (!Buttons.GetIndex("Disable Max Speed Modification").enabled)
                    GTPlayer.Instance.maxJumpSpeed = jspt;

                GTPlayer.Instance.jumpMultiplier = jmpt;
            }
        }

        public static void AlwaysMaxVelocity()
        {
            if (Buttons.GetIndex("Uncap Max Velocity").enabled)
                Toggle("Uncap Max Velocity");
            else
                GTPlayer.Instance.jumpMultiplier = 99999f;
        }

        public static Playspace playspace;
        public static void DisableVelocityCap()
        {
            playspace = GetAllType<Playspace>().FirstOrDefault();
            playspace.enabled = false;
        }

        public static void UpdateClipColliders(bool enabled)
        {
            platformClipDisabled = !enabled;
            SyncWorldClipColliders();
        }

        public static void Noclip()
        {
            bool gripNoclip = Buttons.GetIndex("Grip Noclip").enabled;
            bool constantNoclip = Buttons.GetIndex("Constant Noclip").enabled;
            if (constantNoclip)
            {
                ConstantNoclip();
                return;
            }
            bool held = gripNoclip ? rightGrab : rightTrigger > 0.5f;
            SetNoclip(held, noclipFlyHeld);
        }

        public static readonly List<GameObject> forestColliders = new List<GameObject>();
        public static void RemoveForestColliders()
        {
            Transform ForestCollisions = GetObject("Environment Objects/LocalObjects_Prefab/ForestToHoverboard/TurnOnInForestAndHoverboard/ForestDome_CollisionOnly").transform;

            if (ForestCollisions == null)
                return;

            for (int i = 2; i < 4; i++)
            {
                GameObject c = ForestCollisions.transform.GetChild(i).gameObject;
                    c.SetActive(false);
                    forestColliders.Add(c);
            }
        }

        public static void RestoreForestColliders()
        {
            foreach (GameObject c in forestColliders)
                c.SetActive(true);

            forestColliders.Clear();
        }

        public static bool wasDisabledAlready;
        public static bool invisMonke;

        public static bool wasInvis;
        public static bool lastHit;
        public static bool lastHit2;
        public static bool lastRG;

        private static VRRig autoHiddenRig;

        private static void HideRig(VRRig rig)
        {
            rig.enabled = false;
            rig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position - Vector3.up * 64f;
        }

        private static void RestoreVisiblePose(VRRig rig)
        {
            var tagger = GorillaTagger.Instance;
            if (tagger && tagger.headCollider && rig.head != null)
            {
                var head = tagger.headCollider.transform;
                var yaw = Quaternion.Euler(0f, head.eulerAngles.y, 0f);
                var position = head.position + (head.rotation * rig.head.trackingPositionOffset +
                    yaw * rig.headBodyOffset) * rig.scaleFactor;
                rig.transform.SetPositionAndRotation(position, yaw);
            }
            else if (GTPlayer.Instance)
                rig.transform.position = GTPlayer.Instance.transform.position;

            if (ghostMonke || ghostException) return;
            rig.enabled = true;
            if (!tagger || !rig.playerOffsetTransform) return;
            rig.head?.MapMine(rig.scaleFactor, rig.playerOffsetTransform);
            rig.leftHand?.MapMine(rig.scaleFactor, rig.playerOffsetTransform);
            rig.rightHand?.MapMine(rig.scaleFactor, rig.playerOffsetTransform);
        }

        private enum HideTrigger { Gaze, Touch }
        private static HideTrigger hiddenBy;

        public static void StalkerRig() => UpdateAutoHide(HideTrigger.Gaze);
        public static void InvisOnTouch() => UpdateAutoHide(HideTrigger.Touch);

        private static bool TouchesLocalRig(Transform hand, float radius, VRRig local)
        {
            if (!hand) return false;
            var tagger = GorillaTagger.Instance;
            var point = hand.position;
            float limit = radius * radius;
            if ((tagger.bodyCollider.ClosestPoint(point) - point).sqrMagnitude <= limit ||
                (tagger.headCollider && (tagger.headCollider.ClosestPoint(point) - point).sqrMagnitude <= limit))
                return true;

            float reach = radius + .09f * local.scaleFactor;
            return (local.leftHandTransform && (local.leftHandTransform.position - point).sqrMagnitude <= reach * reach) ||
                   (local.rightHandTransform && (local.rightHandTransform.position - point).sqrMagnitude <= reach * reach);
        }

        private static bool LookingAtHead(VRRig other, VRRig local)
        {
            if (!other.headMesh || !local.headMesh) return false;
            var head = other.headMesh.transform;
            Vector3 delta = local.headMesh.transform.position - head.position;
            float distance = delta.magnitude;
            if (distance < .01f) return false;
            Vector3 direction = delta / distance;
            if (Vector3.Dot(head.forward, direction) < .9781476f) return false;
            int mask = GTPlayer.Instance ? (int)GTPlayer.Instance.locomotionEnabledLayers : NoInvisLayerMask();
            return !Physics.Raycast(head.position, direction, distance, mask, QueryTriggerInteraction.Ignore);
        }

        private static void UpdateAutoHide(HideTrigger trigger)
        {
            var local = VRRig.LocalRig;
            if (autoHiddenRig && autoHiddenRig != local) ResetAutoHide();
            if (!local || !GorillaTagger.Instance || !GorillaTagger.Instance.bodyCollider) return;
            if (autoHiddenRig)
            {
                if (hiddenBy == trigger) HideRig(local);
                return;
            }
            if (!local.enabled || ghostException || ghostMonke || invisMonke) return;

            foreach (var other in VRRigCache.ActiveRigs)
            {
                if (!other || other == local || other.isLocal || other.isOfflineVRRig || !other.enabled) continue;
                if (trigger == HideTrigger.Touch)
                {
                    float radius = .09f * other.scaleFactor;
                    if (!TouchesLocalRig(other.leftHandTransform, radius, local) &&
                        !TouchesLocalRig(other.rightHandTransform, radius, local)) continue;
                }
                else if (!LookingAtHead(other, local)) continue;

                hiddenBy = trigger;
                autoHiddenRig = local;
                HideRig(local);
                string name = trigger == HideTrigger.Touch ? "Invis on Touch" : "Stalker Rig";
                NotificationManager.SendNotification(name + " activated. Toggle off to reappear.");
                return;
            }
        }

        public static void StopStalkerRig()
        {
            if (hiddenBy == HideTrigger.Gaze) ResetAutoHide();
        }

        public static void StopInvisOnTouch()
        {
            if (hiddenBy == HideTrigger.Touch) ResetAutoHide();
        }

        internal static void ResetAutoHide()
        {
            var rig = autoHiddenRig;
            autoHiddenRig = null;
            if (!rig || rig != VRRig.LocalRig || invisMonke) return;
            RestoreVisiblePose(rig);
        }

        public static void Invisible()
        {
            if (autoHiddenRig) return;
            VRRig rig = VRRig.LocalRig ?? GorillaTagger.Instance?.offlineVRRig;
            if (rig == null) return;
            bool hit = rightSecondary;
            bool nonTogglable = Buttons.GetIndex("Non-Togglable Invisible").enabled;
            if (nonTogglable)
                invisMonke = hit;
            else if (hit && !lastHit2)
                invisMonke = !invisMonke;
            lastHit2 = hit;

            if (invisMonke)
            {
                HideRig(rig);
                wasInvis = true;
            }
            else
            {
                if (wasInvis)
                {
                    wasInvis = false;
                    RestoreVisiblePose(rig);
                    return;
                }
            }
        }

        private static bool ghostMonke;
        public static void Ghost()
        {
            if (autoHiddenRig) return;
            VRRig rig = VRRig.LocalRig ?? GorillaTagger.Instance?.offlineVRRig;
            if (rig == null) return;
            bool wasGhost = ghostMonke;
            bool hit = rightPrimary;
            bool nonTogglable = Buttons.GetIndex("Non-Togglable Ghost").enabled;
            if (nonTogglable)
                ghostMonke = hit;
            else if (hit && !lastHit)
                ghostMonke = !ghostMonke;
            lastHit = hit;

            if (ghostMonke)
                rig.enabled = false;
            else if (wasGhost && !invisMonke)
                RestoreVisiblePose(rig);
        }

        public static void EnableRig()
        {
            bool restorePose = wasInvis || invisMonke || ghostMonke;
            invisMonke = false;
            ghostMonke = false;
            ghostException = false;
            wasInvis = false;
            if (autoHiddenRig) return;
            VRRig rig = VRRig.LocalRig ?? GorillaTagger.Instance?.offlineVRRig;
            if (rig != null)
            {
                if (restorePose || rig.transform.position.y < -1000f) RestoreVisiblePose(rig);
                else rig.enabled = true;
            }
        }

        public static void RigGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    VRRig.LocalRig.enabled = false;
                    VRRig.LocalRig.transform.position = NewPointer.transform.position + new Vector3(0, 1, 0);
                }
                else
                    VRRig.LocalRig.enabled = true;
            }
        }

        private static Quaternion grabHeadRot;

        private static Vector3 grabLeftHandPos;
        private static Quaternion grabLeftHandRot;

        private static Vector3 grabRightHandPos;
        private static Quaternion grabRightHandRot;

        public static void GrabRig()
        {
            if (rightGrab)
            {
                if (grabHeadRot == Quaternion.identity)
                    grabHeadRot = VRRig.LocalRig.transform.InverseTransformRotation(VRRig.LocalRig.head.rigTarget.transform.rotation);

                if (grabLeftHandPos == Vector3.zero)
                    grabLeftHandPos = VRRig.LocalRig.transform.InverseTransformPoint(VRRig.LocalRig.leftHand.rigTarget.transform.position);

                if (grabLeftHandRot == Quaternion.identity)
                    grabLeftHandRot = VRRig.LocalRig.transform.InverseTransformRotation(VRRig.LocalRig.leftHand.rigTarget.transform.rotation);

                if (grabRightHandPos == Vector3.zero)
                    grabRightHandPos = VRRig.LocalRig.transform.InverseTransformPoint(VRRig.LocalRig.rightHand.rigTarget.transform.position);

                if (grabRightHandRot == Quaternion.identity)
                    grabRightHandRot = VRRig.LocalRig.transform.InverseTransformRotation(VRRig.LocalRig.rightHand.rigTarget.transform.rotation);

                VRRig.LocalRig.enabled = false;

                VRRig.LocalRig.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                VRRig.LocalRig.transform.rotation = Quaternion.Euler(new Vector3(0f, GorillaTagger.Instance.rightHandTransform.rotation.eulerAngles.y, 0f));

                VRRig.LocalRig.head.rigTarget.transform.rotation = GorillaTagger.Instance.rightHandTransform.TransformRotation(grabHeadRot);

                VRRig.LocalRig.leftHand.rigTarget.transform.position = GorillaTagger.Instance.rightHandTransform.TransformPoint(grabLeftHandPos);
                VRRig.LocalRig.leftHand.rigTarget.transform.rotation = GorillaTagger.Instance.rightHandTransform.TransformRotation(grabLeftHandRot);

                VRRig.LocalRig.rightHand.rigTarget.transform.position = GorillaTagger.Instance.rightHandTransform.TransformPoint(grabRightHandPos);
                VRRig.LocalRig.rightHand.rigTarget.transform.rotation = GorillaTagger.Instance.rightHandTransform.TransformRotation(grabRightHandRot);
            }
            else
            {
                VRRig.LocalRig.enabled = true;

                grabHeadRot = Quaternion.identity;

                grabLeftHandPos = Vector3.zero;
                grabRightHandPos = Vector3.zero;

                grabLeftHandRot = Quaternion.identity;
                grabRightHandRot = Quaternion.identity;
            }
        }

        public static Vector3 offsetLH = Vector3.zero;
        public static Vector3 offsetRH = Vector3.zero;
        public static Vector3 offsetH = Vector3.zero;
        public static void EnableSpazRig()
        {
            ghostException = true;
            offsetLH = VRRig.LocalRig.leftHand.trackingPositionOffset;
            offsetRH = VRRig.LocalRig.rightHand.trackingPositionOffset;
            offsetH = VRRig.LocalRig.head.trackingPositionOffset;
        }

        public static void SpazRig()
        {
            if (rightPrimary)
            {
                float spazAmount = 0.1f;
                ghostException = true;
                VRRig.LocalRig.leftHand.trackingPositionOffset = offsetLH + RandomVector3(spazAmount);
                VRRig.LocalRig.rightHand.trackingPositionOffset = offsetRH + RandomVector3(spazAmount);
                VRRig.LocalRig.head.trackingPositionOffset = offsetH + RandomVector3(spazAmount);
            }
            else
            {
                ghostException = false;
                VRRig.LocalRig.leftHand.trackingPositionOffset = offsetLH;
                VRRig.LocalRig.rightHand.trackingPositionOffset = offsetRH;
                VRRig.LocalRig.head.trackingPositionOffset = offsetH;
            }
        }

        public static void DisableSpazRig()
        {
            ghostException = false;
            VRRig.LocalRig.leftHand.trackingPositionOffset = offsetLH;
            VRRig.LocalRig.rightHand.trackingPositionOffset = offsetRH;
            VRRig.LocalRig.head.trackingPositionOffset = offsetH;
        }

        public static void SpazHands()
        {
            if (rightPrimary)
            {
                VRRig.LocalRig.enabled = false;

                VRRig.LocalRig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
                VRRig.LocalRig.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;

                VRRig.LocalRig.head.rigTarget.transform.rotation = GorillaTagger.Instance.headCollider.transform.rotation;

                VRRig.LocalRig.leftHand.rigTarget.transform.rotation = RandomQuaternion();
                VRRig.LocalRig.rightHand.rigTarget.transform.rotation = RandomQuaternion();

                VRRig.LocalRig.leftHand.rigTarget.transform.position = GorillaTagger.Instance.leftHandTransform.position + VRRig.LocalRig.leftHand.rigTarget.transform.forward * 3f;
                VRRig.LocalRig.rightHand.rigTarget.transform.position = GorillaTagger.Instance.rightHandTransform.position + VRRig.LocalRig.rightHand.rigTarget.transform.forward * 3f;
            }
            else
                VRRig.LocalRig.enabled = true;
        }

        public static void SpazRealHands()
        {
            if (rightPrimary)
            {
                GTPlayer.Instance.GetControllerTransform(true).rotation = RandomQuaternion();
                GTPlayer.Instance.GetControllerTransform(true).position = GorillaTagger.Instance.leftHandTransform.position + GTPlayer.Instance.GetControllerTransform(true).forward * 3f;

                GTPlayer.Instance.GetControllerTransform(false).rotation = RandomQuaternion();
                GTPlayer.Instance.GetControllerTransform(false).position = GorillaTagger.Instance.rightHandTransform.position + GTPlayer.Instance.GetControllerTransform(false).forward * 3f;
            }
            else
                VRRig.LocalRig.enabled = true;
        }

        public static void FreezeRigLimbs()
        {
            VRRig.LocalRig.enabled = false;

            VRRig.LocalRig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
            VRRig.LocalRig.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;
        }

        public static void FixRigHandRotation()
        {
            VRRig.LocalRig.leftHand.rigTarget.transform.rotation *= Quaternion.Euler(VRRig.LocalRig.leftHand.trackingRotationOffset);
            VRRig.LocalRig.rightHand.rigTarget.transform.rotation *= Quaternion.Euler(VRRig.LocalRig.rightHand.trackingRotationOffset);
        }

        public static void FreezeRigBody()
        {
            VRRig.LocalRig.enabled = false;

            var (leftPosition, leftRotation, _, _, _) = ControllerUtilities.GetTrueLeftHand();
            var (rightPosition, rightRotation, _, _, _) = ControllerUtilities.GetTrueRightHand();

            VRRig.LocalRig.leftHand.rigTarget.transform.position = leftPosition;
            VRRig.LocalRig.rightHand.rigTarget.transform.position = rightPosition;

            VRRig.LocalRig.leftHand.rigTarget.transform.rotation = leftRotation;
            VRRig.LocalRig.rightHand.rigTarget.transform.rotation = rightRotation;

            FixRigHandRotation();

            VRRig.LocalRig.head.rigTarget.transform.rotation = GorillaTagger.Instance.headCollider.transform.rotation;
        }

        public static Vector3? startPosition;
        public static void FreezeRig()
        {
            if (startPosition == null)
                startPosition = VRRig.LocalRig.transform.position;

            VRRig.LocalRig.enabled = true;
            VRRig.LocalRig.PostTick();
            VRRig.LocalRig.transform.position = startPosition.Value;
            VRRig.LocalRig.enabled = false;
        }

        public static void ParalyzeRig()
        {
            VRRig.LocalRig.enabled = false;
            VRRig.LocalRig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
            VRRig.LocalRig.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;
            VRRig.LocalRig.head.rigTarget.transform.rotation = GorillaTagger.Instance.headCollider.transform.rotation;

            VRRig.LocalRig.leftHand.rigTarget.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.bodyCollider.transform.right * -0.08f + GorillaTagger.Instance.bodyCollider.transform.up * 0.12f;
            VRRig.LocalRig.rightHand.rigTarget.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.bodyCollider.transform.right * 0.08f + GorillaTagger.Instance.bodyCollider.transform.up * 0.12f;

            VRRig.LocalRig.leftHand.rigTarget.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation * Quaternion.Euler(0f, 180f, 180f);
            VRRig.LocalRig.rightHand.rigTarget.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation * Quaternion.Euler(0f, 180f, 180f);
        }

        public static void ChickenRig()
        {
            VRRig.LocalRig.enabled = false;
            VRRig.LocalRig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
            VRRig.LocalRig.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;
            VRRig.LocalRig.head.rigTarget.transform.rotation = GorillaTagger.Instance.headCollider.transform.rotation;
        
            VRRig.LocalRig.leftHand.rigTarget.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.bodyCollider.transform.right * 0.2f + GorillaTagger.Instance.bodyCollider.transform.up * -0.2f;
            VRRig.LocalRig.rightHand.rigTarget.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.bodyCollider.transform.right * -0.2f + GorillaTagger.Instance.bodyCollider.transform.up * -0.2f;
        
            VRRig.LocalRig.leftHand.rigTarget.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;
            VRRig.LocalRig.rightHand.rigTarget.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;
        }

        public static void AmputateRig()
        {
            VRRig.LocalRig.enabled = false;
            VRRig.LocalRig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
            VRRig.LocalRig.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;
            VRRig.LocalRig.head.rigTarget.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation * Quaternion.Euler(160f, 90f, 0f);

            VRRig.LocalRig.leftHand.rigTarget.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.bodyCollider.transform.right * -0.08f + GorillaTagger.Instance.bodyCollider.transform.up * 0.12f;
            VRRig.LocalRig.rightHand.rigTarget.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.bodyCollider.transform.right * 0.08f + GorillaTagger.Instance.bodyCollider.transform.up * 0.12f;

            VRRig.LocalRig.leftHand.rigTarget.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation * Quaternion.Euler(0f, 180f, 180f);
            VRRig.LocalRig.rightHand.rigTarget.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation * Quaternion.Euler(0f, 180f, 180f);
        }

        public static void DecapitateRigUpdate() =>
            VRRig.LocalRig.head.rigTarget.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation * Quaternion.Euler(160f, 90f, 0f);

        public static void SetBodyPatch(bool enabled, int mode = 0)
        {
            TorsoPatch.enabled = enabled;
            TorsoPatch.mode = mode;

            if (!enabled && recBodyRotary != null)
                Object.Destroy(recBodyRotary);
        }

        public static GameObject recBodyRotary;
        public static void RecRoomBody()
        {
            SetBodyPatch(true, 3);

            if (recBodyRotary == null)
                recBodyRotary = new GameObject("ii_recBodyRotary");

            recBodyRotary.transform.rotation = Quaternion.Lerp(recBodyRotary.transform.rotation, Quaternion.Euler(0f, GorillaTagger.Instance.headCollider.transform.rotation.eulerAngles.y, 0f), Time.deltaTime * 6.5f);
        }

        public static void FreezeBodyRotation()
        {
            SetBodyPatch(true, 3);

            if (recBodyRotary == null)
                recBodyRotary = new GameObject("ii_recBodyRotary");

            recBodyRotary.transform.rotation = rightGrab ? recBodyRotary.transform.rotation : Quaternion.Euler(0f, GorillaTagger.Instance.headCollider.transform.rotation.eulerAngles.y, 0f);
        }

        public static void AutoDance()
        {
            if (rightPrimary)
            {
                VRRig.LocalRig.enabled = false;

                Vector3 bodyOffset = GorillaTagger.Instance.bodyCollider.transform.right * (Mathf.Cos(Time.frameCount / 20f) * 0.3f) + new Vector3(0f, Mathf.Abs(Mathf.Sin(Time.frameCount / 20f) * 0.2f), 0f);
                VRRig.LocalRig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0f, 0.15f, 0f) + bodyOffset;
                VRRig.LocalRig.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;

                VRRig.LocalRig.head.rigTarget.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;
                
                VRRig.LocalRig.leftHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.forward * 0.2f + VRRig.LocalRig.transform.right * -0.4f + VRRig.LocalRig.transform.up * (0.3f + Mathf.Sin(Time.frameCount / 20f) * 0.2f);
                VRRig.LocalRig.rightHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.forward * 0.2f + VRRig.LocalRig.transform.right * 0.4f + VRRig.LocalRig.transform.up * (0.3f + Mathf.Sin(Time.frameCount / 20f) * -0.2f);

                VRRig.LocalRig.leftHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;
                VRRig.LocalRig.rightHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

                FixRigHandRotation();
            }
            else
                VRRig.LocalRig.enabled = true;
        }

        public static void AutoGriddy()
        {
            if (rightPrimary)
            {
                VRRig.LocalRig.enabled = false;

                Vector3 bodyOffset = VRRig.LocalRig.transform.forward * (5f * Time.deltaTime);
                VRRig.LocalRig.transform.position = VRRig.LocalRig.transform.position + bodyOffset;
                VRRig.LocalRig.head.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

                VRRig.LocalRig.leftHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * -0.33f + VRRig.LocalRig.transform.forward * (0.5f * Mathf.Cos(Time.frameCount / 10f)) + VRRig.LocalRig.transform.up * (-0.5f * Mathf.Abs(Mathf.Sin(Time.frameCount / 10f)));
                VRRig.LocalRig.rightHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * 0.33f + VRRig.LocalRig.transform.forward * (0.5f * Mathf.Cos(Time.frameCount / 10f)) + VRRig.LocalRig.transform.up * (-0.5f * Mathf.Abs(Mathf.Sin(Time.frameCount / 10f)));

                VRRig.LocalRig.leftHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;
                VRRig.LocalRig.rightHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

                FixRigHandRotation();
            }
            else
                VRRig.LocalRig.enabled = true;
        }

        public static void AutoTPose()
        {
            if (rightPrimary)
            {
                VRRig.LocalRig.enabled = false;

                VRRig.LocalRig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
                VRRig.LocalRig.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;

                VRRig.LocalRig.head.rigTarget.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;

                VRRig.LocalRig.leftHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * -1f;
                VRRig.LocalRig.rightHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * 1f;

                VRRig.LocalRig.leftHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;
                VRRig.LocalRig.rightHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

                FixRigHandRotation();
            }
            else
                VRRig.LocalRig.enabled = true;
        }

        public static void Helicopter()
        {
            if (rightPrimary)
            {
                VRRig.LocalRig.enabled = false;

                VRRig.LocalRig.transform.position += new Vector3(0f, 0.05f, 0f);
                VRRig.LocalRig.transform.rotation = Quaternion.Euler(VRRig.LocalRig.transform.rotation.eulerAngles + new Vector3(0f, 10f, 0f));

                VRRig.LocalRig.head.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

                VRRig.LocalRig.leftHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * -1f;
                VRRig.LocalRig.rightHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * 1f;

                VRRig.LocalRig.leftHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;
                VRRig.LocalRig.rightHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

                FixRigHandRotation();
            }
            else
                VRRig.LocalRig.enabled = true;
        }

        public static void Beyblade()
        {
            if (rightPrimary)
            {
                VRRig.LocalRig.enabled = false;

                VRRig.LocalRig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
                VRRig.LocalRig.transform.rotation = Quaternion.Euler(VRRig.LocalRig.transform.rotation.eulerAngles + new Vector3(0f, 10f, 0f));

                VRRig.LocalRig.head.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

                VRRig.LocalRig.leftHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * -1f;
                VRRig.LocalRig.rightHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * 1f;

                VRRig.LocalRig.leftHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;
                VRRig.LocalRig.rightHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

                FixRigHandRotation();
            }
            else
                VRRig.LocalRig.enabled = true;
        }

        public static Vector3 stillBeybladeStartPos = Vector3.zero;
        public static void StillBeyblade()
        {
            if (rightPrimary)
            {
                if (stillBeybladeStartPos == Vector3.zero)
                    stillBeybladeStartPos = GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
                
                VRRig.LocalRig.enabled = false;

                VRRig.LocalRig.transform.position = stillBeybladeStartPos;
                VRRig.LocalRig.transform.rotation = Quaternion.Euler(VRRig.LocalRig.transform.rotation.eulerAngles + new Vector3(0f, 10f, 0f));

                VRRig.LocalRig.head.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

                VRRig.LocalRig.leftHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * -1f;
                VRRig.LocalRig.rightHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * 1f;

                VRRig.LocalRig.leftHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;
                VRRig.LocalRig.rightHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

                FixRigHandRotation();
            }
            else
            {
                stillBeybladeStartPos = Vector3.zero;
                VRRig.LocalRig.enabled = true;
            }
        }

        private static float spinBotAngle;
        private static bool spinBotActive;
        private static bool spinBotKeyHeld;

        public static void SpinBotUpdate()
        {
            bool pressed = rightTrigger > 0.5f || (!inTextInput && !isSearching && !keyboardWithToggleButton && Input.GetKey(KeyCode.T));
            if (pressed && !spinBotKeyHeld)
                spinBotActive = !spinBotActive;
            spinBotKeyHeld = pressed;

            ghostException = spinBotActive && menu == null;
        }

        public static void DisableSpinBot()
        {
            spinBotActive = false;
            spinBotKeyHeld = false;
            TorsoPatch.VRRigLateUpdate -= TorsoPatch_VRRigLateUpdate;
            ghostException = false;
        }

        public static void TorsoPatch_VRRigLateUpdate()
        {
            if (!spinBotActive || menu != null)
                return;

            spinBotAngle += 2800f * Time.deltaTime;
            if (spinBotAngle >= 360f)
                spinBotAngle -= 360f;

            VRRig.LocalRig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
            VRRig.LocalRig.transform.rotation = Quaternion.Euler(0f, spinBotAngle, 0f);

            VRRig.LocalRig.head.rigTarget.transform.rotation = GorillaTagger.Instance.headCollider.transform.rotation;

            bool W = Input.GetKey(KeyCode.W);
            bool A = Input.GetKey(KeyCode.A);
            bool S = Input.GetKey(KeyCode.S);
            bool D = Input.GetKey(KeyCode.D);

            float speed = FlySpeed;
            Transform head = GorillaTagger.Instance.headCollider.transform;

            if (W) GorillaTagger.Instance.rigidbody.transform.position += head.forward * (Time.deltaTime * speed);
            if (S) GorillaTagger.Instance.rigidbody.transform.position -= head.forward * (Time.deltaTime * speed);
            if (A) GorillaTagger.Instance.rigidbody.transform.position -= head.right * (Time.deltaTime * speed);
            if (D) GorillaTagger.Instance.rigidbody.transform.position += head.right * (Time.deltaTime * speed);

            Vector2 joy = leftJoystick;
            if (Mathf.Abs(joy.x) > 0.1f || Mathf.Abs(joy.y) > 0.1f)
            {
                GorillaTagger.Instance.rigidbody.transform.position +=
                    (head.forward * joy.y + head.right * joy.x) * (Time.deltaTime * speed);
            }
        }

        public static void Fan()
        {
            if (rightPrimary)
            {
                VRRig.LocalRig.enabled = false;

                VRRig.LocalRig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
                VRRig.LocalRig.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;

                VRRig.LocalRig.head.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

                VRRig.LocalRig.leftHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + (VRRig.LocalRig.transform.up * (Mathf.Cos(Time.time * 15f) * 2f) + VRRig.LocalRig.transform.right * (Mathf.Sin(Time.time * 15f) * 2f));
                VRRig.LocalRig.rightHand.rigTarget.transform.position = VRRig.LocalRig.transform.position - (VRRig.LocalRig.transform.up * (Mathf.Cos(Time.time * 15f) * 2f) + VRRig.LocalRig.transform.right * (Mathf.Sin(Time.time * 15f) * 2f));

                VRRig.LocalRig.leftHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;
                VRRig.LocalRig.rightHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

                FixRigHandRotation();
            }
            else
                VRRig.LocalRig.enabled = true;
        }

        private static Vector3 headPos = Vector3.zero;
        private static Vector3 headRot = Vector3.zero;

        private static Vector3 handPos_L = Vector3.zero;
        private static Vector3 handRot_L = Vector3.zero;

        private static Vector3 handPos_R = Vector3.zero;
        private static Vector3 handRot_R = Vector3.zero;

        public static void GhostAnimations()
        {
            VRRig.LocalRig.enabled = false;

            if (headPos == Vector3.zero)
                headPos = GorillaTagger.Instance.headCollider.transform.position;
            if (headRot == Vector3.zero)
                headRot = GorillaTagger.Instance.headCollider.transform.rotation.eulerAngles;

            if (handPos_L == Vector3.zero)
                handPos_L = GorillaTagger.Instance.leftHandTransform.transform.position;
            if (handRot_L == Vector3.zero)
                handRot_L = GorillaTagger.Instance.leftHandTransform.transform.rotation.eulerAngles;

            if (handPos_R == Vector3.zero)
                handPos_R = GorillaTagger.Instance.rightHandTransform.transform.position;
            if (handRot_R == Vector3.zero)
                handRot_R = GorillaTagger.Instance.rightHandTransform.transform.rotation.eulerAngles;

            float positionSpeed = 0.01f; 
            float rotationSpeed = 2.0f; 
            float positionThreshold = 0.05f;
            float rotationThreshold = 11.5f; 
            if (Vector3.Distance(headPos, GorillaTagger.Instance.headCollider.transform.position) > positionThreshold)
                headPos += Vector3.Normalize(GorillaTagger.Instance.headCollider.transform.position - headPos) * positionSpeed;

            if (Quaternion.Angle(Quaternion.Euler(headRot), GorillaTagger.Instance.headCollider.transform.rotation) > rotationThreshold)
                headRot = Quaternion.RotateTowards(Quaternion.Euler(headRot), GorillaTagger.Instance.headCollider.transform.rotation, rotationSpeed).eulerAngles;

            if (Vector3.Distance(handPos_L, GorillaTagger.Instance.leftHandTransform.transform.position) > positionThreshold)
                handPos_L += Vector3.Normalize(GorillaTagger.Instance.leftHandTransform.transform.position - handPos_L) * positionSpeed;

            if (Quaternion.Angle(Quaternion.Euler(handRot_L), GorillaTagger.Instance.leftHandTransform.transform.rotation) > rotationThreshold)
                handRot_L = Quaternion.RotateTowards(Quaternion.Euler(handRot_L), GorillaTagger.Instance.leftHandTransform.transform.rotation, rotationSpeed).eulerAngles;

            if (Vector3.Distance(handPos_R, GorillaTagger.Instance.rightHandTransform.transform.position) > positionThreshold)
                handPos_R += Vector3.Normalize(GorillaTagger.Instance.rightHandTransform.transform.position - handPos_R) * positionSpeed;

            if (Quaternion.Angle(Quaternion.Euler(handRot_R), GorillaTagger.Instance.rightHandTransform.transform.rotation) > rotationThreshold)
                handRot_R = Quaternion.RotateTowards(Quaternion.Euler(handRot_R), GorillaTagger.Instance.rightHandTransform.transform.rotation, rotationSpeed).eulerAngles;

            VRRig.LocalRig.transform.position = headPos - new Vector3(0f, 0.15f, 0f);
            VRRig.LocalRig.transform.rotation = Quaternion.Euler(new Vector3(0f, headRot.y, 0f));

            VRRig.LocalRig.head.rigTarget.transform.rotation = Quaternion.Euler(headRot);

            VRRig.LocalRig.leftHand.rigTarget.transform.position = handPos_L;
            VRRig.LocalRig.rightHand.rigTarget.transform.position = handPos_R;

            VRRig.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(handRot_L);
            VRRig.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(handRot_R);

            VRRig.LocalRig.leftIndex.calcT = leftTrigger;
            VRRig.LocalRig.leftMiddle.calcT = leftGrab ? 1 : 0;
            VRRig.LocalRig.leftThumb.calcT = leftPrimary || leftSecondary ? 1 : 0;

            VRRig.LocalRig.leftIndex.LerpFinger(1f, false);
            VRRig.LocalRig.leftMiddle.LerpFinger(1f, false);
            VRRig.LocalRig.leftThumb.LerpFinger(1f, false);

            VRRig.LocalRig.rightIndex.calcT = rightTrigger;
            VRRig.LocalRig.rightMiddle.calcT = rightGrab ? 1 : 0;
            VRRig.LocalRig.rightThumb.calcT = rightPrimary || rightSecondary ? 1 : 0;

            VRRig.LocalRig.rightIndex.LerpFinger(1f, false);
            VRRig.LocalRig.rightMiddle.LerpFinger(1f, false);
            VRRig.LocalRig.rightThumb.LerpFinger(1f, false);

            FixRigHandRotation();
        }

        public static void DisableGhostAnimations()
        {
            headPos = Vector3.zero;
            headRot = Vector3.zero;

            handPos_L = Vector3.zero;
            handRot_L = Vector3.zero;

            handPos_R = Vector3.zero;
            handRot_R = Vector3.zero;

            VRRig.LocalRig.enabled = true;
        }

        public static void MinecraftAnimations()
        {
            VRRig.LocalRig.enabled = false;

            VRRig.LocalRig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
            VRRig.LocalRig.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;

            VRRig.LocalRig.head.rigTarget.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;

            VRRig.LocalRig.leftHand.rigTarget.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;
            VRRig.LocalRig.rightHand.rigTarget.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;

            if (rightPrimary)
            {
                VRRig.LocalRig.leftHand.rigTarget.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.bodyCollider.transform.right * -0.25f + GorillaTagger.Instance.bodyCollider.transform.up * -1f + GorillaTagger.Instance.bodyCollider.transform.forward * Mathf.Sin(Time.frameCount / 10f);
                VRRig.LocalRig.rightHand.rigTarget.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.bodyCollider.transform.right * 0.25f + GorillaTagger.Instance.bodyCollider.transform.up * -1f + -(GorillaTagger.Instance.bodyCollider.transform.forward * Mathf.Sin(Time.frameCount / 10f));
            } else
            {
                VRRig.LocalRig.leftHand.rigTarget.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.bodyCollider.transform.right * -0.25f + GorillaTagger.Instance.bodyCollider.transform.up * -1f;
                VRRig.LocalRig.rightHand.rigTarget.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.bodyCollider.transform.right * 0.25f + GorillaTagger.Instance.bodyCollider.transform.up * -1f;
            }

            if (rightSecondary)
            {
                VRRig.LocalRig.rightHand.rigTarget.transform.position = GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.bodyCollider.transform.right * 0.25f + Vector3.Lerp(GorillaTagger.Instance.rightHandTransform.forward, - GorillaTagger.Instance.rightHandTransform.up, 0.5f) * 2f;
                VRRig.LocalRig.rightHand.rigTarget.transform.rotation = GorillaTagger.Instance.rightHandTransform.rotation;
            }

            FixRigHandRotation();
        }

        public static void StareAtNearby() =>
            VRRig.LocalRig.head.rigTarget.LookAt(GetClosestVRRig().headMesh.transform.position);

        public static void StareAtTarget() =>
            VRRig.LocalRig.head.rigTarget.LookAt(lockTarget.headMesh.transform.position);

        private static bool hasAdded;
        public static void StareAtGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true))
                {
                    VRRig gunTarget = GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        if (!hasAdded)
                        {
                            hasAdded = true;
                            TorsoPatch.VRRigLateUpdate += StareAtTarget;
                        }

                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }
            else
            {
                if (gunLocked)
                {
                    gunLocked = false;
                    if (hasAdded)
                    {
                        hasAdded = false;
                        TorsoPatch.VRRigLateUpdate -= StareAtTarget;
                    }
                }
            }
        }

        public static void StareAtAll()
        {
            SerializePatch.OverrideSerialization = () => {
                MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                Quaternion headRotArchive = VRRig.LocalRig.head.rigTarget.transform.rotation;
                foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                {
                    VRRig.LocalRig.head.rigTarget.transform.rotation = Quaternion.LookRotation(Vector3.Normalize(GetVRRigFromPlayer(Player).headMesh.transform.position));
                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();
                VRRig.LocalRig.head.rigTarget.transform.rotation = headRotArchive;

                return false;
            };
        }

        public static void EyeContact()
        {
            foreach (VRRig rig in VRRigCache.ActiveRigs.Where(rig => !rig.IsLocal()))
            {
                if (Physics.SphereCast(rig.headMesh.transform.position + (rig.headMesh.transform.forward * 0.25f), 0.25f, rig.headMesh.transform.forward, out _, 512f, NoInvisLayerMask()))
                {
                    VRRig.LocalRig.head.rigTarget.LookAt(rig.headMesh.transform.position);
                    break;
                }
            }
        }

        private static VRRig sinkingRig;
        private static Vector3 sinkStart;
        private static float sinkTime, sinkDepth;

        public static void StartSinkingRig()
        {
            var rig = VRRig.LocalRig;
            if (!rig || !rig.enabled || ghostException)
            {
                Buttons.GetIndex("Sinking Rig").enabled = false;
                NotificationManager.SendNotification("Sinking Rig needs normal rig tracking first.");
                return;
            }

            sinkingRig = rig;
            sinkStart = rig.transform.position;
            sinkDepth = 1.8f * (rig.scaleFactor > 0f ? rig.scaleFactor : 1f);
            sinkTime = Time.unscaledTime;
            rig.enabled = false;
        }

        public static void SinkingRig()
        {
            if (!sinkingRig || sinkingRig != VRRig.LocalRig || sinkingRig.enabled || invisMonke || ghostMonke)
            {
                ResetSinkingRig();
                return;
            }

            float progress = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - sinkTime) / 4f);
            sinkingRig.transform.position = sinkStart + Vector3.down * (progress * sinkDepth);
        }

        public static void StopSinkingRig()
        {
            var rig = sinkingRig;
            sinkingRig = null;
            if (!rig || rig.enabled || invisMonke) return;

            rig.transform.position = sinkStart;
            if (!ghostMonke && !ghostException) rig.enabled = true;
        }

        internal static void ResetSinkingRig()
        {
            StopSinkingRig();
            var button = Buttons.GetIndex("Sinking Rig");
            if (button != null) button.enabled = false;
        }

        public static void EnableFloatingRig() =>
            offsetH = VRRig.LocalRig.head.trackingPositionOffset;

        public static void FloatingRig() =>
            VRRig.LocalRig.head.trackingPositionOffset = offsetH + new Vector3(0f, 0.65f + Mathf.Sin(Time.frameCount / 40f) * 0.2f, 0f);

        public static void DisableFloatingRig() =>
            VRRig.LocalRig.head.trackingPositionOffset = offsetH;

        public static bool weepingRigActive;
        public static int weepingRigTimeIndex = 2;
        public static readonly float[] weepingRigTimes = new[] { 0f, 1f, 3f, 5f };
        public static readonly string[] weepingRigTimeNames = new[] { "Instant", "1s", "3s", "5s" };
        private static float weepingObservedTime;
        private static float weepingUnobservedTime;
        private static Vector3 weepingFrozenRigPos;
        private static Quaternion weepingFrozenRigRot;
        private static Vector3 weepingFrozenHeadPos;
        private static Quaternion weepingFrozenHeadRot;
        private static Vector3 weepingFrozenLeftHandPos;
        private static Quaternion weepingFrozenLeftHandRot;
        private static Vector3 weepingFrozenRightHandPos;
        private static Quaternion weepingFrozenRightHandRot;

        public static void ChangeWeepingRigTime(bool positive = true)
        {
            if (positive)
                weepingRigTimeIndex++;
            else
                weepingRigTimeIndex--;

            weepingRigTimeIndex %= weepingRigTimes.Length;
            if (weepingRigTimeIndex < 0)
                weepingRigTimeIndex = weepingRigTimes.Length - 1;

            Buttons.GetIndex("Change Weeping Rig Time").overlapText = "Change Weeping Rig Time <color=grey>[</color><color=green>" + weepingRigTimeNames[weepingRigTimeIndex] + "</color><color=grey>]</color>";
        }

        public static void WeepingRig()
        {
            if (VRRig.LocalRig == null)
                return;

            Vector3 checkTargetPos = weepingRigActive ? weepingFrozenHeadPos : (VRRig.LocalRig.headMesh != null ? VRRig.LocalRig.headMesh.transform.position : (VRRig.LocalRig.head != null && VRRig.LocalRig.head.rigTarget != null ? VRRig.LocalRig.head.rigTarget.transform.position : VRRig.LocalRig.transform.position));

            bool someoneLooking = false;
            if (VRRigCache.ActiveRigs != null)
            {
                foreach (VRRig rig in VRRigCache.ActiveRigs)
                {
                    if (rig == null || rig.isLocal || rig.isOfflineVRRig || !rig.enabled)
                        continue;

                    Vector3 observerHead = rig.headMesh != null ? rig.headMesh.transform.position : rig.transform.position;
                    Vector3 toTarget = checkTargetPos - observerHead;
                    float distance = toTarget.magnitude;
                    if (distance > 45f || distance < 0.1f)
                        continue;

                    Vector3 observerForward = rig.headMesh != null ? rig.headMesh.transform.forward : rig.transform.forward;
                    if (Vector3.Angle(observerForward, toTarget) < 55f)
                    {
                        Vector3 dir = toTarget.normalized;
                        float startOffset = 0.35f;
                        float stopOffset = 0.35f;
                        if (distance <= startOffset + stopOffset)
                        {
                            someoneLooking = true;
                            break;
                        }

                        int layerMask = GTPlayer.Instance != null ? (int)GTPlayer.Instance.locomotionEnabledLayers : NoInvisLayerMask();
                        if (!Physics.Raycast(observerHead + dir * startOffset, dir, distance - (startOffset + stopOffset), layerMask))
                        {
                            someoneLooking = true;
                            break;
                        }
                    }
                }
            }

            float requiredTime = weepingRigTimes[weepingRigTimeIndex];

            if (!weepingRigActive)
            {
                if (someoneLooking)
                {
                    weepingObservedTime += Time.deltaTime;
                    if (weepingObservedTime >= requiredTime)
                    {
                        weepingRigActive = true;
                        weepingUnobservedTime = 0f;
                        weepingFrozenRigPos = VRRig.LocalRig.transform.position;
                        weepingFrozenRigRot = VRRig.LocalRig.transform.rotation;

                        Vector3 fwd = weepingFrozenRigRot * Vector3.forward;
                        Vector3 up = weepingFrozenRigRot * Vector3.up;
                        Vector3 right = weepingFrozenRigRot * Vector3.right;

                        weepingFrozenHeadPos = VRRig.LocalRig.headMesh != null ? VRRig.LocalRig.headMesh.transform.position : (weepingFrozenRigPos + up * 0.38f + fwd * 0.12f);
                        weepingFrozenHeadRot = weepingFrozenRigRot * Quaternion.Euler(20f, 0f, 0f);

                        Vector3 faceCenter = weepingFrozenHeadPos + fwd * 0.15f - up * 0.02f;
                        weepingFrozenLeftHandPos = faceCenter - right * 0.07f + fwd * 0.02f;
                        weepingFrozenRightHandPos = faceCenter + right * 0.07f + fwd * 0.02f;

                        weepingFrozenLeftHandRot = weepingFrozenRigRot * Quaternion.Euler(-75f, 160f, 180f);
                        weepingFrozenRightHandRot = weepingFrozenRigRot * Quaternion.Euler(-75f, 200f, 180f);

                        VRRig.LocalRig.enabled = false;
                    }
                }
                else
                    weepingObservedTime = 0f;
            }
            else
            {
                if (someoneLooking)
                {
                    weepingUnobservedTime = 0f;
                    ApplyWeepingRigPose();
                }
                else
                {
                    weepingUnobservedTime += Time.deltaTime;
                    if (weepingUnobservedTime >= 0.35f)
                    {
                        TeleportPlayer(weepingFrozenRigPos);
                        if (GorillaTagger.Instance != null && GorillaTagger.Instance.rigidbody != null)
                            GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;

                        VRRig.LocalRig.enabled = true;
                        weepingRigActive = false;
                        weepingObservedTime = 0f;
                        weepingUnobservedTime = 0f;
                    }
                    else
                        ApplyWeepingRigPose();
                }
            }
        }

        private static void ApplyWeepingRigPose()
        {
            VRRig.LocalRig.transform.position = weepingFrozenRigPos;
            VRRig.LocalRig.transform.rotation = weepingFrozenRigRot;

            if (VRRig.LocalRig.head != null && VRRig.LocalRig.head.rigTarget != null)
            {
                VRRig.LocalRig.head.rigTarget.transform.position = weepingFrozenHeadPos;
                VRRig.LocalRig.head.rigTarget.transform.rotation = weepingFrozenHeadRot;
            }
            if (VRRig.LocalRig.leftHand != null && VRRig.LocalRig.leftHand.rigTarget != null)
            {
                VRRig.LocalRig.leftHand.rigTarget.transform.position = weepingFrozenLeftHandPos;
                VRRig.LocalRig.leftHand.rigTarget.transform.rotation = weepingFrozenLeftHandRot;
            }
            if (VRRig.LocalRig.rightHand != null && VRRig.LocalRig.rightHand.rigTarget != null)
            {
                VRRig.LocalRig.rightHand.rigTarget.transform.position = weepingFrozenRightHandPos;
                VRRig.LocalRig.rightHand.rigTarget.transform.rotation = weepingFrozenRightHandRot;
            }

            if (VRRig.LocalRig.leftHandTransform != null)
            {
                VRRig.LocalRig.leftHandTransform.position = weepingFrozenLeftHandPos;
                VRRig.LocalRig.leftHandTransform.rotation = weepingFrozenLeftHandRot;
            }
            if (VRRig.LocalRig.rightHandTransform != null)
            {
                VRRig.LocalRig.rightHandTransform.position = weepingFrozenRightHandPos;
                VRRig.LocalRig.rightHandTransform.rotation = weepingFrozenRightHandRot;
            }

            if (VRRig.LocalRig.leftIndex != null) { VRRig.LocalRig.leftIndex.calcT = 0.85f; VRRig.LocalRig.leftIndex.LerpFinger(1f, false); }
            if (VRRig.LocalRig.rightIndex != null) { VRRig.LocalRig.rightIndex.calcT = 0.85f; VRRig.LocalRig.rightIndex.LerpFinger(1f, false); }
            if (VRRig.LocalRig.leftMiddle != null) { VRRig.LocalRig.leftMiddle.calcT = 0.85f; VRRig.LocalRig.leftMiddle.LerpFinger(1f, false); }
            if (VRRig.LocalRig.rightMiddle != null) { VRRig.LocalRig.rightMiddle.calcT = 0.85f; VRRig.LocalRig.rightMiddle.LerpFinger(1f, false); }
            if (VRRig.LocalRig.leftThumb != null) { VRRig.LocalRig.leftThumb.calcT = 0.85f; VRRig.LocalRig.leftThumb.LerpFinger(1f, false); }
            if (VRRig.LocalRig.rightThumb != null) { VRRig.LocalRig.rightThumb.calcT = 0.85f; VRRig.LocalRig.rightThumb.LerpFinger(1f, false); }
        }

        public static void DisableWeepingRig()
        {
            if (weepingRigActive)
            {
                TeleportPlayer(weepingFrozenRigPos);
                if (GorillaTagger.Instance != null && GorillaTagger.Instance.rigidbody != null)
                    GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
            }
            if (VRRig.LocalRig != null)
                VRRig.LocalRig.enabled = true;

            weepingRigActive = false;
            weepingObservedTime = 0f;
            weepingUnobservedTime = 0f;
        }

        public static float beesDelay;
        public static void Bees()
        {
            VRRig.LocalRig.enabled = false;
            if (Time.time > beesDelay)
            {
                VRRig target = GetRandomVRRig(false);

                VRRig.LocalRig.transform.position = target.transform.position + Vector3.up;

                VRRig.LocalRig.leftHand.rigTarget.transform.position = target.transform.position;
                VRRig.LocalRig.rightHand.rigTarget.transform.position = target.transform.position;

                beesDelay = Time.time + 0.777f;
            }
        }

        public static float sizeScale = 1f;
        public static void SizeChanger()
        {
            float increment = 0.05f;
            if (!Buttons.GetIndex("Disable Size Changer Buttons").enabled)
            {
                if (leftTrigger > 0.5f)
                    increment = 0.2f;
                
                if (leftGrab)
                    increment = 0.01f;
                
                if (rightTrigger > 0.5f)
                    sizeScale += increment;
                
                if (rightGrab)
                    sizeScale -= increment;
                
                if (rightPrimary)
                    sizeScale = 1f;
            }

            if (sizeScale < 0.05f)
                sizeScale = 0.05f;

            VRRig.LocalRig.transform.localScale = Vector3.one * sizeScale;
            VRRig.LocalRig.NativeScale = sizeScale;
            GTPlayer.Instance.nativeScale = sizeScale;
        }

        public static void DisableSizeChanger()
        {
            sizeScale = 1f;

            VRRig.LocalRig.transform.localScale = Vector3.one * sizeScale;
            VRRig.LocalRig.NativeScale = sizeScale;
            GTPlayer.Instance.nativeScale = sizeScale;
        }

        private static readonly Dictionary<GorillaSurfaceOverride, float> velocityArchive = new Dictionary<GorillaSurfaceOverride, float>();
        public static void SlipSlap()
        {
            foreach (var surface in GetAllType<GorillaSurfaceOverride>())
            {
                float slidePercent = surface.slidePercentageOverride > 0f ? surface.slidePercentageOverride : GTPlayer.Instance.materialData[surface.overrideIndex].slidePercent;
                if (slidePercent > 0f)
                {
                    velocityArchive[surface] = surface.extraVelMultiplier;
                    surface.extraVelMultiplier += slidePercent;
                }
            }
        }

        public static void DisableSlipSlap()
        {
            foreach (var vel in velocityArchive)
                vel.Key.extraVelMultiplier = vel.Value;

            velocityArchive.Clear();
        }

        public static GameObject stickpart;
        public static void StickyHands()
        {
            if (stickpart == null)
            {
                stickpart = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                FixStickyColliders(stickpart);
                stickpart.transform.localScale = new Vector3(0.15f, 0.15f, 0.15f);
                stickpart.GetComponent<Renderer>().enabled = false;
            }
            if (GTPlayer.Instance.IsHandTouching(true))
                stickpart.transform.position = ControllerUtilities.GetTrueLeftHand().position;

            if (GTPlayer.Instance.IsHandTouching(false))
                stickpart.transform.position = ControllerUtilities.GetTrueRightHand().position;

            if (GTPlayer.Instance.IsHandTouching(true) && GTPlayer.Instance.IsHandTouching(false))
                stickpart.transform.position = Vector3.zero;
        }

        public static void DisableStickyHands()
        {
            if (stickpart != null)
            {
                Object.Destroy(stickpart);
                stickpart = null;
            }
        }

        private static bool leftisclimbing;
        private static bool rightisclimbing;
        private static GameObject climb;
        public static void ClimbyHands()
        {
            if (climb == null)
            {
                climb = new GameObject("GR");
                climb.AddComponent<GorillaClimbable>();
            }
            if (leftGrab)
            {
                if (GTPlayer.Instance.IsHandTouching(true) && !leftisclimbing)
                {
                    climb.transform.position = GorillaTagger.Instance.leftHandTransform.position;
                    leftisclimbing = true;
                    GTPlayer.Instance.BeginClimbing(climb.AddComponent<GorillaClimbable>(), GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/LeftHand Controller/GorillaHandClimber").GetComponent<GorillaHandClimber>());
                }
            } else
                leftisclimbing = false;
            
            if (rightGrab)
            {
                if (GTPlayer.Instance.IsHandTouching(false) && !rightisclimbing)
                {
                    climb.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                    rightisclimbing = true;
                    GTPlayer.Instance.BeginClimbing(climb.AddComponent<GorillaClimbable>(), GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/RightHand Controller/GorillaHandClimber").GetComponent<GorillaHandClimber>());
                }
            }
            else
                rightisclimbing = false;
        }

        public static void DisableClimbyHands()
        {
            if (climb != null)
            {
                Object.Destroy(climb);
                climb = null;
            }
        }

        public static void SetHandEnabled(bool value)
        {
            GTPlayer.Instance.leftHand.isHolding = !value;
            GTPlayer.Instance.rightHand.isHolding = !value;
        }

        public static float oldSlide;
        public static void EnableSlideControl()
        {
            oldSlide = GTPlayer.Instance.slideControl;
            GTPlayer.Instance.slideControl = 1f;
        }

        public static void EnableWeakSlideControl()
        {
            oldSlide = GTPlayer.Instance.slideControl;
            GTPlayer.Instance.slideControl = oldSlide*2f;
        }

        public static void DisableSlideControl() =>
            GTPlayer.Instance.slideControl = oldSlide;

        public static readonly Vector3[] lastLeft = { Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero };
        public static readonly Vector3[] lastRight = { Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero };

        public static void PunchMod()
        {
            int index = -1;
            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                index++;

                Vector3 they = vrrig.rightHandTransform.position;
                Vector3 notthem = VRRig.LocalRig.head.rigTarget.position;
                float distance = Vector3.Distance(they, notthem);

                if (distance < 0.25f)
                    GorillaTagger.Instance.rigidbody.linearVelocity += Vector3.Normalize(vrrig.rightHandTransform.position - lastRight[index]) * 10f;
                    
                lastRight[index] = vrrig.rightHandTransform.position;

                they = vrrig.leftHandTransform.position;
                distance = Vector3.Distance(they, notthem);

                if (distance < 0.25f)
                    GorillaTagger.Instance.rigidbody.linearVelocity += Vector3.Normalize(vrrig.leftHandTransform.position - lastLeft[index]) * 10f;
                    
                lastLeft[index] = vrrig.leftHandTransform.position;
            }
        }

        private static VRRig sithlord;
        private static bool sithright;
        private static float sithdist = 1f;
        public static void Telekinesis()
        {
            if (sithlord == null)
            {
                foreach (VRRig vrrig in VRRigCache.ActiveRigs)
                {
                    try
                    {
                        if (!vrrig.isLocal)
                        {
                            if (vrrig.rightIndex.calcT < 0.5f && vrrig.rightMiddle.calcT > 0.5f)
                            {
                                Vector3 dir = vrrig.transform.Find("rig/hand.R").up;
                                Physics.SphereCast(vrrig.rightHandTransform.position + dir * 0.1f, 0.3f, dir, out var Ray, 512f, NoInvisLayerMask());
                                {
                                    VRRig gunTarget = GetRigFromHit(Ray);
                                    if (gunTarget && gunTarget.isLocal)
                                    {
                                        sithlord = vrrig;
                                        sithright = true;
                                        sithdist = Ray.distance;
                                    }
                                }
                            }
                            if (vrrig.leftIndex.calcT < 0.5f && vrrig.leftMiddle.calcT > 0.5f)
                            {
                                Vector3 dir = vrrig.transform.Find("rig/hand.L").up;
                                Physics.SphereCast(vrrig.leftHandTransform.position + dir * 0.1f, 0.3f, dir, out var Ray, 512f, NoInvisLayerMask());
                                {
                                    VRRig gunTarget = GetRigFromHit(Ray);
                                    if (gunTarget && gunTarget.isLocal)
                                    {
                                        sithlord = vrrig;
                                        sithright = false;
                                        sithdist = Ray.distance;
                                    }
                                }
                            }
                        }
                    } catch { }
                }
            } else
            {
                if (sithright ? sithlord.rightIndex.calcT < 0.5f && sithlord.rightMiddle.calcT > 0.5f : sithlord.leftMiddle.calcT < 0.5f && sithlord.leftMiddle.calcT > 0.5f)
                {
                    Transform hand = sithright ? sithlord.rightHandTransform : sithlord.leftHandTransform;
                    Vector3 dir = sithright ? sithlord.transform.Find("rig/hand.R").up : sithlord.transform.Find("rig/hand.L").up;
                    TeleportPlayer(Vector3.Lerp(GorillaTagger.Instance.bodyCollider.transform.position, hand.position + dir * sithdist, 0.1f));
                    GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
                    ZeroGravity();
                } else
                    sithlord = null;
            }
        }

        public static void SafetyBubble()
        {
            foreach (VRRig rig in 
                VRRigCache.ActiveRigs
                    .Where(rig => rig != null && !rig.isLocal)
                    .OrderBy(rig => Vector3.Distance(rig.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)))
            {
                if (Vector3.Distance(rig.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 2f)
                {
                    Vector3 direction = GorillaTagger.Instance.bodyCollider.transform.position - rig.transform.position;
                    direction = new Vector3(direction.x, 0f, direction.z).normalized;

                    TeleportPlayer(GorillaTagger.Instance.bodyCollider.transform.position + direction * 2f);
                }
            }
        }

        public static readonly Dictionary<VRRig, List<GameObject>> RigColliders = new Dictionary<VRRig, List<GameObject>>();
        public static void SolidPlayers()
        {
            List<VRRig> toRemove = new List<VRRig>();
            foreach (VRRig rig in RigColliders.Keys)
            {
                if (!VRRigCache.ActiveRigs.Contains(rig))
                    toRemove.Add(rig);
            }

            foreach (GameObject gameObject in toRemove.SelectMany(removeRig => RigColliders[removeRig]))
                Object.Destroy(gameObject);

            foreach (VRRig rig in toRemove)
                RigColliders.Remove(rig);

            toRemove.Clear();

            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                if (!RigColliders.TryGetValue(vrrig, out List<GameObject> colliders))
                {
                    colliders = new List<GameObject>();

                    GameObject bodyCollider = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bodyCollider.GetComponent<Renderer>().enabled = false;
                    bodyCollider.transform.localScale = new Vector3(0.3f, 0.55f, 0.3f);
                    colliders.Add(bodyCollider);

                    for (int i = 0; i < 19; i++)
                    {
                        GameObject boneCollider = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        boneCollider.GetComponent<Renderer>().enabled = false;
                        boneCollider.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
                        colliders.Add(boneCollider);
                    }

                    RigColliders[vrrig] = colliders;
                }

                colliders[0].transform.position = vrrig.head.rigTarget.transform.position + new Vector3(0f, -0.12f, 0f);
                colliders[0].transform.rotation = vrrig.transform.rotation;

                for (int i = 0; i < 19; i++)
                {
                    GameObject boneCollider = colliders[i + 1];

                    Vector3 pointA = vrrig.mainSkin.bones[Visuals.bones[i * 2]].position;
                    Vector3 pointB = vrrig.mainSkin.bones[Visuals.bones[i * 2 + 1]].position;

                    boneCollider.transform.position = Vector3.Lerp(pointA, pointB, 0.5f);
                    boneCollider.transform.LookAt(pointB);
                    boneCollider.transform.localScale = new Vector3(0.2f, 0.2f, Vector3.Distance(pointA, pointB));
                }
            }
        }

        public static void DisableSolidPlayers()
        {
            foreach (var gameObject in RigColliders.Values.SelectMany(gameObjects => gameObjects))
                Object.Destroy(gameObject);

            RigColliders.Clear();
        }

        public static int pullPowerInt;
        public static void ChangePullModPower(bool positive = true)
        {
            float[] powers = {
                0.05f,
                0.1f,
                0.2f,
                0.4f
            };
            string[] powerNames = {
                "Normal",
                "Medium",
                "Strong",
                "Powerful"
            };

            if (positive)
                pullPowerInt++;
            else
                pullPowerInt--;

            pullPowerInt %= powerNames.Length;
            if (pullPowerInt < 0)
                pullPowerInt = powerNames.Length - 1;

            pullPower = powers[pullPowerInt];
            Buttons.GetIndex("Change Pull Mod Power").overlapText = "Change Pull Mod Power <color=grey>[</color><color=green>" + powerNames[pullPowerInt] + "</color><color=grey>]</color>";
        }

        private static float pullPower = 0.05f;
        private static readonly Dictionary<bool, bool> previousTouchingGround = new Dictionary<bool, bool>();
        public static void ProcessPullHand(bool left)
        {
            if ((left ? !leftGrab : !rightGrab))
                return;

            bool touchingGround = GTPlayer.Instance.IsHandTouching(left);
            previousTouchingGround.TryGetValue(left, out bool wasTouchingGround);
            
            if (!touchingGround && wasTouchingGround)
            {
                Vector3 normal = GTPlayer.Instance.lastHitInfoHand.normal;
                Vector3 direction = GorillaTagger.Instance.rigidbody.linearVelocity.X_Z();
                GTPlayer.Instance.transform.position += (direction - normal * Vector3.Dot(direction, normal)).normalized * (direction.magnitude / GTPlayer.Instance.maxJumpSpeed * (pullPower * 5f)) * (scaleWithPlayer ? GTPlayer.Instance.scale : 1f);
            }

            previousTouchingGround[left] = touchingGround;
        }

        public static void PullMod()
        {
            ProcessPullHand(false);
            ProcessPullHand(true);
        }

        private static readonly Dictionary<bool, bool> previousGroundedPull = new Dictionary<bool, bool>();
        public static void ProcessGroundedPullHand(bool left, bool isGrounded, Vector3 groundNormal)
        {
            if (left ? !leftGrab : !rightGrab)
                return;

            bool touchingGround = GTPlayer.Instance.IsHandTouching(left);
            previousGroundedPull.TryGetValue(left, out bool wasTouchingGround);

            if (isGrounded && !touchingGround && wasTouchingGround)
            {
                Vector3 direction = GorillaTagger.Instance.rigidbody.linearVelocity.X_Z();
                if (direction.magnitude > 0.35f)
                {
                    Vector3 flatDir = direction - groundNormal * Vector3.Dot(direction, groundNormal);
                    if (flatDir.sqrMagnitude > 0.001f)
                    {
                        float speedFactor = Mathf.Clamp(direction.magnitude / Mathf.Max(0.1f, GTPlayer.Instance.maxJumpSpeed), 0f, 1.35f);
                        float scale = scaleWithPlayer ? GTPlayer.Instance.scale : 1f;
                        GTPlayer.Instance.transform.position += flatDir.normalized * (speedFactor * (pullPower * 2.5f)) * scale;
                    }
                }
            }

            previousGroundedPull[left] = touchingGround;
        }

        public static void GroundedPullMod()
        {
            if (GTPlayer.Instance == null || GorillaTagger.Instance == null || GorillaTagger.Instance.bodyCollider == null || GorillaTagger.Instance.rigidbody == null)
                return;

            bool isGrounded = Physics.SphereCast(GorillaTagger.Instance.bodyCollider.transform.position, 0.25f, Vector3.down, out RaycastHit floorHit, 1.35f, NoInvisLayerMask(), QueryTriggerInteraction.Ignore) && floorHit.normal.y > 0.65f;
            Vector3 normal = isGrounded ? floorHit.normal : Vector3.up;
            ProcessGroundedPullHand(false, isGrounded, normal);
            ProcessGroundedPullHand(true, isGrounded, normal);
        }

        public static GameObject leftThrow;
        public static GameObject rightThrow;
        public static void ThrowControllers()
        {
            if (leftPrimary)
            {
                if (leftThrow != null)
                {
                    GTPlayer.Instance.GetControllerTransform(true).position = leftThrow.transform.position;
                    GTPlayer.Instance.GetControllerTransform(true).rotation = leftThrow.transform.rotation;
                }
                else
                {
                    leftThrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    leftThrow.GetComponent<Renderer>().enabled = false;
                    Object.Destroy(leftThrow.GetComponent<BoxCollider>());

                    leftThrow.transform.position = GTPlayer.Instance.GetControllerTransform(true).position;
                    leftThrow.transform.rotation = GTPlayer.Instance.GetControllerTransform(true).rotation;
                    Rigidbody comp = leftThrow.AddComponent(typeof(Rigidbody)) as Rigidbody;
                    comp.linearVelocity = GTPlayer.Instance.LeftHand.velocityTracker.GetAverageVelocity(true, 0);
                    try
                    {
                        if (GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/LeftHand Controller").GetComponent<GorillaVelocityEstimator>() == null)
                            GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/LeftHand Controller").AddComponent<GorillaVelocityEstimator>();
                        
                        comp.angularVelocity = GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/LeftHand Controller").GetComponent<GorillaVelocityEstimator>().angularVelocity;
                    } catch { }
                }
            }
            else
            {
                if (leftThrow != null)
                {
                    Object.Destroy(leftThrow);
                    leftThrow = null;
                }
            }

            if (rightPrimary)
            {
                if (rightThrow != null)
                {
                    GTPlayer.Instance.GetControllerTransform(false).position = rightThrow.transform.position;
                    GTPlayer.Instance.GetControllerTransform(false).rotation = rightThrow.transform.rotation;
                }
                else
                {
                    rightThrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rightThrow.GetComponent<Renderer>().enabled = false;
                    Object.Destroy(rightThrow.GetComponent<BoxCollider>());

                    rightThrow.transform.position = GTPlayer.Instance.GetControllerTransform(false).position;
                    rightThrow.transform.rotation = GTPlayer.Instance.GetControllerTransform(false).rotation;
                    Rigidbody comp = rightThrow.AddComponent(typeof(Rigidbody)) as Rigidbody;
                    comp.linearVelocity = GTPlayer.Instance.RightHand.velocityTracker.GetAverageVelocity(true, 0);
                    try
                    {
                        if (GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/RightHand Controller").GetComponent<GorillaVelocityEstimator>() == null)
                            GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/RightHand Controller").AddComponent<GorillaVelocityEstimator>();
                        
                        comp.angularVelocity = GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/RightHand Controller").GetComponent<GorillaVelocityEstimator>().angularVelocity;
                    } catch { }
                }
            }
            else
            {
                if (rightThrow != null)
                {
                    Object.Destroy(rightThrow);
                    rightThrow = null;
                }
            }
        }

        public static GameObject flickLeft;
        public static GameObject flickRight;
        public static void EnableControllerFlick()
        {
            flickLeft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(flickLeft.GetComponent<BoxCollider>());
            flickLeft.GetComponent<Renderer>().enabled = false;
            flickLeft.AddComponent<GorillaVelocityTracker>();
            Rigidbody leftRigid = flickLeft.AddComponent<Rigidbody>();
            leftRigid.isKinematic = true;
            leftRigid.useGravity = false;

            flickRight = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(flickRight.GetComponent<BoxCollider>());
            flickRight.GetComponent<Renderer>().enabled = false;
            flickRight.AddComponent<GorillaVelocityTracker>();
            Rigidbody rightRigid = flickRight.AddComponent<Rigidbody>();
            rightRigid.isKinematic = true;
            rightRigid.useGravity = false;
        }

        public static void DisableControllerFlick()
        {
            Object.Destroy(flickLeft);
            Object.Destroy(flickRight);
        }

        private static Quaternion initialRotationLeft = Quaternion.identity;
        private static Quaternion initialRotationRight = Quaternion.identity;
        public static void ControllerFlick()
        {
            if (leftPrimary)
            {
                if (initialRotationLeft == Quaternion.identity)
                    initialRotationLeft = GorillaTagger.Instance.leftHandTransform.rotation;

                Rigidbody rigidbody = flickLeft.GetComponent<Rigidbody>();
                if (rigidbody.isKinematic)
                {
                    rigidbody.isKinematic = false;
                    rigidbody.linearVelocity = rigidbody.GetComponent<GorillaVelocityTracker>().GetAverageVelocity(true, 0);
                }
                
                GorillaTagger.Instance.leftHandTransform.position = GorillaTagger.Instance.headCollider.transform.position - flickLeft.transform.position;
                GorillaTagger.Instance.leftHandTransform.rotation = initialRotationLeft;
            } 
            else
            {
                Rigidbody rigidbody = flickLeft.GetComponent<Rigidbody>();
                rigidbody.isKinematic = true;
                flickLeft.transform.position = GorillaTagger.Instance.headCollider.transform.position - GorillaTagger.Instance.leftHandTransform.position;
                initialRotationLeft = Quaternion.identity;
            }

            if (rightPrimary)
            {
                if (initialRotationRight == Quaternion.identity)
                    initialRotationRight = GorillaTagger.Instance.rightHandTransform.rotation;

                Rigidbody rigidbody = flickRight.GetComponent<Rigidbody>();
                if (rigidbody.isKinematic)
                {
                    rigidbody.isKinematic = false;
                    rigidbody.linearVelocity = rigidbody.GetComponent<GorillaVelocityTracker>().GetAverageVelocity(true, 0);
                }

                GorillaTagger.Instance.rightHandTransform.position = GorillaTagger.Instance.headCollider.transform.position - flickRight.transform.position;
                GorillaTagger.Instance.rightHandTransform.rotation = initialRotationRight;
            }
            else
            {
                Rigidbody rigidbody = flickRight.GetComponent<Rigidbody>();
                rigidbody.isKinematic = true;
                flickRight.transform.position = GorillaTagger.Instance.headCollider.transform.position - GorillaTagger.Instance.rightHandTransform.position;
                initialRotationRight = Quaternion.identity;
            }
        }

        public static void StickLongArms()
        {
            if (GTPlayer.Instance == null)
                return;

            GTPlayer.Instance.GetControllerTransform(true).transform.position = GorillaTagger.Instance.leftHandTransform.position + GorillaTagger.Instance.leftHandTransform.forward * ((armlength - 0.917f) * GTPlayer.Instance.scale);
            GTPlayer.Instance.GetControllerTransform(false).transform.position = GorillaTagger.Instance.rightHandTransform.position + GorillaTagger.Instance.rightHandTransform.forward * ((armlength - 0.917f) * GTPlayer.Instance.scale);
        }

        public static bool passWorldScaleCheck;
        public static Vector3? lastFramePosition;

        public static float worldScale = 1f;

        internal static int worldScaleCycle = 4;
        private static readonly float[] worldScaleAmounts = { 0.1f, 0.25f, 0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f, 2.5f, 3f };
        internal static readonly string[] worldScaleNames = { "0.1x", "0.25x", "0.5x", "0.75x", "1.0x", "1.25x", "1.5x", "2.0x", "2.5x", "3.0x" };

        public static void WorldScale()
        {
            if (GTPlayer.Instance == null || VRRig.LocalRig == null)
                return;

            GTPlayer.Instance.transform.localScale = Vector3.one * (VRRig.LocalRig.NativeScale * worldScale);
        }

        public static void DisableWorldScale()
        {
            if (GTPlayer.Instance != null && VRRig.LocalRig != null)
                GTPlayer.Instance.transform.localScale = Vector3.one * VRRig.LocalRig.NativeScale;
        }

        public static void ChangeWorldScale(bool positive = true)
        {
            if (positive)
                worldScaleCycle++;
            else
                worldScaleCycle--;

            worldScaleCycle %= worldScaleAmounts.Length;
            if (worldScaleCycle < 0)
                worldScaleCycle += worldScaleAmounts.Length;

            worldScale = worldScaleAmounts[worldScaleCycle];

            ButtonInfo amountButton = Buttons.GetIndex("Change World Scale");
            if (amountButton != null)
                amountButton.overlapText = $"Change World Scale <color=grey>[</color><color=green>{worldScaleNames[worldScaleCycle]}</color><color=grey>]</color>";
        }

        private const float FlipDuration = 0.85f;
        private const float FlipCooldown = 0.2f;

        private sealed class FlipState
        {
            public bool active;
            public float start;
            public Quaternion baseRot;
            public Vector3 axis;
            public float dir;
        }

        private static readonly FlipState backflipState = new FlipState();
        private static readonly FlipState frontflipState = new FlipState();
        private static bool backflipWasPressed;
        private static bool frontflipWasPressed;
        private static float lastFlipTime = -1f;

        public static void Backflip()
        {
            TryFlip(ref backflipWasPressed, leftTrigger > 0.5f, -1f, backflipState, frontflipState);
            UpdateFlip(backflipState);
        }

        public static void Frontflip()
        {
            TryFlip(ref frontflipWasPressed, rightTrigger > 0.5f, 1f, frontflipState, backflipState);
            UpdateFlip(frontflipState);
        }

        public static void DisableBackflip()
        {
            CancelFlip(backflipState);
            backflipWasPressed = false;
        }

        public static void DisableFrontflip()
        {
            CancelFlip(frontflipState);
            frontflipWasPressed = false;
        }

        private static void TryFlip(ref bool wasPressed, bool pressed, float dir, FlipState state, FlipState other)
        {
            GTPlayer gtPlayer = GTPlayer.Instance;
            if (gtPlayer == null || gtPlayer.playerRigidBody == null)
            {
                wasPressed = pressed;
                return;
            }

            if (Time.time - lastFlipTime < FlipCooldown)
            {
                wasPressed = pressed;
                return;
            }

            if (pressed && !wasPressed && !state.active)
            {
                CancelFlip(other);
                StartFlip(state, dir, gtPlayer);
            }

            wasPressed = pressed;
        }

        private static void StartFlip(FlipState state, float dir, GTPlayer gtPlayer)
        {
            lastFlipTime = Time.time;

            Vector3 forward = gtPlayer.headCollider.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f)
            {
                forward = gtPlayer.playerRigidBody.rotation * Vector3.forward;
                forward.y = 0f;
            }
            forward.Normalize();

            state.active = true;
            state.start = Time.time;
            state.baseRot = gtPlayer.playerRigidBody.rotation;
            state.axis = Vector3.Cross(forward, Vector3.up).normalized;
            state.dir = dir;
        }

        private static void UpdateFlip(FlipState state)
        {
            if (!state.active)
                return;

            GTPlayer gtPlayer = GTPlayer.Instance;
            if (gtPlayer == null || gtPlayer.playerRigidBody == null)
            {
                state.active = false;
                return;
            }

            float t = (Time.time - state.start) / FlipDuration;
            if (t >= 1f)
            {
                state.active = false;
                Quaternion finalRotation = state.baseRot;
                GTPlayerTransform.ApplyRotationOverride(in finalRotation, Time.frameCount);
                return;
            }

            float smooth = t * t * (3f - 2f * t);
            float eased = Mathf.Lerp(t, smooth, 0.5f);
            Quaternion rotation = Quaternion.AngleAxis(state.dir * 360f * eased, state.axis) * state.baseRot;
            GTPlayerTransform.ApplyRotationOverride(in rotation, Time.frameCount);
        }

        private static void CancelFlip(FlipState state)
        {
            if (!state.active)
                return;

            state.active = false;
            Quaternion rotation = state.baseRot;
            GTPlayerTransform.ApplyRotationOverride(in rotation, Time.frameCount);
        }

        public static void EnableSteamLongArms()
        {
            if (GTPlayer.Instance == null || VRRig.LocalRig == null)
                return;

            if (passWorldScaleCheck)
            {
                Vector3 headPosition = ControllerInputPoller.DevicePosition(XRNode.Head);
                Vector3 leftHandPosition = ControllerInputPoller.DevicePosition(XRNode.LeftHand);
                Vector3 rightHandPosition = ControllerInputPoller.DevicePosition(XRNode.RightHand);

                bool bothHandsNotMoving = GTPlayer.Instance.RightHand.velocityTracker.GetAverageVelocity(true, 0).magnitude < 2f && GTPlayer.Instance.LeftHand.velocityTracker.GetAverageVelocity(true, 0).magnitude < 2f;

                if (headPosition.Distance(leftHandPosition) < 0.2f && headPosition.Distance(rightHandPosition) < 0.2f && bothHandsNotMoving)
                {
                    Vector3 position = GorillaTagger.Instance.bodyCollider.transform.position;
                    DisableSteamLongArms();

                    if (lastFramePosition == null)
                        TeleportPlayer(position);

                    lastFramePosition = position;

                    return;
                }

                if (lastFramePosition != null)
                {
                    TeleportPlayer(lastFramePosition.Value);
                    lastFramePosition = null;
                }
            }

            GTPlayer.Instance.transform.localScale = Vector3.one * (VRRig.LocalRig.NativeScale * armlength);
        }

        public static void DisableSteamLongArms()
        {
            if (GTPlayer.Instance != null && VRRig.LocalRig != null)
                GTPlayer.Instance.transform.localScale = Vector3.one * VRRig.LocalRig.NativeScale;
        }

        public static float extendingTime;
        public static void Extenders()
        {
            extendingTime += rightJoystickClick ? 0 - Time.unscaledDeltaTime : Time.unscaledDeltaTime;
            if (extendingTime > 1) extendingTime = 1;
            if (extendingTime < 0) extendingTime = 0;

            float delayedLength = (armlength - 1f) * extendingTime + 1f;
            GTPlayer.Instance.transform.localScale = new Vector3(delayedLength, delayedLength, delayedLength);
        }

        public static void MultipliedLongArms()
        {
            GTPlayer.Instance.GetControllerTransform(true).transform.position = GorillaTagger.Instance.headCollider.transform.position - (GorillaTagger.Instance.headCollider.transform.position - GorillaTagger.Instance.leftHandTransform.position) * armlength;
            GTPlayer.Instance.GetControllerTransform(false).transform.position = GorillaTagger.Instance.headCollider.transform.position - (GorillaTagger.Instance.headCollider.transform.position - GorillaTagger.Instance.rightHandTransform.position) * armlength;
        }

        public static void VerticalLongArms()
        {
            Vector3 lefty = GorillaTagger.Instance.headCollider.transform.position - GorillaTagger.Instance.leftHandTransform.position;
            lefty.y *= armlength;
            Vector3 righty = GorillaTagger.Instance.headCollider.transform.position - GorillaTagger.Instance.rightHandTransform.position;
            righty.y *= armlength;
            GTPlayer.Instance.GetControllerTransform(true).transform.position = GorillaTagger.Instance.headCollider.transform.position - lefty;
            GTPlayer.Instance.GetControllerTransform(false).transform.position = GorillaTagger.Instance.headCollider.transform.position - righty;
        }

        public static void HorizontalLongArms()
        {
            Vector3 lefty = GorillaTagger.Instance.headCollider.transform.position - GorillaTagger.Instance.leftHandTransform.position;
            lefty.x *= armlength;
            lefty.z *= armlength;
            Vector3 righty = GorillaTagger.Instance.headCollider.transform.position - GorillaTagger.Instance.rightHandTransform.position;
            righty.x *= armlength;
            righty.z *= armlength;
            GTPlayer.Instance.GetControllerTransform(true).position = GorillaTagger.Instance.headCollider.transform.position - lefty;
            GTPlayer.Instance.GetControllerTransform(false).position = GorillaTagger.Instance.headCollider.transform.position - righty;
        }

        public static GameObject lvT;
        public static GameObject rvT;
        public static void CreateVelocityTrackers()
        {
            lvT = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(lvT.GetComponent<BoxCollider>());
            lvT.GetComponent<Renderer>().enabled = false;
            lvT.AddComponent<GorillaVelocityTracker>();

            rvT = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(rvT.GetComponent<BoxCollider>());
            rvT.GetComponent<Renderer>().enabled = false;
            rvT.AddComponent<GorillaVelocityTracker>();
        }

        public static void DestroyVelocityTrackers()
        {
            Object.Destroy(lvT);
            Object.Destroy(rvT);
        }

        public static float predCount = 0.0125f;
        public static int predInt = 1;
        public static void ChangePredictionAmount(bool positive = true)
        {
            float[] predAmnts = {
                0.00625f,
                0.0125f,
                0.025f,
                0.05f
            };
            string[] predAmntNames = {
                "Low",
                "Normal",
                "High",
                "Extreme"
            };

            if (positive)
                predInt++;
            else
                predInt--;

            predInt %= predAmnts.Length;
            if (predInt < 0)
                predInt = predAmnts.Length - 1;

            predCount = predAmnts[predInt];
            Buttons.GetIndex("Change Prediction Amount").overlapText = "Change Prediction Amount <color=grey>[</color><color=green>" + predAmntNames[predInt] + "</color><color=grey>]</color>";
        }

        public static void VelocityLongArms()
        {
            lvT.transform.position = GorillaTagger.Instance.headCollider.transform.position - GorillaTagger.Instance.leftHandTransform.position;
            rvT.transform.position = GorillaTagger.Instance.headCollider.transform.position - GorillaTagger.Instance.rightHandTransform.position;
            GTPlayer.Instance.GetControllerTransform(true).transform.position -= lvT.GetComponent<GorillaVelocityTracker>().GetAverageVelocity(true, 0) * predCount;
            GTPlayer.Instance.GetControllerTransform(false).transform.position -= rvT.GetComponent<GorillaVelocityTracker>().GetAverageVelocity(true, 0) * predCount;
        }

        public static int fakeLagDelayIndex = 10;
        private static float fakeLagDelay = 1f;

        public static void ChangeFakeLagStrength(bool positive = true)
        {
            if (positive)
                fakeLagDelayIndex++;
            else
                fakeLagDelayIndex--;

            fakeLagDelayIndex %= 21;
            if (fakeLagDelayIndex < 0)
                fakeLagDelayIndex = 20;

            fakeLagDelay = fakeLagDelayIndex / 10f;
            Buttons.GetIndex("Change Fake Lag Strength").overlapText = "Change Fake Lag Strength <color=grey>[</color><color=green>" + fakeLagDelayIndex + "</color><color=grey>]</color>";
        }

        public static void FakeLag()
        {
            PlayerSerializePatch.delay = Buttons.GetIndex("Fake Lag Others").enabled ? fakeLagDelay : (float?)null;

            SerializePatch.OverrideSerialization = !Buttons.GetIndex("Disable Fake Lag Self").enabled
                ? (() =>
                {
                    MassSerialize(true, delay: fakeLagDelay);
                    return false;
                })
                : (Func<bool>)null;
        }

        public static void LagRange()
        {
            bool isTagged = VRRig.LocalRig.IsTagged();

            VRRig closestRig = VRRigCache.ActiveRigs
                .Where(rig => rig != null && !rig.isLocal &&
                                  (isTagged ? !rig.IsTagged() : rig.IsTagged()))
                .OrderBy(rig => Vector3.Distance(rig.transform.position, GorillaTagger.Instance.bodyCollider.transform.position))
                .FirstOrDefault();

            float rigDistance = closestRig == null ? float.MaxValue :
                          Vector3.Distance(GorillaTagger.Instance.bodyCollider.transform.position, closestRig.transform.position);

            if (rigDistance < 15f)
            {
                float lagPower = Mathf.Clamp(rigDistance, 1f, 15f) / 15f;
                PhotonNetwork.SerializationRate = 4 + (int)Math.Ceiling(lagPower * 6f);
            }
        }

        public static bool isBlinking;
        public static void Blink()
        {
            SerializePatch.OverrideSerialization = () => false;
            PlayerSerializePatch.stopSerialization = true;
            isBlinking = true;
        }

        public static void DisableBlink()
        {
            SerializePatch.OverrideSerialization = null;
            PlayerSerializePatch.stopSerialization = false;
            isBlinking = false;
        }

        public static int timerPowerIndex = 15;
        public static void ChangeTimerSpeed(bool positive = true)
        {
            if (positive)
                timerPowerIndex++;
            else
                timerPowerIndex--;

            timerPowerIndex %= 51;
            if (timerPowerIndex < 1)
                timerPowerIndex = 50;

            timerPower = timerPowerIndex / 10f;
            Buttons.GetIndex("Change Timer Speed").overlapText = "Change Timer Speed <color=grey>[</color><color=green>" + (timerPowerIndex / 10f) + "</color><color=grey>]</color>";
        }

        private static float timerPower = 1.5f;
        public static void Timer()
        {
            GTPlayer.Instance.debugMovement = true;
            Time.timeScale = timerPower;
        }

        public static void FlickJump()
        {
            if (rightPrimary)
                GTPlayer.Instance.GetControllerTransform(false).transform.position = GorillaTagger.Instance.rightHandTransform.position + new Vector3(0f, -1.5f, 0f);
        }

        public static Vector3? longJumpPower;
        public static float? keepVelocityUntil;
        public static Vector3? velocity;

        public static float playspaceAbusePower = 0.004f;
        public static void PlayspaceAbuse()
        {
            if (rightPrimary)
            {
                keepVelocityUntil ??= Time.time + 0.5f;
                velocity ??= GorillaTagger.Instance.rigidbody.linearVelocity;

                if (Time.time < keepVelocityUntil)
                    GorillaTagger.Instance.rigidbody.linearVelocity = velocity.Value;

                longJumpPower ??= (GorillaTagger.Instance.rigidbody.linearVelocity * playspaceAbusePower).X_Z();
                GTPlayer.Instance.transform.position += longJumpPower.Value;
            }
            else
            {
                longJumpPower = null;
                velocity = null;
            }
        }

        public static void BunnyHop()
        {
            Physics.Raycast(GorillaTagger.Instance.bodyCollider.transform.position - new Vector3(0f, 0.2f, 0f), Vector3.down, out var Ray, 512f, GTPlayer.Instance.locomotionEnabledLayers);

            if (Ray.distance < 0.15f)
                GorillaTagger.Instance.rigidbody.linearVelocity = new Vector3(GorillaTagger.Instance.rigidbody.linearVelocity.x, GTPlayer.Instance.jumpMultiplier * 2.727272727f, GorillaTagger.Instance.rigidbody.linearVelocity.z);
        }

        public static void Strafe()
        {
            Vector3 direction = Buttons.GetIndex("Hand Oriented Strafe").enabled 
                ? new Vector3(-GorillaTagger.Instance.rightHandTransform.up.x, 0f, -GorillaTagger.Instance.rightHandTransform.up.z).normalized 
                : GorillaTagger.Instance.bodyCollider.transform.forward;

            float power = GTPlayer.Instance.maxJumpSpeed;
            Vector3 velocity = direction * power;

            GorillaTagger.Instance.rigidbody.linearVelocity = new Vector3(velocity.x, GorillaTagger.Instance.rigidbody.linearVelocity.y, velocity.z);
        }

        public static void DynamicStrafe()
        {
            Vector3 direction = Buttons.GetIndex("Hand Oriented Strafe").enabled
                ? new Vector3(-GorillaTagger.Instance.rightHandTransform.up.x, 0f, -GorillaTagger.Instance.rightHandTransform.up.z).normalized
                : GorillaTagger.Instance.bodyCollider.transform.forward;

            float power = new Vector3(GorillaTagger.Instance.rigidbody.linearVelocity.x, 0, GorillaTagger.Instance.rigidbody.linearVelocity.z).magnitude;
            Vector3 velocity = direction * power;

            GorillaTagger.Instance.rigidbody.linearVelocity = new Vector3(velocity.x, GorillaTagger.Instance.rigidbody.linearVelocity.y, velocity.z);
        }

        public static void GroundHelper()
        {
            if (rightGrab)
            {
                Vector3 x3 = GorillaTagger.Instance.rigidbody.linearVelocity;
                if (x3.y > 0f)
                    GorillaTagger.Instance.rigidbody.linearVelocity = new Vector3(x3.x, 0f, x3.z);
            }
        }

        private static float preBounciness;
        private static PhysicsMaterialCombine whateverthisis = PhysicsMaterialCombine.Maximum;
        private static float preFrictiness;

        public static void PreBouncy()
        {
            preBounciness = GorillaTagger.Instance.bodyCollider.material.bounciness;
            whateverthisis = GorillaTagger.Instance.bodyCollider.material.bounceCombine;
            preFrictiness = GorillaTagger.Instance.bodyCollider.material.dynamicFriction;
        }

        public static void Bouncy()
        {
            GorillaTagger.Instance.bodyCollider.material.bounciness = 1f;
            GorillaTagger.Instance.bodyCollider.material.bounceCombine = PhysicsMaterialCombine.Maximum;
            GorillaTagger.Instance.bodyCollider.material.dynamicFriction = 0f;
        }

        public static void PostBouncy()
        {
            GorillaTagger.Instance.bodyCollider.material.bounciness = preBounciness;
            GorillaTagger.Instance.bodyCollider.material.bounceCombine = whateverthisis;
            GorillaTagger.Instance.bodyCollider.material.dynamicFriction = preFrictiness;
        }

        public static void DisableWater()
        {
            foreach (WaterVolume waterVolume in GetAllType<WaterVolume>())
            {
                GameObject v = waterVolume.gameObject;
                v.layer = LayerMask.NameToLayer("TransparentFX");
            }
        }

        public static void SolidWater()
        {
            foreach (WaterVolume waterVolume in GetAllType<WaterVolume>())
            {
                GameObject v = waterVolume.gameObject;
                v.layer = LayerMask.NameToLayer("Default");
            }
        }

        public static void FixWater()
        {
            foreach (WaterVolume waterVolume in GetAllType<WaterVolume>())
            {
                GameObject v = waterVolume.gameObject;
                v.layer = LayerMask.NameToLayer("Water");
            }
        }

        public static GameObject airSwimPart;
        private static GameObject airSwimTemplate;
        private static float nextAirSwimLookup;
        private static bool airSwimLookupFailed;
        private static bool airSwimMoved;
        private static Vector3 airSwimOriginalPosition;
        private static Vector3 airSwimOriginalScale;
        private static readonly List<Renderer> airSwimRenderers = new List<Renderer>();

        public static void AirSwim()
        {
            if (GorillaTagger.Instance == null || GorillaTagger.Instance.headCollider == null || GTPlayer.Instance == null)
                return;

            if (airSwimTemplate == null && Time.time >= nextAirSwimLookup)
            {
                nextAirSwimLookup = Time.time + 2f;
                airSwimTemplate = GetObject("Environment Objects/LocalObjects_Prefab/ForestToBeach/ForestToBeach_Prefab_V4/CaveWaterVolume");

                if (airSwimTemplate == null)
                {
                    WaterVolume waterVolume = GetAllType<WaterVolume>().FirstOrDefault();
                    airSwimTemplate = waterVolume != null ? waterVolume.gameObject : null;
                }

                if (airSwimTemplate == null && !airSwimLookupFailed)
                {
                    airSwimLookupFailed = true;
                    NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> Air Swim could not find a water volume in this game scene.", 5000);
                }
            }

            if (airSwimTemplate == null)
                return;

            if (!airSwimMoved)
            {
                airSwimMoved = true;
                airSwimOriginalPosition = airSwimTemplate.transform.position;
                airSwimOriginalScale = airSwimTemplate.transform.localScale;
                airSwimTemplate.SetActive(true);

                airSwimRenderers.Clear();
                foreach (Renderer renderer in airSwimTemplate.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer == null) continue;
                    renderer.enabled = false;
                    airSwimRenderers.Add(renderer);
                }

                airSwimTemplate.transform.localScale = new Vector3(5f, 5f, 5f);
            }

            if (GTPlayer.Instance.audioManager != null)
                GTPlayer.Instance.audioManager.UnsetMixerSnapshot();

            airSwimTemplate.transform.position = GorillaTagger.Instance.headCollider.transform.position + new Vector3(0f, 2.5f, 0f);
        }

        public static void DisableAirSwim()
        {
            if (airSwimTemplate != null && airSwimMoved)
            {
                airSwimTemplate.transform.position = airSwimOriginalPosition;
                airSwimTemplate.transform.localScale = airSwimOriginalScale;

                foreach (Renderer renderer in airSwimRenderers)
                {
                    if (renderer != null)
                        renderer.enabled = true;
                }
                airSwimRenderers.Clear();
            }

            airSwimMoved = false;
            airSwimTemplate = null;
            airSwimLookupFailed = false;
            nextAirSwimLookup = 0f;
        }

        private static List<float> swimBaseDampingHalfLife;
        private static List<float> swimUnderWaterDampingHalfLife;
        private static List<float> swimDrainRates;
        private static float nextSwimSpeedUpdate;

        public static void SetSwimSpeed(float speed = 3f)
        {
            if (speed <= 3f)
            {
                if (swimBaseDampingHalfLife == null)
                    return;

                for (int i = 0; i < GTPlayer.Instance.swimmingParamsList.Count && i < swimBaseDampingHalfLife.Count; i++)
                {
                    GTPlayer.Instance.swimmingParamsList[i].baseUnderWaterDampingHalfLife = swimBaseDampingHalfLife[i];
                    GTPlayer.Instance.swimmingParamsList[i].swimUnderWaterDampingHalfLife = swimUnderWaterDampingHalfLife[i];
                    GTPlayer.Instance.swimmingParamsList[i].swimmingVelocityOutOfWaterDrainRate = swimDrainRates[i];
                }

                swimBaseDampingHalfLife = null;
                swimUnderWaterDampingHalfLife = null;
                swimDrainRates = null;
                nextSwimSpeedUpdate = 0f;
                return;
            }

            if (Time.time < nextSwimSpeedUpdate)
                return;

            nextSwimSpeedUpdate = Time.time + 1f;

            if (swimBaseDampingHalfLife == null)
            {
                swimBaseDampingHalfLife = GTPlayer.Instance.swimmingParamsList.Select(s => s.baseUnderWaterDampingHalfLife).ToList();
                swimUnderWaterDampingHalfLife = GTPlayer.Instance.swimmingParamsList.Select(s => s.swimUnderWaterDampingHalfLife).ToList();
                swimDrainRates = GTPlayer.Instance.swimmingParamsList.Select(s => s.swimmingVelocityOutOfWaterDrainRate).ToList();
            }

            for (int i = 0; i < GTPlayer.Instance.swimmingParamsList.Count && i < swimBaseDampingHalfLife.Count; i++)
            {
                GTPlayer.Instance.swimmingParamsList[i].baseUnderWaterDampingHalfLife = swimBaseDampingHalfLife[i] * 0.05f;
                GTPlayer.Instance.swimmingParamsList[i].swimUnderWaterDampingHalfLife = swimUnderWaterDampingHalfLife[i] * 0.05f;
                GTPlayer.Instance.swimmingParamsList[i].swimmingVelocityOutOfWaterDrainRate = swimDrainRates[i] * 0.1f;
            }
        }

        private static List<float> waterSurfaceJumpAmount;
        private static List<float> waterSurfaceJumpMaxSpeed;
        public static void WaterRunHelper(bool enable)
        {
            if (enable)
            {
                waterSurfaceJumpAmount = GTPlayer.Instance.swimmingParamsList.Select(s => s.waterSurfaceJumpAmount).ToList();
                waterSurfaceJumpMaxSpeed = GTPlayer.Instance.swimmingParamsList.Select(s => s.waterSurfaceJumpMaxSpeed).ToList();

                GTPlayer.Instance.swimmingParamsList.ForEach(s =>
                {
                    s.waterSurfaceJumpAmount = 1.25f;
                    s.waterSurfaceJumpMaxSpeed = 4.333f;
                });
            }
            else
            {
                for (int i = 0; i < GTPlayer.Instance.swimmingParamsList.Count; i++)
                {
                    GTPlayer.Instance.swimmingParamsList[i].waterSurfaceJumpAmount = waterSurfaceJumpAmount[i];
                    GTPlayer.Instance.swimmingParamsList[i].waterSurfaceJumpMaxSpeed = waterSurfaceJumpMaxSpeed[i];
                }
            }
        }

        private static float nextUnderwaterVisionCheck;
        private static readonly List<UnderwaterCameraEffect> disabledUnderwaterEffects = new List<UnderwaterCameraEffect>();

        public static void Enable_UnderwaterVision()
        {
            if (Time.time < nextUnderwaterVisionCheck)
                return;

            nextUnderwaterVisionCheck = Time.time + 1f;

            foreach (UnderwaterCameraEffect underwaterEffect in Object.FindObjectsByType<UnderwaterCameraEffect>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (underwaterEffect.enabled)
                {
                    underwaterEffect.enabled = false;
                    disabledUnderwaterEffects.Add(underwaterEffect);
                }
            }
        }

        public static void Disable_UnderwaterVision()
        {
            foreach (UnderwaterCameraEffect underwaterEffect in disabledUnderwaterEffects)
            {
                if (underwaterEffect != null)
                    underwaterEffect.enabled = true;
            }

            disabledUnderwaterEffects.Clear();
            nextUnderwaterVisionCheck = 0f;
        }

        public static void PiggybackGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    TeleportPlayer(lockTarget.transform.position + new Vector3(0f, 0.5f, 0f));
                    GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = GetRigFromHit(Ray);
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
                    gunLocked = false;
            }
        }

        public static void PiggybackAll()
        {
            SerializePatch.OverrideSerialization = () => {
                MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                Vector3 archivePos = VRRig.LocalRig.transform.position;

                foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                {
                    VRRig.LocalRig.transform.position = GetVRRigFromPlayer(Player).headMesh.transform.position;
                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                VRRig.LocalRig.transform.position = archivePos;

                return false;
            };
        }

        public static void CopyMovementGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    CopyMovementPlayer(GetPlayerFromVRRig(lockTarget));
                
                if (GetGunInput(true))
                {
                    VRRig gunTarget = GetRigFromHit(Ray);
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
                    gunLocked = false;
                    VRRig.LocalRig.enabled = true;
                }
            }
        }

        public static void CopyMovementPlayer(NetPlayer player, bool fingers = true)
        {
            VRRig targetRig = GetVRRigFromPlayer(player);
            VRRig.LocalRig.enabled = false;

            VRRig.LocalRig.transform.position = targetRig.transform.position;
            VRRig.LocalRig.transform.rotation = targetRig.transform.rotation;

            VRRig.LocalRig.leftHand.rigTarget.transform.position = targetRig.leftHandTransform.position;
            VRRig.LocalRig.rightHand.rigTarget.transform.position = targetRig.rightHandTransform.position;

            VRRig.LocalRig.leftHand.rigTarget.transform.rotation = targetRig.leftHandTransform.rotation;
            VRRig.LocalRig.rightHand.rigTarget.transform.rotation = targetRig.rightHandTransform.rotation;

            if (fingers)
            {
                VRRig.LocalRig.leftIndex.calcT = targetRig.leftIndex.calcT;
                VRRig.LocalRig.leftMiddle.calcT = targetRig.leftMiddle.calcT;
                VRRig.LocalRig.leftThumb.calcT = targetRig.leftThumb.calcT;

                VRRig.LocalRig.leftIndex.LerpFinger(1f, false);
                VRRig.LocalRig.leftMiddle.LerpFinger(1f, false);
                VRRig.LocalRig.leftThumb.LerpFinger(1f, false);

                VRRig.LocalRig.rightIndex.calcT = targetRig.rightIndex.calcT;
                VRRig.LocalRig.rightMiddle.calcT = targetRig.rightMiddle.calcT;
                VRRig.LocalRig.rightThumb.calcT = targetRig.rightThumb.calcT;

                VRRig.LocalRig.rightIndex.LerpFinger(1f, false);
                VRRig.LocalRig.rightMiddle.LerpFinger(1f, false);
                VRRig.LocalRig.rightThumb.LerpFinger(1f, false);
            }

            VRRig.LocalRig.head.rigTarget.transform.rotation = targetRig.headMesh.transform.rotation;
        }

        public static void CopyMovementAll()
        {
            SerializePatch.OverrideSerialization = () => {
                MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                Vector3 archivePos = VRRig.LocalRig.transform.position;
                Quaternion archiveRot = VRRig.LocalRig.transform.rotation;

                Vector3 archivePosLeft = VRRig.LocalRig.leftHand.rigTarget.position;
                Quaternion archiveRotLeft = VRRig.LocalRig.leftHand.rigTarget.rotation;

                Vector3 archivePosRight = VRRig.LocalRig.rightHand.rigTarget.position;
                Quaternion archiveRotRight = VRRig.LocalRig.rightHand.rigTarget.rotation;

                Quaternion archiveHeadRot = VRRig.LocalRig.head.rigTarget.transform.rotation;

                foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                {
                    CopyMovementPlayer(Player, false);
                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                VRRig.LocalRig.enabled = true;

                VRRig.LocalRig.transform.position = archivePos;
                VRRig.LocalRig.transform.rotation = archiveRot;

                VRRig.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                VRRig.LocalRig.leftHand.rigTarget.rotation = archiveRotLeft;

                VRRig.LocalRig.rightHand.rigTarget.position = archivePosRight;
                VRRig.LocalRig.rightHand.rigTarget.rotation = archiveRotRight;

                VRRig.LocalRig.head.rigTarget.transform.rotation = archiveHeadRot;

                return false;
            };
        }

        public static void FollowPlayer(NetPlayer player, bool fingers = true)
        {
            VRRig targetRig = GetVRRigFromPlayer(player);
            VRRig.LocalRig.enabled = false;

            Vector3 look = targetRig.transform.position - VRRig.LocalRig.transform.position;
            look.Normalize();

            Vector3 position = VRRig.LocalRig.transform.position + look * (FlySpeed / 2f * Time.deltaTime);

            VRRig.LocalRig.transform.position = position;
            VRRig.LocalRig.transform.LookAt(targetRig.transform.position);

            VRRig.LocalRig.head.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;
            VRRig.LocalRig.leftHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * -1f;
            VRRig.LocalRig.rightHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * 1f;

            VRRig.LocalRig.leftHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;
            VRRig.LocalRig.rightHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

            FixRigHandRotation();

            if (fingers)
            {
                VRRig.LocalRig.leftIndex.calcT = 0f;
                VRRig.LocalRig.leftMiddle.calcT = 0f;
                VRRig.LocalRig.leftThumb.calcT = 0f;

                VRRig.LocalRig.leftIndex.LerpFinger(1f, false);
                VRRig.LocalRig.leftMiddle.LerpFinger(1f, false);
                VRRig.LocalRig.leftThumb.LerpFinger(1f, false);

                VRRig.LocalRig.rightIndex.calcT = 0f;
                VRRig.LocalRig.rightMiddle.calcT = 0f;
                VRRig.LocalRig.rightThumb.calcT = 0f;

                VRRig.LocalRig.rightIndex.LerpFinger(1f, false);
                VRRig.LocalRig.rightMiddle.LerpFinger(1f, false);
                VRRig.LocalRig.rightThumb.LerpFinger(1f, false);
            }
        }

        public static void FollowPlayerGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    FollowPlayer(GetPlayerFromVRRig(lockTarget));
                
                if (GetGunInput(true))
                {
                    VRRig gunTarget = GetRigFromHit(Ray);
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
                    gunLocked = false;
                    VRRig.LocalRig.enabled = true;
                }
            }
        }

        public static readonly Dictionary<VRRig, Vector3> followPositions = new Dictionary<VRRig, Vector3>();
        public static void FollowAllPlayers()
        {
            SerializePatch.OverrideSerialization = () => {
                MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                Vector3 archivePos = VRRig.LocalRig.transform.position;
                Quaternion archiveRot = VRRig.LocalRig.transform.rotation;

                Vector3 archivePosLeft = VRRig.LocalRig.leftHand.rigTarget.position;
                Quaternion archiveRotLeft = VRRig.LocalRig.leftHand.rigTarget.rotation;

                Vector3 archivePosRight = VRRig.LocalRig.rightHand.rigTarget.position;
                Quaternion archiveRotRight = VRRig.LocalRig.rightHand.rigTarget.rotation;

                Quaternion archiveHeadRot = VRRig.LocalRig.head.rigTarget.transform.rotation;

                foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    Vector3 position = followPositions.GetValueOrDefault(targetRig, archivePos);

                    Vector3 look = targetRig.transform.position - position;
                    look.Normalize();

                    position += look * (FlySpeed / 2f * Time.deltaTime);

                    followPositions.Remove(targetRig);

                    followPositions.Add(targetRig, position);

                    VRRig.LocalRig.transform.position = position;
                    VRRig.LocalRig.transform.LookAt(targetRig.transform.position);

                    VRRig.LocalRig.head.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;
                    VRRig.LocalRig.leftHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * -1f;
                    VRRig.LocalRig.rightHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * 1f;

                    VRRig.LocalRig.leftHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;
                    VRRig.LocalRig.rightHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

                    FixRigHandRotation();

                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                VRRig.LocalRig.transform.position = archivePos;
                VRRig.LocalRig.transform.rotation = archiveRot;

                VRRig.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                VRRig.LocalRig.leftHand.rigTarget.rotation = archiveRotLeft;

                VRRig.LocalRig.rightHand.rigTarget.position = archivePosRight;
                VRRig.LocalRig.rightHand.rigTarget.rotation = archiveRotRight;

                VRRig.LocalRig.head.rigTarget.transform.rotation = archiveHeadRot;

                return false;
            };
        }

        public static void OrbitPlayerGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    VRRig.LocalRig.enabled = false;

                    VRRig.LocalRig.transform.position = lockTarget.transform.position + new Vector3(Mathf.Cos(Time.frameCount / 20f), 0.5f, Mathf.Sin(Time.frameCount / 20f));
                    VRRig.LocalRig.transform.LookAt(lockTarget.transform.position);

                    VRRig.LocalRig.head.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;
                    VRRig.LocalRig.leftHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * -1f;
                    VRRig.LocalRig.rightHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * 1f;

                    VRRig.LocalRig.leftHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;
                    VRRig.LocalRig.rightHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

                    FixRigHandRotation();

                    VRRig.LocalRig.leftIndex.calcT = 0f;
                    VRRig.LocalRig.leftMiddle.calcT = 0f;
                    VRRig.LocalRig.leftThumb.calcT = 0f;

                    VRRig.LocalRig.leftIndex.LerpFinger(1f, false);
                    VRRig.LocalRig.leftMiddle.LerpFinger(1f, false);
                    VRRig.LocalRig.leftThumb.LerpFinger(1f, false);

                    VRRig.LocalRig.rightIndex.calcT = 0f;
                    VRRig.LocalRig.rightMiddle.calcT = 0f;
                    VRRig.LocalRig.rightThumb.calcT = 0f;

                    VRRig.LocalRig.rightIndex.LerpFinger(1f, false);
                    VRRig.LocalRig.rightMiddle.LerpFinger(1f, false);
                    VRRig.LocalRig.rightThumb.LerpFinger(1f, false);
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = GetRigFromHit(Ray);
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
                    gunLocked = false;
                    VRRig.LocalRig.enabled = true;
                }
            }
        }

        public static void OrbitAllPlayers()
        {
            SerializePatch.OverrideSerialization = () => {
                MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                Vector3 archivePos = VRRig.LocalRig.transform.position;
                Quaternion archiveRot = VRRig.LocalRig.transform.rotation;

                Vector3 archivePosLeft = VRRig.LocalRig.leftHand.rigTarget.position;
                Quaternion archiveRotLeft = VRRig.LocalRig.leftHand.rigTarget.rotation;

                Vector3 archivePosRight = VRRig.LocalRig.rightHand.rigTarget.position;
                Quaternion archiveRotRight = VRRig.LocalRig.rightHand.rigTarget.rotation;

                Quaternion archiveHeadRot = VRRig.LocalRig.head.rigTarget.transform.rotation;

                foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    VRRig.LocalRig.transform.position = targetRig.transform.position + new Vector3(Mathf.Cos(Time.frameCount / 20f), 0.5f, Mathf.Sin(Time.frameCount / 20f));
                    VRRig.LocalRig.transform.LookAt(targetRig.transform.position);

                    VRRig.LocalRig.head.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;
                    VRRig.LocalRig.leftHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * -1f;
                    VRRig.LocalRig.rightHand.rigTarget.transform.position = VRRig.LocalRig.transform.position + VRRig.LocalRig.transform.right * 1f;

                    VRRig.LocalRig.leftHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;
                    VRRig.LocalRig.rightHand.rigTarget.transform.rotation = VRRig.LocalRig.transform.rotation;

                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                VRRig.LocalRig.transform.position = archivePos;
                VRRig.LocalRig.transform.rotation = archiveRot;

                VRRig.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                VRRig.LocalRig.leftHand.rigTarget.rotation = archiveRotLeft;

                VRRig.LocalRig.rightHand.rigTarget.position = archivePosRight;
                VRRig.LocalRig.rightHand.rigTarget.rotation = archiveRotRight;

                VRRig.LocalRig.head.rigTarget.transform.rotation = archiveHeadRot;

                return false;
            };
        }

        public static void JumpscareGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    VRRig.LocalRig.enabled = false;

                    VRRig.LocalRig.transform.position = lockTarget.headMesh.transform.position + lockTarget.headMesh.transform.forward * Random.Range(0.1f, 0.5f);
                    VRRig.LocalRig.head.rigTarget.transform.LookAt(lockTarget.headMesh.transform.position);
                    Quaternion dirLook = VRRig.LocalRig.head.rigTarget.transform.rotation;

                    VRRig.LocalRig.transform.rotation = dirLook;

                    VRRig.LocalRig.leftHand.rigTarget.transform.position = lockTarget.headMesh.transform.position + lockTarget.headMesh.transform.right * 0.2f;
                    VRRig.LocalRig.rightHand.rigTarget.transform.position = lockTarget.headMesh.transform.position + lockTarget.headMesh.transform.right * -0.2f;

                    VRRig.LocalRig.head.rigTarget.transform.rotation = dirLook;

                    VRRig.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(VRRig.LocalRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                    VRRig.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(VRRig.LocalRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                    FixRigHandRotation();

                    VRRig.LocalRig.leftIndex.calcT = 0f;
                    VRRig.LocalRig.leftMiddle.calcT = 0f;
                    VRRig.LocalRig.leftThumb.calcT = 0f;

                    VRRig.LocalRig.leftIndex.LerpFinger(1f, false);
                    VRRig.LocalRig.leftMiddle.LerpFinger(1f, false);
                    VRRig.LocalRig.leftThumb.LerpFinger(1f, false);

                    VRRig.LocalRig.rightIndex.calcT = 0f;
                    VRRig.LocalRig.rightMiddle.calcT = 0f;
                    VRRig.LocalRig.rightThumb.calcT = 0f;

                    VRRig.LocalRig.rightIndex.LerpFinger(1f, false);
                    VRRig.LocalRig.rightMiddle.LerpFinger(1f, false);
                    VRRig.LocalRig.rightThumb.LerpFinger(1f, false);
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = GetRigFromHit(Ray);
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
                    gunLocked = false;
                    VRRig.LocalRig.enabled = true;
                }
            }
        }

        public static void JumpscareAll()
        {
            SerializePatch.OverrideSerialization = () => {
                MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                Vector3 archivePos = VRRig.LocalRig.transform.position;
                Quaternion archiveRot = VRRig.LocalRig.transform.rotation;

                Vector3 archivePosLeft = VRRig.LocalRig.leftHand.rigTarget.position;
                Quaternion archiveRotLeft = VRRig.LocalRig.leftHand.rigTarget.rotation;

                Vector3 archivePosRight = VRRig.LocalRig.rightHand.rigTarget.position;
                Quaternion archiveRotRight = VRRig.LocalRig.rightHand.rigTarget.rotation;

                Quaternion archiveHeadRot = VRRig.LocalRig.head.rigTarget.transform.rotation;

                foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    VRRig.LocalRig.transform.position = targetRig.headMesh.transform.position + targetRig.headMesh.transform.forward * Random.Range(0.1f, 0.5f);
                    VRRig.LocalRig.head.rigTarget.transform.LookAt(targetRig.headMesh.transform.position);
                    Quaternion dirLook = VRRig.LocalRig.head.rigTarget.transform.rotation;

                    VRRig.LocalRig.transform.rotation = dirLook;

                    VRRig.LocalRig.leftHand.rigTarget.transform.position = targetRig.headMesh.transform.position + targetRig.headMesh.transform.right * 0.2f;
                    VRRig.LocalRig.rightHand.rigTarget.transform.position = targetRig.headMesh.transform.position + targetRig.headMesh.transform.right * -0.2f;

                    VRRig.LocalRig.head.rigTarget.transform.rotation = dirLook;

                    VRRig.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(VRRig.LocalRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                    VRRig.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(VRRig.LocalRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                VRRig.LocalRig.transform.position = archivePos;
                VRRig.LocalRig.transform.rotation = archiveRot;

                VRRig.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                VRRig.LocalRig.leftHand.rigTarget.rotation = archiveRotLeft;

                VRRig.LocalRig.rightHand.rigTarget.position = archivePosRight;
                VRRig.LocalRig.rightHand.rigTarget.rotation = archiveRotRight;

                VRRig.LocalRig.head.rigTarget.transform.rotation = archiveHeadRot;

                return false;
            };
        }

        private static bool annoyPlayerGunFailureLogged;
        private static bool intercourseGunFailureLogged;

        private static bool CanRunTargetedGun()
        {
            return VRRig.LocalRig != null
                && VRRig.LocalRig.head != null
                && VRRig.LocalRig.head.rigTarget != null
                && VRRig.LocalRig.leftHand != null
                && VRRig.LocalRig.leftHand.rigTarget != null
                && VRRig.LocalRig.rightHand != null
                && VRRig.LocalRig.rightHand.rigTarget != null
                && VRRig.LocalRig.leftIndex != null
                && VRRig.LocalRig.leftMiddle != null
                && VRRig.LocalRig.leftThumb != null
                && VRRig.LocalRig.rightIndex != null
                && VRRig.LocalRig.rightMiddle != null
                && VRRig.LocalRig.rightThumb != null
                && GorillaTagger.Instance != null
                && PhotonNetwork.InRoom;
        }

        private static void DisableBrokenTargetedGun(string buttonName, ref bool failureLogged, Exception exception)
        {
            if (!failureLogged)
            {
                failureLogged = true;
                LogManager.LogError(buttonName + " disabled because the current Gorilla Tag rig is incompatible: " + exception.Message);
            }

            gunLocked = false;
            lockTarget = null;
            if (VRRig.LocalRig != null)
                VRRig.LocalRig.enabled = true;

            ButtonInfo button = Buttons.GetIndex(buttonName);
            if (button != null)
                button.enabled = false;
        }

        public static void AnnoyPlayerGun()
        {
            if (!CanRunTargetedGun())
            {
                gunLocked = false;
                lockTarget = null;
                return;
            }

            try
            {
                if (!GetGunInput(false))
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        VRRig.LocalRig.enabled = true;
                    }

                    return;
                }

                var gunData = RenderGun();
                RaycastHit ray = gunData.Ray;

                if (gunLocked && (lockTarget == null || lockTarget.IsLocal()))
                {
                    gunLocked = false;
                    lockTarget = null;
                    VRRig.LocalRig.enabled = true;
                }

                if (gunLocked && lockTarget != null)
                {
                    VRRig.LocalRig.enabled = false;

                    Vector3 position = lockTarget.transform.position + RandomVector3();
                    VRRig.LocalRig.transform.position = position;
                    VRRig.LocalRig.transform.LookAt(lockTarget.transform.position);
                    VRRig.LocalRig.head.rigTarget.transform.rotation = RandomQuaternion();
                    VRRig.LocalRig.leftHand.rigTarget.transform.position = lockTarget.transform.position + RandomVector3();
                    VRRig.LocalRig.rightHand.rigTarget.transform.position = lockTarget.transform.position + RandomVector3();
                    VRRig.LocalRig.leftHand.rigTarget.transform.rotation = RandomQuaternion();
                    VRRig.LocalRig.rightHand.rigTarget.transform.rotation = RandomQuaternion();

                    VRRig.LocalRig.leftIndex.calcT = 0f;
                    VRRig.LocalRig.leftMiddle.calcT = 0f;
                    VRRig.LocalRig.leftThumb.calcT = 0f;
                    VRRig.LocalRig.leftIndex.LerpFinger(1f, false);
                    VRRig.LocalRig.leftMiddle.LerpFinger(1f, false);
                    VRRig.LocalRig.leftThumb.LerpFinger(1f, false);

                    VRRig.LocalRig.rightIndex.calcT = 0f;
                    VRRig.LocalRig.rightMiddle.calcT = 0f;
                    VRRig.LocalRig.rightThumb.calcT = 0f;
                    VRRig.LocalRig.rightIndex.LerpFinger(1f, false);
                    VRRig.LocalRig.rightMiddle.LerpFinger(1f, false);
                    VRRig.LocalRig.rightThumb.LerpFinger(1f, false);

                    Sound.SoundSpam(337, true);
                }

                if (GetGunInput(true) && ray.collider != null)
                {
                    VRRig gunTarget = GetRigFromHit(ray);
                    if (gunTarget != null && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }
            catch (Exception exception)
            {
                DisableBrokenTargetedGun("Annoy Player Gun", ref annoyPlayerGunFailureLogged, exception);
            }
        }

        public static void AnnoyAllPlayers()
        {
            SerializePatch.OverrideSerialization = () => {
                MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                Vector3 archivePos = VRRig.LocalRig.transform.position;
                Quaternion archiveRot = VRRig.LocalRig.transform.rotation;

                Vector3 archivePosLeft = VRRig.LocalRig.leftHand.rigTarget.position;
                Quaternion archiveRotLeft = VRRig.LocalRig.leftHand.rigTarget.rotation;

                Vector3 archivePosRight = VRRig.LocalRig.rightHand.rigTarget.position;
                Quaternion archiveRotRight = VRRig.LocalRig.rightHand.rigTarget.rotation;

                Quaternion archiveHeadRot = VRRig.LocalRig.head.rigTarget.transform.rotation;

                foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    Vector3 position = targetRig.transform.position + RandomVector3();

                    VRRig.LocalRig.transform.position = position;
                    VRRig.LocalRig.transform.LookAt(targetRig.transform.position);

                    VRRig.LocalRig.head.rigTarget.transform.rotation = RandomQuaternion();
                    VRRig.LocalRig.leftHand.rigTarget.transform.position = targetRig.transform.position + RandomVector3();
                    VRRig.LocalRig.rightHand.rigTarget.transform.position = targetRig.transform.position + RandomVector3();

                    VRRig.LocalRig.leftHand.rigTarget.transform.rotation = RandomQuaternion();
                    VRRig.LocalRig.rightHand.rigTarget.transform.rotation = RandomQuaternion();

                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                VRRig.LocalRig.transform.position = archivePos;
                VRRig.LocalRig.transform.rotation = archiveRot;

                VRRig.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                VRRig.LocalRig.leftHand.rigTarget.rotation = archiveRotLeft;

                VRRig.LocalRig.rightHand.rigTarget.position = archivePosRight;
                VRRig.LocalRig.rightHand.rigTarget.rotation = archiveRotRight;

                VRRig.LocalRig.head.rigTarget.transform.rotation = archiveHeadRot;

                return false;
            };
        }

        public static void ConfusePlayerGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    VRRig.LocalRig.enabled = false;
                    VRRig.LocalRig.transform.position = lockTarget.transform.position - new Vector3(0f, 2f, 0f);

                    if (Time.time > Fun.splashDel)
                    {
                        GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlaySplashEffect", GetPlayerFromVRRig(lockTarget), lockTarget.transform.position + RandomVector3(0.5f), RandomQuaternion(), 4f, 100f, true, false);
                        RPCProtection();
                        Fun.splashDel = Time.time + 0.1f;
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = GetRigFromHit(Ray);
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
                    gunLocked = false;
                    VRRig.LocalRig.enabled = true;
                }
            }
        }

        public static void ConfuseAllPlayers()
        {
            SerializePatch.OverrideSerialization = () => {
                MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                Vector3 archivePos = VRRig.LocalRig.transform.position;

                foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    VRRig.LocalRig.transform.position = targetRig.transform.position - Vector3.up * 2f;
                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                VRRig.LocalRig.transform.position = archivePos;

                return false;
            };
        }

        public static void ConfuseAllPlayersSplash()
        {
            if (Time.time > Fun.splashDel)
            {
                Fun.splashDel = Time.time + 0.05f;
                VRRig rig = GetRandomVRRig(false);
                GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlaySplashEffect", GetPlayerFromVRRig(rig), rig.transform.position + RandomVector3(0.5f), RandomQuaternion(), 4f, 100f, true, false);
            }
        }

        public static bool tinnitusSelf;

        public static int targetHz = 6000;
        public static void ChangeTinnitusHz(bool positive = true)
        {
            if (positive)
                targetHz += 500;
            else
                targetHz -= 500;

            if (targetHz > 7500)
                targetHz = 4000;
            if (targetHz < 4000)
                targetHz = 7500;

            tinnitus = null;

            Buttons.GetIndex("Change Tinnitus Hertz").overlapText = "Change Tinnitus Hertz <color=grey>[</color><color=green>" + targetHz + "</color><color=grey>]</color>";
        }
        public static AudioClip CreateTinnitusSound()
        {
            int sampleRate = 48000;
            int samples = (int)(sampleRate * 180f);
            AudioClip clip = AudioClip.Create("Tinnitus", samples, 1, sampleRate, false);

            float[] data = new float[samples];
            int samplesPerWave = sampleRate / targetHz;

            for (int i = 0; i < samples; i++)
            {
                data[i] = (i % samplesPerWave) < (samplesPerWave / 2) ? 1f : -1f;
            }

            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip tinnitus;
        public static void TinnitusGun()
        {

            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true))
                {
                    VRRig gunTarget = GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && !gunLocked)
                    {
                        if (!PhotonNetwork.InRoom) return;
                        gunLocked = true;
                        lockTarget = gunTarget;

                        if (tinnitus == null)
                            tinnitus = CreateTinnitusSound();
                        Soundboard.PlayAudio(tinnitus);
                        
                        GorillaTagger.Instance.myRecorder.DebugEchoMode = tinnitusSelf;

                        SerializePatch.OverrideSerialization = () =>
                        {
                            NetPlayer target = GetPlayerFromVRRig(lockTarget);
                            MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                            Vector3 positionArchive = VRRig.LocalRig.transform.position;
                            VRRig.LocalRig.transform.position = lockTarget.transform.position - (lockTarget.headMesh.transform.forward * 0.2f);
                            SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { target.ActorNumber } });

                            VRRig.LocalRig.transform.position = new Vector3(Random.Range(-99999f, 99999f), 99999f, Random.Range(-99999f, 99999f));
                            SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = PhotonNetwork.PlayerList.Where(plr => plr.ActorNumber != target.ActorNumber).Select(plr => plr.ActorNumber).ToArray() });

                            RPCProtection();
                            VRRig.LocalRig.transform.position = positionArchive;

                            return false;
                        };
                    }
                }
            }
            else
            {
                if (gunLocked)
                {
                    gunLocked = false;
                    Soundboard.FixMicrophone();
                    SerializePatch.OverrideSerialization = null;
                }
            }
        }

        public static void TinnitusAll()
        {
            if (!PhotonNetwork.InRoom) return;
            if (tinnitus == null)
                tinnitus = CreateTinnitusSound();
            Soundboard.PlayAudio(tinnitus);
            GorillaTagger.Instance.myRecorder.DebugEchoMode = tinnitusSelf;

            SerializePatch.OverrideSerialization = () => {
                MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                Vector3 archivePos = VRRig.LocalRig.transform.position;

                foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    VRRig.LocalRig.transform.position = targetRig.transform.position - (targetRig.headMesh.transform.forward * 0.2f);
                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                VRRig.LocalRig.transform.position = archivePos;

                return false;
            };
        }

        public static void DisableTinnitus()
        {
            SerializePatch.OverrideSerialization = null;
            Soundboard.FixMicrophone();
        }

        private static float hoverboardSpawnDelay;
        private static float soundSpamDelay;
        public static void OverstimulateGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > Fun.splashDel)
                    {
                        GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlaySplashEffect", GetPlayerFromVRRig(lockTarget), lockTarget.headMesh.transform.TransformPoint(Vector3.forward * 0.2f), RandomQuaternion(), 4f, 100f, true, false);
                        Fun.splashDel = Time.time + 0.1f;
                    }

                    if (Random.Range(0f, 1f) > 0.5f)
                    {
                        if (Time.time > soundSpamDelay)
                        {
                            soundSpamDelay = Time.time + 0.1f;
                            GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", lockTarget.GetPhotonPlayer(), Random.Range(336, 338), false, 999999f);
                        }
                    }
                    else
                    {
                        if (Time.time > soundSpamDelay)
                        {
                            int[] sounds = {
                                Random.Range(40,54),
                                Random.Range(214,221)
                            };

                            soundSpamDelay = Time.time + 0.1f;
                            GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", lockTarget.GetPhotonPlayer(), sounds[Random.Range(0, 1)], false, 999999f);
                        }
                    }

                    if (Time.time > hoverboardSpawnDelay)
                    {
                        hoverboardSpawnDelay = Time.time + 0.25f;

                        FreeHoverboardManager.DataPerPlayer orCreatePlayerData = FreeHoverboardManager.instance.GetOrCreatePlayerData(NetworkSystem.Instance.LocalPlayer.ActorNumber);
                        int boardIndex = orCreatePlayerData.board0.gameObject.activeSelf ? ((!orCreatePlayerData.board1.gameObject.activeSelf) ? 1 : (1 - FreeHoverboardManager.instance.localPlayerLastSpawnedBoardIndex)) : 0;

                        FreeHoverboardManager.instance.photonView.RPC("DropBoard_RPC", lockTarget.GetPhotonPlayer(), boardIndex == 1, 
                            BitPackUtils.PackWorldPosForNetwork(lockTarget.headMesh.transform.TransformPoint(Vector3.forward * 0.2f)), 
                            BitPackUtils.PackQuaternionForNetwork(RandomQuaternion()), 
                            BitPackUtils.PackWorldPosForNetwork(RandomVector3(3)), BitPackUtils.PackWorldPosForNetwork(RandomVector3(3)),
                            BitPackUtils.PackColorForNetwork(RandomColor()));

                        FreeHoverboardManager.instance.localPlayerLastSpawnedBoardIndex = boardIndex;
                    }

                    RPCProtection();
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && !gunLocked)
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;

                        SerializePatch.OverrideSerialization = () =>
                        {
                            NetPlayer target = GetPlayerFromVRRig(lockTarget);
                            MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                            Vector3 positionArchive = VRRig.LocalRig.transform.position;
                            VRRig.LocalRig.transform.position = lockTarget.transform.position + RandomVector3();
                            SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { target.ActorNumber } });

                            RPCProtection();
                            VRRig.LocalRig.transform.position = positionArchive;
                            SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = PhotonNetwork.PlayerList.Where(plr => plr.ActorNumber != target.ActorNumber).Select(plr => plr.ActorNumber).ToArray() });

                            return false;
                        };
                    }
                }
            }
            else
            {
                if (gunLocked)
                {
                    gunLocked = false;
                    SerializePatch.OverrideSerialization = null;
                }
            }
        }

        public static void OverstimulateAll()
        {
            SerializePatch.OverrideSerialization ??= () => {
                MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });
                Vector3 archivePos = VRRig.LocalRig.transform.position;
                foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);
                    VRRig.LocalRig.transform.position = targetRig.transform.position + RandomVector3();
                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }
                RPCProtection();
                VRRig.LocalRig.transform.position = archivePos;
                return false;
            };

            VRRig randomRig = GetRandomVRRig(false);

            if (Time.time > Fun.splashDel)
            {
                GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlaySplashEffect", GetPlayerFromVRRig(randomRig), randomRig.headMesh.transform.TransformPoint(Vector3.forward * 0.2f), RandomQuaternion(), 4f, 100f, true, false);
                Fun.splashDel = Time.time + 0.1f;
            }

            if (Random.Range(0f, 1f) > 0.5f)
            {
                if (Time.time > soundSpamDelay)
                {
                    soundSpamDelay = Time.time + 0.1f;
                    GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", randomRig.GetPhotonPlayer(), Random.Range(336, 338), false, 999999f);
                }
            }
            else
            {
                if (Time.time > soundSpamDelay)
                {
                    int[] sounds = {
                        Random.Range(40,54),
                        Random.Range(214,221)
                    };

                    soundSpamDelay = Time.time + 0.1f;
                    GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", randomRig.GetPhotonPlayer(), sounds[Random.Range(0, 1)], false, 999999f);
                }
            }

            if (Time.time > hoverboardSpawnDelay)
            {
                hoverboardSpawnDelay = Time.time + 0.25f;

                FreeHoverboardManager.DataPerPlayer orCreatePlayerData = FreeHoverboardManager.instance.GetOrCreatePlayerData(NetworkSystem.Instance.LocalPlayer.ActorNumber);
                int boardIndex = orCreatePlayerData.board0.gameObject.activeSelf ? ((!orCreatePlayerData.board1.gameObject.activeSelf) ? 1 : (1 - FreeHoverboardManager.instance.localPlayerLastSpawnedBoardIndex)) : 0;

                FreeHoverboardManager.instance.photonView.RPC("DropBoard_RPC", randomRig.GetPhotonPlayer(), boardIndex == 1,
                    BitPackUtils.PackWorldPosForNetwork(randomRig.headMesh.transform.TransformPoint(Vector3.forward * 0.2f)),
                    BitPackUtils.PackQuaternionForNetwork(RandomQuaternion()),
                    BitPackUtils.PackWorldPosForNetwork(RandomVector3(3)), BitPackUtils.PackWorldPosForNetwork(RandomVector3(3)),
                    BitPackUtils.PackColorForNetwork(RandomColor()));

                FreeHoverboardManager.instance.localPlayerLastSpawnedBoardIndex = boardIndex;
            }
        }

        public static void ShutdownHeadsetGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    Fun.HoverboardScreenTarget(lockTarget, Color.black);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;

                        Soundboard.PlayAudio(LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Fun/shutdown.ogg", "Audio/Mods/Fun/shutdown.ogg"));
                    }
                }
            }
            else
            {
                if (gunLocked)
                {
                    gunLocked = false;
                    VRRig.LocalRig.enabled = true;
                }
            }
        }

        public static void ShutdownHeadsetAll() =>
            Fun.HoverboardScreenAll(Color.black);

        public static void SchizophrenicGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true))
                {
                    VRRig gunTarget = GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && !gunLocked)
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;

                        SerializePatch.OverrideSerialization = () => 
                        {
                            NetPlayer target = GetPlayerFromVRRig(lockTarget);
                            MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                            Vector3 positionArchive = VRRig.LocalRig.transform.position;
                            SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = PhotonNetwork.PlayerList.Where(plr => plr.ActorNumber != target.ActorNumber).Select(plr => plr.ActorNumber).ToArray() });

                            VRRig.LocalRig.transform.position = new Vector3(Random.Range(-99999f, 99999f), 99999f, Random.Range(-99999f, 99999f));
                            SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { target.ActorNumber } });

                            RPCProtection();
                            VRRig.LocalRig.transform.position = positionArchive;

                            return false;
                        };
                    }
                }
            }
            else
            {
                if (gunLocked)
                {
                    gunLocked = false;
                    SerializePatch.OverrideSerialization = null;
                }
            }
        }

        public static void ReverseSchizoGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true))
                {
                    VRRig gunTarget = GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && !gunLocked)
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;

                        SerializePatch.OverrideSerialization = () =>
                        {
                            NetPlayer target = GetPlayerFromVRRig(lockTarget);
                            MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                            Vector3 positionArchive = VRRig.LocalRig.transform.position;
                            SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { target.ActorNumber } });

                            VRRig.LocalRig.transform.position = new Vector3(Random.Range(-99999f, 99999f), 99999f, Random.Range(-99999f, 99999f));
                            SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = PhotonNetwork.PlayerList.Where(plr => plr.ActorNumber != target.ActorNumber).Select(plr => plr.ActorNumber).ToArray() });

                            RPCProtection();
                            VRRig.LocalRig.transform.position = positionArchive;

                            return false;
                        };
                    }
                }
            }
            else
            {
                if (gunLocked)
                {
                    gunLocked = false;
                    SerializePatch.OverrideSerialization = null;
                }
            }
        }

        public static void IntercourseGun()
        {
            if (!CanRunTargetedGun())
            {
                gunLocked = false;
                lockTarget = null;
                return;
            }

            try
            {
                if (GetGunInput(false))
                {
                    var gunData = RenderGun();
                    RaycastHit ray = gunData.Ray;

                    if (gunLocked && (lockTarget == null || lockTarget.IsLocal()))
                    {
                        gunLocked = false;
                        lockTarget = null;
                        VRRig.LocalRig.enabled = true;
                    }

                    if (gunLocked && lockTarget != null)
                    {
                        VRRig.LocalRig.enabled = false;

                        if (!Buttons.GetIndex("Reverse Intercourse").enabled)
                        {
                            VRRig.LocalRig.transform.position = lockTarget.transform.position + lockTarget.transform.forward * -(0.2f + Mathf.Sin(Time.frameCount / 8f) * 0.1f);
                            VRRig.LocalRig.transform.rotation = lockTarget.transform.rotation;
                            VRRig.LocalRig.leftHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * -0.2f + lockTarget.transform.up * -0.4f;
                            VRRig.LocalRig.rightHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * 0.2f + lockTarget.transform.up * -0.4f;
                            VRRig.LocalRig.leftHand.rigTarget.transform.rotation = lockTarget.transform.rotation;
                            VRRig.LocalRig.rightHand.rigTarget.transform.rotation = lockTarget.transform.rotation;
                        }
                        else
                        {
                            VRRig.LocalRig.transform.position = lockTarget.transform.position + lockTarget.transform.forward * (0.2f + Mathf.Sin(Time.frameCount / 8f) * 0.1f);
                            VRRig.LocalRig.transform.rotation = lockTarget.transform.rotation;
                            VRRig.LocalRig.leftHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * -0.2f + lockTarget.transform.up * -0.4f;
                            VRRig.LocalRig.rightHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * 0.2f + lockTarget.transform.up * -0.4f;
                            VRRig.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                            VRRig.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                            VRRig.LocalRig.head.rigTarget.transform.rotation = lockTarget.transform.rotation;
                        }

                        FixRigHandRotation();
                        IntercourseNoises();

                        VRRig.LocalRig.leftIndex.calcT = 0f;
                        VRRig.LocalRig.leftMiddle.calcT = 0f;
                        VRRig.LocalRig.leftThumb.calcT = 0f;
                        VRRig.LocalRig.leftIndex.LerpFinger(1f, false);
                        VRRig.LocalRig.leftMiddle.LerpFinger(1f, false);
                        VRRig.LocalRig.leftThumb.LerpFinger(1f, false);
                        VRRig.LocalRig.rightIndex.calcT = 0f;
                        VRRig.LocalRig.rightMiddle.calcT = 0f;
                        VRRig.LocalRig.rightThumb.calcT = 0f;
                        VRRig.LocalRig.rightIndex.LerpFinger(1f, false);
                        VRRig.LocalRig.rightMiddle.LerpFinger(1f, false);
                        VRRig.LocalRig.rightThumb.LerpFinger(1f, false);
                        VRRig.LocalRig.head.rigTarget.transform.rotation = lockTarget.transform.rotation;
                    }

                    if (GetGunInput(true) && ray.collider != null)
                    {
                        VRRig gunTarget = GetRigFromHit(ray);
                        if (gunTarget != null && !gunTarget.IsLocal())
                        {
                            gunLocked = true;
                            lockTarget = gunTarget;
                        }
                    }
                }
                else if (gunLocked)
                {
                    gunLocked = false;
                    lockTarget = null;
                    VRRig.LocalRig.enabled = true;
                }
            }
            catch (Exception exception)
            {
                DisableBrokenTargetedGun("Intercourse Gun", ref intercourseGunFailureLogged, exception);
            }
        }

        public static void IntercourseNoises()
        {
            if (Time.frameCount % 45 == 0)
            {
                if (PhotonNetwork.InRoom)
                {
                    GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", RpcTarget.All, 64, true, 999999f);

                    if (Buttons.GetIndex("Splash Intercourse")?.enabled == true)
                        Fun.BetaWaterSplash(VRRig.LocalRig.transform.position, VRRig.LocalRig.transform.rotation, 4f, 100f, true, false);

                    RPCProtection();
                }
                else
                    VRRig.LocalRig.PlayHandTapLocal(64, true, 999999f);
            }
        }

        public static void IntercourseAll()
        {
            SerializePatch.OverrideSerialization = () => {
                MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                Vector3 archivePos = VRRig.LocalRig.transform.position;
                Quaternion archiveRot = VRRig.LocalRig.transform.rotation;

                Vector3 archivePosLeft = VRRig.LocalRig.leftHand.rigTarget.position;
                Quaternion archiveRotLeft = VRRig.LocalRig.leftHand.rigTarget.rotation;

                Vector3 archivePosRight = VRRig.LocalRig.rightHand.rigTarget.position;
                Quaternion archiveRotRight = VRRig.LocalRig.rightHand.rigTarget.rotation;

                Quaternion archiveHeadRot = VRRig.LocalRig.head.rigTarget.transform.rotation;

                foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    if (!Buttons.GetIndex("Reverse Intercourse").enabled)
                    {
                        VRRig.LocalRig.transform.position = targetRig.transform.position + targetRig.transform.forward * -(0.2f + Mathf.Sin(Time.frameCount / 8f) * 0.1f);
                        VRRig.LocalRig.transform.rotation = targetRig.transform.rotation;

                        VRRig.LocalRig.leftHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * -0.2f + targetRig.transform.up * -0.4f;
                        VRRig.LocalRig.rightHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * 0.2f + targetRig.transform.up * -0.4f;

                        VRRig.LocalRig.leftHand.rigTarget.transform.rotation = targetRig.transform.rotation;
                        VRRig.LocalRig.rightHand.rigTarget.transform.rotation = targetRig.transform.rotation;
                    }
                    else
                    {
                        VRRig.LocalRig.transform.position = targetRig.transform.position + targetRig.transform.forward * (0.2f + Mathf.Sin(Time.frameCount / 8f) * 0.1f);
                        VRRig.LocalRig.transform.rotation = targetRig.transform.rotation;

                        VRRig.LocalRig.leftHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * -0.2f + targetRig.transform.up * -0.4f;
                        VRRig.LocalRig.rightHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * 0.2f + targetRig.transform.up * -0.4f;

                        VRRig.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                        VRRig.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        VRRig.LocalRig.head.rigTarget.transform.rotation = targetRig.transform.rotation;
                    }

                    FixRigHandRotation();

                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                VRRig.LocalRig.transform.position = archivePos;
                VRRig.LocalRig.transform.rotation = archiveRot;

                VRRig.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                VRRig.LocalRig.leftHand.rigTarget.rotation = archiveRotLeft;

                VRRig.LocalRig.rightHand.rigTarget.position = archivePosRight;
                VRRig.LocalRig.rightHand.rigTarget.rotation = archiveRotRight;

                VRRig.LocalRig.head.rigTarget.transform.rotation = archiveHeadRot;

                return false;
            };
        }

        public static void HeadGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    VRRig.LocalRig.enabled = false;

                    if (!Buttons.GetIndex("Reverse Intercourse").enabled)
                    {
                        VRRig.LocalRig.transform.position = lockTarget.transform.position + lockTarget.transform.forward * (0.2f + Mathf.Sin(Time.frameCount / 8f) * 0.1f) + lockTarget.transform.up * -0.4f;
                        VRRig.LocalRig.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        VRRig.LocalRig.leftHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * 0.2f + lockTarget.transform.up * -0.4f;
                        VRRig.LocalRig.rightHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * -0.2f + lockTarget.transform.up * -0.4f;

                        VRRig.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                        VRRig.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        VRRig.LocalRig.head.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                    }
                    else
                    {
                        VRRig.LocalRig.transform.position = lockTarget.transform.position + lockTarget.transform.forward * (0.2f + Mathf.Sin(Time.frameCount / 8f) * 0.1f) + lockTarget.transform.up * 0.4f;
                        VRRig.LocalRig.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        VRRig.LocalRig.leftHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * 0.2f + lockTarget.transform.up * 0.4f;
                        VRRig.LocalRig.rightHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * -0.2f + lockTarget.transform.up * 0.4f;

                        VRRig.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                        VRRig.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        VRRig.LocalRig.head.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                    }

                    VRRig.LocalRig.leftIndex.calcT = 0f;
                    VRRig.LocalRig.leftMiddle.calcT = 0f;
                    VRRig.LocalRig.leftThumb.calcT = 0f;

                    VRRig.LocalRig.leftIndex.LerpFinger(1f, false);
                    VRRig.LocalRig.leftMiddle.LerpFinger(1f, false);
                    VRRig.LocalRig.leftThumb.LerpFinger(1f, false);

                    VRRig.LocalRig.rightIndex.calcT = 0f;
                    VRRig.LocalRig.rightMiddle.calcT = 0f;
                    VRRig.LocalRig.rightThumb.calcT = 0f;

                    VRRig.LocalRig.rightIndex.LerpFinger(1f, false);
                    VRRig.LocalRig.rightMiddle.LerpFinger(1f, false);
                    VRRig.LocalRig.rightThumb.LerpFinger(1f, false);

                    FixRigHandRotation();
                    IntercourseNoises();
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = GetRigFromHit(Ray);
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
                    gunLocked = false;
                    VRRig.LocalRig.enabled = true;
                }
            }
        }

        public static void HeadAll()
        {
            SerializePatch.OverrideSerialization = () => {
                MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                Vector3 archivePos = VRRig.LocalRig.transform.position;
                Quaternion archiveRot = VRRig.LocalRig.transform.rotation;

                Vector3 archivePosLeft = VRRig.LocalRig.leftHand.rigTarget.position;
                Quaternion archiveRotLeft = VRRig.LocalRig.leftHand.rigTarget.rotation;

                Vector3 archivePosRight = VRRig.LocalRig.rightHand.rigTarget.position;
                Quaternion archiveRotRight = VRRig.LocalRig.rightHand.rigTarget.rotation;

                Quaternion archiveHeadRot = VRRig.LocalRig.head.rigTarget.transform.rotation;

                foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    if (!Buttons.GetIndex("Reverse Intercourse").enabled)
                    {
                        VRRig.LocalRig.transform.position = targetRig.transform.position + targetRig.transform.forward * (0.2f + Mathf.Sin(Time.frameCount / 8f) * 0.1f) + targetRig.transform.up * -0.4f;
                        VRRig.LocalRig.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        VRRig.LocalRig.leftHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * 0.2f + targetRig.transform.up * -0.4f;
                        VRRig.LocalRig.rightHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * -0.2f + targetRig.transform.up * -0.4f;

                        VRRig.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                        VRRig.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        VRRig.LocalRig.head.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                    }
                    else
                    {
                        VRRig.LocalRig.transform.position = targetRig.transform.position + targetRig.transform.forward * (0.2f + Mathf.Sin(Time.frameCount / 8f) * 0.1f) + targetRig.transform.up * 0.4f;
                        VRRig.LocalRig.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        VRRig.LocalRig.leftHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * 0.2f + targetRig.transform.up * 0.4f;
                        VRRig.LocalRig.rightHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * -0.2f + targetRig.transform.up * 0.4f;

                        VRRig.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                        VRRig.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        VRRig.LocalRig.head.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                    }

                    FixRigHandRotation();

                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                VRRig.LocalRig.transform.position = archivePos;
                VRRig.LocalRig.transform.rotation = archiveRot;

                VRRig.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                VRRig.LocalRig.leftHand.rigTarget.rotation = archiveRotLeft;

                VRRig.LocalRig.rightHand.rigTarget.position = archivePosRight;
                VRRig.LocalRig.rightHand.rigTarget.rotation = archiveRotRight;

                VRRig.LocalRig.head.rigTarget.transform.rotation = archiveHeadRot;

                return false;
            };
        }

        public static void RemoveCopy()
        {
            gunLocked = false;
            lockTarget = null;
            VRRig.LocalRig.enabled = true;
        }

        public static void SpazHead()
        {
            if (VRRig.LocalRig.enabled)
            {
                VRRig.LocalRig.head.trackingRotationOffset.x = Random.Range(0f, 360f);
                VRRig.LocalRig.head.trackingRotationOffset.y = Random.Range(0f, 360f);
                VRRig.LocalRig.head.trackingRotationOffset.z = Random.Range(0f, 360f);
            }
            else
                VRRig.LocalRig.head.rigTarget.transform.rotation = RandomQuaternion();
        }

        public static float headspazDelay;
        public static bool headspazType;

        public static void RandomSpazHead()
        {
            if (headspazType)
            {
                SpazHead();
                if (Time.time > headspazDelay)
                {
                    headspazType = false;
                    headspazDelay = Time.time + Random.Range(1000f, 4000f) / 1000f;
                }
            }
            else
            {
                Fun.FixHead();
                if (Time.time > headspazDelay)
                {
                    headspazType = true;
                    headspazDelay = Time.time + Random.Range(200f, 1000f) / 1000f;
                }
            }
        }

        private static Vector3 headoffs = Vector3.zero;
        public static void EnableSpazHead() =>
            headoffs = VRRig.LocalRig.head.trackingPositionOffset;

        public static void SpazHeadPosition() =>
            VRRig.LocalRig.head.trackingPositionOffset = headoffs + new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f));

        public static void FixHeadPosition() =>
            VRRig.LocalRig.head.trackingPositionOffset = headoffs;

        public static void RandomSpazHeadPosition()
        {
            if (headspazType)
            {
                SpazHeadPosition();
                if (Time.time > headspazDelay)
                {
                    headspazType = false;
                    headspazDelay = Time.time + Random.Range(1000f, 4000f) / 1000f;
                }
            }
            else
            {
                FixHeadPosition();
                if (Time.time > headspazDelay)
                {
                    headspazType = true;
                    headspazDelay = Time.time + Random.Range(200f, 1000f) / 1000f;
                }
            }
        }

        public static float laggyRigDelay;
        public static void LaggyRig()
        {
            VRRig.LocalRig.enabled = false;
            ghostException = true;
            if (Time.time > laggyRigDelay)
            {
                VRRig.LocalRig.enabled = true;
                VRRig.LocalRig.PostTick();
                VRRig.LocalRig.enabled = false;

                laggyRigDelay = Time.time + 0.5f;
            }
        }

        public static bool wasRightPrimaryPressed;
        public static void UpdateRig()
        {
            VRRig.LocalRig.enabled = false;
            ghostException = true;
            if (rightPrimary && !wasRightPrimaryPressed)
            {
                VRRig.LocalRig.enabled = true;
                VRRig.LocalRig.PostTick();
                VRRig.LocalRig.enabled = false;
            }

            wasRightPrimaryPressed = rightPrimary;
        }

        public static int multiplicationAmount = 15;
        public static void MultiplicationAmount(bool positive = true)
        {
            if (positive)
                multiplicationAmount++;
            else
                multiplicationAmount--;

            multiplicationAmount %= 1281;
            if (multiplicationAmount < 0)
                multiplicationAmount = 1280;

            Buttons.GetIndex("Knockback Multiplication Amount").overlapText = "Knockback Multiplication Amount <color=grey>[</color><color=green>" + (multiplicationAmount / 10f) + "</color><color=grey>]</color>";
        }

        private static float cannonballForce;
        private static float cannonballNextLaunch;
        private static float cannonballNextIncrease;

        public static void Enable_Cannonball()
        {
            cannonballForce = 10f;
            cannonballNextLaunch = 0f;
            cannonballNextIncrease = Time.time + 0.5f;
        }

        public static void CannonballUpdate()
        {
            if (Time.time >= cannonballNextIncrease)
            {
                cannonballForce = Mathf.Min(cannonballForce + 2f, 80f);
                cannonballNextIncrease = Time.time + 0.5f;
            }

            if (Time.time >= cannonballNextLaunch)
            {
                cannonballNextLaunch = Time.time + 0.1f;

                Vector3 direction = GorillaTagger.Instance.headCollider.transform.forward;
                GorillaTagger.Instance.rigidbody.linearVelocity = direction * cannonballForce;
            }
        }

        public static void Disable_Cannonball() =>
            cannonballForce = 0f;

        private static float ladderJumpSpeed;
        private static bool ladderJumpSpeedSaved;

        public static void Enable_LadderAnywhere()
        {
            if (GTPlayer.Instance == null)
                return;

            ladderJumpSpeed = GTPlayer.Instance.maxJumpSpeed;
            ladderJumpSpeedSaved = true;
            GTPlayer.Instance.maxJumpSpeed = 0f;
        }

        public static void LadderAnywhereUpdate()
        {
            if (GTPlayer.Instance == null || !(leftGrab || rightGrab))
                return;

            Vector3 leftVelocity = GTPlayer.Instance.LeftHand.velocityTracker.GetAverageVelocity(true, 0);
            Vector3 rightVelocity = GTPlayer.Instance.RightHand.velocityTracker.GetAverageVelocity(true, 0);

            ZeroGravity();
            GorillaTagger.Instance.rigidbody.linearVelocity = (leftVelocity + rightVelocity) / 2f;
        }

        public static void Disable_LadderAnywhere()
        {
            if (GTPlayer.Instance != null && ladderJumpSpeedSaved)
            {
                ladderJumpSpeedSaved = false;
                GTPlayer.Instance.maxJumpSpeed = ladderJumpSpeed;
            }
        }

        public static bool handcuffActive;
        public static VRRig handcuffTarget;

        public static void Enable_Handcuff()
        {
            handcuffActive = true;
            NotificationManager.SendNotification("<color=grey>[</color><color=green>HANDCUFF</color><color=grey>]</color> Handcuff armed - shoot a player to cuff them to you");
        }

        public static void HandcuffUpdate()
        {
            if (!handcuffActive)
                return;

            if (handcuffTarget == null)
            {
                if (GetGunInput(false))
                {
                    var GunData = RenderGun();
                    RaycastHit Ray = GunData.Ray;

                    if (GetGunInput(true))
                    {
                        VRRig gunTarget = GetRigFromHit(Ray);
                        if (gunTarget && !gunTarget.IsLocal())
                        {
                            gunLocked = true;
                            lockTarget = gunTarget;
                            handcuffTarget = gunTarget;
                        }
                    }
                }
            }
            else
            {
                Vector3 myPos = GorillaTagger.Instance.bodyCollider.transform.position;
                Vector3 targetPos = handcuffTarget.transform.position;
                float distance = Vector3.Distance(myPos, targetPos);

                if (distance > 3f)
                {
                    GorillaTagger.Instance.rigidbody.linearVelocity = (targetPos - myPos).normalized * (distance * 2f);
                    handcuffTarget.transform.position = myPos + (targetPos - myPos).normalized * 3f;
                }
            }
        }

        public static void Disable_Handcuff()
        {
            handcuffActive = false;
            handcuffTarget = null;
            gunLocked = false;
            lockTarget = null;
            NotificationManager.SendNotification("<color=grey>[</color><color=red>HANDCUFF</color><color=grey>]</color> Handcuff removed");
        }

        public static readonly Queue<(Vector3 pos, Quaternion rot, Vector3 vel)> timeRewindBuffer = new Queue<(Vector3 pos, Quaternion rot, Vector3 vel)>();
        public static bool timeRewindReplaying;
        public static float timeRewindDelay;
        private static bool timeRewindWasGrabbing;
        private static List<(Vector3 pos, Quaternion rot, Vector3 vel)> timeRewindReplayList;
        private static int timeRewindReplayIndex;

        public static void Enable_TimeRewind()
        {
            timeRewindBuffer.Clear();
            timeRewindReplaying = false;
            timeRewindWasGrabbing = false;
            timeRewindReplayList = null;
            timeRewindReplayIndex = -1;
        }

        public static void TimeRewindUpdate()
        {
            if (GorillaTagger.Instance == null || GorillaTagger.Instance.rigidbody == null)
                return;

            Rigidbody rigidbody = GorillaTagger.Instance.rigidbody;

            if (timeRewindReplaying)
            {
                for (int i = 0; i < 10 && timeRewindReplayIndex >= 0; i++)
                {
                    var (pos, rot, _) = timeRewindReplayList[timeRewindReplayIndex];
                    timeRewindReplayIndex--;

                    rigidbody.position = pos;
                    rigidbody.rotation = rot;
                    rigidbody.linearVelocity = Vector3.zero;
                }

                if (timeRewindReplayIndex < 0)
                {
                    timeRewindReplaying = false;
                    timeRewindDelay = Time.time + 0.3f;
                    timeRewindBuffer.Clear();
                    timeRewindReplayList = null;
                }

                return;
            }

            timeRewindBuffer.Enqueue((rigidbody.position, rigidbody.rotation, rigidbody.linearVelocity));
            while (timeRewindBuffer.Count > 90)
                timeRewindBuffer.Dequeue();

            bool pressed = rightGrab && !timeRewindWasGrabbing;
            timeRewindWasGrabbing = rightGrab;

            if (pressed && timeRewindBuffer.Count >= 10 && Time.time > timeRewindDelay)
            {
                timeRewindReplayList = timeRewindBuffer.ToList();
                timeRewindReplayIndex = timeRewindReplayList.Count - 1;
                timeRewindBuffer.Clear();
                timeRewindReplaying = true;
            }
        }

        public static void Disable_TimeRewind()
        {
            timeRewindBuffer.Clear();
            timeRewindReplaying = false;
            timeRewindReplayList = null;
            timeRewindReplayIndex = -1;
        }

        private static Vector3 iceSkateVelocity;
        private static Vector3 icePrevLeftOffset;
        private static Vector3 icePrevRightOffset;
        private static bool icePrevInitialized;

        public static void IceSkate()
        {
            if (GTPlayer.Instance == null || GorillaTagger.Instance == null || GorillaTagger.Instance.rigidbody == null || GorillaTagger.Instance.bodyCollider == null || GorillaTagger.Instance.headCollider == null)
                return;

            Rigidbody rb = GorillaTagger.Instance.rigidbody;
            Transform bodyTr = GorillaTagger.Instance.bodyCollider.transform;
            Transform headTr = GorillaTagger.Instance.headCollider.transform;
            float dt = Mathf.Max(0.0001f, Time.deltaTime);
            float scale = scaleWithPlayer ? GTPlayer.Instance.scale : 1f;

            Vector3 leftRel = GorillaTagger.Instance.leftHandTransform.position - bodyTr.position;
            Vector3 rightRel = GorillaTagger.Instance.rightHandTransform.position - bodyTr.position;

            if (!icePrevInitialized)
            {
                icePrevLeftOffset = leftRel;
                icePrevRightOffset = rightRel;
                iceSkateVelocity = rb.linearVelocity.X_Z();
                icePrevInitialized = true;
                return;
            }

            Vector3 headForward = headTr.forward.X_Z();
            if (headForward.sqrMagnitude < 0.001f)
                headForward = Vector3.forward;
            else
                headForward.Normalize();

            bool grounded = GTPlayer.Instance.IsHandTouching(true) || GTPlayer.Instance.IsHandTouching(false) ||
                (Physics.SphereCast(bodyTr.position, 0.25f, Vector3.down, out RaycastHit hit, 1.35f, NoInvisLayerMask(), QueryTriggerInteraction.Ignore) && hit.normal.y > 0.45f);

            if (grounded)
            {
                Vector3 leftVel = ((leftRel - icePrevLeftOffset) / dt).X_Z();
                Vector3 rightVel = ((rightRel - icePrevRightOffset) / dt).X_Z();

                float leftBack = -Vector3.Dot(leftVel, headForward);
                float rightBack = -Vector3.Dot(rightVel, headForward);

                if (leftBack > 0.85f)
                {
                    Vector3 pushDir = Vector3.Lerp(-leftVel.normalized, headForward, 0.45f).normalized;
                    iceSkateVelocity += pushDir * Mathf.Min(leftBack, 7f) * (3.0f * dt * scale);
                }

                if (rightBack > 0.85f)
                {
                    Vector3 pushDir = Vector3.Lerp(-rightVel.normalized, headForward, 0.45f).normalized;
                    iceSkateVelocity += pushDir * Mathf.Min(rightBack, 7f) * (3.0f * dt * scale);
                }

                float speed = iceSkateVelocity.magnitude;
                if (speed > 0.25f)
                {
                    Vector3 steeredDir = Vector3.RotateTowards(iceSkateVelocity.normalized, headForward, 1.25f * dt, 0f);
                    iceSkateVelocity = steeredDir * speed;
                }

                iceSkateVelocity *= Mathf.Exp(-0.42f * dt);
                float maxSpeed = 14f * scale;
                if (iceSkateVelocity.magnitude > maxSpeed)
                    iceSkateVelocity = iceSkateVelocity.normalized * maxSpeed;

                if (iceSkateVelocity.sqrMagnitude > 0.02f)
                    rb.linearVelocity = new Vector3(iceSkateVelocity.x, rb.linearVelocity.y, iceSkateVelocity.z);
            }
            else
            {
                iceSkateVelocity = rb.linearVelocity.X_Z();
            }

            icePrevLeftOffset = leftRel;
            icePrevRightOffset = rightRel;
        }

        public static void DisableIceSkate()
        {
            iceSkateVelocity = Vector3.zero;
            icePrevInitialized = false;
        }

        public static bool pathfinderAutoStop = true;
        public static bool followPathfinder;
        private static bool pathfinderActive;
        private static bool pathfinderArrived;
        private static VRRig pathfinderTargetRig;
        private static Vector3 pathfinderPoint;
        private static Vector3 pathfinderPos;
        private static Vector3 pathfinderNormal = Vector3.up;
        private static Vector3 pathfinderAirVel;
        private static float pathfinderWalkPhase;
        private static float pathfinderNextSolve;
        private static int pathfinderWaypointIndex;
        private static readonly List<Vector3> pathfinderPoints = new List<Vector3>();
        private static readonly List<Vector3> pathfinderNormals = new List<Vector3>();
        private static Vector3 pathfinderLastMoveDir = Vector3.forward;
        private static float pathfinderCommittedUntil;
        public static bool hidePathfinderLaser;
        private static LineRenderer pathfinderLine;
        private static bool tagBotActive;
        private static VRRig tagBotTarget;
        private static Vector3 tagBotEvadeGoal;
        private static float tagBotNextEvadePick;
        private static float tagBotLastTagTime;
        private static readonly List<VRRig> tagBotTaggers = new List<VRRig>();
        private static readonly List<VRRig> tagBotUntagged = new List<VRRig>();
        private static readonly Dictionary<VRRig, Vector3> tagBotPrevPos = new Dictionary<VRRig, Vector3>();
        private static readonly Dictionary<VRRig, Vector3> tagBotVel = new Dictionary<VRRig, Vector3>();
        private static float tagBotVelLastTime;

        private static void UpdateTagBotVelocities()
        {
            float now = Time.time;
            float dt = now - tagBotVelLastTime;
            if (dt < 0.02f || VRRigCache.ActiveRigs == null)
                return;
            tagBotVelLastTime = now;

            foreach (VRRig r in VRRigCache.ActiveRigs)
            {
                if (r == null || r.IsLocal())
                    continue;
                Vector3 pos = r.transform.position;
                if (tagBotPrevPos.TryGetValue(r, out Vector3 prev))
                {
                    Vector3 instVel = (pos - prev) / Mathf.Max(dt, 0.02f);
                    if (instVel.sqrMagnitude > 400f)
                        instVel = Vector3.zero;
                    tagBotVel[r] = tagBotVel.TryGetValue(r, out Vector3 oldV)
                        ? Vector3.Lerp(oldV, instVel, 0.35f)
                        : instVel;
                }
                tagBotPrevPos[r] = pos;
            }
        }

        private static Vector3 GetRigVelocity(VRRig rig) =>
            rig != null && tagBotVel.TryGetValue(rig, out Vector3 v) ? v : Vector3.zero;

        private static bool IsCommittedPathThreatened()
        {
            if (tagBotTaggers.Count == 0 || pathfinderPoints.Count == 0)
                return false;

            int end = Mathf.Min(pathfinderPoints.Count, pathfinderWaypointIndex + 6);
            for (int t = 0; t < tagBotTaggers.Count; t++)
            {
                VRRig tr = tagBotTaggers[t];
                Vector3 tp = tr.transform.position;
                Vector3 tv = GetRigVelocity(tr);
                Vector3 pred = tp + tv * 0.55f;

                if (Vector3.Distance(pathfinderPos, tp) < 6.2f || Vector3.Distance(pathfinderPos, pred) < 5.5f)
                    return true;

                for (int i = pathfinderWaypointIndex; i < end; i++)
                {
                    Vector3 wp = pathfinderPoints[i];
                    if (Vector3.Distance(wp, tp) < 4.5f || Vector3.Distance(wp, pred) < 4.2f)
                        return true;
                }
            }
            return false;
        }

        public static void PathfinderTag()
        {
            if (VRRig.LocalRig == null || GTPlayer.Instance == null || !PhotonNetwork.InRoom)
            {
                if (tagBotActive)
                    DisablePathfinderTag();
                return;
            }

            if (GorillaGameManager.instance == null || GorillaGameManager.instance.GameType() == GorillaGameModes.GameModeType.Casual)
            {
                ButtonInfo btn = Buttons.GetIndex("Pathfinder Tag");
                if (btn != null) btn.enabled = false;
                tagBotActive = false;
                tagBotTarget = null;
                FinishPathfinder(false);
                NotificationManager.SendNotification("<color=grey>[</color><color=red>PATHFINDER</color><color=grey>]</color> Pathfinder Tag cannot be used in Casual!");
                Main.ReloadMenu();
                return;
            }

            if (!tagBotActive)
            {
                if (pathfinderActive)
                    FinishPathfinder(false);

                tagBotActive = true;
                tagBotTarget = null;
                tagBotNextEvadePick = 0f;
                pathfinderActive = true;
                pathfinderArrived = false;
                pathfinderTargetRig = null;
                lockTarget = null;
                gunLocked = false;
                pathfinderPos = VRRig.LocalRig.transform.position;
                pathfinderLastSafePos = pathfinderPos;
                pathfinderStuckCheckPos = pathfinderPos;
                pathfinderStuckTimer = 0f;
                pathfinderCommittedUntil = 0f;
                pathfinderNormal = Vector3.up;
                pathfinderAirVel = GorillaTagger.Instance != null && GorillaTagger.Instance.rigidbody != null
                    ? GorillaTagger.Instance.rigidbody.linearVelocity
                    : Vector3.zero;
                pathfinderWalkPhase = 0f;
                pathfinderNextSolve = 0f;
                VRRig.LocalRig.enabled = false;
            }

            VRRig.LocalRig.enabled = false;
            UpdateTagBotVelocities();

            tagBotTaggers.Clear();
            tagBotUntagged.Clear();
            foreach (VRRig r in VRRigCache.ActiveRigs)
            {
                if (r == null || r.IsLocal())
                    continue;
                if (r.IsTagged())
                    tagBotTaggers.Add(r);
                else
                    tagBotUntagged.Add(r);
            }

            if (VRRig.LocalRig.IsTagged())
            {
                if (tagBotTarget != null && (!RigUtilities.IsUsableRig(tagBotTarget) || tagBotTarget.IsLocal() || tagBotTarget.IsTagged()))
                    tagBotTarget = null;

                if (tagBotTarget == null)
                    tagBotTarget = SelectFurthestFromTaggersTarget();
                else
                {
                    foreach (VRRig u in tagBotUntagged)
                    {
                        if (Vector3.Distance(pathfinderPos, u.transform.position) < 2.6f && Vector3.Distance(pathfinderPos, tagBotTarget.transform.position) > 6.5f)
                        {
                            tagBotTarget = u;
                            break;
                        }
                    }
                }

                if (tagBotTarget == null)
                {
                    VRRig.LocalRig.transform.position = pathfinderPos;
                    if (pathfinderLine != null)
                        pathfinderLine.gameObject.SetActive(false);
                    return;
                }

                Vector3 targetPos = tagBotTarget.transform.position;
                float distToTarget = Vector3.Distance(pathfinderPos, targetPos);
                float leadTime = Mathf.Clamp(distToTarget / 12f, 0f, 0.55f);
                Vector3 goal = targetPos + GetRigVelocity(tagBotTarget) * leadTime;

                bool finished = pathfinderPoints.Count == 0 || pathfinderWaypointIndex >= pathfinderPoints.Count - 1;
                bool targetShifted = Vector3.Distance(goal, pathfinderLastSolvedGoal) > 2.4f;
                if (finished || (Time.time >= pathfinderNextSolve && (Time.time >= pathfinderCommittedUntil || targetShifted)))
                {
                    pathfinderNextSolve = Time.time + 0.55f;
                    pathfinderCommittedUntil = Time.time + 1.1f;
                    pathfinderLastSolvedGoal = goal;
                    SolvePathfinderPath(pathfinderPos, goal, false);
                }

                StepPathfinderRig(goal, null);
                DrawPathfinderLine();

                if (distToTarget <= 1.65f)
                {
                    if (VRRig.LocalRig.rightHand != null && VRRig.LocalRig.rightHand.rigTarget != null)
                        VRRig.LocalRig.rightHand.rigTarget.position = targetPos;
                    if (VRRig.LocalRig.leftHand != null && VRRig.LocalRig.leftHand.rigTarget != null)
                        VRRig.LocalRig.leftHand.rigTarget.position = targetPos;

                    if (Time.time >= tagBotLastTagTime + 0.15f)
                    {
                        Advantages.ReportTag(tagBotTarget);
                        tagBotLastTagTime = Time.time;
                    }
                }
            }
            else
            {
                tagBotTarget = null;
                if (tagBotTaggers.Count == 0)
                {
                    VRRig.LocalRig.transform.position = pathfinderPos;
                    if (pathfinderLine != null)
                        pathfinderLine.gameObject.SetActive(false);
                    return;
                }

                VRRig nearestTagger = null;
                float nearestTaggerDist = float.MaxValue;
                float nearestToGoal = float.MaxValue;
                for (int i = 0; i < tagBotTaggers.Count; i++)
                {
                    Vector3 tp = tagBotTaggers[i].transform.position;
                    float dSelf = Vector3.Distance(pathfinderPos, tp);
                    if (dSelf < nearestTaggerDist)
                    {
                        nearestTaggerDist = dSelf;
                        nearestTagger = tagBotTaggers[i];
                    }
                    float dGoal = Vector3.Distance(tagBotEvadeGoal, tp);
                    if (dGoal < nearestToGoal) nearestToGoal = dGoal;
                }

                bool goalReached = Vector3.Distance(pathfinderPos, tagBotEvadeGoal) < 1.6f;
                bool pathThreatened = IsCommittedPathThreatened();

                if (tagBotEvadeGoal == Vector3.zero || goalReached || nearestToGoal < 6.0f || (Time.time >= tagBotNextEvadePick && pathThreatened))
                {
                    tagBotNextEvadePick = Time.time + 0.9f;
                    tagBotEvadeGoal = PickBestEvadePoint(pathfinderPos, tagBotTaggers);
                    pathfinderNextSolve = 0f;
                    pathfinderCommittedUntil = 0f;
                }

                if (pathfinderPoints.Count == 0 || pathfinderWaypointIndex >= pathfinderPoints.Count - 1 || (Time.time >= pathfinderNextSolve && (pathThreatened || Time.time >= pathfinderCommittedUntil)))
                {
                    pathfinderNextSolve = Time.time + 0.65f;
                    pathfinderCommittedUntil = Time.time + 1.6f;
                    pathfinderLastSolvedGoal = tagBotEvadeGoal;
                    SolvePathfinderPath(pathfinderPos, tagBotEvadeGoal, true);
                }

                Vector3 glanceThreat = nearestTagger != null && nearestTaggerDist < 4.5f ? nearestTagger.transform.position : Vector3.zero;
                StepPathfinderRig(tagBotEvadeGoal, glanceThreat != Vector3.zero ? (Vector3?)glanceThreat : null);
                DrawPathfinderLine();
            }
        }

        public static void DisablePathfinderTag()
        {
            tagBotActive = false;
            tagBotTarget = null;
            tagBotEvadeGoal = Vector3.zero;
            FinishPathfinder(followPathfinder);
        }

        private static VRRig SelectFurthestFromTaggersTarget()
        {
            var taggers = new List<VRRig>();
            var untagged = new List<VRRig>();

            foreach (VRRig r in VRRigCache.ActiveRigs)
            {
                if (r == null || r.IsLocal()) continue;
                if (r.IsTagged())
                    taggers.Add(r);
                else
                    untagged.Add(r);
            }

            if (untagged.Count == 0)
                return null;

            if (taggers.Count == 0 && VRRig.LocalRig != null)
                taggers.Add(VRRig.LocalRig);

            VRRig best = null;
            float bestMinDist = -1f;

            for (int i = 0; i < untagged.Count; i++)
            {
                VRRig candidate = untagged[i];
                float minDist = float.MaxValue;
                for (int t = 0; t < taggers.Count; t++)
                {
                    float d = Vector3.Distance(candidate.transform.position, taggers[t].transform.position);
                    if (d < minDist)
                        minDist = d;
                }

                if (minDist > bestMinDist)
                {
                    bestMinDist = minDist;
                    best = candidate;
                }
            }

            return best;
        }

        private static Vector3 PickBestEvadePoint(Vector3 origin, List<VRRig> taggers)
        {
            LayerMask mask = GTPlayer.Instance.locomotionEnabledLayers;
            Vector3 bestPoint = origin;
            float bestScore = float.NegativeInfinity;

            Vector3 fleeAvg = Vector3.zero;
            for (int i = 0; i < taggers.Count; i++)
            {
                Vector3 away = origin - taggers[i].transform.position;
                float d = Mathf.Max(away.magnitude, 0.5f);
                fleeAvg += away / (d * d);
            }
            if (fleeAvg.sqrMagnitude > 0.001f)
                fleeAvg.Normalize();
            else
                fleeAvg = Vector3.forward;

            for (int i = 0; i < 12; i++)
            {
                float angle = i * (Mathf.PI * 2f / 12f);
                Vector3 dir = i == 0
                    ? fleeAvg
                    : new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

                float dist = (i % 2 == 0) ? 14f : 10f;
                float yBoost = (i % 2 == 0) ? 4.5f : 0.8f;
                Vector3 probe = origin + dir * dist + Vector3.up * yBoost;

                Vector3 candidate = FindNearestSurfaceFast(probe, Vector3.down, 4.0f, mask, out RaycastHit hit)
                    ? hit.point + hit.normal * 0.4f
                    : Vector3.zero;
                if (candidate == Vector3.zero)
                    continue;

                if (Physics.Raycast(origin, (candidate - origin).normalized, out RaycastHit block, 1.5f, mask) && block.distance < 0.8f)
                    continue;

                float minTaggerDist = float.MaxValue;
                float pathDanger = 0f;
                Vector3 mid = Vector3.Lerp(origin, candidate, 0.45f);

                for (int t = 0; t < taggers.Count; t++)
                {
                    Vector3 tp = taggers[t].transform.position + GetRigVelocity(taggers[t]) * 0.55f;
                    float dCand = Vector3.Distance(candidate, tp);
                    if (dCand < minTaggerDist) minTaggerDist = dCand;

                    float dMid = Vector3.Distance(mid, tp);
                    if (dMid < 6.5f)
                        pathDanger += (6.5f - dMid) * 1.5f;
                }

                float heightBonus = Mathf.Clamp((candidate.y - origin.y) * 0.42f, -1.5f, 4.5f);
                float routeSkillBonus = hit.normal.y < 0.82f ? 1.4f : 0f;
                float score = minTaggerDist + heightBonus + routeSkillBonus - pathDanger;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestPoint = candidate;
                }
            }

            cachedBranchPositions ??= GetAllTreeBranchPositions();
            if (cachedBranchPositions != null)
            {
                for (int b = 0; b < cachedBranchPositions.Length; b += 3)
                {
                    Vector3 bp = cachedBranchPositions[b];
                    float dOrigin = Vector3.Distance(origin, bp);
                    if (dOrigin < 4.5f || dOrigin > 18f)
                        continue;
                    float minTd = float.MaxValue;
                    for (int t = 0; t < taggers.Count; t++)
                    {
                        float d = Vector3.Distance(bp, taggers[t].transform.position + GetRigVelocity(taggers[t]) * 0.5f);
                        if (d < minTd) minTd = d;
                    }
                    float score = minTd + Mathf.Clamp((bp.y - origin.y) * 0.45f, -1f, 5f) + 1.6f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestPoint = bp + Vector3.up * 0.35f;
                    }
                }
            }

            return bestPoint == origin && taggers.Count > 0 ? origin + fleeAvg * 6f : bestPoint;
        }

        public static void PathfinderGun()
        {
            if (GetGunInput(false))
            {
                var gunData = RenderGun();
                RaycastHit ray = gunData.Ray;

                if (GetGunInput(true))
                {
                    if (!pathfinderActive && !pathfinderArrived)
                    {
                        if (ray.collider != null)
                        {
                            VRRig hitRig = GetRigFromHit(ray);
                            if (hitRig == null)
                            {
                                float bestDist = 0.7f;
                                foreach (VRRig r in VRRigCache.ActiveRigs)
                                {
                                    if (r == null || r.IsLocal()) continue;
                                    float d = Vector3.Distance(ray.point, r.transform.position);
                                    if (d < bestDist)
                                    {
                                        bestDist = d;
                                        hitRig = r;
                                    }
                                }
                            }

                            if (hitRig != null && !hitRig.IsLocal())
                            {
                                pathfinderTargetRig = hitRig;
                                pathfinderPoint = hitRig.transform.position;
                                lockTarget = hitRig;
                                gunLocked = true;
                            }
                            else
                            {
                                pathfinderTargetRig = null;
                                pathfinderPoint = ray.point;
                                lockTarget = null;
                                gunLocked = false;
                            }

                            pathfinderActive = true;
                            pathfinderArrived = false;
                            pathfinderPos = VRRig.LocalRig.transform.position;
                pathfinderLastSafePos = pathfinderPos;
                            pathfinderStuckCheckPos = pathfinderPos;
                            pathfinderStuckTimer = 0f;
                            pathfinderNormal = Vector3.up;
                            pathfinderAirVel = GorillaTagger.Instance != null && GorillaTagger.Instance.rigidbody != null
                                ? GorillaTagger.Instance.rigidbody.linearVelocity
                                : Vector3.zero;
                            pathfinderWalkPhase = 0f;
                            pathfinderNextSolve = 0f;
                            VRRig.LocalRig.enabled = false;
                        }
                    }

                    if (pathfinderActive)
                    {
                        VRRig.LocalRig.enabled = false;
                        if (pathfinderTargetRig != null && !RigUtilities.IsUsableRig(pathfinderTargetRig))
                        {
                            FinishPathfinder(true);
                            return;
                        }

                        Vector3 goal = pathfinderTargetRig != null ? pathfinderTargetRig.transform.position : pathfinderPoint;
                        float solveInterval = pathfinderTargetRig != null ? 0.5f : 0.75f;

                        bool needSolve = pathfinderPoints.Count == 0 || pathfinderWaypointIndex >= pathfinderPoints.Count - 1;
                        if (!needSolve && Time.time >= pathfinderNextSolve)
                            needSolve = pathfinderTargetRig != null && Vector3.Distance(goal, pathfinderLastSolvedGoal) > 2.2f;

                        if (needSolve)
                        {
                            pathfinderNextSolve = Time.time + solveInterval;
                            pathfinderLastSolvedGoal = goal;
                            SolvePathfinderPath(pathfinderPos, goal, false);
                        }

                        StepPathfinderRig(goal, null);
                        if (pathfinderAutoStop && Vector3.Distance(pathfinderPos, goal) <= 0.85f)
                        {
                            pathfinderArrived = true;
                            FinishPathfinder(true);
                            return;
                        }
                        DrawPathfinderLine();
                    }
                }
                else
                {
                    pathfinderArrived = false;
                    if (pathfinderActive)
                        FinishPathfinder(true);
                }
            }
            else
            {
                pathfinderArrived = false;
                if (pathfinderActive)
                    FinishPathfinder(true);
            }
        }

        public static void DisablePathfinderGun() => FinishPathfinder(false);

        private static void FinishPathfinder(bool teleport)
        {
            if (pathfinderActive)
            {
                Vector3 stopPos = VRRig.LocalRig != null ? VRRig.LocalRig.transform.position : pathfinderPos;
                if (VRRig.LocalRig != null)
                    VRRig.LocalRig.enabled = true;
                if (teleport && GTPlayer.Instance != null)
                {
                    TeleportPlayer(stopPos);
                    if (GorillaTagger.Instance != null && GorillaTagger.Instance.rigidbody != null)
                        GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
                }
            }

            pathfinderActive = false;
            pathfinderTargetRig = null;
            lockTarget = null;
            gunLocked = false;
            pathfinderPoints.Clear();
            pathfinderNormals.Clear();
            if (pathfinderLine != null)
                pathfinderLine.gameObject.SetActive(false);
        }

        private class PathNode
        {
            public Vector3 Pos;
            public Vector3 Normal;
            public Collider Surface;
            public float G;
            public float F;
            public int Parent;
        }

        private static bool IsFiniteVec(Vector3 v) =>
            float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        private static bool IsInsideMapBounds(Vector3 v) =>
            IsFiniteVec(v) && v.y > -200f && v.y < 300f && v.sqrMagnitude < 400000f;

        private static bool IsPlayableSurface(RaycastHit hit)
        {
            if (hit.collider == null || hit.collider.isTrigger)
                return false;
            if (hit.normal.y < -0.35f)
                return false;
            if (!IsInsideMapBounds(hit.point))
                return false;

            GameObject go = hit.collider.gameObject;
            string n = go.name;
            if (!string.IsNullOrEmpty(n))
            {
                if (n.IndexOf("Boundary", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Border", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Invisible", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Ceiling", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Sky", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("OutOfBounds", StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;
            }

            return true;
        }

        private static readonly Vector3[] surfaceProbeDirs =
        {
            Vector3.down,
            Vector3.up,
            Vector3.forward,
            Vector3.back,
            Vector3.left,
            Vector3.right,
            new Vector3(1f, 0f, 1f).normalized,
            new Vector3(1f, 0f, -1f).normalized,
            new Vector3(-1f, 0f, 1f).normalized,
            new Vector3(-1f, 0f, -1f).normalized,
            new Vector3(0.7f, -0.7f, 0f).normalized,
            new Vector3(-0.7f, -0.7f, 0f).normalized,
            new Vector3(0f, -0.7f, 0.7f).normalized,
            new Vector3(0f, -0.7f, -0.7f).normalized
        };

        private static bool FindNearestSurface(Vector3 pos, Vector3 preferDir, float maxDist, LayerMask mask, out RaycastHit bestHit)
        {
            bestHit = default;
            float bestDist = float.MaxValue;
            bool found = false;

            if (preferDir.sqrMagnitude > 0.001f &&
                Physics.Raycast(pos, preferDir.normalized, out RaycastHit prefHit, maxDist, mask) &&
                prefHit.distance > 0.01f && IsPlayableSurface(prefHit))
            {
                bestHit = prefHit;
                bestDist = prefHit.distance * 0.85f;
                found = true;
            }

            for (int i = 0; i < surfaceProbeDirs.Length; i++)
            {
                if (Physics.Raycast(pos, surfaceProbeDirs[i], out RaycastHit hit, maxDist, mask) &&
                    hit.distance > 0.01f && hit.distance < bestDist && IsPlayableSurface(hit))
                {
                    bestDist = hit.distance;
                    bestHit = hit;
                    found = true;
                }
            }

            return found;
        }

        private static bool FindNearestSurfaceFast(Vector3 pos, Vector3 preferDir, float maxDist, LayerMask mask, out RaycastHit bestHit)
        {
            bestHit = default;
            float bestDist = float.MaxValue;
            bool found = false;

            if (preferDir.sqrMagnitude > 0.001f &&
                Physics.Raycast(pos, preferDir.normalized, out RaycastHit prefHit, maxDist, mask) &&
                prefHit.distance > 0.01f && IsPlayableSurface(prefHit))
            {
                bestHit = prefHit;
                bestDist = prefHit.distance * 0.85f;
                found = true;
            }

            Vector3[] fastDirs = { Vector3.down, Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
            for (int i = 0; i < fastDirs.Length; i++)
            {
                if (Physics.Raycast(pos, fastDirs[i], out RaycastHit hit, maxDist, mask) &&
                    hit.distance > 0.01f && hit.distance < bestDist && IsPlayableSurface(hit))
                {
                    bestDist = hit.distance;
                    bestHit = hit;
                    found = true;
                }
            }
            return found;
        }

        private static readonly List<PathNode> pathSolveNodes = new List<PathNode>();
        private static readonly List<int> pathSolveOpen = new List<int>();
        private static readonly Dictionary<long, float> pathSolveBestG = new Dictionary<long, float>();
        private static readonly HashSet<long> pathSolveClosed = new HashSet<long>();
        private static readonly Vector3[] pathSolveDirs = new Vector3[11];

        private static void SolvePathfinderPath(Vector3 start, Vector3 goal, bool avoidTaggers = false)
        {
            pathfinderPoints.Clear();
            pathfinderNormals.Clear();
            pathfinderWaypointIndex = 0;

            LayerMask mask = GTPlayer.Instance.locomotionEnabledLayers;
            Vector3 startPos = SnapPointToSurface(start, pathfinderNormal, mask, out Vector3 startNorm);

            const float cellSize = 1.4f;
            const int maxExpansions = 200;

            pathSolveNodes.Clear();
            pathSolveOpen.Clear();
            pathSolveBestG.Clear();
            pathSolveClosed.Clear();

            pathSolveNodes.Add(new PathNode { Pos = startPos, Normal = startNorm, Surface = null, G = 0f, F = Vector3.Distance(startPos, goal), Parent = -1 });
            pathSolveOpen.Add(0);
            pathSolveBestG[QuantizeNode(startPos, cellSize)] = 0f;

            int bestIdx = 0;
            float bestGoalDist = Vector3.Distance(startPos, goal);

            int expansions = 0;
            while (pathSolveOpen.Count > 0 && expansions < maxExpansions)
            {
                int bestOpenPos = 0;
                for (int i = 1; i < pathSolveOpen.Count; i++)
                {
                    if (pathSolveNodes[pathSolveOpen[i]].F < pathSolveNodes[pathSolveOpen[bestOpenPos]].F)
                        bestOpenPos = i;
                }

                int currIdx = pathSolveOpen[bestOpenPos];
                pathSolveOpen.RemoveAt(bestOpenPos);

                PathNode curr = pathSolveNodes[currIdx];
                long currKey = QuantizeNode(curr.Pos, cellSize);
                if (!pathSolveClosed.Add(currKey))
                    continue;

                expansions++;

                float distToGoal = Vector3.Distance(curr.Pos, goal);
                if (distToGoal < bestGoalDist)
                {
                    bestGoalDist = distToGoal;
                    bestIdx = currIdx;
                }

                if (distToGoal <= cellSize * 1.15f)
                {
                    bestIdx = currIdx;
                    break;
                }

                Vector3 toGoal = (goal - curr.Pos).normalized;
                Vector3 alongSurface = Vector3.ProjectOnPlane(toGoal, curr.Normal);
                alongSurface = alongSurface.sqrMagnitude > 0.001f ? alongSurface.normalized : Vector3.up;
                Vector3 wallUp = Vector3.ProjectOnPlane(Vector3.up, curr.Normal);
                wallUp = wallUp.sqrMagnitude > 0.001f ? wallUp.normalized : Vector3.up;

                pathSolveDirs[0] = toGoal;
                pathSolveDirs[1] = alongSurface;
                pathSolveDirs[2] = wallUp;
                pathSolveDirs[3] = Vector3.forward;
                pathSolveDirs[4] = Vector3.back;
                pathSolveDirs[5] = Vector3.left;
                pathSolveDirs[6] = Vector3.right;
                pathSolveDirs[7] = Vector3.up;
                pathSolveDirs[8] = Vector3.down;
                pathSolveDirs[9] = Quaternion.AngleAxis(45f, Vector3.up) * alongSurface;
                pathSolveDirs[10] = Quaternion.AngleAxis(-45f, Vector3.up) * alongSurface;

                for (int d = 0; d < pathSolveDirs.Length; d++)
                {
                    Vector3 dir = pathSolveDirs[d];
                    if (dir.sqrMagnitude < 0.001f) continue;

                    Vector3 nextPos;
                    Vector3 nextNorm;
                    Collider nextSurf = null;
                    float stepCost;

                    if (Physics.Raycast(curr.Pos, dir, out RaycastHit hit, cellSize, mask) && hit.distance > 0.02f)
                    {
                        if (!IsPlayableSurface(hit))
                            continue;

                        if (hit.distance >= 0.3f)
                        {
                            nextNorm = hit.normal;
                            nextPos = hit.point + hit.normal * 0.4f;
                            nextSurf = hit.collider;
                            stepCost = Vector3.Distance(curr.Pos, nextPos) + 0.06f;
                        }
                        else
                        {
                            Vector3 slide = Vector3.ProjectOnPlane(toGoal, hit.normal);
                            if (slide.sqrMagnitude < 0.001f)
                                slide = Vector3.ProjectOnPlane(Vector3.up, hit.normal);
                            if (slide.sqrMagnitude < 0.001f)
                                continue;
                            slide.Normalize();
                            if (Physics.Raycast(curr.Pos, slide, out RaycastHit slideHit, cellSize, mask) && slideHit.distance > 0.02f)
                            {
                                if (slideHit.distance < 0.25f || !IsPlayableSurface(slideHit)) continue;
                                nextPos = slideHit.point + slideHit.normal * 0.4f;
                                nextNorm = slideHit.normal;
                                nextSurf = slideHit.collider;
                            }
                            else
                            {
                                Vector3 probe = curr.Pos + slide * cellSize;
                                if (!FindNearestSurfaceFast(probe, -hit.normal, 1.55f, mask, out RaycastHit snapHit))
                                    continue;
                                nextPos = snapHit.point + snapHit.normal * 0.4f;
                                nextNorm = snapHit.normal;
                                nextSurf = snapHit.collider;
                            }
                            stepCost = Vector3.Distance(curr.Pos, nextPos) + 0.1f;
                        }
                    }
                    else
                    {
                        Vector3 probe = curr.Pos + dir * cellSize;
                        if (FindNearestSurfaceFast(probe, -curr.Normal, 1.55f, mask, out RaycastHit nearHit))
                        {
                            nextNorm = nearHit.normal;
                            nextPos = nearHit.point + nearHit.normal * 0.4f;
                            nextSurf = nearHit.collider;
                            if (Vector3.Distance(nextPos, curr.Pos) < 0.25f)
                                continue;
                            stepCost = Vector3.Distance(curr.Pos, nextPos);
                        }
                        else if (curr.Normal.y < 0.65f)
                        {
                            Vector3 lipProbe = curr.Pos + Vector3.up * cellSize - curr.Normal * 0.65f;
                            if (Physics.Raycast(lipProbe + Vector3.up * 0.6f, Vector3.down, out RaycastHit lipHit, 1.5f, mask) && IsPlayableSurface(lipHit))
                            {
                                nextPos = lipHit.point + lipHit.normal * 0.4f;
                                nextNorm = lipHit.normal;
                                nextSurf = lipHit.collider;
                                if (Vector3.Distance(nextPos, curr.Pos) < 0.25f)
                                    continue;
                                stepCost = Vector3.Distance(curr.Pos, nextPos);
                            }
                            else
                            {
                                Vector3 jumpProbe = curr.Pos + dir * (cellSize * 1.45f) + Vector3.up * 0.45f;
                                if (FindNearestSurfaceFast(jumpProbe, Vector3.down, 2.2f, mask, out RaycastHit jumpHit))
                                {
                                    nextPos = jumpHit.point + jumpHit.normal * 0.4f;
                                    nextNorm = jumpHit.normal;
                                    nextSurf = jumpHit.collider;
                                    if (Vector3.Distance(nextPos, curr.Pos) < 0.3f)
                                        continue;
                                    stepCost = Vector3.Distance(curr.Pos, nextPos) + 0.35f;
                                }
                                else
                                {
                                    continue;
                                }
                            }
                        }
                        else
                        {
                            Vector3 jumpProbe = curr.Pos + dir * (cellSize * 1.45f) + Vector3.up * 0.45f;
                            if (FindNearestSurfaceFast(jumpProbe, Vector3.down, 2.2f, mask, out RaycastHit jumpHit))
                            {
                                nextPos = jumpHit.point + jumpHit.normal * 0.4f;
                                nextNorm = jumpHit.normal;
                                nextSurf = jumpHit.collider;
                                if (Vector3.Distance(nextPos, curr.Pos) < 0.3f)
                                    continue;
                                stepCost = Vector3.Distance(curr.Pos, nextPos) + 0.35f;
                            }
                            else
                            {
                                continue;
                            }
                        }
                    }

                    if (d <= 1)
                        stepCost = Mathf.Max(0.1f, stepCost - 0.08f);

                    Vector3 stepDir = (nextPos - curr.Pos).normalized;
                    if (currIdx == 0 && pathfinderLastMoveDir.sqrMagnitude > 0.1f && Vector3.Dot(stepDir, pathfinderLastMoveDir) > 0.45f)
                        stepCost = Mathf.Max(0.08f, stepCost - 0.14f);

                    if (avoidTaggers && tagBotTaggers.Count > 0)
                    {
                        for (int t = 0; t < tagBotTaggers.Count; t++)
                        {
                            Vector3 tp = tagBotTaggers[t].transform.position + GetRigVelocity(tagBotTaggers[t]) * 0.5f;
                            float td = Vector3.Distance(nextPos, tp);
                            if (td < 7.5f)
                                stepCost += (7.5f - td) * 1.45f;
                        }
                    }

                    long key = QuantizeNode(nextPos, cellSize);
                    if (pathSolveClosed.Contains(key))
                        continue;

                    float g = curr.G + stepCost;
                    if (pathSolveBestG.TryGetValue(key, out float prevG) && g >= prevG)
                        continue;
                    pathSolveBestG[key] = g;

                    float h = Vector3.Distance(nextPos, goal) * 1.1f;
                    int nextIdx = pathSolveNodes.Count;
                    pathSolveNodes.Add(new PathNode
                    {
                        Pos = nextPos,
                        Normal = nextNorm,
                        Surface = nextSurf,
                        G = g,
                        F = g + h,
                        Parent = currIdx
                    });
                    pathSolveOpen.Add(nextIdx);
                }
            }

            var reversed = new List<PathNode>();
            int trace = bestIdx;
            while (trace >= 0)
            {
                reversed.Add(pathSolveNodes[trace]);
                trace = pathSolveNodes[trace].Parent;
            }
            reversed.Reverse();

            for (int i = 0; i < reversed.Count; i++)
            {
                pathfinderPoints.Add(reversed[i].Pos);
                pathfinderNormals.Add(reversed[i].Normal);
            }

            if (bestGoalDist <= cellSize * 1.35f)
            {
                Vector3 finalPt = SnapPointToSurface(goal, pathSolveNodes[bestIdx].Normal, mask, out Vector3 finalNorm);
                pathfinderPoints.Add(finalPt);
                pathfinderNormals.Add(finalNorm);
            }

            SmoothPathfinderPoints(mask);
        }

        private static void SmoothPathfinderPoints(LayerMask mask)
        {
            if (pathfinderPoints.Count <= 2)
                return;

            int anchor = 0;
            while (anchor + 2 < pathfinderPoints.Count)
            {
                Vector3 a = pathfinderPoints[anchor];
                Vector3 c = pathfinderPoints[anchor + 2];
                Vector3 delta = c - a;
                float dist = delta.magnitude;
                if (dist > 0.2f && dist < 5.5f && Mathf.Abs(delta.y) < 1.6f && !Physics.SphereCast(a, 0.24f, delta / dist, out _, dist, mask, QueryTriggerInteraction.Ignore))
                {
                    pathfinderPoints.RemoveAt(anchor + 1);
                    pathfinderNormals.RemoveAt(anchor + 1);
                }
                else
                    anchor++;
            }
        }

        private static long QuantizeNode(Vector3 p, float size)
        {
            long x = Mathf.RoundToInt(p.x / size) + 50000L;
            long y = Mathf.RoundToInt(p.y / size) + 50000L;
            long z = Mathf.RoundToInt(p.z / size) + 50000L;
            return (x << 34) ^ (y << 17) ^ z;
        }

        private static Vector3 SnapPointToSurface(Vector3 pos, Vector3 fallbackNormal, LayerMask mask, out Vector3 normal)
        {
            if (FindNearestSurface(pos, -fallbackNormal, 1.5f, mask, out RaycastHit hit))
            {
                normal = hit.normal;
                return hit.point + hit.normal * 0.4f;
            }
            normal = Vector3.up;
            return pos;
        }

        private static Vector3 pathfinderStuckCheckPos;
        private static float pathfinderStuckTimer;
        private static Vector3 pathfinderLastSafePos;
        private static float pathfinderJumpCooldown;
        private static Vector3 pathfinderLastSolvedGoal;

        private static void StepPathfinderRig(Vector3 goal, Vector3? glanceTarget = null)
        {
            VRRig rig = VRRig.LocalRig;
            if (rig == null) return;

            if (!IsInsideMapBounds(pathfinderPos))
            {
                pathfinderPos = IsInsideMapBounds(pathfinderLastSafePos) ? pathfinderLastSafePos : Vector3.zero;
                pathfinderAirVel = Vector3.zero;
                pathfinderNormal = Vector3.up;
            }

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            LayerMask mask = GTPlayer.Instance.locomotionEnabledLayers;

            Vector3 waypoint = pathfinderWaypointIndex < pathfinderPoints.Count
                ? pathfinderPoints[pathfinderWaypointIndex]
                : goal;

            while (Vector3.Distance(pathfinderPos, waypoint) < 0.7f && pathfinderWaypointIndex < pathfinderPoints.Count - 1)
            {
                pathfinderWaypointIndex++;
                waypoint = pathfinderPoints[pathfinderWaypointIndex];
            }

            if (pathfinderWaypointIndex + 1 < pathfinderPoints.Count)
            {
                Vector3 nextWp = pathfinderPoints[pathfinderWaypointIndex + 1];
                if (Vector3.Distance(pathfinderPos, nextWp) < Vector3.Distance(pathfinderPos, waypoint))
                {
                    pathfinderWaypointIndex++;
                    waypoint = nextWp;
                }
            }

            Vector3 toTarget = waypoint - pathfinderPos;
            float remaining = toTarget.magnitude;
            if (remaining < 0.08f)
            {
                rig.transform.position = pathfinderPos;
                return;
            }

            Vector3 rawDir = toTarget / remaining;
            Vector3 horizDir = new Vector3(rawDir.x, 0f, rawDir.z);
            Vector3 desiredNormal = pathfinderNormal;
            Vector3 surfaceAnchor = pathfinderPos;
            bool hasSurfaceAnchor = false;
            bool grounded = false;

            bool climbingUp = rawDir.y > 0.25f || (goal.y - pathfinderPos.y) > 0.9f;
            Vector3 wallProbeDir = horizDir.sqrMagnitude > 0.001f ? horizDir.normalized : -pathfinderNormal;

            bool leavingWall = pathfinderNormal.y < 0.7f && Vector3.Dot(rawDir, pathfinderNormal) > 0.25f;

            if (Physics.Raycast(pathfinderPos, rawDir, out RaycastHit directHit, 0.95f, mask) && directHit.distance > 0.01f && IsPlayableSurface(directHit))
            {
                desiredNormal = directHit.normal;
                surfaceAnchor = directHit.point + directHit.normal * 0.4f;
                hasSurfaceAnchor = true;
                grounded = true;
            }
            else if (climbingUp && Physics.Raycast(pathfinderPos, wallProbeDir, out RaycastHit sideWallHit, 1.05f, mask) && sideWallHit.distance > 0.01f && IsPlayableSurface(sideWallHit))
            {
                desiredNormal = sideWallHit.normal;
                surfaceAnchor = sideWallHit.point + sideWallHit.normal * 0.4f;
                hasSurfaceAnchor = true;
                grounded = true;
            }
            else if (climbingUp && !leavingWall && FindNearestSurface(pathfinderPos, -pathfinderNormal, 1.05f, mask, out RaycastHit climbHit) && climbHit.normal.y < 0.7f)
            {
                desiredNormal = climbHit.normal;
                surfaceAnchor = climbHit.point + climbHit.normal * 0.4f;
                hasSurfaceAnchor = true;
                grounded = true;
            }
            else if (!leavingWall && Physics.Raycast(pathfinderPos, -pathfinderNormal, out RaycastHit surfHit, 1.25f, mask) && surfHit.distance > 0.01f && IsPlayableSurface(surfHit))
            {
                desiredNormal = surfHit.normal;
                surfaceAnchor = surfHit.point + surfHit.normal * 0.4f;
                hasSurfaceAnchor = true;
                grounded = true;
            }
            else if (pathfinderNormal.y < 0.65f &&
                     Physics.Raycast(pathfinderPos + rawDir * 0.55f + Vector3.up * 0.55f, Vector3.down, out RaycastHit ledgeHit, 1.15f, mask) &&
                     ledgeHit.distance > 0.01f && ledgeHit.normal.y > 0.65f && IsPlayableSurface(ledgeHit))
            {
                desiredNormal = ledgeHit.normal;
                surfaceAnchor = ledgeHit.point + ledgeHit.normal * 0.4f;
                hasSurfaceAnchor = true;
                grounded = true;
            }
            else if (!leavingWall && pathfinderNormal.y < 0.65f &&
                     Physics.Raycast(pathfinderPos + pathfinderNormal * 0.25f + rawDir * 0.55f, (-pathfinderNormal + Vector3.down).normalized, out RaycastHit cornerHit, 1.35f, mask) &&
                     cornerHit.distance > 0.01f && IsPlayableSurface(cornerHit))
            {
                desiredNormal = cornerHit.normal;
                surfaceAnchor = cornerHit.point + cornerHit.normal * 0.4f;
                hasSurfaceAnchor = true;
                grounded = true;
            }
            else if (Physics.Raycast(pathfinderPos + Vector3.up * 0.3f, Vector3.down, out RaycastHit floorHit, 1.25f, mask) && floorHit.distance > 0.01f && IsPlayableSurface(floorHit))
            {
                desiredNormal = floorHit.normal;
                surfaceAnchor = floorHit.point + floorHit.normal * 0.4f;
                hasSurfaceAnchor = true;
                grounded = true;
            }
            else if (!leavingWall && FindNearestSurface(pathfinderPos, Vector3.down, 1.15f, mask, out RaycastHit nearHit))
            {
                desiredNormal = nearHit.normal;
                surfaceAnchor = nearHit.point + nearHit.normal * 0.4f;
                hasSurfaceAnchor = true;
                grounded = true;
            }

            if (grounded)
            {
                if (IsInsideMapBounds(pathfinderPos))
                    pathfinderLastSafePos = pathfinderPos;
                pathfinderAirVel = Vector3.zero;
                pathfinderNormal = Vector3.Slerp(pathfinderNormal, desiredNormal, dt * 14f).normalized;

                if (hasSurfaceAnchor)
                    pathfinderPos += Vector3.Project(surfaceAnchor - pathfinderPos, desiredNormal) * Mathf.Clamp01(dt * 14f);

                Vector3 moveDir = (desiredNormal.y < 0.7f && Vector3.Dot(rawDir, desiredNormal) > 0.25f)
                    ? rawDir
                    : Vector3.ProjectOnPlane(rawDir, desiredNormal);
                if (moveDir.sqrMagnitude < 0.01f)
                    moveDir = Vector3.ProjectOnPlane((goal - pathfinderPos), desiredNormal);
                if (moveDir.sqrMagnitude < 0.01f && climbingUp)
                    moveDir = Vector3.ProjectOnPlane(Vector3.up, desiredNormal);
                if (moveDir.sqrMagnitude < 0.001f)
                    moveDir = rawDir;
                else
                    moveDir.Normalize();

                pathfinderWalkPhase += dt * 10f;
                pathfinderLastMoveDir = moveDir;
                float moveStep = Mathf.Min(6.0f * dt, Mathf.Max(remaining, 0.25f));
                bool needStepHop = Time.time >= pathfinderJumpCooldown && desiredNormal.y > 0.7f &&
                    ((waypoint.y - pathfinderPos.y > 0.4f && waypoint.y - pathfinderPos.y < 2.2f) ||
                     !Physics.Raycast(pathfinderPos + moveDir * 0.65f, -pathfinderNormal, 1.35f, mask));
                if (needStepHop)
                {
                    pathfinderJumpCooldown = Time.time + 0.55f;
                    pathfinderAirVel = moveDir * 4.8f + Vector3.up * 4.4f;
                    pathfinderPos += pathfinderAirVel * dt;
                    grounded = false;
                }
                else
                {
                    if (Physics.Raycast(pathfinderPos, moveDir, out RaycastHit blockHit, moveStep + 0.18f, mask) && blockHit.distance > 0.01f)
                    {
                        desiredNormal = blockHit.normal;
                        Vector3 slide = Vector3.ProjectOnPlane(rawDir, blockHit.normal);
                        if (slide.sqrMagnitude < 0.01f)
                            slide = Vector3.ProjectOnPlane(Vector3.up, blockHit.normal);
                        if (slide.sqrMagnitude > 0.001f)
                            moveDir = slide.normalized;
                        if (blockHit.distance < 0.28f)
                            pathfinderPos = blockHit.point + blockHit.normal * 0.38f;
                    }
                    pathfinderPos += moveDir * moveStep;
                }

                pathfinderStuckTimer += dt;
                if (pathfinderStuckTimer >= 0.35f)
                {
                    if (Vector3.Distance(pathfinderPos, pathfinderStuckCheckPos) < 0.22f && remaining > 0.6f)
                    {
                        pathfinderPos += (desiredNormal * 0.25f + Vector3.up * 0.25f + rawDir * 0.2f);
                        pathfinderNextSolve = 0f;
                    }
                    pathfinderStuckCheckPos = pathfinderPos;
                    pathfinderStuckTimer = 0f;
                }
            }
            else
            {
                pathfinderNormal = Vector3.Slerp(pathfinderNormal, Vector3.up, dt * 6f).normalized;
                pathfinderAirVel += Physics.gravity * dt;
                if (pathfinderAirVel.magnitude > 35f)
                    pathfinderAirVel = pathfinderAirVel.normalized * 35f;

                Vector3 horizDesired = new Vector3(rawDir.x, 0f, rawDir.z);
                if (horizDesired.sqrMagnitude > 0.001f)
                {
                    horizDesired = horizDesired.normalized * 4.2f;
                    pathfinderAirVel.x = Mathf.Lerp(pathfinderAirVel.x, horizDesired.x, dt * 2.5f);
                    pathfinderAirVel.z = Mathf.Lerp(pathfinderAirVel.z, horizDesired.z, dt * 2.5f);
                }

                Vector3 disp = pathfinderAirVel * dt;
                float dispMag = disp.magnitude;
                if (dispMag > 0.0001f && Physics.Raycast(pathfinderPos, disp / dispMag, out RaycastHit landHit, dispMag + 0.38f, mask) && landHit.distance > 0.01f)
                {
                    pathfinderPos = landHit.point + landHit.normal * 0.4f;
                    pathfinderNormal = landHit.normal;
                    pathfinderAirVel = Vector3.zero;
                    grounded = true;
                }
                else
                {
                    pathfinderPos += disp;
                }
            }

            float strideBounce = grounded ? Mathf.Abs(Mathf.Sin(pathfinderWalkPhase)) * 0.08f : 0f;
            Vector3 forward = Vector3.ProjectOnPlane(rawDir, pathfinderNormal);
            if (forward.sqrMagnitude < 0.001f)
                forward = Vector3.ProjectOnPlane(Vector3.up, pathfinderNormal);
            if (forward.sqrMagnitude < 0.001f)
                forward = Vector3.ProjectOnPlane(rig.transform.forward, pathfinderNormal);
            if (forward.sqrMagnitude < 0.001f)
                forward = Vector3.forward;
            forward.Normalize();

            Quaternion targetRot = Quaternion.LookRotation(forward, pathfinderNormal);
            rig.transform.rotation = Quaternion.Slerp(rig.transform.rotation, targetRot, dt * 12f);
            rig.transform.position = pathfinderPos + pathfinderNormal * strideBounce;

            if (rig.head != null && rig.head.rigTarget != null)
            {
                int lookIdx = Mathf.Min(pathfinderWaypointIndex + 2, Mathf.Max(0, pathfinderPoints.Count - 1));
                Vector3 lookAtPos = pathfinderPoints.Count > 0 ? pathfinderPoints[lookIdx] : goal;
                if (glanceTarget.HasValue && Mathf.Sin(Time.time * 3.5f) > 0.65f)
                    lookAtPos = glanceTarget.Value;

                Vector3 toLook = lookAtPos - rig.head.rigTarget.position;
                Quaternion headLook = toLook.sqrMagnitude > 0.001f
                    ? Quaternion.LookRotation(toLook.normalized, pathfinderNormal)
                    : targetRot;
                rig.head.rigTarget.rotation = Quaternion.Slerp(rig.head.rigTarget.rotation, headLook, dt * 12f);
            }

            Vector3 right = Vector3.Cross(pathfinderNormal, forward).normalized;
            PlaceGorillaHand(rig.leftHand, pathfinderPos, forward, -right, pathfinderNormal, targetRot, pathfinderWalkPhase, mask);
            PlaceGorillaHand(rig.rightHand, pathfinderPos, forward, right, pathfinderNormal, targetRot, pathfinderWalkPhase + Mathf.PI, mask);

            if (followPathfinder && GorillaTagger.Instance != null && GorillaTagger.Instance.bodyCollider != null && IsInsideMapBounds(rig.transform.position))
            {
                Vector3 delta = rig.transform.position - GorillaTagger.Instance.bodyCollider.transform.position;
                if (IsFiniteVec(delta) && delta.sqrMagnitude < 2500f)
                    GorillaTagger.Instance.transform.position += delta;
                if (GorillaTagger.Instance.rigidbody != null)
                    GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
            }
        }

        private static void PlaceGorillaHand(VRMap hand, Vector3 bodyPos, Vector3 forward, Vector3 side, Vector3 normal, Quaternion rot, float phase, LayerMask mask)
        {
            if (hand == null || hand.rigTarget == null) return;
            float swing = Mathf.Sin(phase);
            float lift = Mathf.Max(0f, Mathf.Cos(phase)) * 0.16f;
            Vector3 probeOrigin = bodyPos + side * 0.28f + forward * (0.24f + swing * 0.25f) + normal * 0.25f;

            Vector3 handPos;
            if (Physics.Raycast(probeOrigin, -normal, out RaycastHit hit, 1.1f, mask))
                handPos = hit.point + hit.normal * (0.04f + lift);
            else
                handPos = bodyPos + side * 0.28f + forward * (0.24f + swing * 0.25f) - normal * (0.28f - lift);

            hand.rigTarget.position = Vector3.Lerp(hand.rigTarget.position, handPos, Time.deltaTime * 22f);
            hand.rigTarget.rotation = rot;
        }

        private static void DrawPathfinderLine()
        {
            if (hidePathfinderLaser || pathfinderPoints.Count < 2)
            {
                if (pathfinderLine != null)
                    pathfinderLine.gameObject.SetActive(false);
                return;
            }

            if (pathfinderLine == null)
            {
                GameObject obj = new GameObject("iiMenu_PathfinderLine");
                pathfinderLine = obj.AddComponent<LineRenderer>();
                Shader shader = Shader.Find("GUI/Text Shader") ?? Shader.Find("Sprites/Default");
                if (shader != null)
                    pathfinderLine.material = new Material(shader);
                pathfinderLine.startWidth = 0.03f;
                pathfinderLine.endWidth = 0.03f;
                pathfinderLine.numCapVertices = 4;
                pathfinderLine.numCornerVertices = 4;
                pathfinderLine.useWorldSpace = true;
            }

            pathfinderLine.gameObject.SetActive(true);
            pathfinderLine.positionCount = pathfinderPoints.Count;
            for (int i = 0; i < pathfinderPoints.Count; i++)
                pathfinderLine.SetPosition(i, pathfinderPoints[i]);

            int keyCount = Mathf.Min(8, pathfinderNormals.Count);
            GradientColorKey[] colorKeys = new GradientColorKey[keyCount];
            GradientAlphaKey[] alphaKeys = { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.95f, 1f) };

            for (int i = 0; i < keyCount; i++)
            {
                int idx = keyCount == 1 ? 0 : Mathf.RoundToInt((float)i / (keyCount - 1) * (pathfinderNormals.Count - 1));
                float slope = Vector3.Angle(Vector3.up, pathfinderNormals[idx]);
                Color c;
                if (slope < 22f)
                    c = new Color(0.1f, 0.95f, 0.55f);
                else if (slope < 60f)
                    c = new Color(1f, 0.78f, 0.1f);
                else
                    c = new Color(1f, 0.2f, 0.55f);

                float t = keyCount == 1 ? 0f : (float)i / (keyCount - 1);
                colorKeys[i] = new GradientColorKey(c, t);
            }

            Gradient gradient = new Gradient();
            gradient.SetKeys(colorKeys, alphaKeys);
            pathfinderLine.colorGradient = gradient;
        }

        private static Vector3[] cachedBranchPositions;
        private static bool branchHelperWasAirborne;
        private static float branchHelperDampCooldown;

        public static void BranchHelper()
        {
            if (GTPlayer.Instance == null || GorillaTagger.Instance?.rigidbody == null)
                return;

            Rigidbody rb = GorillaTagger.Instance.rigidbody;
            bool touching = GTPlayer.Instance.IsHandTouching(true) || GTPlayer.Instance.IsHandTouching(false);

            if (touching)
            {
                if (branchHelperWasAirborne && Time.time > branchHelperDampCooldown)
                {
                    Vector3 v = rb.linearVelocity;
                    if (v.y > 0.2f && GorillaTagger.Instance.bodyCollider.transform.position.y > 2.2f)
                    {
                        rb.linearVelocity = new Vector3(v.x, v.y * 0.65f, v.z);
                        branchHelperDampCooldown = Time.time + 0.35f;
                    }
                }
                branchHelperWasAirborne = false;
                return;
            }

            branchHelperWasAirborne = true;
            if (rb.linearVelocity.y > -0.45f)
                return;

            Vector3 bodyPos = GorillaTagger.Instance.bodyCollider.transform.position;
            Vector3 lHand = ControllerUtilities.GetTrueLeftHand().position;
            Vector3 rHand = ControllerUtilities.GetTrueRightHand().position;
            Vector3 midHand = (lHand + rHand) * 0.5f;

            Vector3 targetPoint = Vector3.zero;
            float bestHoriz = 1.15f;
            bool found = false;

            Vector3[] branches = GetAllTreeBranchPositions();
            if (branches != null)
            {
                for (int i = 0; i < branches.Length; i++)
                {
                    Vector3 bp = branches[i];
                    float dy = midHand.y - bp.y;
                    if (dy < -0.15f || dy > 1.05f)
                        continue;

                    float hx = bp.x - midHand.x;
                    float hz = bp.z - midHand.z;
                    float hDist = Mathf.Sqrt(hx * hx + hz * hz);
                    if (hDist > 0.18f && hDist < bestHoriz)
                    {
                        bestHoriz = hDist;
                        targetPoint = bp;
                        found = true;
                    }
                }
            }

            if (!found && bodyPos.y > 2.2f)
            {
                LayerMask mask = GTPlayer.Instance.locomotionEnabledLayers;
                if (Physics.SphereCast(midHand + Vector3.up * 0.1f, 0.35f, Vector3.down, out RaycastHit hit, 1.05f, mask, QueryTriggerInteraction.Ignore) &&
                    !IsLeafHit(hit.collider) && hit.normal.y > 0.45f && hit.point.y > 2.0f)
                {
                    targetPoint = hit.point;
                    found = true;
                }
            }

            if (found)
            {
                Vector3 horizDelta = new Vector3(targetPoint.x - midHand.x, 0f, targetPoint.z - midHand.z);
                float mag = horizDelta.magnitude;
                if (mag > 0.16f)
                {
                    float strength = Mathf.Lerp(2.4f, 4.8f, Mathf.Clamp01(mag / 1.1f));
                    rb.AddForce((horizDelta / mag) * strength, ForceMode.Acceleration);
                }
            }
        }

        public static void LucioWallAssist()
        {
            if (GTPlayer.Instance == null || GorillaTagger.Instance?.rigidbody == null)
                return;
            if (!leftGrab && !rightGrab)
                return;

            Vector3 vel = GorillaTagger.Instance.rigidbody.linearVelocity;
            if (vel.sqrMagnitude < 4.8f)
                return;

            LayerMask mask = GTPlayer.Instance.locomotionEnabledLayers;
            Vector3 handPos = rightGrab ? ControllerUtilities.GetTrueRightHand().position : ControllerUtilities.GetTrueLeftHand().position;
            Vector3 probeDir = -GTPlayer.Instance.lastHitInfoHand.normal;
            if (probeDir.sqrMagnitude < 0.1f)
                probeDir = Vector3.Cross(vel, Vector3.up).normalized;

            if (Physics.Raycast(handPos, probeDir, out RaycastHit hit, 0.4f, mask, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < 0.6f)
            {
                GorillaTagger.Instance.rigidbody.AddForce(hit.normal * -3.5f - Physics.gravity * 0.45f, ForceMode.Acceleration);
            }
        }
    }
}

