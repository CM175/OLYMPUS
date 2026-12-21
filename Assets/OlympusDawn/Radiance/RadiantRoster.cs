using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace OlympusDawn
{
    /// <summary>Shared portrait order, model proportions and cast colours. Gameplay data stays on Hero.</summary>
    internal static class Pantheon
    {
        static readonly string[] Names={"Zeus","Achillies","Artemis","Hades","Poseidon","Hermes","Minotaur","Apollo"};
        static readonly float[] Heights={2.28f,1.95f,2.1f,2.12f,2.75f,1.92f,2.8f,1.89f};
        static readonly Color[] Hues=Array.ConvertAll(
            new[]{"65D9FF","FF8968","73FFBD","FF558F","4BEAFB","4AFBD3","FF994E","FFDC77"},DawnStage.Tint);
        internal static int Index(Hero h)=>h.heroName=="Achilles"?1:Array.IndexOf(Names,h.heroName);
        internal static Color Dye(int i)=>i<0?Color.white:Hues[i];
        internal static string Key(int i)=>Names[i];
        internal static float Scale(int i)=>Heights[i]*.5f;
    }

    /// <summary>Owns scene-lifetime meshes and tracks changing combatants, including bot respawns.</summary>
    internal sealed class RadiantRoster : IDisposable
    {
        sealed class Piece
        {
            internal readonly Vector3 pivot;
            internal readonly Mesh mesh;

            internal Piece(SculptData data)
            {
                pivot=new Vector3(data.x,data.y,data.z);
                int size=data.vertices.Length;
                var p=new Vector3[size];
                var n=new Vector3[size];
                var c=new Color32[size];
                for(int i=0;i<size;i++)
                {
                    var v=data.vertices[i];
                    p[i]=new Vector3(v.x,v.y,v.z)/8192f;
                    n[i]=new Vector3(v.nx,v.ny,v.nz).normalized;
                    if(n[i].sqrMagnitude<.5f) n[i]=Vector3.up;
                    c[i]=new Color32(v.r,v.g,v.b,v.finish);
                }
                mesh=new Mesh { name="Radiance | figure", vertices=p, normals=n, colors32=c, triangles=data.triangles };
                mesh.UploadMeshData(true);
            }
        }

        sealed class Actor : IDisposable
        {
            static readonly int Impact=Shader.PropertyToID("_Hit");
            readonly RadiantRoster owner;
            readonly Hero hero;
            readonly HeroManager manager;
            readonly IDamageable health;
            readonly Transform model;
            readonly List<Renderer> originals=new List<Renderer>();
            readonly List<Light> lights=new List<Light>();
            readonly MeshRenderer[] shell;
            readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
            readonly Ability[] kit;
            readonly bool[] casting=new bool[5];
            readonly float[] spent=new float[5];
            readonly int id;
            readonly bool local, hostile;
            Vector3 previous;
            float step, speed, hurt=-2, attack=-2;
            bool flashing;
            internal bool Expired=>!manager || !hero || manager.currentHero!=hero || !manager.isActiveAndEnabled;
            bool Visible=>shell!=null && shell[0] && shell[0].enabled && shell[0].gameObject.activeInHierarchy;

            internal Actor(RadiantRoster scene,HeroManager m,int index)
            {
                owner=scene; manager=m; hero=m.currentHero; id=index;
                health=m.GetComponent<IDamageable>();
                if(health!=null) { health.OnDamageReceived+=Damage; health.OnDied+=Died; }
                local=m==scene.ui.Local;
                hostile=m.TryGetComponent<TeamMember>(out var team) && team.team==Team.TeamB;
                previous=m.transform.position;
                kit=new Ability[]{hero.primaryAttack,hero.primaryAbility,hero.secondaryAbility,hero.mobilityAbility,hero.ultimateAbility};
                for(int i=0;i<5;i++)
                    if(kit[i]) { spent[i]=kit[i].lastUsedTime; casting[i]=kit[i].isExecuting; }
                if(id<0 || !scene.friendly) return;
                var source=hero.transform.Find(hero.heroName+"Model");
                if(!source) return;
                Piece[] pieces=scene.Get(id);
                if(pieces==null) return;
                foreach(var r in source.GetComponentsInChildren<Renderer>(true))
                {
                    if(!(r is MeshRenderer || r is SkinnedMeshRenderer) || r.forceRenderingOff) continue;
                    originals.Add(r);
                    r.forceRenderingOff=true;
                }
                foreach(var light in source.GetComponentsInChildren<Light>(true))
                    if(light.enabled) { lights.Add(light); light.enabled=false; }
                if(local) return;
                model=new GameObject("Radiance | "+hero.heroName).transform;
                model.SetParent(hero.transform,false);
                model.localScale=Vector3.one*Pantheon.Scale(id);
                shell=new MeshRenderer[pieces.Length];
                bool shown=originals.Count==0 || originals.Exists(r=>r.enabled);
                for(int i=0;i<shell.Length;i++)
                {
                    var obj=new GameObject("Articulation "+i);
                    obj.layer=source.gameObject.layer;
                    obj.transform.SetParent(model,false);
                    obj.transform.localPosition=pieces[i].pivot;
                    obj.AddComponent<MeshFilter>().sharedMesh=pieces[i].mesh;
                    var r=shell[i]=obj.AddComponent<MeshRenderer>();
                    r.sharedMaterial=hostile?scene.enemy:scene.friendly;
                    r.renderingLayerMask|=hostile?4u:2u;
                    r.enabled=shown;
                }
            }

            void Damage(int value,GameObject source)
            {
                if(value<=0 || !manager || !hero) return;
                hurt=Time.time;
                if(local) owner.ui.Wounded(source);
                if(hostile && owner.ui.Mine(source)) owner.ui.ConfirmedHit(value);
                if(Visible)
                    owner.fx.Emit(shell[0],manager.transform.position+Vector3.up*Pantheon.Scale(id)*1.27f,
                        manager.transform.forward,hostile?DawnInterface.Foe:DawnInterface.Ally,id,Rite.Impact);
            }

            void Died(GameObject source)
            {
                if(hostile && hero && owner.ui.Mine(source)) owner.ui.Defeated(hero);
            }

            internal void Tick()
            {
                var t=manager.transform;
                float dt=Time.deltaTime;
                Vector3 delta=t.position-previous;
                previous=t.position;
                for(int i=0;i<kit.Length;i++)
                {
                    Ability a=kit[i];
                    if(!a) continue;
                    // Instant casts start cooldown in the same frame. Sustains instead raise isExecuting.
                    bool start=!casting[i] && (a.isExecuting || a.lastUsedTime>spent[i] && Mathf.Abs(a.lastUsedTime-Time.time)<.04f);
                    casting[i]=a.isExecuting; spent[i]=a.lastUsedTime;
                    if(!start) continue;
                    if(i==0) attack=Time.time;
                    if(local)
                    {
                        owner.ui.Cast(i,id,a);
                        if(Rites.Classify(a,i,id)!=Rite.Hidden) owner.fx.Flicker(i,id);
                    }
                    if(!Visible || id<0) continue;
                    Rite kind=Rites.Classify(a,i,id);
                    Color dye=Color.Lerp(Pantheon.Dye(id),hostile?DawnInterface.Foe:DawnInterface.Ally,.32f);
                    owner.fx.Emit(shell[0],t.position,t.forward,dye,id,kind);
                }
                if(!Visible) return;
                speed=Mathf.MoveTowards(speed,Mathf.Clamp01(delta.magnitude/Mathf.Max(dt*4,.001f)),dt*9);
                step+=speed*dt*10.5f;
                float stride=Mathf.Sin(step)*speed;
                float swing=Mathf.Sin(Mathf.Clamp01((Time.time-attack)/.28f)*Mathf.PI);
                float breath=Mathf.Sin(Time.time*2.36f+id);
                model.localPosition=Vector3.up*(.045f*Mathf.Abs(stride)+.006f*breath);
                model.localRotation=Quaternion.Euler(4*speed+3*swing,9*swing,1.6f*stride);
                if(shell.Length==5)
                {
                    shell[1].transform.localRotation=Quaternion.Euler(14*stride+3*breath-21*swing,0,3);
                    shell[2].transform.localRotation=Quaternion.Euler(-14*stride-3*breath-39*swing,0,-3);
                    shell[3].transform.localRotation=Quaternion.Euler(-26*stride,0,4);
                    shell[4].transform.localRotation=Quaternion.Euler(26*stride,0,-4);
                }
                float amount=Mathf.Clamp01(1-(Time.time-hurt)/.145f);
                if(amount<=0 && !flashing) return;
                flashing=amount>0;
                props.SetFloat(Impact,amount);
                foreach(var part in shell) part.SetPropertyBlock(flashing?props:null);
            }

            public void Dispose()
            {
                if(health!=null) { health.OnDamageReceived-=Damage; health.OnDied-=Died; }
                foreach(var r in originals) if(r) r.forceRenderingOff=false;
                foreach(var light in lights) if(light) light.enabled=true;
                if(model) Object.Destroy(model.gameObject);
            }
        }

        readonly DawnInterface ui;
        readonly Dictionary<int,Piece[]> library=new Dictionary<int,Piece[]>();
        readonly Dictionary<HeroManager,Actor> actors=new Dictionary<HeroManager,Actor>();
        readonly List<HeroManager> expired=new List<HeroManager>();
        readonly Material friendly, enemy;
        readonly Rites fx;
        float scan;

        internal RadiantRoster(DawnInterface owner)
        {
            ui=owner;
            fx=new Rites(owner.transform);
            var shader=Resources.Load<Shader>("Radiance/Divinity");
            if(!shader || !shader.isSupported) return;
            friendly=new Material(shader);
            friendly.SetColor("_Team",DawnInterface.Ally);
            enemy=new Material(shader);
            enemy.SetColor("_Team",DawnInterface.Foe);
        }

        Piece[] Get(int id)
        {
            if(library.TryGetValue(id,out var cached)) return cached;
            var raw=Resources.Load<TextAsset>("Radiance/"+Pantheon.Key(id));
            Piece[] result=null;
            if(raw)
            {
                try { result=Array.ConvertAll(SculptData.Decode(raw.bytes),data=>new Piece(data)); }
                catch(System.IO.IOException e) { Debug.LogWarning(e.Message); }
                catch(System.IO.InvalidDataException e) { Debug.LogWarning(e.Message); }
            }
            library[id]=result;
            return result;
        }

        void Register(HeroManager m)
        {
            if(!m || !m.isActiveAndEnabled || !m.currentHero || m.gameObject.scene!=ui.gameObject.scene || actors.ContainsKey(m)) return;
            actors.Add(m,new Actor(this,m,Pantheon.Index(m.currentHero)));
        }

        internal void Tick()
        {
            expired.Clear();
            foreach(var pair in actors)
                if(pair.Value.Expired) { pair.Value.Dispose(); expired.Add(pair.Key); }
            foreach(var m in expired) actors.Remove(m);
            Register(ui.Local);
            if(Time.unscaledTime>=scan)
            {
                scan=Time.unscaledTime+.25f;
                foreach(var m in Object.FindObjectsByType<HeroManager>(FindObjectsSortMode.None)) Register(m);
            }
            foreach(var actor in actors.Values) actor.Tick();
            ui.GetFocus(out var center,out var tone);
            fx.Draw(ui.Local?ui.Local.playerCamera:null,center,tone);
        }

        public void Dispose()
        {
            foreach(var a in actors.Values) a.Dispose();
            foreach(var rig in library.Values)
                if(rig!=null) foreach(var piece in rig) Object.Destroy(piece.mesh);
            if(friendly) Object.Destroy(friendly);
            if(enemy) Object.Destroy(enemy);
            fx.Dispose();
        }
    }
}
