using System.Linq;
using iiMenu.Managers;
using System.Collections.Generic;
using iiMenu.Menu;
using iiMenu.Utilities;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace iiMenu.Mods
{
    internal static class PlayerExtras
    {
        static SkinnedMeshRenderer overlay, source;
        static Material skinMaterial, boxMaterial;
        static LineRenderer outline;
        static readonly Dictionary<VRRig,TextMeshPro> labels=new Dictionary<VRRig,TextMeshPro>();
        static readonly List<VRRig> stale=new List<VRRig>();
        static readonly Vector3[] corners=new Vector3[4];

        static VRRig Latest()
        {
            var rig=RigUtilities.GetVRRigFromPlayer(Main.latestJoinedPlayer);
            return rig && !rig.isLocal && VRRigCache.ActiveRigs.Contains(rig) ? rig : null;
        }
        static int Layer => Buttons.GetIndex("Hidden on Camera").enabled || StreamerMode.Active ? 19 : 2;
        static Material Tint() => new Material(Shader.Find("GUI/Text Shader"));

        internal static void Chams()
        {
            var rig=Latest();
            var skin=rig ? rig.mainSkin : null;
            if (!skin) { ClearChams(); return; }
            if (source!=skin || !overlay || overlay.sharedMesh!=skin.sharedMesh)
            {
                ClearChams();
                source=skin;
                overlay=new GameObject("Last Joined Chams").AddComponent<SkinnedMeshRenderer>();
                overlay.transform.SetParent(skin.transform,false);
                overlay.sharedMesh=skin.sharedMesh;
                overlay.rootBone=skin.rootBone;
                overlay.bones=skin.bones;
                overlay.localBounds=skin.localBounds;
                overlay.shadowCastingMode=ShadowCastingMode.Off;
                overlay.sharedMaterial=skinMaterial=Tint();
            }
            overlay.gameObject.layer=Layer;
            skinMaterial.color=rig.playerColor;
        }
        internal static void ClearChams()
        {
            if (overlay) Object.Destroy(overlay.gameObject);
            if (skinMaterial) Object.Destroy(skinMaterial);
            source=overlay=null;
        }
        internal static void Box()
        {
            var rig=Latest();
            var cam=Main.MainCam;
            if (!rig || !cam || !rig.mainSkin) { ClearBox(); return; }
            if (!outline)
            {
                outline=new GameObject("Last Joined Box").AddComponent<LineRenderer>();
                outline.loop=true;
                outline.useWorldSpace=true;
                outline.positionCount=4;
                outline.shadowCastingMode=ShadowCastingMode.Off;
                outline.sharedMaterial=boxMaterial=Tint();
            }
            outline.gameObject.layer=Layer;
            boxMaterial.color=rig.playerColor;
            var center=rig.mainSkin.bounds.center;
            var side=cam.transform.right*(.34f*rig.scaleFactor);
            var up=cam.transform.up*(.46f*rig.scaleFactor);
            corners[0]=center-side-up;
            corners[1]=center-side+up;
            corners[2]=center+side+up;
            corners[3]=center+side-up;
            outline.widthMultiplier=.012f*rig.scaleFactor;
            outline.SetPositions(corners);
        }
        internal static void ClearBox()
        {
            if (outline) Object.Destroy(outline.gameObject);
            if (boxMaterial) Object.Destroy(boxMaterial);
            outline=null;
        }
        static int Digit(float c) => Mathf.Clamp(Mathf.RoundToInt(c*9),0,9);
        internal static void Codes()
        {
            stale.Clear();
            foreach (var pair in labels)
                if (!pair.Key || !pair.Value || !pair.Key.playerText1 || !VRRigCache.ActiveRigs.Contains(pair.Key))
                    stale.Add(pair.Key);
            foreach (var key in stale)
            {
                if (labels[key]) Object.Destroy(labels[key].gameObject);
                labels.Remove(key);
            }
            int layer=Layer;
            foreach (var rig in VRRigCache.ActiveRigs)
            {
                if (!rig || rig.isLocal || !rig.playerText1) continue;
                var name=rig.playerText1;
                if (!labels.TryGetValue(rig,out var label))
                {
                    label=new GameObject("Player Color Code").AddComponent<TextMeshPro>();
                    label.transform.SetParent(name.transform,false);
                    label.font=name.font;
                    label.fontSharedMaterial=name.fontSharedMaterial;
                    label.alignment=TextAlignmentOptions.Center;
                    label.textWrappingMode=TextWrappingModes.NoWrap;
                    labels.Add(rig,label);
                }
                label.enabled=name.enabled;
                label.gameObject.layer=layer==19 ? 19 : name.gameObject.layer;
                label.color=name.color;
                label.fontSize=name.fontSize*.8f;
                var bounds=name.textBounds;
                label.transform.localPosition=new Vector3(bounds.center.x,bounds.min.y-bounds.size.y*.65f,-.001f);
                var c=rig.playerColor;
                int code=Digit(c.r)*100+Digit(c.g)*10+Digit(c.b);
                if (string.IsNullOrEmpty(label.text) || label.text.Length!=3 || label.text[0]-'0'!=code/100 ||
                    label.text[1]-'0'!=code/10%10 || label.text[2]-'0'!=code%10)
                    label.text=code.ToString("D3");
            }
        }
        internal static void ClearCodes()
        {
            foreach (var label in labels.Values) if (label) Object.Destroy(label.gameObject);
            labels.Clear();
            stale.Clear();
        }
        internal static void Clear() { ClearChams(); ClearBox(); ClearCodes(); }
    }
}
