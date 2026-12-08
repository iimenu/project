using GorillaLocomotion;
using iiMenu.Managers;
using iiMenu.Menu;
using iiMenu.Utilities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace iiMenu.Mods
{
    public static class Bots
    {
        private enum Phase
        {
            Off,
            Countdown,
            Playing,
            Finished
        }

        private enum GaitKind
        {
            Alternating,
            Hop,
            Gallop
        }

        private class BotGait
        {
            public GaitKind Kind = GaitKind.Alternating;
            public float HandOffset = 0.5f;
            public float StrideScale = 1f;
            public float StanceWidth = 1f;
            public float ArmLift = 1f;
            public float Cadence = 1f;
            public float LeanScale = 1f;
            public float ScanRate = 1f;
            public int Seed;

            public static BotGait Create(Random rng)
            {
                BotGait gait = new BotGait { Seed = rng.Next() };
                double roll = rng.NextDouble();
                if (roll >= 0.75)
                {
                    gait.Kind = GaitKind.Gallop;
                    gait.HandOffset = Rand(rng, 0.22f, 0.32f);
                }
                else if (roll >= 0.5)
                {
                    gait.Kind = GaitKind.Hop;
                    gait.HandOffset = Rand(rng, 0f, 0.08f);
                }
                else
                {
                    gait.Kind = GaitKind.Alternating;
                    gait.HandOffset = Rand(rng, 0.44f, 0.54f);
                }

                gait.StrideScale = Rand(rng, 0.88f, 1.18f);
                gait.StanceWidth = Rand(rng, 0.88f, 1.2f);
                gait.ArmLift = Rand(rng, 0.85f, 1.3f);
                gait.Cadence = Rand(rng, 0.92f, 1.14f);
                gait.LeanScale = Rand(rng, 0.6f, 1.25f);
                gait.ScanRate = Rand(rng, 0.7f, 1.4f);
                return gait;
            }

            private static float Rand(Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);
        }

        private class BotMotion
        {
            public readonly Vector3[] HandTargets = new Vector3[2];
            public BotGait Gait = new BotGait();
            public Random Rng;
            public float Cycle;
            public float Timer;
            public float Lean;
            public float Bank;
            public float Bounce;
            public float HeightOffset;
            public float TorsoYaw;
            public float HeadYaw;
            public float HeadPitch;
            public float SwipeBlend;
            public float NextScan = 1.2f;
            public float ScanEnd = -1f;
            public float ScanYaw;
            public float ScanPitch;
            public bool Ready;
        }

        private class ArmRig
        {
            public int Shoulder;
            public int Upper;
            public int Forearm;
            public int Hand;
            public float SideSign;
            public float UpperLen;
            public float ForearmLen;
            public readonly List<int> FingerBones = new List<int>();
        }

        private struct AnimSample
        {
            public Vector3 Velocity;
            public float Ground;
            public bool Grounded;
            public bool Climbing;
            public Vector3 Wall;
            public float SinceJump;
            public float SinceLand;
            public Vector3? LookAt;
            public bool Focused;
            public Vector3? SwipeAt;
            public float TurnRate;
        }

        private class RigSource
        {
            public Transform Head;
            public SkinnedMeshRenderer Skin;
            public Transform[] Bones = new Transform[0];
            public MeshRenderer FaceRenderer;
            public MeshFilter FaceMesh;
            public Transform Face;
            public float Scale = 1f;

            public static RigSource Capture()
            {
                GorillaTagger tagger = GorillaTagger.Instance;
                if (tagger == null || tagger.mainCamera == null)
                    return null;

                VRRig rig = tagger.offlineVRRig;
                RigSource src = new RigSource { Head = tagger.mainCamera.transform };
                if (rig != null)
                {
                    src.Skin = rig.mainSkin;
                    if (src.Skin != null && src.Skin.sharedMesh != null && src.Skin.bones != null)
                        src.Bones = src.Skin.bones;

                    src.FaceRenderer = rig.faceSkin;
                    if (src.FaceRenderer != null)
                    {
                        src.Face = src.FaceRenderer.transform;
                        src.FaceMesh = src.FaceRenderer.GetComponent<MeshFilter>();
                    }
                }
                src.RefreshScale();
                return src;
            }

            public void RefreshScale() => Scale = GTPlayer.Instance != null ? Mathf.Max(0.05f, GTPlayer.Instance.scale) : 1f;
        }

        private class RigAnimator
        {
            public readonly int Bones;
            private readonly int headBone;
            private readonly int bodyBone;
            private readonly Vector3[] refPos;
            private readonly Quaternion[] refRot;
            private readonly Vector3[] bindPos;
            private readonly Quaternion[] bindRot;
            private readonly ArmRig[] arms;
            private readonly Vector3 faceRefPos;
            private readonly Quaternion faceRefRot;

            private RigAnimator(int bones, int headBone, int bodyBone, Vector3[] refPos, Quaternion[] refRot, Vector3[] bindPos, Quaternion[] bindRot, ArmRig[] arms, Vector3 faceRefPos, Quaternion faceRefRot)
            {
                Bones = bones;
                this.headBone = headBone;
                this.bodyBone = bodyBone;
                this.refPos = refPos;
                this.refRot = refRot;
                this.bindPos = bindPos;
                this.bindRot = bindRot;
                this.arms = arms;
                this.faceRefPos = faceRefPos;
                this.faceRefRot = faceRefRot;
            }

            public static RigAnimator Build(RigSource src)
            {
                if (src == null || src.Head == null || src.Skin == null || src.Skin.sharedMesh == null || src.Bones.Length == 0)
                    return null;

                Mesh mesh = src.Skin.sharedMesh;
                Matrix4x4[] bindposes = mesh.bindposes;
                int bones = src.Bones.Length;
                if (bindposes == null || bindposes.Length != bones)
                    return null;

                int bodyIdx = FindBone(src, "body");
                int headIdx = FindBone(src, "head");
                if (bodyIdx < 0 || headIdx < 0)
                    return null;

                Quaternion invHead = Quaternion.Inverse(YawOnly(src.Head.rotation));
                float scale = Mathf.Max(0.05f, src.Scale);
                Vector3[] rPos = new Vector3[bones];
                Quaternion[] rRot = new Quaternion[bones];
                Vector3[] bPos = new Vector3[bones];
                Quaternion[] bRot = new Quaternion[bones];

                for (int i = 0; i < bones; i++)
                {
                    Transform b = src.Bones[i];
                    rPos[i] = b != null ? invHead * (b.position - src.Head.position) / scale : Vector3.zero;
                    rRot[i] = b != null ? invHead * b.rotation : Quaternion.identity;

                    Matrix4x4 inv = bindposes[i].inverse;
                    bPos[i] = inv.GetColumn(3);
                    bRot[i] = inv.rotation;
                }

                float bodyHeadDist = Vector3.Distance(bPos[headIdx], bPos[bodyIdx]);
                float ratio = bodyHeadDist > 0.0001f ? Vector3.Distance(rPos[headIdx], rPos[bodyIdx]) / bodyHeadDist : 1f;
                Quaternion rotAlign = rRot[bodyIdx] * Quaternion.Inverse(bRot[bodyIdx]);
                Vector3[] alignedPos = new Vector3[bones];
                Quaternion[] alignedRot = new Quaternion[bones];
                for (int i = 0; i < bones; i++)
                {
                    alignedPos[i] = rPos[bodyIdx] + rotAlign * (bPos[i] - bPos[bodyIdx]) * ratio;
                    alignedRot[i] = rotAlign * bRot[i];
                }

                ArmRig[] chains = new ArmRig[2];
                for (int side = 0; side < 2; side++)
                {
                    string suffix = side == 0 ? "L" : "R";
                    ArmRig chain = new ArmRig
                    {
                        Shoulder = FindBone(src, $"shoulder.{suffix}"),
                        Upper = FindBone(src, $"upper_arm.{suffix}"),
                        Forearm = FindBone(src, $"forearm.{suffix}"),
                        Hand = FindBone(src, $"hand.{suffix}"),
                        SideSign = side == 0 ? -1f : 1f
                    };

                    if (chain.Upper < 0 || chain.Forearm < 0 || chain.Hand < 0)
                        return null;

                    string dotSuffix = $".{suffix}";
                    for (int k = 0; k < bones; k++)
                    {
                        Transform bone = src.Bones[k];
                        if (bone != null && k != chain.Shoulder && k != chain.Upper && k != chain.Forearm && (bone.name.Contains(dotSuffix + "_") || bone.name.EndsWith(dotSuffix, StringComparison.Ordinal)))
                            chain.FingerBones.Add(k);
                    }

                    chain.UpperLen = Vector3.Distance(alignedPos[chain.Forearm], alignedPos[chain.Upper]);
                    chain.ForearmLen = Vector3.Distance(alignedPos[chain.Hand], alignedPos[chain.Forearm]);
                    chains[side] = chain;
                }

                Vector3 faceP = src.Face != null ? invHead * (src.Face.position - src.Head.position) / scale : Vector3.zero;
                Quaternion faceR = src.Face != null ? invHead * src.Face.rotation : Quaternion.identity;
                return new RigAnimator(bones, headIdx, bodyIdx, rPos, rRot, alignedPos, alignedRot, chains, faceP, faceR);
            }

            private static Quaternion YawOnly(Quaternion q)
            {
                Vector3 fwd = q * Vector3.forward;
                fwd.y = 0f;
                return fwd.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(fwd) : Quaternion.identity;
            }

            private static int FindBone(RigSource src, string token)
            {
                for (int i = 0; i < src.Bones.Length; i++)
                    if (src.Bones[i] != null && src.Bones[i].name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                        return i;
                return -1;
            }

            public void Evaluate(BotMotion motion, AnimSample sample, float dt, Vector3[] outPos, Quaternion[] outRot, out Vector3 outFacePos, out Quaternion outFaceRot)
            {
                BotGait gait = motion.Gait ?? new BotGait();
                if (motion.Rng == null)
                    motion.Rng = new Random(gait.Seed);

                Vector3 flatVel = new Vector3(sample.Velocity.x, 0f, sample.Velocity.z);
                float speed = flatVel.magnitude;
                float ground = Mathf.Clamp(sample.Ground, 0.28f, 3f);
                motion.Timer += dt;

                float fwdReach = Mathf.Clamp(0.28f + 0.065f * speed, 0.3f, 0.7f) * gait.StrideScale;
                float backReach = -Mathf.Clamp(0.06f + 0.025f * speed, 0.06f, 0.22f) * gait.StrideScale;
                float liftArc = Mathf.Clamp(0.15f + 0.055f * speed, 0.16f, 0.46f) * gait.ArmLift;
                float width = (0.25f + 0.014f * speed) * gait.StanceWidth;
                bool doubleBeat = gait.Kind == GaitKind.Hop;

                float targetBank = Mathf.Clamp(-sample.TurnRate * 0.045f, -12f, 12f);
                float targetBounce = 0f;
                float targetLean = sample.Climbing
                    ? 8f
                    : (!sample.Grounded
                        ? Mathf.Lerp(15f, 3f, Mathf.InverseLerp(-4.5f, 4.5f, sample.Velocity.y)) * gait.LeanScale
                        : Mathf.Clamp(4f + 2f * speed, 4f, 17f) * gait.LeanScale);

                if (!sample.Grounded || sample.Climbing)
                    motion.Cycle += (sample.Climbing ? Mathf.Abs(sample.Velocity.y) / 0.85f + 0.25f : 1.4f) * dt;
                else
                {
                    float freq = speed * 0.48f / Mathf.Max(0.25f, fwdReach - backReach) * gait.Cadence;
                    motion.Cycle += (Mathf.Min(freq, 3.6f) + (speed < 0.45f ? 0.18f : 0f)) * dt;
                    targetBounce = 0.032f * Mathf.Clamp01(speed / 3f) * (0.5f - 0.5f * Mathf.Cos(motion.Cycle * Mathf.PI * (doubleBeat ? 2f : 4f)));
                }

                if (sample.SinceLand < 0.22f)
                    targetBounce -= 0.065f * (1f - sample.SinceLand / 0.22f);
                if (sample.SinceJump < 0.1f)
                    targetBounce -= 0.045f;

                if (!motion.Ready)
                {
                    motion.Lean = targetLean;
                    motion.Bank = targetBank;
                    motion.Bounce = targetBounce;
                }

                motion.Lean = Mathf.Lerp(motion.Lean, targetLean, Damp(8.5f, dt));
                motion.Bank = Mathf.Lerp(motion.Bank, targetBank, Damp(6.5f, dt));
                motion.Bounce = Mathf.Lerp(motion.Bounce, targetBounce, Damp(18f, dt));

                float targetYaw = 0f;
                float targetPitch = 4f;
                if (sample.LookAt.HasValue)
                {
                    Vector3 delta = sample.LookAt.Value - refPos[headBone];
                    targetYaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                    targetPitch = Mathf.Clamp(-Mathf.Atan2(delta.y, new Vector2(delta.x, delta.z).magnitude) * Mathf.Rad2Deg, -32f, 32f);
                }
                else if (sample.Climbing)
                    targetPitch = -32f;
                else if (speed > 0.45f)
                {
                    targetYaw = 0.55f * Mathf.Atan2(flatVel.x, flatVel.z) * Mathf.Rad2Deg;
                    targetPitch = 7f;
                }

                if (!sample.Focused && !sample.Climbing)
                {
                    if (motion.Timer >= motion.NextScan)
                    {
                        motion.ScanYaw = (motion.Rng.NextDouble() < 0.5 ? -1f : 1f) * (22f + (float)motion.Rng.NextDouble() * 46f);
                        motion.ScanPitch = -12f + (float)motion.Rng.NextDouble() * 22f;
                        motion.ScanEnd = motion.Timer + 0.4f + (float)motion.Rng.NextDouble() * 0.55f;
                        motion.NextScan = motion.Timer + (1.5f + (float)motion.Rng.NextDouble() * 2.4f) / Mathf.Max(0.25f, gait.ScanRate);
                    }
                    if (motion.Timer < motion.ScanEnd)
                    {
                        targetYaw = sample.LookAt.HasValue ? Mathf.Lerp(targetYaw, motion.ScanYaw, 0.5f) : motion.ScanYaw;
                        targetPitch = motion.ScanPitch;
                    }
                }
                else
                    motion.ScanEnd = -1f;

                targetYaw = Mathf.Clamp(Mathf.DeltaAngle(0f, targetYaw), -75f, 75f);
                float torsoYawTarget = Mathf.Clamp(targetYaw * 0.48f, -35f, 35f);
                float headYawTarget = Mathf.Clamp(targetYaw - torsoYawTarget, -40f, 40f);
                if (!motion.Ready)
                {
                    motion.TorsoYaw = torsoYawTarget;
                    motion.HeadYaw = headYawTarget;
                    motion.HeadPitch = targetPitch;
                }

                motion.TorsoYaw = Mathf.Lerp(motion.TorsoYaw, torsoYawTarget, Damp(5.5f, dt));
                motion.HeadYaw = Mathf.Lerp(motion.HeadYaw, headYawTarget, Damp(7.5f, dt));
                motion.HeadPitch = Mathf.Lerp(motion.HeadPitch, targetPitch, Damp(6.5f, dt));
                motion.SwipeBlend = Mathf.Lerp(motion.SwipeBlend, sample.SwipeAt.HasValue ? 1f : 0f, Damp(9f, dt));

                Quaternion torsoRot = Quaternion.AngleAxis(motion.TorsoYaw, Vector3.up) * Quaternion.AngleAxis(motion.Bank, Vector3.forward) * Quaternion.AngleAxis(motion.Lean, Vector3.right);
                float targetHeightOff = sample.Grounded && !sample.Climbing ? Mathf.Max(0f, 0.16f - ((torsoRot * refPos[bodyBone]).y + ground)) : 0f;
                motion.HeightOffset = motion.Ready ? Mathf.Lerp(motion.HeightOffset, targetHeightOff, Damp(6.5f, dt)) : targetHeightOff;
                Vector3 rootShift = Vector3.up * (motion.Bounce + motion.HeightOffset);

                for (int j = 0; j < Bones; j++)
                {
                    outPos[j] = torsoRot * refPos[j] + rootShift;
                    outRot[j] = torsoRot * refRot[j];
                }

                float headBob = 2.2f * Mathf.Clamp01(speed / 4f) * Mathf.Sin(motion.Cycle * Mathf.PI * (doubleBeat ? 2f : 4f));
                Quaternion headRot = Quaternion.AngleAxis(motion.TorsoYaw + motion.HeadYaw, Vector3.up) * Quaternion.AngleAxis(motion.HeadPitch + 0.18f * motion.Lean + headBob, Vector3.right);
                Vector3 headWorld = torsoRot * refPos[headBone] + rootShift;
                outPos[headBone] = headWorld;
                outRot[headBone] = headRot * refRot[headBone];
                outFacePos = headWorld + headRot * (faceRefPos - refPos[headBone]);
                outFaceRot = headRot * faceRefRot;

                Vector3 moveDir = speed > 0.45f ? flatVel / speed : Vector3.forward;
                Vector3 moveSide = Vector3.Cross(Vector3.up, moveDir);
                Vector3 wallDir = new Vector3(sample.Wall.x, 0f, sample.Wall.z);
                wallDir = wallDir.sqrMagnitude > 0.001f ? wallDir.normalized : Vector3.forward;
                Vector3 wallSide = Vector3.Cross(Vector3.up, wallDir);
                int swipeHand = !sample.SwipeAt.HasValue || sample.SwipeAt.Value.x >= 0f ? 1 : 0;

                for (int k = 0; k < 2; k++)
                {
                    ArmRig arm = arms[k];
                    float shift = k != 0 ? (sample.Climbing ? 0.5f : gait.HandOffset) : 0f;
                    float cyc = Mathf.Repeat(motion.Cycle + shift, 1f);
                    float smoothRate = 24f;
                    Vector3 target;

                    if (sample.Climbing)
                    {
                        float cy = cyc < 0.5f ? Mathf.Lerp(-0.24f, 0.44f, Mathf.SmoothStep(0f, 1f, cyc * 2f)) : Mathf.Lerp(0.44f, -0.24f, (cyc - 0.5f) * 2f);
                        float inset = cyc < 0.5f ? 0.09f * Mathf.Sin(cyc * 2f * Mathf.PI) : 0f;
                        target = wallDir * (0.4f - inset) + wallSide * (arm.SideSign * 0.25f) + Vector3.up * cy;
                        smoothRate = 19f;
                    }
                    else if (!sample.Grounded)
                    {
                        if (sample.SinceJump < 0.12f)
                            target = new Vector3(arm.SideSign * 0.28f, -Mathf.Min(ground, 0.62f), -0.16f);
                        else if (sample.Velocity.y > 0f)
                            target = Vector3.Lerp(new Vector3(arm.SideSign * 0.42f, -0.22f, 0.3f), new Vector3(arm.SideSign * 0.38f, 0.14f, 0.4f), Mathf.Clamp01(sample.Velocity.y / 3f));
                        else
                            target = new Vector3(arm.SideSign * 0.34f, -Mathf.Min(ground, 0.68f), 0.42f);
                        smoothRate = 13f;
                    }
                    else if (speed < 0.45f)
                    {
                        target = new Vector3(arm.SideSign * 0.3f * gait.StanceWidth, -ground + 0.03f, 0.21f + 0.025f * Mathf.Sin((motion.Cycle + shift) * Mathf.PI * 2f));
                        smoothRate = 11f;
                    }
                    else
                    {
                        float hy = -ground + 0.02f;
                        float hz;
                        if (cyc < 0.5f)
                            hz = Mathf.Lerp(fwdReach, backReach, cyc * 2f);
                        else
                        {
                            float u = (cyc - 0.5f) * 2f;
                            hz = Mathf.Lerp(backReach, fwdReach, Mathf.SmoothStep(0f, 1f, u));
                            hy += liftArc * Mathf.Sin(u * Mathf.PI);
                        }
                        target = moveDir * hz + moveSide * (arm.SideSign * width) + Vector3.up * hy;
                    }

                    if (k == swipeHand && sample.SwipeAt.HasValue && motion.SwipeBlend > 0.01f)
                        target = Vector3.Lerp(target, sample.SwipeAt.Value, motion.SwipeBlend);

                    motion.HandTargets[k] = motion.Ready ? Vector3.Lerp(motion.HandTargets[k], target, Damp(smoothRate, dt)) : target;
                    SolveArmIK(arm, torsoRot, rootShift, motion.HandTargets[k], outPos, outRot);
                }
                motion.Ready = true;
            }

            private void SolveArmIK(ArmRig arm, Quaternion torsoRot, Vector3 rootShift, Vector3 target, Vector3[] outPos, Quaternion[] outRot)
            {
                if (arm.Shoulder >= 0)
                {
                    outPos[arm.Shoulder] = torsoRot * refPos[arm.Shoulder] + rootShift;
                    outRot[arm.Shoulder] = torsoRot * refRot[arm.Shoulder];
                }

                Vector3 root = torsoRot * refPos[arm.Upper] + rootShift;
                Vector3 dUpper = torsoRot * (bindPos[arm.Forearm] - bindPos[arm.Upper]);
                Vector3 dFore = torsoRot * (bindPos[arm.Hand] - bindPos[arm.Forearm]);
                float len1 = arm.UpperLen;
                float len2 = arm.ForearmLen;

                Vector3 diff = target - root;
                float dist = Mathf.Clamp(diff.magnitude, Mathf.Abs(len1 - len2) + 0.01f, (len1 + len2) * 0.98f);
                Vector3 dir = diff.sqrMagnitude > 1E-06f ? diff.normalized : Vector3.down;

                Vector3 elbowHint = new Vector3(arm.SideSign * 0.65f, -0.05f, -0.75f);
                elbowHint -= dir * Vector3.Dot(elbowHint, dir);
                elbowHint = elbowHint.sqrMagnitude > 1E-06f ? elbowHint.normalized : Vector3.back;

                float a = (len1 * len1 - len2 * len2 + dist * dist) / (2f * dist);
                Vector3 elbow = root + dir * a + elbowHint * Mathf.Sqrt(Mathf.Max(0f, len1 * len1 - a * a));
                Vector3 handEnd = elbow + (root + dir * dist - elbow).normalized * len2;

                Quaternion rot1 = Quaternion.FromToRotation(dUpper, elbow - root);
                Quaternion rot2 = Quaternion.FromToRotation(dFore, handEnd - elbow);

                outPos[arm.Upper] = root;
                outRot[arm.Upper] = rot1 * torsoRot * bindRot[arm.Upper];
                outPos[arm.Forearm] = elbow;
                outRot[arm.Forearm] = rot2 * torsoRot * bindRot[arm.Forearm];

                Vector3 handRef = torsoRot * bindPos[arm.Hand];
                foreach (int finger in arm.FingerBones)
                {
                    outPos[finger] = handEnd + rot2 * (torsoRot * bindPos[finger] - handRef);
                    outRot[finger] = rot2 * torsoRot * bindRot[finger];
                }
            }

            private static float Damp(float rate, float dt) => 1f - Mathf.Exp(-rate * dt);
        }

        private class BotVisual
        {
            private readonly GameObject root;
            private readonly SkinnedMeshRenderer skinRenderer;
            private readonly MeshRenderer faceRenderer;
            private readonly Transform[] boneTransforms = new Transform[0];
            private readonly Vector3[] boneScales = new Vector3[0];
            private readonly Vector3 faceScale = Vector3.one;
            private readonly GameObject fallbackSphere;
            private readonly MeshRenderer fallbackRenderer;
            private readonly bool[] tintSubmesh = new bool[0];
            private readonly Material[] submeshMaterials = new Material[0];
            private readonly MaterialPropertyBlock propBlock = new MaterialPropertyBlock();

            public bool Visible => root != null && root.activeSelf;

            public BotVisual(RigSource src, string name)
            {
                root = new GameObject(name);
                Object.DontDestroyOnLoad(root);

                float scale = Mathf.Max(0.01f, src != null ? src.Scale : 1f);
                SkinnedMeshRenderer srcSkin = src != null ? src.Skin : null;
                if (srcSkin != null && srcSkin.sharedMesh != null && src.Bones.Length > 0)
                {
                    boneTransforms = new Transform[src.Bones.Length];
                    boneScales = new Vector3[boneTransforms.Length];
                    for (int i = 0; i < boneTransforms.Length; i++)
                    {
                        boneTransforms[i] = new GameObject($"Bone_{i}").transform;
                        boneTransforms[i].SetParent(root.transform, false);
                        boneScales[i] = src.Bones[i] != null ? src.Bones[i].lossyScale / scale : Vector3.one;
                    }

                    GameObject bodyObj = new GameObject("Body");
                    bodyObj.transform.SetParent(root.transform, false);
                    skinRenderer = bodyObj.AddComponent<SkinnedMeshRenderer>();
                    skinRenderer.sharedMesh = srcSkin.sharedMesh;
                    skinRenderer.bones = boneTransforms;
                    int rootIdx = Array.IndexOf(src.Bones, srcSkin.rootBone);
                    skinRenderer.rootBone = boneTransforms[rootIdx >= 0 ? rootIdx : 0];
                    skinRenderer.updateWhenOffscreen = true;
                    skinRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                    Material[] sharedMats = srcSkin.sharedMaterials;
                    int subCount = Mathf.Max(1, srcSkin.sharedMesh.subMeshCount);
                    tintSubmesh = new bool[subCount];
                    submeshMaterials = new Material[subCount];
                    for (int i = 0; i < subCount; i++)
                    {
                        Material m = i < sharedMats.Length ? sharedMats[i] : null;
                        tintSubmesh[i] = m == null || m.name.IndexOf("chest", StringComparison.OrdinalIgnoreCase) < 0;
                        submeshMaterials[i] = tintSubmesh[i] ? null : m;
                    }
                }

                if (skinRenderer != null && src.FaceMesh != null && src.FaceMesh.sharedMesh != null && src.Face != null)
                {
                    GameObject faceObj = new GameObject("Face");
                    faceObj.transform.SetParent(root.transform, false);
                    faceObj.AddComponent<MeshFilter>().sharedMesh = src.FaceMesh.sharedMesh;
                    faceRenderer = faceObj.AddComponent<MeshRenderer>();
                    faceRenderer.sharedMaterial = src.FaceRenderer != null ? src.FaceRenderer.sharedMaterial : null;
                    faceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    faceScale = src.Face.lossyScale / scale;
                }

                if (skinRenderer == null)
                {
                    fallbackSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Collider col = fallbackSphere.GetComponent<Collider>();
                    if (col != null)
                        Object.Destroy(col);
                    fallbackSphere.transform.SetParent(root.transform, false);
                    fallbackRenderer = fallbackSphere.GetComponent<MeshRenderer>();
                }

                root.SetActive(false);
            }

            public void SetColor(Color col)
            {
                if (skinRenderer != null)
                {
                    propBlock.SetColor("_BaseColor", col);
                    propBlock.SetColor("_Color", col);
                    for (int i = 0; i < tintSubmesh.Length; i++)
                        if (tintSubmesh[i])
                            skinRenderer.SetPropertyBlock(propBlock, i);

                    if (faceRenderer != null)
                        faceRenderer.SetPropertyBlock(propBlock);
                }
                else if (fallbackRenderer != null)
                {
                    propBlock.SetColor("_BaseColor", col);
                    propBlock.SetColor("_Color", col);
                    fallbackRenderer.SetPropertyBlock(propBlock);
                }
            }

            public void ShowPose(Vector3 head, float yaw, float scale, Vector3[] pos, Quaternion[] rot, Vector3 facePos, Quaternion faceRot, Material mat)
            {
                if (!root.activeSelf)
                    root.SetActive(true);

                root.transform.SetPositionAndRotation(head, Quaternion.Euler(0f, yaw, 0f));

                if (skinRenderer != null && pos != null && pos.Length == boneTransforms.Length)
                {
                    if (skinRenderer.sharedMaterial != mat)
                    {
                        Material[] mats = new Material[Mathf.Max(1, skinRenderer.sharedMesh.subMeshCount)];
                        for (int i = 0; i < mats.Length; i++)
                            mats[i] = i >= submeshMaterials.Length || submeshMaterials[i] == null ? mat : submeshMaterials[i];
                        skinRenderer.sharedMaterials = mats;
                    }

                    for (int i = 0; i < boneTransforms.Length; i++)
                    {
                        boneTransforms[i].localPosition = pos[i] * scale;
                        boneTransforms[i].localRotation = rot[i];
                        boneTransforms[i].localScale = boneScales[i] * scale;
                    }

                    if (faceRenderer != null)
                    {
                        faceRenderer.transform.localPosition = facePos * scale;
                        faceRenderer.transform.localRotation = faceRot;
                        faceRenderer.transform.localScale = faceScale * scale;
                    }
                }
                else if (fallbackSphere != null)
                {
                    fallbackSphere.transform.localPosition = -Vector3.up * 0.2f * scale;
                    fallbackSphere.transform.localScale = Vector3.one * 0.5f * scale;
                    if (fallbackRenderer != null && mat != null)
                        fallbackRenderer.sharedMaterial = mat;
                }
            }

            public void Hide()
            {
                if (root != null && root.activeSelf)
                    root.SetActive(false);
            }
        }

        private class BotAgent
        {
            public readonly BotMotion Motion = new BotMotion();
            public BotVisual Visual;
            public Vector3 Position;
            public Vector3 Velocity;
            public Vector3 MoveDir;
            public Vector3 BiasDir;
            public Vector3 LastPos;
            public Vector3 WallNormal;
            public Vector3 GoalPoint;
            public Vector3 ClimbCheckPos;
            public Vector3 VaultStart;
            public Vector3 VaultEnd;
            public Vector3? ClimbSpot;
            public bool Vaulting;
            public bool Eliminated;
            public bool Grounded;
            public bool Climbing;
            public bool ShouldJump;
            public float Yaw;
            public float PrevYaw;
            public float TurnRate;
            public float GroundDist = 0.55f;
            public float NextThinkTime;
            public float UnstickUntil;
            public float NextStuckCheck;
            public float LastJumpTime = -10f;
            public float LastLandTime = -10f;
            public float NextJumpTime;
            public float NextHopTime;
            public float NextJukeEnd;
            public float NextJukeStart;
            public float FlankBias;
            public float ClimbStartTime;
            public float NextClimbCheck;
            public float ClimbStuckUntil;
            public float ClimbWindowUntil;
            public float ClimbTargetY;
            public float WaypointRetryTime;
            public float VaultStartTime;
            public float NextClimbProgressTime;
            public float LastClimbProgressY;
        }

        private static readonly float[] RunSpeeds = { 2.9f, 4.2f, 5.6f, 7.2f };
        private static readonly float[] LeadSeconds = { 0f, 0.14f, 0.28f, 0.45f };
        private static readonly float[] JumpSpeeds = { 2.4f, 3.3f, 4.2f, 5.0f };
        private static readonly float[] HopSpeeds = { 0f, 0f, 1.8f, 2.2f };
        private static readonly float[] ClimbSpeeds = { 1.8f, 2.5f, 3.2f, 4.0f };
        private static readonly float[] LeapSpeeds = { 3.4f, 4.4f, 5.2f, 6.0f };
        private static readonly float[] ClimbMaxHeights = { 3.2f, 4.6f, 5.8f, 6.8f };
        private static readonly float[] ClimbExtraHeights = { 1.4f, 2.8f, 3.8f, 4.8f };
        private static readonly string[] SkillNames = { "Casual", "Standard", "Sweat", "Demon" };
        private static readonly int[] RoundSecondsOptions = { 0, 30, 60, 90, 120 };

        public static int roleIndex;
        public static int skillIndex = 1;
        public static int botCount = 1;
        public static int roundOptionIndex;

        private static readonly List<BotAgent> agents = new List<BotAgent>();
        private static readonly List<BotVisual> visualPool = new List<BotVisual>();
        private static readonly List<(Vector3 Head, float GroundY)> trailBuffer = new List<(Vector3, float)>();
        private static readonly List<Vector3> blockedWalls = new List<Vector3>();
        private static readonly Dictionary<string, float> bestRecords = new Dictionary<string, float>();
        private static readonly Random rng = new Random();

        private static bool recordsLoaded;
        private static Phase state = Phase.Off;
        private static RigSource rigSource;
        private static RigAnimator rigAnimator;
        private static RigSource cachedAnimSource;
        private static Vector3[] posePos = new Vector3[0];
        private static Quaternion[] poseRot = new Quaternion[0];
        private static Material chaserMat;
        private static Material runnerMat;

        private static float playerScale = 1f;
        private static Vector3 arenaCenter;
        private static float countdownEnd;
        private static int lastCountdownTick;
        private static float roundStartTime;
        private static float stretchStartTime;
        private static float nextRestartTime;
        private static float nextTrailSampleTime;
        private static float nextWarnHapticTime;
        private static float tagGraceUntil;
        private static float nearestDist = -1f;
        private static int timesTagged;
        private static int taggedCount;
        private static float lastResultTime;
        private static bool roundWon;
        private static bool roundNewBest;
        private static Vector3 prevHeadPos;
        private static Vector3 playerVelocityEst;

        private static int CollisionMask => GTPlayer.Instance != null ? GTPlayer.Instance.locomotionEnabledLayers.value : -1;

        public static void CycleRole(bool positive = true)
        {
            roleIndex = (roleIndex + 1) % 2;
            var btn = Buttons.GetIndex("Bot Tag Role");
            if (btn != null)
                btn.overlapText = $"Bot Tag Role <color=grey>[</color><color=green>{(roleIndex == 0 ? "Evade" : "Hunt")}</color><color=grey>]</color>";
            if (state != Phase.Off)
                StartRound();
        }

        public static void CycleSkill(bool positive = true)
        {
            skillIndex += positive ? 1 : -1;
            skillIndex = (skillIndex % SkillNames.Length + SkillNames.Length) % SkillNames.Length;
            var btn = Buttons.GetIndex("Bot Tag Skill");
            if (btn != null)
                btn.overlapText = $"Bot Tag Skill <color=grey>[</color><color=green>{SkillNames[skillIndex]}</color><color=grey>]</color>";
            if (state != Phase.Off)
                StartRound();
        }

        public static void CycleBotCount(bool positive = true)
        {
            botCount += positive ? 1 : -1;
            if (botCount > 4)
                botCount = 1;
            else if (botCount < 1)
                botCount = 4;
            var btn = Buttons.GetIndex("Bot Tag Count");
            if (btn != null)
                btn.overlapText = $"Bot Tag Count <color=grey>[</color><color=green>{botCount}</color><color=grey>]</color>";
            if (state != Phase.Off)
                StartRound();
        }

        public static void CycleRoundLength(bool positive = true)
        {
            roundOptionIndex += positive ? 1 : -1;
            roundOptionIndex = (roundOptionIndex % RoundSecondsOptions.Length + RoundSecondsOptions.Length) % RoundSecondsOptions.Length;
            int secs = RoundSecondsOptions[roundOptionIndex];
            string label = secs <= 0 ? "Endless" : $"{secs}s";
            var btn = Buttons.GetIndex("Bot Tag Round");
            if (btn != null)
                btn.overlapText = $"Bot Tag Round <color=grey>[</color><color=green>{label}</color><color=grey>]</color>";
            if (state != Phase.Off)
                StartRound();
        }

        public static void Enable() => StartRound();

        public static void Update()
        {
            if (state == Phase.Off)
            {
                StartRound();
                return;
            }

            GorillaTagger tagger = GorillaTagger.Instance;
            if (tagger == null || tagger.mainCamera == null)
                return;

            Transform head = tagger.mainCamera.transform;
            float dt = Mathf.Max(0.0001f, Time.deltaTime);
            playerVelocityEst = (head.position - prevHeadPos) / dt;
            prevHeadPos = head.position;

            if (rigSource != null)
            {
                rigSource.RefreshScale();
                playerScale = rigSource.Scale;
            }

            if (state == Phase.Countdown)
            {
                bool endless = RoundSecondsOptions[roundOptionIndex] <= 0;
                int remain = Mathf.CeilToInt(countdownEnd - Time.time);
                if (!endless && remain != lastCountdownTick && remain > 0)
                {
                    lastCountdownTick = remain;
                    PlayTapSound(1.2f);
                    NotificationManager.SendNotification($"<color=grey>[</color><color=yellow>BOT TAG</color><color=grey>]</color> {remain}...");
                }

                foreach (BotAgent agent in agents)
                {
                    Quaternion lookRot = Quaternion.LookRotation(FlattenDir(head.position - agent.Position));
                    agent.Yaw = Mathf.MoveTowardsAngle(agent.Yaw, lookRot.eulerAngles.y, 360f * dt);
                }

                if (Time.time >= countdownEnd)
                {
                    state = Phase.Playing;
                    roundStartTime = Time.time;
                    stretchStartTime = Time.time;
                    PlayTapSound(1.5f);
                    NotificationManager.SendNotification(roleIndex == 0
                        ? "<color=grey>[</color><color=green>BOT TAG</color><color=grey>]</color> Run! Bots are chasing you!"
                        : "<color=grey>[</color><color=green>BOT TAG</color><color=grey>]</color> Go! Tag the bots!");
                }
            }
            else if (state == Phase.Playing)
                StepSimulation(head, tagger.leftHandTransform, tagger.rightHandTransform, playerVelocityEst);
            else if (state == Phase.Finished && Time.time >= nextRestartTime)
                StartRound();

            RenderBots(head.position);
            UpdateHud();
        }

        public static void Disable()
        {
            state = Phase.Off;
            foreach (BotAgent a in agents)
                a.Visual.Hide();
            agents.Clear();
            trailBuffer.Clear();
            blockedWalls.Clear();
            nearestDist = -1f;
            NotificationManager.information.Remove("Bot Tag");
        }

        private static void StartRound()
        {
            Disable();
            LoadRecords();

            rigSource = RigSource.Capture();
            if (rigSource == null || rigSource.Head == null)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>BOT TAG</color><color=grey>]</color> Player rig is not ready yet.");
                return;
            }

            playerScale = rigSource.Scale;
            prevHeadPos = rigSource.Head.position;
            EnsureMaterials();

            if (rigAnimator == null || cachedAnimSource != rigSource)
            {
                rigAnimator = RigAnimator.Build(rigSource);
                cachedAnimSource = rigSource;
                if (rigAnimator != null)
                {
                    posePos = new Vector3[rigAnimator.Bones];
                    poseRot = new Quaternion[rigAnimator.Bones];
                }
            }

            bool evade = roleIndex == 0;
            List<Vector3> spawns = FindSpawnSpots(rigSource.Head.position, botCount, evade ? 13f : 8.5f, 0.3f * playerScale, playerScale, null, evade ? 5.5f : 3f);
            if (spawns.Count < botCount)
                spawns = FindSpawnSpots(rigSource.Head.position, botCount, 22f, 0.3f * playerScale, playerScale, null, 2f);

            if (spawns.Count == 0)
            {
                NotificationManager.SendNotification("<color=grey>[</color><color=red>BOT TAG</color><color=grey>]</color> Not enough open space here.");
                return;
            }

            while (visualPool.Count < spawns.Count)
                visualPool.Add(new BotVisual(rigSource, $"iiTagBot_{visualPool.Count + 1}"));

            float startHue = (float)rng.NextDouble();
            int mask = CollisionMask;
            for (int i = 0; i < spawns.Count; i++)
            {
                Vector3 pos = spawns[i];
                bool grounded = Physics.Raycast(pos, Vector3.down, out RaycastHit hit, 8f * playerScale, mask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.45f;
                if (grounded)
                    pos.y = hit.point.y + 0.55f * playerScale;

                float yaw = Quaternion.LookRotation(FlattenDir(rigSource.Head.position - pos)).eulerAngles.y;
                BotAgent agent = new BotAgent
                {
                    Position = pos,
                    LastPos = pos,
                    Yaw = yaw,
                    PrevYaw = yaw,
                    Visual = visualPool[i],
                    Grounded = grounded,
                    GroundDist = grounded ? 0.55f : 3f,
                    NextHopTime = Time.time + 2.5f + (float)rng.NextDouble(),
                    FlankBias = i == 0 ? 0f : (i % 2 == 1 ? 1f : -1f) * (0.9f + 0.45f * ((i - 1) / 2))
                };
                agent.Visual.SetColor(Color.HSVToRGB((startHue + i * 0.6180339f) % 1f, 0.82f, 0.92f));
                agent.Motion.Gait = BotGait.Create(rng);
                agents.Add(agent);
            }

            arenaCenter = rigSource.Head.position;
            timesTagged = 0;
            taggedCount = 0;
            nearestDist = -1f;
            tagGraceUntil = 0f;
            lastCountdownTick = 0;
            bool endless = RoundSecondsOptions[roundOptionIndex] <= 0;
            countdownEnd = Time.time + (endless ? 1.2f : 3f);
            state = Phase.Countdown;
            RenderBots(rigSource.Head.position);
            UpdateHud();
        }

        private static void EnsureMaterials()
        {
            if (chaserMat != null && runnerMat != null)
                return;

            chaserMat = BuildBotMaterial(new Color(1f, 0.34f, 0.08f));
            runnerMat = BuildBotMaterial(new Color(0.88f, 0.91f, 0.96f));
        }

        private static Material BuildBotMaterial(Color col)
        {
            Shader shader = Shader.Find("GorillaTag/UberShader") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material srcMat = rigSource != null && rigSource.Skin != null ? rigSource.Skin.sharedMaterial : null;
            Material m = srcMat != null ? new Material(srcMat) : new Material(shader);
            m.name = "iiTagBot_Mat";
            if (m.HasProperty("_BaseColor"))
                m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color"))
                m.SetColor("_Color", col);
            return m;
        }

        private static void StepSimulation(Transform head, Transform leftHand, Transform rightHand, Vector3 playerVel)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            bool evade = roleIndex == 0;
            int mask = CollisionMask;

            if (evade && Time.time >= nextTrailSampleTime)
            {
                nextTrailSampleTime = Time.time + 0.18f;
                float groundY = float.NaN;
                if (Physics.Raycast(head.position, Vector3.down, out RaycastHit h1, 6f * playerScale, mask, QueryTriggerInteraction.Ignore) && h1.normal.y > 0.45f && head.position.y - h1.point.y < 1.9f * playerScale)
                    groundY = h1.point.y;
                if (Physics.SphereCast(head.position, 0.3f * playerScale, Vector3.down, out RaycastHit h2, 6f * playerScale, mask, QueryTriggerInteraction.Ignore) && h2.normal.y > 0.45f && head.position.y - h2.point.y < 1.9f * playerScale && (float.IsNaN(groundY) || h2.point.y > groundY))
                    groundY = h2.point.y;

                trailBuffer.Add((head.position, groundY));
                if (trailBuffer.Count > 140)
                    trailBuffer.RemoveAt(0);
            }

            bool prevBackfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            try
            {
                foreach (BotAgent agent in agents)
                {
                    if (agent.Eliminated)
                        continue;

                    if (Time.time >= agent.NextThinkTime)
                        ThinkAgent(agent, head.position, playerVel);

                    MoveAgent(agent, dt, head.position, mask);
                }
                SeparateAgents(mask);
            }
            finally
            {
                Physics.queriesHitBackfaces = prevBackfaces;
            }

            nearestDist = -1f;
            bool hitPlayer = false;
            foreach (BotAgent agent in agents)
            {
                if (agent.Eliminated)
                    continue;

                float d = Vector3.Distance(agent.Position, head.position);
                if (nearestDist < 0f || d < nearestDist)
                    nearestDist = d;

                if (evade && !hitPlayer && Time.time >= tagGraceUntil && IsWithinTagReach(agent.Position, head.position))
                    hitPlayer = true;
            }

            float elapsed = Time.time - roundStartTime;
            bool endless = RoundSecondsOptions[roundOptionIndex] <= 0;
            int roundLen = RoundSecondsOptions[roundOptionIndex];

            if (evade)
            {
                if (hitPlayer)
                {
                    if (endless)
                    {
                        timesTagged++;
                        stretchStartTime = Time.time;
                        VibrateBoth(0.75f, 0.18f);
                        PlayTapSound(0.75f);
                        NotificationManager.SendNotification($"<color=grey>[</color><color=red>BOT TAG</color><color=grey>]</color> Tagged! ({timesTagged} total)");
                        foreach (BotAgent a in agents)
                            if (Vector3.Distance(a.Position, head.position) < 6f * playerScale)
                                RespawnAgent(a, head.position);
                        tagGraceUntil = Time.time + 2f;
                    }
                    else
                    {
                        FinishRound(elapsed, false);
                        return;
                    }
                }

                if (nearestDist >= 0f && nearestDist < 2.4f * playerScale && Time.time >= nextWarnHapticTime)
                {
                    float closeness = 1f - nearestDist / (2.4f * playerScale);
                    VibrateBoth(0.15f + 0.45f * closeness, 0.04f);
                    nextWarnHapticTime = Time.time + Mathf.Lerp(0.48f, 0.14f, closeness);
                }

                if (!endless && elapsed >= roundLen)
                    FinishRound(roundLen, true);
                return;
            }

            float catchRadius = 0.55f * playerScale;
            Transform rigLeft = GorillaTagger.Instance != null && GorillaTagger.Instance.offlineVRRig != null ? GorillaTagger.Instance.offlineVRRig.leftHandTransform : null;
            Transform rigRight = GorillaTagger.Instance != null && GorillaTagger.Instance.offlineVRRig != null ? GorillaTagger.Instance.offlineVRRig.rightHandTransform : null;

            foreach (BotAgent agent in agents)
            {
                if (agent.Eliminated)
                    continue;

                Vector3 torso = agent.Position - Vector3.up * 0.35f * playerScale;
                bool touched = IsHandNear(leftHand, agent.Position, torso, catchRadius)
                    || IsHandNear(rightHand, agent.Position, torso, catchRadius)
                    || IsHandNear(rigLeft, agent.Position, torso, catchRadius)
                    || IsHandNear(rigRight, agent.Position, torso, catchRadius);

                if (touched)
                {
                    taggedCount++;
                    VibrateBoth(0.6f, 0.06f);
                    PlayTapSound(1.35f);
                    if (endless)
                        RespawnAgent(agent, head.position);
                    else
                    {
                        agent.Eliminated = true;
                        agent.Visual.Hide();
                    }
                }
            }

            if (!endless)
            {
                if (taggedCount >= agents.Count)
                    FinishRound(elapsed, true);
                else if (elapsed >= roundLen)
                    FinishRound(elapsed, false);
            }
        }

        private static void ThinkAgent(BotAgent agent, Vector3 headPos, Vector3 playerVel)
        {
            agent.NextThinkTime = Time.time + 0.1f;

            if (Time.time >= agent.NextStuckCheck)
            {
                if (Vector3.Distance(agent.Position, headPos) > 2f * playerScale && Vector3.Distance(agent.Position, agent.LastPos) < 0.3f * playerScale)
                {
                    agent.UnstickUntil = Time.time + 0.75f;
                    agent.BiasDir = FlattenDir(UnityEngine.Random.insideUnitSphere);
                    agent.ShouldJump = true;
                }
                agent.LastPos = agent.Position;
                agent.NextStuckCheck = Time.time + 1.4f;
            }

            bool evade = roleIndex == 0;
            bool closeToGoal = false;
            agent.GoalPoint = headPos;

            Vector3 wishDir;
            if (Time.time < agent.UnstickUntil)
                wishDir = agent.BiasDir;
            else if (!evade)
            {
                Vector3 away = FlattenDir(agent.Position - headPos);
                wishDir = away;
                Vector3 toCenter = FlattenFlat(arenaCenter - agent.Position);
                float edgeExcess = toCenter.magnitude - 16f * playerScale;
                if (edgeExcess > -5f * playerScale)
                    wishDir += toCenter.normalized * Mathf.Clamp01((edgeExcess + 5f * playerScale) / (5f * playerScale)) * 1.4f;

                if (skillIndex >= 2 && Time.time >= agent.NextJukeStart)
                {
                    agent.BiasDir = Vector3.Cross(Vector3.up, away) * (rng.NextDouble() < 0.5 ? -1f : 1f);
                    agent.NextJukeEnd = Time.time + 0.42f;
                    agent.NextJukeStart = Time.time + Mathf.Lerp(0.95f, 1.9f, (float)rng.NextDouble());
                }
                if (Time.time < agent.NextJukeEnd)
                    wishDir += agent.BiasDir * 1.15f;
            }
            else
            {
                Vector3 predicted = headPos + playerVel * LeadSeconds[skillIndex];
                Vector3 target = predicted;
                bool playerAbove = NeedsClimb(agent, headPos);
                if (playerAbove && agent.Grounded && !agent.Vaulting && Time.time - agent.VaultStartTime > 1f && TryVault(agent, headPos, true))
                    return;

                if (playerAbove)
                {
                    if (Time.time >= agent.NextClimbCheck)
                    {
                        if (agent.NextClimbCheck > 0f && !agent.Climbing && Vector3.Distance(agent.Position, agent.ClimbCheckPos) < 0.6f * playerScale)
                            agent.ClimbStuckUntil = Time.time + 3.5f;
                        agent.NextClimbCheck = Time.time + 1.4f;
                        agent.ClimbCheckPos = agent.Position;
                    }

                    Vector3? trailSpot = Time.time < agent.ClimbStuckUntil ? null : FindTrailWayUp(agent);
                    Vector3 climbQueryTarget = headPos;
                    bool searchClimbWall = !trailSpot.HasValue;
                    float climbJumpMax = (LeapSpeeds[skillIndex] * LeapSpeeds[skillIndex] / 19.62f - 0.3f) * playerScale;
                    if (trailSpot.HasValue && trailSpot.Value.y - agent.Position.y > climbJumpMax + 0.2f * playerScale && Vector3.Distance(FlattenFlat(agent.Position), FlattenFlat(trailSpot.Value)) < 4f * playerScale)
                    {
                        searchClimbWall = true;
                        climbQueryTarget = trailSpot.Value + Vector3.up * 0.6f * playerScale;
                    }

                    if (searchClimbWall)
                    {
                        if (Time.time >= agent.WaypointRetryTime)
                        {
                            agent.ClimbSpot = FindClimbSpot(agent.Position, climbQueryTarget, agent);
                            agent.WaypointRetryTime = Time.time + 1f;
                        }
                        if (agent.ClimbSpot.HasValue)
                            target = agent.ClimbSpot.Value;
                        else if (trailSpot.HasValue)
                            target = trailSpot.Value;
                    }
                    else
                        target = trailSpot.Value;

                    closeToGoal = Vector3.Distance(FlattenFlat(agent.Position), FlattenFlat(target)) < 1.6f * playerScale;
                }
                else if (agents.Count > 1 && agent.FlankBias != 0f)
                {
                    float d = Vector3.Distance(FlattenFlat(agent.Position), FlattenFlat(headPos));
                    if (d > 3f * playerScale)
                    {
                        Vector3 side = Vector3.Cross(Vector3.up, FlattenDir(headPos - agent.Position));
                        target = predicted + side * agent.FlankBias * Mathf.Min(3.8f * playerScale, d * 0.35f);
                    }
                }

                agent.GoalPoint = target;
                wishDir = FlattenDir(target - agent.Position);
                float distToHead = Vector3.Distance(FlattenFlat(agent.Position), FlattenFlat(headPos));
                if (!playerAbove && skillIndex >= 1 && distToHead < 3.4f * playerScale && Time.time >= agent.NextJumpTime && agent.Grounded)
                {
                    agent.ClimbWindowUntil = Time.time + 0.45f;
                    agent.NextJumpTime = Time.time + 2.1f;
                    agent.ShouldJump = true;
                }
            }

            wishDir.y = 0f;
            Vector3 normDir = wishDir.sqrMagnitude > 0.0001f ? wishDir.normalized : Vector3.zero;
            agent.MoveDir = closeToGoal ? normDir : SteerAroundWalls(agent.Position, normDir);
        }

        private static void MoveAgent(BotAgent agent, float dt, Vector3 headPos, int mask)
        {
            float radius = 0.3f * playerScale;
            float standHeight = 0.55f * playerScale;
            float gravity = 9.81f * playerScale;
            bool evade = roleIndex == 0;

            if (!agent.Vaulting && Physics.CheckSphere(agent.Position, radius * 0.8f, mask, QueryTriggerInteraction.Ignore))
            {
                for (float offset = 0.25f; offset <= 1.25f; offset += 0.25f)
                {
                    bool freed = false;
                    for (int k = 0; k < 10; k++)
                    {
                        Vector3 push = k == 9 ? Vector3.up * offset * 1.6f : (k == 8 ? Vector3.up * offset : Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * offset);
                        if (!Physics.CheckSphere(agent.Position + push * playerScale, radius * 0.8f, mask, QueryTriggerInteraction.Ignore))
                        {
                            agent.Position += push * playerScale;
                            freed = true;
                            break;
                        }
                    }
                    if (freed)
                        break;
                }
            }

            Vector3 prevPos = agent.Position;
            if (agent.Vaulting)
            {
                float dur = 0.42f + Mathf.Max(0f, (agent.VaultEnd.y - agent.VaultStart.y) / playerScale - 1.4f) / 7f;
                float t = Mathf.Clamp01((Time.time - agent.VaultStartTime) / dur);
                float xzT = Mathf.Clamp01((t - 0.3f) / 0.7f);
                float yT = Mathf.Clamp01(t * 1.55f);
                Vector3 nextPos = new Vector3(
                    Mathf.Lerp(agent.VaultStart.x, agent.VaultEnd.x, xzT),
                    Mathf.Lerp(agent.VaultStart.y, agent.VaultEnd.y + 0.24f * playerScale, yT),
                    Mathf.Lerp(agent.VaultStart.z, agent.VaultEnd.z, xzT));
                if (t >= 1f)
                {
                    nextPos = agent.VaultEnd;
                    agent.Vaulting = false;
                    agent.Grounded = true;
                    agent.LastLandTime = Time.time;
                    agent.ClimbWindowUntil = 0f;
                }
                agent.Velocity = (nextPos - agent.Position) / Mathf.Max(dt, 0.001f);
                agent.Position = nextPos;
                UpdateYaw(agent, dt, headPos, evade);
                return;
            }

            float runSpeed = RunSpeeds[skillIndex] * playerScale * (Time.time < agent.ClimbWindowUntil ? 1.55f : 1f);
            Vector3 desiredVel = agent.MoveDir * runSpeed;
            Vector3 horizVel = new Vector3(agent.Velocity.x, 0f, agent.Velocity.z);
            float vertToHead = headPos.y - agent.Position.y;
            float distToHead = Vector3.Distance(FlattenFlat(agent.Position), FlattenFlat(headPos));

            float rayDist = 99f;
            bool validGround = false;
            if (Physics.Raycast(agent.Position, Vector3.down, out RaycastHit gHit1, 8f * playerScale, mask, QueryTriggerInteraction.Ignore))
            {
                rayDist = gHit1.distance;
                validGround = gHit1.normal.y > 0.45f;
            }
            if (Physics.SphereCast(agent.Position, radius * 0.6f, Vector3.down, out RaycastHit gHit2, 8f * playerScale, mask, QueryTriggerInteraction.Ignore) && gHit2.distance + radius * 0.6f < rayDist)
            {
                rayDist = gHit2.distance + radius * 0.6f;
                validGround = gHit2.normal.y > 0.45f;
            }
            if (Physics.SphereCast(agent.Position + Vector3.up * 0.1f * playerScale, radius * 0.95f, Vector3.down, out RaycastHit gHit3, 1f * playerScale, mask, QueryTriggerInteraction.Ignore) && gHit3.normal.y > 0.45f && gHit3.distance - 0.1f * playerScale + radius * 0.95f < rayDist)
            {
                rayDist = gHit3.distance - 0.1f * playerScale + radius * 0.95f;
                validGround = true;
            }

            bool hasFloorBelow = rayDist < 98f;
            agent.GroundDist = Mathf.Min(rayDist / playerScale, 3f);
            bool stickToGround = validGround && !agent.Climbing && (agent.Grounded ? agent.Velocity.y <= 1.5f * playerScale : agent.Velocity.y <= 0.5f * playerScale) && rayDist <= standHeight + (agent.Grounded ? 0.45f : 0.1f) * playerScale;

            if (!agent.Climbing)
            {
                if (stickToGround)
                {
                    if (!agent.Grounded)
                        agent.LastLandTime = Time.time;
                    agent.Grounded = true;
                    agent.WaypointRetryTime = -1f;
                    horizVel = agent.Velocity = Vector3.MoveTowards(horizVel, desiredVel, 18f * playerScale * dt);
                    agent.Position.y = Mathf.MoveTowards(agent.Position.y, agent.Position.y - rayDist + standHeight, 6f * playerScale * dt);

                    if (Time.time >= agent.NextJumpTime && agent.MoveDir != Vector3.zero && Physics.SphereCast(agent.Position, radius * 0.8f, agent.MoveDir, out RaycastHit wallHit, 0.9f * playerScale, mask, QueryTriggerInteraction.Ignore) && Mathf.Abs(wallHit.normal.y) < 0.4f)
                    {
                        bool canClimb = evade ? agent.ClimbWindowUntil > Time.time : (skillIndex >= 3 && Vector3.Distance(agent.Position, headPos) < 3f * playerScale);
                        if (canClimb)
                        {
                            agent.Climbing = true;
                            agent.Grounded = false;
                            agent.ClimbStartTime = Time.time;
                            agent.NextClimbProgressTime = Time.time + 0.8f;
                            agent.LastClimbProgressY = agent.Position.y;
                            agent.WallNormal = FlattenDir(wallHit.normal);
                            agent.ClimbTargetY = evade ? headPos.y - 0.2f * playerScale : agent.Position.y + 3f * playerScale;
                            agent.NextJumpTime = Time.time + 1f;
                        }
                    }

                    if (!agent.Climbing)
                        ApplyGroundJump(agent, horizVel, vertToHead, distToHead, mask);
                }
                else
                {
                    if (evade && agent.ClimbWindowUntil > Time.time && agent.Velocity.y < 1f * playerScale && agent.Velocity.y > -3f * playerScale && TryVault(agent, headPos, false))
                        return;

                    if (agent.Grounded && agent.WaypointRetryTime < 0f)
                        agent.WaypointRetryTime = Time.time;
                    agent.Grounded = false;
                    if (agent.WaypointRetryTime < 0f)
                        agent.WaypointRetryTime = Time.time;

                    agent.Velocity.y = Mathf.Max(agent.Velocity.y - gravity * dt, -25f * playerScale);
                    horizVel = Vector3.MoveTowards(horizVel, desiredVel, 5f * playerScale * dt);
                    agent.Velocity = new Vector3(horizVel.x, agent.Velocity.y, horizVel.z);
                }
            }
            else
            {
                bool onWall = Physics.SphereCast(agent.Position, radius * 0.8f, -agent.WallNormal, out RaycastHit climbHit, 1f * playerScale, mask, QueryTriggerInteraction.Ignore) && Mathf.Abs(climbHit.normal.y) < 0.5f;
                bool clearLosToHead = evade && !Physics.Linecast(agent.Position, headPos, mask, QueryTriggerInteraction.Ignore);
                if (evade)
                    agent.ClimbTargetY = Mathf.Max(agent.ClimbTargetY, headPos.y - 0.4f * playerScale);

                bool reachedTop = agent.Position.y >= agent.ClimbTargetY;
                if (evade && reachedTop && !clearLosToHead && onWall && agent.Position.y < headPos.y + 2.5f * playerScale)
                {
                    reachedTop = false;
                    agent.ClimbTargetY = agent.Position.y + 0.6f * playerScale;
                }

                bool stalled = false;
                if (Time.time >= agent.NextClimbProgressTime)
                {
                    stalled = agent.Position.y - agent.LastClimbProgressY < 0.15f * playerScale;
                    agent.NextClimbProgressTime = Time.time + 0.6f;
                    agent.LastClimbProgressY = agent.Position.y;
                }

                if (evade && (stalled || !onWall) && !clearLosToHead && TryVault(agent, headPos, false))
                    return;

                if (onWall && !reachedTop && !stalled && Time.time - agent.ClimbStartTime <= 7.5f)
                {
                    agent.WallNormal = FlattenDir(climbHit.normal);
                    agent.Velocity = Vector3.up * ClimbSpeeds[skillIndex] * playerScale - agent.WallNormal * 0.4f * playerScale;
                }
                else
                {
                    agent.Climbing = false;
                    agent.LastLandTime = Time.time;
                    if (evade && !clearLosToHead && agent.Position.y < headPos.y - 1.2f * playerScale)
                    {
                        blockedWalls.Add(agent.Position);
                        agent.ClimbSpot = null;
                        agent.WaypointRetryTime = 0f;
                    }

                    if (evade && clearLosToHead && Vector3.Distance(agent.Position, headPos) < 9f * playerScale)
                    {
                        Vector3 delta = headPos - Vector3.up * 0.3f * playerScale - agent.Position;
                        float flatD = FlattenFlat(delta).magnitude;
                        float airTime = Mathf.Clamp(flatD / (6f * playerScale), 0.35f, 0.9f);
                        agent.Velocity = Vector3.ClampMagnitude(delta / airTime + Vector3.up * 0.5f * gravity * airTime, 11f * playerScale);
                    }
                    else
                    {
                        Vector3 hopDir = onWall ? (evade ? FlattenDir(headPos - agent.Position) : agent.WallNormal) : -agent.WallNormal;
                        agent.Velocity = FlattenDir(hopDir) * 2.5f * playerScale + Vector3.up * 3.2f * playerScale;
                    }
                }
            }

            Vector3 step = agent.Velocity * dt;
            float stepMag = step.magnitude;
            if (stepMag > 1E-05f)
            {
                if (Physics.SphereCast(agent.Position, radius, step / stepMag, out RaycastHit sHit, stepMag + 0.02f, mask, QueryTriggerInteraction.Ignore))
                {
                    if (sHit.normal.y > 0.45f && agent.Velocity.y < 0f)
                        agent.Velocity.y = 0f;
                    step = Vector3.ProjectOnPlane(step, sHit.normal);
                    agent.Velocity = Vector3.ProjectOnPlane(agent.Velocity, sHit.normal);
                    stepMag = step.magnitude;
                    if (stepMag > 1E-05f && Physics.SphereCast(agent.Position, radius, step / stepMag, out _, stepMag + 0.02f, mask, QueryTriggerInteraction.Ignore))
                        step = Vector3.zero;
                }
                agent.Position += step;
            }

            if (agent.Grounded && agent.Velocity.y > 0f)
                agent.Velocity.y = 0f;

            if (Physics.Raycast(agent.Position + Vector3.up * 0.2f * playerScale, Vector3.down, out RaycastHit floorHit, standHeight + 0.2f * playerScale, mask, QueryTriggerInteraction.Ignore) && floorHit.normal.y > 0.45f)
            {
                float minY = floorHit.point.y + standHeight * 0.75f;
                if (agent.Position.y < minY && !Physics.SphereCast(agent.Position, radius * 0.8f, Vector3.up, out _, minY - agent.Position.y, mask, QueryTriggerInteraction.Ignore))
                {
                    agent.Position.y = minY;
                    if (agent.Velocity.y < 0f)
                        agent.Velocity.y = 0f;
                }
            }

            if (Physics.CheckSphere(agent.Position, radius * 0.8f, mask, QueryTriggerInteraction.Ignore))
            {
                agent.Position = prevPos;
                agent.Velocity = new Vector3(0f, Mathf.Min(0f, agent.Velocity.y), 0f);
            }

            if (!hasFloorBelow && agent.WaypointRetryTime >= 0f && Time.time - agent.WaypointRetryTime > 3f)
            {
                List<Vector3> fallback = FindSpawnSpots(arenaCenter, 1, 8f, radius, playerScale, null, 2f);
                agent.Position = fallback.Count > 0 ? fallback[0] : arenaCenter;
                agent.Velocity = Vector3.zero;
                agent.WaypointRetryTime = -1f;
            }

            UpdateYaw(agent, dt, headPos, evade);
        }

        private static void ApplyGroundJump(BotAgent agent, Vector3 horizVel, float vertToHead, float distToHead, int mask)
        {
            float jumpY = 0f;
            float cooldown = 0.5f;
            float dyGoal = agent.GoalPoint.y - agent.Position.y;
            float dGoal = Vector3.Distance(FlattenFlat(agent.Position), FlattenFlat(agent.GoalPoint));

            if (roleIndex == 0 && dyGoal > 0.9f * playerScale && dGoal < 3f * playerScale && agent.ClimbWindowUntil > Time.time)
            {
                float vy = Mathf.Min(Mathf.Sqrt(19.62f * (dyGoal / playerScale + 0.3f)), LeapSpeeds[skillIndex]);
                float vx = Mathf.Clamp(dGoal / playerScale / (vy / 9.81f * 1.6f), 0f, 6f);
                agent.Velocity = FlattenDir(agent.GoalPoint - agent.Position) * vx * playerScale + Vector3.up * vy * playerScale;
                agent.Grounded = false;
                agent.LastJumpTime = Time.time;
                agent.NextJumpTime = Time.time + 0.6f;
                return;
            }

            if (roleIndex == 0 && vertToHead > 1.3f * playerScale && distToHead < 1.8f * playerScale && vertToHead < (1.3f + JumpSpeeds[skillIndex] * JumpSpeeds[skillIndex] / 19.62f + 0.3f) * playerScale)
            {
                jumpY = Mathf.Sqrt(19.62f * (vertToHead / playerScale - 1.3f + 0.4f));
                cooldown = 1f;
            }
            else if (agent.ShouldJump)
                jumpY = skillIndex >= 2 || Time.time < agent.UnstickUntil ? 1.8f : 0f;
            else if (CheckStepUp(agent, mask))
                jumpY = 3.6f;
            else if (HopSpeeds[skillIndex] > 0f && horizVel.magnitude > 3f * playerScale && Time.time >= agent.NextHopTime)
            {
                jumpY = HopSpeeds[skillIndex];
                agent.NextHopTime = Time.time + Mathf.Lerp(1.6f, 2.8f, (float)rng.NextDouble()) - 0.18f * skillIndex;
            }

            jumpY = Mathf.Min(jumpY, JumpSpeeds[skillIndex]);
            if (jumpY > 0f)
            {
                agent.Velocity.y = jumpY * playerScale;
                agent.Grounded = false;
                agent.LastJumpTime = Time.time;
                agent.NextJumpTime = Time.time + cooldown;
            }
            agent.ShouldJump = false;
        }

        private static bool CheckStepUp(BotAgent agent, int mask)
        {
            if (agent.MoveDir == Vector3.zero)
                return false;

            float r = 0.21f * playerScale;
            float dist = 0.7f * playerScale;
            Vector3 low = agent.Position - Vector3.up * 0.3f * playerScale;
            Vector3 high = agent.Position + Vector3.up * 0.8f * playerScale;
            if (!Physics.SphereCast(low, r, agent.MoveDir, out RaycastHit lowHit, dist, mask, QueryTriggerInteraction.Ignore) || lowHit.normal.y >= 0.5f)
                return false;
            if (Physics.SphereCast(high, r, agent.MoveDir, out _, dist, mask, QueryTriggerInteraction.Ignore))
                return false;

            Vector3 topProbe = agent.Position + agent.MoveDir * (lowHit.distance + r + 0.3f * playerScale) + Vector3.up * playerScale;
            if (!Physics.Raycast(topProbe, Vector3.down, out RaycastHit topHit, 2.5f * playerScale, mask, QueryTriggerInteraction.Ignore) || topHit.normal.y < 0.7f)
                return false;

            float stepH = topHit.point.y - (agent.Position.y - 0.55f * playerScale);
            float maxStep = JumpSpeeds[skillIndex] * JumpSpeeds[skillIndex] / 19.62f * playerScale + 0.15f * playerScale;
            return stepH > 0.15f * playerScale && stepH < maxStep;
        }

        private static void UpdateYaw(BotAgent agent, float dt, Vector3 headPos, bool evade)
        {
            Vector3 lookVec = agent.Climbing
                ? -agent.WallNormal
                : (evade && Vector3.Distance(agent.Position, headPos) < 3f * playerScale ? headPos - agent.Position : new Vector3(agent.Velocity.x, 0f, agent.Velocity.z));
            lookVec.y = 0f;
            if (lookVec.sqrMagnitude > 0.01f * playerScale * playerScale)
                agent.Yaw = Mathf.MoveTowardsAngle(agent.Yaw, Quaternion.LookRotation(lookVec).eulerAngles.y, 400f * dt);

            agent.TurnRate = Mathf.DeltaAngle(agent.PrevYaw, agent.Yaw) / Mathf.Max(dt, 0.001f);
            agent.PrevYaw = agent.Yaw;
        }

        private static bool NeedsClimb(BotAgent agent, Vector3 headPos)
        {
            float groundY = RecentPlayerGround(headPos);
            float botBase = agent.Position.y - Mathf.Min(agent.GroundDist, 1.5f) * playerScale;
            if (agent.ClimbWindowUntil > Time.time)
            {
                if (agent.Grounded && botBase > groundY - 0.5f * playerScale)
                    agent.ClimbWindowUntil = 0f;
                return agent.ClimbWindowUntil > Time.time;
            }

            float flatDist = Vector3.Distance(FlattenFlat(agent.Position), FlattenFlat(headPos));
            if (headPos.y - agent.Position.y > 1.5f * playerScale && groundY - botBase > 0.9f * playerScale && flatDist < 7f * playerScale)
            {
                if (Time.time - agent.VaultStartTime > 3f)
                    agent.ClimbWindowUntil = Time.time + 14f;
                return true;
            }
            return false;
        }

        private static bool TryVault(BotAgent agent, Vector3 headPos, bool limitFirstJump)
        {
            float dy = headPos.y - agent.Position.y;
            float flatDist = Vector3.Distance(FlattenFlat(agent.Position), FlattenFlat(headPos));
            float t = agent.ClimbWindowUntil > Time.time ? Mathf.Clamp01((Time.time - agent.ClimbStartTime - 1f) / 3f) : 0f;
            float maxHeight = ClimbMaxHeights[skillIndex] + ClimbExtraHeights[skillIndex] * t;
            if (limitFirstJump && Time.time - agent.ClimbStartTime < 2f)
                maxHeight = Mathf.Min(maxHeight, (LeapSpeeds[skillIndex] * LeapSpeeds[skillIndex] / 19.62f - 0.3f) + 1.8f);

            if (dy < 1f * playerScale || dy > maxHeight * playerScale || flatDist > (3.5f + t) * playerScale)
                return false;

            float groundY = RecentPlayerGround(headPos);
            int mask = CollisionMask;
            Vector3 toBot = FlattenDir(agent.Position - headPos);
            float[] offsets = { 0.7f, 0.35f, 0f };
            foreach (float off in offsets)
            {
                Vector3 sample = new Vector3(headPos.x, groundY, headPos.z) + toBot * off * playerScale;
                bool found = Physics.Raycast(sample + Vector3.up * playerScale, Vector3.down, out RaycastHit hit, 2f * playerScale, mask, QueryTriggerInteraction.Ignore)
                    || Physics.SphereCast(sample + Vector3.up * playerScale, 0.3f * playerScale, Vector3.down, out hit, 2f * playerScale, mask, QueryTriggerInteraction.Ignore);
                if (!found || hit.normal.y < 0.6f || Mathf.Abs(hit.point.y - groundY) > 0.6f * playerScale)
                    continue;

                Vector3 land = hit.point + Vector3.up * 0.55f * playerScale;
                if (!Physics.CheckSphere(land, 0.21f * playerScale, mask, QueryTriggerInteraction.Ignore))
                {
                    agent.Vaulting = true;
                    agent.VaultStart = agent.Position;
                    agent.VaultEnd = land;
                    agent.VaultStartTime = Time.time;
                    agent.Climbing = false;
                    agent.Grounded = false;
                    agent.Velocity = Vector3.zero;
                    agent.WallNormal = -toBot;
                    return true;
                }
            }
            return false;
        }

        private static Vector3? FindTrailWayUp(BotAgent agent)
        {
            if (trailBuffer.Count < 2)
                return null;

            float botFoot = agent.Position.y - Mathf.Min(agent.GroundDist, 1.5f) * playerScale;
            int startIdx = -1;
            for (int i = trailBuffer.Count - 1; i >= 0; i--)
            {
                if (!float.IsNaN(trailBuffer[i].GroundY) && Mathf.Abs(trailBuffer[i].GroundY - botFoot) < 0.8f * playerScale)
                {
                    startIdx = i;
                    break;
                }
            }
            if (startIdx < 0)
                return null;

            Vector3 startPt = new Vector3(trailBuffer[startIdx].Head.x, trailBuffer[startIdx].GroundY + 0.55f * playerScale, trailBuffer[startIdx].Head.z);
            if (Vector3.Distance(FlattenFlat(startPt), FlattenFlat(agent.Position)) > 3f * playerScale)
                return startPt;

            for (int i = startIdx + 1; i < trailBuffer.Count; i++)
            {
                if (!float.IsNaN(trailBuffer[i].GroundY))
                {
                    Vector3 pt = new Vector3(trailBuffer[i].Head.x, trailBuffer[i].GroundY + 0.55f * playerScale, trailBuffer[i].Head.z);
                    if (Vector3.Distance(pt, agent.Position) > 1.2f * playerScale)
                        return pt;
                }
            }
            return null;
        }

        private static Vector3? FindClimbSpot(Vector3 fromPos, Vector3 targetPos, BotAgent self)
        {
            int mask = CollisionMask;
            float r = 0.25f * playerScale;
            float targetFloor = Mathf.Min(RecentPlayerGround(targetPos), targetPos.y - 1.1f * playerScale);
            List<Vector3> origins = new List<Vector3> { fromPos };
            for (int i = 0; i < 6; i++)
            {
                Vector3 candidate = new Vector3(targetPos.x, fromPos.y, targetPos.z) + Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 3.5f * playerScale;
                if (!Physics.CheckSphere(candidate, r, mask, QueryTriggerInteraction.Ignore) && Physics.Raycast(candidate, Vector3.down, out RaycastHit floorHit, 2.5f * playerScale, mask, QueryTriggerInteraction.Ignore))
                    origins.Add(new Vector3(candidate.x, floorHit.point.y + 0.55f * playerScale, candidate.z));
            }

            Vector3? best = null;
            float bestScore = float.PositiveInfinity;
            foreach (Vector3 orig in origins)
            {
                float climbH = Mathf.Max(0.5f * playerScale, targetPos.y - orig.y - 0.4f * playerScale);
                for (int j = 0; j < 18; j++)
                {
                    Vector3 dir = Quaternion.Euler(0f, j * 20f, 0f) * Vector3.forward;
                    if (!Physics.SphereCast(orig, r, dir, out RaycastHit wHit, 12f * playerScale, mask, QueryTriggerInteraction.Ignore) || Mathf.Abs(wHit.normal.y) > 0.5f)
                        continue;

                    Vector3 wn = FlattenDir(wHit.normal);
                    Vector3 spot = new Vector3(wHit.point.x, orig.y, wHit.point.z) + wn * 0.35f * playerScale;
                    bool failed = false;
                    foreach (Vector3 f in blockedWalls)
                    {
                        if (Vector3.Distance(FlattenFlat(f), FlattenFlat(spot)) < 1.5f * playerScale)
                        {
                            failed = true;
                            break;
                        }
                    }
                    if (failed)
                        continue;

                    bool nearTop = Vector3.Distance(FlattenFlat(wHit.point), FlattenFlat(targetPos)) < 3f * playerScale && targetFloor - orig.y > 0.8f * playerScale;
                    float checkH = nearTop ? targetFloor - 0.3f * playerScale - orig.y : climbH;
                    bool climbable = checkH > 0.3f * playerScale;
                    for (float h = playerScale; h <= checkH + 0.01f && climbable; h += playerScale)
                        climbable = Physics.SphereCast(wHit.point + wn * 0.6f * playerScale + Vector3.up * Mathf.Min(h, checkH), r, -wn, out RaycastHit cHit, 1.4f * playerScale, mask, QueryTriggerInteraction.Ignore) && Mathf.Abs(cHit.normal.y) < 0.6f;

                    if (!climbable)
                        continue;

                    if (nearTop && Physics.SphereCast(wHit.point + wn * 0.6f * playerScale, r, Vector3.up, out RaycastHit topHit, checkH, mask, QueryTriggerInteraction.Ignore) && topHit.distance < checkH - 0.6f * playerScale)
                        continue;
                    if (!nearTop && (Physics.SphereCast(wHit.point + wn * 0.6f * playerScale, r, Vector3.up, out _, climbH, mask, QueryTriggerInteraction.Ignore) || Physics.Linecast(wHit.point + wn * 0.6f * playerScale + Vector3.up * climbH, targetPos, mask, QueryTriggerInteraction.Ignore)))
                        continue;

                    float score = Vector3.Distance(fromPos, spot) + 1.5f * Vector3.Distance(FlattenFlat(wHit.point), FlattenFlat(targetPos));
                    foreach (BotAgent other in agents)
                        if (other != self && other.ClimbSpot.HasValue && Vector3.Distance(FlattenFlat(other.ClimbSpot.Value), FlattenFlat(spot)) < 2f * playerScale)
                            score += 6f * playerScale;

                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = spot;
                    }
                }
            }
            return best;
        }

        private static Vector3 SteerAroundWalls(Vector3 pos, Vector3 wishDir)
        {
            if (wishDir == Vector3.zero)
                return Vector3.zero;

            int mask = CollisionMask;
            float lookDist = 1.6f * playerScale;
            float r = 0.3f * playerScale;
            if (!Physics.SphereCast(pos, r, wishDir, out RaycastHit blockHit, lookDist, mask, QueryTriggerInteraction.Ignore) || blockHit.normal.y > 0.45f)
                return wishDir;

            Vector3 best = Vector3.zero;
            float bestScore = float.NegativeInfinity;
            float baseYaw = Mathf.Atan2(wishDir.x, wishDir.z) * Mathf.Rad2Deg;
            for (int i = 0; i < 12; i++)
            {
                Vector3 candidate = Quaternion.Euler(0f, baseYaw + i * 30f, 0f) * Vector3.forward;
                float clear = Physics.SphereCast(pos, r, candidate, out RaycastHit hit, lookDist, mask, QueryTriggerInteraction.Ignore) && hit.normal.y <= 0.45f ? hit.distance : lookDist;
                if (clear < 0.4f * playerScale)
                    continue;
                float score = Vector3.Dot(candidate, wishDir) + 0.6f * (clear / lookDist);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }
            return best;
        }

        private static void SeparateAgents(int mask)
        {
            float minDist = 0.9f * playerScale;
            for (int i = 0; i < agents.Count; i++)
            {
                for (int j = i + 1; j < agents.Count; j++)
                {
                    if (agents[i].Eliminated || agents[j].Eliminated)
                        continue;

                    Vector3 delta = FlattenFlat(agents[j].Position - agents[i].Position);
                    float d = delta.magnitude;
                    if (d < minDist && d > 0.0001f)
                    {
                        Vector3 push = delta / d * (minDist - d) * 0.25f;
                        TryNudge(agents[i], -push, mask);
                        TryNudge(agents[j], push, mask);
                    }
                }
            }
        }

        private static void TryNudge(BotAgent agent, Vector3 push, int mask)
        {
            float mag = push.magnitude;
            if (mag >= 1E-05f && !Physics.SphereCast(agent.Position, 0.3f * playerScale, push / mag, out _, mag + 0.02f, mask, QueryTriggerInteraction.Ignore) && !Physics.CheckSphere(agent.Position + push, 0.24f * playerScale, mask, QueryTriggerInteraction.Ignore))
                agent.Position += push;
        }

        private static void RespawnAgent(BotAgent agent, Vector3 avoidPos)
        {
            List<Vector3> spots = FindSpawnSpots(avoidPos, 4, 17f, 0.3f * playerScale, playerScale, null, 9f);
            if (spots.Count == 0)
                spots = FindSpawnSpots(avoidPos, 1, 11f, 0.3f * playerScale, playerScale, null, 5f);
            if (spots.Count == 0)
                return;

            Vector3 chosen = spots[0];
            foreach (Vector3 s in spots)
                if (Vector3.Distance(FlattenFlat(s), FlattenFlat(avoidPos)) > Vector3.Distance(FlattenFlat(chosen), FlattenFlat(avoidPos)))
                    chosen = s;

            if (Physics.Raycast(chosen, Vector3.down, out RaycastHit hit, 8f * playerScale, CollisionMask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.45f)
                chosen.y = hit.point.y + 0.55f * playerScale;

            agent.Position = chosen;
            agent.LastPos = chosen;
            agent.Velocity = Vector3.zero;
            agent.Grounded = hit.collider != null;
            agent.Climbing = false;
            agent.Vaulting = false;
            agent.ClimbSpot = null;
            agent.Yaw = agent.PrevYaw = Quaternion.LookRotation(FlattenDir(avoidPos - chosen)).eulerAngles.y;
        }

        private static void RenderBots(Vector3 headPos)
        {
            if (state == Phase.Off)
                return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Material mat = roleIndex == 0 ? chaserMat : runnerMat;
            bool evade = roleIndex == 0;

            foreach (BotAgent agent in agents)
            {
                if (agent.Eliminated)
                    continue;

                if (rigAnimator != null)
                {
                    Quaternion invYaw = Quaternion.Inverse(Quaternion.Euler(0f, agent.Yaw, 0f));
                    Vector3 relHead = invYaw * (headPos - agent.Position) / playerScale;
                    float dist = relHead.magnitude;
                    AnimSample sample = new AnimSample
                    {
                        Velocity = invYaw * agent.Velocity / playerScale,
                        Ground = agent.Grounded ? 0.55f : agent.GroundDist,
                        Grounded = agent.Grounded,
                        Climbing = agent.Climbing,
                        Wall = invYaw * -agent.WallNormal,
                        SinceJump = Time.time - agent.LastJumpTime,
                        SinceLand = Time.time - agent.LastLandTime,
                        LookAt = evade || dist < 5.5f ? relHead : (Vector3?)null,
                        Focused = evade ? dist < 5.5f : dist < 3f,
                        SwipeAt = evade && state == Phase.Playing && dist < 1.65f ? relHead : (Vector3?)null,
                        TurnRate = agent.TurnRate
                    };

                    rigAnimator.Evaluate(agent.Motion, sample, dt, posePos, poseRot, out Vector3 facePos, out Quaternion faceRot);
                    agent.Visual.ShowPose(agent.Position, agent.Yaw, playerScale, posePos, poseRot, facePos, faceRot, mat);
                }
                else
                    agent.Visual.ShowPose(agent.Position, agent.Yaw, playerScale, null, null, Vector3.zero, Quaternion.identity, mat);
            }
        }

        private static void FinishRound(float duration, bool won)
        {
            state = Phase.Finished;
            roundWon = won;
            lastResultTime = duration;
            nextRestartTime = Time.time + 3.5f;
            nearestDist = -1f;

            foreach (BotAgent a in agents)
                a.Visual.Hide();

            string key = $"{(roleIndex == 0 ? "evade" : "hunt")}-s{skillIndex}-b{botCount}-r{RoundSecondsOptions[roundOptionIndex]}";
            bestRecords.TryGetValue(key, out float prevBest);
            bool evade = roleIndex == 0;
            roundNewBest = evade ? duration > prevBest + 0.01f : (won && (prevBest <= 0f || duration < prevBest));
            if (roundNewBest)
            {
                bestRecords[key] = duration;
                SaveRecords();
            }

            string summary = evade
                ? (won ? $"Survived {duration:F1}s!" : $"Tagged after {duration:F1}s!")
                : (won ? $"Tagged all in {duration:F1}s!" : $"Time's up! ({taggedCount}/{agents.Count})");
            if (roundNewBest)
                summary += " NEW BEST!";

            NotificationManager.SendNotification($"<color=grey>[</color><color={(won ? "green" : "red")}>BOT TAG</color><color=grey>]</color> {summary}");
            PlayTapSound(won ? 1.8f : 0.7f);
            if (!won && evade)
                VibrateBoth(0.85f, 0.22f);
        }

        private static void UpdateHud()
        {
            if (state == Phase.Off)
            {
                NotificationManager.information.Remove("Bot Tag");
                return;
            }

            bool endless = RoundSecondsOptions[roundOptionIndex] <= 0;
            int roundLen = RoundSecondsOptions[roundOptionIndex];
            string nearTxt = nearestDist >= 0f ? $"{nearestDist:F1}m" : "--";

            if (state == Phase.Countdown)
            {
                int cd = Mathf.Max(1, Mathf.CeilToInt(countdownEnd - Time.time));
                NotificationManager.information["Bot Tag"] = $"{(roleIndex == 0 ? "Evade" : "Hunt")} | Starting in {cd}...";
                return;
            }

            if (state == Phase.Finished)
            {
                NotificationManager.information["Bot Tag"] = $"{(roundWon ? "Win" : "Tagged")} ({lastResultTime:F1}s){(roundNewBest ? " [NEW BEST]" : "")}";
                return;
            }

            if (endless)
            {
                float t = Time.time - (roleIndex == 0 ? stretchStartTime : roundStartTime);
                NotificationManager.information["Bot Tag"] = roleIndex == 0
                    ? $"Evade {t:F1}s | Near: {nearTxt} | Tagged: {timesTagged}"
                    : $"Hunt {t:F1}s | Near: {nearTxt} | Caught: {taggedCount}";
            }
            else
            {
                float left = Mathf.Max(0f, roundLen - (Time.time - roundStartTime));
                NotificationManager.information["Bot Tag"] = roleIndex == 0
                    ? $"Evade {left:F1}s | Near: {nearTxt}"
                    : $"Hunt {left:F1}s | {taggedCount}/{agents.Count} | Near: {nearTxt}";
            }
        }

        private static List<Vector3> FindSpawnSpots(Vector3 center, int count, float maxDist, float radius, float scale, IList<Vector3> avoid, float minDist)
        {
            List<Vector3> found = new List<Vector3>();
            bool prevBackfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            try
            {
                int mask = CollisionMask;
                float minSep = Mathf.Max(1.4f, radius * 6f) * scale;
                float minR = minDist * scale;
                float maxR = maxDist * scale;
                int attempts = count * 64;

                for (int i = 0; i < attempts && found.Count < count; i++)
                {
                    float sep = i < attempts / 2 ? minSep : Mathf.Max(radius * 2f + 0.4f * scale, minSep * 0.55f);
                    float yaw = (float)(rng.NextDouble() * Math.PI * 2.0);
                    float pitch = Mathf.Lerp(-20f, 35f, (float)rng.NextDouble()) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Cos(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Sin(yaw) * Mathf.Cos(pitch));
                    float openDist = Physics.Raycast(center, dir, out RaycastHit wHit, maxR, mask, QueryTriggerInteraction.Ignore) ? wHit.distance - 0.5f * scale : maxR;
                    if (openDist < minR)
                        continue;

                    Vector3 probe = center + dir * Mathf.Lerp(minR, openDist, Mathf.Sqrt((float)rng.NextDouble()));
                    if (!Physics.Raycast(probe, Vector3.down, out RaycastHit gHit, 8f * scale, mask, QueryTriggerInteraction.Ignore) || Vector3.Dot(gHit.normal, Vector3.down) > 0f || gHit.normal.y < 0.35f)
                        continue;

                    float lift = Mathf.Lerp(0.5f, 2.2f, (float)rng.NextDouble()) * scale;
                    Vector3 pos = gHit.point + Vector3.up * Mathf.Max(0.35f * scale, Mathf.Min(lift, probe.y - gHit.point.y));
                    if (!Physics.CheckSphere(pos, radius + 0.12f * scale, mask, QueryTriggerInteraction.Ignore) && !Physics.Linecast(center, pos, mask, QueryTriggerInteraction.Ignore) && !IsInsideGeometry(pos, mask) && !TooClose(pos, found, sep) && (avoid == null || !TooClose(pos, avoid, sep)))
                        found.Add(pos);
                }
            }
            finally
            {
                Physics.queriesHitBackfaces = prevBackfaces;
            }
            return found;
        }

        private static bool IsInsideGeometry(Vector3 spot, int mask)
        {
            Vector3[] dirs = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            foreach (Vector3 d in dirs)
                if (Physics.Raycast(spot, d, out RaycastHit hit, 30f, mask, QueryTriggerInteraction.Ignore) && Vector3.Dot(hit.normal, d) > 0.01f)
                    return true;
            return false;
        }

        private static bool TooClose(Vector3 pt, IList<Vector3> list, float minDist)
        {
            float sq = minDist * minDist;
            for (int i = 0; i < list.Count; i++)
                if ((list[i] - pt).sqrMagnitude < sq)
                    return true;
            return false;
        }

        private static float RecentPlayerGround(Vector3 headPos)
        {
            for (int i = trailBuffer.Count - 1; i >= 0 && i >= trailBuffer.Count - 12; i--)
                if (!float.IsNaN(trailBuffer[i].GroundY))
                    return trailBuffer[i].GroundY;
            return headPos.y - 1.2f * playerScale;
        }

        private static bool IsWithinTagReach(Vector3 botPos, Vector3 headPos)
        {
            Vector3 delta = headPos - botPos;
            if (delta.sqrMagnitude < playerScale * playerScale)
                return true;
            Vector2 flat = new Vector2(delta.x, delta.z);
            return flat.magnitude < 0.9f * playerScale && delta.y > -0.4f * playerScale && delta.y < 1.3f * playerScale;
        }

        private static bool IsHandNear(Transform hand, Vector3 p1, Vector3 p2, float radius)
        {
            if (hand == null)
                return false;
            float sq = radius * radius;
            return (hand.position - p1).sqrMagnitude <= sq || (hand.position - p2).sqrMagnitude <= sq;
        }

        private static Vector3 FlattenDir(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        private static Vector3 FlattenFlat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static void VibrateBoth(float amp, float dur)
        {
            try
            {
                if (GorillaTagger.Instance != null)
                {
                    GorillaTagger.Instance.StartVibration(true, amp, dur);
                    GorillaTagger.Instance.StartVibration(false, amp, dur);
                }
            }
            catch { }
        }

        private static void PlayTapSound(float volume)
        {
            try
            {
                if (GorillaTagger.Instance != null && GorillaTagger.Instance.offlineVRRig != null)
                    GorillaTagger.Instance.offlineVRRig.PlayHandTapLocal(68, false, Mathf.Clamp(volume * 0.15f, 0.05f, 0.3f));
            }
            catch { }
        }

        private static string GetRecordsPath() => Path.Combine(FileUtilities.GetGamePath(), PluginInfo.BaseDirectory, "iiMenu_BotTagRecords.txt");

        private static void LoadRecords()
        {
            if (recordsLoaded)
                return;
            recordsLoaded = true;
            try
            {
                string path = GetRecordsPath();
                if (!File.Exists(path))
                    return;
                foreach (string line in File.ReadAllLines(path))
                {
                    int sep = line.IndexOf('=');
                    if (sep > 0 && float.TryParse(line.Substring(sep + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float val))
                        bestRecords[line.Substring(0, sep)] = val;
                }
            }
            catch { }
        }

        private static void SaveRecords()
        {
            try
            {
                string path = GetRecordsPath();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                List<string> lines = new List<string>(bestRecords.Count);
                foreach (KeyValuePair<string, float> kv in bestRecords)
                    lines.Add($"{kv.Key}={kv.Value.ToString("F3", CultureInfo.InvariantCulture)}");
                File.WriteAllLines(path, lines);
            }
            catch { }
        }
    }
}
