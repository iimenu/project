/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using ExitGames.Client.Photon;
using GorillaExtensions;
using GorillaGameModes;
using GorillaLocomotion;
using GorillaLocomotion.Gameplay;
using GorillaNetworking;
using GorillaTagScripts;
using GorillaTagScripts.VirtualStumpCustomMaps;
using iiMenu.Classes.Menu;
using iiMenu.Extensions;
using iiMenu.Managers;
using iiMenu.Menu;
using iiMenu.Patches.Menu;
using iiMenu.Patches.Safety;
using iiMenu.Utilities;
using Ionic.Zlib;
using Photon.Pun;
using Photon.Realtime;
using Photon.Voice;
using Photon.Voice.PUN;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using static iiMenu.Menu.Main;
using static iiMenu.Utilities.AssetUtilities;
using static iiMenu.Utilities.GameModeUtilities;
using static iiMenu.Utilities.RandomUtilities;
using static iiMenu.Utilities.RigUtilities;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using JoinType = GorillaNetworking.JoinType;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;
using Input = iiMenu.Input;

namespace iiMenu.Mods
{
    public static class Overpowered
    {
        public static void SetGuardianTarget(NetPlayer target)
        {
            if (!NetworkSystem.Instance.IsMasterClient) { NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client."); return; }
            GorillaGuardianManager guardianManager = (GorillaGuardianManager)GorillaGameManager.instance;
            if (guardianManager.IsPlayerGuardian(target))
                return;
            
            foreach (TappableGuardianIdol tgi in GetAllType<TappableGuardianIdol>())
            {
                if (tgi.manager && tgi.manager.photonView && !tgi.isChangingPositions)
                {
                    GorillaGuardianZoneManager zoneManager = tgi.zoneManager;
                    if (zoneManager.IsZoneValid() && tgi.manager && zoneManager.CurrentGuardian == null)
                    {
                        zoneManager.SetGuardian(target);
                        return;
                    }
                }
            }
        }

        public static void GuardianSelf() =>
            SetGuardianTarget(PhotonNetwork.LocalPlayer);

        private static float guardianDelay;
        public static void GuardianGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true) && Time.time > guardianDelay)
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        SetGuardianTarget(GetPlayerFromVRRig(gunTarget));
                        guardianDelay = Time.time + 0.1f;
                    }
                }
            }
        }

        public static void GuardianAll()
        {
            if (NetworkSystem.Instance.IsMasterClient)
            {
                int i = 0;
                foreach (var gorillaGuardianZoneManager in GorillaGuardianZoneManager.zoneManagers.Where(gorillaGuardianZoneManager => gorillaGuardianZoneManager.enabled && gorillaGuardianZoneManager.IsZoneValid()))
                {
                    gorillaGuardianZoneManager.SetGuardian(PhotonNetwork.PlayerList[i]);
                    i++;
                }
            }
            
        }

        public static void UnguardianSelf()
        {
            if (NetworkSystem.Instance.IsMasterClient)
            {
                foreach (var gorillaGuardianZoneManager in GorillaGuardianZoneManager.zoneManagers.Where(gorillaGuardianZoneManager => gorillaGuardianZoneManager.enabled && gorillaGuardianZoneManager.IsZoneValid()).Where(gorillaGuardianZoneManager => gorillaGuardianZoneManager.CurrentGuardian == NetworkSystem.Instance.LocalPlayer))
                    gorillaGuardianZoneManager.SetGuardian(null);
            }
            
        }

        public static void UnguardianGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true) && Time.time > guardianDelay)
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        if (NetworkSystem.Instance.IsMasterClient)
                        {
                            foreach (var gorillaGuardianZoneManager in GorillaGuardianZoneManager.zoneManagers.Where(gorillaGuardianZoneManager => gorillaGuardianZoneManager.enabled && gorillaGuardianZoneManager.IsZoneValid()).Where(gorillaGuardianZoneManager => gorillaGuardianZoneManager.CurrentGuardian == GetPlayerFromVRRig(gunTarget)))
                                gorillaGuardianZoneManager.SetGuardian(null);
                        }
                        
                        guardianDelay = Time.time + 0.1f;
                    }
                }
            }
        }

        public static void UnguardianAll()
        {
            if (NetworkSystem.Instance.IsMasterClient)
            {
                foreach (var gorillaGuardianZoneManager in GorillaGuardianZoneManager.zoneManagers.Where(gorillaGuardianZoneManager => gorillaGuardianZoneManager.enabled && gorillaGuardianZoneManager.IsZoneValid()))
                    gorillaGuardianZoneManager.SetGuardian(null);
            }
            
        }

        public static void SetPlayerColors(Dictionary<int, int> colors) // ActorNumber : Team // 0 = Blue, 1 = Red, -1 = None
        {
            var filteredPlayers = NetworkSystem.Instance.AllNetPlayers
                .Where(p => colors.ContainsKey(p.ActorNumber));
            MonkeBallGame.Instance.photonView.RPC(
                "RequestSetGameStateRPC",
                RpcTarget.All,
                (int)MonkeBallGame.GameState.Playing,
                PhotonNetwork.Time + (MonkeBallGame.Instance.gameDuration - 1f),
                filteredPlayers.Select(p => p.ActorNumber).ToArray(),
                filteredPlayers.Select(p => colors[p.ActorNumber]).ToArray(),
                new int[MonkeBallGame.Instance.team.Count],
                MonkeBallGame.Instance.startingBalls
                    .Select(ball => BitPackUtils.PackHandPosRotForNetwork(ball.transform.position, ball.transform.rotation))
                    .ToArray(),
                MonkeBallGame.Instance.startingBalls
                    .Select(ball => BitPackUtils.PackWorldPosForNetwork(ball.gameBall.GetVelocity()))
                    .ToArray()
            );
        }

        private static float playerColorDelay;
        public static void SetColorSelf(int color) =>
            SetPlayerColors(new Dictionary<int, int> { { NetworkSystem.Instance.LocalPlayer.ActorNumber, color } });

        public static void SetColorGun(int color)
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true) && Time.time > playerColorDelay)
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        playerColorDelay = Time.time + 0.1f;
                        if (PhotonNetwork.IsMasterClient)
                            SetPlayerColors(new Dictionary<int, int> { { GetPlayerFromVRRig(gunTarget).ActorNumber, color } });
                        else
                            NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
                    }
                }
            }
        }

        public static void SetColorAll(int color)
        {
            if (PhotonNetwork.IsMasterClient)
                SetPlayerColors(NetworkSystem.Instance.AllNetPlayers.ToDictionary(p => p.ActorNumber, p => color));
            else
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
        }

        public static void StrobeColorSelf()
        {
            if (Time.time > playerColorDelay)
            {
                playerColorDelay = Time.time + 0.1f;
                if (NetworkSystem.Instance.IsMasterClient)
                    SetColorSelf(Time.time % 0.2f > 0.1f ? 1 : 0);
                else
                    NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
            }
        }

        public static void StrobeColorGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > playerColorDelay)
                    {
                        playerColorDelay = Time.time + 0.1f;
                        if (NetworkSystem.Instance.IsMasterClient)
                            SetPlayerColors(new Dictionary<int, int> { { GetPlayerFromVRRig(lockTarget).ActorNumber, Time.time % 0.2f > 0.1f ? 1 : 0 } });
                        else
                            NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && !gunTarget.IsTagged())
                    {
                        if (PhotonNetwork.IsMasterClient)
                        {
                            gunLocked = true;
                            lockTarget = gunTarget;
                        }
                    }
                }
            }
            else
            {
                if (gunLocked)
                    gunLocked = false;
            }
        }

        public static void StrobeColorAll()
        {
            if (Time.time > playerColorDelay)
            {
                playerColorDelay = Time.time + 0.1f;
                if (NetworkSystem.Instance.IsMasterClient)
                    SetColorAll(Time.time % 0.2f > 0.1f ? 1 : 0);
                else
                    NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
            }
        }

        private static readonly Dictionary<VRRig, int> materialState = new Dictionary<VRRig, int>();
        public static float materialDelay;
        public static void MaterialTarget(VRRig rig)
        {
            if (!NetworkSystem.Instance.IsMasterClient)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
                return;
            }
                
            NetPlayer player = GetPlayerFromVRRig(rig);
            materialState.TryGetValue(rig, out var state);

            state++;
            state %= 6;

            if (GorillaGameManager.instance.GameType() == GameModeType.Casual)
            {
                if (state < 4)
                    state = 4;
            }

            materialState[rig] = state;

            switch (state)
            {
                case 0:
                    AddInfected(player);
                    break;
                case 1:
                    RemoveInfected(player);
                    break;
                case 2:
                    AddRock(player);
                    break;
                case 3:
                    RemoveRock(player);
                    break;
                case 4:
                    SetPlayerColors(new Dictionary<int, int> { { player.ActorNumber, 0 } });
                    break;
                case 5:
                    SetPlayerColors(new Dictionary<int, int> { { player.ActorNumber, 1 } });
                    break;
            }
        }

        public static void MaterialGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (!NetworkSystem.Instance.IsMasterClient)
                        NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
                    else
                    {
                        if (Time.time > materialDelay)
                        {
                            materialDelay = Time.time + 0.1f;
                            MaterialTarget(lockTarget);
                        }
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && !gunTarget.IsTagged())
                    {
                        if (PhotonNetwork.IsMasterClient)
                        {
                            gunLocked = true;
                            lockTarget = gunTarget;
                        }
                    }
                }
            }
            else
            {
                if (gunLocked)
                    gunLocked = false;
            }
        }

        public static void MaterialAll()
        {
            if (Time.time > materialDelay)
            {
                materialDelay = Time.time + 0.1f;
                foreach (VRRig rig in VRRigCache.ActiveRigs)
                    MaterialTarget(rig);
            }
        }

        private static float guardianSpazDelay;
        private static bool guardianSpazToggle;
        public static void GuardianSpaz()
        {
            if (Time.time > guardianSpazDelay)
            {
                guardianSpazDelay = Time.time + 0.1f;
                guardianSpazToggle = !guardianSpazToggle;
                if (guardianSpazToggle)
                    GuardianAll();
                else
                    UnguardianAll();
            }
        }

        public static float alwaysGuardianDelay;
        public static void AlwaysGuardian()
        {
            if (PhotonNetwork.InRoom)
            {
                if (GorillaGameManager.instance.GameType() != GameModeType.Guardian)
                    return;

                if (NetworkSystem.Instance.IsMasterClient)
                {
                    if (!VRRig.LocalRig.enabled)
                        VRRig.LocalRig.enabled = true;
                    GorillaGuardianManager guardianManager = (GorillaGuardianManager)GorillaGameManager.instance;
                    if (!guardianManager.IsPlayerGuardian(PhotonNetwork.LocalPlayer))
                        SetGuardianTarget(PhotonNetwork.LocalPlayer);
                }
                else
                {
                    GorillaGuardianManager guardianManager = (GorillaGuardianManager)GorillaGameManager.instance;
                    foreach (TappableGuardianIdol tgi in GetAllType<TappableGuardianIdol>())
                    {
                        if (tgi.manager && tgi.manager.photonView && !tgi.isChangingPositions)
                        {
                            GorillaGuardianZoneManager zoneManager = tgi.zoneManager;
                            if (!guardianManager.IsPlayerGuardian(NetworkSystem.Instance.LocalPlayer) && zoneManager.IsZoneValid() && tgi.manager)
                            {
                                VRRig.LocalRig.enabled = false;
                                VRRig.LocalRig.transform.position = tgi.transform.position + RandomVector3(0.1f);
                                VRRig.LocalRig.leftHand.rigTarget.transform.position = tgi.transform.position;
                                VRRig.LocalRig.rightHand.rigTarget.transform.position = tgi.transform.position;

                                if (Time.time > alwaysGuardianDelay)
                                {
                                    alwaysGuardianDelay = Time.time + (zoneManager._currentActivationTime >= zoneManager.requiredActivationTime - 1f ? 0f : 0.2f);
                                    tgi.OnTap(Random.Range(0f, 1f));
                                    RPCProtection();
                                }
                            }
                        }
                        else
                            VRRig.LocalRig.enabled = true;
                    }
                }
            }
        }

        public static float guardianProtectorDelay;
        public static void GuardianProtector()
        {
            if (PhotonNetwork.InRoom)
            {
                GorillaGuardianManager manager = (GorillaGuardianManager)GorillaGameManager.instance;

                if (!manager.IsPlayerGuardian(PhotonNetwork.LocalPlayer)) return;
                foreach (TappableGuardianIdol tgi in GetAllType<TappableGuardianIdol>())
                {
                    if (!tgi.manager || !tgi.manager.photonView) continue;
                    foreach (var rig in VRRigCache.ActiveRigs.Where(rig => !rig.isLocal && Vector3.Distance(rig.transform.position, tgi.transform.position) < 2f && Time.time > guardianProtectorDelay))
                    {
                        BetaSetVelocityPlayer(GetPlayerFromVRRig(rig), (rig.transform.position - tgi.transform.position).normalized * 50f);
                        guardianProtectorDelay = Time.time + 0.1f;
                    }
                }
            }
        }

        public static void GuardianKickTarget(NetPlayer target)
        {
            if (Time.time > crashAllDelay)
            {
                crashAllDelay = Time.time + 0.1f;
                VRRig rig = GetVRRigFromPlayer(target);
                BetaSetVelocityPlayer(target, rig.transform.position.z < -28.5f ? (new Vector3(-47.82025f, 6.460508f, -29.04836f) - rig.transform.position).normalized * 50f : rig.transform.position.z < -23f ? new Vector3(-50f, 0f, 50f) : Vector3.left * 50f);
                RPCProtection();
            }
        }

        private static float crashAllDelay;
        public static void GuardianKickGun() { }

        public static void GuardianKickAll() { }

        public static void CrashPlayer(NetPlayer target) { }

        public static void GuardianCrashGun() { }

        public static void GuardianCrashAll() { }

        public static void DriverStatus(bool locked)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                // CustomMapsTerminal.instance.mapTerminalNetworkObject.SendRPC("SetTerminalControlStatus_RPC", true, locked, PhotonNetwork.LocalPlayer.ActorNumber);
            }
            else
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
        }

        private static float spazDriverDelay;
        public static void SpazDriver()
        {
            if (PhotonNetwork.IsMasterClient)
            {
                if (Time.time > spazDriverDelay)
                {
                    spazDriverDelay = Time.time + 0.1f;
                    // CustomMapsTerminal.instance.mapTerminalNetworkObject.SendRPC("SetTerminalControlStatus_RPC", true, true, PhotonNetwork.LocalPlayer.ActorNumber);
                    // CustomMapsTerminal.instance.mapTerminalNetworkObject.SendRPC("SetTerminalControlStatus_RPC", true, false, PhotonNetwork.LocalPlayer.ActorNumber);
                }
            }
        }

        public static void DriverStatusGun(bool locked)
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (PhotonNetwork.IsMasterClient)
                    {
                        // CustomMapsTerminal.instance.mapTerminalNetworkObject.SendRPC("SetTerminalControlStatus_RPC", true, locked, lockTarget.GetPlayer().ActorNumber);
                    }
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void SpazDriverStatusGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (PhotonNetwork.IsMasterClient)
                    {
                        if (Time.time > spazDriverDelay)
                        {
                            spazDriverDelay = Time.time + 0.1f;
                            // CustomMapsTerminal.instance.mapTerminalNetworkObject.SendRPC("SetTerminalControlStatus_RPC", true, true, lockTarget.GetPlayer().ActorNumber);
                            // CustomMapsTerminal.instance.mapTerminalNetworkObject.SendRPC("SetTerminalControlStatus_RPC", true, false, lockTarget.GetPlayer().ActorNumber);
                        }
                    }
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void BecomeDriver()
        {
            if (PhotonNetwork.IsMasterClient)
            {
                // CustomMapsTerminal.instance.mapTerminalNetworkObject.SendRPC("SetTerminalControlStatus_RPC", true, true, PhotonNetwork.LocalPlayer.ActorNumber);
            }
            else
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
                return;
            }

            // CustomMapsTerminal.instance.mapTerminalNetworkObject.photonView.OwnerActorNr = PhotonNetwork.LocalPlayer.ActorNumber;
        }

        public static void VirtualStumpKickGun() { }

        public static void VirtualStumpKickAll() { }

        public const int ItemCrashCount = 500;

        public static int masterVisualizationType;
        public static void MasterVisualizationType(bool positive = true)
        {
            string[] visualizationTypes = {
                "Sphere",
                "Cube",
                "Tracer"
            };

            if (positive)
                masterVisualizationType++;
            else
                masterVisualizationType--;

            masterVisualizationType %= visualizationTypes.Length;
            if (masterVisualizationType < 0)
                masterVisualizationType = visualizationTypes.Length - 1;

            Buttons.GetIndex("Master Visualization Type").overlapText = "Master Visualization Type <color=grey>[</color><color=green>" + visualizationTypes[masterVisualizationType] + "</color><color=grey>]</color>";
        }

        public static void VisualizeMasterClient()
        {
            if (Visuals.DoPerformanceCheck())
                return;

            if (NetworkSystem.Instance.IsMasterClient)
                return;

            VRRig rig = NetworkSystem.Instance.MasterClient.VRRig();
            if (rig == null)
                return;

            long visualizeId = 2017928;
            switch (masterVisualizationType)
            {
                case 0:
                    Visuals.VisualizeAura(rig.transform.position, 0.15f, Color.blue, visualizeId);
                    break;
                case 1:
                    Visuals.VisualizeCube(rig.transform.position, Quaternion.Euler(Time.time * 90, Time.time * 60, Time.time * 30), new Vector3(0.3f, 0.3f, 0.3f), Color.blue);
                    break;
                case 2:
                    LineRenderer line = Visuals.GetLineRender();

                    line.startColor = Color.blue;
                    line.endColor = Color.blue;
                    float width = 0.025f;
                    line.startWidth = width;
                    line.endWidth = width;
                    line.SetPosition(0, rig.transform.position);
                    line.SetPosition(1, GorillaTagger.Instance.rightHandTransform.position);
                    break;
            }
        }

        public static void VirtualStumpCrashGun() { }

        public static void VirtualStumpCrashAll() { }

        public static void GhostReactorCrashGun() { }

        public static void GhostReactorCrashAll() { }

        public static void SuperInfectionCrashGun() { }

        public static void SuperInfectionCrashAll() { }

        public static void SuperInfectionBreakAudioGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    CreateItem(lockTarget.GetPlayer(), GadgetByName["WristJetGadgetPropellor"], lockTarget.transform.position, RandomQuaternion(), Vector3.zero, Vector3.zero, 0L, ManagerRegistry.SuperInfection.GameEntityManager);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void SuperInfectionBreakAudioAll() =>
            CreateItem(RpcTarget.Others, GadgetByName["WristJetGadgetPropellor"], GorillaTagger.Instance.bodyCollider.transform.position, RandomQuaternion(), Vector3.zero, Vector3.zero, 0L, ManagerRegistry.SuperInfection.GameEntityManager);

        private static float breakMovementDelay;
        public static void BreakMovement(NetPlayer target)
        {
            if (target == null || !PhotonNetwork.InRoom || Time.time < breakMovementDelay)
                return;

            breakMovementDelay = Time.time + 0.15f;

            if (NetworkSystem.Instance.IsMasterClient)
            {
                RoomSystem.SendStatusEffectToPlayer(RoomSystem.StatusEffects.TaggedTime, target);
                RPCProtection();
            }
            else
            {
                GameEntityManager gameEntityManager = GameEntityManager.activeManager ?? ManagerRegistry.GhostReactor.GameEntityManager ?? ManagerRegistry.SuperInfection.GameEntityManager;
                if (gameEntityManager != null && gameEntityManager.IsAuthorityPlayer(PhotonNetwork.LocalPlayer))
                {
                    GameEntity entity = gameEntityManager.entities.FirstOrDefault(e => e != null && e.isActiveAndEnabled);
                    int netId = entity != null ? entity.GetNetId() : gameEntityManager.CreateTypeNetId(ObjectByName.Values.FirstOrDefault());
                    if (entity == null)
                        CreateItem(RpcTarget.All, ObjectByName.Values.FirstOrDefault(), Vector3.zero, Quaternion.identity, Vector3.zero, Vector3.zero, 0L, gameEntityManager);

                    long packedPosRot = BitPackUtils.PackHandPosRotForNetwork(Vector3.zero, Quaternion.identity);
                    Player player = NetPlayerToPlayer(target);
                    gameEntityManager.photonView.RPC("GrabEntityRPC", RpcTarget.All, netId, true, packedPosRot, player);
                    gameEntityManager.photonView.RPC("GrabEntityRPC", RpcTarget.All, netId, false, packedPosRot, player);
                    RPCProtection();
                }
                else
                    NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You need to be master client or have zone authority.");
            }
        }

        public static void BreakMovement(Player target) =>
            BreakMovement(NetworkSystem.Instance.GetPlayer(target.ActorNumber));

        public static void FixMovement(NetPlayer target)
        {
            if (target == null || !PhotonNetwork.InRoom || Time.time < breakMovementDelay)
                return;

            breakMovementDelay = Time.time + 0.15f;

            if (NetworkSystem.Instance.IsMasterClient)
            {
                RoomSystem.SendStatusEffectToPlayer(RoomSystem.StatusEffects.UnTagged, target);
                RPCProtection();
            }
            else
            {
                GameEntityManager gameEntityManager = GameEntityManager.activeManager ?? ManagerRegistry.GhostReactor.GameEntityManager ?? ManagerRegistry.SuperInfection.GameEntityManager;
                if (gameEntityManager != null && gameEntityManager.IsAuthorityPlayer(PhotonNetwork.LocalPlayer))
                {
                    Player player = NetPlayerToPlayer(target);
                    foreach (GameEntity entity in gameEntityManager.entities.Where(e => e != null && e.heldByActorNumber == player.ActorNumber))
                    {
                        int netId = entity.GetNetId();
                        gameEntityManager.photonView.RPC("ThrowEntityRPC", RpcTarget.All, netId, true, entity.transform.position, entity.transform.rotation, Vector3.zero, Vector3.zero, player, PhotonNetwork.Time);
                        gameEntityManager.photonView.RPC("ThrowEntityRPC", RpcTarget.All, netId, false, entity.transform.position, entity.transform.rotation, Vector3.zero, Vector3.zero, player, PhotonNetwork.Time);
                    }
                    RPCProtection();
                }
                else
                    NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You need to be master client or have zone authority.");
            }
        }

        public static void FixMovement(Player target) =>
            FixMovement(NetworkSystem.Instance.GetPlayer(target.ActorNumber));

        public static void FixMovementSelf()
        {
            GTPlayer.Instance.disableMovement = false;
            if (GameBallPlayerLocal.instance != null)
                GameBallPlayerLocal.instance.ClearAllGrabbed();
            if (GamePlayerLocal.instance != null)
            {
                GamePlayerLocal.instance.ClearGrabbed(0);
                GamePlayerLocal.instance.ClearGrabbed(1);
            }
        }

        public static void BreakMovementGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null && Time.time > breakMovementDelay)
                    BreakMovement(GetPlayerFromVRRig(lockTarget));

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void BreakMovementAll()
        {
            if (Time.time < breakMovementDelay)
                return;

            breakMovementDelay = Time.time + 0.15f;

            if (NetworkSystem.Instance.IsMasterClient)
            {
                RoomSystem.SendStatusEffectAll(RoomSystem.StatusEffects.TaggedTime);
                RPCProtection();
            }
            else
            {
                foreach (Player player in PhotonNetwork.PlayerListOthers)
                    BreakMovement(player);
            }
        }

        public static void FixMovementGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null && Time.time > breakMovementDelay)
                    FixMovement(GetPlayerFromVRRig(lockTarget));

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void FixMovementAll()
        {
            if (Time.time < breakMovementDelay)
                return;

            breakMovementDelay = Time.time + 0.15f;

            if (NetworkSystem.Instance.IsMasterClient)
            {
                RoomSystem.SendStatusEffectAll(RoomSystem.StatusEffects.UnTagged);
                RPCProtection();
            }
            else
            {
                foreach (Player player in PhotonNetwork.PlayerListOthers)
                    FixMovement(player);
            }
        }

        public static void DelayBanGun() { }

        public static void DelayBanAll() { }

        public static void ObliteratePlayer(NetPlayer target)
        {
            if (Time.time > crashAllDelay)
            {
                crashAllDelay = Time.time + 0.1f;
                VRRig rig = GetVRRigFromPlayer(target);
                BetaSetVelocityPlayer(target, (rig.transform.position.y > 55f ? Vector3.right : Vector3.up) * 50f);
                RPCProtection();
            }
        }

        public static void DirectionOnGrab(Vector3 direction)
        {
            VRRig.LocalRig.enabled = true;
            foreach (var rig in VRRigCache.ActiveRigs.Where(rig => !rig.isLocal).Where(rig => rig.leftHandLink.grabbedPlayer == NetworkSystem.Instance.LocalPlayer || rig.rightHandLink.grabbedPlayer == NetworkSystem.Instance.LocalPlayer))
            {
                VRRig.LocalRig.enabled = false;
                VRRig.LocalRig.transform.position += direction.normalized * 2000f;
            }
        }

        private static GameObject point;
        public static void TowardsPointOnGrab()
        {
            if (point == null)
            {
                point = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(point.GetComponent<Collider>());
                point.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                point.transform.localScale = Vector3.one * 0.2f;
            }

            point.GetComponent<Renderer>().material.color = buttonColors[1].GetCurrentColor();

            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                    point.transform.position = NewPointer.transform.position + Vector3.up * 0.5f;
            }

            TowardsPositionOnGrab(point.transform.position);
        }

        public static void DisableTowardsPointOnGrab()
        {
            if (point != null)
            {
                Object.Destroy(point);
                point = null;
            }
        }

        public static void ForceGrab() { }

        public static void TowardsPositionOnGrab(Vector3 position)
        {
            VRRig.LocalRig.enabled = true;
            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (!rig.isLocal) /*&& rig.transform.position.x < 80)*/
                {
                    if (rig.leftHandLink.grabbedPlayer == NetworkSystem.Instance.LocalPlayer || rig.rightHandLink.grabbedPlayer == NetworkSystem.Instance.LocalPlayer)
                    {
                        VRRig.LocalRig.enabled = false;
                        VRRig.LocalRig.transform.position = position;
                    }
                }
            }
        }

        public static void FlingOnGrab()
        {
            VRRig.LocalRig.enabled = true;
            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (!rig.isLocal) /*&& rig.transform.position.x < 80)*/
                {
                    if (rig.leftHandLink.grabbedPlayer == NetworkSystem.Instance.LocalPlayer || rig.rightHandLink.grabbedPlayer == NetworkSystem.Instance.LocalPlayer)
                    {
                        Vector3 velocity = (Vector3.up + GorillaTagger.Instance.bodyCollider.transform.forward * 1).normalized * 3f;
                        GetNetworkViewFromVRRig(VRRig.LocalRig).SendRPC("DroppedByPlayer", GetPlayerFromVRRig(rig), velocity);
                        rig.ApplyLocalTrajectoryOverride(velocity);
                        VRRig.LocalRig.leftHandLink.BreakLink();
                        VRRig.LocalRig.rightHandLink.BreakLink();
                    }
                }
            }
        }

        public static void SpazPropHuntObjects() { }

        public static void SpazPropHunt() { }

        public static float ghostReactorDelay;
        public static float throwDelay;
        public static void CreateItem(object target, int hash, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angVelocity, long sendData = 0L, GameEntityManager manager = null)
        {
            GameEntityManager gameEntityManager = manager ?? ManagerRegistry.GhostReactor.GameEntityManager;
            if (gameEntityManager != null && gameEntityManager.IsAuthorityPlayer(PhotonNetwork.LocalPlayer))
            {
                if (Time.time < ghostReactorDelay)
                    return;

                ghostReactorDelay = Time.time + gameEntityManager.m_RpcSpamChecks.m_callLimiters[(int)GameEntityManager.RPC.CreateItem].GetDelay();

                int netId = gameEntityManager.CreateTypeNetId(hash);

                if (target is NetPlayer netPlayer)
                    target = NetPlayerToPlayer(netPlayer);

                object[] createData = {
                    new[] { netId },
                    new[] { hash },
                    new[] { BitPackUtils.PackWorldPosForNetwork(position) },
                    new[] { BitPackUtils.PackQuaternionForNetwork(rotation) },
                    new[] { sendData },
                    new[] { gameEntityManager.GetInvalidNetId() }
                };

                switch (target)
                {
                    case RpcTarget rpcTarget:
                        gameEntityManager.photonView.RPC("CreateItemRPC", rpcTarget, createData);
                        break;
                    case Player player:
                        gameEntityManager.photonView.RPC("CreateItemRPC", player, createData);
                        break;
                }

                if ((velocity != Vector3.zero || angVelocity != Vector3.zero || Buttons.GetIndex("Entity Gravity").enabled) && Time.time > throwDelay)
                {
                    throwDelay = Time.time + gameEntityManager.m_RpcSpamChecks.m_callLimiters[(int)GameEntityManager.RPC.ThrowEntity].GetDelay();

                    velocity = velocity.ClampSqrMagnitude(1600f);

                    object[] dropData = {
                        netId,
                        true,
                        position,
                        rotation,
                        velocity,
                        angVelocity,
                        PhotonNetwork.LocalPlayer,
                        PhotonNetwork.Time
                    };

                    switch (target)
                    {
                        case RpcTarget rpcTarget:
                            gameEntityManager.photonView.RPC("ThrowEntityRPC", rpcTarget, dropData);
                            break;
                        case Player player:
                            gameEntityManager.photonView.RPC("ThrowEntityRPC", player, dropData);
                            break;
                    }
                }

                RPCProtection();
            }
            else
            {
                float maxDistance = 12f;
                if (Vector3.Distance(ServerLeftHandPos, position) > maxDistance)
                    position = ServerLeftHandPos + (position - ServerLeftHandPos).normalized * maxDistance;

                if (!GamePlayer.TryGetGamePlayer(PhotonNetwork.LocalPlayer, out GamePlayer gamePlayer))
                    gamePlayer = null;
                if (gamePlayer != null && gamePlayer.IsHoldingEntity(gameEntityManager, true) && Time.time > ghostReactorDelay)
                {
                    VRRig.LocalRig.enabled = true;
                    if (ServerLeftHandPos.Distance(position) < maxDistance)
                        gameEntityManager.GetGameEntity(gamePlayer.GetGrabbedGameEntityId(GamePlayer.GetHandIndex(true))).RequestThrow(true, position, rotation, velocity, angVelocity, gameEntityManager);
                    else
                        return;
                }

                List<GameEntity> entities = gameEntityManager.entities.Where(e => 
                    e != null && 
                    e.typeId == hash && 
                    Vector3.Distance(ServerLeftHandPos, e.transform.position) < maxDistance && 
                    Vector3.Distance(GorillaTagger.Instance.bodyCollider.transform.position, e.transform.position) > 3f &&
                    gameEntityManager.ValidateGrab(e, PhotonNetwork.LocalPlayer.actorNumber, true)).ToList();

                if (entities.Count <= 0)
                    entities = gameEntityManager.entities.Where(e =>
                    e != null &&
                    e.typeId == hash &&
                    Vector3.Distance(ServerLeftHandPos, e.transform.position) < maxDistance &&
                    gameEntityManager.ValidateGrab(e, PhotonNetwork.LocalPlayer.actorNumber, true)).ToList();

                if (entities.Count <= 0)
                    entities = gameEntityManager.entities.Where(e =>
                    e != null &&
                    e.typeId == hash &&
                    gameEntityManager.ValidateGrab(e, PhotonNetwork.LocalPlayer.actorNumber, true)).ToList();

                if (entities.Count <= 0) // Desperate measures
                    entities = gameEntityManager.entities.Where(e =>
                    e != null &&
                    e.typeId == hash).ToList();

                if (entities.Count <= 0)
                    return;

                GameEntity entity = entities.OrderByDescending(entity => entity.transform.position.Distance(GorillaTagger.Instance.bodyCollider.transform.position)).FirstOrDefault();

                if (Vector3.Distance(entity.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > maxDistance)
                {
                    VRRig.LocalRig.enabled = false;
                    VRRig.LocalRig.transform.position = entity.transform.position - Vector3.one * 5f;

                    if (CritterCoroutine != null)
                        CoroutineManager.instance.StopCoroutine(CritterCoroutine);

                    CritterCoroutine = CoroutineManager.instance.StartCoroutine(RopeEnableRig());
                }

                if (Vector3.Distance(entity.transform.position, ServerPos) < maxDistance && Time.time > ghostReactorDelay)
                {
                    ghostReactorDelay = Time.time + 0.1f;

                    entity.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                    entity.transform.rotation = RandomQuaternion();

                    entity.RequestGrab(true, Vector3.zero, Quaternion.identity, gameEntityManager);
                    RPCProtection();
                }
            }
        }

        public static void CreateItems(object target, int[] hashes, Vector3[] positions, Quaternion[] rotations, long[] sendData = null, GameEntityManager manager = null)
        {
            GameEntityManager gameEntityManager = manager ?? ManagerRegistry.GhostReactor.GameEntityManager;
            if (gameEntityManager.IsAuthorityPlayer(PhotonNetwork.LocalPlayer))
            {
                if (Time.time < ghostReactorDelay)
                    return;

                ghostReactorDelay = Time.time + gameEntityManager.m_RpcSpamChecks.m_callLimiters[(int)GameEntityManager.RPC.CreateItems].GetDelay();

                if (target is NetPlayer netPlayer)
                    target = NetPlayerToPlayer(netPlayer);

                sendData ??= Enumerable.Repeat(0L, hashes.Length).ToArray();

                byte[] data = new byte[15360];
                MemoryStream memoryStream = new MemoryStream(data);
                BinaryWriter binaryWriter = new BinaryWriter(memoryStream);
                binaryWriter.Write(hashes.Length);

                for (int i = 0; i < hashes.Length; i++)
                {
                    binaryWriter.Write(gameEntityManager.CreateTypeNetId(hashes[i]));
                    binaryWriter.Write(hashes[i]);
                    binaryWriter.Write(BitPackUtils.PackWorldPosForNetwork(positions[i]));
                    binaryWriter.Write(BitPackUtils.PackQuaternionForNetwork(rotations[i]));
                    binaryWriter.Write(sendData[i]);
                    binaryWriter.Write(gameEntityManager.GetInvalidNetId());
                }

                byte[] array = GZipStream.CompressBuffer(data);

                object[] createData = { 
                    (int)gameEntityManager.zone, 
                    array 
                };

                switch (target)
                {
                    case RpcTarget rpcTarget:
                        gameEntityManager.photonView.RPC("CreateItemsRPC", rpcTarget, createData);
                        break;
                    case Player player:
                        gameEntityManager.photonView.RPC("CreateItemsRPC", player, createData);
                        break;
                }

                RPCProtection();
            }
            else
                CreateItem(target, hashes[0], positions[0], rotations[0], Vector3.zero, Vector3.zero, sendData != null && sendData.Length > 0 ? sendData[0] : 0L, manager);
        }

        public static Dictionary<string, int> ObjectByName { get => GameEntityManager.itemPrefabFactory.ToDictionary(prefab => prefab.Value.name, prefab => prefab.Key); }

        public static void SpamObjectGrip(int objectId)
        {
            if (rightGrab)
                CreateItem(RpcTarget.All, objectId, GorillaTagger.Instance.rightHandTransform.position, RandomQuaternion(), GorillaTagger.Instance.rightHandTransform.forward * ShootStrength, Vector3.zero);
        }

        public static void SpamEntityGrip()
        {
            int[] objectIds = ObjectByName.Select(x => x.Value).ToArray();
            SpamObjectGrip(objectIds[Random.Range(0, objectIds.Length)]);
        }

        public static void ToolSpamGrip()
        {
            int[] objectIds = ObjectByName.Where(x => x.Key.Contains("Tool")).Select(x => x.Value).ToArray();
            SpamObjectGrip(objectIds[Random.Range(0, objectIds.Length)]);
        }

        public static void ToolSpamGun()
        {
            int[] objectIds = ObjectByName.Where(x => x.Key.Contains("Tool")).Select(x => x.Value).ToArray();
            SpamObjectGun(objectIds[Random.Range(0, objectIds.Length)]);
        }

        public static void SpamObjectGun(int objectId)
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                    CreateItem(RpcTarget.All, objectId, NewPointer.transform.position, RandomQuaternion(), Vector3.zero, Vector3.zero);
            }
        }

        public static void SpamEntityGun()
        {
            int[] objectIds = ObjectByName.Select(x => x.Value).ToArray();
            SpamObjectGun(objectIds[Random.Range(0, objectIds.Length)]);
        }

        public static void RainEntities()
        {
            int[] objectIds = ObjectByName.Select(x => x.Value).ToArray();
            CreateItem(RpcTarget.All, objectIds[Random.Range(0, objectIds.Length)], VRRig.LocalRig.transform.position + new Vector3(Random.Range(-3f, 3f), 4f, Random.Range(-3f, 3f)), Quaternion.identity, Vector3.down, Vector3.zero);
        }

        public static void EntityAura()
        {
            int[] objectIds = ObjectByName.Select(x => x.Value).ToArray();
            CreateItem(RpcTarget.All, objectIds[Random.Range(0, objectIds.Length)], VRRig.LocalRig.transform.position + RandomVector3().normalized * 2f, Quaternion.identity, Vector3.down, Vector3.zero);
        }

        public static void EntityFountain()
        {
            int[] objectIds = ObjectByName.Select(x => x.Value).ToArray();
            CreateItem(RpcTarget.All, objectIds[Random.Range(0, objectIds.Length)], VRRig.LocalRig.transform.position + Vector3.up * 3f, Quaternion.identity, RandomVector3(15f), Vector3.zero);
        }

        public static Dictionary<string, bool[][]> Letters = new Dictionary<string, bool[][]> {
            { "A", new[]
            {
                new[] { false, true, true, true, false },
                new[] { true, false, false, false, true },
                new[] { true, true, true, true, true },
                new[] { true, false, false, false, true },
                new[] { true, false, false, false, true },
            } },
            { "B", new[]
            {
                new[] { true, true, true, true, false },
                new[] { true, false, false, false, true },
                new[] { true, true, true, true, false },
                new[] { true, false, false, false, true },
                new[] { true, true, true, true, true },
            } },
            { "C", new[]
            {
                new[] { false, true, true, true, true },
                new[] { true, false, false, false, false },
                new[] { true, false, false, false, false },
                new[] { true, false, false, false, false },
                new[] { false, true, true, true, true },
            } },
            { "D", new[]
            {
                new[] { true, true, true, true, false },
                new[] { true, false, false, false, true },
                new[] { true, false, false, false, true },
                new[] { true, false, false, false, true },
                new[] { true, true, true, true, false },
            } },
            { "E", new[]
            {
                new[] { true, true, true, true, true },
                new[] { true, false, false, false, false },
                new[] { true, true, true, false, false },
                new[] { true, false, false, false, false },
                new[] { true, true, true, true, true },
            } },
            { "F", new[]
            {
                new[] { true, true, true, true, true },
                new[] { true, false, false, false, false },
                new[] { true, true, true, false, false },
                new[] { true, false, false, false, false },
                new[] { true, false, false, false, false },
            } },
            { "G", new[]
            {
                new[] { true, true, true, true, true },
                new[] { true, false, false, false, false },
                new[] { true, false, false, true, true },
                new[] { true, false, false, false, true },
                new[] { true, true, true, true, true },
            } },
            { "H", new[]
            {
                new[] { true, false, false, false, true },
                new[] { true, false, false, false, true },
                new[] { true, true, true, true, true },
                new[] { true, false, false, false, true },
                new[] { true, false, false, false, true },
            } },
            { "I", new[]
            {
                new[] { true, true, true, true, true },
                new[] { false, false, true, false, false },
                new[] { false, false, true, false, false },
                new[] { false, false, true, false, false },
                new[] { true, true, true, true, true },
            } },
            { "J", new[]
            {
                new[] { false, false, false, false, true },
                new[] { false, false, false, false, true },
                new[] { false, false, false, false, true },
                new[] { true, false, false, false, true },
                new[] { false, true, true, true, false },
            } },
            { "K", new[]
            {
                new[] { true, false, false, false, true },
                new[] { true, false, false, true, false },
                new[] { true, true, true, false, false },
                new[] { true, false, false, true, false },
                new[] { true, false, false, false, true },
            } },
            { "L", new[]
            {
                new[] { true, false, false, false, false },
                new[] { true, false, false, false, false },
                new[] { true, false, false, false, false },
                new[] { true, false, false, false, false },
                new[] { true, true, true, true, true },
            } },
            { "M", new[]
            {
                new[] { true, true, false, true, true },
                new[] { true, false, true, false, true },
                new[] { true, false, false, false, true },
                new[] { true, false, false, false, true },
                new[] { true, false, false, false, true },
            } },
            { "N", new[]
            {
                new[] { true, false, false, false, true },
                new[] { true, true, false, false, true },
                new[] { true, false, true, false, true },
                new[] { true, false, false, true, true },
                new[] { true, false, false, false, true },
            } },
            { "O", new[]
            {
                new[] { false, true, true, true, false },
                new[] { true, false, false, false, true },
                new[] { true, false, false, false, true },
                new[] { true, false, false, false, true },
                new[] { false, true, true, true, false },
            } },
            { "P", new[]
            {
                new[] { true, true, true, true, false },
                new[] { true, false, false, false, true },
                new[] { true, true, true, true, false },
                new[] { true, false, false, false, false },
                new[] { true, false, false, false, false },
            } },
            { "Q", new[]
            {
                new[] { false, true, true, true, false },
                new[] { true, false, false, false, true },
                new[] { true, false, true, false, true },
                new[] { true, false, false, true, false },
                new[] { false, true, true, false, true },
            } },
            { "R", new[]
            {
                new[] { true, true, true, true, true },
                new[] { true, false, false, false, true },
                new[] { true, true, true, true, true },
                new[] { true, false, false, true, false },
                new[] { true, false, false, false, true },
            } },
            { "S", new[]
            {
                new[] { true, true, true, true, true },
                new[] { true, false, false, false, false },
                new[] { true, true, true, true, true },
                new[] { false, false, false, false, true },
                new[] { true, true, true, true, true },
            } },
            { "T", new[]
            {
                new[] { true, true, true, true, true },
                new[] { false, false, true, false, false },
                new[] { false, false, true, false, false },
                new[] { false, false, true, false, false },
                new[] { false, false, true, false, false },
            } },
            { "U", new[]
            {
                new[] { true, false, false, false, true },
                new[] { true, false, false, false, true },
                new[] { true, false, false, false, true },
                new[] { true, false, false, false, true },
                new[] { false, true, true, true, false },
            } },
            { "V", new[]
            {
                new[] { true, false, false, false, true },
                new[] { true, false, false, false, true },
                new[] { false, true, false, true, false },
                new[] { false, true, false, true, false },
                new[] { false, false, true, false, false },
            } },
            { "W", new[]
            {
                new[] { true, false, false, false, true },
                new[] { true, false, false, false, true },
                new[] { true, false, false, false, true },
                new[] { true, false, true, false, true },
                new[] { false, true, false, true, false },
            } },
            { "X", new[]
            {
                new[] { true, false, false, false, true },
                new[] { false, true, false, true, false },
                new[] { false, false, true, false, false },
                new[] { false, true, false, true, false },
                new[] { true, false, false, false, true },
            } },
            { "Y", new[]
            {
                new[] { true, false, false, false, true },
                new[] { false, true, false, true, false },
                new[] { false, false, true, false, false },
                new[] { false, false, true, false, false },
                new[] { false, false, true, false, false },
            } },
            { "Z", new[]
            {
                new[] { true, true, true, true, true },
                new[] { false, false, false, true, false },
                new[] { false, false, true, false, false },
                new[] { false, true, false, false, false },
                new[] { true, true, true, true, true },
            } },
            { ".", new[]
            {
                new[] { false, false, false, false, false },
                new[] { false, false, false, false, false },
                new[] { false, false, false, false, false },
                new[] { false, false, false, false, false },
                new[] { false, false, true, false, false },
            } },
            { "/", new[]
            {
                new[] { false, false, false, false, true },
                new[] { false, false, false, true, false },
                new[] { false, false, true, false, false },
                new[] { false, true, false, false, false },
                new[] { true, false, false, false, false },
            } },
            { " ", new[]
            {
                new[] { false, false, false, false, false },
                new[] { false, false, false, false, false },
                new[] { false, false, false, false, false },
                new[] { false, false, false, false, false },
                new[] { false, false, false, false, false },
            } }
        };

        public static string textToRender;
        public static float textDelay;
        public static int characterIndex;
        public static Vector3? basePosition;

        public static void GhostReactorTextGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    if (basePosition == null)
                        basePosition = NewPointer.transform.position + Vector3.up;

                    if (Time.time > textDelay)
                    {
                        textDelay = Time.time + 0.1f;
                        bool[][] characterData = Letters[textToRender[characterIndex].ToString()];

                        List<Vector3> position = new List<Vector3>();
                        for (int i = 0; i < characterData.Length; i++)
                        {
                            bool[] column = characterData[i];

                            for (int j = 0; j < column.Length; j++)
                            {
                                bool currentIndex = column[j];
                                Vector3 offset = new Vector3((j * 0.2f) + (characterIndex * 1.2f), i * -0.2f, 0f);

                                if (currentIndex)
                                    position.Add(basePosition.Value + offset);
                            }
                        }

                        CreateItems(RpcTarget.All, Enumerable.Repeat(ObjectByName["GhostReactorCollectibleFlower"], position.Count).ToArray(), position.ToArray(), Enumerable.Repeat(Quaternion.identity, position.Count).ToArray());
                        characterIndex++;
                    }
                }
                else
                {
                    characterIndex = 0;
                    basePosition = null;
                }
            }
        }

        public static void SuperInfectionTextGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    if (basePosition == null)
                        basePosition = NewPointer.transform.position + Vector3.up;

                    if (Time.time > textDelay)
                    {
                        textDelay = Time.time + 0.1f;
                        bool[][] characterData = Letters[textToRender[characterIndex].ToString()];

                        List<Vector3> position = new List<Vector3>();
                        for (int i = 0; i < characterData.Length; i++)
                        {
                            bool[] column = characterData[i];

                            for (int j = 0; j < column.Length; j++)
                            {
                                bool currentIndex = column[j];
                                Vector3 offset = new Vector3((j * 0.2f) + (characterIndex * 1.2f), i * -0.2f, 0f);

                                if (currentIndex)
                                    position.Add(basePosition.Value + offset);
                            }
                        }

                        CreateItems(RpcTarget.All, Enumerable.Repeat(GadgetByName["SIGadgetDashYoyo"], position.Count).ToArray(), position.ToArray(), Enumerable.Repeat(Quaternion.identity, position.Count).ToArray(), null, ManagerRegistry.SuperInfection.GameEntityManager);
                        characterIndex++;
                    }
                }
                else
                {
                    characterIndex = 0;
                    basePosition = null;
                }
            }
        }

        public static IEnumerator DrawSmallDelay(Vector3 position, int id, GameEntityManager manager)
        {
            GameObject Temporary = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Temporary.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
            Temporary.transform.position = position;
            Object.Destroy(Temporary.GetComponent<Collider>());
            yield return new WaitForSeconds(0.5f);
            CreateItem(RpcTarget.All, id, Temporary.transform.position + new Vector3(0f, 0.1f, 0f), RandomQuaternion(), Vector3.zero, Vector3.zero, manager: manager);
            Object.Destroy(Temporary);
            RPCProtection();
        }

        public static void GhostReactorDrawGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                    CoroutineManager.instance.StartCoroutine(DrawSmallDelay(NewPointer.transform.position, ObjectByName["GhostReactorCollectibleCore"], ManagerRegistry.GhostReactor.GameEntityManager));
            }
        }

        public static void SuperInfectionDrawGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    int[] objectIds = GadgetByName.Select(element => element.Value).ToArray();
                    CoroutineManager.instance.StartCoroutine(DrawSmallDelay(NewPointer.transform.position, objectIds[Random.Range(0, objectIds.Length)], ManagerRegistry.SuperInfection.GameEntityManager));
                }
            }
        }

        private static float destroyDelay;
        public static void DestroyEntityGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    if (Time.time > destroyDelay)
                    {
                        GameEntity gameEntity = null;
                        float closestDist = float.MaxValue;

                        foreach (GameEntity entity in ManagerRegistry.GhostReactor.GameEntityManager.entities)
                        {
                            if (entity != null)
                            {
                                float distance = Vector3.Distance(NewPointer.transform.position, entity.transform.position);
                                if (distance < 0.75f && distance < closestDist)
                                {
                                    gameEntity = entity;
                                    closestDist = distance;
                                }
                            }
                        }

                        if (gameEntity != null)
                        {
                            destroyDelay = Time.time + 0.02f;
                            if (NetworkSystem.Instance.IsMasterClient)
                            {
                                ManagerRegistry.GhostReactor.GameEntityManager.photonView.RPC("DestroyItemRPC", RpcTarget.All, new[] { gameEntity.GetNetId() });
                                RPCProtection();
                            } else
                            {
                                gameEntity.RequestGrab(true, Vector3.zero, Quaternion.identity);
                                gameEntity.RequestThrow(true, GorillaTagger.Instance.bodyCollider.transform.position - (Vector3.up * 14f), Quaternion.identity, Vector3.zero, Vector3.zero);
                            }
                        }
                    }
                }
            }
        }

        private static float resourceIncrementDelay;
        public static void InfiniteResources()
        {
            var player = SIPlayer.Get(NetworkSystem.Instance.LocalPlayer.ActorNumber);
            for (int i = 0; i < player.CurrentProgression.resourceArray.Length; i++)
                player.CurrentProgression.resourceArray[i] = int.MaxValue;

            if (Time.time > resourceIncrementDelay)
            {
                resourceIncrementDelay = Time.time + 1f;
                for (int i = 0; i < (int)SIResource.ResourceType.Count; i++)
                {
                    var resourceType = (SIResource.ResourceType)i;
                    ProgressionManager.Instance.IncrementSIResource(resourceType.ToString(), OnFailure: (error) => resourceIncrementDelay = Time.time + 10f);
                }
            }
        }

        public static void CompleteAllQuests()
        {
            for (int i = 0; i < SIProgression.Instance.activeQuestIds.Length; i++)
            {
                RotatingQuest quest = SIProgression.Instance.questSourceList.GetQuestById(SIProgression.Instance.activeQuestIds[i]);
                quest.SetProgress(quest.requiredOccurenceCount);
            }
        }

        public static void ClaimAllTerminals()
        {
            foreach (var terminal in ManagerRegistry.SuperInfection.ZoneSuperInfection.siTerminals)
                terminal?.PlayerHandScanned(NetworkSystem.Instance.LocalPlayer.ActorNumber);
        }

        public static void UnlockAllGadgets()
        {
            foreach (var page in SIProgression.Instance.unlockedTechTreeData)
            {
                for (int i = 0; i < page.Length; i++)
                    page[i] = true;
            }
        }

        public static void DebugBlasterAimbot()
        {
            List<NetPlayer> infected = InfectedList();
            List<VRRig> rigs = VRRigCache.ActiveRigs
                .Where(rig => !rig.isLocal)
                .Where(rig => !infected.Contains(GetPlayerFromVRRig(rig)))
                .ToList();

            Transform head = GorillaTagger.Instance.headCollider.transform;
            VRRig targetRig = rigs
                .Where(rig => rig != null)
                .Select(rig => new {
                    Rig = rig,
                    ToRig = (rig.transform.position - head.position).normalized,
                    Distance = Vector3.Distance(head.position, rig.transform.position)
                })
                .OrderBy(x => Vector3.Angle(head.forward, x.ToRig)) // only angle matters
                .ThenBy(x => x.Distance) // tiebreaker if multiple at same angle
                .Select(x => x.Rig)
                .FirstOrDefault();

            if (targetRig == null)
                return;

            Visuals.VisualizeAura(targetRig.headMesh.transform.position, 0.1f, Color.green, -91752);
        }

        public static int? spawnedNetId;
        public static int spawnedFrame;

        public static SIGadgetChargeBlaster GetBlaster()
        {
            ControllerInputPoller.instance.leftGrab = true;
            ControllerInputPoller.instance.leftControllerGripFloat = 1f;

            int hash = GadgetByName["MegaChargeBlasterGadget"];
 
            GameEntityManager gameEntityManager = ManagerRegistry.SuperInfection.GameEntityManager;
            if (!GamePlayer.TryGetGamePlayer(PhotonNetwork.LocalPlayer, out GamePlayer gamePlayer))
                gamePlayer = null;
            if (gamePlayer != null && gamePlayer.IsHoldingEntity(gameEntityManager, true))
            {
                GameEntity entity = gameEntityManager.GetGameEntity(gamePlayer.GetGrabbedGameEntityId(GamePlayer.GetHandIndex(true)));
                if (entity.gameObject.TryGetComponent<SIGadgetChargeBlaster>(out var blaster))
                    return blaster;
                else
                    entity.RequestThrow(true, entity.transform.position, entity.transform.rotation, Vector3.zero, Vector3.zero, gameEntityManager);
            } else
            {
                if (NetworkSystem.Instance.IsMasterClient)
                {
                    if (spawnedNetId != null && spawnedFrame > Time.frameCount - 10)
                    {
                        GameEntity entity = gameEntityManager.GetGameEntity(spawnedNetId.Value);
                        entity.RequestGrab(true, Vector3.zero, Quaternion.identity, gameEntityManager);
                        if (entity.gameObject.TryGetComponent<SIGadgetChargeBlaster>(out var blaster))
                            return blaster;
                    }

                    if (Time.time < ghostReactorDelay)
                        return null;

                    ghostReactorDelay = Time.time + gameEntityManager.m_RpcSpamChecks.m_callLimiters[(int)GameEntityManager.RPC.CreateItem].GetDelay();

                    int netId = gameEntityManager.CreateTypeNetId(hash);

                    object[] createData = {
                        new[] { netId },
                        new[] { hash },
                        new[] { BitPackUtils.PackWorldPosForNetwork(GorillaTagger.Instance.leftHandTransform.position) },
                        new[] { BitPackUtils.PackQuaternionForNetwork(GorillaTagger.Instance.leftHandTransform.rotation) },
                        new[] { 0L },
                        new[] { gameEntityManager.GetInvalidNetId() }
                    };

                    gameEntityManager.photonView.RPC("CreateItemRPC", RpcTarget.All, createData);
                    spawnedNetId = netId;
                    spawnedFrame = Time.frameCount;

                    RPCProtection();
                }
                else
                {
                    Vector3 position = GorillaTagger.Instance.leftHandTransform.position;

                    float maxDistance = 12f;
                    if (Vector3.Distance(ServerLeftHandPos, position) > maxDistance)
                        position = ServerLeftHandPos + (position - ServerLeftHandPos).normalized * maxDistance;

                    List<GameEntity> entities = gameEntityManager.entities.Where(e =>
                        e != null &&
                        e.typeId == hash &&
                        Vector3.Distance(ServerLeftHandPos, e.transform.position) < maxDistance &&
                        Vector3.Distance(GorillaTagger.Instance.bodyCollider.transform.position, e.transform.position) > 3f &&
                        gameEntityManager.ValidateGrab(e, PhotonNetwork.LocalPlayer.actorNumber, true)).ToList();

                    if (entities.Count <= 0)
                        entities = gameEntityManager.entities.Where(e =>
                        e != null &&
                        e.typeId == hash &&
                        Vector3.Distance(ServerLeftHandPos, e.transform.position) < maxDistance &&
                        gameEntityManager.ValidateGrab(e, PhotonNetwork.LocalPlayer.actorNumber, true)).ToList();

                    if (entities.Count <= 0)
                        entities = gameEntityManager.entities.Where(e =>
                        e != null &&
                        e.typeId == hash &&
                        gameEntityManager.ValidateGrab(e, PhotonNetwork.LocalPlayer.actorNumber, true)).ToList();

                    if (entities.Count <= 0) // Desperate measures
                        entities = gameEntityManager.entities.Where(e =>
                        e != null &&
                        e.typeId == hash).ToList();

                    if (entities.Count <= 0)
                        return null;

                    GameEntity entity = entities.OrderByDescending(entity => entity.transform.position.Distance(GorillaTagger.Instance.bodyCollider.transform.position)).FirstOrDefault();

                    if (Vector3.Distance(entity.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > maxDistance)
                    {
                        VRRig.LocalRig.enabled = false;
                        VRRig.LocalRig.transform.position = entity.transform.position - Vector3.one * 5f;

                        if (CritterCoroutine != null)
                            CoroutineManager.instance.StopCoroutine(CritterCoroutine);

                        CritterCoroutine = CoroutineManager.instance.StartCoroutine(RopeEnableRig());
                    }

                    if (Vector3.Distance(entity.transform.position, ServerPos) < maxDistance && Time.time > ghostReactorDelay)
                    {
                        ghostReactorDelay = Time.time + 0.1f;

                        entity.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                        entity.transform.rotation = RandomQuaternion();

                        entity.RequestGrab(true, Vector3.zero, Quaternion.identity, gameEntityManager);
                        RPCProtection();
                    }
                }
            }

            return null;
        }

        public static float blasterDelay;
        public static Coroutine BlasterCoroutine;

        public static void BetaFireBlaster(Vector3 position, Vector3 direction)
        {
            SIGadgetChargeBlaster blaster = GetBlaster();
            if (blaster == null)
                return;

            Quaternion rotation = Quaternion.LookRotation(direction);
            if (Time.time < blasterDelay)
                return;

            blasterDelay = Time.time + SIPlayer.LocalPlayer.clientToClientRPCLimiter.GetDelay();

            if ((position - GorillaTagger.Instance.leftHandTransform.position).magnitude > blaster.blaster.maxLagDistance)
            {
                SerializeWritePatch.positionOverride = position - Vector3.one;
                try
                {
                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView);
                }
                finally
                {
                    SerializeWritePatch.positionOverride = null;
                }
            }

            blaster.blaster.lastFired = 0f;
            blaster.FireProjectile(blaster.maxChargeDiff, blaster.blaster.NextFireId(), position, rotation);

            RPCProtection();
        }

        public static readonly Dictionary<NetPlayer, float> perPlayerDictionary = new Dictionary<NetPlayer, float>();
        public static void BetaFireBlaster(Vector3 position, Vector3 direction, NetPlayer target, bool ignoreDistnace = false)
        {
            perPlayerDictionary.TryGetValue(target, out float perPlayerDelay);

            Quaternion rotation = Quaternion.LookRotation(direction);
            if (Time.time < perPlayerDelay)
                return;

            SIGadgetChargeBlaster blaster = GetBlaster();
            if (blaster == null)
                return;

            perPlayerDictionary[target] = Time.time + SIPlayer.LocalPlayer.clientToClientRPCLimiter.GetDelay();

            if (!ignoreDistnace && (position - GorillaTagger.Instance.leftHandTransform.position).magnitude > blaster.blaster.maxLagDistance)
            {
                SerializeWritePatch.positionOverride = position - Vector3.one;
                try
                {
                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView);
                }
                finally
                {
                    SerializeWritePatch.positionOverride = null;
                }
            }

            blaster.blaster.lastFired = 0f;
            SuperInfectionManager.GetSIManagerForZone(blaster.blaster.gameEntity.manager.zone)?.photonView.RPC("SIClientToClientRPC", target.GetPlayer(), new object[]
            {
                (int)SuperInfectionManager.ClientToClientRPC.CallEntityRPCData,
                new object[]
                {
                    blaster.blaster.gameEntity.GetNetId(),
                    0,
                    new object[]
                    {
                        blaster.maxChargeDiff,
                        blaster.blaster.NextFireId(),
                        position,
                        rotation
                    }
                }
            });

            RPCProtection();
        }

        public static void BlasterLaserSpam()
        {
            if (rightGrab)
                BetaFireBlaster(GorillaTagger.Instance.rightHandTransform.position, GorillaTagger.Instance.rightHandTransform.forward);
        }

        public static void BlasterFlingGun(Vector3 direction)
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    BetaFireBlaster(lockTarget.transform.position, direction.normalized);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void BlasterFlingAll(Vector3 direction)
        {
            if (GetBlaster() == null)
                SerializePatch.OverrideSerialization = null;
            else SerializePatch.OverrideSerialization ??= () => {
                    MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                    Vector3 archivePos = VRRig.LocalRig.transform.position;

                    foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                    {
                        VRRig targetRig = GetVRRigFromPlayer(Player);

                        VRRig.LocalRig.transform.position = targetRig.transform.position - Vector3.up;
                        SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                    }

                    RPCProtection();

                    VRRig.LocalRig.transform.position = archivePos;

                    return false;
                };

            foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
            {
                VRRig targetRig = GetVRRigFromPlayer(Player);
                BetaFireBlaster(targetRig.transform.position, direction, Player, true);
            }
        }

        public static void BlasterFlingTowardsGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    BetaFireBlaster(lockTarget.transform.position, GorillaTagger.Instance.bodyCollider.transform.position - lockTarget.transform.position);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void BlasterFlingTowardsAll()
        {
            if (GetBlaster() == null)
                SerializePatch.OverrideSerialization = null;
            else SerializePatch.OverrideSerialization ??= () => {
                MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                Vector3 archivePos = VRRig.LocalRig.transform.position;

                foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    VRRig.LocalRig.transform.position = targetRig.transform.position - Vector3.up;
                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                VRRig.LocalRig.transform.position = archivePos;

                return false;
            };

            foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
            {
                VRRig targetRig = GetVRRigFromPlayer(Player);
                BetaFireBlaster(targetRig.transform.position, GorillaTagger.Instance.bodyCollider.transform.position - targetRig.transform.position, Player, true);
            }
        }

        public static void BlasterFlingAwayGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    BetaFireBlaster(lockTarget.transform.position, lockTarget.transform.position - GorillaTagger.Instance.bodyCollider.transform.position);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void BlasterFlingAwayAll()
        {
            if (GetBlaster() == null)
                SerializePatch.OverrideSerialization = null;
            else SerializePatch.OverrideSerialization ??= () => {
                MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                Vector3 archivePos = VRRig.LocalRig.transform.position;

                foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    VRRig.LocalRig.transform.position = targetRig.transform.position - Vector3.up;
                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                VRRig.LocalRig.transform.position = archivePos;

                return false;
            };

            foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
            {
                VRRig targetRig = GetVRRigFromPlayer(Player);
                BetaFireBlaster(targetRig.transform.position, targetRig.transform.position - GorillaTagger.Instance.bodyCollider.transform.position, Player, true);
            }
        }

        public static void BlasterKickGun() { }

        public static void BlasterKickAll() { }

        public static void BlasterCrashGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    BetaFireBlaster(lockTarget.transform.position, lockTarget.transform.position.y > 55f ? Vector3.right : Vector3.up);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void BlasterCrashAll()
        {
            if (GetBlaster() == null)
                SerializePatch.OverrideSerialization = null;
            else SerializePatch.OverrideSerialization ??= () => {
                MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                Vector3 archivePos = VRRig.LocalRig.transform.position;

                foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    VRRig.LocalRig.transform.position = targetRig.transform.position - Vector3.up;
                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                VRRig.LocalRig.transform.position = archivePos;

                return false;
            };

            foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
            {
                VRRig targetRig = GetVRRigFromPlayer(Player);
                BetaFireBlaster(targetRig.transform.position, targetRig.transform.position.y > 55f ? Vector3.right : Vector3.up, Player, true);
            }
        }

        public static void BlasterControlGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null && lockTarget.Distance(GorillaTagger.Instance.bodyCollider.transform.position) > 0.5f)
                    BetaFireBlaster(lockTarget.transform.position, GorillaTagger.Instance.bodyCollider.transform.position - lockTarget.transform.position);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static Dictionary<string, int> GadgetByName 
        { 
            get => 
                GameEntityManager.itemPrefabFactory
                .ToDictionary(prefab => prefab.Value.name, prefab => prefab.Key); 
        }

        public static void SpamGadgetGrip(int objectId)
        {
            if (rightGrab)
                CreateItem(RpcTarget.All, objectId, GorillaTagger.Instance.rightHandTransform.position, RandomQuaternion(), GorillaTagger.Instance.rightHandTransform.forward * ShootStrength, Vector3.zero, 0L, ManagerRegistry.SuperInfection.GameEntityManager);
        }

        public static void SpamGadgetGun(int objectId)
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                    CreateItem(RpcTarget.All, objectId, NewPointer.transform.position, RandomQuaternion(), Vector3.zero, Vector3.zero, 0L, ManagerRegistry.SuperInfection.GameEntityManager);
            }
        }

        public static void GadgetSpamGrip()
        {
            int[] objectIds = GadgetByName.Select(element => element.Value).ToArray();
            SpamGadgetGrip(objectIds[Random.Range(0, objectIds.Length)]);
        }

        public static void GadgetSpamGun()
        {
            int[] objectIds = GadgetByName.Select(element => element.Value).ToArray();
            SpamGadgetGun(objectIds[Random.Range(0, objectIds.Length)]);
        }

        public static void RainGadgets()
        {
            int[] objectIds = GadgetByName.Select(element => element.Value).ToArray();
            CreateItem(RpcTarget.All, objectIds[Random.Range(0, objectIds.Length)], VRRig.LocalRig.transform.position + new Vector3(Random.Range(-3f, 3f), 4f, Random.Range(-3f, 3f)), Quaternion.identity, Vector3.down, Vector3.zero, 0L, ManagerRegistry.SuperInfection.GameEntityManager);
        }

        public static void GadgetAura()
        {
            int[] objectIds = GadgetByName.Select(element => element.Value).ToArray();
            CreateItem(RpcTarget.All, objectIds[Random.Range(0, objectIds.Length)], VRRig.LocalRig.transform.position + RandomVector3().normalized * 2f, Quaternion.identity, Vector3.down, Vector3.zero, 0L, ManagerRegistry.SuperInfection.GameEntityManager);
        }

        public static void GadgetFountain()
        {
            int[] objectIds = GadgetByName.Select(element => element.Value).ToArray();
            CreateItem(RpcTarget.All, objectIds[Random.Range(0, objectIds.Length)], VRRig.LocalRig.transform.position + Vector3.up * 3f, Quaternion.identity, RandomVector3(15f), Vector3.zero, 0L, ManagerRegistry.SuperInfection.GameEntityManager);
        }

        public static void ResourceSpamGrip()
        {
            int[] objectIds = GadgetByName.Where(x => x.Key.Contains("Resource")).Select(x => x.Value).ToArray();
            SpamGadgetGrip(objectIds[Random.Range(0, objectIds.Length)]);
        }

        public static void ResourceSpamGun()
        {
            int[] objectIds = GadgetByName.Where(x => x.Key.Contains("Resource")).Select(x => x.Value).ToArray();
            SpamGadgetGun(objectIds[Random.Range(0, objectIds.Length)]);
        }

        public static void DestroyGadgetGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    if (Time.time > destroyDelay)
                    {
                        GameEntity gameEntity = null;
                        float closestDist = float.MaxValue;

                        foreach (GameEntity entity in ManagerRegistry.SuperInfection.GameEntityManager.entities)
                        {
                            if (entity != null)
                            {
                                float distance = Vector3.Distance(NewPointer.transform.position, entity.transform.position);
                                if (distance < 0.75f && distance < closestDist)
                                {
                                    gameEntity = entity;
                                    closestDist = distance;
                                }
                            }
                        }

                        if (gameEntity != null)
                        {
                            destroyDelay = Time.time + 0.02f;
                            if (NetworkSystem.Instance.IsMasterClient)
                            {
                                ManagerRegistry.SuperInfection.GameEntityManager.photonView.RPC("DestroyItemRPC", RpcTarget.All, new[] { gameEntity.GetNetId() });
                                RPCProtection();
                            }
                            else
                            {
                                gameEntity.RequestGrab(true, Vector3.zero, Quaternion.identity, ManagerRegistry.SuperInfection.GameEntityManager);
                                gameEntity.RequestThrow(true, GorillaTagger.Instance.bodyCollider.transform.position - (Vector3.up * 14f), Quaternion.identity, Vector3.zero, Vector3.zero, ManagerRegistry.SuperInfection.GameEntityManager);
                            }
                        }
                    }
                }
            }
        }


        public static bool OwnsGhost(Photon.Pun.PhotonView view)
        {
            if (view == null) return false;
            if (!view.IsMine)
            {
                view.RequestOwnership();
                return false;
            }
            return true;
        }

        private static float lastLucyTime;
        private static HalloweenGhostChaser _lucy;
        public static HalloweenGhostChaser Lucy
        {
            get 
            {
                if (_lucy == null || UnityEngine.Time.time > lastLucyTime + 1f)
                {
                    lastLucyTime = UnityEngine.Time.time;
                    HalloweenGhostChaser best = GameObject.Find("Environment Objects/05Maze_PersistentObjects/Ghosts/Halloween Ghost/FloatingChaseSkeleton")?.GetComponent<HalloweenGhostChaser>();
                    if (best == null || !best.gameObject.scene.isLoaded)
                    {
                        foreach (var lucy in UnityEngine.Resources.FindObjectsOfTypeAll<HalloweenGhostChaser>())
                        {
                            if (lucy.gameObject.scene.isLoaded)
                            {
                                best = lucy;
                                if (lucy.gameObject.activeInHierarchy) break;
                            }
                        }
                    }
                    _lucy = best;
                }
                return _lucy;
            }
        }

        private static float lastLurkerTime;
        private static LurkerGhost _lurker;
        public static LurkerGhost Lurker
        {
            get
            {
                if (_lurker == null || UnityEngine.Time.time > lastLurkerTime + 1f)
                {
                    lastLurkerTime = UnityEngine.Time.time;
                    LurkerGhost best = null;
                    foreach (var lurker in UnityEngine.Resources.FindObjectsOfTypeAll<LurkerGhost>())
                    {
                        if (lurker.gameObject.scene.isLoaded)
                        {
                            best = lurker;
                            if (lurker.gameObject.activeInHierarchy) break;
                        }
                    }
                    _lurker = best;
                }
                return _lurker;
            }
        }

        private static bool lucyEspApplied = false;

        public static void LucyESP()
        {
            if (lucyEspApplied) return;
            var lucy = Lucy;
            if (lucy != null && lucy.ghostBody != null)
            {
                foreach (var renderer in lucy.ghostBody.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.material.shader = Shader.Find("GUI/Text Shader");
                    renderer.material.color = Color.magenta;
                }
                lucyEspApplied = true;
            }
        }

        public static void EnsureLucySummoned()
        {
            HalloweenGhostChaser hgc = Lucy;
            if (hgc == null) return;
            if (hgc.GetView != null && !hgc.GetView.IsMine)
                hgc.GetView.RequestOwnership();
            if (hgc.currentState == HalloweenGhostChaser.ChaseState.Dormant || !hgc.isSummoned)
            {
                hgc.timeGongStarted = Time.time;
                hgc.currentState = HalloweenGhostChaser.ChaseState.Gong;
                hgc.isSummoned = true;
            }
        }

        public static void SpawnLucy()
        {
            HalloweenGhostChaser lucy = Lucy;
            if (lucy != null)
            {
                if (lucy.GetView != null && !lucy.GetView.IsMine)
                    lucy.GetView.RequestOwnership();
                lucy.timeGongStarted = Time.time;
                lucy.currentState = HalloweenGhostChaser.ChaseState.Gong;
                lucy.isSummoned = false;
            }
        }

        public static void SpawnRedLucy()
        {
            HalloweenGhostChaser lucy = Lucy;
            if (lucy != null)
            {
                if (lucy.GetView != null && !lucy.GetView.IsMine)
                    lucy.GetView.RequestOwnership();
                lucy.timeGongStarted = Time.time;
                lucy.currentState = HalloweenGhostChaser.ChaseState.Gong;
                lucy.isSummoned = true;
            }
        }

        public static void DisableLucyESP()
        {
            var lucy = Lucy;
            if (lucy != null && lucy.ghostBody != null && lucy.ghostMaterial != null)
            {
                foreach (var renderer in lucy.ghostBody.GetComponentsInChildren<Renderer>())
                {
                    renderer.material = lucy.ghostMaterial;
                }
            }
            lucyEspApplied = false;
        }

        public static void AntiLucy()
        {
            var lucy = Lucy;
            if (lucy != null)
            {
                if (Vector3.Distance(lucy.transform.position, GorillaTagger.Instance.headCollider.transform.position) < 5f)
                {
                    lucy.transform.position = GorillaTagger.Instance.headCollider.transform.position + (GorillaTagger.Instance.headCollider.transform.forward * 10f);
                }
            }
        }

        public static void FreezeLucy()
        {
            var lucy = Lucy;
            if (lucy != null)
            {
                lucy.currentSpeed = 0f;
            }
        }

        public static void UnfreezeLucy()
        {
            var lucy = Lucy;
            if (lucy != null)
            {
                lucy.currentSpeed = 6f;
            }
        }

        public static void BreakLucy()
        {
            SpazLucy();
            lucyDelay = 0f;
        }

        public static float lucyOrbitAngle;
        public static void LucyOrbit()
        {
            EnsureLucySummoned();
            HalloweenGhostChaser hgc = Lucy;
            if (hgc != null && OwnsGhost(hgc.GetView))
            {
                lucyOrbitAngle += Time.deltaTime * 180f;
                Vector3 offset = Quaternion.Euler(0f, lucyOrbitAngle, 0f) * (Vector3.forward * 3f);
                hgc.transform.position = GorillaTagger.Instance.headCollider.transform.position + offset + Vector3.up * 0.5f;
                hgc.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
            }
        }

        public static float lucyVerticalOrbitAngle;
        public static void LucyOrbitVertical()
        {
            EnsureLucySummoned();
            HalloweenGhostChaser hgc = Lucy;
            if (hgc != null && OwnsGhost(hgc.GetView))
            {
                lucyVerticalOrbitAngle += Time.deltaTime * 180f;
                Vector3 offset = Quaternion.Euler(lucyVerticalOrbitAngle, 0f, 0f) * (Vector3.forward * 3f);
                hgc.transform.position = GorillaTagger.Instance.headCollider.transform.position + offset;
                hgc.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position);
            }
        }

        public static float lucyCrownOrbitAngle;
        public static void LucyCrown()
        {
            EnsureLucySummoned();
            HalloweenGhostChaser hgc = Lucy;
            if (hgc != null && OwnsGhost(hgc.GetView))
            {
                lucyCrownOrbitAngle += Time.deltaTime * 360f;
                Vector3 offset = Quaternion.Euler(0f, lucyCrownOrbitAngle, 0f) * (Vector3.forward * 0.6f);
                hgc.transform.position = GorillaTagger.Instance.headCollider.transform.position + offset + Vector3.up * 0.6f;
                hgc.transform.LookAt(GorillaTagger.Instance.headCollider.transform.position + Vector3.up * 0.6f);
            }
        }

        public static void HelicopterLucy()
        {
            EnsureLucySummoned();
            HalloweenGhostChaser hgc = Lucy;
            if (hgc != null && OwnsGhost(hgc.GetView))
                hgc.transform.Rotate(Vector3.up * (Time.deltaTime * 1000f));
        }

        public static void HandGrabLucy()
        {
            HalloweenGhostChaser hgc = Lucy;
            if (hgc != null && OwnsGhost(hgc.GetView))
            {
                if (ControllerInputPoller.instance.rightControllerGripFloat > 0.5f)
                {
                    hgc.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                    hgc.transform.rotation = GorillaTagger.Instance.rightHandTransform.rotation;
                }
            }
        }

        public static void LucyOrbitGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    EnsureLucySummoned();
                    HalloweenGhostChaser hgc = Lucy;
                    if (hgc != null && OwnsGhost(hgc.GetView))
                    {
                        lucyOrbitAngle += Time.deltaTime * 180f;
                        Vector3 offset = Quaternion.Euler(0f, lucyOrbitAngle, 0f) * (Vector3.forward * 3f);
                        hgc.transform.position = lockTarget.headMesh.transform.position + offset + Vector3.up * 0.5f;
                        hgc.transform.LookAt(lockTarget.headMesh.transform.position);
                    }
                    
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        private static float lucyBackshotOriginalCatch = -1f;

        public static void LucyBackshotsGun() => LucyThrustGun(false);

        public static void LucyHeadGun() => LucyThrustGun(true);

        private static void LucyThrustGun(bool underMode)
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    EnsureLucySummoned();
                    HalloweenGhostChaser hgc = Lucy;
                    if (hgc != null && OwnsGhost(hgc.GetView))
                    {
                        if (lucyBackshotOriginalCatch < 0f)
                        {
                            lucyBackshotOriginalCatch = hgc.catchDistance;
                        }

                        if (hgc.currentState == HalloweenGhostChaser.ChaseState.Grabbing)
                        {
                            hgc.currentState = HalloweenGhostChaser.ChaseState.Chasing;
                        }
                        hgc.catchDistance = 0f;
                        hgc.targetPlayer = GetPlayerFromVRRig(lockTarget);
                        hgc.followTarget = lockTarget.headMesh.transform;

                        float thrust = (Mathf.Sin(Time.time * 7f) * 0.5f + 0.5f) * 0.35f;

                        if (underMode)
                        {
                            Vector3 fwd = lockTarget.headMesh.transform.forward;
                            fwd = new Vector3(fwd.x, 0f, fwd.z).normalized;
                            Vector3 chestBottom = lockTarget.headMesh.transform.position + fwd * 0.25f - Vector3.up * 0.95f;
                            Vector3 anchor = chestBottom - Vector3.up * 0.55f;
                            hgc.transform.position = anchor - fwd * thrust;
                            hgc.transform.LookAt(chestBottom);
                        }
                        else
                        {
                            Vector3 back = -lockTarget.headMesh.transform.forward;
                            back = new Vector3(back.x, 0f, back.z).normalized;
                            Vector3 basePos = lockTarget.headMesh.transform.position - Vector3.up * 0.45f + back * 0.45f;
                            hgc.transform.position = basePos - back * thrust;
                            hgc.transform.LookAt(new Vector3(lockTarget.headMesh.transform.position.x, hgc.transform.position.y, lockTarget.headMesh.transform.position.z));
                        }
                    }
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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
                    lockTarget = null;

                    HalloweenGhostChaser hgc = Lucy;
                    if (hgc != null && lucyBackshotOriginalCatch >= 0f)
                    {
                        hgc.catchDistance = lucyBackshotOriginalCatch;
                        lucyBackshotOriginalCatch = -1f;
                    }
                }
            }
        }

        public static void LucyBodyguard()
        {
            EnsureLucySummoned();
            HalloweenGhostChaser hgc = Lucy;
            if (hgc != null && OwnsGhost(hgc.GetView))
            {
                VRRig closestThreat = null;
                float closestDist = 5f;
                foreach (VRRig rig in VRRigCache.ActiveRigs)
                {
                    if (rig != null && !rig.IsLocal())
                    {
                        float d = Vector3.Distance(GorillaTagger.Instance.headCollider.transform.position, rig.transform.position);
                        if (d < closestDist)
                        {
                            closestDist = d;
                            closestThreat = rig;
                        }
                    }
                }

                if (closestThreat != null)
                    LucyAttack(closestThreat.GetPlayer());
                else
                {
                    Vector3 guardPos = GorillaTagger.Instance.headCollider.transform.position + GorillaTagger.Instance.headCollider.transform.forward * 2f;
                    hgc.transform.position = Vector3.MoveTowards(hgc.transform.position, guardPos, Time.deltaTime * 8f);
                }
            }
            
        }

        public static void LucyFlingGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    HalloweenGhostChaser hgc = Lucy;
                    if (hgc != null && OwnsGhost(hgc.GetView))
                    {
                        hgc.transform.position = lockTarget.transform.position - Vector3.up * 1.5f;
                        hgc.currentState = HalloweenGhostChaser.ChaseState.Grabbing;
                        hgc.grabTime = Time.time;
                        hgc.targetPlayer = lockTarget.GetPlayer();
                        hgc.currentSpeed = 50f;
                    }
                    
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void RideLucy()
        {
            HalloweenGhostChaser hgc = Lucy;
            if (hgc != null)
            {
                GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
                GorillaTagger.Instance.transform.position = (hgc.skullTransform != null ? hgc.skullTransform.position : hgc.transform.position) + Vector3.up * 0.3f;
            }
        }


        public static void DespawnLucy()
        {
            foreach (var hgc in UnityEngine.Resources.FindObjectsOfTypeAll<HalloweenGhostChaser>())
            {
                if (hgc.gameObject.scene.isLoaded && OwnsGhost(hgc.GetView))
                {
                    hgc.currentState = HalloweenGhostChaser.ChaseState.Dormant;
                    hgc.isSummoned = false;
                }
            }
        }





        public static void LucyChase(NetPlayer player)
        {
            HalloweenGhostChaser hgc = Lucy;
            if (hgc != null && OwnsGhost(hgc.GetView))
            {
                hgc.currentState = HalloweenGhostChaser.ChaseState.Chasing;
                hgc.targetPlayer = player;
                hgc.followTarget = GorillaTagger.Instance.offlineVRRig.transform;
            }
            else
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
        }

        public static void LucyChaseGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                        LucyChase(gunTarget.GetPlayer());
                }
            }
        }

        public static void LucyAttack(NetPlayer player)
        {
            HalloweenGhostChaser hgc = Lucy;
            if (hgc != null && OwnsGhost(hgc.GetView))
            {
                if (Time.time > hgc.grabTime + hgc.grabDuration + 0.1f)
                {
                    if (hgc.targetPlayer != player)
                    {
                        hgc.currentState = HalloweenGhostChaser.ChaseState.Dormant;
                        SendSerialize(hgc.GetView);
                    }
                    hgc.currentState = HalloweenGhostChaser.ChaseState.Grabbing;
                    hgc.grabTime = Time.time;
                    hgc.targetPlayer = player;
                }
            }
            else
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
        }

        public static void LucyAttackGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    LucyAttack(lockTarget.GetPlayer());

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void LucyHarassGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    EnsureLucySummoned();
                    HalloweenGhostChaser hgc = Lucy;
            if (hgc != null && OwnsGhost(hgc.GetView))
                    {
                        if (Time.time > lucyDelay)
                        {
                            hgc.currentState = hgc.currentState == HalloweenGhostChaser.ChaseState.Grabbing ? HalloweenGhostChaser.ChaseState.Chasing : HalloweenGhostChaser.ChaseState.Grabbing;
                            hgc.transform.position = lockTarget.transform.position + Vector3.up;
                            hgc.currentSpeed = 0f;
                            hgc.targetPlayer = GetPlayerFromVRRig(lockTarget);
                            hgc.followTarget = lockTarget.transform;
                            lucyDelay = Time.time + 0.1f;
                        }
                    }
                    else
                        NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void LucyAttackAll()
        {
            HalloweenGhostChaser hgc = Lucy;
            if (SerializePatch.OverrideSerialization != null)
            {
                SerializePatch.OverrideSerialization = () => {
                    MassSerialize(true, new[] { hgc.GetView });
                    return false;
                };
            }

            if (hgc != null && OwnsGhost(hgc.GetView))
            {
                if (Time.time > hgc.grabTime + hgc.grabDuration + 0.1f)
                {
                    foreach (NetPlayer player in NetworkSystem.Instance.PlayerListOthers)
                    {
                        hgc.currentState = HalloweenGhostChaser.ChaseState.Grabbing;
                        hgc.grabTime = Time.time;
                        hgc.targetPlayer = player;
                        SendSerialize(hgc.GetView, new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } });
                    }
                }
            }
            else
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
        }

        public static float lucyDelay;
        public static void SpazLucy()
        {
            HalloweenGhostChaser hgc = Lucy;
            if (hgc != null && OwnsGhost(hgc.GetView))
            {
                if (Time.time > lucyDelay)
                {
                    hgc.timeGongStarted = hgc.timeGongStarted == 0f ? Time.time : 0f;
                    hgc.currentState = HalloweenGhostChaser.ChaseState.Gong;
                    hgc.isSummoned = true;
                    lucyDelay = Time.time + 0.1f;
                }
            }
            
        }

        public static void AnnoyingLucy()
        {
            HalloweenGhostChaser hgc = Lucy;
            if (hgc != null && OwnsGhost(hgc.GetView))
            {
                if (Time.time > lucyDelay)
                {
                    hgc.timeGongStarted = Time.time;
                    hgc.grabTime = Time.time;
                    hgc.currentState = hgc.currentState == HalloweenGhostChaser.ChaseState.Gong ? HalloweenGhostChaser.ChaseState.Grabbing : HalloweenGhostChaser.ChaseState.Gong;
                    hgc.targetPlayer = GetRandomPlayer(true);
                    lucyDelay = Time.time + 0.1f;
                }
            }
            
        }

        public static void BecomeLucy()
        {
            if (!NetworkSystem.Instance.IsMasterClient)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
                return;
            }

            if (Lucy != null)
            {
                EnsureLucySummoned();
                VRRig.LocalRig.enabled = false;
                VRRig.LocalRig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position - Vector3.up * 99999f;

                Lucy.transform.position = GorillaTagger.Instance.bodyCollider.transform.position;
                Lucy.transform.rotation = GorillaTagger.Instance.headCollider.transform.rotation;

                Lucy.currentState = HalloweenGhostChaser.ChaseState.Chasing;
                Lucy.targetPlayer = null;
            }
        }

        public static void MoveLucyGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    EnsureLucySummoned();
                    if (Lucy != null && OwnsGhost(Lucy.GetView))
                        Lucy.transform.position = NewPointer.transform.position + Vector3.up;
                }
            }
        }

        public static void FastLucy()
        {
            HalloweenGhostChaser hgc = Lucy;
            if (hgc != null && OwnsGhost(hgc.GetView))
                hgc.currentSpeed = 10f;
            
        }

        public static void SlowLucy()
        {
            HalloweenGhostChaser hgc = Lucy;
            if (hgc != null && OwnsGhost(hgc.GetView))
                hgc.currentSpeed = 1f;
            
        }

        public static void SpawnLurker()
        {
            if (Lurker != null && OwnsGhost(Lurker.GetView))
                Lurker.currentState = LurkerGhost.ghostState.patrol;
            
        }

        public static void MoveLurkerGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    if (Lurker != null && OwnsGhost(Lurker.GetView))
                        Lurker.transform.position = NewPointer.transform.position + Vector3.up;
                    
                }
            }
        }

        public static void DespawnLurker()
        {
            if (Lurker != null && OwnsGhost(Lurker.GetView))
            {
                Lurker.currentState = LurkerGhost.ghostState.patrol;
            }
            
        }

        public static void LurkerAttack(NetPlayer player)
        {
            if (Lurker != null && OwnsGhost(Lurker.GetView))
            {
                if (Lurker.targetPlayer != player)
                {
                    Lurker.ChangeState(LurkerGhost.ghostState.patrol);
                    SendSerialize(Lurker.GetView);
                }

                Lurker.currentState = LurkerGhost.ghostState.possess;
                Lurker.targetPlayer = player;
            }
            
        }

        public static void LurkerAttackGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    LurkerAttack(lockTarget.GetPlayer());

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void LurkerAttackAll()
        {
            if (SerializePatch.OverrideSerialization != null)
            {
                SerializePatch.OverrideSerialization = () => {
                    MassSerialize(true, new[] { Lurker.GetView });
                    return false;
                };
            }

            if (Lurker != null && OwnsGhost(Lurker.GetView))
            {
                if (Lurker.currentState != LurkerGhost.ghostState.possess)
                {
                    foreach (NetPlayer player in NetworkSystem.Instance.PlayerListOthers)
                    {
                        Lurker.currentState = LurkerGhost.ghostState.possess;
                        Lurker.targetPlayer = player;
                        SendSerialize(Lurker.GetView, new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } });
                    }
                }
            }
            else
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
        }

        public static float lurkerDelay;
        public static void SpazLurker()
        {
            if (Lurker != null && OwnsGhost(Lurker.GetView))
            {
                if (Time.time > lurkerDelay)
                {
                    Lurker.currentState = Lurker.currentState == LurkerGhost.ghostState.charge ? LurkerGhost.ghostState.seek : LurkerGhost.ghostState.charge;
                    Lurker.targetPlayer = GetRandomPlayer(true);
                    lurkerDelay = Time.time + 0.1f;
                }
            }
            
        }

        public static void BreakLurker()
        {
            if (Lurker != null && OwnsGhost(Lurker.GetView))
            {
                Lurker.currentState = Lurker.currentState == LurkerGhost.ghostState.charge ? LurkerGhost.ghostState.possess : LurkerGhost.ghostState.charge;
                Lurker.targetPlayer = GetRandomPlayer(true);

                SendSerialize(Lurker.GetView);
            }
            
        }

        public static void AnnoyingLurker()
        {
            if (Lurker != null && OwnsGhost(Lurker.GetView))
            {
                if (Time.time > lurkerDelay)
                {
                    Lurker.currentState = Lurker.currentState == LurkerGhost.ghostState.possess ? LurkerGhost.ghostState.charge : LurkerGhost.ghostState.possess;
                    Lurker.targetPlayer = GetRandomPlayer(true);
                    lurkerDelay = Time.time + 0.1f;
                }
            }
            
        }

        public static void BecomeLurker()
        {
            if (!NetworkSystem.Instance.IsMasterClient)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
                return;
            }

            if (Lurker != null)
            {
                VRRig.LocalRig.enabled = false;
                VRRig.LocalRig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position - Vector3.up * 99999f;

                Lurker.transform.position = GorillaTagger.Instance.bodyCollider.transform.position;
                Lurker.transform.rotation = GorillaTagger.Instance.headCollider.transform.rotation;

                Lurker.currentState = LurkerGhost.ghostState.seek;
                SerializePatch.OverrideSerialization = () => {
                    MassSerialize(true, new[] { GorillaTagger.Instance.myVRRig.GetView });

                    foreach (NetPlayer Player in NetworkSystem.Instance.PlayerListOthers)
                    {
                        Lurker.targetPlayer = Player;
                        SendSerialize(Lurker.GetView, new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                    }

                    RPCProtection();

                    return false;
                };
            }
        }

        public static void BetaSetVelocityPlayer(NetPlayer victim, Vector3 velocity)
        {
            if (velocity.sqrMagnitude > 20f)
                velocity = Vector3.Normalize(velocity) * 20f;

            GorillaGuardianManager gman = (GorillaGuardianManager)GorillaGameManager.instance;
            if (gman.IsPlayerGuardian(NetworkSystem.Instance.LocalPlayer))
            {
                GetNetworkViewFromVRRig(GetVRRigFromPlayer(victim)).SendRPC("GrabbedByPlayer", victim, true, false, false);
                GetNetworkViewFromVRRig(GetVRRigFromPlayer(victim)).SendRPC("DroppedByPlayer", victim, velocity);
            }
            else
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You must be guardian.");
        }

        public static void BetaSetVelocityTargetGroup(RpcTarget victim, Vector3 velocity)
        {
            if (velocity.sqrMagnitude > 20f)
                velocity = Vector3.Normalize(velocity) * 20f;

            GorillaGuardianManager gman = (GorillaGuardianManager)GorillaGameManager.instance;
            if (gman.IsPlayerGuardian(NetworkSystem.Instance.LocalPlayer))
            {
                switch (victim)
                {
                    case RpcTarget.All:
                        {
                            foreach (VRRig rig in VRRigCache.ActiveRigs)
                            {
                                GetNetworkViewFromVRRig(rig).SendRPC("GrabbedByPlayer", GetPlayerFromVRRig(rig), true, false, false);
                                GetNetworkViewFromVRRig(rig).SendRPC("DroppedByPlayer", GetPlayerFromVRRig(rig), velocity);
                            }
                            break;
                        }
                    case RpcTarget.Others:
                    {
                        foreach (var rig in VRRigCache.ActiveRigs.Where(rig => !rig.isLocal))
                        {
                            GetNetworkViewFromVRRig(rig).SendRPC("GrabbedByPlayer", GetPlayerFromVRRig(rig), true, false, false);
                            GetNetworkViewFromVRRig(rig).SendRPC("DroppedByPlayer", GetPlayerFromVRRig(rig), velocity);
                        }

                        break;
                    }
                    case RpcTarget.MasterClient:
                    {
                        GetNetworkViewFromVRRig(GetVRRigFromPlayer(NetworkSystem.Instance.MasterClient)).SendRPC("GrabbedByPlayer", RpcTarget.Others, true, false, false);
                        GetNetworkViewFromVRRig(GetVRRigFromPlayer(NetworkSystem.Instance.MasterClient)).SendRPC("DroppedByPlayer", RpcTarget.Others, velocity);
                        break;
                    }
                }
            }
            else
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You must be guardian.");
        }

        private static float grabDelay;
        public static void GrabGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true) && Time.time > grabDelay)
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        GorillaGuardianManager gman = (GorillaGuardianManager)GorillaGameManager.instance;
                        if (gman.IsPlayerGuardian(NetworkSystem.Instance.LocalPlayer))
                        {
                            GetNetworkViewFromVRRig(gunTarget).SendRPC("GrabbedByPlayer", RpcTarget.Others, true, false, false);
                            RPCProtection();
                        }
                        else
                            NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You must be guardian.");
                        grabDelay = Time.time + 0.1f;
                    }
                }
            }
        }

        public static void GrabAll()
        {
            if (rightGrab && Time.time > grabDelay)
            {
                grabDelay = Time.time + 0.1f;
                GorillaGuardianManager guardianManager = (GorillaGuardianManager)GorillaGameManager.instance;
                if (guardianManager.IsPlayerGuardian(NetworkSystem.Instance.LocalPlayer))
                {
                    foreach (var plr in VRRigCache.ActiveRigs.Where(plr => !plr.isLocal))
                    {
                        GetNetworkViewFromVRRig(plr).SendRPC("GrabbedByPlayer", RpcTarget.Others, true, false, false);
                        RPCProtection();
                    }
                }
                else
                    NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You must be guardian.");
            }
        }

        private static float releaseDelay;
        public static void ReleaseGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true) && Time.time > releaseDelay)
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        GorillaGuardianManager gman = (GorillaGuardianManager)GorillaGameManager.instance;
                        if (gman.IsPlayerGuardian(NetworkSystem.Instance.LocalPlayer))
                        {
                            GetNetworkViewFromVRRig(gunTarget).SendRPC("DroppedByPlayer", RpcTarget.Others, new Vector3(0f, 0f, 0f));
                            RPCProtection();
                        }
                        else
                            NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You must be guardian.");

                        releaseDelay = Time.time + 0.1f;
                    }
                }
            }
        }

        public static void ReleaseAll()
        {
            if (rightTrigger > 0.5f && Time.time > releaseDelay)
            {
                releaseDelay = Time.time + 0.1f;
                GorillaGuardianManager guardianManager = (GorillaGuardianManager)GorillaGameManager.instance;
                if (guardianManager.IsPlayerGuardian(NetworkSystem.Instance.LocalPlayer))
                {
                    foreach (var plr in VRRigCache.ActiveRigs.Where(plr => !plr.isLocal))
                    {
                        GetNetworkViewFromVRRig(plr).SendRPC("DroppedByPlayer", RpcTarget.Others, new Vector3(0f, 0f, 0f));
                        RPCProtection();
                    }
                }
                else
                    NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You must be guardian.");
            }
        }

        private static float flingDelay;
        public static void FlingGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true) && Time.time > flingDelay)
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        BetaSetVelocityPlayer(GetPlayerFromVRRig(gunTarget), new Vector3(0f, 19.9f, 0f) );
                        RPCProtection();
                        flingDelay = Time.time + 0.1f;
                    }
                }
            }
        }

        public static void FlingAll()
        {
            if (rightTrigger > 0.5f && Time.time > flingDelay)
            {
                flingDelay = Time.time + 0.1f;

                BetaSetVelocityTargetGroup(RpcTarget.Others, new Vector3(0f, 19.9f, 0f));
                RPCProtection();
            }
        }

        public static void SpazPlayerGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > flingDelay)
                    {
                        BetaSetVelocityPlayer(GetPlayerFromVRRig(lockTarget), RandomVector3(50f));
                        RPCProtection();
                        flingDelay = Time.time + 0.1f;
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void SpazAllPlayers()
        {
            if (rightTrigger > 0.5f && Time.time > flingDelay)
            {
                flingDelay = Time.time + 0.1f;
                BetaSetVelocityTargetGroup(RpcTarget.Others, RandomVector3(50f));
                RPCProtection();
            }
        }

        public static void BlockCrashGun() { }

        public static void BlockCrashAll() { }

        private static int archiveIncrement;
        public static int GetProjectileIncrement(Vector3 Position, Vector3 Velocity, float Scale)
        {
            try
            {
                GameObject SlingshotProjectileGameObject = new GameObject("SlingshotProjectileHolder");
                SlingshotProjectile SlingshotProjectile = SlingshotProjectileGameObject.AddComponent<SlingshotProjectile>();

                int Data = ProjectileTracker.AddAndIncrementLocalProjectile(SlingshotProjectile, Velocity, Position, Scale);
                archiveIncrement = Data;

                Object.Destroy(SlingshotProjectileGameObject);
                return Data;
            } catch
            {
                LogManager.Log("Falling back to archiveIncrement");

                archiveIncrement++;
                return archiveIncrement;
            }
        }

        private static float timeSinceCallInvalidated;
        public static void DisableSnowballImpactEffect()
        {
            if (PhotonNetwork.InRoom && Time.time < snowballDelay + 0.15f && Time.time > timeSinceCallInvalidated)
            {
                timeSinceCallInvalidated = Time.time + RoomSystem.callbackInstance.roomSettings.PlayerEffectLimiter.timeCooldown;

                object[] playerEffectData = new object[6];
                playerEffectData[0] = -1;
                playerEffectData[1] = -1;

                object[] sendEventData = new object[3];
                sendEventData[0] = NetworkSystem.Instance.ServerTimestamp;
                sendEventData[1] = (byte)6;
                sendEventData[2] = playerEffectData;

                PhotonNetwork.RaiseEvent(3, sendEventData, new RaiseEventOptions { Receivers = ReceiverGroup.All }, SendOptions.SendUnreliable);

                RPCProtection();
            }
        }

        public static int snowballScale = 5;
        public static void ChangeSnowballScale(bool positive = true)
        {
            if (positive)
                snowballScale++;
            else
                snowballScale--;

            if (snowballScale > 5)
                snowballScale = 0;

            if (snowballScale < 0)
                snowballScale = 5;

            Buttons.GetIndex("Change Snowball Scale").overlapText = "Change Snowball Scale <color=grey>[</color><color=green>" + (snowballScale + 1) + "</color><color=grey>]</color>";
        }

        public static int snowballMultiplicationFactor = 1;
        public static void ChangeSnowballMultiplicationFactor(bool positive = true)
        {
            if (positive)
                snowballMultiplicationFactor++;
            else
                snowballMultiplicationFactor--;

            if (snowballMultiplicationFactor > 5)
                snowballMultiplicationFactor = 1;

            if (snowballMultiplicationFactor < 1)
                snowballMultiplicationFactor = 5;

            Buttons.GetIndex("Change Snowball Multiplication Factor").overlapText = "Change Snowball Multiplication Factor <color=grey>[</color><color=green>" + snowballMultiplicationFactor + "</color><color=grey>]</color>";
        }

        public static float _snowballSpawnDelay = 0.1f;
        public static float SnowballSpawnDelay
        {
            get { return _snowballSpawnDelay * snowballMultiplicationFactor; }
            set { _snowballSpawnDelay = value; }
        }

        public static Coroutine DisableCoroutine;
        public static IEnumerator DisableSnowball(bool rigDisabled)
        {
            yield return new WaitForSeconds(0.3f);

            DistancePatch.enabled = false;

            if (rigDisabled && VRRig.LocalRig != null)
                VRRig.LocalRig.enabled = true;

            foreach (SnowballThrowable snowball in snowballDict?.Values ?? Enumerable.Empty<SnowballThrowable>())
            {
                if (snowball == null)
                    continue;

                try { snowball.SetSnowballActiveLocal(false); } catch { }
            }
        }

        public static IEnumerator InvisibleSnowball(Vector3 Pos, Vector3 Vel, int Mode, Player Target = null, int? customScale = null, bool ignoreMultiply = false)
        {
            if (!PhotonNetwork.InRoom || GorillaTagger.Instance == null || GorillaTagger.Instance.myVRRig == null || CoroutineManager.instance == null)
                yield break;

            if (Mode == 2 && Target == null)
                yield break;

            RaiseEventOptions options = null;
            switch (Mode)
            {
                case 0:
                    options = new RaiseEventOptions { Receivers = ReceiverGroup.All };
                    break;
                case 1:
                    options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
                    break;
                case 2:
                    options = new RaiseEventOptions { TargetActors = new[] { Target.ActorNumber } };
                    break;
            }

            SnowballThrowable left = GetProjectile($"{Projectiles.SnowballName}LeftAnchor");
            SnowballThrowable right = GetProjectile($"{Projectiles.SnowballName}RightAnchor");

            if (left == null || right == null)
                yield break;

            left.SetSnowballActiveLocal(true);
            right.SetSnowballActiveLocal(true);

            SendSerialize(GorillaTagger.Instance.myVRRig.reliableView, options);

            left.SetSnowballActiveLocal(false);
            right.SetSnowballActiveLocal(false);

            RPCProtection();

            yield return null;
            yield return null;

            InvisibleSnowballs = false;
            BetaSpawnSnowball(Pos, Vel, Mode, Target, customScale, ignoreMultiply);
            InvisibleSnowballs = true;

            foreach (SnowballThrowable snowball in snowballDict?.Values ?? Enumerable.Empty<SnowballThrowable>())
            {
                if (snowball == null)
                    continue;

                try { snowball.SetSnowballActiveLocal(false); } catch { }
            }

            SendSerialize(GorillaTagger.Instance.myVRRig.reliableView, options);
            RPCProtection();
        }

        public static bool SnowballHandIndex;
        public static bool NoTeleportSnowballs;
        public static bool InvisibleSnowballs;

        public static void BetaSpawnSnowball(Vector3 Pos, Vector3 Vel, int Mode, Player Target = null, int? customScale = null, bool ignoreMultiply = false)
        {
            if (InvisibleSnowballs)
            {
                CoroutineManager.instance.StartCoroutine(InvisibleSnowball(Pos, Vel, Mode, Target, customScale, ignoreMultiply));
                return;
            }

            try
            {
                if (!PhotonNetwork.InRoom || GorillaTagger.Instance == null || GorillaTagger.Instance.bodyCollider == null || GorillaTagger.Instance.myVRRig == null)
                    return;

                if (Mode == 2 && Target == null)
                    return;

                if (CoroutineManager.instance == null)
                    return;

                RaiseEventOptions options = null;
                switch (Mode)
                {
                    case 0:
                        options = new RaiseEventOptions { Receivers = ReceiverGroup.All };
                        break;
                    case 1:
                        options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
                        break;
                    case 2:
                        options = new RaiseEventOptions { TargetActors = new[] { Target.ActorNumber } };
                        break;
                }

                Vector3 archivePosition = VRRig.LocalRig != null ? VRRig.LocalRig.transform.position : Vector3.zero;
                bool isTooFar = VRRig.LocalRig != null && Vector3.Distance(Pos, GorillaTagger.Instance.bodyCollider.transform.position) > 3.9f;
                if (isTooFar)
                {
                    if (!NoTeleportSnowballs)
                        VRRig.LocalRig.enabled = false;
                    VRRig.LocalRig.transform.position = Pos + new Vector3(0f, Vel.y > 0f ? -3f : 3f, 0f);
                }

                if (NoTeleportSnowballs && isTooFar)
                {
                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, options, -10);
                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, options);
                }

                for (int i = 0; i < (ignoreMultiply ? 1 : snowballMultiplicationFactor); i++)
                {
                    SnowballHandIndex = !SnowballHandIndex;
                    Vel = Vel.ClampMagnitudeSafe(50f);

                    GrowingSnowballThrowable GrowingSnowball = GetProjectile($"{Projectiles.SnowballName}{(SnowballHandIndex ? "Right" : "Left")}Anchor") as GrowingSnowballThrowable;
                    if (GrowingSnowball == null || GrowingSnowball.changeSizeEvent == null || GrowingSnowball.snowballThrowEvent == null)
                        return;

                    DistancePatch.enabled = true;

                    if (DisableCoroutine != null)
                        CoroutineManager.instance.StopCoroutine(DisableCoroutine);

                    DisableCoroutine = CoroutineManager.instance.StartCoroutine(DisableSnowball(isTooFar && !NoTeleportSnowballs));

                    PhotonNetwork.RaiseEvent(176, new object[]
                    {
                        GrowingSnowball.changeSizeEvent._eventId,
                        customScale ?? snowballScale,
                    }, options, new SendOptions
                    {
                        Reliability = false
                    });

                    PhotonNetwork.RaiseEvent(176, new object[]
                    {
                        GrowingSnowball.snowballThrowEvent._eventId,
                        Pos,
                        Vel,
                        GetProjectileIncrement(Pos, Vel, snowballScale)
                    }, options, new SendOptions
                    {
                        Reliability = false
                    });

                    GrowingSnowballThrowable nextGrowingSnowball = GetProjectile($"{Projectiles.SnowballName}{(SnowballHandIndex ? "Left" : "Right")}Anchor") as GrowingSnowballThrowable;
                    if (nextGrowingSnowball != null)
                        nextGrowingSnowball.SetSnowballActiveLocal(true);
                }

                if (NoTeleportSnowballs && isTooFar && VRRig.LocalRig != null)
                {
                    VRRig.LocalRig.transform.position = archivePosition;
                    SendSerialize(GorillaTagger.Instance.myVRRig.GetView, options);
                }
            }
            catch (Exception e) 
            {
                LogManager.LogError($"Error in BetaSpawnSnowball: {e}");
            }

            RPCProtection();
        }

        public static void BetaSnowballImpact(Player Target)
        {
            object[] playerEffectData = new object[6];
            playerEffectData[0] = Target.ActorNumber;
            playerEffectData[1] = 0;

            object[] sendEventData = new object[3];
            sendEventData[0] = NetworkSystem.Instance.ServerTimestamp;
            sendEventData[1] = (byte)6;
            sendEventData[2] = playerEffectData;

            PhotonNetwork.RaiseEvent(3, sendEventData, new RaiseEventOptions { Receivers = ReceiverGroup.All }, SendOptions.SendUnreliable);
            RPCProtection();
        }

        private static float snowballDelay;
        public static void SnowballAirstrikeGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true) && Time.time > snowballDelay)
                {
                    BetaSpawnSnowball(NewPointer.transform.position + new Vector3(0f, 50f, 0f), Vector3.zero, 0);
                    snowballDelay = Time.time + SnowballSpawnDelay;
                }
            }
        }

        private static Vector3? snowballNukePosition;
        private static Vector3 snowballNukeVelocity;
        public static void SnowballNukeGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    snowballNukePosition ??= NewPointer.transform.position + (Vector3.up * 50f);
                    snowballNukePosition += Time.unscaledDeltaTime * Physics.gravity;
                    snowballNukeVelocity += Time.unscaledDeltaTime * Physics.gravity;

                    if (Time.time > snowballDelay)
                    {
                        BetaSpawnSnowball(snowballNukePosition.Value + RandomVector3(snowballNukeVelocity.magnitude * 0.25f).X_Z(), snowballNukeVelocity, 0);
                        snowballDelay = Time.time + SnowballSpawnDelay;
                    }
                }
            }
            else
            {
                snowballNukePosition = null;
                snowballNukeVelocity = Vector3.zero;
            }
        }

        public static void SnowballRain()
        {
            if (rightTrigger > 0.5f)
            {
                if (Time.time > snowballDelay)
                {
                    BetaSpawnSnowball(VRRig.LocalRig.transform.position + new Vector3(Random.Range(-5f, 5f), 5f, Random.Range(-5f, 5f)), Vector3.zero, 0);
                    snowballDelay = Time.time + SnowballSpawnDelay;
                }
            }
        }

        public static void SnowballHail()
        {
            if (rightTrigger > 0.5f)
            {
                if (Time.time > snowballDelay)
                {
                    BetaSpawnSnowball(VRRig.LocalRig.transform.position + new Vector3(Random.Range(-5f, 5f), 5f, Random.Range(-5f, 5f)), new Vector3(0f, -50f, 0f), 0);
                    snowballDelay = Time.time + SnowballSpawnDelay;
                }
            }
        }

        public static void SnowballFountain()
        {
            if (rightTrigger > 0.5f)
            {
                if (Time.time > snowballDelay)
                {
                    BetaSpawnSnowball(VRRig.LocalRig.transform.position + Vector3.up, new Vector3(Random.Range(-15f, 15f), Random.Range(20f, 25f), Random.Range(-15f, 15f)), 0);
                    snowballDelay = Time.time + SnowballSpawnDelay;
                }
            }
        }

        public static GameObject FountainObject;
        public static void SnowballPositionalFountain()
        {
            if (rightGrab)
            {
                if (FountainObject == null)
                {
                    FountainObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(FountainObject.GetComponent<SphereCollider>());
                    FountainObject.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
                }
                FountainObject.transform.position = GorillaTagger.Instance.rightHandTransform.position;
            }
            if (FountainObject != null)
            {
                if (rightTrigger > 0.5f)
                {
                    if (Time.time > snowballDelay)
                    {
                        BetaSpawnSnowball(FountainObject.transform.position, new Vector3(Random.Range(-15f, 15f), Random.Range(20f, 25f), Random.Range(-15f, 15f)), 0);
                        snowballDelay = Time.time + SnowballSpawnDelay;
                    }
                }
                else
                    FountainObject.GetComponent<Renderer>().material.color = buttonColors[0].GetColor(0);
            }
        }

        public static void DisableSnowballPositionalFountain()
        {
            if (FountainObject != null)
            {
                Object.Destroy(FountainObject);
                FountainObject = null;
            }
        }

        public static void SnowballOrbit()
        {
            if (rightTrigger > 0.5f)
            {
                if (Time.time > snowballDelay)
                {
                    BetaSpawnSnowball(GorillaTagger.Instance.headCollider.transform.position + new Vector3(MathF.Cos(Time.frameCount / 30f), 2f, MathF.Sin(Time.frameCount / 30f)), new Vector3(0f, 50f, 0f), 0);
                    snowballDelay = Time.time + SnowballSpawnDelay;
                }
            }
        }

        public static void SnowballAura()
        {
            if (rightTrigger > 0.5f)
            {
                if (Time.time > snowballDelay)
                {
                    BetaSpawnSnowball(GorillaTagger.Instance.headCollider.transform.position + RandomVector3(), RandomVector3() * 20f, 0);
                    snowballDelay = Time.time + SnowballSpawnDelay;
                }
            }
        }

        public static void SnowballMushroom()
        {
            if (rightTrigger > 0.5f)
            {
                if (Time.time > snowballDelay)
                {
                    int count = 15;

                    snowballDelay = Time.time + SnowballSpawnDelay * count;
                    for (int i = 0; i < count; i++)
                    {
                        float rotation = i == 0 ? 0f : (360f / count * i);
                        BetaSpawnSnowball(GorillaTagger.Instance.headCollider.transform.position + Vector3.up, (Vector3.up * 15f) + (Quaternion.Euler(0f, rotation, 0f) * Vector3.forward).normalized * 2.5f, 0);
                    }
                }
            }
        }

        public static void SnowballSpam()
        {
            if ((rightGrab || Input.GetMouseButton(0)) && Time.time > snowballDelay)
            {
                Vector3 startpos = GorillaTagger.Instance.rightHandTransform.position;
                Vector3 charvel = GTPlayer.Instance.RigidbodyVelocity;

                if (Buttons.GetIndex("Shoot Projectiles").enabled)
                {
                    charvel = GTPlayer.Instance.RigidbodyVelocity + GetGunDirection(GorillaTagger.Instance.rightHandTransform) * ShootStrength;
                    if (Input.GetMouseButton(0))
                    {
                        Ray ray = TPC.ScreenPointToRay(Input.mousePosition);
                        Physics.Raycast(ray, out var hit, 512f, NoInvisLayerMask());
                        charvel = hit.point - GorillaTagger.Instance.rightHandTransform.transform.position;
                        charvel.Normalize();
                        charvel *= ShootStrength * 2f;
                    }
                }

                if (Buttons.GetIndex("Random Direction").enabled)
                    charvel = RandomVector3(100f);

                if (Buttons.GetIndex("Above Players").enabled)
                {
                    VRRig targetRig = GetTargetPlayer();
                    startpos = targetRig.transform.position + Vector3.up;
                }

                if (Buttons.GetIndex("Rain Projectiles").enabled)
                {
                    startpos = GorillaTagger.Instance.headCollider.transform.position + new Vector3(Random.Range(-2f, 2f), 2f, Random.Range(-2f, 2f));
                    charvel = Vector3.zero;
                }

                if (Buttons.GetIndex("Projectile Aura").enabled)
                {
                    float time = Time.frameCount;
                    startpos = GorillaTagger.Instance.headCollider.transform.position + new Vector3(MathF.Cos(time / 20), 2, MathF.Sin(time / 20));
                }

                if (Buttons.GetIndex("True Projectile Aura").enabled)
                {
                    startpos = GorillaTagger.Instance.headCollider.transform.position + RandomVector3();
                    charvel = RandomVector3(10f);
                }

                if (Buttons.GetIndex("Projectile Fountain").enabled)
                {
                    startpos = GorillaTagger.Instance.headCollider.transform.position + new Vector3(0, 1, 0);
                    charvel = new Vector3(Random.Range(-10, 10), 15, Random.Range(-10, 10));
                }

                if (Buttons.GetIndex("Include Hand Velocity").enabled)
                    charvel = GTPlayer.Instance.RightHand.velocityTracker.GetAverageVelocity(true, 0);

                BetaSpawnSnowball(startpos, charvel, 0);
                snowballDelay = Time.time + SnowballSpawnDelay;
            }
        }

        public static void SnowballGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true) && Time.time > snowballDelay)
                {
                    BetaSpawnSnowball(NewPointer.transform.position + Vector3.up, new Vector3(0f, 30f, 0f), 0);
                    snowballDelay = Time.time + SnowballSpawnDelay;
                }
            }
        }

        public static void SnowballMinigun()
        {
            if ((rightGrab || Input.GetMouseButton(0)) && Time.time > snowballDelay)
            {
                Vector3 velocity = GetGunDirection(GorillaTagger.Instance.rightHandTransform) * ShootStrength;
                if (Input.GetMouseButton(0))
                {
                    Ray ray = TPC.ScreenPointToRay(Input.mousePosition);
                    Physics.Raycast(ray, out var hit, 512f, NoInvisLayerMask());
                    velocity = hit.point - GorillaTagger.Instance.rightHandTransform.transform.position;
                    velocity.Normalize();
                    velocity *= ShootStrength * 2f;
                }

                BetaSpawnSnowball(GorillaTagger.Instance.rightHandTransform.position, velocity, 0);
                snowballDelay = Time.time + SnowballSpawnDelay;
            }
        }

        public static void SnowballShotgun()
        {
            if ((rightGrab || Input.GetMouseButton(0)) && Time.time > snowballDelay)
            {
                Vector3 velocity = GetGunDirection(GorillaTagger.Instance.rightHandTransform) * ShootStrength;
                if (Input.GetMouseButton(0))
                {
                    Ray ray = TPC.ScreenPointToRay(Input.mousePosition);
                    Physics.Raycast(ray, out var hit, 512f, NoInvisLayerMask());
                    velocity = hit.point - GorillaTagger.Instance.rightHandTransform.transform.position;
                    velocity.Normalize();
                    velocity *= ShootStrength * 2f;
                }

                for (int i = 0; i < 5; i++)
                    BetaSpawnSnowball(GorillaTagger.Instance.rightHandTransform.position, velocity + RandomVector3(5f), 0);

                snowballDelay = Time.time + (SnowballSpawnDelay * 5f);
            }
        }

        public static void SnowballWall()
        {
            if ((rightGrab || Input.GetMouseButton(0)) && Time.time > snowballDelay)
            {
                Vector3 velocity = GetGunDirection(GorillaTagger.Instance.rightHandTransform) * ShootStrength;
                if (Input.GetMouseButton(0))
                {
                    Ray ray = TPC.ScreenPointToRay(Input.mousePosition);
                    Physics.Raycast(ray, out var hit, 512f, NoInvisLayerMask());
                    velocity = hit.point - GorillaTagger.Instance.rightHandTransform.transform.position;
                    velocity.Normalize();
                    velocity *= ShootStrength * 2f;
                }

                for (int x = -2; x <= 2; x++)
                {
                    for (int y = -2; y <= 2; y++)
                    {
                        var (_, _, up, _, right) = ControllerUtilities.GetTrueRightHand();
                        BetaSpawnSnowball(GorillaTagger.Instance.rightHandTransform.position + (right * (x * 0.666f)) + (up * (y * 0.666f)), velocity, 0);
                    }
                }

                snowballDelay = Time.time + (SnowballSpawnDelay * 25f);
            }
        }

        public static GameObject BombObject;
        public static void SnowballBomb()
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
                    if (Time.time > snowballDelay)
                    {
                        for (int i = 0; i < 10; i++)
                            BetaSpawnSnowball(BombObject.transform.position, RandomVector3(500f), 0);

                        snowballDelay = Time.time + (SnowballSpawnDelay * 10f);
                    }

                    Object.Destroy(BombObject);
                    BombObject = null;
                }
                else
                    BombObject.GetComponent<Renderer>().material.color = buttonColors[0].GetColor(0);
            }
        }

        private static float rpgDelay;
        private static bool rpgShot;

        public static void SnowballGrenade()
        {
            if (rightGrab && !rpgShot)
            {
                rpgShot = true;

                SnowballThrowable Throwable = GetProjectile("SnowballRightAnchor");
                Throwable.SetSnowballActiveLocal(true);

                Color targetColor = new Color(0f, 0.6f, 0f, 1f);
                VRRig.LocalRig.SetThrowableProjectileColor(true, targetColor);
                Throwable.randomizeColor = true;
                Throwable.ApplyColor(targetColor);
            }
        }

        public static void SnowballRPG()
        {
            if (rightGrab && Time.time > rpgDelay && Time.time > snowballDelay)
            {
                rpgDelay = Time.time + 1f;
                rpgShot = true;

                BetaSpawnSnowball(GorillaTagger.Instance.rightHandTransform.position, GetGunDirection(GorillaTagger.Instance.rightHandTransform) * ShootStrength, 0);
                snowballDelay = Time.time + SnowballSpawnDelay;
            }
        }

        public static void OnSnowballHit(SlingshotProjectile slingshotProjectile, Collision _)
        {
            if (rpgShot && slingshotProjectile.projectileOwner == NetworkSystem.Instance.LocalPlayer)
            {
                rpgShot = false;
                if (Time.time > snowballDelay)
                {
                    for (int i = 0; i < 10; i++)
                        BetaSpawnSnowball(slingshotProjectile.transform.position + (Vector3.up * 0.3f), RandomVector3(500f), 0);

                    snowballDelay = Time.time + (SnowballSpawnDelay * 10f);
                }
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

        public static void GiveSnowballMinigun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null && Time.time > snowballDelay)
                {
                    Vector3 velocity = lockTarget.rightHandTransform.transform.forward * ShootStrength;

                    BetaSpawnSnowball(lockTarget.rightHandTransform.transform.position, velocity, 0);
                    snowballDelay = Time.time + SnowballSpawnDelay;
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void SnowballParticleGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true) && Time.time > snowballDelay)
                {
                    BetaSpawnSnowball(NewPointer.transform.position + new Vector3(0f, 0.1f, 0f), new Vector3(0f, 0f, 0f), 0);
                    snowballDelay = Time.time + SnowballSpawnDelay;
                }
            }
        }

        public static void SnowballImpactEffectGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true) && Time.time > snowballDelay)
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        snowballDelay = Time.time + SnowballSpawnDelay;
                        BetaSnowballImpact(NetPlayerToPlayer(GetPlayerFromVRRig(gunTarget)));
                    }
                }
            }
        }

        public static void SnowballPunchMod()
        {
            if (Time.time > snowballDelay)
            {
                foreach (VRRig rig in VRRigCache.ActiveRigs)
                {
                    if (!rig.isLocal && (Vector3.Distance(GorillaTagger.Instance.leftHandTransform.position, rig.headMesh.transform.position) < 0.25f || Vector3.Distance(GorillaTagger.Instance.rightHandTransform.position, rig.headMesh.transform.position) < 0.25f))
                    {
                        Vector3 targetDirection = GorillaTagger.Instance.headCollider.transform.position - rig.headMesh.transform.position;
                        BetaSpawnSnowball(GorillaTagger.Instance.headCollider.transform.position + new Vector3(0f, 0.5f, 0f) + new Vector3(targetDirection.x, 0f, targetDirection.z).normalized / 1.7f, new Vector3(0f, -500f, 0f), 2, NetPlayerToPlayer(GetPlayerFromVRRig(rig)));
                        
                        if (Buttons.GetIndex("Graphic Punch Mod").enabled)
                            Projectiles.BetaFireProjectile("AppleLeftAnchor", rig.headMesh.transform.position, Vector3.down * 600f, new Color32(100, 0, 0, 255));

                        snowballDelay = Time.time + SnowballSpawnDelay;
                    }
                }
            }
        }

        private static readonly Dictionary<VRRig, float> boxingDelay = new Dictionary<VRRig, float> { };
        public static void SnowballBoxing()
        {
            foreach (VRRig rig1 in VRRigCache.ActiveRigs)
            {
                if (Time.time < GetBoxingDelay(rig1))
                    continue;

                foreach (VRRig rig2 in VRRigCache.ActiveRigs)
                {
                    if (rig2 == rig1) continue;
                    if (Vector3.Distance(rig2.leftHandTransform.position, rig1.headMesh.transform.position) < 0.25f || Vector3.Distance(rig2.rightHandTransform.position, rig1.headMesh.transform.position) < 0.25f)
                    {
                        Vector3 targetDirection = rig2.headMesh.transform.position - rig1.headMesh.transform.position;
                        BetaSpawnSnowball(rig1.headMesh.transform.position + new Vector3(0f, 0.5f, 0f) + new Vector3(targetDirection.x, 0f, targetDirection.z).normalized / 1.7f, new Vector3(0f, -500f, 0f), 2, rig1.GetPhotonPlayer());
                        SetBoxingDelay(rig1);
                    }
                }
            }
        }

        public static void SnowballDash()
        {
            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (Time.time < GetBoxingDelay(rig))
                    return;

                if (!rig.isOfflineVRRig && rig.rightThumb.calcT > 0.5f)
                {
                    BetaSpawnSnowball(rig.headMesh.transform.position + new Vector3(0f, 0.5f, 0f) + new Vector3(-rig.headMesh.transform.forward.x, 0f, -rig.headMesh.transform.forward.z) * 1.5f, new Vector3(0f, -300f, 0f), 2, rig.GetPhotonPlayer());
                    SetBoxingDelay(rig);
                }
            }
        }

        public static void SnowballHighJump()
        {
            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (Time.time < GetBoxingDelay(rig))
                    return;
                Physics.Raycast(rig.bodyTransform.position - new Vector3(0f, 0.2f, 0f), Vector3.down, out var Ray, 512f, GTPlayer.Instance.locomotionEnabledLayers);

                if (!rig.isOfflineVRRig && (Ray.distance > 0.12f && Ray.distance < 0.2f))
                {
                    BetaSpawnSnowball(rig.headMesh.transform.position + new Vector3(0f, -0.7f, 0f), new Vector3(0f, -500f, 0f), 2, rig.GetPhotonPlayer());
                    SetBoxingDelay(rig);
                }
            }
        }

        public static AudioClip KameStart;
        public static AudioClip KameStop;
        public static Guid KameSound;
        public static Coroutine KameStartCoroutine;

        public static void Enable_Kamehameha()
        {
            KameStart = LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Overpowered/Kamehameha/start.ogg", "Audio/Mods/Overpowered/Kamehameha/start.ogg");
            KameStop = LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Overpowered/Kamehameha/end.ogg", "Audio/Mods/Overpowered/Kamehameha/end.ogg");

        }

        public static void Kamehameha()
        {
            if (!PhotonNetwork.InRoom) return;
            bool attacking = leftGrab && rightGrab && leftTrigger > 0.5f && rightTrigger > 0.5f;
            switch (attacking)
            {
                case true when KameStartCoroutine == null:
                    KameStartCoroutine = CoroutineManager.instance.StartCoroutine(StartKame());
                    break;
                case false when KameStartCoroutine != null:
                    CoroutineManager.instance.StopCoroutine(KameStartCoroutine);
                    KameStartCoroutine = null;

                    CoroutineManager.instance.StartCoroutine(EndKame());
                    break;
            }
        }

        public static GameObject cursor;
        public static IEnumerator StartKame()
        {
            PlayKameSound(KameStart);
            yield return new WaitForSeconds(0.5f);

            GrowingSnowballThrowable leftSnowball = GetProjectile($"{Projectiles.SnowballName}LeftAnchor") as GrowingSnowballThrowable;
            GrowingSnowballThrowable rightSnowball = GetProjectile($"{Projectiles.SnowballName}RightAnchor") as GrowingSnowballThrowable;
            GrowingSnowballThrowable[] snowballs = { leftSnowball, rightSnowball };

            foreach (GrowingSnowballThrowable snowball in snowballs)
                snowball.SetSnowballActiveLocal(true);

            float startTime = Time.time;

            while (true)
            {
                try
                {
                    if (cursor == null)
                    {
                        cursor = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        cursor.transform.localScale = new Vector3(0.05f, 0.05f, 0.05f);
                        cursor.GetComponent<Renderer>().material.color = Color.white;

                        Object.Destroy(cursor.GetComponent<Collider>());
                    }

                    Physics.Raycast(GorillaTagger.Instance.headCollider.transform.position, GorillaTagger.Instance.headCollider.transform.forward, out var RayPoint, 512f, GTPlayer.Instance.locomotionEnabledLayers);
                    cursor.transform.position = RayPoint.point == Vector3.zero ? (RayPoint.transform.position + (RayPoint.transform.forward * 20f)) : RayPoint.point;
                }
                catch { }

                try
                {
                    int sizeIndex = Mathf.Clamp((int)Mathf.Floor((Time.time - startTime) * 1.75f), 0, 5);

                    foreach (GrowingSnowballThrowable snowball in snowballs)
                    {
                        if (snowball.sizeLevel != sizeIndex)
                            snowball.SetSizeLevelAuthority(sizeIndex);
                    }

                    VRRig.LocalRig.SetThrowableProjectileColor(true, Color.white);
                    leftSnowball.randomizeColor = true;
                    leftSnowball.ApplyColor(Color.white);

                    VRRig.LocalRig.SetThrowableProjectileColor(false, Color.cyan);
                    rightSnowball.randomizeColor = true;
                    rightSnowball.ApplyColor(Color.cyan);
                }
                catch { }

                Vector3 snowballPosition = GorillaTagger.Instance.leftHandTransform.position.Lerp(GorillaTagger.Instance.rightHandTransform.position, 0.5f);

                foreach (Transform handTransform in new[] { GorillaTagger.Instance.leftHandTransform, GorillaTagger.Instance.rightHandTransform })
                {
                    handTransform.position = snowballPosition;
                    handTransform.rotation = RandomQuaternion();
                }

                yield return null;
            }
        }

        public static IEnumerator EndKame()
        {
            PlayKameSound(KameStop);
            yield return new WaitForSeconds(0.5f);

            float startTime = Time.time;

            while (Time.time - startTime < 3f)
            {
                if (cursor == null)
                {
                    cursor = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    cursor.transform.localScale = new Vector3(0.05f, 0.05f, 0.05f);
                    cursor.GetComponent<Renderer>().material.color = Color.white;

                    Object.Destroy(cursor.GetComponent<Collider>());
                }

                try
                {
                    Physics.Raycast(GorillaTagger.Instance.headCollider.transform.position, GorillaTagger.Instance.headCollider.transform.forward, out var RayPoint, 512f, GTPlayer.Instance.locomotionEnabledLayers);
                    cursor.transform.position = RayPoint.point == Vector3.zero ? (RayPoint.transform.position + (RayPoint.transform.forward * 20f)) : RayPoint.point;
                }
                catch { }

                Vector3 snowballPosition = GorillaTagger.Instance.leftHandTransform.position.Lerp(GorillaTagger.Instance.rightHandTransform.position, 0.5f);
                Vector3 targetDirection = (cursor.transform.position - snowballPosition).normalized * 60f;

                BetaSpawnSnowball(snowballPosition, targetDirection, 0);
                yield return new WaitForSeconds(SnowballSpawnDelay);
            }

            Vector3 _ = GorillaTagger.Instance.leftHandTransform.position.Lerp(GorillaTagger.Instance.rightHandTransform.position, 0.5f);
            Vector3 __ = (cursor.transform.position - _).normalized * 30f;

            for (int i = 5; i >= 0; i--)
            {
                BetaSpawnSnowball(_, __, 0, null, i);
                yield return new WaitForSeconds(0.1f);
            }

            if (cursor != null)
                Object.Destroy(cursor);
        }

        public static void PlayKameSound(AudioClip clip)
        {
            if (RecorderPatch.enabled)
            {
                if (KameSound != Guid.Empty)
                {
                    VoiceManager.Get().StopAudioClip(KameSound);
                    KameSound = Guid.Empty;
                }
                KameSound = VoiceManager.Get().AudioClip(clip);
            }
            else
                Soundboard.PlayAudio(clip);
        }

        public static void Disable_Kamehameha()
        {
            VRRig.LocalRig.SetThrowableProjectileColor(false, Color.white);
            VRRig.LocalRig.SetThrowableProjectileColor(false, Color.white);
        }

        public static void SnowballSafetyBubble()
        {
            if (Time.time > snowballDelay)
            {
                foreach (VRRig rig in VRRigCache.ActiveRigs)
                {
                    if (!rig.isLocal)
                    {
                        if (Vector3.Distance(GorillaTagger.Instance.bodyCollider.transform.position, rig.transform.position) < 3f)
                        {
                            Vector3 targetDirection = GorillaTagger.Instance.headCollider.transform.position - rig.headMesh.transform.position;
                            BetaSpawnSnowball(GorillaTagger.Instance.headCollider.transform.position + new Vector3(0f, 0.5f, 0f) + new Vector3(targetDirection.x, 0f, targetDirection.z).normalized / 1.7f, new Vector3(0f, -500f, 0f), 2, NetPlayerToPlayer(GetPlayerFromVRRig(rig)));
                            snowballDelay = Time.time + SnowballSpawnDelay;
                            if (PhotonNetwork.InRoom)
                            {
                                GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", RpcTarget.All, 248, false, 999999f);
                            }
                            else
                                VRRig.LocalRig.PlayHandTapLocal(248, false, 999999f);
                        }
                    }
                }
            }
        }

        public static void FlingPlayer(NetPlayer player)
        {
            if (Time.time > snowballDelay)
            {
                BetaSpawnSnowball(GetVRRigFromPlayer(player).transform.position + new Vector3(0f, 0.5f, 0f) + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized / 1.7f, new Vector3(0f, -500f, 0f), 2, NetPlayerToPlayer(player));
                snowballDelay = Time.time + SnowballSpawnDelay;
            }
        }

        public static void FlingPlayer(VRRig player) => FlingPlayer(GetPlayerFromVRRig(player));

        public static void SnowballFlingGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    FlingPlayer(lockTarget);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void SnowballLaunchGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > snowballDelay)
                    {
                        int count = 10;

                        snowballDelay = Time.time + SnowballSpawnDelay * count;
                        for (int i = 0; i < count; i++)
                        {
                            float rotation = i == 0 ? 0f : (360f / count * i);
                            BetaSpawnSnowball(lockTarget.transform.position + new Vector3(0f, 0.5f, 0f) + (Quaternion.Euler(0f, rotation, 0f) * Vector3.forward).normalized / 1.7f, new Vector3(0f, -500f, 0f), 2, lockTarget.GetPhotonPlayer());
                        }
                    }
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static readonly List<GameObject> flingZones = new List<GameObject>();
        public static void SnowballFlingZone()
        {
            if (rightGrab)
            {
                bool isNearCheckpoint = false;
                foreach (var checkpoint in flingZones.Where(checkpoint => Vector3.Distance(GorillaTagger.Instance.rightHandTransform.position, checkpoint.transform.position) < 0.5f))
                {
                    isNearCheckpoint = true;
                    checkpoint.transform.position = GorillaTagger.Instance.rightHandTransform.transform.position;
                    break;
                }

                if (!isNearCheckpoint)
                {
                    GameObject newCheckpoint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(newCheckpoint.GetComponent<SphereCollider>());
                    newCheckpoint.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
                    newCheckpoint.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                    newCheckpoint.GetComponent<Renderer>().material.shader = Shader.Find("GUI/Text Shader");
                    newCheckpoint.GetComponent<Renderer>().material.color = new Color(1f, 0f, 0f, 0.3f);
                    flingZones.Add(newCheckpoint);
                }
            }

            if (rightTrigger > 0.5f)
            {
                foreach (var checkpoint in flingZones.ToList().Where(checkpoint => Vector3.Distance(GorillaTagger.Instance.rightHandTransform.position, checkpoint.transform.position) < 0.5f))
                {
                    flingZones.Remove(checkpoint);
                    Object.Destroy(checkpoint);
                }
            }

            if (Time.time > snowballDelay)
            {
                int flingCount = 0;
                foreach (VRRig rig in VRRigCache.ActiveRigs.Where(rig => !rig.IsLocal()))
                {
                    foreach (var checkpoint in flingZones)
                    {
                        if (Vector3.Distance(rig.transform.position, checkpoint.transform.position) < 0.5f || Vector3.Distance(rig.leftHandTransform.position, checkpoint.transform.position) < 0.5f || Vector3.Distance(rig.rightHandTransform.position, checkpoint.transform.position) < 0.5f)
                        {
                            BetaSpawnSnowball(checkpoint.transform.position, new Vector3(0f, -500f, 0f), 2, rig.GetPhotonPlayer());
                            flingCount++;
                        }
                    }
                }

                if (flingCount > 0)
                    snowballDelay = Time.time + SnowballSpawnDelay * flingCount;
            }
        }

        public static void DisableSnowballFlingZone()
        {
            foreach (GameObject checkpoint in flingZones)
                Object.Destroy(checkpoint);

            flingZones.Clear();
        }

        public static void SnowballFlingAll()
        {
            if (rightTrigger > 0.5f)
                FlingPlayer(GetTargetPlayer(SnowballSpawnDelay));
        }

        public static void SnowballFlingVerticalGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > snowballDelay)
                    {
                        BetaSpawnSnowball(lockTarget.headMesh.transform.position + new Vector3(0f, -0.7f, 0f), new Vector3(0f, -500f, 0f), 2, NetPlayerToPlayer(GetPlayerFromVRRig(lockTarget)));
                        snowballDelay = Time.time + SnowballSpawnDelay;
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void SnowballFlingVerticalAll()
        {
            if (rightTrigger > 0.5f && Time.time > snowballDelay)
            {
                snowballDelay = Time.time + SnowballSpawnDelay;

                Player plr = NetPlayerToPlayer(GetPlayerFromVRRig(GetTargetPlayer(SnowballSpawnDelay)));
                BetaSpawnSnowball(GetVRRigFromPlayer(plr).transform.position + new Vector3(0f, -0.7f, 0f), new Vector3(0f, -500f, 0f), 2, plr);
            }
        }

        public static void SnowballFlingTowardsGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true) && Time.time > snowballDelay)
                {
                    snowballDelay = Time.time + SnowballSpawnDelay;
                    Player plr = NetPlayerToPlayer(GetPlayerFromVRRig(GetTargetPlayer(0.5f)));
                    Vector3 targetDirection = (NewPointer.transform.position - GetVRRigFromPlayer(plr).headMesh.transform.position).normalized;
                    BetaSpawnSnowball(GetVRRigFromPlayer(plr).transform.position + new Vector3(0f, 0.5f, 0f) + new Vector3(-targetDirection.x, 0f, -targetDirection.z) / 1.7f, new Vector3(0f, -500f, 0f), 2, plr);
                }
            }
        }

        public static void SnowballFlingAwayGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true) && Time.time > snowballDelay)
                {
                    BetaSpawnSnowball(NewPointer.transform.position + new Vector3(0f, 0.1f, 0f), new Vector3(0f, -500f, 0f), 1);
                    snowballDelay = Time.time + SnowballSpawnDelay;
                }
            }
        }

        public static void SnowballFlingPlayerTowardsGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > snowballDelay)
                    {
                        Vector3 targetDirection = (lockTarget.headMesh.transform.position - GorillaTagger.Instance.headCollider.transform.position).normalized;
                        BetaSpawnSnowball(lockTarget.headMesh.transform.position + new Vector3(0f, 0.5f, 0f) + new Vector3(targetDirection.x, 0f, targetDirection.z) * 1.5f, new Vector3(0f, -100f, 0f), 2, NetPlayerToPlayer(GetPlayerFromVRRig(lockTarget)));
                        snowballDelay = Time.time + SnowballSpawnDelay;
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void SnowballFlingPlayerAwayGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > snowballDelay)
                    {
                        Vector3 targetDirection = (GorillaTagger.Instance.headCollider.transform.position - lockTarget.headMesh.transform.position).normalized;
                        BetaSpawnSnowball(lockTarget.headMesh.transform.position + new Vector3(0f, 0.5f, 0f) + new Vector3(targetDirection.x, 0f, targetDirection.z) * 1.5f, new Vector3(0f, -100f, 0f), 2, NetPlayerToPlayer(GetPlayerFromVRRig(lockTarget)));
                        snowballDelay = Time.time + SnowballSpawnDelay;
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void SnowballPushGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > snowballDelay)
                    {
                        Vector3 targetDirection = GorillaTagger.Instance.headCollider.transform.position - lockTarget.headMesh.transform.position;
                        BetaSpawnSnowball(GorillaTagger.Instance.headCollider.transform.position + new Vector3(0f, 0.5f, 0f) + new Vector3(targetDirection.x, 0f, targetDirection.z).normalized / 1.7f, new Vector3(0f, -500f, 0f), 2, NetPlayerToPlayer(GetPlayerFromVRRig(lockTarget)));
                        snowballDelay = Time.time + SnowballSpawnDelay;
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void SnowballStrongFlingGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > snowballDelay)
                    {
                        BetaSpawnSnowball(new Vector3(GorillaTagger.Instance.headCollider.transform.position.x, 1000f, GorillaTagger.Instance.headCollider.transform.position.z), new Vector3(0f, -9999f, 0f), 2, NetPlayerToPlayer(GetPlayerFromVRRig(lockTarget)));
                        snowballDelay = Time.time + SnowballSpawnDelay;
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        private static float antiReportFlingDelay;
        public static void AntiReportFling()
        {
            if (Time.time > antiReportFlingDelay)
            {
                Safety.AntiReport((vrrig, position) =>
                {
                    NetPlayer reporter = GetPlayerFromVRRig(vrrig);
                    if (reporter == null) return;

                    antiReportFlingDelay = Time.time + 0.1f;
                    BetaSetVelocityPlayer(reporter, (vrrig.transform.position - position) * 50f);
                    NotificationManager.SendNotification("<color=grey>[</color><color=purple>ANTI-REPORT</color><color=grey>]</color> " + GetPlayerName(vrrig) + " attempted to report you, they have been flung.");
                });
            }
        }

        public static void AntiReportSnowballFling()
        {
            if (Time.time > snowballDelay)
            {
                Safety.AntiReport((vrrig, position) =>
                {
                    NetPlayer reporter = GetPlayerFromVRRig(vrrig);
                    if (reporter == null) return;

                    snowballDelay = Time.time + SnowballSpawnDelay;
                    BetaSpawnSnowball(position, new Vector3(0f, -500f, 0f), 2, NetPlayerToPlayer(reporter));
                    NotificationManager.SendNotification("<color=grey>[</color><color=purple>ANTI-REPORT</color><color=grey>]</color> " + GetPlayerName(vrrig) + " attempted to report you, they have been flung.");
                });
            }
        }

        public static bool SpecialTargetRPC(PhotonView photonView, string method, RaiseEventOptions options, params object[] parameters)
        {
            if (photonView != null && parameters != null && !string.IsNullOrEmpty(method))
            {
                Hashtable rpcData = new Hashtable
                {
                    { 0, photonView.ViewID },
                    { 2, PhotonNetwork.ServerTimestamp },
                    { 3, method },
                    { 4, parameters }
                };

                if (photonView.Prefix > 0)
                    rpcData[1] = (short)photonView.Prefix;
                
                if (PhotonNetwork.PhotonServerSettings.RpcList.Contains(method))
                    rpcData[5] = (byte)PhotonNetwork.PhotonServerSettings.RpcList.IndexOf(method);

                if (options.Receivers == ReceiverGroup.All || (options.TargetActors != null && options.TargetActors.Contains(NetworkSystem.Instance.LocalPlayer.ActorNumber)))
                {
                    if (options.Receivers == ReceiverGroup.All)
                        options.Receivers = ReceiverGroup.Others;

                    if (options.TargetActors != null && options.TargetActors.Contains(NetworkSystem.Instance.LocalPlayer.ActorNumber))
                        options.TargetActors = options.TargetActors.Where(id => id != NetworkSystem.Instance.LocalPlayer.ActorNumber).ToArray();

                    PhotonNetwork.ExecuteRpc(rpcData, PhotonNetwork.LocalPlayer);
                }

                else
                {
                    PhotonNetwork.NetworkingClient.LoadBalancingPeer.OpRaiseEvent(200, rpcData, options, new SendOptions
                    {
                        Reliability = true,
                        DeliveryMode = DeliveryMode.ReliableUnsequenced,
                        Encrypt = false
                    });
                }
            }
            return false;
        }

        public static bool SpecialTimeRPC(PhotonView photonView, int timeOffset, string method, RaiseEventOptions options, params object[] parameters)
        {
            if (photonView != null && parameters != null && !string.IsNullOrEmpty(method))
            {
                Hashtable rpcData = new Hashtable
                {
                    { 0, photonView.ViewID },
                    { 2, PhotonNetwork.ServerTimestamp + timeOffset },
                    { 3, method },
                    { 4, parameters }
                };

                if (photonView.Prefix > 0)
                    rpcData[1] = (short)photonView.Prefix;

                if (PhotonNetwork.PhotonServerSettings.RpcList.Contains(method))
                    rpcData[5] = (byte)PhotonNetwork.PhotonServerSettings.RpcList.IndexOf(method);

                if (options.Receivers == ReceiverGroup.All || (options.TargetActors != null && options.TargetActors.Contains(NetworkSystem.Instance.LocalPlayer.ActorNumber)))
                {
                    if (options.Receivers == ReceiverGroup.All)
                        options.Receivers = ReceiverGroup.Others;

                    if (options.TargetActors != null && options.TargetActors.Contains(NetworkSystem.Instance.LocalPlayer.ActorNumber))
                        options.TargetActors = options.TargetActors.Where(id => id != NetworkSystem.Instance.LocalPlayer.ActorNumber).ToArray();

                    PhotonNetwork.ExecuteRpc(rpcData, PhotonNetwork.LocalPlayer);
                }

                else
                {
                    PhotonNetwork.NetworkingClient.LoadBalancingPeer.OpRaiseEvent(200, rpcData, options, new SendOptions
                    {
                        Reliability = true,
                        DeliveryMode = DeliveryMode.ReliableUnsequenced,
                        Encrypt = false
                    });
                }
            }
            return false;
        }

        public static void PhysicalFreezeGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > flingDelay)
                    {
                        BetaSetVelocityPlayer(GetPlayerFromVRRig(lockTarget), Vector3.zero);
                        RPCProtection();
                        flingDelay = Time.time + 0.1f;
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void PhysicalFreezeAll()
        {
            if (rightTrigger > 0.5f && Time.time > flingDelay)
            {
                flingDelay = Time.time + 0.1f;
                BetaSetVelocityTargetGroup(RpcTarget.Others, Vector3.zero);
                RPCProtection();
            }
        }

        public static void BringPlayer(NetPlayer player)
        {
            if (Time.time > flingDelay)
            {
                BetaSetVelocityPlayer(player, (GorillaTagger.Instance.bodyCollider.transform.position - GetVRRigFromPlayer(player).transform.position).normalized * 20f);
                RPCProtection();
                flingDelay = Time.time + 0.1f;
            }
        }

        public static void BringPlayerGun(NetPlayer player)
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    if (Time.time > flingDelay)
                    {
                        BetaSetVelocityPlayer(player, Vector3.Normalize(NewPointer.transform.position - GetVRRigFromPlayer(player).transform.position) * 50f);
                        RPCProtection();
                        flingDelay = Time.time + 0.2f;
                    }
                }
            }
        }

        public static void BringGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > flingDelay)
                    {
                        BetaSetVelocityPlayer(GetPlayerFromVRRig(lockTarget), (GorillaTagger.Instance.bodyCollider.transform.position - lockTarget.transform.position).normalized * 20f);
                        RPCProtection();
                        flingDelay = Time.time + 0.1f;
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void BringAll()
        {
            if (rightTrigger > 0.5f && Time.time > flingDelay)
            {
                flingDelay = Time.time + 0.2f;
                foreach (var plr in VRRigCache.ActiveRigs.Where(plr => !plr.isLocal))
                {
                    BetaSetVelocityPlayer(GetPlayerFromVRRig(plr), (GorillaTagger.Instance.bodyCollider.transform.position - plr.transform.position).normalized * 20f);
                    RPCProtection();
                }
            }
        }

        public static void BringAwayGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > flingDelay)
                    {
                        BetaSetVelocityPlayer(GetPlayerFromVRRig(lockTarget), (lockTarget.transform.position - GorillaTagger.Instance.bodyCollider.transform.position).normalized * 20f);
                        RPCProtection();
                        flingDelay = Time.time + 0.1f;
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void BringAwayAll()
        {
            if (rightTrigger > 0.5f && Time.time > flingDelay)
            {
                flingDelay = Time.time + 0.2f;
                foreach (var plr in VRRigCache.ActiveRigs.Where(plr => !plr.isLocal))
                {
                    BetaSetVelocityPlayer(GetPlayerFromVRRig(plr), (plr.transform.position - GorillaTagger.Instance.bodyCollider.transform.position).normalized * 20f);
                    RPCProtection();
                }
            }
        }

        public static void OrbitAll()
        {
            float scale = 5f;
            if (rightTrigger > 0.5f && Time.time > flingDelay)
            {
                flingDelay = Time.time + 0.2f;
                int index = 0;

                VRRig[] rigs = VRRigCache.ActiveRigs.Where(rig => !rig.isLocal).ToArray();
                foreach (VRRig rig in rigs)
                {
                    float offset = 360f / rigs.Length * index;
                    Vector3 targetPosition = GorillaTagger.Instance.headCollider.transform.position + new Vector3(MathF.Cos(offset + Time.time) * scale, 2, MathF.Sin(offset + Time.time) * scale);

                    BetaSetVelocityPlayer(GetPlayerFromVRRig(rig), (targetPosition - rig.transform.position) * 1f);
                    RPCProtection();
                    index++;
                }
            }
        }

        private static float thingdeb;
        public static void GiveFlyGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > thingdeb)
                    {
                        if (lockTarget.rightThumb.calcT > 0.5f)
                        {
                            BetaSetVelocityPlayer(GetPlayerFromVRRig(lockTarget), lockTarget.headMesh.transform.forward * Movement._flySpeed);
                            RPCProtection();
                        }
                        thingdeb = Time.time + 0.1f;
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void GiveFlyAll()
        {
            if (Time.time > thingdeb)
            {
                thingdeb = Time.time + 0.1f;
                foreach (var plr in VRRigCache.ActiveRigs.Where(plr => !plr.isLocal).Where(plr => plr.rightThumb.calcT > 0.5f))
                {
                    BetaSetVelocityPlayer(GetPlayerFromVRRig(plr), plr.headMesh.transform.forward * Movement._flySpeed);
                    RPCProtection();
                }
            }
        }

        public static void PunchMod()
        {
            if (Time.time > thingdeb)
            {
                foreach (VRRig rig in VRRigCache.ActiveRigs)
                {
                    bool leftHand = Vector3.Distance(GorillaTagger.Instance.leftHandTransform.position, rig.headMesh.transform.position) < 0.25f;
                    bool rightHand = Vector3.Distance(GorillaTagger.Instance.rightHandTransform.position, rig.headMesh.transform.position) < 0.25f;

                    if (!rig.isLocal && (leftHand || rightHand))
                    {
                        Vector3 vel = rightHand ? GTPlayer.Instance.RightHand.velocityTracker.GetAverageVelocity(true, 0) : GTPlayer.Instance.LeftHand.velocityTracker.GetAverageVelocity(true, 0);

                        BetaSetVelocityPlayer(GetPlayerFromVRRig(rig), vel);
                        thingdeb = Time.time + 0.1f;

                        if (Buttons.GetIndex("Graphic Punch Mod").enabled)
                            Projectiles.BetaFireProjectile("AppleLeftAnchor", rig.headMesh.transform.position, Vector3.down * 600f, new Color32(100, 0, 0, 255));
                    }
                }
            }
        }

        private static float GetBoxingDelay(VRRig rig) =>
            boxingDelay.GetValueOrDefault(rig, -1);

        private static void SetBoxingDelay(VRRig rig)
        {
            boxingDelay.Remove(rig);

            boxingDelay.Add(rig, SnowballSpawnDelay);
        }

        public static void Boxing()
        {
            foreach (VRRig rig1 in VRRigCache.ActiveRigs)
            {
                if (Time.time < GetBoxingDelay(rig1))
                    continue;

                foreach (var targetDirection in from rig2 in VRRigCache.ActiveRigs where rig2 != rig1 where Vector3.Distance(rig2.leftHandTransform.position, rig1.headMesh.transform.position) < 0.25f || Vector3.Distance(rig2.rightHandTransform.position, rig1.headMesh.transform.position) < 0.25f select (rig1.headMesh.transform.position - rig2.headMesh.transform.position) * 20f)
                {
                    BetaSetVelocityPlayer(GetPlayerFromVRRig(rig1), targetDirection);
                    SetBoxingDelay(rig1);
                }
            }
        }

        public static void BringAllGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    if (Time.time > flingDelay)
                    {
                        foreach (var plr in VRRigCache.ActiveRigs.Where(plr => !plr.isLocal))
                            BetaSetVelocityPlayer(GetPlayerFromVRRig(plr), Vector3.Normalize(NewPointer.transform.position - plr.transform.position) * 50f);
                        
                        RPCProtection();
                        flingDelay = Time.time + 0.2f;
                    }
                }
            }
        }

        public static void BringAwayAllGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    if (Time.time > flingDelay)
                    {
                        foreach (var plr in VRRigCache.ActiveRigs.Where(plr => !plr.isLocal))
                            BetaSetVelocityPlayer(GetPlayerFromVRRig(plr), Vector3.Normalize(plr.transform.position - NewPointer.transform.position) * 50f);
                        
                        RPCProtection();
                        flingDelay = Time.time + 0.2f;
                    }
                }
            }
        }

        public static void AntiStump() { }
        
        private static float slamDel;
        private static bool flip;
        public static void EffectSpamHands()
        {
            if (rightGrab)
            {
                if (Time.time > slamDel)
                {
                    GorillaGuardianManager gman = (GorillaGuardianManager)GorillaGameManager.instance;
                    if (gman.IsPlayerGuardian(NetworkSystem.Instance.LocalPlayer))
                    {
                        GameMode.ActiveNetworkHandler.NetView.GetView.RPC(flip ? "ShowSlamEffect" : "ShowSlapEffects", RpcTarget.All, GorillaTagger.Instance.rightHandTransform.position, new Vector3(Random.Range(0, 360), Random.Range(0, 360), Random.Range(0, 360)));
                        RPCProtection();
                        flip = !flip;
                    }
                    else
                        NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You must be guardian.");
                    
                    slamDel = Time.time + 0.05f;
                }
            }
            if (leftGrab)
            {
                if (Time.time > slamDel)
                {
                    GorillaGuardianManager gman = (GorillaGuardianManager)GorillaGameManager.instance;
                    if (gman.IsPlayerGuardian(NetworkSystem.Instance.LocalPlayer))
                    {
                        GameMode.ActiveNetworkHandler.NetView.GetView.RPC(flip ? "ShowSlamEffect" : "ShowSlapEffects", RpcTarget.All, GorillaTagger.Instance.leftHandTransform.position, new Vector3(Random.Range(0, 360), Random.Range(0, 360), Random.Range(0, 360)));
                        RPCProtection();
                        flip = !flip;
                    }
                    else
                        NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You must be guardian.");
                    
                    slamDel = Time.time + 0.05f;
                }
            }
        }

        public static void EffectSpamGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    GorillaGuardianManager gman = (GorillaGuardianManager)GorillaGameManager.instance;
                    if (Time.time > slamDel)
                    {
                        if (gman.IsPlayerGuardian(NetworkSystem.Instance.LocalPlayer))
                        {
                            GameMode.ActiveNetworkHandler.NetView.GetView.RPC(flip ? "ShowSlamEffect" : "ShowSlapEffects", RpcTarget.All, NewPointer.transform.position, new Vector3(Random.Range(0, 360), Random.Range(0, 360), Random.Range(0, 360)));
                            RPCProtection();
                            flip = !flip;
                        }
                        else
                            NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You must be guardian.");
                        
                        slamDel = Time.time + 0.05f;
                    }
                    
                }
            }
        }


        private static float closeRoomDelay;
        public static void CloseRoom()
        {
            if (!PhotonNetwork.InRoom) return;
            if (Time.time < closeRoomDelay) return;

            closeRoomDelay = Time.time + 0.1f;

            NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> Close Room is no longer supported.");

            RPCProtection();
        }

        public static float zaWarudoNotificationDelay;

        public static Coroutine ZaWarudo_StartCoroutineVariable;
        public static Coroutine ZaWarudo_EndCoroutineVariable;

        public static AudioClip ZaWarudo_Start;
        public static AudioClip ZaWarudo_Stop;

        public static void ZaWarudo_enableMethod()
        {
            ZaWarudo_Start = LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Overpowered/Timestop/start.ogg", "Audio/Mods/Overpowered/Timestop/start.ogg");
            ZaWarudo_Stop = LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Overpowered/Timestop/end.ogg", "Audio/Mods/Overpowered/Timestop/end.ogg");
        }

        private static bool zaWarudoTrigger;
        public static void ZaWarudo()
        {
            if (!PhotonNetwork.InRoom) return;

            if (rightTrigger > 0.5f)
            {
                if (Buttons.GetIndex("No Freeze Za Warudo").enabled)
                {
                    if (!Buttons.GetIndex("No Freeze Za Warudo").enabled)
                        SerializePatch.OverrideSerialization = () => false;

                    if (!zaWarudoTrigger)
                    {
                        if (ZaWarudo_StartCoroutineVariable != null)
                        {
                            CoroutineManager.instance.StopCoroutine(ZaWarudo_StartCoroutineVariable);
                            ZaWarudo_StartCoroutineVariable = null;
                        }

                        if (ZaWarudo_EndCoroutineVariable != null)
                        {
                            CoroutineManager.instance.StopCoroutine(ZaWarudo_StartCoroutineVariable);
                            ZaWarudo_EndCoroutineVariable = null;
                        }

                        ZaWarudo_StartCoroutineVariable = CoroutineManager.instance.StartCoroutine(ZaWarudo_StartCoroutine());
                    }

                    zaWarudoTrigger = true;

                    Movement.LowGravity();

                    if (!Buttons.GetIndex("No Freeze Za Warudo").enabled)
                        FreezeServer();
                }
            }
            else
            {
                if (zaWarudoTrigger)
                {
                    if (ZaWarudo_StartCoroutineVariable != null)
                    {
                        CoroutineManager.instance.StopCoroutine(ZaWarudo_StartCoroutineVariable);
                        ZaWarudo_StartCoroutineVariable = null;
                    }

                    if (ZaWarudo_EndCoroutineVariable != null)
                    {
                        CoroutineManager.instance.StopCoroutine(ZaWarudo_EndCoroutineVariable);
                        ZaWarudo_EndCoroutineVariable = null;
                    }

                    ZaWarudo_EndCoroutineVariable = CoroutineManager.instance.StartCoroutine(ZaWarudo_StopCoroutine());
                }

                SerializePatch.OverrideSerialization = null;
                zaWarudoTrigger = false;
            }
        }

        public static IEnumerator ZaWarudo_StartCoroutine()
        {
            Soundboard.PlayAudio(ZaWarudo_Start);
            yield return new WaitForSeconds(2.4f);

            float endWhiteFadeTime = Time.time;
            Vector3 originPoint = GorillaTagger.Instance.bodyCollider.transform.position;

            while (Time.time < endWhiteFadeTime + 0.2f)
            {
                float t = (Time.time - endWhiteFadeTime) / 0.2f;
                Fun.HueShift(Color.Lerp(Color.clear, Color.white, t));

                TeleportPlayer(originPoint + RandomVector3(t * 0.2f));

                yield return null;
            }

            float purpleFadeTime = Time.time;

            while (Time.time < purpleFadeTime + 2f)
            {
                float t = (Time.time - purpleFadeTime) / 2f;
                Fun.HueShift(Color.Lerp(Color.white, new Color32(120, 47, 196, 100), t));

                TeleportPlayer(originPoint + RandomVector3((1 - t) * 0.2f));

                yield return null;
            }

            TeleportPlayer(originPoint);

            Fun.HueShift(new Color32(120, 47, 196, 100));

            ZaWarudo_StartCoroutineVariable = null;
        }

        public static IEnumerator ZaWarudo_StopCoroutine()
        {
            Soundboard.PlayAudio(ZaWarudo_Stop);
            yield return new WaitForSeconds(0.5f);

            float purpleFadeTime = Time.time;

            while (Time.time < purpleFadeTime + 1f)
            {
                float t = Time.time - purpleFadeTime;
                Fun.HueShift(Color.Lerp(new Color32(120, 47, 196, 100), new Color32(120, 47, 196, 0), t));

                yield return null;
            }

            Fun.HueShift(Color.clear);

            ZaWarudo_EndCoroutineVariable = null;
        }

        public const int DefaultLagIndex = 4;
        public const int DefaultLagAmount = 3500;
        public const float DefaultLagDelay = 8.5f;

        public static readonly int[] lagPowers = { 40, 113, 425, 1000, DefaultLagAmount };
        public static readonly float[] lagDelays = { 0.1f, 0.25f, 1f, 3f, DefaultLagDelay };
        public static readonly string[] lagPowerNames = { "Light", "Heavy", "Spike", "Stutter", "Freeze" };
        public static readonly string[] lagTypeNames = { "Party", "Destroy" };

        public static int lagIndex = DefaultLagIndex;
        public static int lagAmount = DefaultLagAmount;
        public static float lagDelay = DefaultLagDelay;
        public static void ChangeLagPower(bool positive = true)
        {
            if (positive)
                lagIndex++;
            else
                lagIndex--;

            RefreshLagPower();
        }

        public static void RefreshLagPower()
        {
            lagIndex %= lagPowers.Length;
            if (lagIndex < 0)
                lagIndex += lagPowers.Length;

            lagAmount = lagPowers[lagIndex];
            lagDelay = lagDelays[lagIndex];

            Buttons.GetIndex("Change Lag Power").overlapText = "Change Lag Power <color=grey>[</color><color=green>" + lagPowerNames[lagIndex] + "</color><color=grey>]</color>";
        }

        public static int lagTypeIndex = 1;
        public static void ChangeLagType(bool positive = true)
        {
            if (positive)
                lagTypeIndex++;
            else
                lagTypeIndex--;

            RefreshLagType();
        }

        public static void RefreshLagType()
        {
            lagTypeIndex %= lagTypeNames.Length;
            if (lagTypeIndex < 0)
                lagTypeIndex += lagTypeNames.Length;

            Buttons.GetIndex("Change Lag Type").overlapText = "Change Lag Type <color=grey>[</color><color=green>" + lagTypeNames[lagTypeIndex] + "</color><color=grey>]</color>";
        }

        public static bool IsLagMethodRPC()
        {
            return lagTypeIndex switch
            {
                0 => true,
                1 => false,

                _ => true
            };
        }

        private static float lagDebounce;
        public static void LagTarget(object target)
        {
            if (!PhotonNetwork.InRoom) return;

            if (Time.time < lagDebounce)
                return;

            if (target is VRRig rig)
                target = rig.GetPhotonPlayer();

            if (target is NetPlayer legacyNetPlayerTarget)
                target = legacyNetPlayerTarget.GetPlayer();

            lagDebounce = Time.time + lagDelay;

            if (IsLagMethodRPC())
            {
                PhotonView view = lagTypeIndex switch
                {
                    1 => GorillaTagger.Instance.myVRRig.GetView,
                    _ => FriendshipGroupDetection.Instance.photonView
                };
                string rpcName = lagTypeIndex switch
                {
                    _ => "AddPartyMembers"
                };
                object[] data = lagTypeIndex switch
                {
                    _ => new object[] { "Infection", (short)12, null }
                };

                switch (target)
                {
                    case RpcTarget rpcTarget:
                        for (int i = 0; i < lagAmount; i++)
                            view.RPC(rpcName, rpcTarget, data);

                        break;
                    case Player player:
                        for (int i = 0; i < lagAmount; i++)
                            view.RPC(rpcName, player, data);

                        break;
                    case int[] actorNumbers:
                        if (actorNumbers.Length == 0)
                            break;

                        for (int i = 0; i < lagAmount; i++)
                            SpecialTargetRPC(view, rpcName, new RaiseEventOptions { TargetActors = actorNumbers }, data);

                        break;
                }
            } else
            {
                object[] data = { -2147483647, 76, float.NaN };

                SendOptions sendOptions = new SendOptions { Encrypt = true, Reliability = false, DeliveryMode = DeliveryMode.Unreliable };

                RaiseEventOptions raiseEventOptions = new RaiseEventOptions { CachingOption = EventCaching.DoNotCache };

                switch (target)
                {
                    case RpcTarget rpcTarget:
                        raiseEventOptions.Receivers = rpcTarget == RpcTarget.All ? ReceiverGroup.All : (rpcTarget == RpcTarget.Others ? ReceiverGroup.Others : (rpcTarget == RpcTarget.MasterClient ? ReceiverGroup.MasterClient : ReceiverGroup.Others));
                        break;
                    case Player player:
                        raiseEventOptions.TargetActors = new[] { player.ActorNumber };
                        break;
                    case int[] actorNumbers:
                        raiseEventOptions.TargetActors = actorNumbers;
                        break;
                }

                for (int i = 0; i < lagAmount; i++)
                    PhotonNetwork.NetworkingClient.OpRaiseEvent(202, data, raiseEventOptions, sendOptions);
            }

            RPCProtection();
        }

        public static void LagGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    LagTarget(lockTarget.GetPlayer());

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void LagAll() =>
            LagTarget(RpcTarget.Others);

        public static void LagAura()
        {
            if (!PhotonNetwork.InRoom) return;
            List<int> nearbyPlayers = new List<int>();

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, VRRig.LocalRig.transform.position) < 4 && !vrrig.IsTagged())
                    nearbyPlayers.Add(GetPlayerFromVRRig(vrrig).ActorNumber);
                else if (nearbyPlayers.Contains(GetPlayerFromVRRig(vrrig).ActorNumber))
                    nearbyPlayers.Remove(GetPlayerFromVRRig(vrrig).ActorNumber);
            }

            if (nearbyPlayers.Count > 0)
                LagTarget(nearbyPlayers);
        }

        public static void LagOnTouch()
        {
            if (!PhotonNetwork.InRoom) return;

            List<int> touchedPlayers = new List<int>();

            foreach (VRRig rig in VRRigCache.ActiveRigs.Where(rig => !rig.IsLocal()))
            {
                if (Vector3.Distance(rig.transform.position, VRRig.LocalRig.rightHandTransform.position) <= 0.35f ||
                    Vector3.Distance(rig.transform.position, VRRig.LocalRig.leftHandTransform.position) <= 0.35f)
                    touchedPlayers.Add(GetPlayerFromVRRig(rig).ActorNumber);
            }

            if (touchedPlayers.Count > 0)
                LagTarget(touchedPlayers);
        }

        public static void MuteTarget(object target)
        {
            RaiseEventOptions raiseOptions = new RaiseEventOptions();

            if (target is ReceiverGroup group)
                raiseOptions.Receivers = group;
            else if (target is int[] actors)
                raiseOptions.TargetActors = actors;
            else if (target is RaiseEventOptions options)
                raiseOptions = options;
            else
                return;

            SendOptions sendOptions = new SendOptions
            {
                Reliability = false,
                Channel = 0
            };


            Dictionary<byte, object> voiceData = new Dictionary<byte, object>
            {
                { 1, 255 },
                { 2, 48000 },
                { 3, 2 },
                { 4, 20000 },
                { 5, 30000 },
                { 10, null },
                { 11, (byte)0 },
                { 12, Codec.AudioOpus }
            };

            object[] eventData =
            {
                (byte)0,
                (byte)1,
                new object[] { voiceData }
            };

            PhotonVoiceNetwork.Instance.Client.OpRaiseEvent(
                202,
                eventData,
                raiseOptions,
                sendOptions
            );
        }

        public static void ServerMuteAll()
        {
            for (int i = 0; i < 2; i++)
                MuteTarget(ReceiverGroup.All);
        }

        public static void DeafenGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    for (int i = 0; i < 2; i++)
                        MuteTarget(new int[] { lockTarget.GetPlayer().ActorNumber });
                }
                    

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void DeafenAll()
        {
            for (int i = 0; i < 2; i++)
                MuteTarget(ReceiverGroup.Others);
        }

        public static void BarrelFlingGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    SendBarrelProjectile(lockTarget.transform.position, new Vector3(0f, 50f, 0f), Quaternion.identity, new RaiseEventOptions { TargetActors = new[] { GetPlayerFromVRRig(lockTarget).ActorNumber } });

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        private static float barrelAllDelay;
        public static void BarrelFlingAll()
        {
            SerializePatch.OverrideSerialization = () => false;

            foreach (var TargetRig in VRRigCache.ActiveRigs.Where(TargetRig => !TargetRig.IsTagged()))
            {
                SendBarrelProjectile(TargetRig.transform.position, new Vector3(0f, 50f, 0f), Quaternion.identity, new RaiseEventOptions { TargetActors = new[] { GetPlayerFromVRRig(TargetRig).ActorNumber } });

                if (Time.time > barrelAllDelay)
                    throwableProjectileTimeout = 0f;
            }

            if (Time.time > barrelAllDelay)
                barrelAllDelay = Time.time + 0.3f;
        }

        public static void BarrelPunchMod()
        {
            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (!rig.isLocal && (Vector3.Distance(GorillaTagger.Instance.leftHandTransform.position, rig.headMesh.transform.position) < 0.25f || Vector3.Distance(GorillaTagger.Instance.rightHandTransform.position, rig.headMesh.transform.position) < 0.25f))
                {
                    Vector3 targetDirection = rig.headMesh.transform.position - GorillaTagger.Instance.headCollider.transform.position;
                    SendBarrelProjectile(rig.transform.position + (GorillaTagger.Instance.headCollider.transform.position - rig.headMesh.transform.position).normalized * 0.1f, targetDirection.normalized * 50f, Quaternion.identity, new RaiseEventOptions { TargetActors = new[] { NetPlayerToPlayer(GetPlayerFromVRRig(rig)).ActorNumber } });

                    if (Buttons.GetIndex("Graphic Punch Mod").enabled)
                        Projectiles.BetaFireProjectile("AppleLeftAnchor", rig.headMesh.transform.position, Vector3.down * 600f, new Color32(100, 0, 0, 255));
                }
            }
        }

        public static void BarrelCrashGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    SendBarrelProjectile(lockTarget.transform.position, new Vector3(0f, 5000f, 0f), Quaternion.identity, new RaiseEventOptions { TargetActors = new[] { GetPlayerFromVRRig(lockTarget).ActorNumber } });

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void BarrelCrashAll()
        {
            SerializePatch.OverrideSerialization = () => false;

            foreach (var TargetRig in VRRigCache.ActiveRigs.Where(TargetRig => !TargetRig.IsTagged()))
            {
                SendBarrelProjectile(TargetRig.transform.position, new Vector3(0f, 5000f, 0f), Quaternion.identity, new RaiseEventOptions { TargetActors = new[] { GetPlayerFromVRRig(TargetRig).ActorNumber } });
                if (Time.time > barrelAllDelay)
                    throwableProjectileTimeout = 0f;
            }

            if (Time.time > barrelAllDelay)
                barrelAllDelay = Time.time + 0.3f;
        }

        public const int BarrelIndex = 618;
        public static void SendBarrelProjectile(Vector3 pos, Vector3 vel, Quaternion rot, RaiseEventOptions options = null, bool disableCooldown = false)
        {
            options ??= new RaiseEventOptions { Receivers = ReceiverGroup.All };

            int index = BarrelIndex;
            DistancePatch.enabled = true;

            if (Fun.DisableThrowableCoroutine != null)
                CoroutineManager.instance.StopCoroutine(Fun.DisableThrowableCoroutine);

            Fun.DisableThrowableCoroutine = CoroutineManager.instance.StartCoroutine(Fun.DisableThrowable(index));
            TransferrableObject transferrableObject = VRRig.LocalRig.myBodyDockPositions.allObjects[index];

            if (!CosmeticsOwned.Contains(transferrableObject.gameObject.name))
            {
                VRRig.LocalRig.enabled = false;
                VRRig.LocalRig.transform.position = TryOnRoom.transform.position;
            }

            if (!transferrableObject.gameObject.activeSelf)
            {
                VRRig.LocalRig.SetActiveTransferrableObjectIndex(1, index);
                transferrableObject.gameObject.SetActive(true);
            }

            transferrableObject.storedZone = BodyDockPositions.DropPositions.RightArm;
            transferrableObject.currentState = TransferrableObject.PositionState.InRightHand;

            if (transferrableObject.gameObject.activeSelf && Time.time > throwableProjectileTimeout)
            {
                if (!disableCooldown)
                    throwableProjectileTimeout = Time.time + 0.3f;

                Vector3 archivePosition = VRRig.LocalRig.transform.position;

                VRRig.LocalRig.transform.position = pos;
                SendSerialize(GorillaTagger.Instance.myVRRig.GetView, options, -50);
                SendSerialize(GorillaTagger.Instance.myVRRig.GetView, options);

                vel = vel.ClampMagnitudeSafe(50f);

                DeployableObject barrel = transferrableObject.GetComponent<DeployableObject>();

                object[] data = {
                    barrel._deploySignal._signalID,
                    PhotonNetwork.ServerTimestamp,
                    BitPackUtils.PackWorldPosForNetwork(pos),
                    BitPackUtils.PackQuaternionForNetwork(rot),
                    BitPackUtils.PackWorldPosForNetwork(vel * 100f)
                };

                PhotonNetwork.RaiseEvent(177, data, options, SendOptions.SendReliable);

                VRRig.LocalRig.transform.position = archivePosition;
                SendSerialize(GorillaTagger.Instance.myVRRig.GetView, options);

                RPCProtection();
            }
        }

        public static void BarrelKickGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    Vector3 targetDirection = new Vector3(-71.33718f, 101.4977f, -93.09029f) - lockTarget.headMesh.transform.position;
                    SendBarrelProjectile(lockTarget.transform.position + (lockTarget.headMesh.transform.position - new Vector3(-71.33718f, 101.4977f, -93.09029f)).normalized * 0.1f, targetDirection.normalized * 50f, Quaternion.identity, new RaiseEventOptions { TargetActors = new[] { GetPlayerFromVRRig(lockTarget).ActorNumber } });
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        private static float throwableProjectileTimeout;
        public static void BarrelKickAll()
        {
            SerializePatch.OverrideSerialization = () => false;

            foreach (VRRig TargetRig in VRRigCache.ActiveRigs)
            {
                if (TargetRig.IsTagged()) continue;

                Vector3 targetDirection = new Vector3(-71.33718f, 101.4977f, -93.09029f) - TargetRig.headMesh.transform.position;
                SendBarrelProjectile(TargetRig.transform.position + (TargetRig.headMesh.transform.position - new Vector3(-71.33718f, 101.4977f, -93.09029f)).normalized * 0.1f, targetDirection.normalized * 50f, Quaternion.identity, new RaiseEventOptions { TargetActors = new[] { GetPlayerFromVRRig(TargetRig).ActorNumber } });

                if (Time.time > barrelAllDelay)
                    throwableProjectileTimeout = 0f;
            }

            if (Time.time > barrelAllDelay)
                barrelAllDelay = Time.time + 0.3f;
        }

        public static void BarrelFlingTowardsGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    SendBarrelProjectile(lockTarget.transform.position + (GorillaTagger.Instance.headCollider.transform.position - lockTarget.headMesh.transform.position).normalized * 0.1f, (GorillaTagger.Instance.bodyCollider.transform.position - lockTarget.transform.position).normalized * 5000f, Quaternion.identity, new RaiseEventOptions { TargetActors = new[] { NetPlayerToPlayer(GetPlayerFromVRRig(lockTarget)).ActorNumber } });

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void BarrelFlingTowardsAll()
        {
            SerializePatch.OverrideSerialization = () => false;

            if (Time.time > throwableProjectileTimeout)
            {
                throwableProjectileTimeout = Time.time + 0.31f;
                foreach (var TargetRig in VRRigCache.ActiveRigs.Where(TargetRig => !TargetRig.IsTagged()))
                    SendBarrelProjectile(TargetRig.transform.position + (GorillaTagger.Instance.headCollider.transform.position - TargetRig.headMesh.transform.position).normalized * 0.1f, (GorillaTagger.Instance.bodyCollider.transform.position - TargetRig.transform.position).normalized * 5000f, Quaternion.identity, new RaiseEventOptions { TargetActors = new[] { NetPlayerToPlayer(GetPlayerFromVRRig(TargetRig)).ActorNumber } }, true);
            }
        }

        public static void CityKickGun() { }

        public static void CityKickAll() { }

        private static float notifyTime;
        public static bool IsModded(bool notify)
        {
            if (!PhotonNetwork.InRoom) return false;
            bool modded = NetworkSystem.Instance.GameModeString.Contains("MODDED_");
            if (!modded && notify && Time.time > notifyTime)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not in a modded gamemode. Use Utilla to create one, or join an already existing one.");
                notifyTime = Time.time + 1;
            }
            return modded;
        }

        public static float del;

        public static void ModdedCrashGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (!IsModded(true)) return;
                    if (Time.time > del)
                    {
                        PhotonNetwork.SetMasterClient(lockTarget.GetPhotonPlayer());
                        PhotonNetwork.SetMasterClient(PhotonNetwork.LocalPlayer);
                        del = Time.time + 0.02f;
                    }
                    RPCProtection();
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void BetaNearbyFollowCommand(GorillaFriendCollider friendCollider, Player player)
        {
            PhotonNetworkController.Instance.FriendIDList.Add(player.UserId);

            object[] groupJoinSendData = new object[2];
            groupJoinSendData[0] = PhotonNetworkController.Instance.shuffler;
            groupJoinSendData[1] = PhotonNetworkController.Instance.keyStr;
            NetEventOptions netEventOptions = new NetEventOptions { TargetActors = new[] { player.ActorNumber } };

            if (friendCollider.playerIDsCurrentlyTouching.Contains(PhotonNetwork.LocalPlayer.UserId) && friendCollider.playerIDsCurrentlyTouching.Contains(player.UserId) && player != PhotonNetwork.LocalPlayer)
                RoomSystem.SendEvent(4, groupJoinSendData, netEventOptions, false);
            else if (!friendCollider.playerIDsCurrentlyTouching.Contains(PhotonNetwork.LocalPlayer.UserId))
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not in stump.");
        }

        public static IEnumerator StumpKickDelay(Action action, Action action2, float extraDelay = 0f, bool changeQueue = false)
        {
            PhotonNetworkController.Instance.FriendIDList.Clear();
            yield return new WaitForSeconds(extraDelay);

            bool joinedRoomPatchEnabled = JoinedRoomPatch.enabled;

            string queueArchive = GorillaComputer.instance.currentQueue;
            if (changeQueue)
                GorillaComputer.instance.currentQueue = RandomString();

            action?.Invoke();
            yield return new WaitForSeconds(0.3f);
            action2?.Invoke();
            yield return new WaitForSeconds(1f);

            if (changeQueue)
                GorillaComputer.instance.currentQueue = queueArchive;

            yield return new WaitForSeconds(30f);

            JoinedRoomPatch.enabled = joinedRoomPatchEnabled;
        }

        public static bool kickToPublic;
        public static bool rejoinOnKick;
        public static string specificRoom;
        public static void CreateKickRoom()
        {
            if (rejoinOnKick)
            {
                Important.BroadcastRoom(specificRoom ?? RandomString(), true, PhotonNetworkController.Instance.keyToFollow, PhotonNetworkController.Instance.shuffler);
                Important.Reconnect();

                return;
            }

            Important.CreateRoom(specificRoom ?? RandomString(), kickToPublic, JoinType.JoinWithNearby);
        }

        public static void CreateRoom(string name, string Mode,
                                      bool isPub = false,
                                      byte size = 0,
                                      JoinType type = JoinType.Solo)
        {
            // The original only prefixes "@" when the caller did not
            // already do so; the exact predicate is size <= 10 || !name
            // .StartsWith("@").
            if (size <= 10 || !name.StartsWith("@"))
                name = "@" + name;

            var trigger = PhotonNetworkController.Instance.currentJoinTrigger;

            var cfg = new RoomConfig
            {
                createIfMissing = true,
                isJoinable      = true,
                isPublic        = isPub,
                MaxPlayers      = size == 0
                                    ? trigger.GetRoomSize(
                                          SubscriptionManager.IsLocalSubscribed())
                                    : size,
                CustomProps     = new Hashtable()
            };

            cfg.CustomProps.Add("platform", "OTHER");
            cfg.CustomProps.Add("gameMode",
                $"MODDED_private;" +
                $"{GorillaComputer.instance.currentQueue.ToUpper()};" +
                $"{Mode};;");
            cfg.CustomProps.Add("language",
                System.Globalization.CultureInfo.CurrentCulture.TwoLetterISOLanguageName
                      .ToUpperInvariant());
            cfg.CustomProps.Add("fan_club",  "false");
            cfg.CustomProps.Add("queueName", GorillaComputer.instance.currentQueue);

            // Only Party joins get the friend ID list in this game version.
            if (type == JoinType.JoinWithParty || type == JoinType.ForceJoinWithParty)
                cfg.SetFriendIDs(PhotonNetworkController.Instance.FriendIDList);

            PhotonNetworkController.Instance.currentJoinType = type;

            NetworkSystem.Instance.ConnectToRoom(name, cfg);
        }

        private static float kickDelay;
        public static void StumpKickGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true) && Time.time > kickDelay)
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        NetPlayer player = GetPlayerFromVRRig(gunTarget);
                        kickDelay = Time.time + 0.5f;

                        if (!GorillaComputer.instance.friendJoinCollider.playerIDsCurrentlyTouching.Contains(player.UserId))
                        {
                            NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> The player must be in stump.");
                            return;
                        }

                        if (!NetworkSystem.Instance.SessionIsPrivate)
                        {
                            NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You must be in a private room.");
                            return;
                        }

                        CoroutineManager.instance.StartCoroutine(StumpKickDelay(() =>
                        {
                            PhotonNetworkController.Instance.shuffler = Random.Range(0, 99).ToString().PadLeft(2, '0') + Random.Range(0, 99999999).ToString().PadLeft(8, '0');
                            PhotonNetworkController.Instance.keyStr = Random.Range(0, 99999999).ToString().PadLeft(8, '0');

                            BetaNearbyFollowCommand(GorillaComputer.instance.friendJoinCollider, NetPlayerToPlayer(player));
                            RPCProtection();
                        }, () =>
                        {
                            CreateKickRoom();
                        }));
                    }
                }
            }
        }

        public static void StumpKickAll()
        {
            if (PhotonNetwork.InRoom)
            {
                if (!NetworkSystem.Instance.SessionIsPrivate)
                {
                    NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You must be in a private room.");
                    return;
                }

                CoroutineManager.instance.StartCoroutine(StumpKickDelay(() =>
                {
                    PhotonNetworkController.Instance.shuffler = Random.Range(0, 99).ToString().PadLeft(2, '0') + Random.Range(0, 99999999).ToString().PadLeft(8, '0');
                    PhotonNetworkController.Instance.keyStr = Random.Range(0, 99999999).ToString().PadLeft(8, '0');

                    foreach (VRRig rig in VRRigCache.ActiveRigs.Where(rig => !rig.IsLocal() && GorillaComputer.instance.friendJoinCollider.playerIDsCurrentlyTouching.Contains(rig.GetPlayer().UserId)))
                        BetaNearbyFollowCommand(GorillaComputer.instance.friendJoinCollider, NetPlayerToPlayer(GetPlayerFromVRRig(rig)));

                    RPCProtection();
                }, () =>
                {
                    CreateKickRoom();
                }));
            }
            else
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not in a room.");
        }

        private static float elevatorKickDelay;
        public static void ElevatorKickGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && Time.time > elevatorKickDelay)
                    {
                        elevatorKickDelay = Time.time + 0.5f;

                        if (PhotonNetwork.IsMasterClient)
                            SpecialTimeRPC(GRElevatorManager._instance.photonView, -750, "RemoteActivateTeleport", new RaiseEventOptions { TargetActors = new[] { gunTarget.GetPlayer().ActorNumber } }, (int)GRElevatorManager._instance.currentLocation, 3, GRElevatorManager.LowestActorNumberInElevator());
                        else
                            GRElevatorManager._instance.SendRPC("RemoteElevatorButtonPress", RpcTarget.MasterClient, 3, (int)GRElevatorManager._instance.currentLocation);

                        RPCProtection();
                    }
                }
            }
        }

        public static void ElevatorKickAll()
        {
            if (PhotonNetwork.IsMasterClient)
                SpecialTimeRPC(GRElevatorManager._instance.photonView, -750, "RemoteActivateTeleport", new RaiseEventOptions { Receivers = ReceiverGroup.Others }, (int)GRElevatorManager._instance.currentLocation, 2, GRElevatorManager.LowestActorNumberInElevator());
            else
                GRElevatorManager._instance.SendRPC("RemoteElevatorButtonPress", RpcTarget.MasterClient, 3, (int)GRElevatorManager._instance.currentLocation);
        }

        public static void ElevatorKickAura()
        {
            if (!PhotonNetwork.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, VRRig.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count > 0)
            {
                foreach (VRRig nearbyPlayer in nearbyPlayers)
                {
                    if (PhotonNetwork.IsMasterClient)
                        SpecialTimeRPC(GRElevatorManager._instance.photonView, -750, "RemoteActivateTeleport", new RaiseEventOptions { TargetActors = new[] { nearbyPlayer.GetPlayer().ActorNumber } }, (int)GRElevatorManager._instance.currentLocation, 3, GRElevatorManager.LowestActorNumberInElevator());
                    else
                        GRElevatorManager._instance.SendRPC("RemoteElevatorButtonPress", RpcTarget.MasterClient, 3, (int)GRElevatorManager._instance.currentLocation);

                     RPCProtection();
                }
            }
        }

        public static void ElevatorKickOnTouch()
        {
            if (!PhotonNetwork.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (Vector3.Distance(rig.transform.position, VRRig.LocalRig.rightHandTransform.position) <= 0.35f ||
                        Vector3.Distance(rig.transform.position, VRRig.LocalRig.leftHandTransform.position) <= 0.35f)
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0)
            {
                foreach (VRRig rig in touchedPlayers)
                {
                    if (PhotonNetwork.IsMasterClient)
                        SpecialTimeRPC(GRElevatorManager._instance.photonView, -750, "RemoteActivateTeleport", new RaiseEventOptions { TargetActors = new[] { rig.GetPlayer().ActorNumber } }, (int)GRElevatorManager._instance.currentLocation, 3, GRElevatorManager.LowestActorNumberInElevator());
                    else
                        GRElevatorManager._instance.SendRPC("RemoteElevatorButtonPress", RpcTarget.MasterClient, 3, (int)GRElevatorManager._instance.currentLocation);

                    RPCProtection();
                }
            }
        }

        public static Coroutine kickCoroutine;
        public static IEnumerator KickMasterClient() { yield break; }

        public static IEnumerator KickAll() { yield break; }

        public static void KickGun()
        {
            if (NetworkSystem.Instance.InRoom)
                VisualizeMasterClient();

            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null && lockTarget.GetPlayer().IsMasterClient && kickCoroutine == null)
                    kickCoroutine = CoroutineManager.instance.StartCoroutine(KickMasterClient());

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void CacheKickGun() { }

        public static void EnableCacheKickAll() { }

        public static void CacheKickAll() { }

        public static float lagMasterDelay;

        public static void LagMasterClient()
        {
            if (NetworkSystem.Instance.IsMasterClient || !NetworkSystem.Instance.InRoom)
                return;

            if (Time.time > lagMasterDelay)
            {
                int view = PhotonNetwork.AllocateViewID(0);
                for (int i = 0; i < lagAmount; i++)
                {
                    PhotonNetwork.NetworkingClient.OpRaiseEvent(202, new Hashtable
                    {
                        { 0, "GameMode" },
                        { 6, PhotonNetwork.ServerTimestamp },
                        { 7, view }
                    }, new RaiseEventOptions
                    {
                        Receivers = ReceiverGroup.MasterClient
                    }, SendOptions.SendReliable);
                }
                lagMasterDelay = Time.time + lagDelay;
            }
        }

        public static void LagMasterClientGun() { }

        public static void CreatePeerBase()
        {
            PhotonNetwork.NetworkingClient.LoadBalancingPeer.TransportProtocol = ConnectionProtocol.Tcp;
            PhotonNetwork.NetworkingClient.LoadBalancingPeer.peerBase = new TPeer()
            {
                DoFraming = true,
                photonPeer = PhotonNetwork.NetworkingClient.LoadBalancingPeer,
                usedTransportProtocol = ConnectionProtocol.Tcp
            };
        }

        public static void UnloadPeerBase()
        {
            PhotonNetwork.NetworkingClient.LoadBalancingPeer.TransportProtocol = ConnectionProtocol.Udp;
            PhotonNetwork.NetworkingClient.LoadBalancingPeer.peerBase = new EnetPeer
            {
                photonPeer = PhotonNetwork.NetworkingClient.LoadBalancingPeer,
                usedTransportProtocol = ConnectionProtocol.Udp
            };
            NetworkSystem.Instance.ReturnToSinglePlayer();
        }

        public static void BetaShuttleFollowCommand(Player player)
        {
            PhotonNetworkController.Instance.FriendIDList.Add(player.UserId);

            object[] groupJoinSendData = new object[2];
            groupJoinSendData[0] = PhotonNetworkController.Instance.shuffler;
            groupJoinSendData[1] = PhotonNetworkController.Instance.keyStr;
            NetEventOptions netEventOptions = new NetEventOptions { TargetActors = new[] { player.ActorNumber } };

            RoomSystem.SendEvent(11, groupJoinSendData, netEventOptions, false);
        }

        private static float greyZoneDelay;
        public static void ActivateGreyZoneGun(bool status, bool zeroGravity = false)
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && Time.time > greyZoneDelay)
                    {
                        greyZoneDelay = Time.time + 0.1f;
                        ActivateGreyZone(status, gunTarget.GetPhotonPlayer(), zeroGravity);
                    }
                }
            }
        }

        private static Coroutine wipeOverride;
        public static IEnumerator ClearOverride()
        {
            yield return new WaitUntil(() => !PhotonNetwork.InRoom);
            SerializePatch.OverrideSerialization = null;

            wipeOverride = null;
        }

        public static void ActivateGreyZone(bool status, Player target, bool zeroGravity = false)
        {
            if (!NetworkSystem.Instance.IsMasterClient)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
                return;
            }

            SerializePatch.OverrideSerialization ??= () =>
            {
                MassSerialize(true, new[] { GreyZoneManager.Instance.photonView });
                return false;
            };

            wipeOverride ??= CoroutineManager.instance.StartCoroutine(ClearOverride());

            GreyZoneManager.Instance.greyZoneActive = status;
            GreyZoneManager.Instance.photonConnectedDuringActivation = PhotonNetwork.InRoom;
            GreyZoneManager.Instance.greyZoneActivationTime = (GreyZoneManager.Instance.photonConnectedDuringActivation ? PhotonNetwork.Time : ((double)Time.time));

            if (zeroGravity)
                GreyZoneManager.Instance.gravityFactorOptionSelection = int.MaxValue;

            SendSerialize(GreyZoneManager.Instance.photonView, new RaiseEventOptions { TargetActors = new[] { target.ActorNumber } });
        }

        public static void ActivateGreyZone(bool status, bool zeroGravity = false)
        {
            if (NetworkSystem.Instance.InRoom)
            {
                if (!NetworkSystem.Instance.IsMasterClient)
                {
                    NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
                    return;
                }

                if (status)
                {
                    if (zeroGravity)
                        GreyZoneManager.Instance.gravityFactorOptionSelection = int.MaxValue;
                    else
                        GreyZoneManager.Instance.gravityFactorOptionSelection = 0;

                    GreyZoneManager.Instance.ActivateGreyZoneAuthority();
                }
				
                else if (!status)
                    GreyZoneManager.Instance.DeactivateGreyZoneAuthority();
            }        
        }

        public static float spazGreyDelay;
        public static bool greyState;
        public static void SpazGreyZoneGun()
        {
            if (Time.time > spazGreyDelay)
            {
                greyState = !greyState;
                spazGreyDelay = Time.time + 0.1f;
            }

            ActivateGreyZoneGun(greyState);
        }

        public static void SpazGreyZone() 
        { 
            if (Time.time > spazGreyDelay)
            {
                greyState = !greyState;
                ActivateGreyZone(greyState);
                spazGreyDelay = Time.time + 0.1f;
            }
        }

        public static void KickAllInParty()
        {
            if (FriendshipGroupDetection.Instance.IsInParty)
            {
                partyLastCode = PhotonNetwork.CurrentRoom.Name;
                waitForPlayerJoin = false;
                PhotonNetworkController.Instance.AttemptToJoinSpecificRoom(Important.RandomRoomName(), JoinType.ForceJoinWithParty);
                partyTime = Time.time + 0.25f;
                partyKickReconnecting = false;
                amountPartying = FriendshipGroupDetection.Instance.myPartyMemberIDs.Count - 1;
                NotificationManager.SendNotification("<color=grey>[</color><color=purple>PARTY</color><color=grey>]</color> Kicking " + amountPartying + " party members, please be patient..");
            }
            else
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not in a party.");
        }

        public static void BanAllInParty()
        {
            if (FriendshipGroupDetection.Instance.IsInParty)
            {
                partyLastCode = PhotonNetwork.CurrentRoom.Name;
                waitForPlayerJoin = true;
                PhotonNetworkController.Instance.AttemptToJoinSpecificRoom("KKK", JoinType.ForceJoinWithParty);
                partyTime = Time.time + 0.25f;
                partyKickReconnecting = false;
                amountPartying = FriendshipGroupDetection.Instance.myPartyMemberIDs.Count - 1;
                NotificationManager.SendNotification("<color=grey>[</color><color=purple>PARTY</color><color=grey>]</color> Banning " + amountPartying + " party members, please be patient..");
            }
            else
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not in a party.");
        }

        public static Coroutine partyKickDelayCoroutine;
        public static IEnumerator PartyKickDelay(bool ban)
        {
            yield return new WaitForSeconds(0.25f);

            if (ban)
                BanAllInParty();
            else
                KickAllInParty();

            Coroutine thisCoroutine = partyKickDelayCoroutine;
            partyKickDelayCoroutine = null;

            CoroutineManager.instance.StopCoroutine(thisCoroutine);
        }

        public static bool previousInParty;
        public static void AutoPartyKick()
        {
            if (FriendshipGroupDetection.Instance.IsInParty && !previousInParty)
                partyKickDelayCoroutine ??= CoroutineManager.instance.StartCoroutine(PartyKickDelay(false));

            previousInParty = FriendshipGroupDetection.Instance.IsInParty;
        }

        public static void AutoPartyBan()
        {
            if (FriendshipGroupDetection.Instance.IsInParty && !previousInParty)
                partyKickDelayCoroutine ??= CoroutineManager.instance.StartCoroutine(PartyKickDelay(true));

            previousInParty = FriendshipGroupDetection.Instance.IsInParty;
        }

        private static float breakDelay;
        public static void PartyBreakNetworkTriggers()
        {
            if (FriendshipGroupDetection.Instance.IsInParty && Time.time > breakDelay)
            {
                breakDelay = Time.time + 1f;
                FriendshipGroupDetection.Instance.photonView.RPC("PartyMemberIsAboutToGroupJoin", RpcTarget.All, Array.Empty<object>());
            }
        }

        public static bool legacyKickFreeze;

        private static bool _optimizeEvents;
        public static bool OptimizeEvents
        {
            get => _optimizeEvents;
            set
            {
                if (_optimizeEvents != value)
                {
                    _optimizeEvents = value;
                    if (_optimizeEvents)
                    {
                        if (legacyKickFreeze)
                            SerializePatch.OverrideSerialization = () => false;
                        else
                        {
                            PhotonNetwork.SerializationRate = 2;
                            RPCFilter.FilteredRPCs["OnHandTapRPC"] = () => false;
                            RPCFilter.FilteredRPCs["RPC_UpdateCosmeticsWithTryonPacked"] = () => false;

                            SerializePatch.OverrideSerialization = () =>
                            {
                                SendSerialize(GorillaTagger.Instance.myVRRig.GetView);
                                return true;
                            };
                        }
                    } else
                    {
                        if (SerializePatch.OverrideSerialization != null)
                            SerializePatch.OverrideSerialization = null;

                        PhotonNetwork.SerializationRate = 10;
                        RPCFilter.FilteredRPCs.Remove("OnHandTapRPC");
                        RPCFilter.FilteredRPCs.Remove("RPC_UpdateCosmeticsWithTryonPacked");
                    }
                }
            }
        }

        public static void PartyKickGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    OptimizeEvents = true;

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        if (lockTarget == null && FriendshipGroupDetection.Instance.IsInMyGroup(gunTarget.GetPlayer().UserId))
                        {
                            for (int i = 0; i < 3970; i++)
                                FriendshipGroupDetection.Instance.photonView.RPC("RequestPartyGameMode", gunTarget.GetPhotonPlayer(), 
                                    new object[] { GameMode.gameModeKeyByName.Keys.ToArray()[Random.Range(0, GameMode.gameModeKeyByName.Keys.Count)] });

                            RPCProtection();
                        }

                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }
            else
            {
                OptimizeEvents = false;
                if (gunLocked)
                    gunLocked = false;
            }
        }

        public static void PartyKickAll()
        {
            OptimizeEvents = true;

            if (Time.time > kickDelay)
            {
                kickDelay = Time.time + 10f;
                for (int i = 0; i < 3970; i++)
                    SpecialTargetRPC
                    (
                        FriendshipGroupDetection.Instance.photonView,
                        "RequestPartyGameMode",
                        new RaiseEventOptions
                        {
                            TargetActors =
                            NetworkSystem.Instance.PlayerListOthers
                                .Where(plr => FriendshipGroupDetection.Instance.IsInMyGroup(plr.UserId))
                                .Select(plr => plr.ActorNumber).ToArray()
                        },
                        new object[]
                        {
                            GameMode.gameModeKeyByName.Keys.ToArray()[Random.Range(0, GameMode.gameModeKeyByName.Keys.Count)]
                        }
                    );

                RPCProtection();
            }
        }

        public static void PartyKickAura()
        {
            if (!PhotonNetwork.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, VRRig.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count > 0)
            {
                OptimizeEvents = true;
                foreach (VRRig nearbyPlayer in nearbyPlayers)
                {
                    for (int i = 0; i < 3950; i++)
                        FriendshipGroupDetection.Instance.photonView.RPC("RequestPartyGameMode", nearbyPlayer.GetPhotonPlayer(),
                            new object[] { GameMode.gameModeKeyByName.Keys.ToArray()[Random.Range(0, GameMode.gameModeKeyByName.Keys.Count)] });

                    RPCProtection();
                }
            }
            else
                OptimizeEvents = false;
        }

        public static void PartyKickOnTouch()
        {
            if (!PhotonNetwork.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (Vector3.Distance(rig.transform.position, VRRig.LocalRig.rightHandTransform.position) <= 0.35f ||
                        Vector3.Distance(rig.transform.position, VRRig.LocalRig.leftHandTransform.position) <= 0.35f)
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0)
            {
                OptimizeEvents = true;
                foreach (VRRig rig in touchedPlayers)
                {
                    for (int i = 0; i < 3950; i++)
                        FriendshipGroupDetection.Instance.photonView.RPC("RequestPartyGameMode", rig.GetPhotonPlayer(),
                            new object[] { GameMode.gameModeKeyByName.Keys.ToArray()[Random.Range(0, GameMode.gameModeKeyByName.Keys.Count)] });

                    RPCProtection();
                }
            }
            else
                OptimizeEvents = false;
        }

        private static float antiReportLagDelay;
        public static void AntiReportLag()
        {
            if (Time.time > antiReportLagDelay)
            {
                List<int> actors = new List<int>();

                Safety.AntiReport((vrrig, position) =>
                {
                    NetPlayer reporter = GetPlayerFromVRRig(vrrig);
                    if (reporter == null) return;

                    antiReportLagDelay = Time.time + 0.1f;
                    actors.Add(reporter.ActorNumber);
                    NotificationManager.SendNotification("<color=grey>[</color><color=purple>ANTI-REPORT</color><color=grey>]</color> " + GetPlayerName(vrrig) + " attempted to report you, they are being lagged.");
                });

                if (actors.Count > 0)
                    LagTarget(actors);
            }
        }

        public static void SetRoomStatus(bool status)
        {
            var peer = PhotonNetwork.CurrentRoom?.LoadBalancingClient?.LoadBalancingPeer;
            if (peer == null)
                return;

            int roomSize = 0;
            if (!status)
            {
                var controller = PhotonNetworkController.Instance;
                if (controller == null)
                    return;

                var trigger = controller.currentJoinTrigger;
                if (trigger == null)
                    return;

                roomSize = trigger.GetRoomSize(SubscriptionManager.IsLocalSubscribed());
            }

            Dictionary<byte, object> dictionary = new Dictionary<byte, object>
            {
                { 251, new Hashtable { { 253, status }, { 254, status }, { 255, roomSize } } },
                { 250, true },
                { 231, null }
            };

            peer.SendOperation(
                252,
                dictionary,
                SendOptions.SendReliable
            );
            var updater = GorillaScoreboardTotalUpdater.instance;
            if (updater != null)
                updater.UpdateActiveScoreboards();
        }

        public static void DestroyGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true) && Time.time > destroyDelay)
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        DestroyPlayer(NetPlayerToPlayer(GetPlayerFromVRRig(gunTarget)));
                        destroyDelay = Time.time + 0.5f;
                    }
                }
            }
        }

        public static void DestroyAll()
        {
            foreach (Player player in PhotonNetwork.PlayerListOthers)
                DestroyPlayer(player);
        }

        public static void DestroyAura()
        {
            if (!PhotonNetwork.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, VRRig.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count > 0)
            {
                foreach (VRRig nearbyPlayer in nearbyPlayers)
                {
                     DestroyPlayer(NetPlayerToPlayer(GetPlayerFromVRRig(nearbyPlayer)));
                }
            }
        }

        public static void DestroyOnTouch()
        {
            if (!PhotonNetwork.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (Vector3.Distance(rig.transform.position, VRRig.LocalRig.rightHandTransform.position) <= 0.35f ||
                        Vector3.Distance(rig.transform.position, VRRig.LocalRig.leftHandTransform.position) <= 0.35f)
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0)
            {
                foreach (VRRig rig in touchedPlayers)
                {
                    DestroyPlayer(NetPlayerToPlayer(GetPlayerFromVRRig(rig)));
                }
            }
        }

        public static void DestroyPlayer(NetPlayer player) =>
            PhotonNetwork.OpRemoveCompleteCacheOfPlayer(player.ActorNumber);

        public static void TargetSpam()
        {
            if (NetworkSystem.Instance.IsMasterClient)
            {
                foreach (HitTargetNetworkState hitTargetNetworkState in GetAllType<HitTargetNetworkState>())
                {
                    hitTargetNetworkState.hitCooldownTime = 0;
                    hitTargetNetworkState.TargetHit(Vector3.zero, Vector3.zero);
                }
            } 
        }

        public static void InfectionToTag()
        {
            if (!NetworkSystem.Instance.IsMasterClient)
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
            else
            {
                GorillaTagManager gorillaTagManager = (GorillaTagManager)GorillaGameManager.instance;
                gorillaTagManager.infectedModeThreshold = PhotonNetwork.CurrentRoom.MaxPlayers + 1;
            }
        }

        public static void TagToInfection()
        {
            if (!NetworkSystem.Instance.IsMasterClient)
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
            else
            {
                GorillaTagManager gorillaTagManager = (GorillaTagManager)GorillaGameManager.instance;
                gorillaTagManager.infectedModeThreshold = 1;
            }
        }

        public static void FixThreshold()
        {
            GorillaTagManager gorillaTagManager = (GorillaTagManager)GorillaGameManager.instance;
            gorillaTagManager.infectedModeThreshold = 4;
        }

        private static float rockDebounce;
        public static void RockSelf()
        {
            if (PhotonNetwork.IsMasterClient)
                AddRock(NetworkSystem.Instance.LocalPlayer);
            else
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
        }

        public static void RockGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && Time.time > rockDebounce)
                    {
                        rockDebounce = Time.time + 0.1f;
                        if (PhotonNetwork.IsMasterClient)
                            AddRock(GetPlayerFromVRRig(gunTarget));
                        else
                            NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
                    }
                }
            }
        }

        public static void RockAura()
        {
            if (!PhotonNetwork.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, VRRig.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count > 0)
            {
                foreach (VRRig nearbyPlayer in nearbyPlayers)
                {
                    if (Time.time > rockDebounce)
                    {
                        rockDebounce = Time.time + 0.1f;
                        if (PhotonNetwork.IsMasterClient)
                            AddRock(GetPlayerFromVRRig(nearbyPlayer));
                        else
                            NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
                    }
                }
            }
        }

        public static void RockOnTouch()
        {
            if (!PhotonNetwork.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (Vector3.Distance(rig.transform.position, VRRig.LocalRig.rightHandTransform.position) <= 0.35f ||
                        Vector3.Distance(rig.transform.position, VRRig.LocalRig.leftHandTransform.position) <= 0.35f)
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0)
            {
                foreach (VRRig rig in touchedPlayers)
                {
                    if (Time.time > rockDebounce)
                    {
                        rockDebounce = Time.time + 0.1f;
                        if (PhotonNetwork.IsMasterClient)
                            AddRock(GetPlayerFromVRRig(rig));
                        else
                            NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
                    }
                }
            }
        }

        public static void RockAll()
        {
            if (Time.time > rockDebounce)
            {
                rockDebounce = Time.time + 0.1f;
                if (PhotonNetwork.IsMasterClient)
                    AddRock(GetRandomPlayer(true));
                else
                    NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
            }
        }

        public static void BetaSetStatus(RoomSystem.StatusEffects state, RaiseEventOptions reo)
        {
            if (!NetworkSystem.Instance.IsMasterClient)
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
            else
            {
                object[] statusSendData = new object[1];
                statusSendData[0] = (int)state;
                object[] sendEventData = new object[3];
                sendEventData[0] = NetworkSystem.Instance.ServerTimestamp;
                sendEventData[1] = (byte)2;
                sendEventData[2] = statusSendData;
                PhotonNetwork.RaiseEvent(3, sendEventData, reo, SendOptions.SendUnreliable);
            }
        }

        public static void SlowSelf()
        {
            NetPlayer player = PhotonNetwork.LocalPlayer;
            BetaSetStatus(RoomSystem.StatusEffects.TaggedTime, new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } });
            RPCProtection();
        }

        private static float slowDelay;
        public static void SlowGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true) && Time.time > slowDelay)
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        NetPlayer player = GetPlayerFromVRRig(gunTarget);
                        BetaSetStatus(RoomSystem.StatusEffects.TaggedTime, new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } });
                        RPCProtection();
                        slowDelay = Time.time + 1f;
                    }
                }
            }
        }

        public static void SlowAura()
        {
            if (!PhotonNetwork.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, VRRig.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count > 0)
            {
                foreach (VRRig nearbyPlayer in nearbyPlayers)
                {
                    NetPlayer player = GetPlayerFromVRRig(nearbyPlayer);
                    BetaSetStatus(RoomSystem.StatusEffects.TaggedTime, new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } });
                    RPCProtection();
                }
            }
        }

        public static void SlowOnTouch()
        {
            if (!PhotonNetwork.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (Vector3.Distance(rig.transform.position, VRRig.LocalRig.rightHandTransform.position) <= 0.35f ||
                        Vector3.Distance(rig.transform.position, VRRig.LocalRig.leftHandTransform.position) <= 0.35f)
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0)
            {
                foreach (VRRig rig in touchedPlayers)
                {
                    NetPlayer player = GetPlayerFromVRRig(rig);
                    BetaSetStatus(RoomSystem.StatusEffects.TaggedTime, new RaiseEventOptions { TargetActors = new[] { player.ActorNumber } });
                    RPCProtection();
                }
            }
        }

        public static void SlowAll()
        {
            if (Time.time > slowDelay)
            {
                BetaSetStatus(RoomSystem.StatusEffects.TaggedTime, new RaiseEventOptions { Receivers = ReceiverGroup.Others });
                RPCProtection();
                slowDelay = Time.time + 1f;
            }
        }

        public static void VibrateSelf()
        {
            NetPlayer owner = PhotonNetwork.LocalPlayer;
            BetaSetStatus(RoomSystem.StatusEffects.JoinedTaggedTime, new RaiseEventOptions { TargetActors = new[] { owner.ActorNumber } });
            RPCProtection();
        }

        private static float vibrateDelay;
        public static void VibrateGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true) && Time.time > vibrateDelay)
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        NetPlayer owner = GetPlayerFromVRRig(gunTarget);
                        BetaSetStatus(RoomSystem.StatusEffects.JoinedTaggedTime, new RaiseEventOptions { TargetActors = new[] { owner.ActorNumber } });
                        RPCProtection();
                        vibrateDelay = Time.time + 0.5f;
                    }
                }
            }
        }

        public static void VibrateAura()
        {
            if (!PhotonNetwork.InRoom) return;
            List<VRRig> nearbyPlayers = new List<VRRig>();

            foreach (VRRig vrrig in VRRigCache.ActiveRigs)
            {
                if (Vector3.Distance(vrrig.transform.position, VRRig.LocalRig.transform.position) < 4 && !vrrig.IsLocal())
                    nearbyPlayers.Add(vrrig);
                else if (nearbyPlayers.Contains(vrrig))
                    nearbyPlayers.Remove(vrrig);
            }

            if (nearbyPlayers.Count > 0)
            {
                foreach (VRRig nearbyPlayer in nearbyPlayers)
                {
                    NetPlayer owner = GetPlayerFromVRRig(nearbyPlayer);
                    BetaSetStatus(RoomSystem.StatusEffects.JoinedTaggedTime, new RaiseEventOptions { TargetActors = new[] { owner.ActorNumber } });
                    RPCProtection();
                }
            }
        }

        public static void VibrateOnTouch()
        {
            if (!PhotonNetwork.InRoom) return;

            List<VRRig> touchedPlayers = new List<VRRig>();

            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if (!rig.IsLocal())
                {
                    if (Vector3.Distance(rig.transform.position, VRRig.LocalRig.rightHandTransform.position) <= 0.35f ||
                        Vector3.Distance(rig.transform.position, VRRig.LocalRig.leftHandTransform.position) <= 0.35f)
                    {
                        touchedPlayers.Add(rig);
                    }
                }
            }

            if (touchedPlayers.Count > 0)
            {
                foreach (VRRig rig in touchedPlayers)
                {
                    NetPlayer owner = GetPlayerFromVRRig(rig);
                    BetaSetStatus(RoomSystem.StatusEffects.JoinedTaggedTime, new RaiseEventOptions { TargetActors = new[] { owner.ActorNumber } });
                    RPCProtection();
                }
            }
        }

        public static void VibrateAll()
        {
            if (Time.time > vibrateDelay)
            {
                BetaSetStatus(RoomSystem.StatusEffects.JoinedTaggedTime, new RaiseEventOptions { Receivers = ReceiverGroup.Others });
                RPCProtection();
                vibrateDelay = Time.time + 0.5f;
            }
        }

        public static void GliderBlindGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }

                if (gunLocked)
                {
                    foreach (GliderHoldable glider in GetAllType<GliderHoldable>())
                    {
                        if (glider.GetView.Owner == PhotonNetwork.LocalPlayer)
                        {
                            glider.gameObject.transform.position = lockTarget.headMesh.transform.position;
                            glider.gameObject.transform.rotation = Quaternion.Euler(new Vector3(Random.Range(0, 360), Random.Range(0, 360), Random.Range(0, 360)));
                        }
                        else
                            glider.OnHover(null, null);
                    }
                }
            }
            else
            {
                if (gunLocked)
                    gunLocked = false;
            }
        }

        public static void GliderBlindAll()
        {
            GliderHoldable[] those = GetAllType<GliderHoldable>();
            int index = 0;
            foreach (var vrrig in VRRigCache.ActiveRigs.Where(vrrig => !vrrig.isLocal))
            {
                try
                {
                    GliderHoldable glider = those[index];
                    if (glider.GetView.Owner == PhotonNetwork.LocalPlayer)
                    {
                        glider.gameObject.transform.position = vrrig.headMesh.transform.position;
                        glider.gameObject.transform.rotation = Quaternion.Euler(new Vector3(Random.Range(0, 360), Random.Range(0, 360), Random.Range(0, 360)));
                    }
                    else
                        glider.OnHover(null, null);
                } catch { }
                index++;
            }
        }

        public static void BreakAudioGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", GetPlayerFromVRRig(lockTarget), 111, false, 999999f);
                    RPCProtection();
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal() && gunTarget != lockTarget)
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

        public static void BreakAudioAll()
        {
            if (rightTrigger > 0.5f)
            {
                GorillaTagger.Instance.myVRRig.SendRPC("RPC_PlayHandTap", RpcTarget.Others, 111, false, 999999f);
            }
        }

        public static Coroutine RopeCoroutine;
        public static IEnumerator RopeEnableRig()
        {
            yield return new WaitForSeconds(0.3f);
            VRRig.LocalRig.enabled = true;
        }

        public static void BetaSetRopeVelocity(int RopeId, Vector3 Velocity)
        {
            Velocity = Velocity.ClampMagnitudeSafe(100f);

            if (RopeSwingManager.instance.ropes.TryGetValue(RopeId, out GorillaRopeSwing Rope))
            {
                var ClosestNode = Rope.nodes
                    .Skip(1)
                    .Select((v, i) => new { index = i, 
                                            transform = v,
                                            distance = Vector3.Distance(GorillaTagger.Instance.bodyCollider.transform.position, v.transform.position) 
                                          })
                    .OrderBy(x => x.distance)
                    .First();

                if (ClosestNode.distance > 5f)
                {
                    if (RopeCoroutine != null)
                        CoroutineManager.instance.StopCoroutine(RopeCoroutine);

                    RopeCoroutine = CoroutineManager.instance.StartCoroutine(RopeEnableRig());

                    VRRig.LocalRig.enabled = false;
                    VRRig.LocalRig.transform.position = ClosestNode.transform.position;
                }

                if (Vector3.Distance(ServerPos, ClosestNode.transform.position) < 5f)
                    RopeSwingManager.instance.SendSetVelocity_RPC(RopeId, ClosestNode.index, Velocity.ClampMagnitudeSafe(100f), true);
                else
                    RopeDelay = 0f;

                RPCProtection();
            }
        }

        public static void BetaSetRopeVelocity(GorillaRopeSwing Rope, Vector3 Velocity) =>
            BetaSetRopeVelocity(RopeSwingManager.instance.ropes.FirstOrDefault(x => x.Value == Rope).Key, Velocity);

        private static float randomRopeDelay;
        private static GorillaRopeSwing randomRope;
        public static GorillaRopeSwing GetRandomRope()
        {
            if (Time.time > randomRopeDelay)
            {
                randomRopeDelay = Time.time + 0.5f;
                randomRope = RopeSwingManager.instance.ropes.Values.OrderBy(_ => Random.value).FirstOrDefault();
            }
            return randomRope;
        }

        private static float RopeDelay;
        public static void JoystickRopeControl() // Thanks to ShibaGT for the fix
        {
            if ((Mathf.Abs(rightJoystick.x) > 0.05f || Mathf.Abs(rightJoystick.y) > 0.05f) && Time.time > RopeDelay)
            {
                RopeDelay = Time.time + 0.125f;

                GorillaRopeSwing rope = GetRandomType<GorillaRopeSwing>(0.25f);
                BetaSetRopeVelocity(rope, new Vector3(rightJoystick.x * 100f, rightJoystick.y * 100f, 0f));
            }
        }

        public static void SpazRopeGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true))
                {
                    GorillaRopeSwing gunTarget = Ray.collider.GetComponentInParent<GorillaRopeSwing>();
                    if (gunTarget && Time.time > RopeDelay)
                    {
                        RopeDelay = Time.time + 0.25f;
                        BetaSetRopeVelocity(gunTarget, RandomVector3(100f));
                    }
                }
            }
        }

        public static void SpazAllRopes()
        {
            if (rightTrigger > 0.5f && Time.time > RopeDelay)
            {
                RopeDelay = Time.time + 0.125f;

                GorillaRopeSwing rope = GetRandomRope();
                BetaSetRopeVelocity(rope, RandomVector3(100f));
            }
        }

        public static void SpazGrabbedRopes()
        {
            if (Time.time > RopeDelay)
            {
                RopeDelay = Time.time + 0.125f;
                VRRig randomRig = VRRigCache.ActiveRigs
                    .Where(rig => rig.currentRopeSwing != null)
                    .OrderBy(_ => Random.value)
                    .FirstOrDefault();

                if (randomRig != null)
                    BetaSetRopeVelocity(randomRig.currentRopeSwing, RandomVector3(100f));
            }
        }

        public static void FlingRopeGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;

                if (GetGunInput(true))
                {
                    GorillaRopeSwing gunTarget = Ray.collider.GetComponentInParent<GorillaRopeSwing>();

                    if (gunTarget && Time.time > RopeDelay)
                    {
                        RopeDelay = Time.time + 0.125f;
                        BetaSetRopeVelocity(gunTarget, RandomVector3(100f));
                    }
                }
            }
        }

        public static void FlingAllRopesGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true) && Time.time > RopeDelay)
                {
                    RopeDelay = Time.time + 0.125f;

                    GorillaRopeSwing rope = GetRandomRope();
                    BetaSetRopeVelocity(rope, (NewPointer.transform.position - rope.transform.position).normalized * 100f);
                }
            }
        }

        public static void EffectSpam(CrittersManager.CritterEvent critterEvent)
        {
            if (rightGrab)
            {
                if (PhotonNetwork.IsMasterClient)
                {
                    CrittersPawn[] critters = CrittersManager.instance.crittersPawns.ToArray();
                    if (critters.Length > 0)
                    {
                        CrittersPawn critter = critters[0];
                        critter.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                        int actorId = critter.actorId;
                        CrittersManager.instance.TriggerEvent(critterEvent, actorId, critter.transform.position, Quaternion.LookRotation(critter.transform.up));
                    }
                }
                else
                {
                    CrittersActor.CrittersActorType type = CrittersActor.CrittersActorType.StickyTrap;
                    Vector3 velocity = Vector3.down * 20f;
                    switch (critterEvent)
                    {
                        case CrittersManager.CritterEvent.StunExplosion:
                            type = CrittersActor.CrittersActorType.StunBomb;
                            break;
                        case CrittersManager.CritterEvent.StickyDeployed:
                        case CrittersManager.CritterEvent.StickyTriggered:
                            type = CrittersActor.CrittersActorType.StickyTrap;
                            break;
                        case CrittersManager.CritterEvent.NoiseMakerTriggered:
                            type = CrittersActor.CrittersActorType.NoiseMaker;
                            break;
                    }

                    CrittersGrabber localGrabber = GetAllType<CrittersGrabber>().Where(grabber => grabber.rigPlayerId == PhotonNetwork.LocalPlayer.ActorNumber && grabber.isLeft).FirstOrDefault();
                    List<CrittersActor> critters = GetAllType<CrittersActor>().Where(critter => critter != null && critter.crittersActorType == type && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 25f && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > 3f).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                    if (critters.Count <= 0)
                        critters = GetAllType<CrittersActor>().Where(critter => critter != null && critter.crittersActorType == type && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 25f).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                    if (critters.Count <= 0)
                        critters = GetAllType<CrittersActor>().Where(critter => critter != null && critter.crittersActorType == type).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                    CrittersActor critter = critters[Random.Range(0, critters.Count)];

                    if (Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > 25f)
                    {
                        SerializeWritePatch.positionOverride = critter.transform.position - Vector3.one * 5f;
                        try
                        {
                            SendSerialize(GorillaTagger.Instance.myVRRig.GetView);
                        }
                        finally
                        {
                            SerializeWritePatch.positionOverride = null;
                        }

                        ServerPos = critter.transform.position - Vector3.one * 5f;
                    }

                    if (Vector3.Distance(critter.transform.position, ServerPos) < 25f && Time.time > critterGrabDelay)
                    {
                        critterGrabDelay = Time.time + 0.1f;

                        critter.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                        critter.transform.rotation = GorillaTagger.Instance.rightHandTransform.rotation;

                        if (critter)
                            critter.SetImpulseVelocity(velocity, Vector3.zero);

                        if (localGrabber != null)
                            CrittersManager.instance.SendRPC("RemoteCrittersActorGrabbedby",
                                CrittersManager.instance.guard.currentOwner, critter.actorId, localGrabber.actorId,
                                Quaternion.identity, Vector3.zero, false);
                        CrittersManager.instance.SendRPC("RemoteCritterActorReleased", CrittersManager.instance.guard.currentOwner, critter.actorId, false, critter.transform.rotation, critter.transform.position, velocity, Vector3.zero);
                    }
                }
            }
        }

        public static void EffectGun(CrittersManager.CritterEvent critterEvent)
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    if (PhotonNetwork.IsMasterClient)
                    {
                        CrittersPawn[] critters = CrittersManager.instance.crittersPawns.ToArray();
                        if (critters.Length > 0)
                        {
                            CrittersPawn critter = critters[0];
                            critter.transform.position = NewPointer.transform.position;
                            int actorId = critter.actorId;
                            CrittersManager.instance.TriggerEvent(critterEvent, actorId, critter.transform.position, Quaternion.LookRotation(critter.transform.up));
                        }
                    }
                    else
                    {
                        CrittersActor.CrittersActorType type = CrittersActor.CrittersActorType.StickyTrap;
                        Vector3 velocity = -Ray.normal * 50f;
                        switch (critterEvent)
                        {
                            case CrittersManager.CritterEvent.StunExplosion:
                                type = CrittersActor.CrittersActorType.StunBomb;
                                break;
                            case CrittersManager.CritterEvent.StickyDeployed:
                            case CrittersManager.CritterEvent.StickyTriggered:
                                type = CrittersActor.CrittersActorType.StickyTrap;
                                break;
                            case CrittersManager.CritterEvent.NoiseMakerTriggered:
                                type = CrittersActor.CrittersActorType.NoiseMaker;
                                break;
                        }

                        CrittersGrabber localGrabber = GetAllType<CrittersGrabber>().Where(grabber => grabber.rigPlayerId == PhotonNetwork.LocalPlayer.ActorNumber && grabber.isLeft).FirstOrDefault();
                        List<CrittersActor> critters = GetAllType<CrittersActor>().Where(critter => critter != null && critter.crittersActorType == type && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 25f && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > 3f).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                        if (critters.Count <= 0)
                            critters = GetAllType<CrittersActor>().Where(critter => critter != null && critter.crittersActorType == type && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 25f).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                        if (critters.Count <= 0)
                            critters = GetAllType<CrittersActor>().Where(critter => critter != null && critter.crittersActorType == type).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                        CrittersActor critter = critters[Random.Range(0, critters.Count)];

                        if (Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > 25f)
                        {
                            SerializeWritePatch.positionOverride = critter.transform.position - Vector3.one * 5f;
                            try
                            {
                                SendSerialize(GorillaTagger.Instance.myVRRig.GetView);
                            }
                            finally
                            {
                                SerializeWritePatch.positionOverride = null;
                            }

                            ServerPos = critter.transform.position - Vector3.one * 5f;
                        }

                        if (Vector3.Distance(critter.transform.position, ServerPos) < 25f && Time.time > critterGrabDelay)
                        {
                            critterGrabDelay = Time.time + 0.05f;

                            critter.transform.position = NewPointer.transform.position + Ray.normal;
                            critter.transform.rotation = RandomQuaternion();

                            if (critter)
                                critter.SetImpulseVelocity(velocity, Vector3.zero);

                            if (localGrabber != null)
                                CrittersManager.instance.SendRPC("RemoteCrittersActorGrabbedby",
                                    CrittersManager.instance.guard.currentOwner, critter.actorId, localGrabber.actorId,
                                    Quaternion.identity, Vector3.zero, false);
                            CrittersManager.instance.SendRPC("RemoteCritterActorReleased", CrittersManager.instance.guard.currentOwner, critter.actorId, false, critter.transform.rotation, critter.transform.position, velocity, Vector3.zero);
                        }
                    }
                }
            }
        }

        public static void CritterSpam()
        {
            if (rightGrab)
            {
                if (PhotonNetwork.IsMasterClient)
                {
                    List<CrittersPawn> critters = CrittersManager.instance.crittersPawns.Where(critter => critter != null).ToList();

                    CrittersPawn targetCritter = critters[Random.Range(0, critters.Count)];
                    targetCritter.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                    targetCritter.transform.rotation = RandomQuaternion();
                }
                else
                {
                    CrittersGrabber localGrabber = GetAllType<CrittersGrabber>().Where(grabber => grabber.rigPlayerId == PhotonNetwork.LocalPlayer.ActorNumber && grabber.isLeft).FirstOrDefault();
                    List<CrittersPawn> critters = CrittersManager.instance.crittersPawns.Where(critter => critter != null && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 25f && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > 3f).ToList();

                    if (critters.Count <= 0)
                        critters = CrittersManager.instance.crittersPawns.Where(critter => critter != null && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 25f).ToList();

                    if (critters.Count <= 0)
                        critters = CrittersManager.instance.crittersPawns.Where(critter => critter != null).ToList();

                    if (critters.Count <= 0)
                        return;

                    CrittersPawn critter = critters[Random.Range(0, critters.Count)];

                    if (Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > 25f)
                    {
                        VRRig.LocalRig.enabled = false;
                        VRRig.LocalRig.transform.position = critter.transform.position - Vector3.one * 5f;

                        if (CritterCoroutine != null)
                            CoroutineManager.instance.StopCoroutine(CritterCoroutine);

                        CritterCoroutine = CoroutineManager.instance.StartCoroutine(RopeEnableRig());
                    }

                    if (Vector3.Distance(critter.transform.position, ServerPos) < 25f && critter.currentState != CrittersPawn.CreatureState.Grabbed && Time.time > critterGrabDelay)
                    {
                        critterGrabDelay = Time.time + 0.05f;

                        critter.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                        critter.transform.rotation = RandomQuaternion();

                        if (localGrabber != null)
                            CrittersManager.instance.SendRPC("RemoteCrittersActorGrabbedby",
                                CrittersManager.instance.guard.currentOwner, critter.actorId, localGrabber.actorId,
                                Quaternion.identity, Vector3.zero, false);
                        CrittersManager.instance.SendRPC("RemoteCritterActorReleased", CrittersManager.instance.guard.currentOwner, critter.actorId, false, critter.transform.rotation, critter.transform.position, Vector3.zero, Vector3.zero);
                    }
                }
            }
        }

        public static void CritterMinigun()
        {
            if (rightGrab)
            {
                if (PhotonNetwork.IsMasterClient)
                {
                    List<CrittersPawn> critters = CrittersManager.instance.crittersPawns.Where(critter => critter != null).ToList();

                    CrittersPawn targetCritter = critters[Random.Range(0, critters.Count)];
                    targetCritter.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                    targetCritter.transform.rotation = RandomQuaternion();

                    if (targetCritter.usesRB)
                        targetCritter.SetImpulseVelocity(GetGunDirection(GorillaTagger.Instance.rightHandTransform) * ShootStrength, RandomVector3(100f));
                }
                else
                {
                    CrittersGrabber localGrabber = GetAllType<CrittersGrabber>().Where(grabber => grabber.rigPlayerId == PhotonNetwork.LocalPlayer.ActorNumber && grabber.isLeft).FirstOrDefault();
                    List<CrittersPawn> critters = CrittersManager.instance.crittersPawns.Where(critter => critter != null && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 25f && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > 3f).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                    if (critters.Count <= 0)
                        critters = CrittersManager.instance.crittersPawns.Where(critter => critter != null && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 25f).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                    if (critters.Count <= 0)
                        critters = CrittersManager.instance.crittersPawns.Where(critter => critter != null).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                    CrittersPawn critter = critters[Random.Range(0, critters.Count)];

                    if (Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > 25f)
                    {
                        VRRig.LocalRig.enabled = false;
                        VRRig.LocalRig.transform.position = critter.transform.position - Vector3.one * 5f;

                        if (CritterCoroutine != null)
                            CoroutineManager.instance.StopCoroutine(CritterCoroutine);

                        CritterCoroutine = CoroutineManager.instance.StartCoroutine(RopeEnableRig());
                    }

                    if (Vector3.Distance(critter.transform.position, ServerPos) < 25f && Time.time > critterGrabDelay)
                    {
                        critterGrabDelay = Time.time + 0.05f;

                        critter.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                        critter.transform.rotation = RandomQuaternion();

                        if (localGrabber != null)
                            CrittersManager.instance.SendRPC("RemoteCrittersActorGrabbedby",
                                CrittersManager.instance.guard.currentOwner, critter.actorId, localGrabber.actorId,
                                Quaternion.identity, Vector3.zero, false);
                        CrittersManager.instance.SendRPC("RemoteCritterActorReleased", CrittersManager.instance.guard.currentOwner, critter.actorId, false, critter.transform.rotation, critter.transform.position, GetGunDirection(GorillaTagger.Instance.rightHandTransform) * ShootStrength, Vector3.zero);
                    }
                }
            }
        }

        private static Coroutine CritterCoroutine;
        private static float critterGrabDelay;
        public static void CritterGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    if (CrittersManager.instance == null)
                        return;

                    if (PhotonNetwork.IsMasterClient)
                    {
                        List<CrittersPawn> critters = CrittersManager.instance.crittersPawns.Where(critter => critter != null).ToList();

                        if (critters.Count == 0)
                            return;

                        CrittersPawn targetCritter = critters[Random.Range(0, critters.Count)];
                        targetCritter.transform.position = NewPointer.transform.position;
                        targetCritter.transform.rotation = RandomQuaternion();
                    }
                    else
                    {
                        CrittersGrabber localGrabber = GetAllType<CrittersGrabber>().Where(grabber => grabber.rigPlayerId == PhotonNetwork.LocalPlayer.ActorNumber && grabber.isLeft).FirstOrDefault();
                        List<CrittersPawn> critters = CrittersManager.instance.crittersPawns.Where(critter => critter != null && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 25f && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > 3f).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                        if (critters.Count <= 0)
                            critters = CrittersManager.instance.crittersPawns.Where(critter => critter != null && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 25f).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                        if (critters.Count <= 0)
                            critters = CrittersManager.instance.crittersPawns.Where(critter => critter != null).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                        if (critters.Count == 0)
                            return;

                        CrittersPawn critter = critters[Random.Range(0, critters.Count)];

                        if (Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > 25f)
                        {
                                SerializeWritePatch.positionOverride = critter.transform.position - Vector3.one * 5f;
                            try
                            {
                                SendSerialize(GorillaTagger.Instance.myVRRig.GetView);
                            }
                            finally
                            {
                                SerializeWritePatch.positionOverride = null;
                            }

                            ServerPos = critter.transform.position - Vector3.one * 5f;
                        }

                        if (Vector3.Distance(critter.transform.position, ServerPos) < 25f && Time.time > critterGrabDelay)
                        {
                            critterGrabDelay = Time.time + 0.05f;

                            critter.transform.position = NewPointer.transform.position + Vector3.up;
                            critter.transform.rotation = RandomQuaternion();

                            if (localGrabber != null)
                                CrittersManager.instance.SendRPC("RemoteCrittersActorGrabbedby",
                                    CrittersManager.instance.guard.currentOwner, critter.actorId, localGrabber.actorId,
                                    Quaternion.identity, Vector3.zero, false);
                            CrittersManager.instance.SendRPC("RemoteCritterActorReleased", CrittersManager.instance.guard.currentOwner, critter.actorId, false, critter.transform.rotation, critter.transform.position, Vector3.zero, Vector3.zero);
                        }
                    }
                }
            }
        }

        public static void ObjectSpam(CrittersActor.CrittersActorType type)
        {
            if (rightGrab)
            {
                if (PhotonNetwork.IsMasterClient)
                {
                    CrittersActor Object = CrittersManager.instance.SpawnActor(type);
                    Object.MoveActor(GorillaTagger.Instance.rightHandTransform.position, GorillaTagger.Instance.rightHandTransform.rotation);

                    if (Object.usesRB)
                        Object.SetImpulseVelocity(GetGunDirection(GorillaTagger.Instance.rightHandTransform) * ShootStrength, RandomVector3(100f));
                }
                else
                {
                    Vector3 velocity = GetGunDirection(GorillaTagger.Instance.rightHandTransform) * ShootStrength;
                    switch (type)
                    {
                        case CrittersActor.CrittersActorType.LoudNoise:
                            type = CrittersActor.CrittersActorType.NoiseMaker;
                            velocity = Vector3.down * 50f;
                            break;
                        case CrittersActor.CrittersActorType.StickyGoo:
                            type = CrittersActor.CrittersActorType.StickyTrap;
                            velocity = Vector3.down * 50f;
                            break;
                    }

                    CrittersGrabber localGrabber = GetAllType<CrittersGrabber>().Where(grabber => grabber.rigPlayerId == PhotonNetwork.LocalPlayer.ActorNumber && grabber.isLeft).FirstOrDefault();
                    List<CrittersActor> critters = GetAllType<CrittersActor>().Where(critter => critter != null && critter.crittersActorType == type && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 25f && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > 3f).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                    if (critters.Count <= 0)
                        critters = GetAllType<CrittersActor>().Where(critter => critter != null && critter.crittersActorType == type && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 25f).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                    if (critters.Count <= 0)
                        critters = GetAllType<CrittersActor>().Where(critter => critter != null && critter.crittersActorType == type).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                    CrittersActor critter = critters[Random.Range(0, critters.Count)];

                    if (Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > 25f)
                    {
                        SerializeWritePatch.positionOverride = critter.transform.position - Vector3.one * 5f;
                        try
                        {
                            SendSerialize(GorillaTagger.Instance.myVRRig.GetView);
                        }
                        finally
                        {
                            SerializeWritePatch.positionOverride = null;
                        }

                        ServerPos = critter.transform.position - Vector3.one * 5f;
                    }

                    if (Vector3.Distance(critter.transform.position, ServerPos) < 25f && Time.time > critterGrabDelay)
                    {
                        critterGrabDelay = Time.time + 0.05f;

                        critter.transform.position = GorillaTagger.Instance.rightHandTransform.position;
                        critter.transform.rotation = GorillaTagger.Instance.rightHandTransform.rotation;

                        if (critter)
                            critter.SetImpulseVelocity(velocity, Vector3.zero);

                        if (localGrabber != null)
                            CrittersManager.instance.SendRPC("RemoteCrittersActorGrabbedby",
                                CrittersManager.instance.guard.currentOwner, critter.actorId, localGrabber.actorId,
                                Quaternion.identity, Vector3.zero, false);
                        CrittersManager.instance.SendRPC("RemoteCritterActorReleased", CrittersManager.instance.guard.currentOwner, critter.actorId, false, critter.transform.rotation, critter.transform.position, velocity, Vector3.zero);
                    }
                }
            }
        }

        public static void ObjectGun(CrittersActor.CrittersActorType type)
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    if (PhotonNetwork.IsMasterClient)
                    {
                        CrittersActor Object = CrittersManager.instance.SpawnActor(type);
                        Object.MoveActor(NewPointer.transform.position + Vector3.up, RandomQuaternion());
                    }
                    else
                    {
                        Vector3 velocity = Vector3.zero;
                        Vector3 position = NewPointer.transform.position + Vector3.up;

                        switch (type)
                        {
                            case CrittersActor.CrittersActorType.LoudNoise:
                                type = CrittersActor.CrittersActorType.NoiseMaker;
                                velocity = Ray.normal * -20f;
                                position = NewPointer.transform.position + Ray.normal;
                                break;
                            case CrittersActor.CrittersActorType.StickyGoo:
                                type = CrittersActor.CrittersActorType.StickyTrap;
                                velocity = Ray.normal * -20f;
                                position = NewPointer.transform.position + Ray.normal;
                                break;
                        }

                        CrittersGrabber localGrabber = GetAllType<CrittersGrabber>().Where(grabber => grabber.rigPlayerId == PhotonNetwork.LocalPlayer.ActorNumber && grabber.isLeft).FirstOrDefault();
                        List<CrittersActor> critters = GetAllType<CrittersActor>().Where(critter => critter != null && critter.crittersActorType == type && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 25f && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > 3f).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                        if (critters.Count <= 0)
                            critters = GetAllType<CrittersActor>().Where(critter => critter != null && critter.crittersActorType == type && Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) < 25f).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                        if (critters.Count <= 0)
                            critters = GetAllType<CrittersActor>().Where(critter => critter != null && critter.crittersActorType == type).OrderByDescending(critter => Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position)).ToList();

                        CrittersActor critter = critters[Random.Range(0, critters.Count)];

                        if (Vector3.Distance(critter.transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > 25f)
                        {
                            SerializeWritePatch.positionOverride = critter.transform.position - Vector3.one * 5f;
                            try
                            {
                                SendSerialize(GorillaTagger.Instance.myVRRig.GetView);
                            }
                            finally
                            {
                                SerializeWritePatch.positionOverride = null;
                            }

                            ServerPos = critter.transform.position - Vector3.one * 5f;
                        }

                        if (Vector3.Distance(critter.transform.position, ServerPos) < 25f && Time.time > critterGrabDelay)
                        {
                            critterGrabDelay = Time.time + 0.1f;

                            critter.transform.position = position;
                            critter.transform.rotation = RandomQuaternion();

                            if (critter)
                                critter.SetImpulseVelocity(velocity, Vector3.zero);

                            if (localGrabber != null)
                                CrittersManager.instance.SendRPC("RemoteCrittersActorGrabbedby",
                                    CrittersManager.instance.guard.currentOwner, critter.actorId, localGrabber.actorId,
                                    Quaternion.identity, Vector3.zero, false);
                            CrittersManager.instance.SendRPC("RemoteCritterActorReleased", CrittersManager.instance.guard.currentOwner, critter.actorId, false, critter.transform.rotation, critter.transform.position, velocity, Vector3.zero);
                        }
                    }
                }
            }
        }

        public static bool muteOnFreeze;

        public static void FreezeServer(float delay = 0.6f, int times = 20)
        {
            if (!PhotonNetwork.InRoom) return;
            CoroutineManager.instance.StartCoroutine(FreezeServerRoutine(delay, times));
        }

        private static IEnumerator FreezeServerRoutine(float delay, int times)
        {
            for (int i = 0; i < times; i++)
            {
                if (!PhotonNetwork.InRoom) yield break;

                PhotonNetwork.RaiseEvent(186, new object[1] { "x" }, new RaiseEventOptions { Receivers = ReceiverGroup.Others }, SendOptions.SendUnreliable);

                yield return new WaitForSeconds(delay);
            }
        }

        private static float antiAutoMuteDelay;

        public static void AntiAutoMute()
        {
            GorillaTagger.moderationMutedTime = -1f;

            if (Time.time > antiAutoMuteDelay)
            {
                antiAutoMuteDelay = Time.time + 1f;

                if (GorillaComputer.instance != null)
                {
                    GorillaComputer.instance.anywhereTwoWeek = new string[0];
                    GorillaComputer.instance.anywhereOneWeek = new string[0];
                    GorillaComputer.instance.exactOneWeek = new string[0];
                }

                PlayerPrefs.SetInt("autoMute", 0);
            }
        }

        private static float effectOverloadDelay;
        private static float effectOverloadFxDelay;
        private static float effectOverloadProjDelay;
        private static int[] cachedEffectIds = Array.Empty<int>();
        private static float effectIdCacheTime;
        private static readonly RaiseEventOptions othersOnlyOptions = new RaiseEventOptions
        {
            Receivers = ReceiverGroup.Others
        };

        public static void EffectOverload()
        {
            if (!FloodReady())
            {
                if (!PhotonNetwork.InRoom)
                    NotifyNoRoom();
                return;
            }

            List<VRRig> rigs = VRRigCache.ActiveRigs.Where(rig => !rig.IsLocal()).ToList();

            if (rigs.Count > 0 && Time.time >= effectOverloadDelay)
            {
                effectOverloadDelay = Time.time + 0.03f;

                foreach (VRRig victim in rigs)
                {
                    NetPlayer victimPlayer = SafeRigPlayer(victim);
                    if (victimPlayer == null)
                        continue;

                    if (!GovernorGate("DeserializePlayerEffect", PlayerEffectTrackerBudget) ||
                        !GovernorGate("TotalEvents", TotalEventBudget))
                        break;

                    try { RoomSystem.SendEvent(6, new object[] { victimPlayer.ActorNumber, (int)PlayerEffect.SNOWBALL_IMPACT }, victimPlayer, false); }
                    catch { }
                }
            }

            if (Time.time >= effectOverloadFxDelay)
            {
                effectOverloadFxDelay = Time.time + 0.03f;

                if (Time.time - effectIdCacheTime > 5f)
                {
                    effectIdCacheTime = Time.time;
                    try { cachedEffectIds = RoomSystem.s_effects.Keys.ToArray(); } catch { cachedEffectIds = Array.Empty<int>(); }
                }

                if (cachedEffectIds.Length > 0)
                {
                    try
                    {
                        NetEventOptions options = new NetEventOptions();
                        foreach (int effectId in cachedEffectIds)
                        {
                            if (!GovernorGate("TotalEvents", TotalEventBudget))
                                break;

                            RoomSystem.SendEvent(14, new object[] { effectId }, options, false);
                        }
                    }
                    catch { }
                }
            }

            if (Time.time >= effectOverloadProjDelay)
            {
                effectOverloadProjDelay = Time.time + 0.025f;

                string anchor = UnityEngine.Random.Range(0, 2) == 0 ? "SnowballLeftAnchor" : "SnowballRightAnchor";

                HoldProjectileDocked(anchor);

                Projectiles.projDebounce = 0f;
                Projectiles.BetaFireProjectile(anchor, GorillaTagger.Instance.rightHandTransform.position, RandomVector3(25f), Color.white, othersOnlyOptions);
            }

            RPCProtectionThrottled();
        }

        private static void HoldProjectileDocked(string anchor)
        {
            try
            {
                SnowballThrowable throwable = GetProjectile(anchor);
                if (throwable != null && !throwable.gameObject.activeSelf)
                    throwable.SetSnowballActiveLocal(true);
            }
            catch { }
        }

        public static void ReleaseProjectileDocks()
        {
            try
            {
                foreach (string anchor in new[] { "SnowballLeftAnchor", "SnowballRightAnchor" })
                {
                    SnowballThrowable throwable = GetProjectile(anchor);
                    if (throwable != null && throwable.gameObject.activeSelf)
                        throwable.SetSnowballActiveLocal(false);
                }
            }
            catch { }
        }

        public static void SnowballSpamOff() => ReleaseProjectileDocks();

        private static float stumpJoinDelay;
        private static bool stumpJoinNotified;
        private static bool stumpDragging;

        public static void StumpGroupJoin()
        {
            if (!PhotonNetwork.InRoom)
            {
                NotifyNoRoom();
                return;
            }

            if (stumpDragging || Time.time < stumpJoinDelay)
                return;

            stumpJoinDelay = Time.time + 4f;

            GorillaFriendCollider collider = GorillaComputer.instance.friendJoinCollider;
            if (collider == null || !collider.playerIDsCurrentlyTouching.Contains(PhotonNetwork.LocalPlayer.UserId))
            {
                if (!stumpJoinNotified)
                {
                    stumpJoinNotified = true;
                    NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> Go to the stump first so they can follow you.");
                }
                return;
            }

            List<VRRig> stumpRigs = VRRigCache.ActiveRigs
                .Where(rig => !rig.IsLocal() && collider.playerIDsCurrentlyTouching.Contains(rig.GetPlayer().UserId))
                .ToList();

            if (stumpRigs.Count == 0)
                return;

            if (!NetworkSystem.Instance.SessionIsPrivate)
            {
                if (!stumpJoinNotified)
                {
                    stumpJoinNotified = true;
                    NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You must be in a modded private room.");
                }
                return;
            }

            stumpDragging = true;
            stumpJoinNotified = false;

            NotificationManager.SendNotification($"<color=grey>[</color><color=green>STUMP</color><color=grey>]</color> Dragging {stumpRigs.Count} player(s) into a fresh private...");

            CoroutineManager.instance.StartCoroutine(StumpKickDelay(() =>
            {
                PhotonNetworkController.Instance.shuffler = Random.Range(0, 99).ToString().PadLeft(2, '0') + Random.Range(0, 99999999).ToString().PadLeft(8, '0');
                PhotonNetworkController.Instance.keyStr = Random.Range(0, 99999999).ToString().PadLeft(8, '0');

                foreach (VRRig rig in stumpRigs)
                    BetaNearbyFollowCommand(collider, NetPlayerToPlayer(GetPlayerFromVRRig(rig)));

                RPCProtection();
            }, () =>
            {
                specificRoom = null;
                kickToPublic = true;
                CreateRoom(RandomString(), GorillaComputer.instance.currentGameMode.Value ?? "CASUAL", isPub: false, type: JoinType.JoinWithNearby);
                stumpDragging = false;
            }));
        }

        private static bool bugPhysActive;
        private static GameObject bugPhysObj;
        private static Rigidbody bugPhysBody;
        private static bool bugPhysGrabbing;
        private static bool bugBecomeActive;
        private static ThrowableBug bugPhysBug;

        private static ThrowableBug cachedNearestBug;
        private static float nextBugScanTime;
        private static float nextBugOwnershipTime;

        private static ThrowableBug GetNearestBug()
        {
            if (cachedNearestBug != null && cachedNearestBug.gameObject.activeInHierarchy)
                return cachedNearestBug;

            if (Time.time < nextBugScanTime)
                return null;

            nextBugScanTime = Time.time + 1.5f;
            ThrowableBug[] bugs = GetAllType<ThrowableBug>();
            ThrowableBug best = null;
            float bestDist = float.MaxValue;
            Vector3 myPos = GorillaTagger.Instance.offlineVRRig.transform.position;
            foreach (ThrowableBug bug in bugs)
            {
                if (bug == null) continue;
                float dist = Vector3.SqrMagnitude(bug.transform.position - myPos);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = bug;
                }
            }
            cachedNearestBug = best;
            return best;
        }

        private static bool GetBugControl()
        {
            ThrowableBug bug = GetNearestBug();
            if (bug == null)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>BUG</color><color=grey>]</color> No throwable bugs in this map.");
                return false;
            }
            bug.WorldShareableRequestOwnership();
            return true;
        }

        public static void Enable_BugPhysics()
        {
            if (!GetBugControl()) return;
            bugPhysBug = GetNearestBug();
            if (bugPhysBug == null) return;
            bugPhysActive = true;
            NotificationManager.SendNotification("<color=grey>[</color><color=green>BUG</color><color=grey>]</color> Bug physics on - grab it with your grips.");
        }

        public static void Disable_BugPhysics()
        {
            bugPhysActive = false;
            bugPhysGrabbing = false;
            if (bugPhysObj != null)
            {
                UnityEngine.Object.Destroy(bugPhysObj);
                bugPhysObj = null;
            }
        }

        private static void BugPhysTick()
        {
            ThrowableBug bug = bugPhysBug;
            if (bug == null)
            {
                bug = GetNearestBug();
                if (bug == null) return;
                bugPhysBug = bug;
            }

            if (bugPhysObj == null)
            {
                bugPhysObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bugPhysObj.name = "bugphys";
                bugPhysObj.AddComponent<Rigidbody>();
                bugPhysObj.layer = 3;
                bugPhysObj.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
                bugPhysObj.transform.position = bug.transform.position;
                bugPhysObj.GetComponent<Renderer>().material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.red };
            }

            Transform rightHand = GorillaTagger.Instance.offlineVRRig.rightHandTransform;
            Transform leftHand = GorillaTagger.Instance.offlineVRRig.leftHandTransform;
            Rigidbody body = bugPhysBody != null ? bugPhysBody : bugPhysObj.GetComponent<Rigidbody>();
            if (bugPhysBody == null) bugPhysBody = body;

            if (Vector3.Distance(bug.transform.position, rightHand.position) < 0.7f && rightGrab)
            {
                if (!bugPhysGrabbing)
                {
                    bugPhysGrabbing = true;
                    bug.targetVelocity = Vector3.zero;
                    bug.thrownVeloicity = Vector3.zero;
                    bug.bugRotationalVelocity = Quaternion.identity;
                    bug.thrownYVelocity = 0f;
                }
                bugPhysObj.transform.SetPositionAndRotation(rightHand.position, rightHand.rotation);
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            else if (Vector3.Distance(bug.transform.position, leftHand.position) < 0.7f && leftGrab)
            {
                if (!bugPhysGrabbing)
                {
                    bugPhysGrabbing = true;
                    bug.targetVelocity = Vector3.zero;
                    bug.thrownVeloicity = Vector3.zero;
                    bug.bugRotationalVelocity = Quaternion.identity;
                    bug.thrownYVelocity = 0f;
                }
                bugPhysObj.transform.SetPositionAndRotation(leftHand.position, leftHand.rotation);
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            else if (bugPhysGrabbing)
            {
                bugPhysGrabbing = false;
                if (Vector3.Distance(bug.transform.position, rightHand.position) < 0.7f)
                {
                    body.linearVelocity = GorillaLocomotion.GTPlayer.Instance.rightHand.velocityTracker.GetAverageVelocity();
                    body.angularVelocity = body.linearVelocity * 10f;
                }
                else if (Vector3.Distance(bug.transform.position, leftHand.position) < 0.7f)
                {
                    body.linearVelocity = GorillaLocomotion.GTPlayer.Instance.leftHand.velocityTracker.GetAverageVelocity();
                    body.angularVelocity = body.linearVelocity * 10f;
                }
            }

            if ((bugPhysObj.transform.position - bug.transform.position).sqrMagnitude > 0.0001f)
            {
                bug.transform.position = bugPhysObj.transform.position;
                bug.transform.rotation = bugPhysObj.transform.rotation;
            }
        }

        public static void BouncyBugShot()
        {
            if (bugPhysObj == null)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>BUG</color><color=grey>]</color> Enable Bug Physics first.");
                return;
            }
            SphereCollider collider = bugPhysObj.GetComponent<SphereCollider>();
            collider.material.bounciness = 0.7f;
            collider.material.bounceCombine = PhysicsMaterialCombine.Maximum;
            collider.material.dynamicFriction = 0f;
            NotificationManager.SendNotification("<color=grey>[</color><color=green>BUG</color><color=grey>]</color> Bug is now bouncy.");
        }

        public static void Enable_BecomeBug()
        {
            if (!GetBugControl()) return;
            bugBecomeActive = true;
            VRRig.LocalRig.enabled = false;
            VRRig.LocalRig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position - Vector3.up * 99999f;
            NotificationManager.SendNotification("<color=grey>[</color><color=green>BUG</color><color=grey>]</color> You are the bug.");
        }

        public static void Disable_BecomeBug()
        {
            bugBecomeActive = false;
            cachedNearestBug = null;
            Movement.EnableRig();
        }

        private static void BugBecomeTick()
        {
            VRRig.LocalRig.enabled = false;
            VRRig.LocalRig.transform.position = GorillaTagger.Instance.bodyCollider.transform.position - Vector3.up * 99999f;

            ThrowableBug bug = GetNearestBug();
            if (bug == null) return;

            if (!bug.IsMyItem() && Time.time >= nextBugOwnershipTime)
            {
                nextBugOwnershipTime = Time.time + 0.5f;
                bug.WorldShareableRequestOwnership();
            }

            bug.transform.position = GorillaLocomotion.GTPlayer.Instance.headCollider.transform.position;
            bug.transform.rotation = GorillaLocomotion.GTPlayer.Instance.headCollider.transform.rotation;
        }

        public static void FreezeTheBug()
        {
            ThrowableBug bug = GetNearestBug();
            if (bug == null)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>BUG</color><color=grey>]</color> No throwable bugs in this map.");
                return;
            }
            GetBugControl();
            bug.bugRotationalVelocity = Quaternion.identity;
            bug.targetVelocity = Vector3.zero;
            bug.thrownVeloicity = Vector3.zero;
            bug.thrownYVelocity = 0f;
            if (bug.reliableState != null)
            {
                bug.reliableState.travelingDirection = Vector3.zero;
            }
            NotificationManager.SendNotification("<color=grey>[</color><color=green>BUG</color><color=grey>]</color> Bug frozen in place.");
        }

        public static void BugPhysToggle()
        {
            if (!bugPhysActive) return;
            if (!NetworkSystem.Instance.InRoom) return;
            BugPhysTick();
        }

        public static void BugBecomeToggle()
        {
            if (!bugBecomeActive) return;
            if (!NetworkSystem.Instance.InRoom) return;
            BugBecomeTick();
        }

        public static void BugFollowMe()
        {
            ThrowableBug bug = GetNearestBug();
            if (bug == null)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>BUG</color><color=grey>]</color> No throwable bugs in this map.");
                return;
            }
            GetBugControl();
            bug.followingRig = GorillaTagger.Instance.myVRRig.GetComponent<VRRig>();
            NotificationManager.SendNotification("<color=grey>[</color><color=green>BUG</color><color=grey>]</color> Bug is now following you.");
        }

        private static float lucyOriginalCatch = -1f;
        private static bool lucyPhysActive;
        private static GameObject lucyPhysObj;
        private static bool lucyPhysGrabbing;
        private static HalloweenGhostChaser lucyPhysGhost;
        private static HalloweenGhostChaser GetNearestGhost()
        {
            HalloweenGhostChaser[] ghosts = UnityEngine.Object.FindObjectsByType<HalloweenGhostChaser>(FindObjectsSortMode.None);
            HalloweenGhostChaser best = null;
            float bestDist = float.MaxValue;
            Vector3 myPos = GorillaTagger.Instance.offlineVRRig.transform.position;
            foreach (HalloweenGhostChaser ghost in ghosts)
            {
                if (ghost == null) continue;
                float dist = Vector3.Distance(ghost.transform.position, myPos);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = ghost;
                }
            }
            return best;
        }

        public static void Enable_LucyPhysics()
        {
            HalloweenGhostChaser ghost = GetNearestGhost();
            if (ghost == null)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>LUCY</color><color=grey>]</color> No Lucy in this map.");
                return;
            }
            ghost.GetView.RequestOwnership();
            lucyPhysGhost = ghost;
            if (lucyOriginalCatch < 0f)
                lucyOriginalCatch = ghost.catchDistance;
            ghost.Allowed(true);
            ghost.currentState = HalloweenGhostChaser.ChaseState.Chasing;
            ghost.currentSpeed = 0f;
            ghost.velocityStep = 0f;
            ghost.catchDistance = 0f;
            ghost.ResetPath();
            if (ghost.ghostBody != null)
                ghost.ghostBody.SetActive(true);
            lucyPhysActive = true;
            NotificationManager.SendNotification("<color=grey>[</color><color=green>LUCY</color><color=grey>]</color> Lucy physics on - grab her with your grips.");
        }

        public static void Disable_LucyPhysics()
        {
            lucyPhysActive = false;
            lucyPhysGrabbing = false;
            if (lucyPhysObj != null)
            {
                UnityEngine.Object.Destroy(lucyPhysObj);
                lucyPhysObj = null;
            }
            HalloweenGhostChaser ghost = lucyPhysGhost;
            lucyPhysGhost = null;
            if (ghost != null)
            {
                ghost.Allowed(true);
                if (lucyOriginalCatch >= 0f)
                {
                    ghost.catchDistance = lucyOriginalCatch;
                    lucyOriginalCatch = -1f;
                }
                ghost.currentState = HalloweenGhostChaser.ChaseState.Dormant;
                ghost.nextTimeToChasePlayer = Time.time;
                ghost.ResetPath();
            }
        }

        public static void LucyPhysToggle()
        {
            if (!lucyPhysActive) return;
            if (!NetworkSystem.Instance.InRoom) return;

            HalloweenGhostChaser ghost = lucyPhysGhost;
            if (ghost == null) return;
            ghost.currentSpeed = 0f;

            if (lucyPhysObj == null)
            {
                lucyPhysObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                lucyPhysObj.name = "lucyphys";
                lucyPhysObj.AddComponent<Rigidbody>();
                lucyPhysObj.layer = 3;
                lucyPhysObj.transform.localScale = new Vector3(1.5f, 1.5f, 1.5f);
                lucyPhysObj.transform.position = ghost.transform.position;
                lucyPhysObj.GetComponent<Renderer>().material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.7f, 0.9f, 1f, 1f) };
            }

            Transform rightHand = GorillaTagger.Instance.offlineVRRig.rightHandTransform;
            Transform leftHand = GorillaTagger.Instance.offlineVRRig.leftHandTransform;
            Rigidbody body = lucyPhysObj.GetComponent<Rigidbody>();

            if (Vector3.Distance(ghost.transform.position, rightHand.position) < 1.5f && rightGrab)
            {
                lucyPhysGrabbing = true;
                lucyPhysObj.transform.SetPositionAndRotation(rightHand.position, rightHand.rotation);
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            else if (Vector3.Distance(ghost.transform.position, leftHand.position) < 1.5f && leftGrab)
            {
                lucyPhysGrabbing = true;
                lucyPhysObj.transform.SetPositionAndRotation(leftHand.position, leftHand.rotation);
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            else if (lucyPhysGrabbing)
            {
                lucyPhysGrabbing = false;
                if (Vector3.Distance(ghost.transform.position, rightHand.position) < 1.5f)
                {
                    body.linearVelocity = GorillaLocomotion.GTPlayer.Instance.rightHand.velocityTracker.GetAverageVelocity();
                    body.angularVelocity = body.linearVelocity * 5f;
                }
                else if (Vector3.Distance(ghost.transform.position, leftHand.position) < 1.5f)
                {
                    body.linearVelocity = GorillaLocomotion.GTPlayer.Instance.leftHand.velocityTracker.GetAverageVelocity();
                    body.angularVelocity = body.linearVelocity * 5f;
                }
            }

            ghost.transform.position = lucyPhysObj.transform.position;
        }

        public static void BouncyLucy()
        {
            if (lucyPhysObj == null)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>LUCY</color><color=grey>]</color> Enable Lucy Physics first.");
                return;
            }
            SphereCollider collider = lucyPhysObj.GetComponent<SphereCollider>();
            collider.material.bounciness = 0.7f;
            collider.material.bounceCombine = PhysicsMaterialCombine.Maximum;
            collider.material.dynamicFriction = 0f;
            NotificationManager.SendNotification("<color=grey>[</color><color=green>LUCY</color><color=grey>]</color> Lucy is now bouncy.");
        }

        public static void LucyFollowMe()
        {
            HalloweenGhostChaser ghost = GetNearestGhost();
            if (ghost == null)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>LUCY</color><color=grey>]</color> No Lucy in this map.");
                return;
            }
            ghost.GetView.RequestOwnership();
            if (lucyOriginalCatch < 0f)
                lucyOriginalCatch = ghost.catchDistance;
            ghost.Allowed(true);
            ghost.followTarget = GorillaLocomotion.GTPlayer.Instance.headCollider.transform;
            ghost.targetPlayer = NetworkSystem.Instance.LocalPlayer;
            ghost.currentState = HalloweenGhostChaser.ChaseState.Chasing;
            ghost.currentSpeed = 3f;
            ghost.velocityStep = 0f;
            ghost.catchDistance = 0f;
            ghost.ResetPath();
            NotificationManager.SendNotification("<color=grey>[</color><color=green>LUCY</color><color=grey>]</color> Lucy is following you.");
        }

        private static bool spinCosmeticsActive;
        private static HarmonyLib.Harmony spinCosmeticsHarmony;
        private static readonly System.Collections.Generic.List<SpinParametricAnimation> spinCosmeticsAdded = new System.Collections.Generic.List<SpinParametricAnimation>();

        public static void Enable_SpinCosmetics()
        {
            if (spinCosmeticsActive) return;

            spinCosmeticsHarmony = new HarmonyLib.Harmony("iiReborn.SpinCosmetics");
            var original = HarmonyLib.AccessTools.Method(typeof(GorillaNetworking.CosmeticItemRegistry), "InitializeCosmetic");
            var postfix = new HarmonyLib.HarmonyMethod(typeof(Overpowered).GetMethod(nameof(Postfix_SpinCosmetics), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static));
            if (original != null && postfix != null)
            {
                spinCosmeticsHarmony.Patch(original, null, postfix);
            }

            spinCosmeticsActive = true;

            if (GorillaTagger.Instance != null && GorillaTagger.Instance.myVRRig != null)
            {
                GorillaTagger.Instance.myVRRig.GetComponent<VRRig>().RefreshCosmetics();
            }

            NotificationManager.SendNotification("<color=grey>[</color><color=green>SPIN</color><color=grey>]</color> All enabled cosmetics now spinning.");
        }

        public static void Disable_SpinCosmetics()
        {
            if (!spinCosmeticsActive) return;

            try
            {
                spinCosmeticsHarmony?.UnpatchSelf();
            }
            catch { }
            spinCosmeticsHarmony = null;

            foreach (SpinParametricAnimation spin in spinCosmeticsAdded)
            {
                if (spin != null) UnityEngine.Object.Destroy(spin);
            }
            spinCosmeticsAdded.Clear();
            spinCosmeticsActive = false;

            if (GorillaTagger.Instance != null && GorillaTagger.Instance.myVRRig != null)
            {
                GorillaTagger.Instance.myVRRig.GetComponent<VRRig>().RefreshCosmetics();
            }

            NotificationManager.SendNotification("<color=grey>[</color><color=grey>SPIN</color><color=grey>]</color> Cosmetics restored.");
        }

        private static void Postfix_SpinCosmetics(GorillaNetworking.CosmeticItemRegistry __instance, GameObject cosmeticGObj)
        {
            if (!spinCosmeticsActive) return;
            if (__instance == null || __instance.Rig == null || cosmeticGObj == null) return;
            if (GorillaTagger.Instance == null || GorillaTagger.Instance.myVRRig == null) return;
            if (__instance.Rig != GorillaTagger.Instance.myVRRig.GetComponent<VRRig>()) return;
            if (cosmeticGObj.GetComponent<SpinParametricAnimation>() != null) return;

            SpinParametricAnimation spin = cosmeticGObj.AddComponent<SpinParametricAnimation>();
            spin.axis = Vector3.up;
            spin.WorldSpaceRotation = false;
            spin.revolutionsPerSecond = 0.5f;
            spin.timeCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            spinCosmeticsAdded.Add(spin);
        }

        public static void NotifyState(string tag, bool on) =>
            NotificationManager.SendNotification($"<color=grey>[</color><color={(on ? "green" : "red")}>{tag}</color><color=grey>]</color> {(on ? "enabled" : "disabled")}.");

        private static void NotifyNoRoom() =>
            NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not in a room.");

        private static bool FloodReady() =>
            PhotonNetwork.InRoom && NetworkSystem.Instance != null;

        private static NetPlayer SafeRigPlayer(VRRig rig)
        {
            try { return rig != null ? rig.GetPlayer() : null; }
            catch { return null; }
        }

        private const int PlayerEffectTrackerBudget = 400;
        private const int TotalEventBudget = 800;
        private static readonly Dictionary<string, KeyValuePair<float, int>> governorCounters = new Dictionary<string, KeyValuePair<float, int>>();

        private static bool GovernorGate(string key, int budget)
        {
            float now = Time.time;
            if (!governorCounters.TryGetValue(key, out KeyValuePair<float, int> counter) || now - counter.Key >= 1f)
            {
                governorCounters[key] = new KeyValuePair<float, int>(now, 1);
                return true;
            }
            if (counter.Value >= budget)
                return false;
            governorCounters[key] = new KeyValuePair<float, int>(counter.Key, counter.Value + 1);
            return true;
        }

        private static float rpcProtectThrottleDelay;

        private static void RPCProtectionThrottled()
        {
            if (Time.time < rpcProtectThrottleDelay) return;
            rpcProtectThrottleDelay = Time.time + 1f;
            RPCProtection();
        }

        private static bool crittersRepeatActive;
        private static float crashGunDelay;

        public static void CrittersFreeze()
        {
            if (!NetworkSystem.Instance.InRoom || crittersRepeatActive) return;
            crittersRepeatActive = true;
            CoroutineManager.instance.StartCoroutine(CrittersFreezeRoutine());
        }

        private static IEnumerator CrittersFreezeRoutine()
        {
            int lastFrozenActor = -1;
            for (int attempt = 0; attempt < 40 && crittersRepeatActive; attempt++)
            {
                if (!PhotonNetwork.InRoom) break;
                CrittersManager instance = CrittersManager.instance;
                if (instance != null && instance.guard != null && instance.guard.currentOwner != null && !instance.LocalAuthority() && !instance.guard.currentOwner.IsLocal && instance.guard.currentOwner.ActorNumber != lastFrozenActor)
                {
                    if (TryFreezeCrittersAuthority(false))
                    {
                        lastFrozenActor = instance.guard.currentOwner.ActorNumber;
                        yield return new WaitForSeconds(2.5f);
                        continue;
                    }
                }
                yield return new WaitForSeconds(0.5f);
            }
            crittersRepeatActive = false;
        }

        public static void CrashLobby()
        {
            if (!NetworkSystem.Instance.InRoom || !NetworkSystem.Instance.IsMasterClient) return;
            CrittersManager instance = CrittersManager.instance;
            if (instance == null || instance.guard == null) return;
            CrittersActor crittersActor = null;
            float num = float.MaxValue;
            CrittersActor[] allType = GetAllType<CrittersActor>();
            foreach (CrittersActor crittersActor2 in allType)
            {
                if ((bool)crittersActor2 && crittersActor2.crittersActorType != CrittersActor.CrittersActorType.Grabber && crittersActor2.parentActorId == -1)
                {
                    float num2 = Vector3.Distance(crittersActor2.transform.position, VRRig.LocalRig.transform.position);
                    if (num2 < num)
                    {
                        num = num2;
                        crittersActor = crittersActor2;
                    }
                }
            }
            if (crittersActor == null) return;
            FireCrashLobby(instance, crittersActor.actorId);
            RPCProtection();
            CoroutineManager.instance.StartCoroutine(CrashLobbyRoutine(crittersActor.actorId));
        }

        private static int FireCrashLobby(CrittersManager manager, int actorId)
        {
            int num = 0;
            AntiCrashCritterCore.BeginLocalTransfer();
            try
            {
                foreach (VRRig activeRig in VRRigCache.ActiveRigs)
                {
                    if ((bool)activeRig && !activeRig.IsLocal())
                    {
                        NetPlayer playerFromVRRig = GetPlayerFromVRRig(activeRig);
                        if (playerFromVRRig != null && !playerFromVRRig.IsLocal)
                        {
                            manager.guard.TransferOwnership(playerFromVRRig);
                            manager.SendRPC("RemoteCrittersActorGrabbedby", playerFromVRRig, actorId, actorId, Quaternion.identity, Vector3.zero, false);
                            manager.SendRPC("RemoteCritterActorReleased", playerFromVRRig, actorId, false, Quaternion.identity, Vector3.zero, Vector3.zero, Vector3.zero);
                            num++;
                        }
                    }
                }
            }
            finally
            {
                AntiCrashCritterCore.EndLocalTransfer();
            }
            return num;
        }

        private static IEnumerator CrashLobbyRoutine(int actorId)
        {
            yield return new WaitForSeconds(0.35f);
            if (PhotonNetwork.InRoom && NetworkSystem.Instance.IsMasterClient)
            {
                CrittersManager manager = CrittersManager.instance;
                if (manager != null && manager.guard != null)
                {
                    FireCrashLobby(manager, actorId);
                    RPCProtection();
                }
            }
        }

        public static void CrashGun()
        {
            if (GetGunInput(false))
            {
                var (hit, _) = RenderGun();
                if (gunLocked && lockTarget != null && Time.time > crashGunDelay)
                {
                    crashGunDelay = Time.time + 0.4f;
                    TryCrashTarget(lockTarget);
                }
                if (GetGunInput(true))
                {
                    VRRig rigFromHit = GetRigFromHit(hit);
                    if ((bool)rigFromHit && !rigFromHit.IsLocal() && rigFromHit != lockTarget)
                    {
                        gunLocked = true;
                        lockTarget = rigFromHit;
                    }
                }
            }
            else if (gunLocked)
                gunLocked = false;
        }

        private static void TryCrashTarget(VRRig target)
        {
            if (!NetworkSystem.Instance.IsMasterClient) return;
            CrittersManager instance = CrittersManager.instance;
            if (instance == null || instance.guard == null) return;
            NetPlayer playerFromVRRig = GetPlayerFromVRRig(target);
            if (playerFromVRRig == null || playerFromVRRig.IsLocal) return;
            CrittersActor crittersActor = null;
            float num = float.MaxValue;
            CrittersActor[] allType = GetAllType<CrittersActor>();
            foreach (CrittersActor crittersActor2 in allType)
            {
                if ((bool)crittersActor2 && crittersActor2.crittersActorType != CrittersActor.CrittersActorType.Grabber && crittersActor2.parentActorId == -1)
                {
                    float num2 = Vector3.Distance(crittersActor2.transform.position, target.transform.position);
                    if (num2 < num)
                    {
                        num = num2;
                        crittersActor = crittersActor2;
                    }
                }
            }
            if (crittersActor == null) return;
            AntiCrashCritterCore.BeginLocalTransfer();
            try
            {
                instance.guard.TransferOwnership(playerFromVRRig);
            }
            finally
            {
                AntiCrashCritterCore.EndLocalTransfer();
            }
            instance.SendRPC("RemoteCrittersActorGrabbedby", playerFromVRRig, crittersActor.actorId, crittersActor.actorId, Quaternion.identity, Vector3.zero, false);
            instance.SendRPC("RemoteCritterActorReleased", playerFromVRRig, crittersActor.actorId, false, Quaternion.identity, Vector3.zero, Vector3.zero, Vector3.zero);
            RPCProtection();
        }

        private static bool TryFreezeCrittersAuthority(bool notify)
        {
            CrittersManager instance = CrittersManager.instance;
            if (instance == null || instance.guard == null || instance.guard.currentOwner == null) return false;
            if (instance.LocalAuthority() || instance.guard.currentOwner.IsLocal) return false;
            CrittersActor crittersActor = null;
            CrittersActor crittersActor2 = null;
            float num = float.MaxValue;
            CrittersActor[] allType = GetAllType<CrittersActor>();
            foreach (CrittersActor crittersActor3 in allType)
            {
                if (!crittersActor3 || crittersActor3.crittersActorType == CrittersActor.CrittersActorType.Grabber || crittersActor3.parentActorId != -1) continue;
                foreach (CrittersActor crittersActor4 in allType)
                {
                    if (crittersActor4 != crittersActor3 && (bool)crittersActor4 && crittersActor4.crittersActorType != CrittersActor.CrittersActorType.Grabber && crittersActor4.parentActorId == -1)
                    {
                        float num2 = Vector3.Distance(crittersActor3.transform.position, crittersActor4.transform.position);
                        if (num2 < num)
                        {
                            num = num2;
                            crittersActor = crittersActor3;
                            crittersActor2 = crittersActor4;
                        }
                    }
                }
            }
            if (crittersActor == null || crittersActor2 == null || num > instance.maxGrabDistance) return false;
            NetPlayer currentOwner = instance.guard.currentOwner;
            instance.SendRPC("RemoteCrittersActorGrabbedby", currentOwner, crittersActor.actorId, crittersActor2.actorId, Quaternion.identity, Vector3.zero, false);
            instance.SendRPC("RemoteCrittersActorGrabbedby", currentOwner, crittersActor2.actorId, crittersActor.actorId, Quaternion.identity, Vector3.zero, false);
            instance.SendRPC("RemoteCritterActorReleased", currentOwner, crittersActor.actorId, false, Quaternion.identity, Vector3.zero, Vector3.zero, Vector3.zero);
            RPCProtection();
            return true;
        }

        private static bool crashOnJoinEnabled;
        private static void OnPlayerJoinedRoomCrash(NetPlayer player)
        {
            if (!crashOnJoinEnabled || !NetworkSystem.Instance.IsMasterClient || player == null) return;
            if (!NetworkSystem.Instance.InRoom) return;
            GameEntityManager gameEntityManager = GameEntityManager.GetManagerForZone(GTZone.customMaps);
            if (gameEntityManager == null || !gameEntityManager.IsZoneActive()) return;
            if (gameEntityManager.zoneStateData.state != GameEntityManager.ZoneState.WaitingForState) return;
            int totalBytes = 20000;
            int packets = (int)Math.Ceiling((double)totalBytes / 512.0);
            Player photonPlayer = player.GetPlayerRef();
            if (photonPlayer == null) return;
            for (int i = 0; i < packets; i++)
            {
                int numBytes = Math.Min(512, totalBytes - (i * 512));
                byte[] packet = new byte[numBytes];
                for (int j = 0; j < numBytes; j++) packet[j] = (byte)(j % 256);
                gameEntityManager.photonView.RPC("SendTableDataRPC", photonPlayer, i, totalBytes, packet);
            }
        }

        public static void Enable_CrashOnJoin()
        {
            if (crashOnJoinEnabled) return;
            crashOnJoinEnabled = true;
            RoomSystem.PlayerJoinedEvent += new Action<NetPlayer>(OnPlayerJoinedRoomCrash);
            NotificationManager.SendNotification("<color=grey>[</color><color=green>CRASH ON JOIN</color><color=grey>]</color> Enabled. Crashes players joining your room.");
        }

        public static void Disable_CrashOnJoin()
        {
            if (!crashOnJoinEnabled) return;
            crashOnJoinEnabled = false;
            RoomSystem.PlayerJoinedEvent -= new Action<NetPlayer>(OnPlayerJoinedRoomCrash);
            NotificationManager.SendNotification("<color=grey>[</color><color=grey>CRASH ON JOIN</color><color=grey>]</color> Disabled.");
        }

        private static float monkeBlocksCrashGunDelay;
        public static void MonkeBlocksCrashGun()
        {
            if (GetGunInput(false))
            {
                var GunData = RenderGun();
                RaycastHit Ray = GunData.Ray;
                if (GetGunInput(true) && Time.time > monkeBlocksCrashGunDelay)
                {
                    VRRig gunTarget = iiMenu.Utilities.RigUtilities.GetRigFromHit(Ray);
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        monkeBlocksCrashGunDelay = Time.time + 0.1f;
                        if (PhotonNetwork.IsMasterClient)
                        {
                            BuilderTableNetworking tableNetworking = GetBuilderTableNetworking();
                            if (tableNetworking != null)
                            {
                                BuilderTable table = tableNetworking.GetTable();
                                if (table != null && table.IsInBuilderZone())
                                {
                                    PhotonView pv = tableNetworking.photonView;
                                    if (pv != null)
                                    {
                                        NetPlayer targetPlayer = GetPlayerFromVRRig(gunTarget);
                                        if (targetPlayer != null && !targetPlayer.IsLocal)
                                        {
                                            Player photonPlayer = targetPlayer.GetPlayerRef();
                                            if (photonPlayer != null)
                                            {
                                                byte[] oversizedData = new byte[2000];
                                                for (int i = 0; i < oversizedData.Length; i++) oversizedData[i] = (byte)(i % 256);
                                                pv.RPC("SendTableDataRPC", photonPlayer, 1000, oversizedData);
                                                NotificationManager.SendNotification("<color=grey>[</color><color=green>MONKE BLOCKS CRASH</color><color=grey>]</color> Sent crash payload to target.");
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        else
                        {
                            NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
                        }
                    }
                }
            }
        }

        public static void MonkeBlocksCrashAll()
        {
            if (!PhotonNetwork.IsMasterClient)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> You are not master client.");
                return;
            }
            BuilderTableNetworking tableNetworking = GetBuilderTableNetworking();
            if (tableNetworking == null)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> No builder table found.");
                return;
            }
            BuilderTable table = tableNetworking.GetTable();
            if (table == null || !table.IsInBuilderZone())
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>ERROR</color><color=grey>]</color> Not in builder zone.");
                return;
            }
            PhotonView pv = tableNetworking.photonView;
            if (pv == null) return;
            byte[] oversizedData = new byte[2000];
            for (int i = 0; i < oversizedData.Length; i++) oversizedData[i] = (byte)(i % 256);
            foreach (VRRig rig in VRRigCache.ActiveRigs)
            {
                if ((bool)rig && !rig.IsLocal())
                {
                    NetPlayer player = GetPlayerFromVRRig(rig);
                    if (player != null && !player.IsLocal)
                    {
                        Player photonPlayer = player.GetPlayerRef();
                        if (photonPlayer != null)
                        {
                            pv.RPC("SendTableDataRPC", photonPlayer, 1000, oversizedData);
                        }
                    }
                }
            }
            NotificationManager.SendNotification("<color=grey>[</color><color=green>MONKE BLOCKS CRASH</color><color=grey>]</color> Sent crash payloads to all players.");
        }

        private static BuilderTableNetworking GetBuilderTableNetworking()
        {
            BuilderTable[] tables = UnityEngine.Object.FindObjectsByType<BuilderTable>(FindObjectsSortMode.None);
            if (tables == null || tables.Length == 0) return null;
            foreach (BuilderTable table in tables)
            {
                if (table != null)
                {
                    BuilderTableNetworking networking = table.GetComponent<BuilderTableNetworking>();
                    if (networking != null) return networking;
                }
            }
            return null;
        }
    }
}
