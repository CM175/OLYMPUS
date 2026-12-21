using System.Numerics;
using static System.Math;

namespace OlympusDawn.Styx
{
    internal sealed partial class StyxPlan
    {
        void Pillar(Vector3 p,float h,float r,Stone flame,bool solid)
        {
            if(solid) SolidBox(p+Y*(h*.5f),V(1.85f*r,h,1.85f*r),Quaternion.Identity,false);
            Spire(Dark,p,r*1.08f,r*.9f,h*.12f);
            Spire(Rock,p+Y*(h*.12f),r*.86f,r*.68f,h*.76f,12);
            for(int i=0;i<12;i++)
            {
                float a=i*Pi/6;
                var axis=Rad(a);
                Box(i%3==0 ? Gold : Dark,p+axis*(r*.78f)+Y*h*.48f,
                    V(r*.083f,h*.62f,.055f),q:Turn(Y,-a)*Turn(Z,.034f));
            }
            Spire(Stone.Brass,p+Y*(h*.865f),r*.8f,r*1.12f,h*.1f);
            Spire(Gold,p+Y*(h*.10f),r*.97f,r*.97f,.11f);
            Spire(Gold,p+Y*(h*.86f),r*.87f,r*.87f,.1f);
            Box(Dark,p+Y*(h-.16f),V(2.25f*r,.32f,2.25f*r));
            Spire(flame,p+Y*h,r*.69f,r*.32f,.31f);
            Spire(flame,p+Y*(h+.3f),r*.34f,.03f,1.15f);
            for(int i=0;i<7;i++)
            {
                var point=p+Y*(h+.73f+.39f*(i%5))+Rad(i*1.51f)*r*.41f;
                float span=.066f+i*.009f;
                Box(i%2==0 ? flame : Gold,point,V(span,span,span),q:Turn(Z,Pi/4));
            }
        }

        void Gate(int side,Stone team)
        {
            var o=Z*(FerryRace.Gate*side);
            Ring(team,o+Y*.042f,3.75f,.15f,48,.85f);
            foreach(int d in new[]{-1,1})
            {
                var foot=o+X*(5.5f*d);
                Pillar(foot,7.8f,1.05f,team,true);
                var standard=foot+Z*(-side*1.24f)+Y*5.9f;
                Box(team,standard,V(1.58f,3.8f,.085f));
                Box(Dark,standard,V(1.33f,3.65f,.1f));
                Box(Gold,standard+Y*1.9f,V(2,.1f,.13f));
                Box(team,standard,V(.8f,.8f,.12f),q:Turn(Z,Pi/4));
                Box(Dark,standard,V(.54f,.54f,.14f),q:Turn(Z,Pi/4));
                Box(Gold,standard,V(.1f,1.94f,.16f));
                for(int i=0;i<3;i++)
                    Box(team,standard-Y*(1.32f+i*.16f),V(1.16f-i*.22f,.068f,.13f));
            }
            Arch(o+Y*7.7f,5.5f,team);
            for(int d=-1;d<=1;d+=2)
            {
                // A ceremonial facade framing the rear of each spawn court.
                var wall=V(d*9.5f,0,44.7f*side);
                for(int i=-2;i<=2;i++) Pillar(wall+X*(3.8f*i),11,1.35f,team,false);
                Box(Dark,wall+Y*11,V(19,1.5f,3.5f));
                Box(Gold,wall+Y*11.5f,V(19,.18f,3.62f));
                Box(Stone.Cinder,wall+Z*side*2+Y*6,V(19,12,1.2f));
            }
        }
        void Arch(Vector3 o,float radius,Stone team)
        {
            for(int i=0;i<21;i++)
            {
                float a=Pi*(i+.5f)/21;
                var q=Turn(Z,a);
                var u=At(X,q);
                Box(i==10 ? Gold : Rock,o+u*radius,V(1.2f,radius*.153f,1.78f),q:q);
                Box(team,o+u*(radius-.58f),V(.15f,radius*.151f,1.85f),q:q);
                Box(Stone.Brass,o+u*(radius+.54f),V(.14f,radius*.17f,1.92f),q:q);
            }
            var mid=o+Y*radius;
            Box(Gold,mid,V(1.92f,1.92f,2),q:Turn(Z,Pi/4));
            Box(Dark,mid,V(1.5f,1.5f,2.11f),q:Turn(Z,Pi/4));
            Box(team,mid,V(.92f,.92f,2.19f),q:Turn(Z,Pi/4));
            for(int i=-3;i<=3;i++)
            {
                var p=mid+X*(i*.92f)+Y*.25f;
                Spire(Gold,p,.27f,.025f,3.5f-.73f*Abs(i));
            }
        }
        void Environs()
        {
            for(int d=-1;d<=1;d+=2)
            {
                for(int k=-3;k<=3;k++)
                {
                    var p=V(23*d,-5,14*k);
                    Pillar(p,17+(k%2==0?2:0),1.75f,Stone.Ember,false);
                    Box(Stone.Cinder,p+Y*7,V(4.1f,12,4.1f));
                    for(int i=0;i<5;i++)
                    {
                        var a=p+V(d*(5+i%2*2),0,(i-2)*2.6f);
                        Spire(Stone.Jade,a,1.6f,.14f,8+((i+4)*(k+4))%7,6);
                    }
                    if(k==3) continue;
                    for(int i=0;i<36;i++)
                    {
                        float t=i/35f;
                        var hook=p+Z*14*t+Y*(16-16*t*(1-t));
                        Box(i%2==0 ? Gold : Stone.Brass,hook,V(.165f,.18f,.68f),
                            q:Turn(X,(float)Atan(1.14f-2.28f*t)));
                        if(i%6==3)
                        {
                            Box(Gold,hook-Y*.58f,V(.048f,1.16f,.048f));
                            Spire(Stone.Ember,hook-Y*1.68f,.26f,.12f,.59f);
                        }
                    }
                }
            }
            for(int i=0;i<90;i++)
            {
                float angle=2*Pi*i/90;
                var p=Rad(angle)*(63+i*17%30)-Y*7;
                float height=10+i*13%33;
                Spire(i%3==0 ? Stone.Cinder : Dark,p,9,.57f,height,6);
                if(i%5==0)
                {
                    Spire(Gold,p+Y*height,1,.01f,6);
                    Spire(Stone.Ember,p+Y*(height-3),1.5f,1.28f,.75f);
                }
            }
        }

        /// <summary>A collision-free spectral skiff with a gilded keel and suspended obol.</summary>
        internal void Ferry()
        {
            for(int j=0;j<2;j++)
            {
                var paint=j==0 ? Dark : Gold;
                for(int i=-4;i<4;i++)
                {
                    Vector3 Hull(int k,int edge,float height)
                    {
                        float f=k/4f;
                        return V(edge*(.72f+height*.52f)*(1-.95f*f*f),
                            .19f+height+.54f*f*f, k*.615f);
                    }
                    float a=j==0?0:.42f, b=j==0?.42f:.51f;
                    foreach(int d in new[]{-1,1})
                    {
                        int n=d>0 ? i : i+1;
                        Quad(paint,Hull(n,d,a),Hull(n,d,b),Hull(n+d,d,b),Hull(n+d,d,a));
                    }
                    Quad(j==1?Stone.Brass:Dark,Hull(i,-1,b),Hull(i+1,-1,b),Hull(i+1,1,b),Hull(i,1,b));
                    if(j==0) Quad(Dark,Hull(i,1,a),Hull(i+1,1,a),Hull(i+1,-1,a),Hull(i,-1,a));
                }
            }
            foreach(int d in new[]{-1,1})
            {
                Spire(Gold,V(0,.73f,d*2.42f),.16f,.06f,1.08f);
                Box(Stone.Rune,V(0,1.88f,2.42f*d),V(.29f,.29f,.29f),q:Turn(Z,Pi/4));
                for(int i=-1;i<=1;i++)
                    Box(Stone.Brass,V(d*1.28f,.45f,i*.83f),V(1.35f,.067f,.12f),q:Turn(Z,-d*.48f));
            }
            Spire(Dark,Y*.69f,.42f,.28f,.33f);
            Spire(Gold,Y*1.01f,.31f,.56f,.21f,12);
            Spire(Stone.Soul,Y*1.22f,.39f,.1f,.34f,12);
            for(int i=0;i<28;i++)
            {
                float a=2*Pi*i/28;
                var q=Turn(Z,a);
                Box(Gold,Y*2.35f+At(X,q)*.66f,V(.092f,.177f,.11f),q:q);
            }
            Box(Stone.Rune,Y*2.35f,V(.58f,.58f,.22f),q:Turn(Z,Pi/4));
            Box(Stone.Soul,Y*2.35f,V(.12f,1.01f,.25f));
        }
        internal void Aura()
        {
            Ring(Stone.Rune,Y*.059f,FerryRace.Radius-.13f,.13f,96);
            Ring(Stone.Rune,Y*.06f,FerryRace.Radius-.36f,.072f,48,.57f);
        }
    }
}
