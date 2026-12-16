using System;
using Ahoy.Core;
using Ahoy.Feel;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ahoy.Player
{
    // Moves Zahim. Owns the one state machine every other player component reads; it never
    // decides what attack plays (PlayerAttack) or how much a hit hurts (PlayerHealth).
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour, IPlayerMotor
    {
        public enum MotorState { Locomotion, Guarding, Dodging, Attacking, Staggered, Dead }

        [SerializeField] BalanceConfig balance;
        [SerializeField] CharacterController controller;
        [SerializeField] Animator animator;
        [SerializeField] HitstopReceiver hitstop;
        [SerializeField] PlayerCamera playerCamera;
        [SerializeField] LockOn lockOn;
        [SerializeField] private AudioClip deathSound;
        [SerializeField] private AudioClip dodgeSound;

        // previous, next. Raised only when the state actually changes.
        public event Action<MotorState, MotorState> StateChanged;

        public MotorState State { get; private set; }

        Vector2 moveInput;
        bool guardHeld;
        bool dodgeHeld;
        bool sprintLatched;     // R51: a roll with Dodge still held turns into a sprint
        float runTime;          // seconds of unbroken running, for the automatic sprint
        InputBuffer dodgeBuffer;

        float stateTime;
        float stateSeconds;     // length of timed states: dodge, stagger
        bool attackCancelable;
        bool attackInvulnerable;   // R24 Smash
        float verticalSpeed;

        // Dodge, lunge and knockback are all "slide this way for this long".
        Vector3 travelDirection;
        float travelSpeed;
        float travelSeconds;

        public Vector3 Position => transform.position;
        public Vector3 Forward => transform.forward;
        public bool IsDead => State == MotorState.Dead;
        public bool IsInvulnerable =>
            State == MotorState.Dead ||
            (State == MotorState.Dodging && stateTime < balance.dodgeInvulnerability) || // R51 dodge i-frames
            (State == MotorState.Attacking && attackInvulnerable);                         // R24 Smash
        public bool CanStartAttack =>
            State == MotorState.Locomotion || State == MotorState.Guarding ||
            (State == MotorState.Attacking && attackCancelable);

        // ── Input (PlayerInput, Send Messages) ─────────────────────────────────────────
        void OnMove(InputValue value) => moveInput = value.Get<Vector2>();

        // Raising the guard also swings the camera behind him, as in Hyrule Warriors — unless
        // he is locked on, when the camera is already on the target and so is the shield.
        void OnGuard(InputValue value)
        {
            guardHeld = value.isPressed;
            if (guardHeld && State != MotorState.Dead && !IsLockedOn && playerCamera != null) playerCamera.RecenterBehind();
        }

        bool IsLockedOn => lockOn != null && lockOn.HasTarget;

        void OnDodge(InputValue value)
        {
            dodgeHeld = value.isPressed;
            if (dodgeHeld) dodgeBuffer.Press(Time.time);
        }

        // ── Called by PlayerAttack and PlayerHealth ───────────────────────────────────
        // Stick direction in world space, turned by the camera. Zero when the stick is idle.
        public Vector3 StickDirection => CameraRelative(moveInput);

        // aim: the direction to face for this swing (from AttackAssist); zero keeps facing.
        public void BeginAttack(AttackDef attack, Vector3 aim)
        {
            aim.y = 0f;
            if (aim.sqrMagnitude > 0f) transform.rotation = Quaternion.LookRotation(aim);

            SetState(MotorState.Attacking);
            attackInvulnerable = attack.invulnerable;
            sprintLatched = false;
            SetLocomotionSpeed(0f, 0f);
            BeginTravel(transform.forward, attack.lungeDistance, attack.lungeSeconds);
        }

        public void OpenCancelWindow()
        {
            if (State == MotorState.Attacking) attackCancelable = true;
        }

        public void EndAttack()
        {
            if (State != MotorState.Attacking) return;
            SetState(MotorState.Locomotion);
            animator.CrossFadeInFixedTime(PlayerAnimatorIds.Locomotion, balance.animationCrossFade);
        }

        // R51: guard blocks from the front only, and never an unblockable attack.
        public bool TryBlock(in DamageInfo info)
        {
            if (State != MotorState.Guarding || info.Unblockable) return false;

            Vector3 toAttacker = info.Origin - transform.position;
            toAttacker.y = 0f;
            if (toAttacker.sqrMagnitude > 0f &&
                Vector3.Angle(transform.forward, toAttacker) > balance.guardArcDegrees * 0.5f) return false;

            stateTime = 0f;
            BeginTravel(-transform.forward, balance.guardPushback, balance.guardHitSeconds);
            return true;
        }

        public void ApplyHitReaction(HitReaction reaction, Vector3 origin)
        {
            if (State == MotorState.Dead || reaction == HitReaction.None) return;

            Vector3 away = transform.position - origin;
            away.y = 0f;
            away = away.sqrMagnitude > 0f ? away.normalized : -transform.forward;

            bool flinch = reaction == HitReaction.Flinch;
            SetState(MotorState.Staggered);
            stateSeconds = flinch ? balance.flinchSeconds : balance.knockbackSeconds;
            if (!flinch)
            {
                transform.rotation = Quaternion.LookRotation(-away);
                float distance = reaction == HitReaction.Knockback ? balance.knockbackDistance : balance.blowawayDistance;
                BeginTravel(away, distance, stateSeconds);
            }
            animator.CrossFadeInFixedTime(flinch ? PlayerAnimatorIds.HitFlinch : PlayerAnimatorIds.HitKnockback,
                                          balance.animationCrossFade, 0, 0f);
        }

        public void Kill()
        {
            if (State == MotorState.Dead) return;
            SetState(MotorState.Dead);
            animator.CrossFadeInFixedTime(PlayerAnimatorIds.Death, balance.animationCrossFade);
            Sfx.Play(deathSound, transform.position);
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            controller.enabled = true;
            verticalSpeed = 0f;
        }

        // ── State machine ─────────────────────────────────────────────────────────────
        void Update()
        {
            if (hitstop.IsFrozen) return;

            float dt = Time.deltaTime;
            stateTime += dt;
            Vector3 horizontal = Vector3.zero;

            switch (State)
            {
                case MotorState.Locomotion:
                    horizontal = Locomote(dt);
                    if (dodgeBuffer.IsPending(Time.time, balance.inputBufferSeconds)) StartDodge();
                    else if (guardHeld) SetState(MotorState.Guarding);
                    break;

                case MotorState.Guarding:
                    // A blocked hit slides him back and holds him for guardHitSeconds.
                    horizontal = stateTime < travelSeconds ? Travel(dt) : Strafe(dt);
                    if (dodgeBuffer.IsPending(Time.time, balance.inputBufferSeconds)) StartDodge();
                    else if (!guardHeld) SetState(MotorState.Locomotion);
                    break;

                case MotorState.Dodging:
                    horizontal = Travel(dt);
                    if (stateTime >= stateSeconds)
                    {
                        sprintLatched = dodgeHeld;
                        SetState(MotorState.Locomotion);
                        animator.CrossFadeInFixedTime(PlayerAnimatorIds.Locomotion, balance.animationCrossFade);
                    }
                    break;

                case MotorState.Attacking:
                    horizontal = Travel(dt);
                    if (attackCancelable && dodgeBuffer.IsPending(Time.time, balance.inputBufferSeconds)) StartDodge();
                    break;

                case MotorState.Staggered:
                    horizontal = Travel(dt);
                    if (stateTime >= stateSeconds)
                    {
                        SetState(MotorState.Locomotion);
                        animator.CrossFadeInFixedTime(PlayerAnimatorIds.Locomotion, balance.animationCrossFade);
                    }
                    break;
            }

            float guardWeight = State == MotorState.Guarding ? 1f : 0f;
            animator.SetLayerWeight(PlayerAnimatorIds.GuardLayer, Mathf.MoveTowards(
                animator.GetLayerWeight(PlayerAnimatorIds.GuardLayer), guardWeight, balance.guardPoseBlendSpeed * dt));

            verticalSpeed = controller.isGrounded && verticalSpeed < 0f
                ? balance.groundedStickSpeed
                : verticalSpeed + balance.gravity * dt;

            controller.Move((KeepOnLand(horizontal) + Vector3.up * verticalSpeed) * dt);
        }

        // W8.5: no walking out into the sea. A move is kept unless the water a step ahead is deeper
        // than he may wade, or it climbs toward higher ground so he can always get back out.
        // Otherwise each axis is tried alone, so he slides along the shore. Scenes without a
        // collider on the Water layer have no sea, so nothing is blocked there.
        Vector3 KeepOnLand(Vector3 velocity)
        {
            if (velocity.sqrMagnitude < 0.0001f) return velocity;
            if (CanStep(velocity)) return velocity;
            Vector3 alongX = new Vector3(velocity.x, 0f, 0f), alongZ = new Vector3(0f, 0f, velocity.z);
            if (CanStep(alongX)) return alongX;
            if (CanStep(alongZ)) return alongZ;
            return Vector3.zero;
        }

        bool CanStep(Vector3 velocity)
        {
            if (velocity.sqrMagnitude < 0.0001f) return false;
            // At least this frame's step ahead: on a slow frame (a big battle, a dodge) one move
            // could otherwise carry him past the point that was checked and over the edge.
            float reach = controller.radius + Mathf.Max(LandProbeReach, velocity.magnitude * Time.deltaTime);
            Vector3 ahead = transform.position + velocity.normalized * reach;
            Vector3 top = ahead + Vector3.up * ProbeHeight;
            float groundAhead = Cast(top, groundMask);
            float sea = Cast(top, waterMask);
            if (sea - groundAhead <= balance.maxWadeDepth) return true;
            // From inside his own collider, so it is not counted as ground.
            return groundAhead > Cast(transform.position + Vector3.up * 0.5f, groundMask) + 0.01f;
        }

        const float LandProbeReach = 0.4f;   // metres past his collider the ground is checked
        const float ProbeHeight = 1.5f;      // the probe starts this far up, so it lands on docks and ledges, not roofs

        // Height of the first surface below a point on those layers; a thin sphere, not a ray,
        // so it never slips through the seam between two planks.
        static float Cast(Vector3 from, int mask)
        {
            return Physics.SphereCast(from, 0.15f, Vector3.down, out RaycastHit hit, 20f, mask, QueryTriggerInteraction.Ignore)
                ? hit.point.y
                : float.NegativeInfinity;
        }

        int groundMask;   // terrain, docks, decks: never the sea or a ship
        int waterMask;

        void Awake()
        {
            waterMask = LayerMask.GetMask("Water");
            groundMask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Water", "Player", "Ignore Raycast", "Monster");
        }

        // Faster than the clips were made for: map the speed onto the blend tree and play it faster.
        void SetLocomotionSpeed(float speed, float damp)
        {
            Vector2 clip = balance.locomotionClipSpeeds;
            float animated = speed <= balance.moveSpeed
                ? speed * clip.x / balance.moveSpeed
                : clip.x + (speed - balance.moveSpeed) * (clip.y - clip.x) / Mathf.Max(0.01f, balance.sprintSpeed - balance.moveSpeed);
            animator.SetFloat(PlayerAnimatorIds.Speed, animated, damp, Time.deltaTime);
            animator.SetFloat(PlayerAnimatorIds.MoveRate, animated > 0.1f ? speed / animated : 1f);
        }

        // The single place state changes; breakpoint here.
        void SetState(MotorState next)
        {
            MotorState previous = State;
            State = next;
            stateTime = 0f;
            travelSeconds = 0f;
            runTime = 0f;
            attackCancelable = false;
            attackInvulnerable = false;
            if (previous != next) StateChanged?.Invoke(previous, next);
        }

        Vector3 Locomote(float dt)
        {
            Vector3 direction = CameraRelative(moveInput);
            float amount = direction.magnitude;

            // Hyrule Warriors: keep running and he breaks into a sprint on his own. Letting go
            // of a dodge-sprint while still running keeps the sprint.
            runTime = amount >= balance.autoSprintStickThreshold ? runTime + dt : 0f;
            if (sprintLatched && !dodgeHeld)
            {
                sprintLatched = false;
                if (runTime > 0f) runTime = Mathf.Max(runTime, balance.autoSprintDelay);
            }
            bool sprinting = amount > 0f && (sprintLatched || runTime >= balance.autoSprintDelay);
            float speed = sprinting ? balance.sprintSpeed : balance.moveSpeed * amount;

            if (amount > 0f)
            {
                direction /= amount;
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, Quaternion.LookRotation(direction), balance.turnSpeed * dt);
            }

            SetLocomotionSpeed(speed, balance.speedDampSeconds);
            return direction * speed;
        }

        // Guarding: walk under the shield without turning, so the guard keeps facing the threat.
        // Locked on, the shield turns to the target (R52).
        Vector3 Strafe(float dt)
        {
            if (IsLockedOn)
            {
                Vector3 toTarget = lockOn.Target.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0f)
                    transform.rotation = Quaternion.RotateTowards(
                        transform.rotation, Quaternion.LookRotation(toTarget), balance.turnSpeed * dt);
            }

            Vector3 direction = CameraRelative(moveInput);
            float speed = balance.guardMoveSpeed * direction.magnitude;
            SetLocomotionSpeed(speed, balance.speedDampSeconds);
            return direction * balance.guardMoveSpeed;
        }

        void StartDodge()
        {
            dodgeBuffer.Clear();
            Sfx.Play(dodgeSound, transform.position);

            Vector3 direction = CameraRelative(moveInput);
            direction = direction.sqrMagnitude > 0f ? direction.normalized : transform.forward;
            transform.rotation = Quaternion.LookRotation(direction);

            SetState(MotorState.Dodging);
            stateSeconds = balance.dodgeDuration + balance.dodgeRecovery;
            BeginTravel(direction, balance.dodgeDistance, balance.dodgeDuration);

            animator.SetFloat(PlayerAnimatorIds.DodgeSpeed, balance.dodgeAnimationSpeed);
            animator.CrossFadeInFixedTime(PlayerAnimatorIds.Dodge, balance.animationCrossFade, 0, 0f);
        }

        void BeginTravel(Vector3 direction, float distance, float seconds)
        {
            travelDirection = direction;
            travelSeconds = seconds;
            travelSpeed = seconds > 0f ? distance / seconds : 0f;
        }

        // Velocity averaged over this frame, counting only the part of it still inside the
        // slide, so the distance covered is exact at any frame rate.
        Vector3 Travel(float dt)
        {
            float active = Mathf.Clamp(travelSeconds - (stateTime - dt), 0f, dt);
            return active > 0f ? travelDirection * (travelSpeed * active / dt) : Vector3.zero;
        }

        // Stick input turned by the camera's yaw, so "up" is always "away from the camera".
        Vector3 CameraRelative(Vector2 input)
        {
            Vector3 flat = new Vector3(input.x, 0f, input.y);
            if (flat.sqrMagnitude > 1f) flat.Normalize();
            return playerCamera != null ? playerCamera.YawRotation * flat : flat;
        }
    }
}
