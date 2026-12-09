using System.Collections.Generic;
using Tinboots.Gameplay.Grapnel;
using Tinboots.Gameplay.Match;
using Tinboots.Gameplay.Miner;
using Tinboots.Gameplay.Weapons;
using Tinboots.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Tinboots.UI
{
    /// <summary>
    /// The match HUD from the UI concept: health, the clock with scores, a kill feed with weapon
    /// icons, the weapon bar, ammunition, a crosshair whose gap shows current spread as in
    /// Counter-Strike, and the scoreboard on Tab, which also shows the result when a match ends.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class Hud : MonoBehaviour
    {
        [SerializeField] Texture2D[] weaponIcons; // By weapon id, then the grapnel.
        [SerializeField] float feedSeconds = 5f;

        static int GrapnelSlot => WeaponSpec.All.Length;

        VisualElement breathPanel, breathFill, root, crosshair, killFeed, weaponBar, scoreboard, boardRows, healthFill, scorePanel;
        Label healthValue, scoreLeft, scoreRight, clock, weaponName, ammoCount, boardTitle, boardMode, resultLine, resultNote;
        readonly VisualElement[] bars = new VisualElement[4];
        readonly List<(VisualElement row, float until)> feed = new List<(VisualElement, float)>();
        readonly List<VisualElement> slots = new List<VisualElement>();

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            crosshair = root.Q("crosshair");
            killFeed = root.Q("killFeed");
            weaponBar = root.Q("weaponBar");
            scoreboard = root.Q("scoreboard");
            boardRows = root.Q("boardRows");
            healthFill = root.Q("healthFill");
            breathPanel = root.Q("breathPanel");
            breathFill = root.Q("breathFill");
            scorePanel = root.Q("scorePanel");
            healthValue = root.Q<Label>("healthValue");
            scoreLeft = root.Q<Label>("scoreLeft");
            scoreRight = root.Q<Label>("scoreRight");
            clock = root.Q<Label>("clock");
            weaponName = root.Q<Label>("weaponName");
            ammoCount = root.Q<Label>("ammoCount");
            boardTitle = root.Q<Label>("boardTitle");
            boardMode = root.Q<Label>("boardMode");
            resultLine = root.Q<Label>("resultLine");
            resultNote = root.Q<Label>("resultNote");

            for (int i = 0; i < bars.Length; i++)
            {
                bars[i] = new VisualElement { pickingMode = PickingMode.Ignore };
                bars[i].AddToClassList("crosshair-bar");
                crosshair.Add(bars[i]);
            }
            for (int i = 0; i <= WeaponSpec.All.Length; i++)
            {
                var slot = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.AddToClassList("hud-slot");
                slot.AddToClassList("panel");
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("hud-slot__icon");
                if (weaponIcons != null && i < weaponIcons.Length && weaponIcons[i] != null)
                    icon.style.backgroundImage = new StyleBackground(weaponIcons[i]);
                var number = new Label((i + 1).ToString());
                number.AddToClassList("hud-slot__number");
                number.AddToClassList("mono");
                slot.Add(icon);
                slot.Add(number);
                weaponBar.Add(slot);
                slots.Add(slot);
            }
            MinerHealth.Eliminated += OnEliminated;
        }

        void OnDisable() => MinerHealth.Eliminated -= OnEliminated;

        void OnEliminated(ulong killer, ulong victim, bool headshot, byte weapon)
        {
            var row = new VisualElement();
            row.AddToClassList("hud-feed__row");
            row.AddToClassList("panel");
            row.Add(Name(NameOf(killer)));
            if (killer != victim)
            {
                var icon = new VisualElement();
                icon.AddToClassList("hud-feed__icon");
                if (weaponIcons != null && weapon < weaponIcons.Length && weaponIcons[weapon] != null)
                    icon.style.backgroundImage = new StyleBackground(weaponIcons[weapon]);
                row.Add(icon);
                row.Add(Name(NameOf(victim)));
            }
            else
            {
                row.Add(Name(weapon == MinerHealth.FallWeapon ? "  hit the ground" : weapon == MinerHealth.DrownWeapon ? "  drowned" : "  blew it"));
            }
            if (headshot)
            {
                var note = new Label("HEADSHOT");
                note.AddToClassList("hud-feed__note");
                note.AddToClassList("mono");
                row.Add(note);
            }
            killFeed.Add(row);
            feed.Add((row, Time.time + feedSeconds));
        }

        static Label Name(string text)
        {
            var label = new Label(text);
            label.AddToClassList("hud-feed__name");
            return label;
        }

        static string NameOf(ulong clientId) =>
            MatchSession.Instance != null ? MatchSession.Instance.NameOf(clientId) : $"Player {clientId + 1}";

        void Update()
        {
            for (int i = feed.Count - 1; i >= 0; i--)
            {
                if (Time.time < feed[i].until && i >= feed.Count - 4)
                    continue;
                feed[i].row.RemoveFromHierarchy();
                feed.RemoveAt(i);
            }

            var miner = MinerMotor.Local;
            UnityEngine.Cursor.visible = miner == null;
            bool alive = miner != null;
            root.Q("healthPanel").EnableInClassList("hidden", !alive);
            weaponBar.EnableInClassList("hidden", !alive);
            root.Q("ammoPanel").EnableInClassList("hidden", !alive);
            crosshair.EnableInClassList("hidden", !alive);

            UpdateScores();
            bool over = MatchDirector.Instance != null && MatchDirector.Instance.Over;
            bool tab = Keyboard.current != null && Keyboard.current.tabKey.isPressed;
            scoreboard.EnableInClassList("hidden", !(tab || over));
            if (tab || over)
                UpdateBoard(over);

            if (!alive)
                return;
            var health = miner.GetComponent<MinerHealth>();
            var weapons = miner.GetComponent<MinerWeapons>();
            var rope = miner.GetComponent<GrapnelRope>();
            healthValue.text = health.Health.ToString();
            healthFill.style.width = Length.Percent(health.Health);
            breathPanel.EnableInClassList("hidden", health.Breath >= 100);
            breathFill.style.width = Length.Percent(health.Breath);

            var spec = weapons.Current;
            weaponName.text = spec.Name.ToUpperInvariant();
            ammoCount.text = spec.Kind switch
            {
                WeaponKind.Gun => weapons.Reloading ? "RELOADING" : $"{weapons.Magazine} / {weapons.Reserve}",
                WeaponKind.Melee => "",
                _ => weapons.Charge >= 0f ? $"x{weapons.Magazine}  {Mathf.RoundToInt(weapons.Charge * 100f)}%" : $"x{weapons.Magazine}",
            };
            for (int i = 0; i < slots.Count; i++)
            {
                bool selected = i == spec.Id || (i == GrapnelSlot && rope != null && rope.IsAttached);
                slots[i].EnableInClassList("hud-slot--selected", selected);
                slots[i].EnableInClassList("hud-slot--empty", i < GrapnelSlot && !weapons.Owns((byte)i));
            }
            UpdateCrosshair(miner, weapons);
        }

        void UpdateScores()
        {
            var session = MatchSession.Instance;
            var director = MatchDirector.Instance;
            float left = director != null ? director.SecondsLeft : -1f;
            clock.text = left < 0f ? "--:--" : left == 0f ? "SUDDEN DEATH" : $"{(int)(left / 60f):00}:{(int)(left % 60f):00}";
            var standings = MatchDirector.Standings();
            bool teams = session != null && session.IsTeamMode;
            scoreLeft.EnableInClassList("hud-score__red", teams);
            scoreRight.EnableInClassList("hud-score__blue", teams);
            if (teams)
            {
                scoreLeft.text = standings.Find(s => s.Team == Team.Red).Score.ToString();
                scoreRight.text = standings.Find(s => s.Team == Team.Blue).Score.ToString();
            }
            else
            {
                var mine = MinerMotor.Local != null ? MinerMotor.Local.GetComponent<MinerHealth>() : null;
                scoreLeft.text = mine != null ? mine.Frags.ToString() : "0";
                scoreRight.text = standings.Count > 0 ? standings[0].Score.ToString() : "0";
            }
        }

        void UpdateBoard(bool over)
        {
            var session = MatchSession.Instance;
            bool teams = session != null && session.IsTeamMode;
            boardTitle.text = over ? "MATCH OVER" : "SCOREBOARD";
            boardMode.text = teams ? "TEAM DEATHMATCH" : "DEATHMATCH";
            boardRows.Clear();
            var miners = new List<MinerHealth>(FindObjectsByType<MinerHealth>());
            miners.Sort((a, b) => b.Frags.CompareTo(a.Frags));
            if (teams)
            {
                foreach (var team in new[] { Team.Red, Team.Blue })
                {
                    int score = 0;
                    foreach (var m in miners)
                        if (MatchDirector.TeamOf(m.OwnerClientId) == team)
                            score += m.Frags;
                    boardRows.Add(Band($"{team.ToString().ToUpperInvariant()}   {score}", team));
                    foreach (var m in miners)
                        if (MatchDirector.TeamOf(m.OwnerClientId) == team)
                            boardRows.Add(Row(m));
                }
            }
            else
            {
                boardRows.Add(Band("PLAYERS", Team.None));
                foreach (var m in miners)
                    boardRows.Add(Row(m));
            }

            resultLine.EnableInClassList("hidden", !over);
            resultNote.EnableInClassList("hidden", !over);
            if (over)
            {
                var standings = MatchDirector.Standings();
                resultLine.text = standings.Count > 0 ? $"{standings[0].Name.ToUpperInvariant()} WINS" : "DRAW";
                resultNote.text = session != null ? "Back to the lobby in a moment" : "";
            }
        }

        static VisualElement Band(string text, Team team)
        {
            var band = new VisualElement();
            band.AddToClassList("hud-board__band");
            if (team == Team.Red) band.AddToClassList("hud-board__band--red");
            if (team == Team.Blue) band.AddToClassList("hud-board__band--blue");
            var label = new Label(text);
            label.AddToClassList("hud-board__band-label");
            band.Add(label);
            band.Add(Cell("FRAGS", true));
            band.Add(Cell("DEATHS", true));
            return band;
        }

        static VisualElement Row(MinerHealth m)
        {
            var row = new VisualElement();
            row.AddToClassList("hud-board__row");
            var name = new Label(m.DisplayName + (m.IsOwner ? "  (you)" : ""));
            name.AddToClassList("hud-board__cell-name");
            row.Add(name);
            row.Add(Cell(m.Frags.ToString(), false));
            row.Add(Cell(m.Deaths.ToString(), false));
            return row;
        }

        static Label Cell(string text, bool mono)
        {
            var label = new Label(text);
            label.AddToClassList("hud-board__cell");
            label.AddToClassList("mono");
            return label;
        }

        void UpdateCrosshair(MinerMotor miner, MinerWeapons weapons)
        {
            var camera = Camera.main;
            if (camera == null || root.panel == null)
                return;
            Vector3 screen = camera.WorldToScreenPoint(miner.Aim);
            Vector2 center = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y));
            float distance = Vector2.Distance(miner.Shoulder, miner.Aim);
            float worldPerPanel = 2f * camera.orthographicSize / root.panel.visualTree.layout.height;
            float gap = Mathf.Max(6f, Mathf.Tan(weapons.CurrentInaccuracy * Mathf.Deg2Rad) * distance / worldPerPanel);
            const float length = 14f;
            const float thickness = 4f;
            Place(bars[0], center.x - thickness / 2, center.y - gap - length, thickness, length);
            Place(bars[1], center.x - thickness / 2, center.y + gap, thickness, length);
            Place(bars[2], center.x - gap - length, center.y - thickness / 2, length, thickness);
            Place(bars[3], center.x + gap, center.y - thickness / 2, length, thickness);
        }

        static void Place(VisualElement e, float x, float y, float w, float h)
        {
            e.style.left = x;
            e.style.top = y;
            e.style.width = w;
            e.style.height = h;
        }
    }
}
