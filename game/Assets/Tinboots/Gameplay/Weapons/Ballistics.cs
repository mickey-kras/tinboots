using System.Collections.Generic;
using Tinboots.Gameplay.Miner;
using Tinboots.Gameplay.Structures;
using Tinboots.Gameplay.Terrain;
using Tinboots.Gameplay.Water;
using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Weapons
{
    /// <summary>
    /// Flies every round on the server: real muzzle velocity, gravity and travel time. A round
    /// that meets terrain either glances off (shallow angle, hard material) or digs in. Digging
    /// in carves a hole sized by the material, and a round with enough energy comes out the far
    /// side and flies on, slower. Rounds pass through miners too, losing energy and damage.
    /// Clients get each flight segment and draw tracers; they decide nothing.
    /// </summary>
    public sealed class Ballistics : NetworkBehaviour
    {
        const float MaxLifetime = 2.5f;
        const int MaxRicochets = 3;

        /// <summary>Energy a miner's body takes out of a round passing through it.</summary>
        const int BodyResistance = 110;

        [SerializeField] Material tracerMaterial;
        [SerializeField] Color tracerColor = new Color(1f, 0.88f, 0.5f, 1f);

        sealed class Round
        {
            public int Id;
            public WeaponSpec Spec;
            public ulong Shooter;
            public Collider2D ShooterBody;
            public Vector2 Position;
            public Vector2 Velocity;
            public int Energy;
            public float Age;
            public int Ricochets;
            public readonly List<Collider2D> Passed = new List<Collider2D>();
        }

        sealed class Tracer
        {
            public LineRenderer Line;
            public Vector2 Position;
            public Vector2 Velocity;
            public Vector2 Start;
            public float EndsAt;
            public bool Stopped;
            public readonly HashSet<Collider2D> HitCorpses = new HashSet<Collider2D>();
            public bool Wet;
        }

        readonly List<Round> rounds = new List<Round>();
        readonly List<TerrainImpact> impacts = new List<TerrainImpact>();
        readonly RaycastHit2D[] hits = new RaycastHit2D[16];
        readonly Dictionary<int, Tracer> tracers = new Dictionary<int, Tracer>();
        readonly Stack<LineRenderer> spareLines = new Stack<LineRenderer>();
        readonly List<int> finished = new List<int>();
        TerrainNetwork terrain;
        int nextId;

        public static Ballistics Instance { get; private set; }

        void Awake() => Instance = this;

        public override void OnNetworkDespawn()
        {
            rounds.Clear();
            foreach (var tracer in tracers.Values)
                Recycle(tracer.Line);
            tracers.Clear();
        }

        /// <summary>Server only: launches a round from a miner.</summary>
        public void Fire(MinerWeapons shooter, Vector2 origin, Vector2 direction, WeaponSpec spec)
        {
            if (!IsServer)
                return;
            for (int i = 0; i < Mathf.Max(1, spec.Pellets); i++)
            {
                Vector2 aimed = direction;
                if (spec.Pellets > 1)
                    aimed = Quaternion.Euler(0f, 0f, Random.Range(-spec.PelletSpread, spec.PelletSpread) * 0.5f) * direction;
                Launch(shooter, origin, aimed, spec);
            }
        }

        void Launch(MinerWeapons shooter, Vector2 origin, Vector2 direction, WeaponSpec spec)
        {
            var round = new Round
            {
                Id = ++nextId,
                Spec = spec,
                Shooter = shooter.OwnerClientId,
                ShooterBody = shooter.GetComponent<Collider2D>(),
                Position = origin,
                Velocity = direction * spec.MuzzleVelocity,
                Energy = spec.Energy,
            };
            rounds.Add(round);
            ShotRpc(round.Id, origin, round.Velocity, shooter.Muzzle);
        }

        void FixedUpdate()
        {
            if (IsServer)
                StepRounds(Time.fixedDeltaTime);
        }

        void Update() => StepTracers(Time.deltaTime);

        void StepRounds(float dt)
        {
            if (terrain == null)
                terrain = FindAnyObjectByType<TerrainNetwork>();
            for (int i = rounds.Count - 1; i >= 0; i--)
            {
                var round = rounds[i];
                round.Age += dt;
                if (round.Age > MaxLifetime || !Advance(round, dt))
                {
                    rounds.RemoveAt(i);
                    EndRpc(round.Id, round.Position);
                }
            }
        }

        /// <summary>Moves a round one physics step. Returns false once it has stopped.</summary>
        bool Advance(Round round, float dt)
        {
            Vector2 gravity = Physics2D.gravity;
            float remaining = dt;
            for (int guard = 0; guard < 8 && remaining > 1e-5f; guard++)
            {
                Vector2 next = round.Position + round.Velocity * remaining + 0.5f * remaining * remaining * gravity;
                Vector2 travel = next - round.Position;
                float distance = travel.magnitude;
                if (distance < 1e-5f)
                    return true;

                RaycastHit2D hit = FirstHit(round, round.Position, travel / distance, distance);
                if (hit.collider == null)
                {
                    round.Position = next;
                    round.Velocity += gravity * remaining;
                    var water = WaterNetwork.Instance != null ? WaterNetwork.Instance.Grid : null;
                    if (water != null && water.IsWater(round.Position))
                    {
                        // Water stops a round within a metre or two.
                        float drag = Mathf.Pow(0.9f, remaining / Time.fixedDeltaTime);
                        round.Velocity *= drag;
                        round.Energy -= Mathf.RoundToInt(8f * remaining / Time.fixedDeltaTime);
                        if (round.Energy <= 0 || round.Velocity.sqrMagnitude < 25f)
                            return false;
                    }
                    return InsideWorld(round.Position);
                }

                float used = remaining * (hit.distance / distance);
                round.Velocity += gravity * used;
                round.Position = hit.point;
                remaining -= used;

                int layer = hit.collider.gameObject.layer;
                bool keepGoing = layer == GameLayers.Miner ? HitMiner(round, hit)
                    : layer == GameLayers.Prop || layer == GameLayers.Debris ? HitStructure(round, hit)
                    : HitTerrain(round, hit);
                if (!keepGoing)
                    return false;
            }
            return true;
        }

        RaycastHit2D FirstHit(Round round, Vector2 from, Vector2 direction, float distance)
        {
            int count = Physics2D.RaycastNonAlloc(from, direction, hits, distance, GameLayers.SolidMask);
            RaycastHit2D best = default;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || round.Passed.Contains(hit.collider))
                    continue;
                // A round can't strike its own shooter until it has bounced.
                if (hit.collider == round.ShooterBody && round.Ricochets == 0)
                    continue;
                if (hit.distance < bestDistance)
                {
                    bestDistance = hit.distance;
                    best = hit;
                }
            }
            return best;
        }

        bool HitMiner(Round round, RaycastHit2D hit)
        {
            round.Passed.Add(hit.collider);
            var health = hit.collider.GetComponent<MinerHealth>();
            if (health != null)
            {
                Vector2 direction = round.Velocity.normalized;
                HitRegion region = health.RegionAt(hit.point, hit.collider);
                health.ApplyHit(round.Spec, round.Energy / (float)round.Spec.Energy, region, round.Shooter, hit.point, direction);
            }
            int before = round.Energy;
            round.Energy -= BodyResistance;
            if (round.Energy <= 0)
                return false;
            round.Velocity *= Mathf.Sqrt(round.Energy / (float)before);
            SegmentRpc(round.Id, round.Position, round.Velocity, false);
            return true;
        }

        /// <summary>Wood: wears the piece down and slows the round, which may come out the far side.</summary>
        bool HitStructure(Round round, RaycastHit2D hit)
        {
            round.Passed.Add(hit.collider);
            var piece = hit.collider.GetComponentInParent<StructurePiece>();
            if (piece == null)
                return true;
            Vector2 direction = round.Velocity.normalized;
            int damage = Mathf.RoundToInt(round.Spec.Damage * Mathf.Clamp01(round.Energy / (float)round.Spec.Energy));
            piece.Owner.Hit(piece, hit.point, direction, damage, round.Shooter);
            WoodHitRpc(hit.point, direction);
            int before = round.Energy;
            round.Energy -= piece.Resistance;
            if (round.Energy <= 0)
                return false;
            round.Velocity *= Mathf.Sqrt(round.Energy / (float)before);
            SegmentRpc(round.Id, round.Position, round.Velocity, false);
            return true;
        }

        [Rpc(SendTo.Everyone)]
        void WoodHitRpc(Vector2 at, Vector2 direction)
        {
            if (TerrainHitFx.Instance != null)
                TerrainHitFx.Instance.Burst(at, -direction, new Color(0.72f, 0.5f, 0.28f), 5, 4f, 0.035f, 70f);
        }

        bool HitTerrain(Round round, RaycastHit2D hit)
        {
            if (terrain == null || terrain.Grid == null)
                return false;
            TerrainGrid grid = terrain.Grid;
            Vector2 direction = round.Velocity.normalized;

            // Find the solid cell behind the collider surface; outlines and cells differ slightly.
            Vector2Int cell = default;
            TerrainMaterial material = TerrainMaterial.Air;
            for (int step = 0; step <= 4 && material == TerrainMaterial.Air; step++)
            {
                cell = grid.WorldToCell(hit.point + direction * (TerrainGrid.CellSize * (0.3f + step)));
                material = grid.Get(cell.x, cell.y);
            }
            if (material == TerrainMaterial.Air)
            {
                round.Position = hit.point + direction * TerrainGrid.CellSize * 5f;
                return true;
            }

            // Glancing blow off hard material: ricochet and leave a scrape.
            float grazing = Mathf.Asin(Mathf.Clamp01(Vector2.Dot(-direction, hit.normal))) * Mathf.Rad2Deg;
            float limit = RicochetAngle(material);
            if (round.Ricochets < MaxRicochets && grazing < limit && Random.value < 1f - grazing / limit)
                return Ricochet(round, hit, direction, grid);

            // Dig in: the terrain op carves the hole and reports where the round ends up.
            Vector2Int start = grid.WorldToCell(hit.point - direction * (TerrainGrid.CellSize * 0.6f));
            var op = new TerrainOp
            {
                Kind = TerrainOpKind.Bullet,
                X = start.x,
                Y = start.y,
                DirX = Mathf.RoundToInt(direction.x * TerrainSimulation.FixedOne),
                DirY = Mathf.RoundToInt(direction.y * TerrainSimulation.FixedOne),
                Power = round.Energy,
            };
            if (!terrain.ApplyOnServer(op, impacts) || impacts.Count == 0)
                return false;
            TerrainImpact last = impacts[impacts.Count - 1];
            if (last.Kind != TerrainImpactKind.Exit || last.Energy <= 0)
                return false;

            // Out the far side with what energy is left.
            round.Velocity *= Mathf.Sqrt(last.Energy / (float)round.Energy);
            round.Energy = last.Energy;
            round.Position = grid.CellCenter(last.X, last.Y);
            SegmentRpc(round.Id, round.Position, round.Velocity, false);
            return true;
        }

        bool Ricochet(Round round, RaycastHit2D hit, Vector2 direction, TerrainGrid grid)
        {
            round.Ricochets++;
            Vector2 bounced = Vector2.Reflect(direction, hit.normal);
            bounced = Quaternion.Euler(0f, 0f, Random.Range(-4f, 4f)) * bounced;
            if (Vector2.Dot(bounced, hit.normal) < 0.02f)
                bounced = (bounced + hit.normal * 0.05f).normalized;

            Vector2Int at = grid.WorldToCell(hit.point - hit.normal * (TerrainGrid.CellSize * 0.5f));
            terrain.ApplyOnServer(new TerrainOp
            {
                Kind = TerrainOpKind.Scrape,
                X = at.x,
                Y = at.y,
                DirX = Mathf.RoundToInt(direction.x * TerrainSimulation.FixedOne),
                DirY = Mathf.RoundToInt(direction.y * TerrainSimulation.FixedOne),
                Radius = 4,
                Power = 10,
            }, impacts);

            round.Energy = Mathf.RoundToInt(round.Energy * 0.55f);
            round.Velocity = bounced * (round.Velocity.magnitude * 0.72f);
            round.Position = hit.point + hit.normal * 0.02f;
            SegmentRpc(round.Id, round.Position, round.Velocity, true);
            return round.Energy > 0;
        }

        /// <summary>Shallowest angle, in degrees, at which a round can still glance off.</summary>
        static float RicochetAngle(TerrainMaterial material) => material switch
        {
            TerrainMaterial.Dirt => 7f,
            TerrainMaterial.Clay => 10f,
            TerrainMaterial.Rock => 22f,
            TerrainMaterial.Concrete => 25f,
            TerrainMaterial.Bedrock => 30f,
            _ => 0f,
        };

        bool InsideWorld(Vector2 position)
        {
            if (terrain == null || terrain.Grid == null)
                return false;
            TerrainGrid grid = terrain.Grid;
            Vector2 min = grid.Origin - Vector2.one * 5f;
            Vector2 max = grid.Origin + grid.WorldSize + new Vector2(5f, 60f);
            return position.x > min.x && position.y > min.y && position.x < max.x && position.y < max.y;
        }

        // ----- Visuals on every machine -----

        [Rpc(SendTo.Everyone)]
        void ShotRpc(int id, Vector2 origin, Vector2 velocity, Vector2 muzzle)
        {
            var tracer = new Tracer { Line = TakeLine(), Position = origin, Velocity = velocity, Start = muzzle, EndsAt = float.MaxValue };
            tracers[id] = tracer;
            if (TerrainHitFx.Instance != null)
                TerrainHitFx.Instance.Burst(muzzle, velocity.normalized, new Color(1f, 0.8f, 0.35f), 6, 5f, 0.05f, 40f, 0.04f, 0.08f);
        }

        [Rpc(SendTo.Everyone)]
        void SegmentRpc(int id, Vector2 position, Vector2 velocity, bool ricochet)
        {
            if (!tracers.TryGetValue(id, out var tracer))
                return;
            tracer.Position = position;
            tracer.Start = position;
            tracer.Velocity = velocity;
        }

        [Rpc(SendTo.Everyone)]
        void EndRpc(int id, Vector2 position)
        {
            if (!tracers.TryGetValue(id, out var tracer))
                return;
            tracer.Position = position;
            tracer.Stopped = true;
            tracer.EndsAt = Time.time + 0.03f;
        }

        void StepTracers(float dt)
        {
            finished.Clear();
            Vector2 gravity = Physics2D.gravity;
            foreach (var pair in tracers)
            {
                Tracer tracer = pair.Value;
                if (Time.time >= tracer.EndsAt)
                {
                    finished.Add(pair.Key);
                    continue;
                }
                if (!tracer.Stopped)
                {
                    Vector2 before = tracer.Position;
                    tracer.Position += tracer.Velocity * dt + 0.5f * dt * dt * gravity;
                    tracer.Velocity += gravity * dt;
                    HitCorpses(tracer, before);
                    Splash(tracer);
                }
                // A short streak behind the round, never reaching back past where it started.
                Vector2 tail = tracer.Position - tracer.Velocity.normalized * Mathf.Min(2.5f, tracer.Velocity.magnitude * 0.012f);
                if (Vector2.Dot(tail - tracer.Start, tracer.Velocity) < 0f)
                    tail = tracer.Start;
                tracer.Line.SetPosition(0, tail);
                tracer.Line.SetPosition(1, tracer.Position);
                if ((tracer.Position - tracer.Start).sqrMagnitude > 400f * 400f)
                    finished.Add(pair.Key);
            }
            foreach (int id in finished)
            {
                Recycle(tracers[id].Line);
                tracers.Remove(id);
            }
        }

        /// <summary>A round entering water throws up a small splash.</summary>
        static void Splash(Tracer tracer)
        {
            var water = WaterNetwork.Instance != null ? WaterNetwork.Instance.Grid : null;
            bool wet = water != null && water.IsWater(tracer.Position);
            if (wet && !tracer.Wet && TerrainHitFx.Instance != null)
                TerrainHitFx.Instance.Burst(tracer.Position, Vector2.up, new Color(0.78f, 0.93f, 0.96f), 8, 4.5f, 0.045f, 60f, 0.25f, 0.6f);
            tracer.Wet = wet;
        }

        /// <summary>Bodies are local decoration, so each machine checks its own tracers against them.</summary>
        void HitCorpses(Tracer tracer, Vector2 from)
        {
            Vector2 travel = tracer.Position - from;
            float distance = travel.magnitude;
            if (distance < 1e-4f)
                return;
            Vector2 direction = travel / distance;
            int count = Physics2D.RaycastNonAlloc(from, direction, hits, distance, GameLayers.CorpseMask);
            if (count == 0)
                return;
            RaycastHit2D wall = Physics2D.Raycast(from, direction, distance, GameLayers.TerrainMask);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || (wall.collider != null && wall.distance < hit.distance) || !tracer.HitCorpses.Add(hit.collider))
                    continue;
                Miner.Corpse.Shoot(hit.collider, hit.point, direction);
            }
        }

        LineRenderer TakeLine()
        {
            if (spareLines.Count > 0)
            {
                var line = spareLines.Pop();
                line.enabled = true;
                return line;
            }
            var go = new GameObject("Tracer");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = tracerMaterial;
            lr.positionCount = 2;
            lr.widthCurve = AnimationCurve.Linear(0f, 0.005f, 1f, 0.035f);
            lr.startColor = new Color(tracerColor.r, tracerColor.g, tracerColor.b, 0f);
            lr.endColor = tracerColor;
            lr.numCapVertices = 2;
            lr.sortingOrder = 30;
            return lr;
        }

        void Recycle(LineRenderer line)
        {
            if (line == null)
                return;
            line.enabled = false;
            spareLines.Push(line);
        }
    }
}
