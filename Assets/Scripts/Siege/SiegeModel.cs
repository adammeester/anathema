using System;
using UnityEngine;

namespace Anathema.Siege
{
    // One enemy model as SiegeModelBaker leaves it in Resources/Siege/Enemies: a mesh, the places of its bones in every frame, and
    // what the game has to know about it. Generated; bake again rather than change it.
    [PreferBinarySerialization]
    public sealed class SiegeModel : ScriptableObject
    {
        public const int Idle = 0, Move = 1, Attack = 2, Death = 3;
        public const float Fps = 24f;
        public const float Impact = 16f / Fps; // into the attack, the blow lands or the shot leaves

        [Serializable]
        public struct Clip
        {
            public int First, Last; // rows of the bones' texture; First == Last: this model hasn't got it
            public float Seconds => (Last - First) / Fps;
        }

        [Serializable]
        public struct Socket
        {
            public string Name;
            public Vector3 AtImpact; // where it is when the blow lands, from the feet, facing +Z
        }

        public Mesh Mesh;
        public Material Material;
        public float Height;      // standing idle, weapons and horns included
        public float Stride;      // metres one cycle of Move covers; 0 for what floats or flies
        public Clip[] Clips;
        public Socket[] Sockets;
    }
}
