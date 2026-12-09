using UnityEngine;

namespace Tinboots.Gameplay.Weapons
{
    public enum WeaponKind : byte
    {
        Gun,
        Melee,
        Throwable,
        Placeable,
    }

    /// <summary>
    /// How a weapon or tool handles. Guns are modelled on Counter-Strike: an accurate first shot, a fixed recoil
    /// pattern that climbs with sustained fire, accuracy lost to running and jumping, and
    /// recovery when the trigger rests. Every miner handles a given weapon identically.
    /// Rounds use real-world muzzle velocities and fly with gravity; one unit is one metre.
    /// Tools share the same slots: the pickaxe swings, dynamite is thrown and concrete is placed.
    /// </summary>
    public sealed class WeaponSpec
    {
        public byte Id;
        public string Name;
        public WeaponKind Kind = WeaponKind.Gun;

        /// <summary>Melee reach, or how far from the shoulder a block can be placed.</summary>
        public float Reach;

        /// <summary>Throw speed range, reached by holding the trigger for <see cref="ChargeSeconds"/>.</summary>
        public float ThrowSpeedMin;
        public float ThrowSpeedMax;
        public float ChargeSeconds;

        /// <summary>Whether ammunition never runs out, like the pickaxe.</summary>
        public bool Unlimited => Kind == WeaponKind.Melee;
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

        /// <summary>Rounds fired per trigger pull, and the cone they spread across in degrees.</summary>
        public int Pellets = 1;
        public float PelletSpread;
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

        /// <summary>Permanent: digs where the head lands and doubles as the melee fallback.</summary>
        public static readonly WeaponSpec Pickaxe = new WeaponSpec
        {
            Id = 2,
            Name = "Pickaxe",
            Kind = WeaponKind.Melee,
            RoundsPerMinute = 170f,
            Damage = 45,
            HeadMultiplier = 1.5f,
            LegMultiplier = 0.8f,
            Reach = 1.6f,
            Length = 0.8f,
        };

        /// <summary>Thrown stick with a fuse. Hold to throw harder.</summary>
        public static readonly WeaponSpec Dynamite = new WeaponSpec
        {
            Id = 3,
            Name = "Dynamite",
            Kind = WeaponKind.Throwable,
            RoundsPerMinute = 60f,
            Magazine = 3,
            Damage = 130,
            ThrowSpeedMin = 5f,
            ThrowSpeedMax = 17f,
            ChargeSeconds = 0.9f,
            Length = 0.3f,
        };

        /// <summary>A one-metre block of poured concrete, placed within reach.</summary>
        public static readonly WeaponSpec Concrete = new WeaponSpec
        {
            Id = 4,
            Name = "Concrete",
            Kind = WeaponKind.Placeable,
            RoundsPerMinute = 150f,
            Magazine = 4,
            Reach = 2.2f,
            Length = 0.3f,
        };

        /// <summary>Short range, wide cone, many light pellets. Pump action.</summary>
        public static readonly WeaponSpec Shotgun = new WeaponSpec
        {
            Id = 5,
            Name = "Scattergun",
            Automatic = false,
            RoundsPerMinute = 75f,
            Magazine = 6,
            Reserve = 18,
            ReloadSeconds = 3f,
            MuzzleVelocity = 400f,
            Energy = 70,
            Damage = 12,
            Pellets = 9,
            PelletSpread = 7f,
            HeadMultiplier = 2f,
            BaseInaccuracy = 0.3f,
            RunInaccuracy = 5f,
            AirInaccuracy = 9f,
            SprayInaccuracy = 1.5f,
            RecoilPattern = new[] { 0f, 7f, 11f, 13f },
            RecoilPerShot = 1f,
            RecoveryRate = 4f,
            KickGrounded = 1.6f,
            KickAirborne = 4.5f,
            Length = 0.9f,
        };

        /// <summary>Slow, precise and hard hitting; a head shot ends a fight.</summary>
        public static readonly WeaponSpec Rifle = new WeaponSpec
        {
            Id = 6,
            Name = "Surveyor Rifle",
            Automatic = false,
            RoundsPerMinute = 70f,
            Magazine = 5,
            Reserve = 15,
            ReloadSeconds = 2.8f,
            MuzzleVelocity = 900f,
            Energy = 520,
            Damage = 78,
            HeadMultiplier = 4f,
            BaseInaccuracy = 0.03f,
            RunInaccuracy = 9f,
            AirInaccuracy = 14f,
            SprayInaccuracy = 0f,
            RecoilPattern = new[] { 0f, 3.5f, 5f },
            RecoilPerShot = 1f,
            RecoveryRate = 3f,
            KickGrounded = 0.8f,
            KickAirborne = 2.2f,
            Length = 1.15f,
        };

        public static readonly WeaponSpec[] All = { Carbine, Pistol, Pickaxe, Dynamite, Concrete, Shotgun, Rifle };

        public static WeaponSpec Get(byte id) => id < All.Length ? All[id] : null;
    }
}
