using System;
using GorillaTagScripts;
using iiMenu.Classes.Menu;
using iiMenu.Managers;
using iiMenu.Mods;
using iiMenu.Utilities;
using Photon.Pun;
using TMPro;
using UnityEngine;
using static iiMenu.Menu.Main;

namespace iiMenu.Menu
{
    internal sealed class RebornPanels : MonoBehaviour
    {
        RebornLayout layout;
        TMP_Text room, privacy, mode, ping, players, master;
        TMP_Text elapsed, duration, volume, song, artist;
        Renderer cover;
        RebornSlider timeline, level;
        SmtcReader.Snapshot track;
        float nextRefresh;
        int previousSecond = -1;
        float previousLength = -1;
        readonly Material[] images = new Material[4];
        static readonly Texture2D[] musicIcons = new Texture2D[4];
        static readonly string[] iconFiles = {"backward", "pause", "forward", "play"};
        Renderer playIcon;

        internal static Texture2D MusicIcon(int button, bool paused)
        {
            int index = button == 1 && paused ? 3 : button;
            if (musicIcons[index]) return musicIcons[index];
            var src = AssetUtilities.LoadTextureFromResource(PluginInfo.ClientResourcePath+"."+iconFiles[index]+".png");
            var pixels = src.GetPixels32();
            for (int i=0; i<pixels.Length; i++)
                pixels[i] = new Color32(255,255,255,pixels[i].a);
            var icon = new Texture2D(src.width,src.height,TextureFormat.RGBA32,true);
            icon.wrapMode = TextureWrapMode.Clamp;
            icon.SetPixels32(pixels);
            icon.Apply(true,true);
            return musicIcons[index] = icon;
        }

        internal static void ReleaseIcons()
        {
            foreach (var icon in musicIcons) if (icon) Destroy(icon);
            Array.Clear(musicIcons,0,musicIcons.Length);
        }
        int imageCount;
        internal const string MasterButton = "Inspect Room Master";
        static readonly string[] Modes = {"INFECTION","CASUAL","HUNT","PAINTBRAWL","AMBUSH","GHOSTTAG","GUARDIAN","FREEZETAG","PROPHUNT","BATTLE","CUSTOM"};

        internal static RebornPanels Open(RebornLayout layout)
        {
            var panel = layout.Background.transform.parent.gameObject.AddComponent<RebornPanels>();
            panel.layout = layout;
            return panel;
        }

        TMP_Text Row(string label,float x,float y,float width,float height,string action=null,bool face=true)
        {
            Transform source=layout.Template;
            var slot=new RebornLayout.Slot(Instantiate(source,source.parent,false)).Show();
            slot.Root.transform.localPosition=new Vector3(x,y,-.006f);
            slot.Root.GetComponent<BoxCollider>().enabled=action!=null;
            slot.Root.GetComponent<BoxCollider>().size=slot.Face.transform.localScale=new Vector3(width,height,.009f);
            slot.Face.SetActive(face);
            if(face) slot.Face.AddComponent<ColorChanger>().colors=buttonColors[0];
            if(action!=null) slot.Root.AddComponent<ButtonCollider>().relatedText=action;
            var t=slot.Label;
            t.rectTransform.sizeDelta=new Vector2(width-.006f,height*.86f);
            t.font=activeFont;
            t.fontStyle=activeFontStyle;
            t.enableAutoSizing=true;
            t.fontSizeMin=0;
            t.text=label;
            t.AddComponent<UIColorChanger>().colors=textColors[1];
            FollowMenuSettings(t);
            return t;
        }

        internal void Room()
        {
            room=Row("",0,.096f,.27f,.056f);
            privacy=Row("",-.0695f,.043f,.131f,.034f);
            mode=Row("",.0695f,.043f,.131f,.034f);
            ping=Row("",-.0695f,.001f,.131f,.034f);
            players=Row("",.0695f,.001f,.131f,.034f,"Players");
            master=Row("",0,-.041f,.27f,.034f,MasterButton);
            Row("Reconnect",-.0695f,-.087f,.131f,.032f,"Reconnect");
            Row("Join Last",.0695f,-.087f,.131f,.032f,"Join Last Room");
            Row("Room History",-.0695f,-.126f,.131f,.032f,"Room History");
            Row("Players",.0695f,-.126f,.131f,.032f,"Players");
            RefreshRoom();
        }

        static string Clean(string value) => (value??"").Replace("<","").Replace(">","").Replace("\n"," ");
        void RefreshRoom()
        {
            nextRefresh=Time.unscaledTime+1;
            var current=PhotonNetwork.CurrentRoom;
            var net=NetworkSystem.Instance;
            bool joined=PhotonNetwork.InRoom && current!=null && net!=null;
            room.text=joined?"<b>"+Clean(current.Name)+"</b>":"Not in a Room";
            privacy.text=joined?(net.SessionIsPrivate?"Private":"Public"):"Offline";
            string game=joined?(net.GameModeString??"").ToUpperInvariant():"";
            mode.text=Array.Find(Modes,s=>game.Contains(s))??(joined?"Other":"-");
            ping.text=joined?(PhotonNetwork.CloudRegion??"").ToUpperInvariant()+"   "+PhotonNetwork.GetPing()+" ms":"-";
            players.text=joined?current.PlayerCount+" / "+current.MaxPlayers+" Players":"-";
            master.text="Master    "+(joined?Clean(PhotonNetwork.MasterClient?.NickName):"-");
        }

        internal static void InspectMaster()
        {
            var host=PhotonNetwork.MasterClient;
            if(host==null || !PhotonNetwork.InRoom) return;
            foreach(var player in NetworkSystem.Instance.PlayerListOthers)
                if(player.ActorNumber==host.ActorNumber){Settings.NavigatePlayer(player);return;}
        }

        NetPlayer selected;
        TMP_Text playerName, latency, frames, host, platform, mic, cosmetics, seen;
        Camera preview;
        RenderTexture frame;
        Renderer screen;
        float lastSeen, nextFrame;
        internal void Player(NetPlayer player)
        {
            selected=player;
            playerName=Row("",-.0695f,.1071f,.131f,.0306f,"Player Name");
            latency=Row("",-.0695f,.06885f,.131f,.0306f);
            frames=Row("",-.0695f,.0306f,.131f,.0306f);
            host=Row("",-.0695f,-.00765f,.131f,.0306f);
            Row("",.0695f,.049725f,.131f,.14535f);
            Row("User ID   "+Clean(player?.UserId),0,-.0459f,.27f,.0306f,"Player User ID");
            seen=Row("",0,-.08415f,.27f,.0306f);
            cosmetics=Row("",0,-.1224f,.27f,.0306f);
            platform=Row("",.0695f,.104f,.122f,.021f,null,false);
            mic=Row("",.0695f,-.004f,.122f,.021f,null,false);
            lastSeen=-1;
            RefreshPlayer();
        }

        void RefreshPlayer()
        {
            nextRefresh=Time.unscaledTime+.3f;
            var rig=PhotonNetwork.InRoom ? RigUtilities.GetVRRigFromPlayer(selected) : null;
            playerName.text=Clean(selected?.NickName);
            if(!rig)
            {
                if(screen) screen.enabled=false;
                latency.text="Ping   -";
                frames.text="FPS   -";
                host.text="Master   -";
                platform.text="Offline";
                mic.text="";
                cosmetics.text="Special Cosmetics   -";
                seen.text=lastSeen<0 ? "Player unavailable" : $"Last seen   {(int)(Time.unscaledTime-lastSeen)}s ago";
                return;
            }
            lastSeen=Time.unscaledTime;
            seen.text="Last seen   Just now";
            latency.text=playerPing.TryGetValue(rig,out int ms) ? $"Ping   ~{ms} ms" : "Ping   -";
            frames.text=rig.fps>0 ? $"FPS   {rig.fps}" : "FPS   -";
            host.text=selected.IsMasterClient ? "Master   Yes" : "Master   No";
            platform.text=Clean(selected.Platform);
            var speaker=rig.GetComponent<GorillaSpeakerLoudness>();
            mic.richText=true;
            mic.text=rig.muted ? "<color=#FF535F>Muted</color>" : !speaker || !speaker.IsMicEnabled ? "<color=#B8C0CD>Mic Off</color>" :
                speaker.IsSpeaking ? "<color=#45EF88>Speaking</color>" : "<color=#469AFF>Mic On</color>";
            string badges="";
            if(rig.cosmeticSet?.items!=null)
                foreach(var item in rig.cosmeticSet.items)
                    if(!item.isNullItem && !string.IsNullOrEmpty(item.itemName) &&
                       Visuals.specialCosmetics.TryGetValue(item.itemName.TrimEnd('.')+".",out var badge))
                        badges+="   "+badge;
            cosmetics.text="Special Cosmetics"+(badges.Length==0 ? "   -" : badges);
            ShowPreview();
        }

        void ShowPreview()
        {
            if(!preview)
            {
                frame=new RenderTexture(320,224,16);
                screen=Image(frame,.0695f,.049725f,.124f,false);
                screen.transform.localScale=new Vector3(.124f,.087f,1);
                preview=new GameObject("Player preview").AddComponent<Camera>();
                preview.enabled=false;
                preview.stereoTargetEye=StereoTargetEyeMask.None;
                preview.targetTexture=frame;
                preview.nearClipPlane=.06f;
                preview.farClipPlane=12;
                preview.fieldOfView=52;
                preview.cullingMask=~(1<<2);
                preview.useOcclusionCulling=false;
                preview.aspect=320f/224f;
                preview.clearFlags=CameraClearFlags.SolidColor;
                preview.backgroundColor=Color.black;
                preview.allowHDR=false;
                preview.allowMSAA=false;
                var data=preview.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                data.renderShadows=false;
                data.renderPostProcessing=false;
                data.requiresColorTexture=false;
                data.requiresDepthTexture=false;
                frame.Create();
            }
            screen.enabled=true;
        }

        void LateUpdate()
        {
            if(!preview) return;
            if(!screen || !screen.enabled || !screen.isVisible || !PhotonNetwork.InRoom || Time.unscaledTime<nextFrame) return;
            var rig=RigUtilities.GetVRRigFromPlayer(selected);
            if(!rig) return;
            float interval=1f/60f;
            nextFrame=Mathf.Max(nextFrame+interval,Time.unscaledTime+.5f*interval);
            var head=rig.headMesh ? rig.headMesh.transform : rig.transform;
            var forward=Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<.01f) forward=Vector3.forward;
            var center=head.position-Vector3.up*.24f;
            var target=center-forward*1.6f+Vector3.up*.35f;
            float blend=(preview.transform.position-target).sqrMagnitude>4f ? 1f :
                1f-Mathf.Exp(-24f*Mathf.Max(interval,Time.unscaledDeltaTime));
            preview.transform.SetPositionAndRotation(Vector3.Lerp(preview.transform.position,target,blend),
                Quaternion.Slerp(preview.transform.rotation,Quaternion.LookRotation(center-target),blend));
            preview.cullingMask=(~(1<<2)) | (1 << rig.gameObject.layer);
            preview.Render();
        }

        Renderer Image(Texture texture,float x,float y,float size,bool icon)
        {
            if(!texture) return null;
            var obj=GameObject.CreatePrimitive(PrimitiveType.Quad);
            obj.layer=2;
            obj.GetComponent<Collider>().enabled=false;
            obj.transform.SetParent(transform,false);
            obj.transform.localPosition=new Vector3(x,y,-.016f);
            obj.transform.localScale=new Vector3(size,size,1);
            var shader=texture is RenderTexture ? Shader.Find("Universal Render Pipeline/Unlit") : Shader.Find("Sprites/Default");
            var material=new Material(shader??layout.Background.GetComponent<Renderer>().sharedMaterial.shader);
            images[imageCount++]=material;
            material.mainTexture=texture;
            obj.GetComponent<Renderer>().sharedMaterial=material;
            if(icon) material.color=Color.white;
            return obj.GetComponent<Renderer>();
        }

        internal void Music()
        {
            Important.EnsureIntegrationProgram();
            track=SmtcReader.Current();
            cover=Image(Texture2D.whiteTexture,0,.064f,.12f,false);
            cover.enabled=false;
            song=Row("",0,-.015f,.27f,.033f,null,false);
            artist=Row("",0,-.041f,.27f,.022f,null,false);
            elapsed=Row("",-.115f,-.068f,.047f,.023f,null,false);
            duration=Row("",.115f,-.068f,.047f,.023f,null,false);
            string[] controls={"Previous Track","Play / Pause","Skip Track"};
            for(int i=0;i<3;i++)
            {
                float x=(i-1)*.095f;
                Row("",x,-.111f,i==1?.094f:.08f,.034f,controls[i]);
                var control=Image(MusicIcon(i,track.Paused),x,-.111f,.029f,true);
                if(i==1) playIcon=control;
            }
            Row("Volume",-.103f,-.159f,.069f,.023f,null,false);
            volume=Row("",.11f,-.159f,.054f,.023f,null,false);
            timeline=RebornSlider.Create(transform,0,-.068f,.164f,10000,0,
                i=>elapsed.text=Stamp((track.End-track.Start)*i/10000f),i=>SmtcReader.Request(track,true,i/10000f));
            level=RebornSlider.Create(transform,.009f,-.159f,.13f,100,0,
                i=>volume.text=i+"%",i=>SmtcReader.Request(track,false,i/100f));
            RefreshMusic();
        }

        static string Stamp(float value)
        {
            int seconds=Mathf.Max(0,(int)value);
            return (seconds/60)+":"+(seconds%60).ToString("00");
        }

        void RefreshMusic()
        {
            nextRefresh=Time.unscaledTime+.08f;
            SmtcReader.ShowControls();
            var data=SmtcReader.Current();
            if(previousSecond<0 || !track.SameTrack(data) || track.HasData!=data.HasData || track.Art!=data.Art)
            {
                if(!track.SameTrack(data)) timeline.Available=false;
                song.text=data.HasData?Clean(data.Title):"No media playing";
                artist.text=data.HasData?Clean(data.Artist):"";
                var icon=Important.Icon;
                cover.enabled=data.HasData && icon;
                cover.sharedMaterial.mainTexture=icon;
                previousSecond=-1;
            }
            if(playIcon && track.Paused!=data.Paused)
                playIcon.sharedMaterial.mainTexture=MusicIcon(1,data.Paused);
            track=data;
            float length=data.End-data.Start;
            timeline.Available=data.HasData && data.CanSeek && length>0;
            level.Available=data.HasData && data.Volume>=0;
            if(!level.Dragging)
            {
                level.Set(Mathf.RoundToInt(Mathf.Max(0,data.Volume)*100));
                if(!level.Available) volume.text="N/A";
                else if(volume.text=="N/A") volume.text=Mathf.RoundToInt(data.Volume*100)+"%";
            }
            if(timeline.Dragging){previousSecond=-1;return;}
            float seconds=data.Position-data.Start;
            if(!data.Paused) seconds+=Mathf.Clamp((float)(DateTime.UtcNow-data.Sampled).TotalSeconds,0,3);
            seconds=Mathf.Clamp(seconds,0,Mathf.Max(0,length));
            if(previousSecond==(int)seconds && previousLength==length) return;
            previousLength=length;
            previousSecond=(int)seconds;
            timeline.Set(length>0?Mathf.RoundToInt(10000*seconds/length):0);
            elapsed.text=Stamp(seconds);
            duration.text=length>0?Stamp(length):"--:--";
        }

        void Update()
        {
            if(Time.unscaledTime<nextRefresh) return;
            if(room) RefreshRoom();
            else if(playerName) RefreshPlayer();
            else if(timeline) RefreshMusic();
        }
        void OnDisable()
        {
            if(preview) preview.enabled=false;
        }
        void OnDestroy()
        {
            if(preview) { preview.targetTexture=null; Destroy(preview.gameObject); }
            if(frame) { frame.Release(); Destroy(frame); }
            for(int i=0;i<imageCount;i++) if(images[i]) Destroy(images[i]);
        }
    }
}
