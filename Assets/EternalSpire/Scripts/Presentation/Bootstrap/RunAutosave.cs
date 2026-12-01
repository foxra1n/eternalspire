using System;
using System.IO;
using EternalSpire.Data;
using EternalSpire.Run;
using UnityEngine;

namespace EternalSpire.Presentation
{
    // UI state for rooms whose decisions outlive the screen. Stored alongside the core save fields.
    [Serializable]
    internal sealed class RoomCheckpoint
    {
        public string restResult;
        public string[] shopCards;
        public bool kioskActionUsed;
        public string eventId;
        public string eventMessage;
        public string eventDrop;
        public bool eventCombat;
        public VictoryRewardOverlay.Checkpoint rewards;
    }

    internal sealed class RunAutosave
    {
        [Serializable]
        private sealed class Envelope
        {
            public RoomCheckpoint room;
        }

        private readonly RunSaveStore store;
        private readonly RunSaveStore staging;

        public RunAutosave(RunSaveStore store)
        {
            this.store = store;
            staging = new RunSaveStore(store.SavePath + ".checkpoint");
        }

        public RoomCheckpoint LoadRoom()
        {
            try
            {
                return JsonUtility.FromJson<Envelope>(File.ReadAllText(store.SavePath))?.room;
            }
            catch (IOException e)
            {
                Debug.LogWarning($"[RunAutosave] Could not read room state: {e.Message}");
                return null;
            }
            catch (UnauthorizedAccessException e)
            {
                Debug.LogWarning($"[RunAutosave] Could not read room state: {e.Message}");
                return null;
            }
        }

        public void Save(RunState run, RoomCheckpoint room) => TryWrite(() =>
        {
            string roomJson = JsonUtility.ToJson(new Envelope { room = room });
            staging.Save(run);
            // Commit run and room state together. RunSaveStore ignores the extra JSON field.
            string runJson = File.ReadAllText(staging.SavePath).TrimEnd();
            File.WriteAllText(staging.SavePath, runJson.Substring(0, runJson.Length - 1) + "," + roomJson.Substring(1));
            if (store.HasSave())
                File.Replace(staging.SavePath, store.SavePath, null);
            else
                File.Move(staging.SavePath, store.SavePath);
        });

        public void Delete() => TryWrite(() =>
        {
            store.Delete();
            staging.Delete();
        });

        private static void TryWrite(Action operation)
        {
            try
            {
                operation();
            }
            catch (IOException e)
            {
                Debug.LogWarning($"[RunAutosave] Could not update the save: {e.Message}");
            }
            catch (UnauthorizedAccessException e)
            {
                Debug.LogWarning($"[RunAutosave] Could not update the save: {e.Message}");
            }
        }
    }
}
