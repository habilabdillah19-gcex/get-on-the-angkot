using System;
using System.IO;
using UnityEngine;

namespace Angkot3D
{
    /// <summary>One save file on the device. Written to a temporary file first, so a crash cannot damage the old one.</summary>
    public sealed class SaveStore
    {
        readonly string path;

        public SaveStore(string folder = null) { path = Path.Combine(folder ?? Application.persistentDataPath, "shift.json"); }

        public bool Exists { get { return File.Exists(path); } }

        public void Write(SaveData data)
        {
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(data));
            if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
            else File.Move(temporary, path);
        }

        /// <summary>Null when there is no usable save. A broken or newer file is kept aside, never deleted.</summary>
        public SaveData Read()
        {
            if (!Exists) return null;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                if (data != null && data.schemaVersion == SaveData.CurrentVersion) return data;
                Debug.LogWarning("Save has another version and is set aside.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("Save cannot be read and is set aside: " + e.Message);
            }
            string aside = path + ".old";
            if (File.Exists(aside)) File.Delete(aside);
            File.Move(path, aside);
            return null;
        }
    }
}
