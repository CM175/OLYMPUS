using System;
using System.Collections.Generic;
using System.Numerics;
using static System.Math;

namespace OlympusDawn
{
    // Pure geometry. Every three positions form one outward-facing triangle.
    internal enum Finish
    {
        None, Ivory, Stone, Vein, Bronze, Gold, Night, Lapis, Vermilion,
        Tile, Basalt, Cyan, Sun, Pine, Laurel, Seal, Sea
    }

    internal sealed partial class Sculpture
    {
        public readonly Dictionary<Finish, List<Vector3>> Surfaces = new Dictionary<Finish, List<Vector3>>();
        static readonly Vector3 X = Vector3.UnitX, Y = Vector3.UnitY, Z = Vector3.UnitZ;
        const float Tau = (float)(2 * PI);
        const Finish Gold = Finish.Gold, Night = Finish.Night, Ivory = Finish.Ivory, Bronze = Finish.Bronze;
        Vector3 anchor;
        Quaternion orientation = Quaternion.Identity;
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 Rad(float a) => X * (float)Cos(a) + Z * (float)Sin(a);
        static Quaternion Rot(Vector3 axis, float radians) => Quaternion.CreateFromAxisAngle(axis, radians);
        Vector3 World(Vector3 p) => anchor + Vector3.Transform(p, orientation);

        void Triangle(Finish m, Vector3 a, Vector3 b, Vector3 c)
        {
            if (!Surfaces.TryGetValue(m, out var points))
                Surfaces.Add(m, points = new List<Vector3>());
            points.Add(World(a)); points.Add(World(b)); points.Add(World(c));
        }
        void Quad(Finish m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Triangle(m, a, b, c);
            Triangle(m, c, d, a);
        }
        void Block(Finish m, Vector3 at, Vector3 sizes, Quaternion rotation = default)
        {
            if (rotation == default) rotation = Quaternion.Identity;
            var x = Vector3.Transform(X, rotation) * (sizes.X * .5f);
            var y = Vector3.Transform(Y, rotation) * (sizes.Y * .5f);
            var z = Vector3.Transform(Z, rotation) * (sizes.Z * .5f);
            Quad(m, at+x-y-z, at+x+y-z, at+x+y+z, at+x-y+z);
            Quad(m, at-x-y+z, at-x+y+z, at-x+y-z, at-x-y-z);
            Quad(m, at-x+y+z, at+x+y+z, at+x+y-z, at-x+y-z);
            Quad(m, at-x-y-z, at+x-y-z, at+x-y+z, at-x-y+z);
            Quad(m, at-x-y+z, at+x-y+z, at+x+y+z, at-x+y+z);
            Quad(m, at+x-y-z, at-x-y-z, at-x+y-z, at+x+y-z);
        }

        void Drum(Finish m, Vector3 at, float lower, float upper, float height, int n = 24)
        {
            var top = at + Y * height;
            for (int i = 0; i < n; i++)
            {
                var a = Rad(Tau * i / n); var b = Rad(Tau * (i+1) / n);
                Quad(m, at + lower*a, top + upper*a, top + upper*b, at + lower*b);
                Triangle(m, top, top + upper*b, top + upper*a);
                Triangle(m, at, at + lower*a, at + lower*b);
            }
        }
        void Inlay(Finish m, float r, float width, float y, int n = 72, float fraction = 1)
        {
            for (int i = 0; i < n; i++)
            {
                var a = Rad(Tau*i/n); var b = Rad(Tau*(i+fraction)/n);
                Quad(m, Y*y+a*r, Y*y+b*r, Y*y+b*(r+width), Y*y+a*(r+width));
            }
        }

        // Winged sun relief. The same motif appears on the pediments, towers and shields.
        void Sunburst(Vector3 p, float size, int side)
        {
            var normal = side * Z;
            for (int i = 0; i < 16; i++)
            {
                var q = Rot(Z, i * Tau/16);
                Vector3 ray = Vector3.Transform(X,q), edge = Vector3.Transform(Y,q);
                float r = (i % 2 == 0 ? .96f : .68f) * size;
                var v = p + ray * (size * .39f);
                Triangle(Gold, v-edge*(size*.07f*side), p+ray*r, v+edge*(size*.07f*side));
                var a = Vector3.Transform(X,Rot(Z,side*i*Tau/16));
                var b = Vector3.Transform(X,Rot(Z,side*(i+1)*Tau/16));
                Triangle(i%2 == 0 ? Finish.Sun : Gold, p + normal*(.09f*size), p+a*(size*.31f), p+b*(size*.31f));
            }
            for (int d = -1; d <= 1; d+=2)
                for (int i = 0; i < 4; i++)
                {
                    float length = (2.65f - .34f*i) * size;
                    Block(Gold, p + X * d * (size*1.15f + length*.5f) + Y * ((.38f - .23f*i)*size),
                          V(length, .09f*size, .025f), Rot(Z, d * .055f));
                }
        }
        void Column(float radius, float half)
        {
            foreach (int sign in new[] { -1, 1 })
            {
                float y = sign * (half - .17f);
                Drum(Bronze, Y*(y-.133f),radius*1.1f,radius*1.1f,.27f);
                Drum(Gold, Y*(y-.068f),radius*1.13f,radius*1.13f,.136f);
                Drum(Gold, Y*(sign*(half-.46f)-.023f),radius*1.04f,radius*1.04f,.046f);
            }
            for (int i = 0; i < 16; i++)
            {
                var angle = i * Tau/16;
                Block(Finish.Stone, Rad(angle) * radius * .998f, V(.037f, half*2-.98f, .057f), Rot(Y,-angle));
            }
        }
        void Frieze(Vector3 size)
        {
            bool front = size.X > size.Z;
            float length = Max(size.X,size.Z);
            float offset = Min(size.X,size.Z)*.5f + .012f;
            int side = (front ? anchor.Z : anchor.X) > 0 ? 1 : -1;
            if (!front) orientation *= Rot(Y, Tau/4);
            var p = Z * side * offset;
            if (!front) Garland(length, offset, side);
            else
            {
                int wing = anchor.Z > 0 ? 1 : -1;
                for (int d=-1;d<=1;d+=2)
                    Banner(d*(length*.5f-.7f), (offset+.185f)*wing, wing,
                           wing > 0 ? Finish.Vermilion : Finish.Lapis);
            }
            int repeats = Max(1, (int)(length/.84f));
            float cell = length / repeats;
            // Stepped Greek key band.
            for (int i = 0; i < repeats; i++)
            {
                Vector3 c = p + X*((i+.5f)*cell - length*.5f);
                void Bar(float x, float y, float w, float h) =>
                    Block(Gold, c + X*(x*cell) + Y*y, V(w*cell,h,.026f));
                Bar(-.45f,0,.07f,.49f);
                Bar(-.10f,.214f,.75f,.065f);
                Bar(.24f,.127f,.07f,.22f);
                Bar(.06f,.05f,.37f,.065f);
                Bar(-.17f,-.08f,.07f,.30f);
                Bar(.155f,-.214f,.69f,.065f);
            }
            foreach (int i in new[] {-1,1})
                Block(Gold,p + Y*(i*size.Y*.426f),V(length,.065f,.09f));
        }
        // Trailing leaves are kept against the outer faces of the beams, above the lanes.
        void Garland(float length, float offset, int side)
        {
            for(int cluster=0;cluster<3;cluster++)
            {
                float x = length*(cluster-1)*.39f;
                for(int strand=-3;strand<=3;strand++)
                {
                    int count = 3+(3-Abs(strand))*2+(strand*strand+cluster)%4;
                    for(int leaf=0;leaf<count;leaf++)
                    {
                        float w = .092f*(1f-.48f*leaf/count);
                        var center = V(x + strand*.155f + (float)Sin(leaf*.8f+strand)*.115f,
                                     .43f-leaf*.136f,side*(offset+.10f+.028f*(strand%2)));
                        var across = V(w,.036f*(leaf%3-1),.015f);
                        var mid = center + Z*(.07f*side);
                        var top = center+Y*.125f;
                        var tip = center-Y*.153f;
                        var left = center-across*side;
                        var right = center+across*side;
                        var m = (strand+leaf)%3==0 ? Finish.Pine : Finish.Laurel;
                        Triangle(m,mid,top,left);
                        Triangle(m,mid,left,tip);
                        Triangle(m,mid,tip,right);
                        Triangle(m,mid,right,top);
                    }
                }
            }
        }
        void Seal()
        {
            float y = .028f;
            Inlay(Gold,3.32f,.092f,y);
            Inlay(Finish.Sun,3.17f,.065f,y,48,.68f);
            Inlay(Bronze,2.78f,.15f,y,24,.92f);
            Inlay(Gold,2.59f,.045f,y);
            Inlay(Gold,.73f,.08f,y);
            Inlay(Finish.Sun,.5f,.084f,y);
            for (int j=0;j<16;j++)
            {
                float a=j*Tau/16;
                var tip=Rad(a)*(j%2==0 ? 2.48f : 1.88f);
                var c=Rad(a)*.9f;
                Triangle(Gold,Y*y+Rad(a-.15f)*1.12f,Y*y+c,Y*y+tip);
                Triangle(Finish.Sun,Y*y+c,Y*y+Rad(a+.15f)*1.12f,Y*y+tip);
            }
        }
        void Emblem()
        {
            int side = anchor.Z >= 0 ? 1 : -1;
            Sunburst(Z*side*.585f + Y*.76f, .74f, side);
            Block(Gold,V(0,.07f,side*.585f),V(13.6f,.105f,.051f));
        }
        void Banner(float x, float z, int side, Finish team)
        {
            var p = V(x,-.06f,z);
            Block(Gold,p+Y*.18f,V(1.43f,.10f,.12f));
            Block(team,p-Y*1.17f,V(1.13f,2.6f,.08f));
            for (int j=-1;j<=1;j+=2)
                Block(Gold,p-Y*1.19f+X*(j*.50f),V(.035f,2.51f,.10f));
            var emblem = p-Y*1.06f+Z*side*.052f;
            Block(Gold,emblem,V(.52f,.52f,.038f),Rot(Z,Tau/8));
            Block(Night,emblem+Z*side*.025f,V(.363f,.363f,.04f),Rot(Z,Tau/8));
            Block(Finish.Sun,emblem+Z*side*.054f,V(.115f,.48f,.04f),Rot(Z,-.22f));
            for(int j=0;j<2;j++)
                Block(Gold,p-Y*(2.24f-j*.11f),V(1.14f,.045f,.11f));
        }

        /// <summary>Returns the new finish for an existing renderer. Does not alter its transform or collider.</summary>
        internal Finish Dress(string name, Vector3 position, Vector3 size, Quaternion rotation)
        {
            anchor = position; orientation = rotation;
            if (name.Contains("_Rock")) return Finish.Basalt;
            int side = anchor.Z > 0 ? 1 : -1;
            Finish team = side > 0 ? Finish.Vermilion : Finish.Lapis;
            string family = name.Split('_')[0];
            Vector3 cap = Y * (size.Y*.5f);
            switch (family)
            {
                case "Tile":
                case "Bridge":
                    // Small inset joints avoid moiré from coplanar box tops.
                    var seam = family == "Bridge" ? Gold : Finish.Vein;
                    Block(seam,cap+V(0,.005f,-size.Z/2+.034f),V(size.X,.012f,.055f));
                    Block(seam,cap+V(-size.X/2+.034f,.005f,0),V(.055f,.012f,size.Z));
                    if (family == "Bridge")
                    {
                        for(int d=-1;d<=1;d+=2)
                            Block(Bronze,cap+V(d*2.13f,.009f,0),V(.095f,.016f,size.Z));
                        return Finish.Stone;
                    }
                    if (name.StartsWith("Tile_A_0_") || name.StartsWith("Tile_A_1_") ||
                        name.StartsWith("Tile_B_0_") || name.StartsWith("Tile_B_1_")) return team;
                    return Finish.Ivory;
                case "CenterIsland":
                    for(int i=-1;i<=1;i+=2)
                    {
                        Block(Bronze,cap+V(i*9.5f,.005f,0),V(.11f,.014f,size.Z));
                        Block(Bronze,cap+V(0,.005f,i*12.7f),V(size.X,.014f,.11f));
                    }
                    return Finish.Stone;
                case "Column":
                    if (name.EndsWith("_Shaft")) { Column(size.X*.5f,size.Y); return Ivory; }
                    Block(Gold,Vector3.Zero,V(size.X+.04f,.075f,size.Z+.04f));
                    return Finish.Stone;
                case "Pillar":
                    Column(size.X*.5f,size.Y); return Ivory;
                case "Stylobate":
                    Block(Gold,cap-Y*.079f,V(size.X+.015f,.043f,size.Z+.015f));
                    return name.EndsWith("_2") ? Ivory : Finish.Stone;
                case "Architrave": Frieze(size); return Night;
                case "Pediment": Emblem(); return Finish.Lapis;
                case "RoofSlope":
                    for (int d=-1; d<=1; d+=2)
                        Block(Gold,V(0,0,d*(size.Z*.5f+.015f)),V(size.X,.15f,.05f));
                    Block(Gold,V(Sign(anchor.X)*(size.X*.5f+.012f),0,0),V(.04f,.19f,size.Z));
                    for(int i=0;i<31;i++)
                        Block(Bronze, cap+V(0,0,(i-15)*size.Z/31),V(size.X,.065f,.064f));
                    return Finish.Tile;
                case "RoofRidge":
                    Block(Gold,Vector3.Zero,V(size.X+.02f,.15f,size.Z+.09f));
                    return Finish.Tile;
                case "ObjectiveRing": Seal(); return Finish.Seal;
                case "Wind":
                    Inlay(Finish.Sun,.58f,.1f,size.Y+.014f,12,.7f);
                    return Finish.Cyan;
                case "Ring": return Gold;
                case "SpawnWall":
                    Block(Gold,cap-Y*.225f,V(size.X+.029f,.12f,size.Z+.029f));
                    Block(team,-cap+Y*.56f,V(size.X+.03f,.48f,size.Z+.03f));
                    if (size.X>size.Z) Sunburst(Z*(-side*(size.Z*.5f+.028f)), .49f, -side);
                    return Night;
                case "TowerLeg":
                    Block(Gold,cap-Y*.72f,V(size.X+.025f,.23f,size.Z+.025f));
                    Block(Night,-cap+Y*.49f,V(size.X+.04f,.97f,size.Z+.04f));
                    return Ivory;
                case "TowerPlatform":
                    for(int i=-1;i<=1;i+=2) Banner(i*(size.X*.5f-.72f),side*(size.Z*.5f+.10f),side,team);
                    Block(Gold,Y*.02f,V(size.X+.064f,.13f,size.Z+.064f));
                    return Night;
                case "TowerStair": return Ivory;
                case "Deck": case "TowerParapet": case "Wall": case "Rail": case "Cover":
                case "ObjectiveCover": case "ObjectivePost":
                    Block(Gold,cap-Y*.148f,V(size.X+.035f,.075f,size.Z+.035f));
                    Block(Ivory,cap-Y*.043f,V(size.X+.048f,.095f,size.Z+.048f));
                    if (family=="ObjectivePost")
                        Block(Bronze,-cap+Y*.25f,V(size.X+.04f,.48f,size.Z+.04f));
                    return family=="TowerParapet" ? team : Night;
                case "Ramp": return Finish.Stone;
                case "CloudSea": return Finish.Sea;
                default: return Finish.None;
            }
        }

        /// <summary>Rocky islets, cypresses and remote shrines well beyond the walkable area.</summary>
        public void Horizon(float radius)
        {
            for (int i = 0; i < 14; i++)
            {
                float a = (i+.32f)*Tau/14;
                float r = 5 + (i*7%5)*1.3f;
                anchor = Rad(a)*(radius+(i*13%29)) + Y*(i*17%30-10);
                orientation = Rot(Y,-a+.42f);
                Drum(Finish.Basalt,Y*(-r*2.3f),r*.14f,r*.65f,r*1.65f,7);
                Drum(Finish.Vein,Y*(-r*.65f),r*.65f,r,.64f*r,9);
                Drum(Finish.Stone,Y*(-r*.04f),r,r*.99f,r*.07f,9);
                if(i%3 != 0)
                {
                    var top = r*.81f;
                    for(int j=-1;j<=1;j+=2)
                    for(int k=-1;k<=1;k++)
                        Drum(Ivory,V(k*.41f*r,0,j*.37f*r),r*.09f,r*.07f,top,10);
                    Block(Ivory,Y*top,V(r*1.3f,.105f*r,r*1.0f));
                    Block(Gold,Y*(top+r*.062f),V(r*1.34f,.045f*r,r*1.02f));
                    for(int j=-1;j<=1;j+=2)
                        Block(Finish.Tile,V(j*r*.32f,top+r*.19f,0),V(.70f*r,.10f*r,1.1f*r),Rot(Z,-j*.31f));
                }
                for(int j=0;j<7;j++)
                {
                    float h = r*(.36f+.14f*((i+3*j)%5));
                    var pos = Rad(j*.57f+i*1.37f)*(.73f*r);
                    Drum(Finish.Pine,pos,r*.055f,r*.117f,h*.4f,7);
                    Drum(Finish.Laurel,pos+Y*(h*.4f),r*.117f,.02f,h*.68f,7);
                }
            }
        }
    }
}
