using System.Collections.Generic;
using UnityEngine;

namespace Tinboots.Gameplay.Miner
{
    /// <summary>
    /// The playable characters and the shared equipment art. The character importer fills
    /// this in; miners pick their rig from it.
    /// </summary>
    [CreateAssetMenu(menuName = "Tinboots/Character Roster")]
    public sealed class CharacterRoster : ScriptableObject
    {
        public List<GameObject> Characters = new List<GameObject>();

        [Header("Lobby art, in the same order")]
        public List<string> DisplayNames = new List<string>();
        public List<Texture2D> Portraits = new List<Texture2D>();
        public List<Texture2D> Concepts = new List<Texture2D>();

        [Header("Shared equipment")]
        public Sprite Carbine;
        public Sprite Pickaxe;
        public Sprite GrapnelLauncher;
        public Sprite Concrete;
        public Sprite[] MuzzleFlashes;
        public Sprite ShellCasing;

        public GameObject Get(int index) =>
            Characters.Count == 0 ? null : Characters[Mathf.Abs(index) % Characters.Count];

        public string NameOf(int index) => index >= 0 && index < DisplayNames.Count ? DisplayNames[index] : "Miner";

        public Texture2D PortraitOf(int index) => index >= 0 && index < Portraits.Count ? Portraits[index] : null;

        public Texture2D ConceptOf(int index) => index >= 0 && index < Concepts.Count ? Concepts[index] : null;
    }
}
