using System.Collections.Generic;
using Tinboots.Gameplay.Miner;
using Tinboots.Gameplay.Terrain;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Grapnel
{
    /// <summary>
    /// A Worms-style swinging rope. Hold the right mouse button to fire the hook; it flies to
    /// the first terrain it touches and holds there while the button stays down. On the rope,
    /// A and D swing, W reels in and S pays out. Let go to fly off with your momentum. The rope
    /// wraps around corners it swings past and unwraps on the way back. If the rock it's
    /// hooked into is destroyed, it lets go.
    /// </summary>
    [RequireComponent(typeof(MinerMotor), typeof(DistanceJoint2D))]
    public sealed class GrapnelRope : NetworkBehaviour
    {
        [SerializeField] float range = 16f;
        [SerializeField] float hookSpeed = 70f;
        [SerializeField] float reelSpeed = 9f;
        [SerializeField] float minLength = 0.8f;
        [SerializeField] float maxLength = 20f;
        [SerializeField] float swingForce = 30f;
        [SerializeField] Material ropeMaterial;
        [SerializeField] Color ropeColor = new Color(0.32f, 0.22f, 0.12f);
        [SerializeField] float ropeWidth = 0.04f;

        struct Pivot
        {
            public Vector2 Point;
            public Vector2Int Cell;
            public float Side;
        }

        readonly NetworkVariable<RopeState> state = new NetworkVariable<RopeState>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        readonly List<Pivot> pivots = new List<Pivot>();
        readonly List<Vector3> linePoints = new List<Vector3>();
        MinerMotor motor;
        Rigidbody2D body;
        DistanceJoint2D joint;
        LineRenderer line;
        TerrainNetwork terrain;
        RopeMode mode;
        Vector2 hookPosition;
        Vector2 hookDirection;
        float hookTravel;
        float ropeLength;

        public bool IsAttached => mode == RopeMode.Attached;

        /// <summary>The nearest point the rope pulls toward, on any machine, while it's attached.</summary>
        public bool TryGetRopeTarget(out Vector2 target)
        {
            target = default;
            if (IsOwner)
            {
                if (mode != RopeMode.Attached || pivots.Count == 0)
                    return false;
                target = pivots[pivots.Count - 1].Point;
                return true;
            }
            RopeState shown = state.Value;
            if (shown.Mode != RopeMode.Attached || shown.Count == 0)
                return false;
            target = shown[shown.Count - 1];
            return true;
        }

        void Awake()
        {
            motor = GetComponent<MinerMotor>();
            body = GetComponent<Rigidbody2D>();
            joint = GetComponent<DistanceJoint2D>();
            joint.enabled = false;
            joint.autoConfigureDistance = false;
            joint.autoConfigureConnectedAnchor = false;
            joint.maxDistanceOnly = true;
            joint.connectedBody = null;
            joint.anchor = new Vector2(0f, 0.35f);
            line = BuildLine();
        }

        public override void OnNetworkDespawn() => Drop();

        void Update()
        {
            if (!IsSpawned || !IsOwner)
                return;
            MinerCommands commands = motor.Commands;
            if (commands.RopePressed && mode == RopeMode.Idle)
                Fire(motor.Aim - motor.Shoulder);
            if (!commands.Rope && mode != RopeMode.Idle)
                Release();
        }

        void FixedUpdate()
        {
            if (!IsSpawned || !IsOwner)
                return;
            if (mode == RopeMode.Flying)
                FlyHook();
            else if (mode == RopeMode.Attached)
                Hang();
            PublishState();
        }

        void LateUpdate() => DrawRope();

        void Fire(Vector2 direction)
        {
            if (direction.sqrMagnitude < 1e-4f)
                return;
            if (terrain == null)
                terrain = FindAnyObjectByType<TerrainNetwork>();
            hookDirection = direction.normalized;
            hookPosition = motor.Shoulder;
            hookTravel = 0f;
            mode = RopeMode.Flying;
        }

        /// <summary>Lets go of the rope, keeping the miner's momentum.</summary>
        public void Release()
        {
            Drop();
            if (IsSpawned && IsOwner)
                PublishState();
        }

        void Drop()
        {
            mode = RopeMode.Idle;
            pivots.Clear();
            if (joint != null)
                joint.enabled = false;
        }

        void FlyHook()
        {
            float step = hookSpeed * Time.fixedDeltaTime;
            Vector2 next = hookPosition + hookDirection * step;
            RaycastHit2D hit = Physics2D.Linecast(hookPosition, next, GameLayers.TerrainMask);
            if (hit.collider != null)
            {
                Attach(hit.point, hit.normal);
                return;
            }
            hookPosition = next;
            hookTravel += step;
            if (hookTravel >= range)
                Release();
        }

        void Attach(Vector2 point, Vector2 normal)
        {
            pivots.Clear();
            pivots.Add(new Pivot { Point = point + normal * 0.02f, Cell = CellBehind(point, normal) });
            ropeLength = Mathf.Clamp(Vector2.Distance(motor.Shoulder, point), minLength, maxLength);
            mode = RopeMode.Attached;
            joint.enabled = true;
            ApplyJoint();
        }

        void Hang()
        {
            if (!AnchorsHold())
            {
                Release();
                return;
            }
            Wrap();
            Unwrap();

            MinerCommands commands = motor.Commands;
            {
                float reel = (commands.Crouch ? 1f : 0f) - (commands.Jump ? 1f : 0f);
                float fixedLength = FixedLength();
                ropeLength = Mathf.Clamp(ropeLength + reel * reelSpeed * Time.fixedDeltaTime, fixedLength + minLength, maxLength);

                float swing = motor.MoveInput;
                if (swing != 0f)
                {
                    Vector2 toPivot = (pivots[pivots.Count - 1].Point - motor.Shoulder).normalized;
                    Vector2 tangent = new Vector2(toPivot.y, -toPivot.x);
                    if (tangent.x < 0f)
                        tangent = -tangent;
                    body.AddForce(tangent * (swing * swingForce * body.mass));
                }
            }
            ApplyJoint();
        }

        void ApplyJoint()
        {
            joint.connectedAnchor = pivots[pivots.Count - 1].Point;
            joint.distance = Mathf.Max(minLength, ropeLength - FixedLength());
        }

        /// <summary>The anchor's rock must still exist. Corners whose rock is gone unwrap.</summary>
        bool AnchorsHold()
        {
            if (terrain == null)
                terrain = FindAnyObjectByType<TerrainNetwork>();
            if (terrain == null || terrain.Grid == null)
                return false;
            var grid = terrain.Grid;
            if (!grid.IsSolid(pivots[0].Cell.x, pivots[0].Cell.y))
                return false;
            for (int i = pivots.Count - 1; i >= 1; i--)
                if (!grid.IsSolid(pivots[i].Cell.x, pivots[i].Cell.y))
                    pivots.RemoveAt(i);
            return true;
        }

        /// <summary>If terrain now blocks the rope's last stretch, add a corner where it bends.</summary>
        void Wrap()
        {
            if (pivots.Count >= RopeState.MaxPoints)
                return;
            Vector2 shoulder = motor.Shoulder;
            Vector2 last = pivots[pivots.Count - 1].Point;
            Vector2 toLast = last - shoulder;
            if (toLast.sqrMagnitude < 0.01f)
                return;
            RaycastHit2D hit = Physics2D.Linecast(shoulder, last - toLast.normalized * 0.05f, GameLayers.TerrainMask);
            if (hit.collider == null || (hit.point - last).sqrMagnitude < 0.01f)
                return;
            Vector2 corner = hit.point + hit.normal * 0.03f;
            pivots.Add(new Pivot
            {
                Point = corner,
                Cell = CellBehind(hit.point, hit.normal),
                Side = Mathf.Sign(Cross(corner - last, shoulder - corner)),
            });
        }

        /// <summary>Removes the latest corner once the miner swings back past it.</summary>
        void Unwrap()
        {
            while (pivots.Count >= 2)
            {
                Vector2 shoulder = motor.Shoulder;
                var current = pivots[pivots.Count - 1];
                Vector2 previous = pivots[pivots.Count - 2].Point;
                float side = Mathf.Sign(Cross(current.Point - previous, shoulder - current.Point));
                if (side == current.Side)
                    return;
                Vector2 toPrevious = previous - shoulder;
                RaycastHit2D hit = Physics2D.Linecast(shoulder, previous - toPrevious.normalized * 0.05f, GameLayers.TerrainMask);
                if (hit.collider != null)
                    return;
                pivots.RemoveAt(pivots.Count - 1);
            }
        }

        float FixedLength()
        {
            float length = 0f;
            for (int i = 0; i < pivots.Count - 1; i++)
                length += Vector2.Distance(pivots[i].Point, pivots[i + 1].Point);
            return length;
        }

        Vector2Int CellBehind(Vector2 point, Vector2 normal)
        {
            var grid = terrain != null ? terrain.Grid : null;
            return grid != null ? grid.WorldToCell(point - normal * 0.04f) : Vector2Int.zero;
        }

        void PublishState()
        {
            var next = new RopeState { Mode = mode, Hook = hookPosition };
            if (mode == RopeMode.Attached)
            {
                next.Count = (byte)pivots.Count;
                for (int i = 0; i < pivots.Count; i++)
                    next[i] = pivots[i].Point;
            }
            if (!next.Equals(state.Value))
                state.Value = next;
        }

        void DrawRope()
        {
            RopeState shown = state.Value;
            if (IsOwner)
            {
                shown.Mode = mode;
                shown.Hook = hookPosition;
                shown.Count = (byte)pivots.Count;
                for (int i = 0; i < pivots.Count; i++)
                    shown[i] = pivots[i].Point;
            }

            linePoints.Clear();
            if (shown.Mode == RopeMode.Flying)
            {
                linePoints.Add(motor.Shoulder);
                linePoints.Add(shown.Hook);
            }
            else if (shown.Mode == RopeMode.Attached && shown.Count > 0)
            {
                linePoints.Add(motor.Shoulder);
                for (int i = shown.Count - 1; i >= 0; i--)
                    linePoints.Add(shown[i]);
            }

            line.enabled = linePoints.Count >= 2;
            if (!line.enabled)
                return;
            line.positionCount = linePoints.Count;
            for (int i = 0; i < linePoints.Count; i++)
                line.SetPosition(i, linePoints[i]);
        }

        LineRenderer BuildLine()
        {
            var go = new GameObject("Rope");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = ropeMaterial;
            lr.widthMultiplier = ropeWidth;
            lr.startColor = ropeColor;
            lr.endColor = ropeColor;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            lr.sortingOrder = 19;
            lr.enabled = false;
            return lr;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}
