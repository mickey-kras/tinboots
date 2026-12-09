using Tinboots.Gameplay.Weapons;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Miner
{
    /// <summary>
    /// How a miner looks. Shows the drawn, rigged character chosen for this player from the
    /// roster and poses it every frame (see <see cref="MinerRigAnimator"/>). Without a roster it
    /// falls back to a grey capsule with a bar for the held weapon. When you hold concrete, a
    /// frame shows where the block will go.
    /// </summary>
    [RequireComponent(typeof(MinerMotor))]
    public sealed class MinerView : NetworkBehaviour
    {
        const int TexWidth = 60;
        const int TexHeight = 176;
        const float PixelsPerUnit = 100f;

        [SerializeField] Material lineMaterial;
        [SerializeField] CharacterRoster roster;
        [SerializeField] Color localTint = new Color(1f, 0.86f, 0.62f);
        [SerializeField] Color remoteTint = new Color(0.68f, 0.82f, 1f);

        static Sprite placeholder;

        const float SwingSeconds = 0.22f;

        readonly NetworkVariable<byte> character = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        MinerMotor motor;
        MinerWeapons weapons;
        MinerHealth health;
        Grapnel.GrapnelRope rope;
        MinerRig rig;
        MinerRigAnimator animator;
        Vector2 lastPosition;
        Vector2 velocity;
        float lastHurtTime = float.NegativeInfinity;
        bool wasWet;
        LineRenderer ghost;
        SpriteRenderer bodyRenderer;
        SpriteRenderer lampRenderer;
        LineRenderer aimBar;

        void Awake()
        {
            motor = GetComponent<MinerMotor>();
            weapons = GetComponent<MinerWeapons>();
            health = GetComponent<MinerHealth>();
            rope = GetComponent<Grapnel.GrapnelRope>();
            if (placeholder == null)
                placeholder = BuildSprite();

            bodyRenderer = new GameObject("Body").AddComponent<SpriteRenderer>();
            bodyRenderer.transform.SetParent(transform, false);
            bodyRenderer.sprite = placeholder;
            bodyRenderer.sortingOrder = 20;

            lampRenderer = new GameObject("Lamp").AddComponent<SpriteRenderer>();
            lampRenderer.transform.SetParent(bodyRenderer.transform, false);
            lampRenderer.sprite = placeholder;
            lampRenderer.color = new Color(1f, 0.95f, 0.6f);
            lampRenderer.transform.localScale = new Vector3(0.22f, 0.075f, 1f);
            lampRenderer.sortingOrder = 21;

            aimBar = new GameObject("Aim").AddComponent<LineRenderer>();
            aimBar.transform.SetParent(transform, false);
            aimBar.useWorldSpace = true;
            aimBar.sharedMaterial = lineMaterial;
            aimBar.positionCount = 2;
            aimBar.widthMultiplier = 0.09f;
            aimBar.startColor = new Color(0.2f, 0.18f, 0.16f);
            aimBar.endColor = new Color(0.2f, 0.18f, 0.16f);
            aimBar.sortingOrder = 22;

            ghost = new GameObject("Placement").AddComponent<LineRenderer>();
            ghost.transform.SetParent(transform, false);
            ghost.useWorldSpace = true;
            ghost.sharedMaterial = lineMaterial;
            ghost.loop = true;
            ghost.positionCount = 4;
            ghost.widthMultiplier = 0.04f;
            ghost.sortingOrder = 23;
            ghost.enabled = false;
        }

        public override void OnNetworkSpawn()
        {
            bodyRenderer.color = IsOwner ? localTint : remoteTint;
            character.OnValueChanged += (_, _) => BuildRig();
            if (health != null)
                health.HealthChanged += (before, after) => { if (after < before) lastHurtTime = Time.time; };
            // The miner picked in the lobby, or, in the sandbox, turns through the roster.
            if (IsOwner && roster != null && roster.Characters.Count > 0)
            {
                var session = Tinboots.Networking.MatchSession.Instance;
                character.Value = session != null && session.TryGet(OwnerClientId, out var entry)
                    ? entry.Character
                    : (byte)(OwnerClientId % (ulong)roster.Characters.Count);
            }
            BuildRig();
            lastPosition = transform.position;
        }

        /// <summary>Leaves a ragdoll where this miner fell, hanging on the rope if they were on it.</summary>
        public void LeaveCorpse(Vector2 shotDirection, bool headshot, byte weapon)
        {
            if (rig == null)
                return;
            Vector2 anchor = default;
            bool hanging = rope != null && rope.TryGetRopeTarget(out anchor);
            Corpse.Spawn(rig, IsOwner ? motor.Body.linearVelocity : velocity, shotDirection, headshot, weapon, hanging, anchor, lineMaterial);
        }

        void BuildRig()
        {
            if (rig != null)
                Destroy(rig.gameObject);
            rig = null;
            var prefab = roster != null ? roster.Get(character.Value) : null;
            if (prefab == null)
                return;
            rig = Instantiate(prefab, transform).GetComponent<MinerRig>();
            rig.transform.localPosition = Vector3.zero;
            animator = rig.gameObject.AddComponent<MinerRigAnimator>();
            animator.Init(rig, roster);
            bodyRenderer.enabled = lampRenderer.enabled = aimBar.enabled = false;
        }

        void Update()
        {
            float fall = IsOwner ? motor.Body.linearVelocity.y : velocity.y;
            if (fall < -motor.MeteorSpeed && Tinboots.Gameplay.Terrain.TerrainHitFx.Instance != null)
            {
                // Streaking down like a meteor: a trail of flame and soot above the head.
                var fx = Tinboots.Gameplay.Terrain.TerrainHitFx.Instance;
                fx.Burst((Vector2)transform.position + Vector2.up * 0.9f, Vector2.up, new Color(1f, 0.6f, 0.2f), 3, 4f, 0.09f, 50f, 0.15f, 0.4f);
                fx.Burst((Vector2)transform.position + Vector2.up * 1.1f, Vector2.up, new Color(0.2f, 0.18f, 0.17f), 1, 2f, 0.16f, 40f, 0.3f, 0.7f);
            }
            var water = Water.WaterNetwork.Instance != null ? Water.WaterNetwork.Instance.Grid : null;
            bool wet = water != null && water.IsWater((Vector2)transform.position + Vector2.up * 0.1f);
            if (wet != wasWet && Tinboots.Gameplay.Terrain.TerrainHitFx.Instance != null && Mathf.Abs(velocity.y) > 2f)
                Tinboots.Gameplay.Terrain.TerrainHitFx.Instance.Burst((Vector2)transform.position + Vector2.up * 0.1f, Vector2.up, new Color(0.78f, 0.93f, 0.96f), 18, 5f, 0.06f, 80f, 0.3f, 0.8f);
            wasWet = wet;
            Vector2 position = transform.position;
            if (Time.deltaTime > 0f)
                velocity = Vector2.Lerp(velocity, (position - lastPosition) / Time.deltaTime, 0.35f);
            lastPosition = position;
        }

        void PoseRig()
        {
            bool grounded = IsOwner ? motor.Grounded
                : Physics2D.Raycast(transform.position, Vector2.down, 0.95f, GameLayers.SolidMask & ~(1 << gameObject.layer)).collider != null;
            Vector2 ropeTarget = default;
            bool hasRope = rope != null && rope.TryGetRopeTarget(out ropeTarget);
            var state = new MinerRigAnimator.State
            {
                Position = transform.position,
                Velocity = IsOwner ? motor.Body.linearVelocity : velocity,
                Aim = motor.Aim,
                Grounded = grounded,
                Crouched = motor.Crouched,
                Weapon = weapons != null ? weapons.Current : null,
                SwingAge = weapons != null ? Time.time - weapons.LastSwingTime : 99f,
                Charge = weapons != null ? weapons.Charge : -1f,
                HasRope = hasRope,
                RopeTarget = ropeTarget,
                LastShotAge = weapons != null ? Time.time - weapons.LastShotTime : 99f,
                LastHurtAge = Time.time - lastHurtTime,
            };
            animator.Pose(state, Time.deltaTime);
        }

        void LateUpdate()
        {
            if (rig != null)
                PoseRig();

            Vector2 shoulder = motor.Shoulder;
            Vector2 aim = motor.Aim - shoulder;
            if (aim.sqrMagnitude < 1e-4f)
                aim = Vector2.right;
            aim.Normalize();
            bool facingRight = aim.x >= 0f;

            float heightScale = motor.Crouched ? 1.1f / 1.75f : 1f;
            bodyRenderer.transform.localScale = new Vector3(1f, heightScale, 1f);
            bodyRenderer.transform.localPosition = new Vector3(0f, (heightScale - 1f) * 0.875f, 0f);
            lampRenderer.transform.localPosition = new Vector3(facingRight ? 0.2f : -0.2f, 0.62f, 0f);

            WeaponSpec spec = weapons != null ? weapons.Current : null;
            float length = spec != null ? spec.Length : 0.85f;
            Vector2 barDirection = aim;
            if (spec != null && spec.Kind == WeaponKind.Melee)
            {
                // Wind up overhead, strike down through the aim line, follow through.
                float t = (Time.time - weapons.LastSwingTime) / SwingSeconds;
                float angle = t >= 0f && t <= 1f ? Mathf.Lerp(80f, -45f, t) : 25f;
                barDirection = Quaternion.Euler(0f, 0f, facingRight ? angle : -angle) * aim;
            }
            aimBar.SetPosition(0, shoulder);
            aimBar.SetPosition(1, shoulder + barDirection * length);

            bool placing = IsOwner && spec != null && spec.Kind == WeaponKind.Placeable && weapons.Magazine > 0;
            ghost.enabled = placing;
            if (placing)
            {
                Vector2 c = weapons.PlacementTarget;
                const float h = 0.5f;
                ghost.SetPosition(0, c + new Vector2(-h, -h));
                ghost.SetPosition(1, c + new Vector2(h, -h));
                ghost.SetPosition(2, c + new Vector2(h, h));
                ghost.SetPosition(3, c + new Vector2(-h, h));
                bool clear = Physics2D.OverlapBox(c, Vector2.one * 0.96f, 0f, LayerMask.GetMask(GameLayers.MinerName)) == null;
                Color colour = clear ? new Color(0.5f, 1f, 0.5f, 0.9f) : new Color(1f, 0.35f, 0.3f, 0.9f);
                ghost.startColor = colour;
                ghost.endColor = colour;
            }
        }

        /// <summary>A grey capsule with a dark ink outline, drawn once and shared.</summary>
        static Sprite BuildSprite()
        {
            var texture = new Texture2D(TexWidth, TexHeight, TextureFormat.RGBA32, false) { name = "Miner Placeholder" };
            var ink = new Color32(40, 28, 20, 255);
            var fill = new Color32(200, 196, 188, 255);
            float radius = TexWidth * 0.5f;
            for (int y = 0; y < TexHeight; y++)
            {
                for (int x = 0; x < TexWidth; x++)
                {
                    float cx = x + 0.5f - radius;
                    float cy = Mathf.Clamp(y + 0.5f, radius, TexHeight - radius);
                    float d = Mathf.Sqrt(cx * cx + (y + 0.5f - cy) * (y + 0.5f - cy));
                    Color32 c = d > radius ? new Color32(0, 0, 0, 0) : d > radius - 3.5f ? ink : fill;
                    texture.SetPixel(x, y, c);
                }
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, TexWidth, TexHeight), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }
    }
}
