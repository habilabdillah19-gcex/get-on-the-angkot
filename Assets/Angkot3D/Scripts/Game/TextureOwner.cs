using UnityEngine;

namespace Angkot3D
{
    /// <summary>Frees a texture that was drawn for one page when the page closes.</summary>
    public sealed class TextureOwner : MonoBehaviour
    {
        public Texture2D Texture;
        void OnDestroy() { Destroy(Texture); }
    }
}
