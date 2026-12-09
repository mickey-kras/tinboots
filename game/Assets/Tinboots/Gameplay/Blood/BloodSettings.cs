using UnityEngine;

namespace Tinboots.Gameplay.Blood
{
    public enum BloodStyle
    {
        Red = 0,
        Green = 1,
        Blue = 2,
        Soot = 3,
    }

    /// <summary>
    /// The player's blood choice, from the GDD: red, green or blue cartoon blood, or sparks and
    /// soot instead. Purely visual and per player; it never changes damage.
    /// </summary>
    public static class BloodSettings
    {
        const string Pref = "tinboots.blood";
        static readonly int GlobalId = Shader.PropertyToID("_TinbootsBlood");

        public static BloodStyle Style
        {
            get => (BloodStyle)Mathf.Clamp(PlayerPrefs.GetInt(Pref, 0), 0, 3);
            set
            {
                PlayerPrefs.SetInt(Pref, (int)value);
                Apply();
            }
        }

        public static bool IsSoot => Style == BloodStyle.Soot;

        /// <summary>The drop and stain colour, in sRGB.</summary>
        public static Color Colour => Style switch
        {
            BloodStyle.Green => new Color(0.36f, 0.62f, 0.12f),
            BloodStyle.Blue => new Color(0.16f, 0.36f, 0.78f),
            BloodStyle.Soot => new Color(0.1f, 0.09f, 0.09f),
            _ => new Color(0.66f, 0.06f, 0.05f),
        };

        /// <summary>Tells the terrain shader. Alpha 0 means soot.</summary>
        public static void Apply()
        {
            Color c = Colour;
            Shader.SetGlobalVector(GlobalId, new Vector4(c.r, c.g, c.b, IsSoot ? 0f : 1f));
        }
    }
}
