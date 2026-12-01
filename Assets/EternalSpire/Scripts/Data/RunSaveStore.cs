using System;
using System.IO;
using EternalSpire.Cards;
using EternalSpire.Run;
using UnityEngine;

namespace EternalSpire.Data
{
    /// <summary>Resolves save ids through a GameDatabase.</summary>
    public sealed class GameDatabaseSaveResolver : IRunSaveResolver
    {
        private readonly GameDatabase db;

        public GameDatabaseSaveResolver(GameDatabase db)
        {
            this.db = db != null ? db : throw new ArgumentNullException(nameof(db));
        }

        public ICardData FindCard(string id) => db.FindCard(id);
        public IEquipmentData FindEquipment(string id) => db.FindEquipment(id);
        public IConsumableData FindConsumable(string id) => db.FindConsumable(id);
    }

    /// <summary>Single-slot run auto-save as JSON (JsonUtility). Defaults to persistentDataPath.</summary>
    public sealed class RunSaveStore
    {
        public const string DefaultFileName = "eternal_spire_autosave.json";

        public string SavePath { get; }

        public RunSaveStore(string savePath = null)
        {
            SavePath = string.IsNullOrEmpty(savePath)
                ? Path.Combine(Application.persistentDataPath, DefaultFileName)
                : savePath;
        }

        public bool HasSave() => File.Exists(SavePath);

        public static string ToJson(RunState run) => JsonUtility.ToJson(run.ToSaveData(), true);

        public void Save(RunState run)
        {
            if (run == null)
                throw new ArgumentNullException(nameof(run));
            string dir = Path.GetDirectoryName(SavePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            // Write to a temp file first so a crash mid-write never corrupts the existing save.
            string temp = SavePath + ".tmp";
            File.WriteAllText(temp, ToJson(run));
            if (File.Exists(SavePath))
                File.Delete(SavePath);
            File.Move(temp, SavePath);
        }

        /// <summary>False when there is no save or it cannot be read; never throws for a bad file.</summary>
        public bool TryLoad(GameDatabase db, out RunState run)
        {
            run = null;
            if (db == null || !HasSave())
                return false;
            try
            {
                var data = JsonUtility.FromJson<RunSaveData>(File.ReadAllText(SavePath));
                if (data == null)
                    return false;
                run = RunState.FromSaveData(data, new GameDatabaseSaveResolver(db));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[RunSaveStore] Could not load {SavePath}: {e.Message}");
                run = null;
                return false;
            }
        }

        public void Delete()
        {
            if (File.Exists(SavePath))
                File.Delete(SavePath);
            string temp = SavePath + ".tmp";
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }
}
