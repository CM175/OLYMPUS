using UnityEngine;

namespace Olympus
{
    /// <summary>Session composition root. Presentation and simulation share no static event subscribers.</summary>
    [RequireComponent(typeof(ArenaLayout))]
    public sealed class OlympusGame : MonoBehaviour
    {
        internal ArenaLayout Arena { get; private set; }
        internal Battle Model { get; private set; }
        internal BattleView View { get; private set; }
        internal bool Paused { get; private set; }
        internal int Drill;
        internal HeroDefinition Choice;
        internal bool Finished => Model != null && Model.Match.Phase == MatchPhase.Complete;
        readonly PlayerCommands user = new PlayerCommands();
        readonly OlympusHud hud = new OlympusHud();
        GameObject actors;
        bool priorCollision;
        float menuClock;

        void Awake()
        {
            Arena = GetComponent<ArenaLayout>();
            Choice = Arena.catalog.Find(God.Zeus);
            priorCollision = Physics.GetIgnoreLayerCollision(CharacterMotor.BodyLayer, CharacterMotor.BodyLayer);
            Physics.IgnoreLayerCollision(CharacterMotor.BodyLayer, CharacterMotor.BodyLayer, true);
            Lock(false);
        }

        internal void Enter()
        {
            Exit();
            user.Reset();
            actors = new GameObject("Match / active");
            Model = new Battle(Arena.catalog, Arena.point.position);
            var lineup = new[] { Choice.god, God.Achilles, God.Athena, God.Hermes, God.Zeus,
                                  God.Zeus, God.Hermes, God.Athena, God.Achilles, Choice.god };
            if (Drill > 0)
            {
                var pair = Arena.catalog.synergies[Drill - 1];
                lineup[1] = pair.first; lineup[2] = pair.second;
            }
            for (int i = 0; i < lineup.Length; i++)
            {
                ICommandSource source = i == 0 ? (ICommandSource)user : new BotBrain(i);
                Model.Add(new HeroController(Arena.catalog.Find(lineup[i]), i < 5 ? Team.Azure : Team.Ember,
                    i, Arena.spawns[i], source, actors.transform, Arena.catalog.immunity));
            }
            Model.LineupChanged();
            View = new BattleView(Arena, Model, actors.transform);
            Arena.eyes.fieldOfView = 73;
            Pause(false);
        }
        internal void Exit()
        {
            View?.Dispose();
            View = null; Model = null;
            if (actors) { actors.SetActive(false); Destroy(actors); }
            Paused = false; user.Clear(); Lock(false);
        }
        internal void Pause(bool state)
        {
            Paused = state; user.Clear(); Lock(!state);
        }
        static void Lock(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
        void Update()
        {
            if (Model == null)
            {
                menuClock += Time.deltaTime;
                if (Input.GetKeyDown(KeyCode.Return)) Enter();
                return;
            }
            if (Finished) { Lock(false); return; }
            if (Input.GetKeyDown(KeyCode.Escape)) Pause(!Paused);
            if (!Paused && Model.Player.Alive) user.Sample();
            else user.Clear();
        }
        void FixedUpdate()
        {
            if (Model != null && !Paused && !Finished) Model.Tick(Time.fixedDeltaTime);
        }
        void LateUpdate()
        {
            if (Model != null) { View.Draw(user.Rotation, Paused || Finished ? 0 : Time.deltaTime); return; }
            var cam = Arena.eyes;
            cam.fieldOfView = 56;
            cam.transform.position = new Vector3(5 + Mathf.Sin(menuClock * .14f) * 2, 5.2f, -14);
            cam.transform.LookAt(new Vector3(-5, 3.8f, 2));
        }
        void OnGUI() => hud.Draw(this);
        void OnApplicationFocus(bool focus)
        {
            if (!focus && Model != null && !Finished) Pause(true);
        }
        void OnDestroy()
        {
            Exit();
            Physics.IgnoreLayerCollision(CharacterMotor.BodyLayer, CharacterMotor.BodyLayer, priorCollision);
        }
    }
}
