using System;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>Only the scoped base-game action-model payload; no ordinary RDB data is changed.</summary>
    public sealed class PortableRuntimeV2RdbActionVisualCatalog : ScriptableObject
    {
        public const string ResourcePath = "PortableRuntimeV2/RdbActionModels/Catalog";
        public const string ShaderName = "Portable Runtime V2/RK3326/RDB Action Array";
        [Serializable] public struct Family
        {
            public string ResourcePath;
            public string PayloadDigest;
            public int Width, Height, Depth, Mips;
        }
        [Serializable] public struct Entry
        {
            public int Key, Family, Slice;
        }
        [Serializable] public struct Model
        {
            public uint ID;
            public string Digest;
        }
        public int Schema = 1;
        public bool Sharpen;
        public Family[] Families = Array.Empty<Family>();
        public Entry[] Entries = Array.Empty<Entry>();
        public Model[] Models = Array.Empty<Model>();
    }
}
