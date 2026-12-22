using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OlympusDawn
{
    /// <summary>Presentation adapter. Selection goes through the project's manager, and HUD values come from its live components.</summary>
    [DefaultExecutionOrder(400)]
    public sealed partial class DawnInterface : MonoBehaviour
    {
        static readonly Color Ink = new Color(.023f,.059f,.10f,.96f);
        static readonly Color Glass = new Color(.038f,.087f,.136f,.91f);
        static readonly Color Slate = new Color(.077f,.148f,.205f,.94f);
        static readonly Color Paper = DawnStage.Tint("FFF6DF");
        static readonly Color Gold = DawnStage.Tint("F6C568");
        static readonly Color Aqua = DawnStage.Tint("66EBF8");
        static readonly Color Coral = DawnStage.Tint("FF7868");
        static readonly Color Pale = DawnStage.Tint("B8CDDA");
        static readonly Color Deep = DawnStage.Tint("0A1D2D");
        readonly Dictionary<string,string> titles = new Dictionary<string,string>();
        readonly List<CanvasGroup> hidden = new List<CanvasGroup>();
        readonly Ability[] abilities = new Ability[4];
        static readonly string[] Keys = {"E","Q","SHIFT","F"};
        CharacterSelectManager select;
        MatchManager match;
        HUDController hud;
        CapturePoint point;
        MapGenerator map;
        DawnStage stage;
        Camera overview;
        DawnRelic weapon;
        IReadOnlyList<Hero> heroes;
        int chosen, hover=-1;
        bool bound, live, deploying;
        GUIStyle label;
        float scale, left, top, deathAt=-1, hitTime=-10;
        PlayerHealth previousActor;
        int previousHp;
        bool Living => hud && hud.playerHealth && !hud.playerHealth.IsDead;

        // Optional arena hooks compile away when the Styx folder is removed.
        partial void BindArena(ref string location,ref string mode,ref bool custom);
        partial void ArenaCamera(bool spectator);
        partial void ArenaInput(ref bool handled);
        partial void DrawTravel();
        partial void DrawObjective(ref bool finished);
        string locationName="M O U N T    O L Y M P U S", modeName="CAPTURE THE TEMPLE";

        internal void Bind(DawnStage owner, MapGenerator source)
        {
            stage=owner; map=source;
            var scene=gameObject.scene;
            select=DawnStage.InScene<CharacterSelectManager>(scene);
            match=DawnStage.InScene<MatchManager>(scene);
            hud=DawnStage.InScene<HUDController>(scene);
            if (!select || !match || !hud || !select.GetDatabase()) return;
            heroes=select.GetDatabase().GetAllHeroes();
            if (heroes==null || heroes.Count==0 || heroes.Count>8) return;
            for(int i=0;i<heroes.Count;i++) if (!heroes[i]) return;
            RebindPoint(source.transform.Find(MapGenerator.GeneratedRootName));
            var oldScore = DawnStage.InScene<CapturePointHudController>(scene);
            bool custom=false;
            BindArena(ref locationName,ref modeName,ref custom);
            if (oldScore && (point || custom)) Hide(oldScore);
            Hide(hud);
            overview=new GameObject("Dawn | temple camera").AddComponent<Camera>();
            overview.transform.SetParent(transform,false);
            overview.nearClipPlane=.15f;
            overview.farClipPlane=230;
            overview.clearFlags=CameraClearFlags.Skybox;
            overview.depth=-30;
            overview.gameObject.AddComponent<AudioListener>();
            select.OnHeroConfirmed+=Confirmed;
            live=Living;
            if (!live)
            {
                Cursor.lockState=CursorLockMode.None;
                Cursor.visible=true;
                select.SelectCharacter(0);
            }
            LoadArt();
            bound=true;
            CameraPose();
        }

        internal void RebindPoint(Transform root)
        {
            if(root) point=root.GetComponentInChildren<CapturePoint>(true);
        }

        void Hide(Component control)
        {
            Canvas canvas=control.GetComponentInParent<Canvas>(true);
            if (!canvas) return;
            foreach (var group in hidden) if (group.gameObject == canvas.gameObject) return;
            var mask=canvas.gameObject.AddComponent<CanvasGroup>();
            mask.alpha=0;
            mask.blocksRaycasts=false;
            mask.interactable=false;
            hidden.Add(mask);
        }

        void Confirmed(Hero hero)
        {
            live=true;
            if(overview) overview.gameObject.SetActive(false);
        }

        void CameraPose()
        {
            bool spectator=live && !Living && !match.deathSpectatorCamera;
            bool on=!live || spectator;
            if(overview.gameObject.activeSelf!=on) overview.gameObject.SetActive(on);
            if(!on) return;
            float angle = Time.unscaledTime*.14f;
            Vector3 pos=spectator ? new Vector3(18,13,-26) : new Vector3(15+Mathf.Sin(angle)*1.7f,5.7f,-28);
            // Favor the right half of the frame so the selection panel leaves the facade visible.
            Vector3 aim=spectator ? new Vector3(0,1,0) : new Vector3(-10.7f,4.8f,-5.8f);
            overview.fieldOfView = spectator ? 50 : 43;
            overview.transform.position=map.transform.TransformPoint(pos);
            overview.transform.LookAt(map.transform.TransformPoint(aim));
            ArenaCamera(spectator);
        }

        void LateUpdate()
        {
            if(!bound) return;
            if(!live && Living) live=true;
            CameraPose();
            if (!live) return;
            roster.Tick();
            if(!Living)
            {
                if(deathAt<0) deathAt=Time.time;
                return;
            }
            deathAt=-1;
            if(previousActor==hud.playerHealth && hud.playerHealth.currentHealth<previousHp)
                hitTime=Time.time;
            previousActor=hud.playerHealth;
            previousHp=previousActor.currentHealth;
            var manager=hud.heroManager;
            if (!manager || !manager.playerCamera || !manager.currentHero) return;
            if(!weapon || weapon.transform.parent!=manager.playerCamera.transform || !weapon.Shows(manager.currentHero))
            {
                if(weapon) Destroy(weapon.gameObject);
                var socket=new GameObject("Dawn | first person relic");
                socket.transform.SetParent(manager.playerCamera.transform,false);
                weapon=socket.AddComponent<DawnRelic>();
                weapon.Equip(stage,manager.currentHero,manager.playerCamera);
            }
        }

        void Layout()
        {
            scale=Mathf.Min(Screen.width/1600f,Screen.height/900f);
            scale=Mathf.Max(.01f,scale);
            left=(Screen.width/scale-1600f)*.5f;
            top=(Screen.height/scale-900f)*.5f;
        }
        static Rect Card(int i) => new Rect(53+(i%2)*242,223+(i/2)*127,229,114);
        static readonly Rect LockIn=new Rect(53,764,471,72);

        void Update()
        {
            if (!bound || deploying) return;
            if (match && match.Finished)
            {
                if (Keyboard.current?.enterKey.wasPressedThisFrame == true) match.Rematch();
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) match.ReturnToSelection();
                return;
            }
            bool handled=false;
            ArenaInput(ref handled);
            if (handled || live) return;
            Layout();
            var mouse=Mouse.current;
            var keys=Keyboard.current;
            if (keys?.f2Key.wasPressedThisFrame == true)
                SquadSession.Difficulty = (SquadSession.Difficulty + 1) % 3;
            var pad=Gamepad.current;
            Vector2 pointer=mouse!=null ? mouse.position.ReadValue() : new Vector2(-500,-500);
            pointer=new Vector2(pointer.x/scale-left,(Screen.height-pointer.y)/scale-top);
            hover=-1;
            int next=chosen;
            for(int i=0;i<heroes.Count;i++)
            {
                if(!Card(i).Contains(pointer)) continue;
                hover=i;
                if(mouse!=null && mouse.leftButton.wasPressedThisFrame) next=i;
            }
            if(LockIn.Contains(pointer)) hover=100;
            if(keys?.leftArrowKey.wasPressedThisFrame==true || pad?.dpad.left.wasPressedThisFrame==true) next--;
            if(keys?.rightArrowKey.wasPressedThisFrame==true || pad?.dpad.right.wasPressedThisFrame==true) next++;
            if(keys?.upArrowKey.wasPressedThisFrame==true || pad?.dpad.up.wasPressedThisFrame==true) next-=2;
            if(keys?.downArrowKey.wasPressedThisFrame==true || pad?.dpad.down.wasPressedThisFrame==true) next+=2;
            next=(next+heroes.Count*2)%heroes.Count;
            if(next!=chosen) { chosen=next; select.SelectCharacter(chosen); }
            if(keys?.enterKey.wasPressedThisFrame==true || pad?.buttonSouth.wasPressedThisFrame==true ||
               (hover==100 && mouse?.leftButton.wasPressedThisFrame==true))
            {
                deploying=true;
                select.ConfirmSelection();
                deploying=false;
            }
        }

        static string NameOf(Hero h) => h.heroName=="Achillies" ? "Achilles" : h.heroName;
        string Title(Ability a)
        {
            if(!a) return string.Empty;
            string key=a.GetType().Name;
            if(key=="UntertowSurge") return "Undertow Surge";
            if(key=="AchillesFury") return "Achilles' Fury";
            if(key=="Soulchain") return "Soul Chain";
            if(key=="MoonlightTrapAbility") return "Moonlight Trap";
            if(titles.TryGetValue(key,out var result)) return result;
            var str=new StringBuilder();
            for(int i=0;i<key.Length;i++)
            {
                if(i>0 && char.IsUpper(key[i]) && char.IsLower(key[i-1])) str.Append(' ');
                str.Append(key[i]);
            }
            return titles[key]=str.ToString();
        }
        void OnGUI()
        {
            if (!bound || Event.current.type!=EventType.Repaint) return;
            Layout();
            if(label==null) label=new GUIStyle(GUI.skin.label)
                { clipping=TextClipping.Clip, wordWrap=false, padding=new RectOffset() };
            var matrix=GUI.matrix; var tint=GUI.color; var depth=GUI.depth;
            GUI.depth=-30;
            GUI.matrix=Matrix4x4.TRS(new Vector3(left*scale,top*scale,0),Quaternion.identity,Vector3.one*scale);
            if(!live)
            {
                SelectScreen();
                string level = SquadSession.Difficulty == 0 ? "RELAXED" : SquadSession.Difficulty == 2 ? "FAST" : "STANDARD";
                Text(1128,55,410,42,"F2     BOT REACTIONS     /     "+level,17,Pale,true);
            }
            else if (match && match.Finished)
            {
                Box(-left,-top,1600+2*left,900+2*top,Glass);
                Box(350,240,900,420,Ink);
                Box(350,240,900,4,Gold);
                Text(370,280,860,80,match.Winner == PointOwner.TeamA ? "VICTORY" : "DEFEAT",60,Gold,true,TextAnchor.MiddleCenter);
                Text(370,385,860,50,"TEMPLE     "+match.FinalScore,28,Paper,true,TextAnchor.MiddleCenter);
                Text(370,455,860,50,"ELIMINATIONS     "+match.BlueKills+"    /    "+match.RedKills,23,Aqua,true,TextAnchor.MiddleCenter);
                Text(370,555,860,50,"ENTER    Rematch                 ESC    Hero selection",22,Pale,true,TextAnchor.MiddleCenter);
            }
            else
            {
                PlayScreen();
                if (match && match.Countdown > 0)
                    Text(550,260,500,100,Mathf.CeilToInt(match.Countdown).ToString(),80,Gold,true,TextAnchor.MiddleCenter);
            }
            GUI.matrix=matrix; GUI.color=tint; GUI.depth=depth;
        }

        static void Box(float x,float y,float w,float h,Color c)
        {
            if (w<=0 || h<=0) return;
            GUI.color=c;
            GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
            GUI.color=Color.white;
        }
        void Text(float x,float y,float w,float h,string value,int size,Color c,bool bold=false,TextAnchor align=TextAnchor.MiddleLeft)
        {
            label.normal.textColor=c;
            label.fontSize=size;
            label.font=bold ? displayFont : null;
            label.fontStyle=bold && !displayFont ? FontStyle.Bold : FontStyle.Normal;
            label.alignment=align;
            GUI.Label(new Rect(x,y,w,h),value,label);
        }
        void Mid(float x,float y,float w,float h,string val,int size,Color c) =>
            Text(x,y,w,h,val,size,c,true,TextAnchor.MiddleCenter);
        static void Star(float x,float y,float r,Color color)
        {
            var matrix=GUI.matrix;
            for(int i=0;i<12;i++)
            {
                GUIUtility.RotateAroundPivot(30,new Vector2(x,y));
                Box(x+r*.48f,y-1,r*(i%2==0 ? .50f:.27f),2,color);
            }
            GUI.matrix=matrix;
            GUIUtility.RotateAroundPivot(45,new Vector2(x,y));
            Box(x-r*.23f,y-r*.23f,r*.46f,r*.46f,color);
            GUI.matrix=matrix;
        }

        void PlayScreen()
        {
            bool finished=false;
            DrawObjective(ref finished);
            if(finished) return;
            if(point)
            {
                Box(569,25,462,86,Ink);
                Mid(578,30,136,51,Mathf.FloorToInt(point.teamAScore)+"%",32,Aqua);
                Mid(886,30,136,51,Mathf.FloorToInt(point.teamBScore)+"%",32,Coral);
                var state=point.isGameOver ? "SECURED" : point.isOvertime ? "OVERTIME" :
                          point.isContested ? "CONTESTED" : point.controllingTeam==PointOwner.Neutral ?
                          "CAPTURE" : point.controllingTeam==PointOwner.TeamA ? "DEFEND" : "RETAKE";
                Mid(701,29,198,52,state,24,Gold);
                Box(569,25,146,3,Aqua);
                Box(885,25,146,3,Coral);
                Box(592,85,416,6,Slate);
                Box(592,85,416*Mathf.Clamp01(point.captureProgress/100),6,point.currentChallenger==Team.TeamA?Aqua:Coral);
                if(point.isGameOver)
                {
                    Box(540,154,520,75,Ink);
                    Mid(540,154,520,75,point.controllingTeam==PointOwner.TeamA?"VICTORY":"DEFEAT",38,Gold);
                }
            }
            if (!Living)
            {
                if(deathAt<0) return;
                Box(540,624,520,85,Ink);
                int delay=Mathf.CeilToInt(Mathf.Max(0,match.playerRespawnDelay-Time.time+deathAt));
                Mid(540,624,520,85,"RETURNING IN    "+delay,26,Gold);
                return;
            }
            if(!hud.heroManager || !hud.heroManager.currentHero || !hud.abilityManager) return;
            var hero=hud.heroManager.currentHero;
            var health=hud.playerHealth;
            CombatScreen(hero,health);
        }
        void OnDestroy()
        {
            roster?.Dispose();
            if (select) select.OnHeroConfirmed-=Confirmed;
            foreach (var mask in hidden) if(mask) Destroy(mask);
        }
    }
}
