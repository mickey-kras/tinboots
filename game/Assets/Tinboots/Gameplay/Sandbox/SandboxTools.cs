using Tinboots.Gameplay.Miner;
using Tinboots.Gameplay.Terrain;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Tinboots.Gameplay.Sandbox
{
    /// <summary>
    /// Test tools for the terrain sandbox until real weapons exist: shoot, dig, blast or pour
    /// concrete at the cursor. Shots come from your miner, or from a movable gun marker when
    /// you have no miner. Without a miner, WASD pans the camera. Every change goes through
    /// the network, so all connected players see the same result.
    /// </summary>
    public sealed class SandboxTools : MonoBehaviour
    {
        enum Tool
        {
            Rifle,
            Pickaxe,
            Blast,
            Concrete,
        }

        [SerializeField] TerrainNetwork terrain;
        [SerializeField] Camera viewCamera;
        [SerializeField] float panSpeed = 18f;
        [SerializeField] float rifleInterval = 0.1f;
        [SerializeField] int rifleEnergy = 240;
        [SerializeField] float digInterval = 0.22f;

        Tool tool;
        Vector2 gunPosition;
        bool gunPlaced;
        float nextUse;

        void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null || mouse == null || viewCamera == null)
                return;

            var miner = MinerMotor.Local;
            if (miner == null)
                MoveCamera(keyboard);
            Zoom(mouse);
            if (terrain == null || !terrain.Ready)
                return;

            if (keyboard.digit1Key.wasPressedThisFrame) tool = Tool.Rifle;
            if (keyboard.digit2Key.wasPressedThisFrame) tool = Tool.Pickaxe;
            if (keyboard.digit3Key.wasPressedThisFrame) tool = Tool.Blast;
            if (keyboard.digit4Key.wasPressedThisFrame) tool = Tool.Concrete;
            if (keyboard.rKey.wasPressedThisFrame && miner != null)
                miner.Respawn();

            Vector2 cursor = viewCamera.ScreenToWorldPoint(mouse.position.ReadValue());
            if (!gunPlaced)
            {
                gunPosition = (Vector2)viewCamera.transform.position + Vector2.up * viewCamera.orthographicSize * 0.6f;
                gunPlaced = true;
            }
            if (keyboard.gKey.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)
                gunPosition = cursor;
            if (miner != null)
                gunPosition = miner.Shoulder;

            if (!mouse.leftButton.isPressed || Time.time < nextUse)
                return;

            switch (tool)
            {
                case Tool.Rifle:
                    Fire(cursor);
                    nextUse = Time.time + rifleInterval;
                    break;
                case Tool.Pickaxe:
                    Dig(cursor);
                    nextUse = Time.time + digInterval;
                    break;
                case Tool.Blast:
                    if (mouse.leftButton.wasPressedThisFrame)
                        Send(TerrainOpKind.Blast, cursor, radius: 30, power: 255);
                    break;
                case Tool.Concrete:
                    if (mouse.leftButton.wasPressedThisFrame)
                        Send(TerrainOpKind.PlaceBlock, cursor, radius: TerrainGrid.CellsPerUnit / 2, power: 0);
                    break;
            }
        }

        void MoveCamera(Keyboard keyboard)
        {
            Vector2 pan = Vector2.zero;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) pan.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) pan.x += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) pan.y -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) pan.y += 1f;
            float zoomScale = viewCamera.orthographicSize / 12f;
            viewCamera.transform.position += (Vector3)(pan * panSpeed * zoomScale * Time.deltaTime);
        }

        void Zoom(Mouse mouse)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f)
                viewCamera.orthographicSize = Mathf.Clamp(viewCamera.orthographicSize * (scroll > 0f ? 0.9f : 1.1f), 2f, 40f);
        }

        void Fire(Vector2 target)
        {
            Vector2 dir = target - gunPosition;
            if (dir.sqrMagnitude < 1e-6f)
                return;
            dir.Normalize();
            Vector2Int cell = terrain.Grid.WorldToCell(gunPosition);
            terrain.Request(new TerrainOp
            {
                Kind = TerrainOpKind.Bullet,
                X = cell.x,
                Y = cell.y,
                DirX = Mathf.RoundToInt(dir.x * TerrainSimulation.FixedOne),
                DirY = Mathf.RoundToInt(dir.y * TerrainSimulation.FixedOne),
                Power = rifleEnergy,
            });
        }

        void Dig(Vector2 at) => Send(TerrainOpKind.Dig, at, radius: 9, power: 60);

        void Send(TerrainOpKind kind, Vector2 at, int radius, int power)
        {
            Vector2Int cell = terrain.Grid.WorldToCell(at);
            terrain.Request(new TerrainOp { Kind = kind, X = cell.x, Y = cell.y, Radius = radius, Power = power });
        }

        void OnGUI()
        {
            if (terrain == null || !terrain.Ready || viewCamera == null)
                return;

            bool hasMiner = MinerMotor.Local != null;
            if (!hasMiner)
            {
                Vector3 gun = viewCamera.WorldToScreenPoint(gunPosition);
                var markerStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
                markerStyle.normal.textColor = new Color(1f, 0.85f, 0.4f);
                GUI.Label(new Rect(gun.x - 15, Screen.height - gun.y - 15, 30, 30), "◎", markerStyle);
            }

            string help = hasMiner
                ? "A/D run   W jump (hold to hop)   S crouch\n" +
                  "RMB hold rope: A/D swing, W/S reel, release to fly\n" +
                  "1 Rifle  2 Pickaxe  3 Blast  4 Concrete   LMB use   R respawn"
                : "1 Rifle  2 Pickaxe  3 Blast  4 Concrete\n" +
                  "LMB use tool   G / MMB move gun\n" +
                  "WASD / arrows pan   Wheel zoom";
            GUI.Box(new Rect(10, Screen.height - 82, 400, 72), $"Tool: {tool}\n{help}");
        }
    }
}
