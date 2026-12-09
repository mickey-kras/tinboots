using System;
using Tinboots.Gameplay.Blood;
using Tinboots.Gameplay.Terrain;
using Tinboots.Gameplay.Water;
using Tinboots.Gameplay.Weapons;
using Tinboots.Networking;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Miner
{
    public enum HitRegion : byte
    {
        Legs,
        Body,
        Head,
    }

    /// <summary>
    /// Health, frags and deaths. The server owns all of it. When health runs out, the server
    /// scores the frag and tells the owner to respawn at once with full health and ammunition,
    /// behind a moment of spawn protection.
    /// </summary>
    [RequireComponent(typeof(MinerMotor))]
    public sealed class MinerHealth : NetworkBehaviour
    {
        public const int MaxHealth = 100;

        [SerializeField] float spawnProtection = 1.2f;

        readonly NetworkVariable<int> health = new NetworkVariable<int>(MaxHealth);
        readonly NetworkVariable<int> frags = new NetworkVariable<int>();
        readonly NetworkVariable<int> deaths = new NetworkVariable<int>();

        /// <summary>Seconds a miner can stay under water before drowning starts.</summary>
        public const float BreathSeconds = 8f;

        readonly NetworkVariable<byte> breath = new NetworkVariable<byte>(100);

        float protectedUntil;
        float breathLeft = BreathSeconds;
        float drownTimer;

        /// <summary>Raised on every machine when health changes: before, after.</summary>
        public event Action<int, int> HealthChanged;

        /// <summary>A weapon id meaning "no weapon", for self-eliminations.</summary>
        public const byte NoWeapon = 255;

        /// <summary>A weapon id meaning "fell from too high", for the kill feed.</summary>
        public const byte FallWeapon = 254;

        /// <summary>A weapon id meaning "ran out of breath", for the kill feed.</summary>
        public const byte DrownWeapon = 253;

        /// <summary>Raised on every machine for each elimination: killer, victim, headshot, weapon id.</summary>
        public static event Action<ulong, ulong, bool, byte> Eliminated;

        public int Health => health.Value;

        public int Frags => frags.Value;

        public int Deaths => deaths.Value;

        /// <summary>Remaining breath, 0 to 100. Below 100 only while the head is under water.</summary>
        public int Breath => breath.Value;

        public string DisplayName =>
            MatchSession.Instance != null ? MatchSession.Instance.NameOf(OwnerClientId) : $"Player {OwnerClientId + 1}";

        public override void OnNetworkSpawn()
        {
            health.OnValueChanged += (before, after) => HealthChanged?.Invoke(before, after);
            if (IsServer)
                protectedUntil = Time.time + spawnProtection;
        }

        void FixedUpdate()
        {
            if (!IsServer || !IsSpawned || health.Value <= 0)
                return;
            var water = WaterNetwork.Instance != null ? WaterNetwork.Instance.Grid : null;
            bool crouching = GetComponent<MinerMotor>().Crouched;
            Vector2 head = (Vector2)transform.position + Vector2.up * (crouching ? 0.4f : 0.72f);
            if (water != null && water.IsWater(head))
            {
                breathLeft = Mathf.Max(0f, breathLeft - Time.fixedDeltaTime);
                if (breathLeft <= 0f)
                {
                    drownTimer += Time.fixedDeltaTime;
                    if (drownTimer >= 0.4f)
                    {
                        drownTimer = 0f;
                        ApplyDamage(10, OwnerClientId, head, Vector2.up, false, DrownWeapon);
                    }
                }
            }
            else
            {
                breathLeft = Mathf.Min(BreathSeconds, breathLeft + Time.fixedDeltaTime * 4f);
                drownTimer = 0f;
            }
            byte shown = (byte)Mathf.RoundToInt(breathLeft / BreathSeconds * 100f);
            if (breath.Value != shown)
                breath.Value = shown;
        }

        /// <summary>Which part of the miner a point on their body is.</summary>
        public HitRegion RegionAt(Vector2 point, Collider2D body)
        {
            Bounds bounds = body.bounds;
            float height = Mathf.InverseLerp(bounds.min.y, bounds.max.y, point.y);
            if (height > 0.82f)
                return HitRegion.Head;
            return height < 0.4f ? HitRegion.Legs : HitRegion.Body;
        }

        /// <summary>Server only. Returns the damage actually dealt.</summary>
        public int ApplyHit(WeaponSpec spec, float energyFraction, HitRegion region, ulong attacker, Vector2 point, Vector2 direction)
        {
            float multiplier = region == HitRegion.Head ? spec.HeadMultiplier
                : region == HitRegion.Legs ? spec.LegMultiplier : 1f;
            int damage = Mathf.Max(1, Mathf.RoundToInt(spec.Damage * multiplier * Mathf.Clamp01(energyFraction)));
            return ApplyDamage(damage, attacker, point, direction, region == HitRegion.Head, spec.Id);
        }

        /// <summary>Server only: any damage, from rounds, blades or blasts. Returns damage dealt.</summary>
        public int ApplyDamage(int damage, ulong attacker, Vector2 point, Vector2 direction, bool headshot, byte weapon)
        {
            if (!IsServer || damage <= 0 || Time.time < protectedUntil || health.Value <= 0)
                return 0;
            if (IsFriendly(attacker))
                return 0;
            damage = Mathf.Min(damage, health.Value);
            health.Value -= damage;
            HitRpc(point, direction, headshot);
            if (health.Value == 0)
                Eliminate(attacker, headshot, weapon, direction);
            return damage;
        }

        /// <summary>Owner: this miner just landed after an exceptionally long fall.</summary>
        public void ReportHardLanding(Vector2 at) => HardLandingRpc(at);

        /// <summary>
        /// The fall kills the faller in a splatter. Anyone under them dies too, and anyone close
        /// is hurt and thrown clear.
        /// </summary>
        [Rpc(SendTo.Server)]
        void HardLandingRpc(Vector2 at)
        {
            if (health.Value <= 0 || Vector2.Distance(at, transform.position) > 3f)
                return;
            foreach (var other in FindObjectsByType<MinerHealth>())
            {
                if (other == this || other.Health <= 0)
                    continue;
                float distance = Vector2.Distance(other.transform.position, at);
                Vector2 away = ((Vector2)other.transform.position - at).normalized;
                if (distance < 1f)
                    other.ApplyDamage(other.Health, OwnerClientId, other.transform.position, Vector2.down, false, FallWeapon);
                else if (distance < 3.5f)
                {
                    float scale = 1f - distance / 3.5f;
                    other.ApplyDamage(Mathf.Max(1, Mathf.RoundToInt(45f * scale)), OwnerClientId, other.transform.position, away, false, FallWeapon);
                    other.GetComponent<MinerMotor>().Knockback((away + Vector2.up * 0.5f).normalized * (12f * scale));
                }
            }
            health.Value = 0;
            Eliminate(OwnerClientId, false, FallWeapon, Vector2.up);
        }

        /// <summary>Server only. Kills the miner outright, as if by its own hand.</summary>
        public void Suicide()
        {
            if (IsServer && health.Value > 0)
            {
                health.Value = 0;
                Eliminate(OwnerClientId, false, NoWeapon, Vector2.up);
            }
        }

        /// <summary>A teammate's hit while friendly fire is off. Your own blast still hurts you.</summary>
        bool IsFriendly(ulong attacker)
        {
            var session = MatchSession.Instance;
            if (session == null || !session.IsTeamMode || session.Settings.Value.FriendlyFire || attacker == OwnerClientId)
                return false;
            return session.TryGet(attacker, out var a) && session.TryGet(OwnerClientId, out var v) && a.Team == v.Team;
        }

        void Eliminate(ulong attacker, bool headshot, byte weapon, Vector2 direction)
        {
            deaths.Value++;
            if (attacker != OwnerClientId)
            {
                foreach (var other in FindObjectsByType<MinerHealth>())
                    if (other.OwnerClientId == attacker)
                        other.frags.Value++;
            }
            else
            {
                frags.Value--;
            }
            EliminatedRpc(attacker, headshot, weapon, transform.position, direction);
            health.Value = MaxHealth;
            breathLeft = BreathSeconds;
            protectedUntil = Time.time + spawnProtection;
            RespawnRpc();
        }

        [Rpc(SendTo.Everyone)]
        void HitRpc(Vector2 point, Vector2 direction, bool headshot)
        {
            if (BloodSystem.Instance == null)
                return;
            // Blood sprays out of the wound, and a smaller spurt leaves the exit side.
            BloodSystem.Instance.Spray(point, direction, headshot ? 26 : 12, 5f, 50f);
            BloodSystem.Instance.Spray(point, -direction * 0.6f + Vector2.up * 0.3f, headshot ? 10 : 5, 3f, 70f);
        }

        [Rpc(SendTo.Everyone)]
        void EliminatedRpc(ulong attacker, bool headshot, byte weapon, Vector2 at, Vector2 direction)
        {
            bool splat = weapon == FallWeapon;
            var view = GetComponent<MinerView>();
            if (view != null && !splat)
                view.LeaveCorpse(direction, headshot, weapon);
            if (BloodSystem.Instance != null)
            {
                BloodSystem.Instance.Spray(at + Vector2.up * 0.5f, Vector2.up, splat ? 220 : 70, splat ? 9f : 6.5f, 360f);
                if (splat)
                    BloodSystem.Instance.Spray(at, Vector2.up, 120, 5f, 160f);
            }
            Eliminated?.Invoke(attacker, OwnerClientId, headshot, weapon);
        }

        [Rpc(SendTo.Owner)]
        void RespawnRpc()
        {
            GetComponent<MinerMotor>().Respawn();
            var weapons = GetComponent<MinerWeapons>();
            if (weapons != null)
                weapons.Refill();
        }

        /// <summary>Owner: ask the server to eliminate this miner, for testing.</summary>
        public void RequestSuicide() => SuicideRpc();

        [Rpc(SendTo.Server)]
        void SuicideRpc() => Suicide();
    }
}
