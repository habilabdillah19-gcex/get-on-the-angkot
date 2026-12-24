using UnityEngine;

namespace Angkot3D
{
    /// <summary>One small rear camera feeds all mirrors. It draws every third frame and only in the driver's view.</summary>
    public sealed class MirrorView : MonoBehaviour
    {
        const int Interval = 3;
        public Camera rear;
        public CameraRig rig;
        public AngkotView angkot;
        RenderTexture picture;
        MaterialPropertyBlock block;

        void OnEnable()
        {
            picture = new RenderTexture(384, 128, 16) { name = "Mirror" };
            rear.targetTexture = picture;
            rear.enabled = false;
            block = new MaterialPropertyBlock();
            foreach (Renderer r in angkot.mirrors)
            {
                r.GetPropertyBlock(block);
                block.SetTexture("_BaseMap", picture);
                r.SetPropertyBlock(block);
            }
        }

        void Update() { rear.enabled = rig.View == CameraView.Driver && Time.frameCount % Interval == 0; }

        void OnDisable()
        {
            rear.targetTexture = null;
            picture.Release();
            Destroy(picture);
        }
    }
}
