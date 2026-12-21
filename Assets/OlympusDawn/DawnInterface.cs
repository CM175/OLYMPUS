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
            if(!weapon || weapon.transform.parent!=manager.playerCamera.transform)
            {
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
        static Rect Card(int i) => new Rect(60+(i%2)*256,300+(i/2)*91,241,78);
        static readonly Rect LockIn=new Rect(60,740,497,73);

        void Update()
        {
            if (!bound || deploying) return;
            bool handled=false;
            ArenaInput(ref handled);
            if (handled || live) return;
            Layout();
            var mouse=Mouse.current;
            var keys=Keyboard.current;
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
            if(!live) SelectScreen();
            else PlayScreen();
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
            label.fontStyle=bold ? FontStyle.Bold : FontStyle.Normal;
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

        void SelectScreen()
        {
            Box(-left,-top,617+left,900+top*2,Ink);
            Box(616,-top,2,900+top*2,Gold);
            Star(88,86,29,Gold);
            Text(132,69,423,34,locationName,18,Gold,true);
            Text(53,103,525,103,"OLYMPUS",88,Paper,true);
            Text(61,211,496,28,modeName,20,Aqua,true);
            Box(61,262,496,1,Slate);
            for(int i=0;i<heroes.Count;i++)
            {
                var card=Card(i);
                var hero=heroes[i];
                bool pick=i==chosen;
                Box(card.x,card.y,card.width,card.height,pick ? Gold : hover==i ? Slate : Glass);
                Box(card.x,card.y,4,card.height,pick ? Paper : Slate);
                Text(card.x+19,card.y+9,213,33,NameOf(hero).ToUpperInvariant(),22,pick?Ink:Paper,true);
                Text(card.x+20,card.y+41,210,27,hero.role,16,pick?Deep:Pale);
                if(pick) Star(card.xMax-29,card.center.y,17,Deep);
            }
            var h=heroes[chosen];
            Text(62,674,312,36,"HERO   /   "+h.role.ToUpperInvariant(),16,Pale,true);
            Text(395,674,160,36,h.health+"  HP",21,Aqua,true,TextAnchor.MiddleRight);
            Box(LockIn.x,LockIn.y,LockIn.width,LockIn.height,hover==100 ? Paper : Gold);
            Mid(60,740,497,73,"DEPLOY   /   "+NameOf(h).ToUpperInvariant(),23,Deep);
            Mid(60,827,497,35,"ARROWS    Select          ENTER    Confirm",14,Pale);
            Box(958,638,582,214,Ink);
            Box(958,638,582,3,Gold);
            Text(988,659,353,41,NameOf(h).ToUpperInvariant(),32,Paper,true);
            Text(1290,663,215,34,h.role.ToUpperInvariant(),15,Gold,true,TextAnchor.MiddleRight);
            int line=714;
            KitRow(ref line,"LMB",h.primaryAttack);
            KitRow(ref line,"E",h.primaryAbility);
            KitRow(ref line,"Q",h.secondaryAbility);
            KitRow(ref line,"SHIFT",h.mobilityAbility);
            KitRow(ref line,"F",h.ultimateAbility);
            KitRow(ref line,"TRAIT",h.passiveAbility);
            DrawTravel();
        }
        void KitRow(ref int line,string key,Ability a)
        {
            if(!a) return;
            int i=(line-714)/35;
            float x=989+i/3*272;
            float y=714+i%3*35;
            Text(x,y,59,29,key,13,Gold,true);
            string title=Title(a);
            Text(x+55,y,204,29,title,title.Length>20?14:16,Paper);
            line+=35;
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
                Mid(701,29,198,52,state,18,Gold);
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
            float hurt = Mathf.Clamp01(1-(Time.time-hitTime)/.32f);
            if(hurt>0)
            {
                Color edge=Coral;
                for (int i=0;i<6;i++)
                {
                    edge.a=.45f*hurt*(1-i/6f);
                    Box(-left+i*6,-top,6,900+2*top,edge);
                    Box(1594+left-i*6,-top,6,900+2*top,edge);
                    Box(-left,-top+i*6,1600+2*left,6,edge);
                    Box(-left,894+top-i*6,1600+2*left,6,edge);
                }
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                Box(800+sign*13-6,448,12,4,Deep);
                Box(798,450+sign*13-6,4,12,Deep);
                Box(800+sign*13-5,449,10,2,Paper);
                Box(799,450+sign*13-5,2,10,Paper);
            }
            Box(798,448,4,4,Gold);
            Box(42,736,382,123,Ink);
            Box(42,736,5,123,Aqua);
            Text(67,748,327,29,NameOf(hero).ToUpperInvariant()+"     /     "+hero.role.ToUpperInvariant(),18,Gold,true);
            Text(66,778,330,43,health.currentHealth+"   /   "+health.maxHealth,31,Paper,true);
            Box(68,830,330,10,Slate);
            Box(68,830,330*Mathf.Clamp01(health.currentHealth/(float)Mathf.Max(1,health.maxHealth)),10,health.currentHealth<health.maxHealth*.3f ? Coral : Aqua);
            var a=hud.abilityManager;
            abilities[0]=a.primaryAbility; abilities[1]=a.secondaryAbility;
            abilities[2]=a.mobilityAbility; abilities[3]=a.ultimateAbility;
            int x=1558;
            for(int i=3;i>=0;i--)
            {
                var slot=abilities[i];
                if(!slot) continue;
                x-=209;
                float leftSeconds=Mathf.Max(0,slot.cooldown+slot.lastUsedTime-Time.time);
                float fraction=1-Mathf.Clamp01(leftSeconds/Mathf.Max(.001f,slot.cooldown));
                bool charged=true;
                if(i==3 && hud.playerStats)
                {
                    var s=hud.playerStats;
                    fraction=Mathf.Clamp01(s.currentUltimateCharge/Mathf.Max(1,s.maxUltimateCharge));
                    charged=fraction>=1;
                }
                bool ready=charged && leftSeconds<=0 && !slot.isExecuting;
                Color tint=ready?(i==3?Gold:Aqua):Pale;
                string readout=slot.isExecuting?"ACTIVE":!charged?Mathf.FloorToInt(fraction*100)+"%":
                               leftSeconds>0?leftSeconds.ToString("0.0")+"s":"READY";
                Box(x,736,209,123,Ink);
                Mid(x,748,209,21,Keys[i],14,Gold);
                Mid(x,774,209,34,readout,23,tint);
                var title=Title(slot);
                Mid(x,809,209,29,title,title.Length>19?13:15,Paper);
                Box(x,853,209*fraction,6,tint);
                x-=8;
            }
        }
        void OnDestroy()
        {
            if (select) select.OnHeroConfirmed-=Confirmed;
            foreach (var mask in hidden) if(mask) Destroy(mask);
        }
    }
}
