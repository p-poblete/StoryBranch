using System;
using System.IO;
using UnityEngine;

namespace StoryBranch
{
    public partial class StoryBranchApp
    {
        bool classroomDemo;
        bool demoProfileMissing;

        ISaveStore OpenSaveStore(string captureDir)
        {
            if (captureDir != null)
                return new JsonFileSaveStore(Path.Combine(captureDir, "test-save.json"));

            var args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "-demo");
            if (flag < 0)
                return OpenRealSaveStore(); // R15: guardado real del jugador, en un archivo SQLite.

            classroomDemo = true;
            string argument = flag + 1 < args.Length ? args[flag + 1] : "";
            string profile = argument == "acierto" || argument == "error" ? argument : "presentacion";
            string root = Path.GetDirectoryName(Application.dataPath);
            string payload = null;
            try
            {
                payload = File.ReadAllText(Path.Combine(root, "Demo profiles", profile + ".json"));
            }
            catch (IOException ex)
            {
                demoProfileMissing = true;
                Debug.LogWarning($"[Classroom demo] Cannot load {profile}: {ex.Message}");
            }
            return new ClassroomDemoStore(payload);
        }

        /// <summary>Guardado real (no demo ni capturas). Si una partida de antes de este cambio quedó en el
        /// antiguo archivo JSON y todavía no hay archivo SQLite, se migra una sola vez para no perderla.</summary>
        static ISaveStore OpenRealSaveStore()
        {
            var store = SqliteSaveStore.Default();
            string legacyJsonPath = Path.Combine(Application.persistentDataPath, "background-preview-save.json");
            if (!store.Exists && File.Exists(legacyJsonPath))
            {
                try
                {
                    store.Write(File.ReadAllText(legacyJsonPath));
                    Debug.Log("[StoryBranch] Migrated an older JSON save into the new SQLite save.");
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[StoryBranch] Could not migrate the older JSON save: {ex.Message}");
                }
            }
            return store;
        }

        sealed class ClassroomDemoStore : ISaveStore
        {
            string current;
            string backup;

            public ClassroomDemoStore(string payload) => current = payload;
            public bool Exists => current != null || backup != null;
            public string Read() => current;
            public string ReadBackup() => backup;

            public void Write(string payload)
            {
                backup = current;
                current = payload;
            }

            public void Delete()
            {
                current = null;
                backup = null;
            }
        }
    }
}
