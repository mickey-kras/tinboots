using System.Collections.Generic;
using Tinboots.Gameplay.Miner;
using Tinboots.Networking;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tinboots.UI.Menu
{
    /// <summary>
    /// The front end, after the UI concepts: main menu, multiplayer (host or join), match setup,
    /// the networked lobby with character select, and settings. Coming back from a match, it
    /// opens straight on the lobby.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MenuController : MonoBehaviour
    {
        const string NamePref = "tinboots.name";
        const string CharacterPref = "tinboots.character";
        const ushort Port = 7777;

        [SerializeField] GameObject sessionPrefab;
        [SerializeField] CharacterRoster roster;
        [SerializeField] string[] mapScenes = { "Sandbox" };
        [SerializeField] string[] mapNames = { "XL MINE" };

        static readonly byte[] TimeLimits = { 5, 10, 15, 20, 0 };
        static readonly byte[] FragLimits = { 10, 15, 25, 50, 0 };

        VisualElement root, stage, dim, lampRig, lampGlow;
        readonly Dictionary<string, VisualElement> screens = new Dictionary<string, VisualElement>();
        TextField nameField, addressField;
        Label joinStatus, setupStatus, lobbyStatus, playerCount, previewName, lobbyActionLabel, lobbyBreadcrumb;
        VisualElement playerList, rosterGrid, previewImage, teamSection;
        Button lobbyAction;
        MatchSettings pending = MatchSettings.Default;
        bool joining;

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            stage = root.Q("stage");
            dim = root.Q("dim");
            lampRig = root.Q("lampRig");
            lampGlow = root.Q("lampGlow");
            foreach (string name in new[] { "mainScreen", "multiplayerScreen", "setupScreen", "lobbyScreen", "settingsScreen" })
                screens[name] = root.Q(name);

            nameField = root.Q<TextField>("nameField");
            addressField = root.Q<TextField>("addressField");
            joinStatus = root.Q<Label>("joinStatus");
            setupStatus = root.Q<Label>("setupStatus");
            lobbyStatus = root.Q<Label>("lobbyStatus");
            playerCount = root.Q<Label>("playerCount");
            previewName = root.Q<Label>("previewName");
            previewImage = root.Q("previewImage");
            playerList = root.Q("playerList");
            rosterGrid = root.Q("rosterGrid");
            teamSection = root.Q("teamSection");
            lobbyAction = root.Q<Button>("lobbyActionButton");
            lobbyActionLabel = root.Q<Label>("lobbyActionLabel");
            lobbyBreadcrumb = root.Q<Label>("lobbyBreadcrumb");

            nameField.value = PlayerPrefs.GetString(NamePref, "");
            nameField.RegisterValueChangedCallback(e => PlayerPrefs.SetString(NamePref, e.newValue.Trim()));

            On("multiplayerButton", () => Show("multiplayerScreen"));
            On("settingsButton", () => Show("settingsScreen"));
            On("quitButton", Application.Quit);
            On("multiplayerBack", () => Show("mainScreen"));
            On("settingsBack", () => Show("mainScreen"));
            On("hostButton", () => { if (HasName()) Show("setupScreen"); });
            On("joinButton", Join);
            On("setupBack", () => Show("multiplayerScreen"));
            On("createLobbyButton", CreateLobby);
            On("leaveButton", Leave);
            lobbyAction.clicked += LobbyAction;
            On("redTeamButton", () => MatchSession.Instance?.PickTeamRpc(Team.Red));
            On("blueTeamButton", () => MatchSession.Instance?.PickTeamRpc(Team.Blue));

            root.Q("deathmatchCard").RegisterCallback<ClickEvent>(_ => { pending.Mode = MatchMode.Deathmatch; RefreshSetup(); });
            root.Q("teamCard").RegisterCallback<ClickEvent>(_ => { pending.Mode = MatchMode.TeamDeathmatch; RefreshSetup(); });
            BuildStepper("timeStepper", () => Label(pending.TimeLimit, "min"), d => pending.TimeLimit = Step(TimeLimits, pending.TimeLimit, d));
            BuildStepper("fragStepper", () => Label(pending.FragLimit, ""), d => pending.FragLimit = Step(FragLimits, pending.FragLimit, d));
            BuildStepper("friendlyFireStepper", () => pending.FriendlyFire ? "ON" : "OFF", _ => pending.FriendlyFire = !pending.FriendlyFire);

            var fullscreen = root.Q<Toggle>("fullscreenToggle");
            fullscreen.value = Screen.fullScreen;
            fullscreen.RegisterValueChangedCallback(e => Screen.fullScreen = e.newValue);

            SetPortrait(root.Q("deathmatchPortrait"), 3);
            SetPortrait(root.Q("teamPortraitA"), 1);
            SetPortrait(root.Q("teamPortraitB"), 2);
            BuildRoster();
            RefreshSetup();

            MatchSession.Changed += RefreshLobby;
            var manager = NetworkManager.Singleton;
            if (manager != null)
            {
                manager.OnClientConnectedCallback += OnConnected;
                manager.OnClientDisconnectCallback += OnDisconnected;
            }

            // Back from a match, or still connected: go straight to the lobby.
            Show(manager != null && manager.IsListening && MatchSession.Instance != null ? "lobbyScreen" : "mainScreen");
            RefreshLobby();
        }

        void OnDisable()
        {
            MatchSession.Changed -= RefreshLobby;
            var manager = NetworkManager.Singleton;
            if (manager != null)
            {
                manager.OnClientConnectedCallback -= OnConnected;
                manager.OnClientDisconnectCallback -= OnDisconnected;
            }
        }

        void Update()
        {
            // Scale the painted stage to cover the screen, cropping the overflow.
            var size = root.layout.size;
            if (size.x > 0f && size.y > 0f)
                stage.style.scale = new Scale(Vector2.one * Mathf.Max(size.x / 1920f, size.y / 1080f));

            // The hanging lamp sways and its light flickers.
            float t = Time.time;
            lampRig.style.rotate = new Rotate(Mathf.Sin(t * 0.9f) * 2.6f + Mathf.Sin(t * 2.3f) * 0.5f);
            lampGlow.style.opacity = 0.82f + Mathf.PerlinNoise(t * 3f, 0.3f) * 0.18f
                - (Mathf.PerlinNoise(t * 11f, 4f) > 0.86f ? 0.3f : 0f);

            // A joining client waits for the session to arrive before entering the lobby.
            if (joining && MatchSession.Instance != null)
            {
                joining = false;
                SendProfile();
                Show("lobbyScreen");
            }
        }

        // ----- Navigation -----

        void Show(string screen)
        {
            foreach (var pair in screens)
                pair.Value.EnableInClassList("hidden", pair.Key != screen);
            dim.EnableInClassList("hidden", screen == "mainScreen");
            lampRig.EnableInClassList("hidden", screen != "mainScreen");
            joinStatus.text = setupStatus.text = "";
        }

        void On(string button, System.Action action) => root.Q<Button>(button).clicked += action;

        bool HasName()
        {
            if (!string.IsNullOrWhiteSpace(nameField.value))
                return true;
            joinStatus.text = "Enter your name first.";
            nameField.Focus();
            return false;
        }

        // ----- Hosting and joining -----

        void CreateLobby()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || sessionPrefab == null)
            {
                setupStatus.text = "Networking isn't set up in this scene.";
                return;
            }
            var transport = (UnityTransport)manager.NetworkConfig.NetworkTransport;
            transport.SetConnectionData("127.0.0.1", Port, "0.0.0.0");
            if (!manager.StartHost())
            {
                setupStatus.text = $"Couldn't open port {Port}.";
                return;
            }
            var session = Instantiate(sessionPrefab);
            session.GetComponent<NetworkObject>().Spawn(destroyWithScene: false);
            MatchSession.Instance.Settings.Value = pending;
            SendProfile();
            Show("lobbyScreen");
        }

        void Join()
        {
            if (!HasName())
                return;
            var manager = NetworkManager.Singleton;
            if (manager == null || manager.IsListening)
                return;
            var transport = (UnityTransport)manager.NetworkConfig.NetworkTransport;
            transport.SetConnectionData(addressField.value.Trim(), Port);
            joinStatus.text = manager.StartClient() ? "Connecting…" : "Couldn't start.";
            joining = true;
        }

        void OnConnected(ulong clientId)
        {
            var manager = NetworkManager.Singleton;
            if (clientId == manager.LocalClientId && !manager.IsServer)
                joinStatus.text = "Joining lobby…";
        }

        void OnDisconnected(ulong clientId)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || manager.IsServer || clientId != manager.LocalClientId)
                return;
            joining = false;
            Show("multiplayerScreen");
            joinStatus.text = "Couldn't reach that address, or the host left.";
        }

        void Leave()
        {
            var manager = NetworkManager.Singleton;
            if (manager != null && manager.IsListening)
                manager.Shutdown();
            joining = false;
            Show("multiplayerScreen");
        }

        void SendProfile()
        {
            var session = MatchSession.Instance;
            if (session == null)
                return;
            string name = nameField.value.Trim();
            if (name.Length > 16)
                name = name.Substring(0, 16);
            session.SetProfileRpc(new FixedString32Bytes(name), (byte)PlayerPrefs.GetInt(CharacterPref, 0));
        }

        // ----- Match setup -----

        void RefreshSetup()
        {
            bool team = pending.Mode == MatchMode.TeamDeathmatch;
            root.Q("deathmatchCard").EnableInClassList("mode-card--selected", !team);
            root.Q("teamCard").EnableInClassList("mode-card--selected", team);
            root.Q<Label>("deathmatchCheck").text = team ? "[ ]" : "[X]";
            root.Q<Label>("teamCheck").text = team ? "[X]" : "[ ]";
            root.Q("friendlyFireRow").EnableInClassList("hidden", !team);
            root.Q<Label>("mapName").text = mapNames.Length > pending.Map ? mapNames[pending.Map] : "MAP";
            foreach (var stepper in root.Query(className: "stepper").ToList())
                (stepper.userData as System.Action)?.Invoke();
        }

        void BuildStepper(string name, System.Func<string> text, System.Action<int> change)
        {
            var stepper = root.Q(name);
            var left = new Button { text = "<" };
            var value = new Label();
            var right = new Button { text = ">" };
            left.AddToClassList("stepper__arrow");
            right.AddToClassList("stepper__arrow");
            value.AddToClassList("stepper__value");
            stepper.Add(left);
            stepper.Add(value);
            stepper.Add(right);
            stepper.userData = (System.Action)(() => value.text = text());
            left.clicked += () => { change(-1); RefreshSetup(); };
            right.clicked += () => { change(1); RefreshSetup(); };
        }

        static byte Step(byte[] options, byte current, int delta)
        {
            int i = System.Array.IndexOf(options, current);
            return options[Mathf.Clamp((i < 0 ? 0 : i) + delta, 0, options.Length - 1)];
        }

        static string Label(byte value, string unit) => value == 0 ? "OFF" : unit.Length > 0 ? $"{value} {unit}" : value.ToString();

        // ----- Lobby -----

        void BuildRoster()
        {
            rosterGrid.Clear();
            if (roster == null)
                return;
            for (int i = 0; i < roster.Characters.Count; i++)
            {
                int index = i;
                var card = new VisualElement();
                card.AddToClassList("roster-card");
                var portrait = new VisualElement();
                portrait.AddToClassList("roster-card__portrait");
                SetPortrait(portrait, i);
                var label = new Label(roster.NameOf(i).ToUpperInvariant());
                label.AddToClassList("roster-card__name");
                card.Add(portrait);
                card.Add(label);
                card.RegisterCallback<ClickEvent>(_ => PickCharacter(index));
                rosterGrid.Add(card);
            }
        }

        void PickCharacter(int index)
        {
            PlayerPrefs.SetInt(CharacterPref, index);
            MatchSession.Instance?.PickCharacterRpc((byte)index);
            RefreshLobby();
        }

        void RefreshLobby()
        {
            var session = MatchSession.Instance;
            var manager = NetworkManager.Singleton;
            if (session == null || manager == null)
                return;
            bool host = manager.IsServer;
            ulong me = manager.LocalClientId;
            session.TryGet(me, out var mine);

            playerCount.text = $"PLAYERS  {session.Players.Count} / {MatchSession.MaxPlayers}";
            var settings = session.Settings.Value;
            string map = mapNames.Length > settings.Map ? mapNames[settings.Map] : "MAP";
            string mode = settings.Mode == MatchMode.TeamDeathmatch ? "TEAM DEATHMATCH" : "DEATHMATCH";
            lobbyBreadcrumb.text = $"MULTIPLAYER   /   {map}   /   {mode}";

            playerList.Clear();
            foreach (var p in session.Players)
            {
                var row = new VisualElement();
                row.AddToClassList("player-row");
                row.AddToClassList("panel");
                var portrait = new VisualElement();
                portrait.AddToClassList("player-row__portrait");
                SetPortrait(portrait, p.Character);
                var names = new VisualElement();
                names.AddToClassList("grow");
                var name = new Label(p.Name.Length > 0 ? p.Name.ToString() : "…");
                name.AddToClassList("player-row__name");
                string team = session.IsTeamMode ? $"   ·   {p.Team.ToString().ToUpperInvariant()}" : "";
                var character = new Label((roster != null ? roster.NameOf(p.Character) : "").ToUpperInvariant() + team);
                character.AddToClassList("player-row__character");
                character.AddToClassList("mono");
                names.Add(name);
                names.Add(character);
                string state = p.ClientId == NetworkManager.ServerClientId ? "HOST" : p.Ready ? "READY" : "";
                var status = new Label(state);
                status.AddToClassList("player-row__status");
                status.AddToClassList("mono");
                row.Add(portrait);
                row.Add(names);
                row.Add(status);
                playerList.Add(row);
            }

            int picked = mine.Character;
            for (int i = 0; i < rosterGrid.childCount; i++)
                rosterGrid[i].EnableInClassList("roster-card--selected", i == picked);
            if (roster != null)
            {
                previewName.text = roster.NameOf(picked).ToUpperInvariant();
                var concept = roster.ConceptOf(picked);
                previewImage.style.backgroundImage = concept != null ? new StyleBackground(concept) : StyleKeyword.None;
            }

            teamSection.EnableInClassList("hidden", !session.IsTeamMode);
            root.Q("redTeamButton").EnableInClassList("button--selected", mine.Team == Team.Red);
            root.Q("blueTeamButton").EnableInClassList("button--selected", mine.Team == Team.Blue);

            if (host)
            {
                lobbyActionLabel.text = "START MATCH";
                lobbyAction.SetEnabled(session.AllReady);
                lobbyStatus.text = session.AllReady ? "" : "Waiting for everyone to be ready…";
            }
            else
            {
                lobbyActionLabel.text = mine.Ready ? "NOT READY" : "READY";
                lobbyAction.SetEnabled(true);
                lobbyStatus.text = mine.Ready ? "Waiting for the host to start…" : "";
            }
        }

        void LobbyAction()
        {
            var session = MatchSession.Instance;
            var manager = NetworkManager.Singleton;
            if (session == null || manager == null)
                return;
            if (!manager.IsServer)
            {
                session.TryGet(manager.LocalClientId, out var mine);
                session.SetReadyRpc(!mine.Ready);
                return;
            }
            if (!session.AllReady)
                return;
            string scene = mapScenes[Mathf.Clamp(session.Settings.Value.Map, 0, mapScenes.Length - 1)];
            manager.SceneManager.LoadScene(scene, UnityEngine.SceneManagement.LoadSceneMode.Single);
        }

        void SetPortrait(VisualElement element, int character)
        {
            var portrait = roster != null ? roster.PortraitOf(character) : null;
            element.style.backgroundImage = portrait != null ? new StyleBackground(portrait) : StyleKeyword.None;
        }
    }
}
