using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Tinboots.InkTest
{
    /// <summary>
    /// Runs the ink style test: the gunman shoots the stand-ins one by one (or wherever you click),
    /// blood sprays and soaks in, colour blooms around each kill, a short hit-stop sells the impact
    /// and a newspaper headline reports it. The camera drifts slowly so stroke crawl is visible.
    /// Click: shoot there. R: clean the page. Space: reset the bodies.
    /// With autoplay off (the playground) it only serves gunfire and gore to the player and stands
    /// each dead stand-in back up after a few seconds.
    /// </summary>
    public sealed class InkTestDirector : MonoBehaviour
    {
        [SerializeField] bool autoplay = true;
        [SerializeField] float respawnAfter = 5f;
        [SerializeField] Mannequin shooter;
        [SerializeField] Mannequin[] targets;
        [SerializeField] ParticleSystem blood;
        [SerializeField] ParticleSystem flash;
        [SerializeField] LineRenderer tracer;
        [SerializeField] Camera cam;
        [SerializeField] float interval = 2.4f;
        [SerializeField] float impulse = 55f;
        [SerializeField] Vector2 drift = new(4f, 0.6f);

        static readonly string[] Headlines =
        {
            "MAN IN FEDORA \"JUST PASSING THROUGH\", SAYS NOBODY ALIVE",
            "EXTRA! CITIZEN EXPLODES ON MINISTRY STEPS",
            "MINISTRY: SNOW \"SLIGHTLY RED\", NO CAUSE FOR ALARM",
            "WORKER LEAVES BALCONY AHEAD OF SCHEDULE",
            "SURRENDER NOT ACCEPTED, SAYS OFFICER",
            "CLERK'S BRIEFCASE SURVIVES, CLERK DOES NOT",
            "GLORIOUS BULLET REACHES TARGET, QUOTA EXCEEDED",
            "TURBINE HALL REPORTS UNSCHEDULED PAINTING",
        };

        public static InkTestDirector Instance { get; private set; }

        readonly List<(string text, float time)> feed = new();
        readonly Dictionary<Mannequin, float> diedAt = new();
        Vector3 camStart;
        float next, resetAt = -1f;
        int headline, turn;
        GUIStyle paperStyle, mastStyle;

        void Awake() => Instance = this;

        void Start()
        {
            camStart = cam.transform.position;
            next = Time.time + 1.2f;
        }

        void OnDisable() { Time.timeScale = 1f; if (Instance == this) Instance = null; }

        void Update()
        {
            if (!autoplay) { Respawn(); return; }
            float t = Time.unscaledTime;
            cam.transform.position = camStart + new Vector3(Mathf.Sin(t * 0.18f) * drift.x, Mathf.Sin(t * 0.11f) * drift.y, 0f);

            var kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame) InkCanvas.Instance?.Clear();
            if (kb != null && kb.spaceKey.wasPressedThisFrame) ResetAll();

            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame
                && Physics.Raycast(cam.ScreenPointToRay(mouse.position.ReadValue()), out var aim, 200f))
                FireAt(aim.point);

            if (resetAt > 0f && Time.time >= resetAt) { ResetAll(); resetAt = -1f; next = Time.time + 1f; }
            if (Time.time >= next && resetAt < 0f)
            {
                next = Time.time + interval;
                Mannequin pick = null;                                   // next one still standing, round-robin
                for (int k = 0; k < targets.Length && pick == null; k++)
                {
                    var m = targets[(turn + k) % targets.Length];
                    if (!m.Dead) { pick = m; turn = (turn + k + 1) % targets.Length; }
                }
                if (pick != null) FireAt(pick.Chest.position + Vector3.up * 0.25f);
                else resetAt = Time.time + 2.5f;
            }
        }

        void ResetAll()
        {
            foreach (var m in targets) m.ResetPose();
            diedAt.Clear();
        }

        void Respawn()
        {
            foreach (var m in targets)
            {
                if (!m.Dead) continue;
                if (!diedAt.TryGetValue(m, out float t)) diedAt[m] = Time.time;
                else if (Time.time - t > respawnAfter) { m.ResetPose(); diedAt.Remove(m); }
            }
        }

        void FireAt(Vector3 point)
        {
            shooter.Aim(point);
            var from = shooter.Muzzle.position;
            Shoot(from, (point - from).normalized, shooter.transform);
        }

        /// <summary>Fire one bullet: flash, tracer, and blood or chips where it lands. Colliders under
        /// <paramref name="ignore"/> (the shooter) are skipped. Returns true on a fresh kill.</summary>
        public bool Shoot(Vector3 from, Vector3 dir, Transform ignore)
        {
            Flash(from, dir);
            var hits = Physics.RaycastAll(from, dir, 200f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (ignore != null && hit.collider.transform.IsChildOf(ignore)) continue;
                StartCoroutine(Tracer(from, hit.point));
                var victim = hit.collider.GetComponentInParent<Mannequin>();
                if (victim != null) return Wound(victim, hit.rigidbody, hit.collider.transform, hit.point, dir, impulse);
                InkCanvas.Instance?.Wash(hit.point, 1.2f, 1f, 0.1f, 0.35f);
                Chips(hit.point, hit.normal);
                if (hit.rigidbody != null) hit.rigidbody.AddForceAtPosition(dir * impulse * 0.3f, hit.point, ForceMode.Impulse);
                return false;
            }
            StartCoroutine(Tracer(from, from + dir * 60f));
            return false;
        }

        /// <summary>Knife or bullet wound on a stand-in: blood, colour, ragdoll. True on a fresh kill.</summary>
        public bool Wound(Mannequin victim, Rigidbody part, Transform partTransform, Vector3 point, Vector3 dir, float force, int blood = 170)
        {
            bool fresh = !victim.Dead;
            victim.Hit(part, point, dir * force + Vector3.up * force * 0.15f);
            Spray(point, dir, fresh ? blood : blood / 2);
            InkCanvas.Instance?.Wash(point, fresh ? 5.5f : 2f, fresh ? 2.6f : 1.2f, fresh ? 0.3f : 0.12f);
            StartCoroutine(Bleed(victim, partTransform, point));
            if (fresh) { Report(); StartCoroutine(HitStop()); }
            return fresh;
        }

        public void Spray(Vector3 at, Vector3 dir, int count)
        {
            var red = InkCanvas.Instance != null ? InkCanvas.Instance.BloodColor : Color.red;
            for (int i = 0; i < count; i++)
            {
                bool exit = i < count * 0.8f;                                  // most of it bursts out the back
                var cone = Quaternion.Euler(Random.insideUnitSphere * (exit ? 28f : 45f));
                var v = cone * (exit ? dir : -dir) * Random.Range(exit ? 3f : 1f, exit ? 11f : 4f);
                var ep = new ParticleSystem.EmitParams
                {
                    position = at + (exit ? dir * 0.4f : -dir * 0.05f),         // start clear of the body
                    velocity = v + Vector3.up * Random.Range(0f, 2f),
                    startSize = Random.Range(0.04f, 0.22f), startLifetime = 3f,
                    startColor = new Color(red.r, red.g, red.b, Random.Range(0.85f, 1f)),
                    applyShapeToPosition = false,
                };
                blood.Emit(ep, 1);
            }
        }

        /// <summary>The wound keeps pumping for a few seconds, and a pool spreads under the body.</summary>
        IEnumerator Bleed(Mannequin victim, Transform part, Vector3 point)
        {
            var wound = new GameObject("Wound").transform;
            wound.SetParent(part, true);
            wound.position = point;
            InkCanvas.Instance?.PoolUnder(victim.Chest, Random.Range(0.8f, 1.3f), 6f);
            var red = InkCanvas.Instance != null ? InkCanvas.Instance.BloodColor : Color.red;
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                float pump = Mathf.Max(0f, Mathf.Sin(t * 9f)) * (1f - t / 3f);   // heartbeat spurts, fading
                int n = Mathf.RoundToInt(pump * 3f);
                for (int i = 0; i < n; i++)
                {
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = wound.position,
                        velocity = Vector3.Scale(Random.insideUnitSphere + Vector3.up * 0.6f, new Vector3(1f, 1f, 0.15f))   // mostly in the play plane
                                   * Random.Range(0.6f, 2.4f) * (0.4f + pump),
                        startSize = Random.Range(0.03f, 0.09f), startLifetime = 3f,
                        startColor = new Color(red.r, red.g, red.b, 1f), applyShapeToPosition = false,
                    };
                    blood.Emit(ep, 1);
                }
                yield return null;
            }
            Destroy(wound.gameObject);
        }

        void Chips(Vector3 at, Vector3 normal)
        {
            for (int i = 0; i < 12; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = at + normal * 0.05f,
                    velocity = (normal + Random.insideUnitSphere * 0.9f) * Random.Range(1.5f, 4f),
                    startSize = Random.Range(0.03f, 0.08f), startLifetime = 0.6f,
                    startColor = new Color(0.12f, 0.1f, 0.1f, 0.9f), applyShapeToPosition = false,
                };
                flash.Emit(ep, 1);
            }
        }

        void Flash(Vector3 at, Vector3 dir)
        {
            for (int i = 0; i < 4; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = at + dir * (0.08f + i * 0.09f), velocity = dir * 0.5f,
                    startSize = 0.42f - i * 0.08f, startLifetime = 0.07f,
                    startColor = new Color(1f, 0.82f, 0.4f, 0.95f), applyShapeToPosition = false,
                };
                flash.Emit(ep, 1);
            }
        }

        IEnumerator Tracer(Vector3 a, Vector3 b)
        {
            tracer.SetPosition(0, a);
            tracer.SetPosition(1, b);
            tracer.enabled = true;
            yield return new WaitForSecondsRealtime(0.05f);
            tracer.enabled = false;
        }

        IEnumerator HitStop()
        {
            Time.timeScale = 0.1f;
            yield return new WaitForSecondsRealtime(0.11f);
            Time.timeScale = 1f;
        }

        void Report()
        {
            feed.Insert(0, (Headlines[headline++ % Headlines.Length], Time.unscaledTime));
            if (feed.Count > 3) feed.RemoveAt(3);
        }

        void OnGUI()
        {
            paperStyle ??= new GUIStyle(GUI.skin.box)
            {
                normal = { background = Solid(new Color(0.95f, 0.92f, 0.85f, 0.97f)), textColor = new Color(0.08f, 0.07f, 0.07f) },
                fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = true,
                padding = new RectOffset(12, 12, 6, 8),
            };
            mastStyle ??= new GUIStyle(paperStyle) { fontSize = 11, fontStyle = FontStyle.Italic, padding = new RectOffset(12, 12, 6, 0) };

            float y = 16f, width = 420f, x = Screen.width - width - 16f;
            for (int i = 0; i < feed.Count; i++)
            {
                float age = Time.unscaledTime - feed[i].time;
                if (age > 7f) continue;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(7f - age));
                GUI.Box(new Rect(x, y, width, 20f), "THE DAILY TURBINE  ·  LATE EDITION", mastStyle);
                GUI.Box(new Rect(x, y + 20f, width, 40f), feed[i].text, paperStyle);
                y += 70f;
            }
            GUI.color = new Color(0.1f, 0.1f, 0.1f, 0.6f);
            if (autoplay)
                GUI.Label(new Rect(16f, Screen.height - 28f, 600f, 24f), "click: shoot   ·   R: clean page   ·   space: reset bodies");
            GUI.color = Color.white;
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }
    }
}
