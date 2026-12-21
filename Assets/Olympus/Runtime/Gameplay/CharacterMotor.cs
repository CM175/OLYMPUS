using UnityEngine;

namespace Olympus
{
    /// <summary>Foot-origin capsule. All displacement, including blink, sweeps against the map.</summary>
    public sealed class CharacterMotor : IMovementController
    {
        public const int BodyLayer = 8;
        public readonly CharacterController Capsule;
        public Vector3 Position => Capsule.transform.position;
        public bool Dashing => dashTime > 0;
        Vector3 dashVelocity;
        float vertical, dashTime;

        public CharacterMotor(GameObject root)
        {
            root.layer = BodyLayer;
            Capsule = root.AddComponent<CharacterController>();
            Capsule.radius = .42f; Capsule.height = 2;
            Capsule.center = Vector3.up; Capsule.stepOffset = .32f;
            Capsule.skinWidth = .045f; Capsule.minMoveDistance = 0;
        }
        public void Warp(Vector3 position)
        {
            Capsule.enabled = false;
            Capsule.transform.position = position;
            vertical = dashTime = 0;
            Capsule.enabled = true;
        }
        public void CancelDash() => dashTime = 0;
        public void Rush(Vector3 direction, float distance, float duration, float lift)
        {
            Vector3 displacement = Vector3.ProjectOnPlane(direction, Vector3.up).normalized * distance;
            if (duration <= 0) { Capsule.Move(displacement); return; }
            dashVelocity = displacement / duration;
            dashTime = duration;
            if (lift > 0) vertical = lift;
        }
        public void Move(Vector3 desired, bool jump, float dt)
        {
            if (Capsule.isGrounded && vertical <= 0) vertical = jump ? 8.4f : -2;
            vertical = Mathf.Max(-45, vertical - 24 * dt);
            float burst = Mathf.Min(dashTime, dt);
            dashTime -= burst;
            var flags = Capsule.Move(desired * (dt - burst) + dashVelocity * burst + Vector3.up * (vertical * dt));
            if ((flags & CollisionFlags.Above) != 0) vertical = Mathf.Min(0, vertical);
            if ((flags & CollisionFlags.Sides) != 0) CancelDash();
        }
    }
}
