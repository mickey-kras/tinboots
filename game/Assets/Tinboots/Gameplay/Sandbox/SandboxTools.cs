using Tinboots.Gameplay.Miner;
using Tinboots.Gameplay.Terrain;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Tinboots.Gameplay.Sandbox
{
    /// <summary>
    /// Keyboard test tools for the sandbox, until pickups and the pickaxe exist: dig, blast or
    /// pour concrete at the cursor, and eliminate yourself. The mouse is left to the guns and
    /// the rope. Without a miner, WASD pans the camera. Every change goes through the network.
    /// </summary>
    public sealed class SandboxTools : MonoBehaviour
    {
        [SerializeField] TerrainNetwork terrain;
        [SerializeField] Camera viewCamera;
        [SerializeField] float panSpeed = 18f;
        [SerializeField] float digInterval = 0.22f;

        float nextDig;
        bool showHelp = true;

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
            if (keyboard.f1Key.wasPressedThisFrame)
                showHelp = !showHelp;
            if (terrain == null || !terrain.Ready)
                return;

            Vector2 cursor = viewCamera.ScreenToWorldPoint(mouse.position.ReadValue());
            if (keyboard.xKey.isPressed && Time.time >= nextDig)
            {
                Send(TerrainOpKind.Dig, cursor, radius: 9, power: 60);
                nextDig = Time.time + digInterval;
            }
            if (keyboard.bKey.wasPressedThisFrame)
                Send(TerrainOpKind.Blast, cursor, radius: 30, power: 255);
            if (keyboard.cKey.wasPressedThisFrame)
                Send(TerrainOpKind.PlaceBlock, cursor, radius: TerrainGrid.CellsPerUnit / 2, power: 0);
            if (keyboard.kKey.wasPressedThisFrame && miner != null)
                miner.GetComponent<MinerHealth>().RequestSuicide();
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

        void Send(TerrainOpKind kind, Vector2 at, int radius, int power)
        {
            Vector2Int cell = terrain.Grid.WorldToCell(at);
            terrain.Request(new TerrainOp { Kind = kind, X = cell.x, Y = cell.y, Radius = radius, Power = power });
        }

        void OnGUI()
        {
            if (!showHelp || terrain == null || !terrain.Ready)
                return;
            string help = MinerMotor.Local != null
                ? "A/D run   W jump (hold to hop)   S crouch\n" +
                  "LMB fire   R reload   Q/E or 1/2 switch gun\n" +
                  "RMB hold rope: A/D swing, W/S reel, release to fly\n" +
                  "Test: X dig  B blast  C concrete  K eliminate self  F1 hide"
                : "WASD / arrows pan   Wheel zoom\n" +
                  "Test: X dig  B blast  C concrete   F1 hide";
            GUI.Box(new Rect(10, Screen.height - 96, 420, 86), help);
        }
    }
}
