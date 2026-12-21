using UnityEngine;

namespace Olympus
{
    /// <summary>Life cycle and per-tick command consumer for both local and bot occupants.</summary>
    public sealed class HeroController : ISynergyContributor
    {
        public HeroDefinition Identity { get; }
        public HeroDefinition Kit => Identity.Kit;
        public God God => Identity.god;
        public Team Team { get; }
        public readonly int Seat;
        public readonly Vitality Life;
        public readonly CharacterMotor Motor;
        public readonly AbilitySystem Skills;
        public readonly Effects Effects = new Effects();
        public readonly Transform Spawn;
        public readonly ICommandSource Input;
        public Vector3 Position => Motor.Position;
        public Vector3 Eye => Position + Vector3.up * 1.63f;
        public Vector3 Center => Position + Vector3.up * 1.1f;
        public Vector3 Aim { get; private set; }
        public Vector3 Forward => Flat(Aim).normalized;
        public bool Alive => Life.Alive;
        public int Kills, Deaths;
        public float DamageDone, HealingDone, Revival, WaveTimer;
        public bool Moving { get; private set; }
        public float Speed => Kit.speed * (Kit.passive.trait == Trait.Swiftness ? 1 + Kit.passive.strength : 1)
                            * (1 + Effects.Value(Status.Veil) + (Effects.Has(Status.Fury) ? Kit.ultimate.secondary : 0));
        public static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        public HeroController(HeroDefinition identity, Team team, int seat, Transform spawn,
                              ICommandSource commands, Transform parent, float immunity)
        {
            Identity = identity; Team = team; Seat = seat; Spawn = spawn; Input = commands;
            var passive = Kit.passive;
            Life = new Vitality(Kit.health, passive.trait == Trait.Frontal ? passive.strength : 0, passive.minDot);
            var root = new GameObject(team + " / " + God);
            root.transform.SetParent(parent, false);
            Motor = new CharacterMotor(root);
            Skills = new AbilitySystem(this);
            Revive(immunity);
        }

        void Revive(float immunity)
        {
            Life.Reset(); Effects.Clear(); Skills.Reset();
            Effects.Grant(Status.Spawn, immunity);
            Aim = Spawn.forward;
            Revival = WaveTimer = 0;
            Motor.Warp(Spawn.position);
            Motor.Capsule.transform.rotation = Spawn.rotation;
        }

        public void Step(Battle battle, float dt)
        {
            if (!Alive)
            {
                Revival -= dt;
                if (Revival <= 0)
                {
                    Revive(battle.Config.immunity);
                    battle.LineupChanged();
                    battle.Bus.Publish(new CombatCue(CueKind.Respawn, this, this, Center, Sound.Magic));
                }
                return;
            }
            Life.Tick(dt); Effects.Tick(dt); WaveTimer -= dt;
            Skills.Tick(battle, dt);
            Intent intent = Input.Read(this, battle, dt);
            if (Flat(intent.Aim).sqrMagnitude > .00001f) Aim = intent.Aim.normalized;
            Motor.Capsule.transform.rotation = Quaternion.LookRotation(Forward);
            if (intent.Ultimate) Skills.Cast(ActionSlot.Ultimate, intent, battle);
            bool stunned = Effects.Has(Status.Stun);
            if (!stunned)
            {
                for (int i = 1; i <= 3; i++)
                    if (intent.Wants((ActionSlot)i)) Skills.Cast((ActionSlot)i, intent, battle);
                if (intent.Primary) Skills.Cast(ActionSlot.Primary, intent, battle);
            }
            else Motor.CancelDash();
            Vector3 move = stunned ? Vector3.zero : Vector3.ClampMagnitude(Flat(intent.Move), 1) * Speed;
            Moving = move.sqrMagnitude > .05f;
            Motor.Move(move, intent.Jump && !stunned, dt);
            Skills.ResolveBash(battle);
            if (Position.y < -9) battle.Fall(this);
        }
    }
}
