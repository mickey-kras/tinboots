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

        [Header("Shared equipment")]
        public Sprite Carbine;
        public Sprite Pickaxe;
        public Sprite GrapnelLauncher;
        public Sprite Concrete;
        public Sprite[] MuzzleFlashes;
        public Sprite ShellCasing;

        public GameObject Get(int index) =>
            Characters.Count == 0 ? null : Characters[Mathf.Abs(index) % Characters.Count];
    }
}
