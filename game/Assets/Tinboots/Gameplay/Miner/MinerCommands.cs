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

        // Set by the motor from the previous frame, never by the producer.
        public bool JumpPressed;
        public bool RopePressed;

        /// <summary>Reads keyboard and mouse: A/D run, W jump, S crouch, right mouse rope.</summary>
        public static MinerCommands FromDevices(Camera camera, Vector2 previousAim)
        {
            var commands = new MinerCommands { Aim = previousAim };
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null)
            {
                commands.Move = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
                commands.Jump = keyboard.wKey.isPressed;
                commands.Crouch = keyboard.sKey.isPressed;
            }
            if (mouse != null)
            {
                commands.Rope = mouse.rightButton.isPressed;
                if (camera != null)
                    commands.Aim = camera.ScreenToWorldPoint(mouse.position.ReadValue());
            }
            return commands;
        }
    }
}
