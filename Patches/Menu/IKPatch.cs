using HarmonyLib;
using iiMenu.Managers;
using iiMenu.Menu;
using iiMenu.Utilities;
using UnityEngine;

namespace iiMenu.Patches.Menu
{
    public class IKPatch
    {
        public static readonly Vector3 DefaultLeftElbowDir = Vector3.zero;
        public static readonly Vector3 DefaultRightElbowDir = Vector3.zero;

        public static bool HasFrozenHands;
        public static Vector3 FrozenLeftHandWorldPos;
        public static Quaternion FrozenLeftHandWorldRot = Quaternion.identity;
        public static Vector3 FrozenRightHandWorldPos;
        public static Quaternion FrozenRightHandWorldRot = Quaternion.identity;
        public static Vector3 FrozenLeftHandLocalPos;
        public static Vector3 FrozenRightHandLocalPos;
        public static Vector3 FrozenLeftHandRigLocalPos;
        public static Quaternion FrozenLeftHandRigLocalRot = Quaternion.identity;
        public static Vector3 FrozenRightHandRigLocalPos;
        public static Quaternion FrozenRightHandRigLocalRot = Quaternion.identity;

        [HarmonyPatch(typeof(GorillaIK), nameof(GorillaIK.GetShoulderLocalTargetPos_Left))]
        public class LeftTargetPatch
        {
            public static bool Prefix(GorillaIK __instance, bool updatedIK, ref Vector3 __result)
            {
                if (__instance == null) return true;
                VRRig rig = __instance.myRig ?? __instance.GetComponent<VRRig>();
                if (rig == null) return true;
                if (rig == VRRig.LocalRig && (!VRRig.LocalRig.enabled || Main.ghostException) && !Mods.Fun.faceInWallApplied)
                {
                    if (HasFrozenHands)
                    {
                        Vector3 worldPos = (FrozenLeftHandRigLocalPos != Vector3.zero
                            ? VRRig.LocalRig.transform.TransformPoint(FrozenLeftHandRigLocalPos)
                            : FrozenLeftHandWorldPos) + __instance.renderDisplacement;
                        if ((__instance.projectedBodyRotation != null) & updatedIK)
                        {
                            __result = __instance.projectedLeftShoulderPosition.InverseTransformPoint(worldPos);
                        }
                        else if (__instance.leftUpperArm != null && __instance.leftUpperArm.parent != null)
                        {
                            __result = __instance.leftUpperArm.parent.InverseTransformPoint(worldPos);
                        }
                        else
                        {
                            __result = FrozenLeftHandLocalPos;
                        }
                        return false;
                    }
                }
                else if (Main.GhostRig != null && rig == Main.GhostRig)
                {
                    (Vector3 pos, Quaternion rot, _, _, _) = ControllerUtilities.GetTrueLeftHand();
                    float s = VRRig.LocalRig != null ? VRRig.LocalRig.scaleFactor : 1f;
                    Vector3 targetPos = Main.GhostRig.leftHand != null ? pos + (rot * Quaternion.Euler(Main.GhostRig.leftHand.trackingRotationOffset)) * Main.GhostRig.leftHand.trackingPositionOffset * s : pos;
                    Vector3 worldPos = targetPos + __instance.renderDisplacement;
                    if ((__instance.projectedBodyRotation != null) & updatedIK)
                    {
                        __result = __instance.projectedLeftShoulderPosition.InverseTransformPoint(worldPos);
                    }
                    else if (__instance.leftUpperArm != null && __instance.leftUpperArm.parent != null)
                    {
                        __result = __instance.leftUpperArm.parent.InverseTransformPoint(worldPos);
                    }
                    else
                    {
                        __result = pos;
                    }
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(GorillaIK), nameof(GorillaIK.GetShoulderLocalTargetPos_Right))]
        public class RightTargetPatch
        {
            public static bool Prefix(GorillaIK __instance, bool updatedIK, ref Vector3 __result)
            {
                if (__instance == null) return true;
                VRRig rig = __instance.myRig ?? __instance.GetComponent<VRRig>();
                if (rig == null) return true;
                if (rig == VRRig.LocalRig && (!VRRig.LocalRig.enabled || Main.ghostException) && !Mods.Fun.faceInWallApplied)
                {
                    if (HasFrozenHands)
                    {
                        Vector3 worldPos = (FrozenRightHandRigLocalPos != Vector3.zero
                            ? VRRig.LocalRig.transform.TransformPoint(FrozenRightHandRigLocalPos)
                            : FrozenRightHandWorldPos) + __instance.renderDisplacement;
                        if ((__instance.projectedBodyRotation != null) & updatedIK)
                        {
                            __result = __instance.projectedRightShoulderPosition.InverseTransformPoint(worldPos);
                        }
                        else if (__instance.rightUpperArm != null && __instance.rightUpperArm.parent != null)
                        {
                            __result = __instance.rightUpperArm.parent.InverseTransformPoint(worldPos);
                        }
                        else
                        {
                            __result = FrozenRightHandLocalPos;
                        }
                        return false;
                    }
                }
                else if (Main.GhostRig != null && rig == Main.GhostRig)
                {
                    (Vector3 pos, Quaternion rot, _, _, _) = ControllerUtilities.GetTrueRightHand();
                    float s = VRRig.LocalRig != null ? VRRig.LocalRig.scaleFactor : 1f;
                    Vector3 targetPos = Main.GhostRig.rightHand != null ? pos + (rot * Quaternion.Euler(Main.GhostRig.rightHand.trackingRotationOffset)) * Main.GhostRig.rightHand.trackingPositionOffset * s : pos;
                    Vector3 worldPos = targetPos + __instance.renderDisplacement;
                    if ((__instance.projectedBodyRotation != null) & updatedIK)
                    {
                        __result = __instance.projectedRightShoulderPosition.InverseTransformPoint(worldPos);
                    }
                    else if (__instance.rightUpperArm != null && __instance.rightUpperArm.parent != null)
                    {
                        __result = __instance.rightUpperArm.parent.InverseTransformPoint(worldPos);
                    }
                    else
                    {
                        __result = pos;
                    }
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(GorillaIK), nameof(GorillaIK.ResetIKData))]
        public class ResetIKDataPatch
        {
            public static void Postfix(GorillaIK __instance)
            {
                if (__instance == null) return;
                VRRig rig = __instance.myRig ?? __instance.GetComponent<VRRig>();
                if (rig == null) return;
                if ((rig == VRRig.LocalRig && (!VRRig.LocalRig.enabled || Main.ghostException)) || (Main.GhostRig != null && rig == Main.GhostRig))
                {
                    __instance.leftElbowDirection = DefaultLeftElbowDir;
                    __instance.lerpLeftElbowDirection = DefaultLeftElbowDir;
                    __instance.rightElbowDirection = DefaultRightElbowDir;
                    __instance.lerpRightElbowDirection = DefaultRightElbowDir;
                }
            }
        }

        [HarmonyPatch(typeof(GorillaIKMgr), nameof(GorillaIKMgr.LateUpdate))]
        public class LateUpdatePatch
        {
            public static void Prefix(GorillaIKMgr __instance)
            {
                if (VRRig.LocalRig != null)
                {
                    if (VRRig.LocalRig.enabled && !Main.ghostException)
                    {
                        Transform rigT = VRRig.LocalRig.transform;
                        if (VRRig.LocalRig.leftHandTransform != null && VRRig.LocalRig.leftHandTransform.localPosition.sqrMagnitude > 0.01f)
                        {
                            FrozenLeftHandWorldPos = VRRig.LocalRig.leftHandTransform.position;
                            FrozenLeftHandWorldRot = VRRig.LocalRig.leftHandTransform.rotation;
                            FrozenLeftHandLocalPos = VRRig.LocalRig.leftHandTransform.localPosition;
                            FrozenLeftHandRigLocalPos = rigT.InverseTransformPoint(FrozenLeftHandWorldPos);
                            FrozenLeftHandRigLocalRot = Quaternion.Inverse(rigT.rotation) * FrozenLeftHandWorldRot;
                            HasFrozenHands = true;
                        }
                        if (VRRig.LocalRig.rightHandTransform != null && VRRig.LocalRig.rightHandTransform.localPosition.sqrMagnitude > 0.01f)
                        {
                            FrozenRightHandWorldPos = VRRig.LocalRig.rightHandTransform.position;
                            FrozenRightHandWorldRot = VRRig.LocalRig.rightHandTransform.rotation;
                            FrozenRightHandLocalPos = VRRig.LocalRig.rightHandTransform.localPosition;
                            FrozenRightHandRigLocalPos = rigT.InverseTransformPoint(FrozenRightHandWorldPos);
                            FrozenRightHandRigLocalRot = Quaternion.Inverse(rigT.rotation) * FrozenRightHandWorldRot;
                            HasFrozenHands = true;
                        }
                    }
                    else
                    {
                        GorillaIK localIK = VRRig.LocalRig.GetComponent<GorillaIK>();
                        if (localIK != null)
                        {
                            if (localIK.leftElbowDirection == Vector3.zero)
                            {
                                localIK.leftElbowDirection = DefaultLeftElbowDir;
                                localIK.lerpLeftElbowDirection = DefaultLeftElbowDir;
                            }
                            if (localIK.rightElbowDirection == Vector3.zero)
                            {
                                localIK.rightElbowDirection = DefaultRightElbowDir;
                                localIK.lerpRightElbowDirection = DefaultRightElbowDir;
                            }
                        }
                    }
                }

                if (Main.GhostRig != null && Main.GhostRig.gameObject.activeSelf)
                {
                    GorillaIK ghostIK = Main.GhostRig.GetComponent<GorillaIK>();
                    if (ghostIK != null)
                    {
                        float s = VRRig.LocalRig != null ? VRRig.LocalRig.scaleFactor : 1f;
                        (Vector3 lPos, Quaternion lRot, _, _, _) = ControllerUtilities.GetTrueLeftHand();
                        (Vector3 rPos, Quaternion rRot, _, _, _) = ControllerUtilities.GetTrueRightHand();
                        Vector3 lTargetPos = Main.GhostRig.leftHand != null ? lPos + (lRot * Quaternion.Euler(Main.GhostRig.leftHand.trackingRotationOffset)) * Main.GhostRig.leftHand.trackingPositionOffset * s : lPos;
                        Vector3 rTargetPos = Main.GhostRig.rightHand != null ? rPos + (rRot * Quaternion.Euler(Main.GhostRig.rightHand.trackingRotationOffset)) * Main.GhostRig.rightHand.trackingPositionOffset * s : rPos;
                        ghostIK.OverrideTargetPos(true, lTargetPos);
                        ghostIK.OverrideTargetPos(false, rTargetPos);
                        ghostIK.leftElbowDirection = DefaultLeftElbowDir;
                        ghostIK.rightElbowDirection = DefaultRightElbowDir;
                        ghostIK.lerpLeftElbowDirection = DefaultLeftElbowDir;
                        ghostIK.lerpRightElbowDirection = DefaultRightElbowDir;
                    }
                }
            }

            public static void Postfix(GorillaIKMgr __instance)
            {
                if (VRRig.LocalRig != null && (!VRRig.LocalRig.enabled || Main.ghostException) && HasFrozenHands && EmoteManager.Kyle == null && !Mods.Fun.faceInWallApplied)
                {
                    Transform rigT = VRRig.LocalRig.transform;
                    if (VRRig.LocalRig.leftHandTransform != null)
                    {
                        VRRig.LocalRig.leftHandTransform.position = FrozenLeftHandRigLocalPos != Vector3.zero ? rigT.TransformPoint(FrozenLeftHandRigLocalPos) : FrozenLeftHandWorldPos;
                        VRRig.LocalRig.leftHandTransform.rotation = FrozenLeftHandRigLocalPos != Vector3.zero ? rigT.rotation * FrozenLeftHandRigLocalRot : FrozenLeftHandWorldRot;
                    }
                    if (VRRig.LocalRig.rightHandTransform != null)
                    {
                        VRRig.LocalRig.rightHandTransform.position = FrozenRightHandRigLocalPos != Vector3.zero ? rigT.TransformPoint(FrozenRightHandRigLocalPos) : FrozenRightHandWorldPos;
                        VRRig.LocalRig.rightHandTransform.rotation = FrozenRightHandRigLocalPos != Vector3.zero ? rigT.rotation * FrozenRightHandRigLocalRot : FrozenRightHandWorldRot;
                    }
                    if (VRRig.LocalRig.leftHand != null && VRRig.LocalRig.leftHand.rigTarget != null)
                    {
                        VRRig.LocalRig.leftHand.rigTarget.position = FrozenLeftHandRigLocalPos != Vector3.zero ? rigT.TransformPoint(FrozenLeftHandRigLocalPos) : FrozenLeftHandWorldPos;
                        VRRig.LocalRig.leftHand.rigTarget.rotation = FrozenLeftHandRigLocalPos != Vector3.zero ? rigT.rotation * FrozenLeftHandRigLocalRot : FrozenLeftHandWorldRot;
                    }
                    if (VRRig.LocalRig.rightHand != null && VRRig.LocalRig.rightHand.rigTarget != null)
                    {
                        VRRig.LocalRig.rightHand.rigTarget.position = FrozenRightHandRigLocalPos != Vector3.zero ? rigT.TransformPoint(FrozenRightHandRigLocalPos) : FrozenRightHandWorldPos;
                        VRRig.LocalRig.rightHand.rigTarget.rotation = FrozenRightHandRigLocalPos != Vector3.zero ? rigT.rotation * FrozenRightHandRigLocalRot : FrozenRightHandWorldRot;
                    }
                }

                if (Main.GhostRig != null && Main.GhostRig.gameObject.activeSelf)
                {
                    float s = VRRig.LocalRig != null ? VRRig.LocalRig.scaleFactor : 1f;
                    (Vector3 lPos, Quaternion lRot, _, _, _) = ControllerUtilities.GetTrueLeftHand();
                    (Vector3 rPos, Quaternion rRot, _, _, _) = ControllerUtilities.GetTrueRightHand();

                    Quaternion lTargetRot = Main.GhostRig.leftHand != null ? lRot * Quaternion.Euler(Main.GhostRig.leftHand.trackingRotationOffset) : lRot;
                    Vector3 lTargetPos = Main.GhostRig.leftHand != null ? lPos + lTargetRot * Main.GhostRig.leftHand.trackingPositionOffset * s : lPos;
                    Quaternion rTargetRot = Main.GhostRig.rightHand != null ? rRot * Quaternion.Euler(Main.GhostRig.rightHand.trackingRotationOffset) : rRot;
                    Vector3 rTargetPos = Main.GhostRig.rightHand != null ? rPos + rTargetRot * Main.GhostRig.rightHand.trackingPositionOffset * s : rPos;

                    if (Main.GhostRig.leftHandTransform != null)
                    {
                        Main.GhostRig.leftHandTransform.position = lTargetPos;
                        Main.GhostRig.leftHandTransform.rotation = lTargetRot;
                    }
                    if (Main.GhostRig.rightHandTransform != null)
                    {
                        Main.GhostRig.rightHandTransform.position = rTargetPos;
                        Main.GhostRig.rightHandTransform.rotation = rTargetRot;
                    }
                    if (Main.GhostRig.leftHand != null && Main.GhostRig.leftHand.rigTarget != null)
                    {
                        Main.GhostRig.leftHand.rigTarget.position = lTargetPos;
                        Main.GhostRig.leftHand.rigTarget.rotation = lTargetRot;
                    }
                    if (Main.GhostRig.rightHand != null && Main.GhostRig.rightHand.rigTarget != null)
                    {
                        Main.GhostRig.rightHand.rigTarget.position = rTargetPos;
                        Main.GhostRig.rightHand.rigTarget.rotation = rTargetRot;
                    }
                }
            }
        }
    }
}
