using Tinboots.Gameplay.Miner;
using Tinboots.Gameplay.Terrain;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Tinboots.Gameplay.Sandbox
{
    /// <summary>
    /// Sandbox helpers: an on-screen controls card, eliminating yourself to test respawns, and
    /// a free camera (WASD) when you have no miner. Digging, blasting and concrete are weapons.
    /// </summary>
    public sealed class SandboxTools : MonoBehaviour
    {
        [SerializeField] TerrainNetwork terrain;
        [SerializeField] Camera viewCamera;
        [SerializeField] float panSpeed = 18f;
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

        void OnGUI()
        {
            if (!showHelp || terrain == null || !terrain.Ready)
                return;
            string help = MinerMotor.Local != null
                ? "A/D run   W jump (hold to hop)   S crouch\n" +
                  "LMB use   R reload   Q/E or 1-5: carbine, pistol, pickaxe, dynamite, concrete\n" +
                  "Dynamite: hold LMB to throw harder   RMB hold rope: A/D swing, W/S reel\n" +
                  "K eliminate self   F1 hide"
                : "WASD / arrows pan   Wheel zoom   F1 hide";
            GUI.Box(new Rect(10, Screen.height - 96, 560, 86), help);
        }
    }
}
