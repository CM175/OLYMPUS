using UnityEngine;

namespace Olympus
{
    /// <summary>Single-tick, world-relative input. A server can replace either producer.</summary>
    public struct Intent
    {
        public Vector3 Move, Aim;
        public bool Jump, Primary, First, Second, Third, Ultimate;
        public bool Wants(ActionSlot slot)
        {
            switch (slot)
            {
                case ActionSlot.Primary: return Primary;
                case ActionSlot.First: return First;
                case ActionSlot.Second: return Second;
                case ActionSlot.Third: return Third;
                default: return Ultimate;
            }
        }
    }
    public interface ICommandSource { Intent Read(HeroController hero, Battle battle, float dt); }
    public interface IMovementController
    {
        Vector3 Position { get; }
        void Move(Vector3 desired, bool jump, float dt);
        void Rush(Vector3 direction, float distance, float duration, float lift);
        void Warp(Vector3 position);
    }
    public interface IAbilityCaster { bool Cast(ActionSlot slot, Intent intent, Battle battle); }

    /// <summary>Buffer taps between render and physics ticks. Holding primary repeats.</summary>
    public sealed class PlayerCommands : ICommandSource
    {
        Intent buffered;
        float yaw, pitch;
        public Quaternion Rotation => Quaternion.Euler(pitch, yaw, 0);
        public void Clear() => buffered = default;
        public void Reset() { Clear(); yaw = pitch = 0; }
        public void Sample()
        {
            yaw += Input.GetAxisRaw("Mouse X") * 2.1f;
            pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * 2.1f, -83, 83);
            int x = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
            int z = (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0);
            buffered.Move = Quaternion.Euler(0, yaw, 0) * new Vector3(x, 0, z).normalized;
            buffered.Aim = Rotation * Vector3.forward;
            buffered.Jump |= Input.GetKeyDown(KeyCode.Space);
            buffered.Primary |= Input.GetMouseButton(0) || Input.GetMouseButtonDown(0);
            buffered.First |= Input.GetKeyDown(KeyCode.LeftShift);
            buffered.Second |= Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(1);
            buffered.Third |= Input.GetKeyDown(KeyCode.F);
            buffered.Ultimate |= Input.GetKeyDown(KeyCode.Q);
        }
        public Intent Read(HeroController hero, Battle battle, float dt)
        {
            var command = buffered;
            buffered.Jump = buffered.First = buffered.Second = buffered.Third = buffered.Ultimate = false;
            buffered.Primary = Input.GetMouseButton(0);
            return command;
        }
    }

    public enum CueKind { Cast, Impact, Heal, Death, Pulse, Wave, Respawn }
    public readonly struct CombatCue
    {
        public readonly CueKind Kind;
        public readonly HeroController Source, Target;
        public readonly Vector3 Position;
        public readonly Sound Sound;
        public readonly float Amount;
        public readonly AttackDefinition Skill;
        public CombatCue(CueKind kind, HeroController source, HeroController target, Vector3 at,
                         Sound sound, float amount = 0, AttackDefinition skill = null)
        { Kind = kind; Source = source; Target = target; Position = at;
          Sound = sound; Amount = amount; Skill = skill; }
    }
}
