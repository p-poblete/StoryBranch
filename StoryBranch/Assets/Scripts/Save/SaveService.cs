using System;
using System.IO;
using UnityEngine;

namespace StoryBranch
{
    /// <summary>Almacenamiento intercambiable: el guardado real usa SQLite (<see cref="SqliteSaveStore"/>);
    /// JSON (<see cref="JsonFileSaveStore"/>) sigue sirviendo a las capturas de pantalla, el modo demo
    /// y como respaldo si una partida no cupiera en el formato SQLite.</summary>
    public interface ISaveStore
    {
        bool Exists { get; }
        string Read();
        /// <summary>Copia anterior al último guardado, o null si no existe.</summary>
        string ReadBackup();
        void Write(string payload);
        void Delete();
    }

    /// <summary>Escritura atómica: se escribe un temporal y se reemplaza el archivo, conservando un .bak.</summary>
    public class JsonFileSaveStore : ISaveStore
    {
        readonly string path;
        string BackupPath => path + ".bak";
        string TempPath => path + ".tmp";

        public JsonFileSaveStore(string path) => this.path = path;

        public static JsonFileSaveStore Default() =>
            new(Path.Combine(Application.persistentDataPath, "storybranch_save.json"));

        public bool Exists => File.Exists(path) || File.Exists(BackupPath);

        public string Read() => File.Exists(path) ? File.ReadAllText(path) : null;

        public string ReadBackup() => File.Exists(BackupPath) ? File.ReadAllText(BackupPath) : null;

        public void Write(string payload)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(TempPath, payload);
            if (File.Exists(path))
            {
                File.Copy(path, BackupPath, true);
                File.Delete(path);
            }
            File.Move(TempPath, path);
        }

        public void Delete()
        {
            foreach (var p in new[] { path, BackupPath, TempPath })
                if (File.Exists(p)) File.Delete(p);
        }
    }

    /// <summary>Guardado de partida sobre un archivo SQLite real (una tabla, una fila), sin complementos
    /// nativos: el formato de archivo se escribe y se lee a mano (<see cref="MiniSqlite"/>), validado contra
    /// un lector SQLite real antes de incorporarse aquí. Misma escritura atómica (temporal + .bak) que
    /// <see cref="JsonFileSaveStore"/>. Si algún día una partida superara el límite de una sola página
    /// (ver <see cref="MiniSqlite.MaxPayloadBytes"/>; no ocurre con el contenido actual del juego), se
    /// conserva el progreso guardándolo igualmente como JSON de respaldo en vez de perderlo.</summary>
    public class SqliteSaveStore : ISaveStore
    {
        readonly string path;
        readonly JsonFileSaveStore fallback;
        string BackupPath => path + ".bak";
        string TempPath => path + ".tmp";

        public SqliteSaveStore(string path)
        {
            this.path = path;
            fallback = new JsonFileSaveStore(path + ".json");
        }

        public static SqliteSaveStore Default() =>
            new(Path.Combine(Application.persistentDataPath, "storybranch_save.sqlite"));

        public bool Exists => File.Exists(path) || File.Exists(BackupPath) || fallback.Exists;

        public string Read() => ReadFrom(path) ?? fallback.Read();

        public string ReadBackup() => ReadFrom(BackupPath) ?? fallback.ReadBackup();

        static string ReadFrom(string file)
        {
            if (!File.Exists(file)) return null;
            try
            {
                return MiniSqlite.TryReadDatabase(File.ReadAllBytes(file), out _, out string payload) ? payload : null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[StoryBranch] Could not read SQLite save: {ex.Message}");
                return null;
            }
        }

        public void Write(string payload)
        {
            byte[] bytes;
            try
            {
                bytes = MiniSqlite.WriteDatabase(SaveData.CurrentVersion, payload);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[StoryBranch] Save did not fit in a single SQLite page ({ex.Message}); falling back to JSON.");
                fallback.Write(payload);
                // Read() prefiere SQLite: el archivo anterior se aparta para que no tape esta partida más nueva.
                if (File.Exists(BackupPath)) File.Delete(BackupPath);
                if (File.Exists(path)) File.Move(path, BackupPath);
                return;
            }

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(TempPath, bytes);
            if (File.Exists(path))
            {
                File.Copy(path, BackupPath, true);
                File.Delete(path);
            }
            File.Move(TempPath, path);
            fallback.Delete(); // ya no hace falta el respaldo JSON si la escritura en SQLite tuvo éxito.
        }

        public void Delete()
        {
            foreach (var p in new[] { path, BackupPath, TempPath })
                if (File.Exists(p)) File.Delete(p);
            fallback.Delete();
        }
    }

    /// <summary>Guardado y carga versionados (R15). Un guardado dañado se recupera desde la copia de respaldo.</summary>
    public class SaveService
    {
        readonly ISaveStore store;

        public SaveService(ISaveStore store) => this.store = store ?? throw new ArgumentNullException(nameof(store));

        public SaveData Load()
        {
            if (!store.Exists) return new SaveData();
            if (TryParse(SafeRead(store.Read), out var data)) return Migrate(data);
            Debug.LogWarning("[StoryBranch] Main save unreadable; trying backup.");
            if (TryParse(SafeRead(store.ReadBackup), out data)) return Migrate(data);
            Debug.LogError("[StoryBranch] Save and backup unreadable; starting fresh.");
            return new SaveData();
        }

        public void Save(SaveData data)
        {
            data.version = SaveData.CurrentVersion;
            store.Write(JsonUtility.ToJson(data, true));
        }

        public void DeleteAll() => store.Delete();

        static string SafeRead(Func<string> read)
        {
            try { return read(); }
            catch (Exception ex)
            {
                Debug.LogWarning($"[StoryBranch] Could not read save: {ex.Message}");
                return null;
            }
        }

        static bool TryParse(string json, out SaveData data)
        {
            data = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                data = JsonUtility.FromJson<SaveData>(json);
                return data != null && data.version > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Cada cambio de formato sube <see cref="SaveData.CurrentVersion"/> y añade un paso aquí.</summary>
        public static SaveData Migrate(SaveData data)
        {
            if (data.version > SaveData.CurrentVersion)
                Debug.LogWarning($"[StoryBranch] Save comes from a newer version ({data.version}).");
            // if (data.version < 2) { ...convertir v1 → v2...; data.version = 2; }
            data.current ??= new SessionState();
            data.mastery ??= new MasteryData();
            data.options ??= new OptionsData();
            data.version = SaveData.CurrentVersion;
            return data;
        }
    }
}
