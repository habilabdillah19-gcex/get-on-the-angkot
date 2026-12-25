using UnityEngine;

namespace Angkot3D
{
    /// <summary>Lamps of one traffic light pole. The id of the light comes from the map; cross is the side street.</summary>
    public sealed class SignalView : MonoBehaviour
    {
        public string id = "";
        public bool cross;
        public Renderer red, yellow, green;
        SignalController lights;
        MapSignal signal;

        public void Follow(SignalController source, RouteMap map)
        {
            lights = source;
            signal = map.Signal(id);
        }

        void Update()
        {
            if (lights == null) return;
            Light now = lights.Of(signal, cross);
            red.enabled = now == Light.Red;
            yellow.enabled = now == Light.Yellow;
            green.enabled = now == Light.Green;
        }
    }
}
