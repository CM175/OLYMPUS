using System;
using System.Numerics;
using static System.Math;

namespace OlympusDawn
{
    internal sealed partial class Sculpture
    {
        void Rod(Finish f, Vector3 a, Vector3 b, float radius, float tip)
        {
            Vector3 d=Vector3.Normalize(b-a);
            Vector3 u=Vector3.Normalize(Vector3.Cross(Abs(d.X)>.94f ? Y : X,d));
            Vector3 v=Vector3.Cross(d,u);
            Vector3 Side(float t) => u*(float)Cos(t)+v*(float)Sin(t);
            for(int i=0;i<10;i++)
            {
                Vector3 p=Side(i*Tau/10), q=Side((i+1)*Tau/10);
                Quad(f,a+p*radius,a+q*radius,b+q*tip,b+p*tip);
                Triangle(f,a,a+q*radius,a+p*radius);
                Triangle(f,b,b+p*tip,b+q*tip);
            }
        }

        void Spearhead(Vector3 from, Vector3 tip, float width, Finish edge)
        {
            var neck = Vector3.Lerp(from,tip,.26f);
            var axis = Vector3.Normalize(Vector3.Cross(tip-from,Z));
            if (float.IsNaN(axis.X)) axis=X;
            var ridge = Vector3.Normalize(Vector3.Cross(axis,tip-from));
            Vector3 a=neck+axis*width, b=neck+ridge*width*.47f;
            Vector3 c=neck-axis*width, d=neck-ridge*width*.47f;
            foreach(var v in new[] { a,c })
            {
                Vector3 left=v==a?b:d, right=v==a?d:b;
                Triangle(edge,tip,left,v); Triangle(Ivory,tip,v,right);
                Triangle(Bronze,from,v,left); Triangle(Gold,from,right,v);
            }
        }
        void Grip(Vector3 fist,int side,Finish glow)
        {
            var wrist=V(.244f*side,-.225f,.236f);
            var arm=Vector3.Lerp(wrist,fist,.68f);
            Rod(Night,wrist,fist,.065f,.041f);
            Rod(Bronze,wrist,arm,.068f,.049f);
            Rod(Gold,arm,Vector3.Lerp(wrist,fist,.77f),.054f,.053f);
            Rod(glow,Vector3.Lerp(wrist,fist,.51f),Vector3.Lerp(wrist,fist,.558f),.057f,.056f);
            Rod(Night,fist-Y*.039f,fist+Y*.036f,.046f,.038f);
            for(int i=0;i<4;i++)
                Block(i==1?Gold:Finish.Lapis,fist+V(-.019f*side,.015f*i-.025f,-.026f),V(.042f,.012f,.027f));
        }
        void Bow(Vector3 fist,Finish glow)
        {
            var nock=V(-.054f,-.088f,.24f);
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 end=fist;
                for(int i=1;i<=9;i++)
                {
                    float t=i/9f;
                    var next=fist+V(-s*.055f*t,s*.39f*t,.071f*(float)Sin(t*3.8f)-.076f*t);
                    Rod(i%3==0 ? Gold : Night,end,next,.025f-i*.00145f,.024f-i*.00145f);
                    end=next;
                }
                Rod(glow,end,nock,.0016f,.0016f);
            }
            Vector3 arrow=V(-.22f,-.093f,.78f);
            Rod(Gold,nock,arrow,.005f,.005f);
            Spearhead(arrow,arrow+V(-.026f,.006f,.105f),.025f,glow);
        }
        /// <summary>Art only. Draw a weapon in camera-local metres with no physics components.</summary>
        public void Weapon(string hero)
        {
            anchor=Vector3.Zero;
            orientation=Quaternion.Identity;
            Vector3 fist=V(.208f,-.129f,.399f);
            var glow=hero=="Apollo" || hero=="Minotaur" || hero=="Achillies" || hero=="Achilles"
                ? Finish.Sun : hero=="Hades" ? Finish.Vermilion : Finish.Cyan;
            if(hero=="Apollo" || hero=="Artemis")
            {
                var bowHand=V(-.158f,-.10f,.483f);
                Grip(bowHand,-1,glow); Bow(bowHand,glow);
                return;
            }
            Grip(fist,1,glow);
            if(hero=="Hermes")
            {
                Grip(fist-X*.416f,-1,glow);
                for(int side=-1;side<=1;side+=2)
                {
                    var p=V(.208f*side,-.129f,.399f);
                    var axis=V(-side*.15f,.76f,.63f);
                    Rod(Night,p-axis*.101f,p+axis*.084f,.017f,.022f);
                    var h=p+axis*.077f;
                    Rod(Gold,h-X*.062f,h+X*.062f,.012f,.012f);
                    Spearhead(h,h+axis*.225f,.035f,glow);
                }
                return;
            }
            if(hero=="Zeus")
            {
                Grip(V(-.19f,-.151f,.4f),-1,glow);
                var v=fist;
                for(int i=0;i<6;i++)
                {
                    var w=fist+V(i%2==0?-.073f:.014f,.043f*(i+1),.043f*(i+1));
                    Rod(i%2==0 ? glow : Finish.Sun,v,w,.022f-i*.0028f,.019f-i*.0029f);
                    if(i==2 || i==4) Rod(glow,w,w+V(.033f,.08f,.007f),.008f,.001f);
                    v=w;
                }
                return;
            }
            bool shield=hero=="Achillies" || hero=="Achilles";
            var axis2=Vector3.Normalize(shield ? V(-.18f,.32f,1) : V(.04f,.64f,1));
            var crown=fist+axis2*(shield ? .445f:.365f);
            Rod(Night,fist-axis2*.2f,crown,.022f,.017f);
            for(int i=0;i<4;i++)
            {
                var ring=crown-axis2*(i*.031f);
                Rod(i==2?glow:Gold,ring-axis2*.023f,ring,.024f,.024f);
            }
            if(shield)
            {
                Spearhead(crown,crown+axis2*.29f,.058f,Gold);
                var p=V(-.328f,-.19f,.488f);
                Rod(Gold,p,p+Z*.046f,.183f,.195f);
                Rod(Night,p-Z*.012f,p,.165f,.165f);
                Rod(Bronze,p-Z*.022f,p-Z*.011f,.088f,.09f);
                Sunburst(p-Z*.026f,.038f,-1);
            }
            else if(hero=="Minotaur")
            {
                Rod(Gold,crown,crown+axis2*.085f,.047f,.04f);
                for (int side=-1;side<=1;side+=2)
                {
                    var tip = crown+X*(side*.135f);
                    Block(Bronze,crown+X*(side*.069f),V(.145f,.081f,.049f));
                    for(int i=-2;i<=2;i++)
                        Block(i%2==0 ? Gold : Ivory,tip+V(-side*i*i*.007f,i*.044f,0),V(.037f,.049f,.043f));
                }
            }
            else
            {
                for(int side=-1;side<=1;side++)
                {
                    if(side==0 && hero=="Hades") continue;
                    var neck=crown+V(side*.076f,.048f,.041f);
                    Rod(Gold,crown,neck,.018f,.013f);
                    Spearhead(neck,neck+axis2*(side==0 ? .195f:.139f),.029f,glow);
                }
            }
        }
    }
}
