using Unity.Netcode;
using UnityEngine;

namespace Tinboots.Gameplay.Miner
{
    /// <summary>
    /// Grey placeholder look until the rigged miner art exists: an inked capsule body with a
    /// helmet lamp on the facing side and a short bar showing where the miner aims. Your own
    /// miner is warm; everyone else is cool.
    /// </summary>
    [RequireComponent(typeof(MinerMotor))]
    public sealed class MinerView : NetworkBehaviour
    {
        const int TexWidth = 60;
        const int TexHeight = 176;
        const float PixelsPerUnit = 100f;

        [SerializeField] Material lineMaterial;
        [SerializeField] Color localTint = new Color(1f, 0.86f, 0.62f);
        [SerializeField] Color remoteTint = new Color(0.68f, 0.82f, 1f);

        static Sprite placeholder;

        MinerMotor motor;
        SpriteRenderer bodyRenderer;
        SpriteRenderer lampRenderer;
        LineRenderer aimBar;

        void Awake()
        {
            motor = GetComponent<MinerMotor>();
            placeholder ??= BuildSprite();

            bodyRenderer = new GameObject("Body").AddComponent<SpriteRenderer>();
            bodyRenderer.transform.SetParent(transform, false);
            bodyRenderer.sprite = placeholder;
            bodyRenderer.sortingOrder = 20;

            lampRenderer = new GameObject("Lamp").AddComponent<SpriteRenderer>();
            lampRenderer.transform.SetParent(bodyRenderer.transform, false);
            lampRenderer.sprite = placeholder;
            lampRenderer.color = new Color(1f, 0.95f, 0.6f);
            lampRenderer.transform.localScale = new Vector3(0.22f, 0.075f, 1f);
            lampRenderer.sortingOrder = 21;

            aimBar = new GameObject("Aim").AddComponent<LineRenderer>();
            aimBar.transform.SetParent(transform, false);
            aimBar.useWorldSpace = true;
            aimBar.sharedMaterial = lineMaterial;
            aimBar.positionCount = 2;
            aimBar.widthMultiplier = 0.09f;
            aimBar.startColor = new Color(0.2f, 0.18f, 0.16f);
            aimBar.endColor = new Color(0.2f, 0.18f, 0.16f);
            aimBar.sortingOrder = 22;
        }

        public override void OnNetworkSpawn() => bodyRenderer.color = IsOwner ? localTint : remoteTint;

        void LateUpdate()
        {
            Vector2 shoulder = motor.Shoulder;
            Vector2 aim = motor.Aim - shoulder;
            if (aim.sqrMagnitude < 1e-4f)
                aim = Vector2.right;
            aim.Normalize();
            bool facingRight = aim.x >= 0f;

            float heightScale = motor.Crouched ? 1.1f / 1.75f : 1f;
            bodyRenderer.transform.localScale = new Vector3(1f, heightScale, 1f);
            bodyRenderer.transform.localPosition = new Vector3(0f, (heightScale - 1f) * 0.875f, 0f);
            lampRenderer.transform.localPosition = new Vector3(facingRight ? 0.2f : -0.2f, 0.62f, 0f);

            aimBar.SetPosition(0, shoulder);
            aimBar.SetPosition(1, shoulder + aim * 0.85f);
        }

        /// <summary>A grey capsule with a dark ink outline, drawn once and shared.</summary>
        static Sprite BuildSprite()
        {
            var texture = new Texture2D(TexWidth, TexHeight, TextureFormat.RGBA32, false) { name = "Miner Placeholder" };
            var ink = new Color32(40, 28, 20, 255);
            var fill = new Color32(200, 196, 188, 255);
            float radius = TexWidth * 0.5f;
            for (int y = 0; y < TexHeight; y++)
            {
                for (int x = 0; x < TexWidth; x++)
                {
                    float cx = x + 0.5f - radius;
                    float cy = Mathf.Clamp(y + 0.5f, radius, TexHeight - radius);
                    float d = Mathf.Sqrt(cx * cx + (y + 0.5f - cy) * (y + 0.5f - cy));
                    Color32 c = d > radius ? new Color32(0, 0, 0, 0) : d > radius - 3.5f ? ink : fill;
                    texture.SetPixel(x, y, c);
                }
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, TexWidth, TexHeight), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }
    }
}
