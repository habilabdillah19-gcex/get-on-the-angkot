using UnityEngine;

namespace Angkot3D
{
    /// <summary>Lamps of one traffic light pole. The group name comes from the map.</summary>
    public sealed class SignalView : MonoBehaviour
    {
        public string group = "main";
        public Renderer red, yellow, green;
        SignalController lights;

        public void Follow(SignalController source) { lights = source; }

        void Update()
        {
            if (lights == null) return;
            Light now = lights.Of(group);
            red.enabled = now == Light.Red;
            yellow.enabled = now == Light.Yellow;
            green.enabled = now == Light.Green;
        }
    }
}
