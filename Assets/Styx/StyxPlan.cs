using System;
using System.Collections.Generic;
using System.Numerics;
using static System.Math;

namespace OlympusDawn.Styx
{
    internal enum Stone
    {
        Slate, Onyx, Shale, Marble, Gilt, Brass, Jade, River, Soul, Ember, Blue, Red, Rune, Cinder
    }

    /// <summary>Geometry in world metres. Physics and navigation consume the same solid boxes.</summary>
    internal sealed partial class StyxPlan
    {
        internal static readonly string[] Colors = {
            "53637A","192035","303852","D7C7AC","FFC567","AA6551","116568",
            "137D87","76FFE4","FF693B","2CE6FF","FD455D","FFE8A0","633449" };
        internal struct Solid
        {
            public Vector3 Center, Size;
            public Quaternion Rotation;
            public bool Walk;
        }
        internal readonly List<Solid> Solids = new List<Solid>();
        internal readonly List<Vector3> Spawns = new List<Vector3>();
        internal readonly Dictionary<Stone,List<Vector3>> Faces = new Dictionary<Stone,List<Vector3>>();
        static readonly Vector3 X=Vector3.UnitX, Y=Vector3.UnitY, Z=Vector3.UnitZ;
        const float Pi=(float)PI;
        const Stone Dark=Stone.Onyx, Gold=Stone.Gilt, Pale=Stone.Marble, Rock=Stone.Shale;
        static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);
        static Vector3 Rad(float a) => V((float)Cos(a),0,(float)Sin(a));
        static Quaternion Turn(Vector3 axis,float angle) => Quaternion.CreateFromAxisAngle(axis,angle);
        static Vector3 At(Vector3 p,Quaternion q) => Vector3.Transform(p,q);

        void Tri(Stone m, Vector3 a, Vector3 b, Vector3 c)
        {
            if(!Faces.TryGetValue(m,out var v)) Faces[m]=v=new List<Vector3>();
            v.Add(a); v.Add(b); v.Add(c);
        }
        void Quad(Stone m,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            Tri(m,a,b,c); Tri(m,c,d,a);
        }
        void SolidBox(Vector3 at,Vector3 size,Quaternion rotation,bool walk)
        {
            Solids.Add(new Solid {Center=at,Size=size,Rotation=rotation,Walk=walk});
        }
        void Box(Stone m,Vector3 p,Vector3 size,bool solid=false,bool walk=false,Quaternion q=default)
        {
            if(q==default) q=Quaternion.Identity;
            var x=At(X,q)*size.X*.5f; var y=At(Y,q)*size.Y*.5f; var z=At(Z,q)*size.Z*.5f;
            Quad(m,p+x-y-z,p+x+y-z,p+x+y+z,p+x-y+z);
            Quad(m,p-x-y+z,p-x+y+z,p-x+y-z,p-x-y-z);
            Quad(m,p-x+y+z,p+x+y+z,p+x+y-z,p-x+y-z);
            Quad(m,p-x-y-z,p+x-y-z,p+x-y+z,p-x-y+z);
            Quad(m,p-x-y+z,p+x-y+z,p+x+y+z,p-x+y+z);
            Quad(m,p+x-y-z,p-x-y-z,p-x+y-z,p+x+y-z);
            if(solid) SolidBox(p,size,q,walk);
        }
        void Spire(Stone m,Vector3 p,float low,float high,float height,int sides=8)
        {
            var end=p+Y*height;
            for(int i=0;i<sides;i++)
            {
                var a=Rad(2*Pi*i/sides); var b=Rad(2*Pi*(i+1)/sides);
                Quad(m,p+low*a,end+high*a,end+high*b,p+low*b);
                Tri(m,end,end+high*b,end+high*a);
                Tri(m,p,p+low*a,p+low*b);
            }
        }
        void Ring(Stone m,Vector3 p,float r,float w,int n,float fraction=1)
        {
            for(int i=0;i<n;i++)
            {
                var a=Rad(2*Pi*i/n); var b=Rad(2*Pi*(i+fraction)/n);
                Quad(m,p+a*r,p+b*r,p+b*(r+w),p+a*(r+w));
            }
        }
        void Platform(float x,float z,float y,float w,float length)
        {
            Box(Stone.Slate,V(x,y-.6f,z),V(w,1.2f,length),true,true);
            if(y>0)
            {
                for(int i=-8;i<=8;i++)
                    Box(Rock,V(x,y+.003f,z+i*2),V(w,.006f,.037f));
                for(int i=-1;i<=1;i++)
                    Box(Rock,V(x+i*2.25f,y+.004f,z),V(.033f,.007f,length));
                for(int i=-7;i<=7;i++)
                    Box(Stone.Brass,V(x,y+.013f,z+i*2+1),V(.21f,.014f,.21f),q:Turn(Y,Pi/4));
            }
            Box(Rock,V(x,y-2.05f,z),V(w-.35f,1.8f,length-.35f));
            for(int d=-1; d<=1; d+=2)
                Box(Stone.Brass,V(x+d*(w*.5f-.14f),y+.006f,z),V(.08f,.01f,length));
        }
        void Ramp(Vector3 start, Vector3 end,float width)
        {
            var v=end-start;
            var side=Vector3.Normalize(Vector3.Cross(Y,v));
            var q=Turn(side,-(float)Atan2(v.Y,Sqrt(v.X*v.X+v.Z*v.Z)))*
                  Turn(Y,(float)Atan2(v.X,v.Z));
            var mid=(start+end)*.5f;
            var normal=At(Y,q);
            Box(Stone.Slate,mid-normal*.36f,V(width,.72f,v.Length()),true,true,q);
            for(int i=-3;i<=3;i++)
            {
                var line=mid+normal*.011f+v*(i*.13f);
                Box(Rock,line,V(width-.29f,.02f,.047f),q:q);
                for(int sign=-1;sign<=1;sign+=2)
                    Box(Stone.Brass,line+side*sign*(width*.5f-.35f),V(.29f,.025f,.11f),q:q);
            }
            for(int d=-1; d<=1;d+=2)
                Box(Gold,mid+side*(width*.5f-.13f)+normal*.012f,V(.065f,.02f,v.Length()),q:q);
        }
        void Cover(Vector3 p,float w,float h,float depth)
        {
            var size=V(w,h,depth);
            Box(Rock,p+Y*(h*.5f),size,true);
            Box(Stone.Brass,p+Y*(h-.18f),V(w+.04f,.07f,depth+.04f));
            Box(Pale,p+Y*(h-.044f),V(w+.07f,.09f,depth+.07f));
            if(w>2.5f && w<=8)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    var mark=p+Z*(depth*.5f+.015f)*side+Y*(h*.45f);
                    float r=Min(.74f,h*.34f);
                    Box(Dark,mark,V(w-.46f,h*.61f,.04f));
                    Box(Stone.Brass,mark,V(r,r,.08f),q:Turn(Z,Pi/4));
                    Box(Rock,mark,V(.76f*r,.76f*r,.11f),q:Turn(Z,Pi/4));
                    Box(Gold,mark,V(.19f*r,1.25f*r,.14f));
                    for(int wing=-1;wing<=1;wing+=2)
                    for(int step=0;step<3;step++)
                    {
                        float span=(w*.45f-r)*(.9f-.18f*step);
                        var middle=mark+wing*X*(r*.84f+span*.5f)+Y*(.25f-step*.25f)*r;
                        Box(Gold,middle,V(span,.05f,.09f));
                    }
                }
            }
            for(int j=-1;j<=1;j+=2)
            {
                var a=p+X*j*(w*.5f-.13f);
                Box(Dark,a+Y*(h*.45f),V(.19f,h*.9f,depth+.08f));
                Box(Gold,a+Y*.14f,V(.22f,.25f,depth+.1f));
            }
        }

        /// <summary>Two rear courts, a shallow river road and mirrored high galleries.</summary>
        internal void Arena()
        {
            Platform(0,0,0,18,68);
            Box(Stone.River,V(0,.012f,0),V(3.4f,.02f,68));
            Box(Stone.River,V(0,-3.5f,0),V(360,.2f,360));
            for(int i=-16;i<=16;i++)
            {
                foreach(int d in new[]{-1,1})
                {
                    for(int j=0;j<3;j++)
                        Box(Rock,V(d*(3.3f+2.15f*j+(i%2==0 ? .5f : 0)),.004f,2*i+1),V(.025f,.008f,2));
                    Box(Rock,V(5.4f*d,.005f,2*i),V(7.2f,.009f,.035f));
                    Box(Stone.Brass,V(d*1.83f,.015f,2*i),V(.18f,.025f,1.97f));
                    Box(Stone.Soul,V(d*2.04f,.014f,2*i),V(.043f,.018f,1.42f));
                    Box(Gold,V(d*2.32f,.01f,2*i),V(.19f,.014f,.19f),q:Turn(Y,Pi/4));
                }
            }
            Ring(Gold,Y*.038f,4.95f,.12f,64,.87f);
            for(int d=-1;d<=1;d+=2)
            {
                var team=d<0 ? Stone.Blue : Stone.Red;
                Platform(0,39*d,0,38,10);
                Platform(13.5f*d,0,3,9,34);
                Platform(13.5f*d,-30,0,9,8);
                Platform(13.5f*d,30,0,9,8);
                for(int j=-2;j<=2;j++) Spawns.Add(V(3*j,.065f,40*d));
                Cover(V(0,0,35*d),8,3.85f,1.15f);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    // Lit arrows on the back of the spawn screen point to both exits.
                    for(int j=0;j<3;j++)
                    for(int slope=-1;slope<=1;slope+=2)
                        Box(team,V(sign*(2.19f+.46f*j),1.75f+slope*.2f,d*35.66f),
                            V(.56f,.071f,.045f),q:Turn(Z,-sign*slope*Pi/4));
                }
                for(int j=-1;j<=1;j+=2)
                {
                    Ramp(V(j*13.5f,0,26*d),V(j*13.5f,3,17*d),8.9f);
                    Cover(V(12*j,0,36*d),5,2.4f,1.35f);
                    Cover(V(j*6.8f,0,23*d),3.2f,2.65f,1.65f);
                    Cover(V(j*5.7f,0,11*d),3.5f,1.42f,1.25f);
                    Cover(V(j*13.4f,3,10*d),3.4f,1.35f,1.35f);
                    Pillar(V(j*6.9f,0,5.6f*d),6.3f,.84f,Stone.Soul,true);
                    Pillar(V(j*16.8f,3,14*d),7,.85f,team,true);
                    Cover(V(18.4f*j,0,39*d),1,2,9.8f);
                    Cover(V(17.65f*j,3,6*d),.65f,1.05f,8.2f);
                    Cover(V(10*j,3,13.6f*d),1.2f,1.02f,5.9f);
                }
                Cover(V(0,0,43.6f*d),37,4,.8f);
                Ramp(V(3.1f*d,0,0),V(9*d,3,0),5);
                // A wall supports the narrow end of each ramp. The top meets the gallery at x=9.
                Box(Rock,V(8.62f*d,1.02f,0),V(.78f,2.04f,4.98f),true);
                Cover(V(15.7f*d,3,0),1.5f,2.4f,4);
                Gate(d,team);
            }
            Environs();
        }
    }
}
