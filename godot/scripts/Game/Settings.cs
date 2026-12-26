using Godot;

namespace Angkot3D
{
    /// <summary>How sharp and how fluid the picture is, and how warm the phone gets.</summary>
    public enum Quality { Saving, Normal, Smooth }

    /// <summary>Weather of the trips. Auto leaves it to the day.</summary>
    public enum SkyChoice { Auto, Clear, Rain }

    /// <summary>Player choices that are not part of a shift.</summary>
    public sealed class Settings
    {
        const string Path = "user://settings.cfg", Part = "angkot";
        public bool leftHanded, reducedMotion, noVibration, noSound, rearCamera, tiltLook;
        public PoseChoice pose;
        public Quality quality = Quality.Normal;
        public SkyChoice sky;
        /// <summary>0 turns the wheel gently, 2 quickly.</summary>
        public int steering = 1;

        /// <summary>Finger travel in dp for full lock.</summary>
        public float SteerTravel { get { return steering == 0 ? 64f : steering == 1 ? 46f : 32f; } }

        public static Settings Load()
        {
            var file = new ConfigFile();
            file.Load(Path);                       // a missing file means the defaults
            bool Get(string key) { return file.GetValue(Part, key, false).AsBool(); }
            int Choice(string key, int other) { return Mathf.Clamp(file.GetValue(Part, key, other).AsInt32(), 0, 2); }
            return new Settings
            {
                leftHanded = Get("leftHanded"), reducedMotion = Get("reducedMotion"), noVibration = Get("noVibration"), noSound = Get("noSound"), rearCamera = Get("rearCamera"), tiltLook = Get("tiltLook"),
                pose = (PoseChoice)Choice("pose", 0), quality = (Quality)Choice("quality", 1), sky = (SkyChoice)Choice("sky", 0), steering = Choice("steering", 1)
            };
        }

        public void Save()
        {
            var file = new ConfigFile();
            file.SetValue(Part, "leftHanded", leftHanded);
            file.SetValue(Part, "reducedMotion", reducedMotion);
            file.SetValue(Part, "noVibration", noVibration);
            file.SetValue(Part, "noSound", noSound);
            file.SetValue(Part, "quality", (int)quality);
            file.SetValue(Part, "sky", (int)sky);
            file.SetValue(Part, "steering", steering);
            file.SetValue(Part, "rearCamera", rearCamera);
            file.SetValue(Part, "tiltLook", tiltLook);
            file.SetValue(Part, "pose", (int)pose);
            Error e = file.Save(Path);
            if (e != Error.Ok) GD.PushWarning("Settings not saved: " + e);
        }
    }
}
