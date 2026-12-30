using System;
using System.IO;
using System.Text.Json;
using Godot;

namespace Angkot3D
{
    /// <summary>One save file on the device. Written to a temporary file first, so a crash cannot damage the old one.</summary>
    public sealed class SaveStore
    {
        readonly string path;

        public SaveStore(string folder = null) { path = Path.Combine(folder ?? OS.GetUserDataDir(), "shift.json"); }

        public void Write(SaveData data)
        {
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(data, GameData.Format));
            File.Move(temporary, path, true);
        }

        /// <summary>Null when there is no usable save. A broken or newer file is kept aside, never deleted.</summary>
        public SaveData Read()
        {
            if (!File.Exists(path)) return null;
            try
            {
                var data = JsonSerializer.Deserialize<SaveData>(File.ReadAllText(path), GameData.Format);
                if (data != null && data.schemaVersion == SaveData.CurrentVersion) return data;
                GD.PushWarning("Save has another version and is set aside.");
            }
            catch (Exception e) when (e is JsonException || e is IOException)
            {
                GD.PushWarning("Save cannot be read and is set aside: " + e.Message);
            }
            File.Move(path, path + ".old", true);
            return null;
        }
    }
}
