using Tinboots.Gameplay.Miner;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Weapons
{
    /// <summary>
    /// A miner's guns. The owner handles the trigger, ammunition, reloads, recoil and spread,
    /// then asks the server to fire a round in the resulting direction. The server flies the
    /// round and decides what it hits (see <see cref="Ballistics"/>).
    /// </summary>
    [RequireComponent(typeof(MinerMotor))]
    public sealed class MinerWeapons : NetworkBehaviour
    {
        readonly NetworkVariable<byte> equipped = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        MinerMotor motor;
        int[] magazine;
        int[] reserve;
        float nextShotTime;
        float reloadDoneTime;
        float recoilIndex;
        float lastShotTime = float.NegativeInfinity;
        float serverNextShotTime;

        public WeaponSpec Current => WeaponSpec.Get(equipped.Value) ?? WeaponSpec.Carbine;

        public int Magazine => magazine != null ? magazine[Current.Id] : 0;

        public int Reserve => reserve != null ? reserve[Current.Id] : 0;

        public bool Reloading => Time.time < reloadDoneTime;

        /// <summary>Spread in degrees either side right now, for the crosshair.</summary>
        public float CurrentInaccuracy { get; private set; }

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

        /// <summary>Full ammunition for every gun, as on a fresh spawn.</summary>
        public void Refill()
        {
            magazine = new int[WeaponSpec.All.Length];
            reserve = new int[WeaponSpec.All.Length];
            foreach (var spec in WeaponSpec.All)
            {
                magazine[spec.Id] = spec.Magazine;
                reserve[spec.Id] = spec.Reserve;
            }
            reloadDoneTime = 0f;
            recoilIndex = 0f;
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner || magazine == null)
                return;

            MinerCommands commands = motor.Commands;
            HandleSwitch(commands);
            WeaponSpec spec = Current;

            if (Time.time - lastShotTime > spec.RecoveryDelay)
                recoilIndex = Mathf.Max(0f, recoilIndex - spec.RecoveryRate * Time.deltaTime);
            CurrentInaccuracy = Inaccuracy(spec);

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
            if (!trigger || Time.time < nextShotTime)
                return;
            if (magazine[spec.Id] <= 0)
            {
                StartReload(spec);
                return;
            }
            Shoot(spec);
        }

        void HandleSwitch(MinerCommands commands)
        {
            int slot = commands.SelectSlot;
            if (commands.CycleWeapon != 0)
                slot = Mathf.Clamp(equipped.Value + commands.CycleWeapon, 0, WeaponSpec.All.Length - 1);
            if (slot < 0 || slot >= WeaponSpec.All.Length || slot == equipped.Value)
                return;
            equipped.Value = (byte)slot;
            reloadDoneTime = 0f;
            recoilIndex = 0f;
            nextShotTime = Time.time + 0.25f; // Time to bring the new gun up.
        }

        void Shoot(WeaponSpec spec)
        {
            float facing = AimDirection.x >= 0f ? 1f : -1f;
            float angle = facing * spec.RecoilAngle(recoilIndex) + Random.Range(-CurrentInaccuracy, CurrentInaccuracy);
            Vector2 direction = Quaternion.Euler(0f, 0f, angle) * AimDirection;

            FireRpc(motor.Shoulder, direction, spec.Id);

            magazine[spec.Id]--;
            nextShotTime = Time.time + spec.Interval;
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

        [Rpc(SendTo.Server)]
        void FireRpc(Vector2 origin, Vector2 direction, byte weaponId)
        {
            WeaponSpec spec = WeaponSpec.Get(weaponId);
            if (spec == null || direction.sqrMagnitude < 1e-6f)
                return;
            // Light sanity checks while the owner simulates its own miner.
            if (Time.time < serverNextShotTime || Vector2.Distance(origin, motor.Shoulder) > 4f)
                return;
            serverNextShotTime = Time.time + spec.Interval * 0.75f;
            if (Ballistics.Instance != null)
                Ballistics.Instance.Fire(this, origin, direction.normalized, spec);
        }
    }
}
