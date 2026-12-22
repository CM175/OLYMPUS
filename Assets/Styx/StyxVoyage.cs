using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;

namespace OlympusDawn.Styx
{
    /// <summary>Opt-in replacement for one play session in OlympusGame. Training requires an explicit Styx session.</summary>
    [DefaultExecutionOrder(520)]
    public sealed class StyxVoyage : MonoBehaviour
    {
        public const string LaunchKey="CM175.Styx.NextPlay";
        static bool nextVoyage;
        internal FerryRace Race=new FerryRace();
        StyxWorld world;
        MatchManager match;
        CharacterSelectManager select;
        TeamMember[] actors=Array.Empty<TeamMember>();
        readonly TeamMember[] escorts=new TeamMember[10];
        readonly bool[] flanking=new bool[10];
        float refreshAt, priorScale;
        bool frozen;
        internal bool Escorting { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            nextVoyage=false;
#if UNITY_EDITOR
            nextVoyage=UnityEditor.SessionState.GetBool(LaunchKey,false);
            UnityEditor.SessionState.SetBool(LaunchKey,false);
#endif
            if (SquadSession.Current.World) nextVoyage = SquadSession.Current.map == "styx";
            SceneManager.sceneLoaded-=OnLoad;
            SceneManager.sceneLoaded+=OnLoad;
        }

        internal static void Switch(bool styx)
        {
            nextVoyage=styx;
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                DawnStage.ArenaPath,new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(DawnStage.ArenaPath,LoadSceneMode.Single);
#endif
        }

        static void OnLoad(Scene scene, LoadSceneMode mode)
        {
            if(!nextVoyage || scene.path!=DawnStage.ArenaPath || mode!=LoadSceneMode.Single) return;
            nextVoyage=false;
            var launch=new GameObject("Styx | Charon's Crossing");
            SceneManager.MoveGameObjectToScene(launch,scene);
            var voyage=launch.AddComponent<StyxVoyage>();
            if(!voyage.Prepare(scene))
            {
                launch.SetActive(false);
                Destroy(launch);
                Debug.LogError("Styx could not validate the scene, shaders or spawn paths. Loading Olympus.");
            }
        }

        bool Prepare(Scene scene)
        {
            var map=DawnStage.InScene<MapGenerator>(scene);
            match=DawnStage.InScene<MatchManager>(scene);
            select=DawnStage.InScene<CharacterSelectManager>(scene);
            world=new StyxWorld(transform);
            if(!map || !match || !select || !match.aiBotRootPrefab || !world.Ready ||
                !match.hudController || !select.GetDatabase() || select.GetDatabase().CharacterCount<1 ||
                select.GetDatabase().CharacterCount>8) return false;

            var oldSurfaces=new List<NavMeshSurface>();
            foreach(var root in scene.GetRootGameObjects())
                foreach(var surface in root.GetComponentsInChildren<NavMeshSurface>())
                    if(surface.enabled) { oldSurfaces.Add(surface); surface.enabled=false; }
            bool built=false;
            try { built=world.Build(match); }
            catch(Exception ex) { Debug.LogException(ex); }
            if(!built)
            {
                world.Dispose();
                world=null;
                foreach(var surface in oldSurfaces) if(surface) surface.enabled=true;
                return false;
            }

            // Before MatchManager.Start: retire the old triggers, spawns, geometry and generator.
            map.enabled=false;
            var previous=map.transform.Find(MapGenerator.GeneratedRootName);
            if(previous)
            {
                previous.name="Olympus | inactive";
                previous.gameObject.SetActive(false);
            }
            foreach(var root in scene.GetRootGameObjects())
            {
                foreach(var cp in root.GetComponentsInChildren<CapturePoint>())
                    cp.gameObject.SetActive(false);
                foreach(var spawn in root.GetComponentsInChildren<OlympusSpawnPoint>())
                    if(!spawn.transform.IsChildOf(transform)) spawn.gameObject.SetActive(false);
            }
            match.enabled=SquadSession.Current.World;
            match.teamAMaxPlayers=match.teamBMaxPlayers=5;
            match.SetupSpawnPoints();
            if(match.deathSpectatorCamera)
            {
                var camera=match.deathSpectatorCamera;
                camera.gameObject.SetActive(false);
                camera.transform.position=new Vector3(14,16,-21);
                camera.transform.LookAt(Vector3.zero);
            }
            if (!SquadSession.Current.World) select.OnHeroConfirmed+=Begin;
            return true;
        }

        TrainingMatchManager training;
        public void BindTraining(TrainingMatchManager manager)
        {
            training = manager;
            training.OnMatchStarted += ResetRace;
            ResetRace();
        }

        void ResetRace()
        {
            Race = new FerryRace();
            Race.Deploy();
            world.Move(Race);
            refreshAt = 0;
        }

        void Start()
        {
            if (SquadSession.Current.World) return;
            world.LightCourt();
            if(match.hudController.playerHealth) Begin(null);
        }

        void Begin(Hero hero)
        {
            Race.Deploy();
            // The existing manager now spawns four allies and five rivals, once.
            match.enabled=true;
        }

        void LateUpdate()
        {
            if(SquadSession.Current.World && (!training || !training.IsMatchActive)) return;
            if(Race.Finished) return;
            if(Race.State!=FerryRace.Phase.Waiting)
            {
                if(Time.time>=refreshAt)
                {
                    refreshAt=Time.time+.2f;
                    actors=FindObjectsByType<TeamMember>(FindObjectsSortMode.None);
                }
                int a=0,b=0;
                Escorting=false;
                foreach(var actor in actors)
                {
                    if(!actor || !actor.gameObject.activeInHierarchy || actor.gameObject.scene!=gameObject.scene ||
                       actor.transform.root!=actor.transform || !actor.TryGetComponent<IDamageable>(out var hp) ||
                       hp.IsDead || hp.CurrentHealth<=0) continue;

                    var pos=actor.transform.position;
                    if(pos.y < -3f)
                    {
                        // A fall is fatal even while a temporary defensive buff is active.
                        hp.IsInvincible=false;
                        if(actor.TryGetComponent<PlayerHealth>(out var player)) player.DamageReduction=0;
                        hp.TakeDamage(hp.CurrentHealth);
                        continue;
                    }
                    bool inside=Race.InRange(pos.x,pos.y,pos.z);
                    if(inside)
                    {
                        if(actor.team==Team.TeamA) a++; else b++;
                        if(match.hudController.playerHealth && actor.gameObject==match.hudController.playerHealth.gameObject) Escorting=true;
                    }
                    if(!training && actor.TryGetComponent<NavMeshAgent>(out var agent))
                        Escort(actor,agent,inside);
                }
                Race.Tick(Time.deltaTime,a,b);
                if(Race.Finished)
                {
                    if (!training) End();
                    else training.FinishMatch(Race.State == FerryRace.Phase.BlueWin ? Team.TeamA :
                        Race.State == FerryRace.Phase.RedWin ? Team.TeamB : (Team?)null);
                }
            }
            world.Move(Race);
        }

        // Keep the original model for aiming and combat. Bias the route towards the moving skiff.
        void Escort(TeamMember member,NavMeshAgent agent,bool inside)
        {
            if(!agent.isActiveAndEnabled || !agent.isOnNavMesh || inside) return;
            if(member.TryGetComponent<IMovementController>(out var motion) &&
                (motion.IsStunned || motion.IsDashing || motion.IsUnderExternalForce)) return;
            int teamBase=member.team==Team.TeamA ? 0 : 5;
            int side=teamBase==0 ? -1 : 1;
            int index=Array.IndexOf(escorts,member);
            if(index<0)
            {
                for(int i=teamBase;i<teamBase+5;i++)
                {
                    if(escorts[i]) continue;
                    escorts[i]=member;
                    flanking[i]=i==teamBase && Mathf.Abs(Race.Position)<12;
                    index=i;
                    break;
                }
            }
            if(index<0) return;
            int slot=index-teamBase;
            var p=new Vector3((slot-2)*1.12f,0,Race.Position+side*(1+slot%2));
            // One member of each wave takes a high gallery while the ferry is near midfield.
            if(flanking[index])
            {
                if(member.transform.position.z*side<6 || Mathf.Abs(Race.Position)>13)
                    flanking[index]=false;
                else p=new Vector3(13.2f*side,3,3*side);
            }
            if(!agent.hasPath || (agent.destination-p).sqrMagnitude>.55f)
            {
                agent.stoppingDistance=.25f;
                agent.SetDestination(p);
            }
        }

        void End()
        {
            priorScale=Time.timeScale;
            frozen=true;
            Time.timeScale=0;
            foreach(var actor in actors)
            {
                if(!actor || actor.gameObject.scene!=gameObject.scene) continue;
                if(actor.TryGetComponent<AbilityManager>(out var abilities))
                {
                    if(abilities.primaryAttack) abilities.primaryAttack.enabled=false;
                    abilities.enabled=false;
                }
                if(actor.TryGetComponent<PlayerController>(out var controller)) controller.enabled=false;
                var look=actor.GetComponentInChildren<MouseLook>();
                if(look) look.enabled=false;
            }
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
        }

        void OnDestroy()
        {
            if(training) training.OnMatchStarted -= ResetRace;
            if(frozen) Time.timeScale=priorScale;
            if(select) select.OnHeroConfirmed-=Begin;
            world?.Dispose();
        }
    }
}
