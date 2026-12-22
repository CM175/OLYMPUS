using UnityEngine;

namespace OlympusDawn
{
    /// <summary>Local confirmation effects only read accepted damage, kit state and the equipped camera.</summary>
    public sealed partial class DawnInterface
    {
        float hitAt=-20, killAt=-20, castAt=-20, directionAt=-20;
        int damageTotal, gesture;
        Color hue;
        Vector3 incoming;
        string defeated, invocation;
        IMovementController movement;
        HeroManager lastManager;

        partial void FerryFocus(ref Vector3 center,ref Color color);
        internal void GetFocus(out Vector3 center,out Color color)
        {
            center=point?point.transform.position:Vector3.zero;
            color=point && point.isContested?Coral:Gold;
            FerryFocus(ref center,ref color);
        }

        internal bool Mine(GameObject source)=>source && Local &&
            (source==Local.gameObject || source.transform.IsChildOf(Local.transform));

        internal void Wounded(GameObject source)
        {
            if(!Local || !source || Mine(source)) return;
            incoming=source.transform.position-Local.transform.position;
            directionAt=Time.time;
        }

        internal void ConfirmedHit(int amount)
        {
            damageTotal=amount+(Time.time-hitAt<.24f?damageTotal:0);
            hitAt=Time.time;
        }

        internal void Defeated(Hero victim)
        {
            defeated=NameOf(victim).ToUpperInvariant();
            killAt=Time.time;
        }

        internal void Cast(int slot,int id,Ability ability)
        {
            if(slot==0 && Time.time-castAt<.38f && gesture!=0) return;
            gesture=slot;
            castAt=Time.time;
            invocation=Title(ability);
            hue=slot==4?Gold:Pantheon.Dye(id);
            if(weapon && slot>0) weapon.Gesture(slot);
        }

        void Feedback()
        {
            float hurt=Mathf.Clamp01(1-(Time.time-hitTime)/.38f);
            if(hurt>0)
            {
                for(int i=0;i<8;i++)
                {
                    Color c=Fade(Coral,.44f*hurt*(1-i/8f));
                    Box(-left+i*7,-top,7,900+2*top,c);
                    Box(1593+left-i*7,-top,7,900+2*top,c);
                    Box(-left,-top+i*7,1600+2*left,7,c);
                    Box(-left,893+top-i*7,1600+2*left,7,c);
                }
            }
            float time=Time.time-castAt;
            float fraction=Mathf.Clamp01(time/(gesture==4?.85f:gesture==0?.16f:.43f));
            var pivot=new Vector2(800,450);
            var before=GUI.matrix;
            if(fraction<1)
            {
                float d=gesture==0?109:gesture==4?440:190;
                Disk(wheel,800,450,d*(.58f+fraction),Fade(hue,(1-fraction)*.82f),fraction*30);
                if(gesture>0)
                {
                    Box(687,576,226,32,Fade(Ink,.86f*(1-fraction)));
                    Mid(687,576,226,32,invocation,19,Fade(hue,1-fraction));
                }
            }
            if(Time.time-directionAt<.62f)
            {
                float angle=Vector3.SignedAngle(Local.transform.forward,Vector3.ProjectOnPlane(incoming,Vector3.up),Vector3.up);
                GUIUtility.RotateAroundPivot(angle,pivot);
                Box(781,351,38,5,Ink);
                Box(782,352,36,3,Coral);
                Diamond(800,353,10,Coral);
                GUI.matrix=before;
            }
            float mark=Time.time-hitAt;
            float spread=12+6*(1-fraction);
            for(int j=0;j<4;j++)
            {
                GUIUtility.RotateAroundPivot(90,pivot);
                Box(798,444-spread,4,12,Ink);
                Box(799,445-spread,2,10,Paper);
            }
            GUI.matrix=before;
            Diamond(800,450,4,Gold);
            if(mark<.24f)
            {
                GUIUtility.RotateAroundPivot(45,pivot);
                for(int j=0;j<4;j++)
                {
                    GUIUtility.RotateAroundPivot(90,pivot);
                    Box(798,419+18*mark,4,12,Time.time-killAt<.24f?Coral:Gold);
                }
                GUI.matrix=before;
            }
            if(mark<.52f)
            {
                float y=396-42*mark;
                Mid(817,y+2,90,35,damageTotal.ToString(),27,Ink);
                Mid(817,y,90,35,damageTotal.ToString(),27,Gold);
            }
            if(Time.time-killAt<1.65f)
            {
                Box(655,631,290,40,Glass);
                Mid(655,631,290,40,"ELIMINATED    /    "+defeated,22,Paper);
                Box(655,670,290*Mathf.Clamp01(1-(Time.time-killAt)/1.65f),2,Coral);
            }
        }

        void CombatScreen(Hero hero,PlayerHealth health)
        {
            if(lastManager!=Local)
            {
                lastManager=Local;
                movement=Local.GetComponent<IMovementController>();
                hitTime=hitAt=castAt=directionAt=killAt=-20;
            }
            Feedback();
            int id=Pantheon.Index(hero);
            Color dye=Pantheon.Dye(id);
            float hp=Mathf.Clamp01(health.currentHealth/(float)Mathf.Max(1,health.maxHealth));
            Color life=hp<.3f?Coral:Aqua;
            Box(46,749,405,116,Ink);
            Box(46,749,106,116,Slate);
            Disk(aura,99,804,118,Fade(dye,.44f));
            Portrait(id,new Rect(48,755,102,103),true);
            Box(46,749,4,116,life);
            Text(172,757,260,31,NameOf(hero).ToUpperInvariant()+"     /     "+hero.role.ToUpperInvariant(),20,dye,true);
            Text(171,782,259,47,health.currentHealth+"  /  "+health.maxHealth,38,Paper,true);
            for(int j=0;j<10;j++)
            {
                Box(172+j*26,832,23,14,Slate);
                Box(172+j*26,832,23*Mathf.Clamp01(10*hp-j),14,life);
            }

            bool stun=movement!=null && movement.IsStunned;
            bool root=movement!=null && movement.IsRooted;
            if(stun || root)
            {
                Box(707,521,186,33,Ink);
                Mid(707,521,186,33,stun?"STUNNED":"ROOTED",21,Coral);
            }
            var a=hud.abilityManager;
            abilities[0]=a.primaryAbility; abilities[1]=a.secondaryAbility;
            abilities[2]=a.mobilityAbility; abilities[3]=a.ultimateAbility;
            bool locked=stun || !a.enabled || a.HasActiveExclusiveAbility();
            int used=0;
            for(int i=3;i>=0;i--)
            {
                Ability skill=abilities[i];
                if(!skill) continue;
                float seconds=Mathf.Max(0,skill.cooldown+skill.lastUsedTime-Time.time);
                float f=1-Mathf.Clamp01(seconds/Mathf.Max(.001f,skill.cooldown));
                if(i==3)
                {
                    var stats=hud.playerStats;
                    f=stats?Mathf.Clamp01(stats.currentUltimateCharge/Mathf.Max(1,stats.maxUltimateCharge)):0;
                }
                bool ready=!locked && seconds<=0 && !skill.isExecuting && (i!=3 || f>=1);
                string status=skill.isExecuting?"ACTIVE":seconds>0?seconds.ToString("0.0")+"s":
                    i==3 && f<1?Mathf.FloorToInt(f*100)+"%":locked?"LOCKED":"READY";
                if (skill is HoplonGuard guard && guard.isExecuting)
                {
                    f=Mathf.Clamp01(guard.Remaining/Mathf.Max(.01f,guard.duration));
                    status=guard.Remaining.ToString("0.0")+"s";
                }
                Color tone=ready?(i==3?Gold:dye):skill.isExecuting?Paper:Pale;
                int mark=Mark(id,i+1,skill);
                if(i==3)
                {
                    UltimateSeal(mark,f,tone,status,ready);
                    continue;
                }
                float x=1398-162*used++;
                Box(x,749,155,116,Ink);
                Box(x,749,155*f,4,tone);
                Icon(mark,x+33,790,42,tone);
                Box(x+66,766,73,25,ready?tone:Slate);
                Mid(x+66,766,73,25,Keys[i],18,ready?Deep:Paper);
                Mid(x+61,790,83,31,status,20,tone);
                string title=Title(skill);
                Mid(x+3,820,149,36,title,title.Length>19?14:title.Length>15?16:19,Paper);
            }
        }

        void UltimateSeal(int icon,float fill,Color color,string status,bool ready)
        {
            if(ready) Disk(aura,800,793,206,Fade(Gold,.57f+.12f*Mathf.Sin(Time.time*4)));
            Diamond(800,792,102,Ink);
            var matrix=GUI.matrix;
            for(int i=0;i<32;i++)
            {
                Box(796,721,8,7,i<fill*32?Gold:Slate);
                GUIUtility.RotateAroundPivot(11.25f,new Vector2(800,792));
            }
            GUI.matrix=matrix;
            Icon(icon,800,766,37,color);
            Mid(748,784,104,34,status,25,color);
            Box(781,821,38,25,ready?Gold:Slate);
            Mid(781,821,38,25,"F",19,ready?Ink:Paper);
        }
    }
}
