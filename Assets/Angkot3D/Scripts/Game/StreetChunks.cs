using System;
using UnityEngine;

namespace Angkot3D
{
    /// <summary>
    /// Shows only the stretch of street around the angkot. The scene holds the whole route of 9 km, a phone draws
    /// about 450 m of it at a time; the fog and the trees hide where it ends.
    /// </summary>
    public sealed class StreetChunks : MonoBehaviour
    {
        public const float Behind = 160f, Ahead = 340f;

        [Serializable]
        public sealed class Chunk
        {
            public GameObject root;
            public float minZ, maxZ;
        }

        public Chunk[] chunks = new Chunk[0];
        float shownAt = float.NaN;

        public void Show(float z)
        {
            if (Mathf.Abs(z - shownAt) < 5f) return;
            shownAt = z;
            foreach (Chunk c in chunks)
            {
                bool near = c.maxZ > z - Behind && c.minZ < z + Ahead;
                if (c.root.activeSelf != near) c.root.SetActive(near);
            }
        }
    }
}
