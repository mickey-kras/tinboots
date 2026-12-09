using UnityEngine;
using UnityEngine.InputSystem;

namespace Tinboots.Gameplay.Miner
{
    /// <summary>
    /// One frame of miner intent, whatever produced it: keyboard and mouse today, a gamepad or
    /// a bot later, or a test script. Movement and tools read this instead of devices.
    /// </summary>
    public struct MinerCommands
    {
        /// <summary>-1 left, 1 right.</summary>
        public float Move;
        public bool Jump;
        public bool Crouch;
        public bool Rope;
        public Vector2 Aim;
        public bool Fire;
        public bool Reload;

        /// <summary>Weapon slot picked directly this frame, or -1.</summary>
        public int SelectSlot;

        /// <summary>-1 previous weapon, 1 next weapon, 0 none, for this frame only.</summary>
        public int CycleWeapon;

        // Set by the motor from the previous frame, never by the producer.
        public bool JumpPressed;
        public bool RopePressed;
        public bool FirePressed;

        /// <summary>
        /// Reads keyboard and mouse: A/D run, W jump, S crouch, left mouse fire, right mouse
        /// rope, R reload, Q/E or 1-5 switch weapons.
        /// </summary>
        public static MinerCommands FromDevices(Camera camera, Vector2 previousAim)
        {
            var commands = new MinerCommands { Aim = previousAim, SelectSlot = -1 };
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null)
            {
                commands.Move = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
                commands.Jump = keyboard.wKey.isPressed;
                commands.Crouch = keyboard.sKey.isPressed;
                commands.Reload = keyboard.rKey.wasPressedThisFrame;
                if (keyboard.digit1Key.wasPressedThisFrame) commands.SelectSlot = 0;
                if (keyboard.digit2Key.wasPressedThisFrame) commands.SelectSlot = 1;
                if (keyboard.digit3Key.wasPressedThisFrame) commands.SelectSlot = 2;
                if (keyboard.digit4Key.wasPressedThisFrame) commands.SelectSlot = 3;
                if (keyboard.digit5Key.wasPressedThisFrame) commands.SelectSlot = 4;
                if (keyboard.digit6Key.wasPressedThisFrame) commands.SelectSlot = 5;
                if (keyboard.digit7Key.wasPressedThisFrame) commands.SelectSlot = 6;
                if (keyboard.qKey.wasPressedThisFrame) commands.CycleWeapon = -1;
                if (keyboard.eKey.wasPressedThisFrame) commands.CycleWeapon = 1;
            }
            if (mouse != null)
            {
                commands.Rope = mouse.rightButton.isPressed;
                commands.Fire = mouse.leftButton.isPressed;
                if (camera != null)
                    commands.Aim = camera.ScreenToWorldPoint(mouse.position.ReadValue());
            }
            return commands;
        }
    }
}
