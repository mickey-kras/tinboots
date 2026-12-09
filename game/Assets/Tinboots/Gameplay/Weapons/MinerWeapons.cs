using Tinboots.Gameplay.Miner;
using Tinboots.Gameplay.Terrain;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Weapons
{
    /// <summary>
    /// A miner's weapons and tools. The owner handles the trigger, ammunition, reloads, recoil
    /// and spread, then asks the server to act: fire a round, swing the pickaxe, throw dynamite
    /// or pour a block. The server checks reach and decides every outcome.
    /// </summary>
    [RequireComponent(typeof(MinerMotor))]
    public sealed class MinerWeapons : NetworkBehaviour
    {
        [SerializeField] GameObject dynamitePrefab;

        readonly NetworkVariable<byte> equipped = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        MinerMotor motor;
        bool[] owned;
        int[] magazine;
        int[] reserve;
        float nextUseTime;
        float reloadDoneTime;
        float recoilIndex;
        float lastShotTime = float.NegativeInfinity;
        float chargeStart = -1f;
        float serverNextUseTime;

        public WeaponSpec Current => WeaponSpec.Get(equipped.Value) ?? WeaponSpec.Carbine;

        public int Magazine => magazine != null ? magazine[Current.Id] : 0;

        public int Reserve => reserve != null ? reserve[Current.Id] : 0;

        public bool Reloading => Time.time < reloadDoneTime;

        /// <summary>Whether this miner carries the weapon or tool right now.</summary>
        public bool Owns(byte id) => owned != null && id < owned.Length && owned[id];

        /// <summary>Spread in degrees either side right now, for the crosshair.</summary>
        public float CurrentInaccuracy { get; private set; }

        /// <summary>How hard a held throw would go, from 0 to 1, or -1 when not charging.</summary>
        public float Charge => chargeStart < 0f ? -1f : Mathf.Clamp01((Time.time - chargeStart) / Current.ChargeSeconds);

        /// <summary>When this machine's miner last fired, for the recoil pose. Owner only.</summary>
        public float LastShotTime => lastShotTime;

        /// <summary>When the last pickaxe swing started, for drawing it. Set on every machine.</summary>
        public float LastSwingTime { get; private set; } = float.NegativeInfinity;

        /// <summary>Where a block would go right now: in front of the miner, within reach.</summary>
        public Vector2 PlacementTarget
        {
            get
            {
                Vector2 offset = Vector2.ClampMagnitude(motor.Aim - motor.Shoulder, WeaponSpec.Concrete.Reach);
                return SnapToCell(motor.Shoulder + offset);
            }
        }

        /// <summary>Where rounds leave the barrel, in world space.</summary>
        public Vector2 Muzzle => motor.Shoulder + AimDirection * Current.Length;

        public Vector2 AimDirection
        {
            get
            {
                Vector2 aim = motor.Aim - motor.Shoulder;
                return aim.sqrMagnitude < 1e-4f ? Vector2.right : aim.normalized;
            }
        }

        void Awake() => motor = GetComponent<MinerMotor>();

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
                Refill();
        }

        /// <summary>
        /// The kit every miner spawns with: a loaded basic pistol, a few building and utility
        /// items, and the permanent pickaxe. Everything else comes from pickups on the map.
        /// </summary>
        public void Refill()
        {
            owned = new bool[WeaponSpec.All.Length];
            magazine = new int[WeaponSpec.All.Length];
            reserve = new int[WeaponSpec.All.Length];
            foreach (var spec in WeaponSpec.All)
            {
                bool start = spec.Kind != WeaponKind.Gun || spec.Id == WeaponSpec.Pistol.Id;
                owned[spec.Id] = start;
                if (start)
                {
                    magazine[spec.Id] = spec.Magazine;
                    reserve[spec.Id] = spec.Reserve;
                }
            }
            reloadDoneTime = 0f;
            recoilIndex = 0f;
            chargeStart = -1f;
            if (IsSpawned && IsOwner)
                equipped.Value = WeaponSpec.Pistol.Id;
        }

        /// <summary>
        /// Picks up a gun. A new gun arrives loaded and is raised at once; one already carried
        /// gets spare ammunition instead, up to twice its usual reserve.
        /// </summary>
        public void Grant(byte id)
        {
            WeaponSpec spec = WeaponSpec.Get(id);
            if (spec == null || spec.Kind != WeaponKind.Gun || owned == null)
                return;
            if (owned[id])
            {
                reserve[id] = Mathf.Min(spec.Reserve * 2, reserve[id] + spec.Reserve);
                return;
            }
            owned[id] = true;
            magazine[id] = spec.Magazine;
            reserve[id] = spec.Reserve;
            Equip(id);
        }

        /// <summary>The server tells the miner's owner to take a pickup.</summary>
        [Rpc(SendTo.Owner)]
        public void GrantRpc(byte id) => Grant(id);

        void Equip(int slot)
        {
            equipped.Value = (byte)slot;
            reloadDoneTime = 0f;
            recoilIndex = 0f;
            chargeStart = -1f;
            nextUseTime = Time.time + 0.25f; // Time to bring the new weapon up.
        }

        /// <summary>An empty gun is discarded. Raise the best gun still carried, or the pickaxe.</summary>
        void DiscardIfEmpty(WeaponSpec spec)
        {
            if (spec.Kind != WeaponKind.Gun || Reloading || magazine[spec.Id] > 0 || reserve[spec.Id] > 0 || Time.time < nextUseTime)
                return;
            owned[spec.Id] = false;
            for (int id = WeaponSpec.All.Length - 1; id >= 0; id--)
            {
                var other = WeaponSpec.All[id];
                if (other.Kind == WeaponKind.Gun && owned[id] && magazine[id] + reserve[id] > 0)
                {
                    Equip(id);
                    return;
                }
            }
            Equip(WeaponSpec.Pickaxe.Id);
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner || magazine == null)
                return;

            MinerCommands commands = motor.Commands;
            HandleSwitch(commands);
            WeaponSpec spec = Current;
            DiscardIfEmpty(spec);
            spec = Current;

            if (Time.time - lastShotTime > spec.RecoveryDelay)
                recoilIndex = Mathf.Max(0f, recoilIndex - spec.RecoveryRate * Time.deltaTime);
            CurrentInaccuracy = spec.Kind == WeaponKind.Gun ? Inaccuracy(spec) : 0f;

            switch (spec.Kind)
            {
                case WeaponKind.Gun:
                    UpdateGun(spec, commands);
                    break;
                case WeaponKind.Melee:
                    if (commands.Fire && Time.time >= nextUseTime)
                    {
                        nextUseTime = Time.time + spec.Interval;
                        LastSwingTime = Time.time;
                        SwingRpc(AimDirection);
                    }
                    break;
                case WeaponKind.Throwable:
                    UpdateThrow(spec, commands);
                    break;
                case WeaponKind.Placeable:
                    if (commands.FirePressed && Time.time >= nextUseTime && magazine[spec.Id] > 0 && CanPlace(PlacementTarget))
                    {
                        nextUseTime = Time.time + spec.Interval;
                        magazine[spec.Id]--;
                        PlaceRpc(PlacementTarget);
                    }
                    break;
            }
        }

        void UpdateGun(WeaponSpec spec, MinerCommands commands)
        {
            if (Reloading)
                return;
            if (reloadDoneTime > 0f)
                FinishReload(spec);
            if (commands.Reload)
            {
                StartReload(spec);
                return;
            }
            bool trigger = spec.Automatic ? commands.Fire : commands.FirePressed;
            if (!trigger || Time.time < nextUseTime)
                return;
            if (magazine[spec.Id] <= 0)
            {
                StartReload(spec);
                return;
            }
            Shoot(spec);
        }

        void UpdateThrow(WeaponSpec spec, MinerCommands commands)
        {
            if (chargeStart < 0f)
            {
                if (commands.FirePressed && Time.time >= nextUseTime && magazine[spec.Id] > 0)
                    chargeStart = Time.time;
                return;
            }
            if (commands.Fire)
                return;
            float speed = Mathf.Lerp(spec.ThrowSpeedMin, spec.ThrowSpeedMax, Charge);
            chargeStart = -1f;
            nextUseTime = Time.time + spec.Interval;
            magazine[spec.Id]--;
            Vector2 velocity = AimDirection * speed + motor.Body.linearVelocity * 0.5f;
            ThrowRpc(motor.Shoulder + AimDirection * 0.4f, velocity);
        }

        void HandleSwitch(MinerCommands commands)
        {
            int slot = commands.SelectSlot;
            if (commands.CycleWeapon != 0)
            {
                // Step to the next weapon carried in that direction.
                slot = equipped.Value;
                do
                    slot += commands.CycleWeapon;
                while (slot >= 0 && slot < WeaponSpec.All.Length && !owned[slot]);
            }
            if (slot < 0 || slot >= WeaponSpec.All.Length || slot == equipped.Value || !owned[slot])
                return;
            Equip(slot);
        }

        void Shoot(WeaponSpec spec)
        {
            float facing = AimDirection.x >= 0f ? 1f : -1f;
            float angle = facing * spec.RecoilAngle(recoilIndex) + Random.Range(-CurrentInaccuracy, CurrentInaccuracy);
            Vector2 direction = Quaternion.Euler(0f, 0f, angle) * AimDirection;

            FireRpc(motor.Shoulder, direction, spec.Id);

            magazine[spec.Id]--;
            nextUseTime = Time.time + spec.Interval;
            lastShotTime = Time.time;
            recoilIndex += spec.RecoilPerShot;

            float kick = motor.Grounded ? spec.KickGrounded : spec.KickAirborne;
            motor.Body.linearVelocity -= direction * kick;
        }

        float Inaccuracy(WeaponSpec spec)
        {
            float inaccuracy = spec.BaseInaccuracy;
            if (motor.Grounded)
                inaccuracy += spec.RunInaccuracy * Mathf.Clamp01(Mathf.Abs(motor.Body.linearVelocity.x) / 9f);
            else
                inaccuracy += spec.AirInaccuracy;
            inaccuracy += spec.SprayInaccuracy * Mathf.Clamp01(recoilIndex / 10f);
            if (motor.Crouched)
                inaccuracy *= spec.CrouchFactor;
            return inaccuracy;
        }

        void StartReload(WeaponSpec spec)
        {
            if (magazine[spec.Id] >= spec.Magazine || reserve[spec.Id] <= 0)
                return;
            reloadDoneTime = Time.time + spec.ReloadSeconds;
        }

        void FinishReload(WeaponSpec spec)
        {
            reloadDoneTime = 0f;
            int needed = spec.Magazine - magazine[spec.Id];
            int taken = Mathf.Min(needed, reserve[spec.Id]);
            magazine[spec.Id] += taken;
            reserve[spec.Id] -= taken;
            recoilIndex = 0f;
        }

        /// <summary>A block may go where it won't overlap a miner and isn't already mostly solid.</summary>
        static bool CanPlace(Vector2 center)
        {
            var size = Vector2.one * 0.96f;
            if (Physics2D.OverlapBox(center, size, 0f, LayerMask.GetMask(GameLayers.MinerName)) != null)
                return false;
            return Physics2D.OverlapPoint(center, GameLayers.TerrainMask) == null;
        }

        static Vector2 SnapToCell(Vector2 point)
        {
            float cell = TerrainGrid.CellSize;
            return new Vector2(Mathf.Round(point.x / cell) * cell, Mathf.Round(point.y / cell) * cell);
        }

        bool ServerReady(WeaponSpec spec)
        {
            if (Time.time < serverNextUseTime)
                return false;
            serverNextUseTime = Time.time + spec.Interval * 0.75f;
            return true;
        }

        [Rpc(SendTo.Server)]
        void FireRpc(Vector2 origin, Vector2 direction, byte weaponId)
        {
            WeaponSpec spec = WeaponSpec.Get(weaponId);
            if (spec == null || spec.Kind != WeaponKind.Gun || direction.sqrMagnitude < 1e-6f)
                return;
            // Light sanity checks while the owner simulates its own miner.
            if (Vector2.Distance(origin, motor.Shoulder) > 4f || !ServerReady(spec))
                return;
            if (Ballistics.Instance != null)
                Ballistics.Instance.Fire(this, origin, direction.normalized, spec);
        }

        [Rpc(SendTo.Server)]
        void SwingRpc(Vector2 direction)
        {
            WeaponSpec spec = WeaponSpec.Pickaxe;
            if (direction.sqrMagnitude < 1e-6f || !ServerReady(spec))
                return;
            SwungRpc();
            PickaxeStrike.Resolve(this, motor.Shoulder, direction.normalized, spec);
        }

        [Rpc(SendTo.NotOwner)]
        void SwungRpc() => LastSwingTime = Time.time;

        [Rpc(SendTo.Server)]
        void ThrowRpc(Vector2 origin, Vector2 velocity)
        {
            if (dynamitePrefab == null || Vector2.Distance(origin, motor.Shoulder) > 4f || !ServerReady(WeaponSpec.Dynamite))
                return;
            velocity = Vector2.ClampMagnitude(velocity, WeaponSpec.Dynamite.ThrowSpeedMax + 15f);
            var stick = Instantiate(dynamitePrefab, origin, Quaternion.identity);
            stick.GetComponent<NetworkObject>().Spawn(true);
            stick.GetComponent<Dynamite>().Arm(OwnerClientId, velocity);
        }

        [Rpc(SendTo.Server)]
        void PlaceRpc(Vector2 center)
        {
            WeaponSpec spec = WeaponSpec.Concrete;
            if (Vector2.Distance(center, motor.Shoulder) > spec.Reach + 1.5f || !CanPlace(center) || !ServerReady(spec))
                return;
            var terrain = FindAnyObjectByType<TerrainNetwork>();
            if (terrain == null || terrain.Grid == null)
                return;
            Vector2Int cell = terrain.Grid.WorldToCell(center);
            terrain.Request(new TerrainOp
            {
                Kind = TerrainOpKind.PlaceBlock,
                X = cell.x,
                Y = cell.y,
                Radius = TerrainGrid.CellsPerUnit / 2,
            });
        }
    }
}
