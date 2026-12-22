using System.Collections.Generic;
using UnityEngine;

namespace OlympusDawn
{
    internal enum Rite { Impact, Bolt, Arc, Arrow, Wave, Anchor, Flash, Hymn, Apex, Hidden }

    /// <summary>One bounded, camera-facing mesh for cast flourishes. The game's projectile and telegraph prefabs retain authority.</summary>
    internal sealed class Rites
    {
        const int Capacity=40, VertexBudget=24000;
        const float Tau=Mathf.PI*2;
        struct Burst
        {
            internal MeshRenderer source;
            internal Vector3 origin, forward;
            internal Color color;
            internal int hero;
            internal Rite kind;
            internal float start, duration;
        }

        readonly Burst[] bursts=new Burst[Capacity];
        readonly List<Vector3> points=new List<Vector3>(VertexBudget);
        readonly List<Vector2> tex=new List<Vector2>(VertexBudget);
        readonly List<Color32> colors=new List<Color32>(VertexBudget);
        readonly List<int> indices=new List<int>(VertexBudget*3/2);
        readonly Mesh mesh;
        readonly MeshRenderer display;
        readonly Material material;
        int cursor;
        Vector3 eye;
        Matrix4x4 toLocal;

        internal Rites(Transform root)
        {
            var shader=Resources.Load<Shader>("Radiance/Embers");
            if(!shader || !shader.isSupported) return;
            var go=new GameObject("Radiance | cast trails");
            go.transform.SetParent(root,false);
            display=go.AddComponent<MeshRenderer>();
            display.enabled=false;
            display.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            display.receiveShadows=false;
            material=new Material(shader);
            display.sharedMaterial=material;
            mesh=new Mesh {name="Radiance | light strokes"};
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
        }

        internal static Rite Classify(Ability a,int slot,int id)
        {
            switch(a.GetType().Name)
            {
                case "ShadowStep": case "AmbushInvisibility": return Rite.Hidden;
                case "Soulchain": case "SoulChain": return Rite.Anchor;
                case "TidalSurge": case "UntertowSurge": case "TidalWave": case "UndertowSurge": return Rite.Wave;
                case "HymnOfRadiance": case "BattleCry": return Rite.Hymn;
                case "SpearThrow": case "StormArrow": return Rite.Arrow;
                case "BlinkDash": case "SkyCharge": case "Charge": case "ShieldBash":
                case "AscensionLeap": case "HuntersLeap": return Rite.Flash;
                case "Hellfire": case "HellFire": case "HoplonGuard": case "LightningBarrier": case "MoonlightTrap": case "MoonlightTrapAbility": return Rite.Anchor;
            }
            if(slot==4) return Rite.Apex;
            if(slot==3) return Rite.Flash;
            if(slot!=0) return Rite.Hymn;
            if(id==0) return Rite.Bolt;
            return id==2 || id==7 || id==5 ? Rite.Arrow : Rite.Arc;
        }

        internal void Emit(MeshRenderer source,Vector3 pos,Vector3 forward,Color color,int id,Rite kind)
        {
            if(kind==Rite.Hidden || !display) return;
            bursts[cursor]=new Burst { source=source, origin=pos, forward=forward, color=color, hero=id,
                kind=kind, start=Time.time, duration=kind==Rite.Apex?.91f:kind==Rite.Impact?.2f:
                    kind==Rite.Arc || kind==Rite.Bolt || kind==Rite.Arrow?.24f:.48f };
            cursor=(cursor+1)%Capacity;
        }

        void Line(Vector3 a,Vector3 b,float width,Color c)
        {
            int n=points.Count;
            if(n>=VertexBudget) return;
            Vector3 side=Vector3.Cross(b-a,eye-a).normalized*width;
            points.Add(toLocal.MultiplyPoint3x4(a-side)); points.Add(toLocal.MultiplyPoint3x4(a+side));
            points.Add(toLocal.MultiplyPoint3x4(b-side)); points.Add(toLocal.MultiplyPoint3x4(b+side));
            tex.Add(Vector2.zero); tex.Add(Vector2.up); tex.Add(Vector2.right); tex.Add(Vector2.one);
            Color32 tone=c;
            for(int j=0;j<4;j++) colors.Add(tone);
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            indices.Add(n+2); indices.Add(n+1); indices.Add(n+3);
        }

        static Vector3 Radial(float a)=>new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));

        void Ring(Vector3 p,float radius,float tilt,float width,Color c)
        {
            Vector3 a=p+Radial(0)*radius;
            for(int j=1;j<=32;j++)
            {
                float angle=Tau*j/32;
                var b=p+Radial(angle)*radius+Vector3.up*(tilt*Mathf.Sin(angle*2));
                Line(a,b,width,c);
                a=b;
            }
        }

        void Paint(Burst b,float t)
        {
            var p=b.origin;
            var z=b.forward;
            var u=Vector3.up;
            var x=Vector3.Cross(u,z).normalized;
            var c=b.color;
            c.a=(1-t*t)*.84f;
            float travel=1-(1-t)*(1-t);
            if(b.kind==Rite.Impact)
            {
                for(int j=0;j<9;j++)
                {
                    var dir=Radial(j*2.4f)+u*Mathf.Sin(j*5);
                    Line(p+dir*(.22f+travel*.28f),p+dir*(.28f+travel*.42f),.036f,c);
                }
                return;
            }
            p+=u*(.065f+Pantheon.Scale(b.hero)*1.22f);
            switch(b.kind)
            {
                case Rite.Arc:
                    Vector3 a=p;
                    for(int j=0;j<=16;j++)
                    {
                        float angle=1.75f*travel+j*.085f-1.62f;
                        var next=p+(x*Mathf.Sin(angle)+z*Mathf.Cos(angle))*1.03f+u*(.26f*angle);
                        if(j>0) Line(a,next,.115f*Mathf.Sin(j*.184f),c);
                        a=next;
                    }
                    return;
                case Rite.Arrow:
                case Rite.Bolt:
                    for(int j=-1;j<=1;j++)
                    {
                        var prev=p+z*(.28f+travel*.26f);
                        for(int k=1;k<=7;k++)
                        {
                            float noise=b.kind==Rite.Bolt?.127f:.028f;
                            var next=p+z*(.28f+travel*.26f+.19f*k)+x*(j*.073f+noise*Mathf.Sin(k*11+j))+u*(noise*Mathf.Cos(k*9+j));
                            Line(prev,next,.035f,c); prev=next;
                        }
                    }
                    return;
                case Rite.Flash:
                    for(int j=0;j<8;j++)
                    {
                        var origin=p+x*Mathf.Cos(j*2.4f)*.45f+u*Mathf.Sin(j*2.4f)*.72f;
                        Line(origin+z*travel,origin-z*(1-travel)*.85f,.056f,c);
                    }
                    return;
            }
            bool ultimate=b.kind==Rite.Apex;
            bool wave=b.kind==Rite.Wave;
            float radius=(.39f+travel*(ultimate?1.56f:.71f));
            var center=b.origin+u*.12f+(wave?z*travel:Vector3.zero);
            Ring(center,radius,wave?.24f:0,.044f,c);
            if(ultimate || wave) Ring(center+u*(.16f+t*.56f),radius*.88f,.12f,.038f,c);
            int count=ultimate?12:7;
            for(int i=0;i<count;i++)
            {
                var dir=Radial(i*Tau/count+travel*.5f);
                var basePoint=center+dir*radius;
                float h=.45f+.25f*Mathf.Cos(i*5.31f);
                var tip=basePoint+u*(h+travel*(ultimate?2.53f:1));
                if(b.kind==Rite.Anchor || ultimate) Line(basePoint,tip,.043f,c);
                else Line(tip,tip+u*.25f,.041f,c);
                if(b.kind==Rite.Hymn) Line(tip-x*.12f+u*.14f,tip+x*.12f+u*.14f,.038f,c);
                if(ultimate)
                {
                    Line(basePoint,basePoint+dir*.28f,.049f,c);
                    Line(tip,tip+dir*.18f+u*.26f,.06f,c);
                }
            }
        }

        // A brief near-hand spiral, attached to the camera so it cannot leave a trail in the map.
        float localAt=-20;
        int localId, localSlot;
        internal void Flicker(int slot,int id)
        {
            localAt=Time.time;
            localId=id;
            localSlot=slot;
        }

        void FirstPerson(Camera cam)
        {
            float t=(Time.time-localAt)/(localSlot==0?.22f:localSlot==4?.64f:.37f);
            if(t>=1 || !cam || !cam.isActiveAndEnabled) return;
            var tr=cam.transform;
            var dye=Pantheon.Dye(localId);
            dye.a=(1-t)*.85f;
            float aspect=Mathf.Clamp(cam.aspect/(16f/9),.64f,1);
            float fov=Mathf.Tan(cam.fieldOfView*.5f*Mathf.Deg2Rad);
            float distance=Mathf.Max(cam.nearClipPlane+.12f,.48f);
            Vector3 right=tr.right*(distance*fov*aspect), up=tr.up*(distance*fov);
            for(int side=-1;side<=1;side+=2)
            {
                if(localSlot==0 && localId!=5 && (localId==2 || localId==7 ? side>0 : side<0)) continue;
                Vector3 start=eye+tr.forward*distance+right*(side*.76f)-up*.56f;
                Vector3 last=start;
                for(int j=0;j<22;j++)
                {
                    float a=j*.25f+t*5;
                    float radius=.14f+.17f*t+j*.004f;
                    var v=start+(right*Mathf.Cos(a)*side+up*Mathf.Sin(a))*radius;
                    if(localId==0) v+=right*(.065f*Mathf.Sin(j*14));
                    if(j>0) Line(last,v,distance*.023f*(1-j/24f),dye);
                    last=v;
                }
            }
        }

        void Motes(Vector3 focus,Color tone)
        {
            if((eye-focus).sqrMagnitude>2500) return;
            for(int i=0;i<42;i++)
            {
                float phase=Mathf.Repeat(i*.181f+Time.time*(.13f+.029f*(i%4)),1);
                Vector3 v=focus+Radial(i*2.42f+phase*.55f)*(2.6f+.57f*(i%5))+Vector3.up*(.25f+phase*3.4f);
                tone.a=.56f*Mathf.Sin(phase*Mathf.PI);
                Line(v,v+Vector3.up*.093f,.036f,tone);
            }
        }

        internal void Draw(Camera camera,Vector3 focus,Color tone)
        {
            if(!display) return;
            points.Clear(); colors.Clear(); tex.Clear(); indices.Clear();
            toLocal=display.transform.worldToLocalMatrix;
            if(camera)
            {
                eye=camera.transform.position;
                FirstPerson(camera);
                Motes(focus,tone);
            }
            for(int i=0;i<Capacity;i++)
            {
                var b=bursts[i];
                if(!b.source) continue;
                float t=(Time.time-b.start)/b.duration;
                if(t>=1 || !b.source.enabled || !b.source.gameObject.activeInHierarchy)
                { bursts[i]=default; continue; }
                if((eye-b.origin).sqrMagnitude<3600) Paint(b,t);
            }
            display.enabled=points.Count!=0;
            if(!display.enabled) return;
            mesh.Clear();
            mesh.SetVertices(points); mesh.SetColors(colors); mesh.SetUVs(0,tex);
            mesh.SetTriangles(indices,0);
        }
        internal void Dispose()
        {
            if(display) Object.Destroy(display.gameObject);
            if(material) Object.Destroy(material);
            if(mesh) Object.Destroy(mesh);
        }
    }
}
