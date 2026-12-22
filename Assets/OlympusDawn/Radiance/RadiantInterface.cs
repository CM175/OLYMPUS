using UnityEngine;

namespace OlympusDawn
{
    /// <summary>Atlas-based selection and loadout presentation, shared by the temple and the ferry.</summary>
    public sealed partial class DawnInterface
    {
        Font displayFont;
        Texture2D portraits, sigils, aura, wheel;
        RadiantRoster roster;
        static readonly string[] KitKeys={"LMB","E","Q","SHIFT","F","TRAIT"};
        internal static Color Ally=>Aqua;
        internal static Color Foe=>Coral;
        internal HeroManager Local=>hud?hud.heroManager:null;

        void LoadArt()
        {
            displayFont=Resources.Load<Font>("Radiance/BarlowCondensed_700Bold");
            portraits=Resources.Load<Texture2D>("Radiance/Portraits");
            sigils=Resources.Load<Texture2D>("Radiance/Sigils");
            aura=Resources.Load<Texture2D>("Radiance/Aura");
            wheel=Resources.Load<Texture2D>("Radiance/Orrery");
            roster=new RadiantRoster(this);
        }

        static Color Fade(Color c,float alpha) { c.a=Mathf.Clamp01(alpha); return c; }

        static void Image(Texture2D texture,Rect rect,Color tint,Rect uv)
        {
            if(!texture) return;
            GUI.color=tint;
            GUI.DrawTextureWithTexCoords(rect,texture,uv);
            GUI.color=Color.white;
        }

        static void Disk(Texture2D t,float x,float y,float diameter,Color c,float angle=0)
        {
            var before=GUI.matrix;
            if(angle!=0) GUIUtility.RotateAroundPivot(angle,new Vector2(x,y));
            Image(t,new Rect(x-diameter/2,y-diameter/2,diameter,diameter),c,new Rect(0,0,1,1));
            GUI.matrix=before;
        }

        void Portrait(int id,Rect dst,bool head)
        {
            if(id<0) return;
            float x=(id%4)*.25f, y=.5f-(id/4)*.5f;
            var uv=new Rect(x+.001f,y+.001f,.248f,.498f);
            if(head)
            {
                float mid=id==1 || id==2 || id==7?.496f:.501f;
                uv=new Rect(x+(mid-.207f)*.25f,y+.246f,.1035f,.166f);
            }
            Image(portraits,dst,Color.white,uv);
        }

        static int Mark(int id,int slot,Ability a)
        {
            if(slot==0 && id>=0) return id==1 ? 11 : id;
            switch(a.GetType().Name)
            {
                case "LightningBarrier": case "HoplonGuard": return 1;
                case "ShieldBash": return 8;
                case "FrontalArmor": return 22;
                case "LightningBolt": case "OlympianWrath": return 0;
                case "SpearThrow": case "StormArrow": return 20;
                case "ShadowStep": case "AmbushInvisibility": case "TrackThePrey": return 15;
                case "HymnOfRadiance": return 16;
                case "BattleCry": return 10;
                case "AchillesFury": return 17;
                case "TidalSurge": case "UntertowSurge": case "TidalWave": case "UndertowSurge": return 12;
                case "ReleaseTheKraken": return 23;
                case "Soulchain": case "SoulChain": return 14;
                case "Hellfire": case "HellFire": return 13;
                case "AscensionLeap": case "SkyCharge": case "HuntersLeap": return 10;
                case "ChariotOfTheSun": case "SolarBlind": return 7;
                case "GreatConstellation": case "MoonlightChase": return 18;
                case "MoonlightTrap": case "MoonlightTrapAbility": case "LabyrinthDomain": return 19;
                case "GroundSlam": case "EarthshakerHooves": return 21;
                case "MessengerOfTheGods": case "SonicBoom": return 22;
                case "BlinkDash": case "Charge": case "FleetFooted": return 8;
            }
            return slot==4 ? 17 : slot==3 ? 8 : slot==1 ? 11 : 9;
        }

        void Icon(int index,float x,float y,float s,Color tone)
        {
            Image(sigils,new Rect(x-s/2,y-s/2,s,s),tone,new Rect(index%6/6f,.75f-index/6*.25f,1f/6,.25f));
        }

        static void Diamond(float x,float y,float side,Color c)
        {
            var before=GUI.matrix;
            GUIUtility.RotateAroundPivot(45,new Vector2(x,y));
            Box(x-side*.5f,y-side*.5f,side,side,c);
            GUI.matrix=before;
        }

        void SelectScreen()
        {
            Hero hero=heroes[chosen];
            int id=Pantheon.Index(hero);
            Color color=Pantheon.Dye(id);
            Box(-left,-top,1600+2*left,900+2*top,Fade(Ink,.84f));
            Disk(aura,816,412,1050,Fade(color,.26f));
            Disk(wheel,818,409,652,Fade(Gold,.52f),Time.unscaledTime*2.6f);
            Disk(wheel,818,409,510,Fade(color,.36f),-Time.unscaledTime*3.4f);
            for(int j=0;j<24;j++)
            {
                float phase=Mathf.Repeat(.17f*j+.063f*Time.unscaledTime,1);
                Diamond(820+Mathf.Sin(j*3.87f+phase*.35f)*248,714-584*phase,j%3+2,Fade(Gold,.75f*Mathf.Sin(phase*Mathf.PI)));
            }
            Portrait(id,new Rect(548,69+Mathf.Sin(Time.unscaledTime*1.85f)*3,542,677.5f),false);
            Mid(536,691,564,108,NameOf(hero).ToUpperInvariant(),88,Paper);
            Mid(536,788,564,40,hero.role.ToUpperInvariant()+"     /     "+hero.health+" HP",26,color);
            Box(642,847,156,1,Gold); Diamond(818,847,9,Gold); Box(838,847,156,1,Gold);

            Star(79,76,29,Gold);
            Text(123,45,387,59,"O L Y M P U S",38,Paper,true);
            Box(53,125,471,1,Fade(Pale,.31f));
            Text(53,145,449,61,"CHOOSE YOUR HERO",44,Paper,true);
            Mid(551,35,535,30,locationName,20,Gold);
            Mid(551,66,535,41,modeName,28,Paper);

            for(int i=0;i<heroes.Count;i++)
            {
                var card=Card(i);
                int index=Pantheon.Index(heroes[i]);
                bool pick=chosen==i;
                var hue=Pantheon.Dye(index);
                float x=card.x,y=card.y;
                Box(x,y,card.width,card.height,pick?Gold:hover==i?Slate:Ink);
                Box(x,y,91,card.height,pick?Deep:Slate);
                Disk(aura,x+44,y+52,105,Fade(hue,.38f));
                Portrait(index,new Rect(x,y+10,91,94),true);
                Box(x,y,4,card.height,pick?Paper:hue);
                Text(x+102,y+21,125,40,NameOf(heroes[i]).ToUpperInvariant(),26,pick?Deep:Paper,true);
                Text(x+103,y+58,122,33,heroes[i].role,16,pick?Ink:Pale);
                if(pick) Diamond(x+213,y+15,9,Deep);
            }
            Box(LockIn.x,LockIn.y,LockIn.width,LockIn.height,hover==100?Paper:Gold);
            Mid(53,764,471,72,"DEPLOY    /    "+NameOf(hero).ToUpperInvariant(),30,Deep);
            Mid(53,842,471,39,"ARROWS    Select              ENTER    Confirm",16,Pale);

            Text(1128,145,419,61,"DIVINE ARSENAL",38,Paper,true);
            Box(1128,208,419,1,Fade(Pale,.4f));
            kitLine=0;
            KitRow(0,id,hero.primaryAttack);
            KitRow(1,id,hero.primaryAbility);
            KitRow(2,id,hero.secondaryAbility);
            KitRow(3,id,hero.mobilityAbility);
            KitRow(4,id,hero.ultimateAbility);
            KitRow(5,id,hero.passiveAbility);
            DrawTravel();
        }

        int kitLine;
        void KitRow(int slot,int id,Ability a)
        {
            if(!a) return;
            float y=223+kitLine++*86;
            Color hue=slot==4?Gold:Pantheon.Dye(id);
            Box(1128,y,419,78,Glass);
            Diamond(1169,y+39,41,Slate);
            Icon(Mark(id,slot,a),1169,y+39,36,hue);
            string title=Title(a);
            Text(1214,y+7,325,38,title,title.Length>23?21:26,Paper,true);
            string detail=slot==5?"PASSIVE":slot==4?"ULTIMATE":slot==0?"PRIMARY ATTACK":
                a is HoplonGuard guard?"BLOCK SHOTS "+guard.duration.ToString("0.#")+"s":
                a.GetType().Name=="BattleCry"?"DAMAGE BUFF":slot==3?"MOBILITY":"ABILITY";
            if(slot>0 && slot<4 && a.cooldown>0) detail+="     /     "+a.cooldown.ToString("0.#")+"s";
            Text(1214,y+43,320,25,slot==5?detail:KitKeys[slot]+"     "+detail,16,hue,true);
        }
    }
}
