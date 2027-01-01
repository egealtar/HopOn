using System;
using System.IO;
using UnityEngine;

namespace HopOn.Data
{
    /// <summary>Writes to a temporary file and then replaces the save, so a crash cannot leave a broken file.</summary>
    public sealed class SaveStore
    {
        private const string FileName = "save.json";

        private readonly string _path;
        private readonly string _tempPath;

        public SaveStore(string path)
        {
            _path = path;
            _tempPath = path + ".tmp";
        }

        public static SaveStore InDataFolder()
        {
            return new SaveStore(Path.Combine(Application.persistentDataPath, FileName));
        }

        public SavedGame Load()
        {
            try
            {
                if (!File.Exists(_path))
                {
                    return null;
                }
                var saved = JsonUtility.FromJson<SavedGame>(File.ReadAllText(_path));
                if (saved != null && saved.IsUsable)
                {
                    return saved;
                }
                Debug.LogWarning($"The save at {_path} is not one this version can use; starting fresh.");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not read the save at {_path}; starting fresh. {e.Message}");
            }
            return null;
        }

        public void Write(SavedGame saved)
        {
            try
            {
                File.WriteAllText(_tempPath, JsonUtility.ToJson(saved));
                if (File.Exists(_path))
                {
                    File.Replace(_tempPath, _path, null);
                }
                else
                {
                    File.Move(_tempPath, _path);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not save to {_path}. {e.Message}");
            }
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Hop On/Delete Save (start from level 1)")]
        private static void DeleteSaveInEditor()
        {
            string path = Path.Combine(Application.persistentDataPath, FileName);
            File.Delete(path);
            File.Delete(path + ".tmp");
            Debug.Log("Save deleted: the game starts from level 1.");
        }
#endif
    }
}
