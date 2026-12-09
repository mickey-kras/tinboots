using UnityEngine;

namespace Tinboots.Gameplay.Weapons
{
    /// <summary>
    /// How a gun handles, modelled on Counter-Strike: an accurate first shot, a fixed recoil
    /// pattern that climbs with sustained fire, accuracy lost to running and jumping, and
    /// recovery when the trigger rests. Every miner handles a given gun identically.
    /// Rounds use real-world muzzle velocities and fly with gravity; one unit is one metre.
    /// </summary>
    public sealed class WeaponSpec
    {
        public byte Id;
        public string Name;
        public bool Automatic;
        public float RoundsPerMinute;
        public int Magazine;
        public int Reserve;
        public float ReloadSeconds;

        /// <summary>Muzzle velocity in metres per second.</summary>
        public float MuzzleVelocity;

        /// <summary>Penetrating power. Terrain and bodies subtract from it.</summary>
        public int Energy;

        public int Damage;
        public float HeadMultiplier = 4f;
        public float LegMultiplier = 0.75f;

        /// <summary>Random spread when standing still, in degrees either side.</summary>
        public float BaseInaccuracy;

        /// <summary>Extra spread at full running speed.</summary>
        public float RunInaccuracy;

        /// <summary>Extra spread with no ground underfoot.</summary>
        public float AirInaccuracy;

        public float CrouchFactor = 0.7f;

        /// <summary>Extra spread added by a long spray, reached after ten shots.</summary>
        public float SprayInaccuracy;

        /// <summary>Muzzle climb in degrees for each shot of a spray, in order.</summary>
        public float[] RecoilPattern;

        /// <summary>How far one shot advances the recoil pattern.</summary>
        public float RecoilPerShot = 1f;

        /// <summary>Pattern steps recovered per second once the trigger rests.</summary>
        public float RecoveryRate;

        /// <summary>Pause after a shot before recovery starts.</summary>
        public float RecoveryDelay = 0.1f;

        /// <summary>Push on the shooter per shot, in metres per second, standing and airborne.</summary>
        public float KickGrounded;
        public float KickAirborne;

        /// <summary>Barrel length past the shoulder, for drawing.</summary>
        public float Length;

        public float Interval => 60f / RoundsPerMinute;

        public float RecoilAngle(float index)
        {
            if (RecoilPattern == null || RecoilPattern.Length == 0)
                return 0f;
            float clamped = Mathf.Clamp(index, 0f, RecoilPattern.Length - 1);
            int i = Mathf.FloorToInt(clamped);
            int j = Mathf.Min(i + 1, RecoilPattern.Length - 1);
            return Mathf.Lerp(RecoilPattern[i], RecoilPattern[j], clamped - i);
        }

        public static readonly WeaponSpec Carbine = new WeaponSpec
        {
            Id = 0,
            Name = "Carbine",
            Automatic = true,
            RoundsPerMinute = 600f,
            Magazine = 30,
            Reserve = 90,
            ReloadSeconds = 2.4f,
            MuzzleVelocity = 715f,
            Energy = 240,
            Damage = 34,
            BaseInaccuracy = 0.25f,
            RunInaccuracy = 7f,
            AirInaccuracy = 12f,
            SprayInaccuracy = 2.5f,
            RecoilPattern = new[]
            {
                0f, 0.5f, 1.3f, 2.4f, 3.6f, 4.8f, 5.9f, 6.8f, 7.5f, 7.9f,
                8.1f, 7.6f, 6.9f, 7.4f, 8.3f, 8.9f, 8.4f, 7.6f, 7.1f, 7.7f,
                8.6f, 9.0f, 8.5f, 7.8f, 7.3f, 7.9f, 8.7f, 9.1f, 8.6f, 8.0f,
            },
            RecoveryRate = 12f,
            KickGrounded = 0.25f,
            KickAirborne = 1.2f,
            Length = 0.95f,
        };

        public static readonly WeaponSpec Pistol = new WeaponSpec
        {
            Id = 1,
            Name = "Pistol",
            Automatic = false,
            RoundsPerMinute = 400f,
            Magazine = 12,
            Reserve = 48,
            ReloadSeconds = 1.6f,
            MuzzleVelocity = 360f,
            Energy = 110,
            Damage = 26,
            BaseInaccuracy = 0.35f,
            RunInaccuracy = 3.5f,
            AirInaccuracy = 7f,
            SprayInaccuracy = 2f,
            RecoilPattern = new[] { 0f, 2.2f, 4.0f, 5.2f, 6.0f, 6.5f },
            RecoilPerShot = 1f,
            RecoveryRate = 7f,
            KickGrounded = 0.1f,
            KickAirborne = 0.5f,
            Length = 0.55f,
        };

        public static readonly WeaponSpec[] All = { Carbine, Pistol };

        public static WeaponSpec Get(byte id) => id < All.Length ? All[id] : null;
    }
}
