using UnityEngine;

namespace Angkot3D
{
    /// <summary>Player choices that are not part of a shift. Kept in PlayerPrefs.</summary>
    public sealed class Settings
    {
        public bool leftHanded, reducedMotion, highFrameRate, rearCamera;

        public static Settings Load()
        {
            return new Settings { leftHanded = Get("leftHanded"), reducedMotion = Get("reducedMotion"), highFrameRate = Get("highFrameRate"), rearCamera = Get("rearCamera") };
        }

        public void Save()
        {
            Set("leftHanded", leftHanded);
            Set("reducedMotion", reducedMotion);
            Set("highFrameRate", highFrameRate);
            Set("rearCamera", rearCamera);
            PlayerPrefs.Save();
        }

        static bool Get(string key) { return PlayerPrefs.GetInt("angkot." + key, 0) == 1; }
        static void Set(string key, bool on) { PlayerPrefs.SetInt("angkot." + key, on ? 1 : 0); }
    }
}
