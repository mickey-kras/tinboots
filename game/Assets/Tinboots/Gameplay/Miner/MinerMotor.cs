using Tinboots.Gameplay.Grapnel;
using Tinboots.Gameplay.Terrain;
using Tinboots.Gameplay.Water;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Miner
{
    /// <summary>
    /// Runs, jumps and crouches a miner. The owning player simulates their own miner and
    /// everyone else sees its synced position, so movement responds instantly at arena speed.
    /// Movement keeps air momentum like Quake: steering in the air adds speed toward the input
    /// but never brakes a rope fling. W jumps and keeps hopping while held; S crouches.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public sealed class MinerMotor : NetworkBehaviour
    {
        [Header("Running")]
        [SerializeField] float runSpeed = 9f;
        [SerializeField] float groundAcceleration = 90f;
        [Tooltip("How quickly the miner skids to a stop on the ground.")]
        [SerializeField] float groundDeceleration = 45f;
        [SerializeField] float airAcceleration = 38f;
        [SerializeField] float crouchSpeedFactor = 0.45f;

        [Header("Jumping")]
        [SerializeField] float jumpHeight = 2.3f;
        [SerializeField] float gravityScale = 3f;
        [Tooltip("How long after leaving a ledge a jump still counts.")]
        [SerializeField] float coyoteTime = 0.1f;
        [Tooltip("How early a jump press before landing still counts.")]
        [SerializeField] float jumpBuffer = 0.12f;
        [Tooltip("Upward speed kept when W is released early, for short hops.")]
        [SerializeField] float jumpCutFactor = 0.5f;

        [Header("Falling")]
        [Tooltip("Downward speed, in metres per second, above which a landing is fatal. About a 22 m drop.")]
        [SerializeField] float fatalFallSpeed = 36f;

        [Tooltip("Downward speed at which the miner starts to streak like a meteor.")]
        [SerializeField] float meteorSpeed = 28f;

        [Header("Body")]
        [SerializeField] float standHeight = 1.75f;
        [SerializeField] float crouchHeight = 1.1f;

        readonly NetworkVariable<Vector2> aim = new NetworkVariable<Vector2>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        readonly NetworkVariable<bool> crouched = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        Rigidbody2D body;
        CapsuleCollider2D capsule;
        GrapnelRope rope;
        TerrainNetwork terrain;
        ContactFilter2D groundFilter;
        MinerCommands commands;
        float lastGroundedTime = float.NegativeInfinity;
        float lastJumpPressTime = float.NegativeInfinity;
        bool rising;
        bool placed;
        float submersion;
        float fallSpeed;
        float waitForOthersUntil;

        /// <summary>The miner this machine controls, if any.</summary>
        public static MinerMotor Local { get; private set; }

        /// <summary>Where the miner aims, in world space. Synced from the owner.</summary>
        public Vector2 Aim => aim.Value;

        public bool Crouched => crouched.Value;

        public bool Grounded { get; private set; }

        /// <summary>How much of the miner is under water, 0 to 1.</summary>
        public float Submersion => submersion;

        /// <summary>Downward speed above which a fall streaks like a meteor.</summary>
        public float MeteorSpeed => meteorSpeed;

        /// <summary>Shoulder height, where tools and the rope attach.</summary>
        public Vector2 Shoulder => (Vector2)transform.position + Vector2.up * (Crouched ? 0.05f : 0.35f);

        public float MoveInput => commands.Move;

        /// <summary>This frame's intent from the owner's devices or <see cref="ScriptedCommands"/>.</summary>
        public MinerCommands Commands => commands;

        /// <summary>When set, replaces device input. For tests and, later, bots.</summary>
        public MinerCommands? ScriptedCommands { get; set; }

        public Rigidbody2D Body => body;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            capsule = GetComponent<CapsuleCollider2D>();
            rope = GetComponent<GrapnelRope>();
            groundFilter = new ContactFilter2D { useLayerMask = true, useNormalAngle = true, minNormalAngle = 45f, maxNormalAngle = 135f };
        }

        public override void OnNetworkSpawn()
        {
            groundFilter.layerMask = GameLayers.SolidMask;
            body.gravityScale = gravityScale;
            crouched.OnValueChanged += (_, isCrouched) => ApplyCrouch(isCrouched);
            ApplyCrouch(crouched.Value);
            if (!IsOwner)
                return;
            Local = this;
            body.simulated = false; // Held until the terrain arrives and a spawn point is chosen.
            waitForOthersUntil = Time.time + 1.5f;
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this)
                Local = null;
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner)
                return;

            if (!placed)
            {
                TryPlace();
                return;
            }

            var previous = commands;
            commands = ScriptedCommands ?? MinerCommands.FromDevices(Camera.main, aim.Value);
            commands.JumpPressed = commands.Jump && !previous.Jump;
            commands.RopePressed = commands.Rope && !previous.Rope;
            commands.FirePressed = commands.Fire && !previous.Fire;
            if (commands.JumpPressed)
                lastJumpPressTime = Time.time;
            if ((commands.Aim - aim.Value).sqrMagnitude > 0.0004f)
                aim.Value = commands.Aim;
        }

        void FixedUpdate()
        {
            if (!IsSpawned || !IsOwner || !placed)
                return;

            Grounded = body.IsTouching(groundFilter);
            if (Grounded)
                lastGroundedTime = Time.time;
            var water = WaterNetwork.Instance != null ? WaterNetwork.Instance.Grid : null;
            submersion = water != null ? water.Submersion(transform.position, standHeight) : 0f;

            bool roped = rope != null && rope.IsAttached;
            UpdateCrouch(commands.Crouch && !roped);
            TrackFall(roped);

            if (roped)
            {
                body.gravityScale = gravityScale;
                // The rope steers now. Drop any queued jump so letting go doesn't hop.
                lastJumpPressTime = float.NegativeInfinity;
                rising = false;
                return;
            }

            Vector2 velocity = body.linearVelocity;
            velocity.x = Horizontal(velocity.x);
            velocity.y = Vertical(velocity.y);
            if (submersion > 0f)
            {
                // Wading: water drags at the body, and heavy boots sink at a steady pace.
                float drag = 1f - Mathf.Clamp01(3f * submersion * Time.fixedDeltaTime);
                velocity.x *= drag;
                if (velocity.y > 0f)
                    velocity.y *= drag;
                velocity.y = Mathf.Max(velocity.y, -Mathf.Lerp(40f, 3.5f, submersion));
            }

            // Standing still on a slope: switch gravity off so the miner doesn't creep downhill
            // on its frictionless body. It comes back the moment the ground goes away.
            bool idleOnGround = Grounded && commands.Move == 0f && !rising && velocity.y <= 0.01f;
            body.gravityScale = idleOnGround ? 0f : gravityScale;
            if (idleOnGround)
                velocity.y = 0f;
            body.linearVelocity = velocity;
        }

        /// <summary>A long fall onto ground is fatal. Water, a rope or a ledge catch the miner.</summary>
        void TrackFall(bool roped)
        {
            if (roped || submersion > 0.3f)
            {
                fallSpeed = 0f;
                return;
            }
            if (!Grounded)
            {
                fallSpeed = Mathf.Min(fallSpeed, body.linearVelocity.y);
                return;
            }
            if (fallSpeed < -fatalFallSpeed)
            {
                var health = GetComponent<MinerHealth>();
                if (health != null)
                    health.ReportHardLanding(transform.position);
            }
            fallSpeed = 0f;
        }

        float Horizontal(float vx)
        {
            float target = commands.Move * runSpeed * (Crouched ? crouchSpeedFactor : 1f) * (1f - 0.55f * submersion);
            if (!Grounded)
            {
                // Air: input adds speed toward its direction but never brakes extra momentum.
                if (commands.Move == 0f)
                    return vx;
                if (Mathf.Sign(vx) == Mathf.Sign(commands.Move) && Mathf.Abs(vx) >= Mathf.Abs(target))
                    return vx;
                return Mathf.MoveTowards(vx, target, airAcceleration * Time.fixedDeltaTime);
            }

            bool speedingUp = commands.Move != 0f && Mathf.Sign(commands.Move) == Mathf.Sign(vx) && Mathf.Abs(vx) < Mathf.Abs(target);
            bool starting = commands.Move != 0f && Mathf.Abs(vx) < 0.05f;
            float rate = speedingUp || starting ? groundAcceleration : groundDeceleration;
            return Mathf.MoveTowards(vx, target, rate * Time.fixedDeltaTime);
        }

        float Vertical(float vy)
        {
            bool canJump = Time.time - lastGroundedTime <= coyoteTime && !Crouched;
            bool wantsJump = Time.time - lastJumpPressTime <= jumpBuffer || (commands.Jump && Grounded);
            if (canJump && wantsJump && !rising)
            {
                float gravity = -Physics2D.gravity.y * gravityScale;
                vy = Mathf.Sqrt(2f * gravity * jumpHeight) * (1f - 0.4f * submersion);
                lastJumpPressTime = float.NegativeInfinity;
                lastGroundedTime = float.NegativeInfinity;
                rising = true;
                return vy;
            }

            if (rising && (vy <= 0f || Grounded && vy <= 0.01f))
                rising = false;
            if (rising && !commands.Jump)
            {
                vy *= jumpCutFactor;
                rising = false;
            }
            return vy;
        }

        void UpdateCrouch(bool wantCrouch)
        {
            if (wantCrouch == crouched.Value)
                return;
            if (!wantCrouch && !HasHeadroom())
                return;
            crouched.Value = wantCrouch;
        }

        bool HasHeadroom()
        {
            Vector2 feet = (Vector2)transform.position + Vector2.down * (standHeight * 0.5f);
            Vector2 center = feet + Vector2.up * (standHeight * 0.5f + 0.02f);
            var size = new Vector2(capsule.size.x * 0.9f, standHeight - 0.04f);
            return Physics2D.OverlapCapsule(center, size, CapsuleDirection2D.Vertical, 0f, GameLayers.TerrainMask) == null;
        }

        void ApplyCrouch(bool isCrouched)
        {
            float height = isCrouched ? crouchHeight : standHeight;
            capsule.size = new Vector2(capsule.size.x, height);
            capsule.offset = new Vector2(0f, (height - standHeight) * 0.5f);
        }

        void TryPlace()
        {
            if (terrain == null)
                terrain = FindAnyObjectByType<TerrainNetwork>();
            if (terrain == null || !terrain.Ready)
                return;
            // Wait for the water to arrive too, so the spawn point can avoid it.
            if (Time.time < waitForOthersUntil + 1.5f && (WaterNetwork.Instance == null || WaterNetwork.Instance.Grid == null || Time.time < waitForOthersUntil - 0.9f))
                return;
            // Wait briefly for other miners to be placed, so we spawn away from where they are.
            if (Time.time < waitForOthersUntil)
                foreach (var other in FindObjectsByType<MinerMotor>())
                    if (other != this && other.IsSpawned && (Vector2)other.transform.position == Vector2.zero)
                        return;
            transform.position = MinerSpawns.Choose(terrain.Grid, this, standHeight);
            body.linearVelocity = Vector2.zero;
            body.simulated = true;
            placed = true;
        }

        /// <summary>Server: shoves the miner. The owner moves it, so the push runs there.</summary>
        public void Knockback(Vector2 velocityChange) => KnockbackRpc(velocityChange);

        [Rpc(SendTo.Owner)]
        void KnockbackRpc(Vector2 velocityChange)
        {
            if (body.simulated)
                body.linearVelocity += velocityChange;
        }

        /// <summary>Moves the miner to a fresh spawn point, away from other players.</summary>
        public void Respawn()
        {
            if (!IsOwner)
                return;
            if (rope != null)
                rope.Release();
            placed = false;
            body.simulated = false;
            TryPlace();
        }
    }
}
