using System.Collections.Generic;
using Tinboots.Gameplay.Miner;
using Tinboots.Gameplay.Weapons;
using UnityEngine;

namespace Tinboots.UI
{
    /// <summary>
    /// Placeholder match HUD: health, gun and ammunition, the scoreboard, a kill feed, and a
    /// crosshair whose gap shows the gun's current spread, as in Counter-Strike.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        [SerializeField] Color crosshairColor = new Color(1f, 0.85f, 0.35f);
        [SerializeField] float feedSeconds = 5f;

        readonly List<(string text, float until)> feed = new List<(string, float)>();
        GUIStyle label;
        GUIStyle big;

        void OnEnable() => MinerHealth.Eliminated += OnEliminated;

        void OnDisable() => MinerHealth.Eliminated -= OnEliminated;

        void OnEliminated(ulong killer, ulong victim, bool headshot)
        {
            string text = killer == victim
                ? $"Player {victim + 1} blew it"
                : $"Player {killer + 1} fragged Player {victim + 1}{(headshot ? " (headshot)" : "")}";
            feed.Add((text, Time.time + feedSeconds));
        }

        void Update()
        {
            Cursor.visible = MinerMotor.Local == null;
            feed.RemoveAll(entry => Time.time > entry.until);
        }

        void OnGUI()
        {
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
            big ??= new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };

            for (int i = 0; i < feed.Count; i++)
                Shadowed(new Rect(Screen.width * 0.5f - 200, 12 + i * 22, 400, 22), feed[i].text, label, TextAnchor.UpperCenter);

            var miner = MinerMotor.Local;
            if (miner == null)
                return;
            var health = miner.GetComponent<MinerHealth>();
            var weapons = miner.GetComponent<MinerWeapons>();

            if (health != null)
                Shadowed(new Rect(20, Screen.height - 130, 300, 34), $"+ {health.Health}", big, TextAnchor.UpperLeft);
            if (weapons != null)
            {
                var spec = weapons.Current;
                string ammo = spec.Kind switch
                {
                    WeaponKind.Gun => weapons.Reloading ? "reloading…" : $"{weapons.Magazine} / {weapons.Reserve}",
                    WeaponKind.Melee => "",
                    _ => weapons.Charge >= 0f ? $"x{weapons.Magazine}  {Mathf.RoundToInt(weapons.Charge * 100f)}%" : $"x{weapons.Magazine}",
                };
                Shadowed(new Rect(Screen.width - 320, Screen.height - 130, 300, 34), $"{weapons.Current.Name}  {ammo}", big, TextAnchor.UpperRight);
                DrawCrosshair(miner, weapons);
            }
            DrawScoreboard();
        }

        void DrawScoreboard()
        {
            var all = FindObjectsByType<MinerHealth>();
            System.Array.Sort(all, (a, b) => b.Frags.CompareTo(a.Frags));
            float y = 12f;
            foreach (var miner in all)
            {
                string you = miner.IsOwner ? " (you)" : "";
                Shadowed(new Rect(Screen.width - 330, y, 310, 22), $"{miner.DisplayName}{you}   {miner.Frags} frags  {miner.Deaths} deaths", label, TextAnchor.UpperRight);
                y += 22f;
            }
        }

        void DrawCrosshair(MinerMotor miner, MinerWeapons weapons)
        {
            var camera = Camera.main;
            if (camera == null)
                return;
            Vector3 screen = camera.WorldToScreenPoint(miner.Aim);
            float distance = Vector2.Distance(miner.Shoulder, miner.Aim);
            float pixelsPerUnit = Screen.height / (2f * camera.orthographicSize);
            float gap = Mathf.Max(4f, Mathf.Tan(weapons.CurrentInaccuracy * Mathf.Deg2Rad) * distance * pixelsPerUnit);
            const float length = 9f;
            const float thickness = 2f;
            float x = screen.x;
            float y = Screen.height - screen.y;

            var previous = GUI.color;
            foreach (var (colour, grow) in new[] { (new Color(0f, 0f, 0f, 0.8f), 1f), (crosshairColor, 0f) })
            {
                GUI.color = colour;
                float t = thickness + grow * 2f;
                float l = length + grow * 2f;
                GUI.DrawTexture(new Rect(x - t * 0.5f, y - gap - l + grow, t, l), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(x - t * 0.5f, y + gap - grow, t, l), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(x - gap - l + grow, y - t * 0.5f, l, t), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(x + gap - grow, y - t * 0.5f, l, t), Texture2D.whiteTexture);
            }
            GUI.color = previous;
        }

        static void Shadowed(Rect rect, string text, GUIStyle style, TextAnchor anchor)
        {
            style.alignment = anchor;
            var shadow = new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height);
            var colour = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(shadow, text, style);
            style.normal.textColor = new Color(1f, 0.93f, 0.8f);
            GUI.Label(rect, text, style);
            style.normal.textColor = colour;
        }
    }
}
