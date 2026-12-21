using OlympusDawn.Styx;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OlympusDawn
{
    /// <summary>Uses Dawn's drawing helpers and scale so the route marker and hero cards agree.</summary>
    public sealed partial class DawnInterface
    {
        StyxVoyage voyage;
        static readonly Rect Travel=new Rect(1128,46,419,58);
        bool travelHover, changingMap;

        partial void BindArena(ref string location,ref string mode,ref bool custom)
        {
            voyage=DawnStage.InScene<StyxVoyage>(gameObject.scene);
            if(!voyage || !voyage.isActiveAndEnabled) { voyage=null; return; }
            location="T H E    R I V E R    S T Y X";
            mode="CHARON'S CROSSING    /    ESCORT";
            custom=true;
        }

        partial void ArenaCamera(bool spectator)
        {
            if(!voyage) return;
            overview.fieldOfView=spectator?56:51;
            overview.transform.position=spectator ? new Vector3(13,19,-23) :
                new Vector3(4.1f+Mathf.Sin(Time.unscaledTime*.2f)*.62f,3.4f,-10.8f);
            overview.transform.LookAt(spectator ? new Vector3(0,0,voyage.Race.Position) : new Vector3(-3.5f,2.35f,0));
        }

        partial void ArenaInput(ref bool handled)
        {
            if(changingMap) {handled=true;return;}
            var keys=Keyboard.current;
            var pad=Gamepad.current;
            bool result=voyage && voyage.Race.Finished;
            if(live && !result) return;
            var mouse=Mouse.current;
            travelHover=false;
            if(mouse!=null && !live)
            {
                Layout();
                Vector2 cursor=mouse.position.ReadValue();
                travelHover=Travel.Contains(new Vector2(cursor.x/scale-left,(Screen.height-cursor.y)/scale-top));
            }
            bool swap=keys?.f2Key.wasPressedThisFrame==true || pad?.buttonNorth.wasPressedThisFrame==true ||
                      (travelHover && mouse?.leftButton.wasPressedThisFrame==true);
            bool again=result && (keys?.enterKey.wasPressedThisFrame==true || pad?.buttonSouth.wasPressedThisFrame==true);
            if(!swap && !again) return;
            changingMap=handled=true;
            StyxVoyage.Switch(again || !voyage);
        }

        partial void DrawTravel()
        {
            Box(Travel.x,Travel.y,Travel.width,Travel.height,travelHover?Gold:Ink);
            Box(Travel.x,Travel.y,4,Travel.height,Gold);
            Mid(Travel.x,Travel.y,Travel.width,Travel.height,
                voyage?"F2    /    MOUNT OLYMPUS":"F2    /    CHARON'S CROSSING",22,travelHover?Ink:Gold);
            Text(1129,769,420,34,voyage?"DRIVE THE FERRY TO THE RED ARCH":"CLAIM THE SACRED POINT",24,Gold,true);
            Text(1129,807,420,36,voyage?"Stay in the ring. Enemies block the crossing.":"Hold the temple until your team reaches 100%.",16,Paper);
        }

        partial void FerryFocus(ref Vector3 center,ref Color color)
        {
            if(!voyage) return;
            var race=voyage.Race;
            center=new Vector3(0,0,race.Position);
            color=race.Contested?Gold:race.Red>0?Coral:Aqua;
        }

        partial void DrawObjective(ref bool finished)
        {
            if(!voyage) return;
            var r=voyage.Race;
            if(r.Finished)
            {
                finished=true;
                Box(-left,-top,1600+2*left,900+2*top,new Color(.018f,.028f,.072f,.76f));
                Box(450,288,700,321,Ink);
                Box(450,288,700,4,Gold);
                Mid(450,316,700,38,"C H A R O N ' S    C R O S S I N G",17,Gold);
                bool win=r.State==FerryRace.Phase.BlueWin, draw=r.State==FerryRace.Phase.Draw;
                Mid(450,358,700,98,draw?"DRAW":win?"VICTORY":"DEFEAT",60,draw?Paper:win?Aqua:Coral);
                Mid(450,459,700,38,Mathf.Abs(r.Position)>=FerryRace.Gate?"FERRY DELIVERED":
                    draw?"THE STYX REMAINS UNCLAIMED":"THE CROSSING IS DECIDED",18,Pale);
                Mid(450,533,700,42,"ENTER    /    REMATCH                 F2    /    OLYMPUS",17,Gold);
                return;
            }

            bool extra=r.State==FerryRace.Phase.Overtime;
            int clock=Mathf.CeilToInt(r.Clock);
            Color accent=r.Contested?Gold:r.Blue>0?Aqua:r.Red>0?Coral:Paper;
            string status=r.Contested?"CONTESTED":r.Blue>0?"ADVANCING":r.Red>0?"PUSH BACK":"ESCORT";
            if(voyage.Escorting && !r.Contested) status="ESCORTING";
            string time=clock/60+":"+(clock%60).ToString("00");
            Box(487,21,626,106,Ink);
            Box(487,21,168,3,Aqua);
            Box(945,21,168,3,Coral);
            Box(655,21,290,3,extra?Gold:Slate);
            Mid(499,28,162,32,"BLUE    "+r.Blue,17,Aqua);
            Mid(939,28,162,32,r.Red+"    RED",17,Coral);
            Mid(659,27,282,34,(extra?"OT    ":"")+time+"    /    "+status,22,accent);
            float t=.5f+.5f*r.Position/FerryRace.Gate;
            Box(526,72,548,6,Slate);
            Box(526,68,4,14,Aqua);
            Box(1070,68,4,14,Coral);
            Box(798,68,4,14,Pale);
            Box(526+548*Mathf.Min(t,.5f),72,548*Mathf.Abs(t-.5f),6,r.Position>=0?Aqua:Coral);
            Star(526+548*t,75,16,accent);
            string tip=(FerryRace.Gate-r.Position).ToString("0.0")+" m TO RED GATE";
            if(extra) tip=r.Fuse<FerryRace.Grace ? "OVERTIME FUSE    "+r.Fuse.ToString("0.0")+" s" :
                "OVERTIME    /    TAKE THE LEAD";
            Mid(513,90,574,28,tip,17,Gold);
            if(!Living || !hud.heroManager || !hud.heroManager.playerCamera || voyage.Escorting) return;
            var eye=hud.heroManager.playerCamera;
            var target=new Vector3(0,3.4f,r.Position);
            var pos=eye.WorldToScreenPoint(target);
            if(pos.z<0) { Mid(621,146,358,32,"TURN AROUND    /    FERRY",15,Gold); return; }
            float x=Mathf.Clamp(pos.x/scale-left,102,1498);
            float y=Mathf.Clamp((Screen.height-pos.y)/scale-top,158,688);
            int metres=Mathf.RoundToInt(Vector3.Distance(eye.transform.position,target));
            if(Mathf.Abs(x-800)<106 && Mathf.Abs(y-450)<65) y=376;
            Box(x-83,y-15,166,30,Glass);
            Mid(x-83,y-15,166,30,"FERRY    "+metres+" m",18,accent);
        }
    }
}
