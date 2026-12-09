using System;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Grapnel
{
    public enum RopeMode : byte
    {
        Idle = 0,
        Flying = 1,
        Attached = 2,
    }

    /// <summary>
    /// What other players need to draw a miner's rope: the hook in flight, or the anchor and
    /// the corners the rope wraps around. Fixed size, so it syncs as plain bytes.
    /// </summary>
    public struct RopeState : INetworkSerializeByMemcpy, IEquatable<RopeState>
    {
        public const int MaxPoints = 8;

        public RopeMode Mode;
        public byte Count;
        public Vector2 Hook;
        public Vector2 P0, P1, P2, P3, P4, P5, P6, P7;

        public Vector2 this[int index]
        {
            get => index switch
            {
                0 => P0, 1 => P1, 2 => P2, 3 => P3, 4 => P4, 5 => P5, 6 => P6, _ => P7,
            };
            set
            {
                switch (index)
                {
                    case 0: P0 = value; break;
                    case 1: P1 = value; break;
                    case 2: P2 = value; break;
                    case 3: P3 = value; break;
                    case 4: P4 = value; break;
                    case 5: P5 = value; break;
                    case 6: P6 = value; break;
                    default: P7 = value; break;
                }
            }
        }

        public bool Equals(RopeState other)
        {
            if (Mode != other.Mode || Count != other.Count || Hook != other.Hook)
                return false;
            for (int i = 0; i < Count; i++)
                if (this[i] != other[i])
                    return false;
            return true;
        }

        public override bool Equals(object obj) => obj is RopeState other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Mode, Count, Hook, P0);
    }
}
