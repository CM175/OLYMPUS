using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using N = System.Numerics;

namespace OlympusDawn.Styx
{
    /// <summary>Owns one runtime arena. The serialized level, prefabs and baked navigation are untouched.</summary>
    internal sealed class StyxWorld : IDisposable
    {
        readonly List<UnityEngine.Object> resources=new List<UnityEngine.Object>();
        readonly Dictionary<Stone,Material> paint=new Dictionary<Stone,Material>();
        readonly Transform root;
        readonly Shader lit, water, sky;
        Transform objective, vessel;
        Material ring;
        NavMeshDataInstance navigation;
        readonly int ground=LayerMask.NameToLayer("Ground");
        static Vector3 U(N.Vector3 p) => new Vector3(p.X,p.Y,p.Z);
        static Quaternion Q(N.Quaternion q) => new Quaternion(q.X,q.Y,q.Z,q.W);

        internal StyxWorld(Transform parent)
        {
            root=parent;
            lit=Shader.Find("Universal Render Pipeline/Lit");
            sky=Resources.Load<Shader>("Styx/Eclipse");
            water=Resources.Load<Shader>("Styx/River");
        }
        internal bool Ready => lit && sky && water && ground>=0;

        Transform Child(string name,Transform owner)
        {
            var obj=new GameObject(name);
            obj.transform.SetParent(owner,false);
            return obj.transform;
        }

        Material Paint(Stone m)
        {
            if(paint.TryGetValue(m,out var mat)) return mat;
            mat=new Material(m==Stone.River ? water : lit) { name="Styx | "+m };
            paint.Add(m,mat);
            resources.Add(mat);
            if(m==Stone.River) return mat;
            Color color=DawnStage.Tint(StyxPlan.Colors[(int)m]);
            mat.SetColor("_BaseColor",color);
            bool metal=m==Stone.Gilt || m==Stone.Brass;
            mat.SetFloat("_Metallic",metal?.54f:.035f);
            mat.SetFloat("_Smoothness",metal?.6f:.24f);
            if(m==Stone.Soul || m==Stone.Rune || m==Stone.Ember || m==Stone.Blue || m==Stone.Red || metal)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor",color.linear*(metal?.16f:1.85f));
            }
            return mat;
        }

        void Upload(StyxPlan plan,Transform owner,bool isRing=false)
        {
            foreach(var item in plan.Faces)
            {
                var mesh=new Mesh {name="Styx | "+item.Key};
                resources.Add(mesh);
                var v=new Vector3[item.Value.Count];
                var indices=new int[v.Length];
                for(int i=0;i<v.Length;i++){ v[i]=U(item.Value[i]); indices[i]=i; }
                if(v.Length>65535) mesh.indexFormat=IndexFormat.UInt32;
                mesh.vertices=v;
                mesh.triangles=indices;
                mesh.RecalculateBounds();
                mesh.RecalculateNormals();
                var part=Child(item.Key.ToString(),owner).gameObject;
                part.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=part.AddComponent<MeshRenderer>();
                Material material=Paint(item.Key);
                if(isRing)
                {
                    ring=new Material(material);
                    resources.Add(ring);
                    material=ring;
                }
                renderer.sharedMaterial=material;
                if(isRing || item.Key==Stone.River || owner==vessel)
                    renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
        }

        /// <summary>Use the same obstacle dimensions for the player's ground checks and both bot teams.</summary>
        internal bool Build(MatchManager match)
        {
            var map=new StyxPlan();
            map.Arena();
            var sources=new List<NavMeshBuildSource>();
            foreach(var box in map.Solids)
            {
                var pos=U(box.Center); var rot=Q(box.Rotation); var size=U(box.Size);
                sources.Add(new NavMeshBuildSource {
                    shape=NavMeshBuildSourceShape.Box, transform=Matrix4x4.TRS(pos,rot,Vector3.one),
                    size=size, area=box.Walk ? 0 : 1 });
            }
            var agent=match.aiBotRootPrefab.GetComponent<NavMeshAgent>();
            if(!agent) return false;
            var settings=NavMesh.GetSettingsByID(agent.agentTypeID);
            var data=NavMeshBuilder.BuildNavMeshData(settings,sources,
                new Bounds(Vector3.zero,new Vector3(48,32,100)),Vector3.zero,Quaternion.identity);
            if(!data) return false;
            resources.Add(data);
            navigation=NavMesh.AddNavMeshData(data);
            if(!navigation.valid) return false;
            var filter=new NavMeshQueryFilter {agentTypeID=agent.agentTypeID,areaMask=NavMesh.AllAreas};
            var path=new NavMeshPath();
            foreach(var p in map.Spawns)
            {
                if(!NavMesh.SamplePosition(U(p),out var hit,1,filter) ||
                    !NavMesh.CalculatePath(hit.position,Vector3.zero,filter,path) ||
                    path.status!=NavMeshPathStatus.PathComplete) return false;
            }
            var colliders=Child("Causeway | collision",root);
            foreach(var box in map.Solids)
            {
                var obj=Child(box.Walk ? "Ground" : "Barrier",colliders);
                obj.gameObject.layer=ground;
                obj.SetPositionAndRotation(U(box.Center),Q(box.Rotation));
                obj.gameObject.AddComponent<BoxCollider>().size=U(box.Size);
            }
            Upload(map,Child("Obsidian court",root));
            foreach(var p in map.Spawns)
            {
                var spawn=Child(p.Z<0 ? "Blue berth" : "Red berth",root);
                spawn.SetPositionAndRotation(U(p),Quaternion.LookRotation(p.Z<0 ? Vector3.forward : Vector3.back));
                spawn.gameObject.AddComponent<OlympusSpawnPoint>().team=p.Z<0?Team.TeamA:Team.TeamB;
            }
            objective=Child("Charon's passage",root);
            objective.gameObject.tag="Objective";
            objective.gameObject.layer=LayerMask.NameToLayer("Objective");
            vessel=Child("Ferry",objective);
            var boat=new StyxPlan(); boat.Ferry(); Upload(boat,vessel);
            var aura=new StyxPlan(); aura.Aura(); Upload(aura,objective,true);
            Physics.SyncTransforms();
            return true;
        }

        internal void LightCourt()
        {
            var dome=new Material(sky);
            resources.Add(dome);
            RenderSettings.skybox=dome;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=DawnStage.Tint("AEC8EF");
            RenderSettings.ambientEquatorColor=DawnStage.Tint("9490AC");
            RenderSettings.ambientGroundColor=DawnStage.Tint("388887");
            RenderSettings.fog=true;
            RenderSettings.fogMode=FogMode.Linear;
            RenderSettings.fogStartDistance=40;
            RenderSettings.fogEndDistance=112;
            RenderSettings.fogColor=DawnStage.Tint("A95160");
            var sun=RenderSettings.sun;
            if(sun)
            {
                sun.transform.rotation=Quaternion.LookRotation(new Vector3(.4f,-.8f,.62f));
                sun.color=DawnStage.Tint("FFC09A");
                sun.intensity=1.52f;
            }
        }

        internal void Move(FerryRace race)
        {
            objective.position=Vector3.forward*race.Position;
            vessel.localPosition=Vector3.up*(.065f*Mathf.Sin(Time.time*2.4f));
            vessel.localRotation=Quaternion.Euler(0,0,Mathf.Sin(Time.time*1.6f)*2.3f);
            Color color=race.Contested?new Color(1,.66f,.17f):
                race.Blue>0?Color.cyan:race.Red>0?new Color(1,.1f,.19f):new Color(1,.9f,.65f);
            ring.SetColor("_BaseColor",color);
            ring.SetColor("_EmissionColor",color.linear*(1.4f+.5f*Mathf.Sin(Time.time*4)));
        }

        public void Dispose()
        {
            if(navigation.valid) navigation.Remove();
            foreach(var obj in resources) if(obj) UnityEngine.Object.Destroy(obj);
            resources.Clear();
        }
    }
}
