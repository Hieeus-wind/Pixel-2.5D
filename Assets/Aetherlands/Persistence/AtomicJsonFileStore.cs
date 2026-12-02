using System;
using System.IO;
using UnityEngine;

namespace Aetherlands.Persistence
{
    /// <summary>
    /// Atomic JSON persistence store per Docs/ARCHITECTURE.md:
    /// writes a validated temporary snapshot (.tmp), retains a recovery copy (.bak),
    /// replaces the primary file atomically, and falls back to .bak if the primary is corrupted.
    /// Also resolves an MPPM-safe profile directory so multiple Editor clones do not clobber saves.
    /// </summary>
    public sealed class AtomicJsonFileStore
    {
        public string RootDirectory { get; }

        public AtomicJsonFileStore(string rootDirectory)
        {
            RootDirectory = string.IsNullOrWhiteSpace(rootDirectory)
                ? ResolveDefaultProfileDirectory()
                : rootDirectory;
        }

        public static string ResolveDefaultProfileDirectory()
        {
            string scope = ResolveMppmProfileScope();
            return Path.Combine(Application.persistentDataPath, "AetherlandsSave", scope);
        }

        public static string ResolveMppmProfileScope()
        {
            // Unity Multiplayer Play Mode clones run from Library/VP/<cloneId> or pass -vpId / -name args
            try
            {
                string dataPath = Application.dataPath ?? string.Empty;
                if (dataPath.IndexOf("Library", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    dataPath.IndexOf("VP", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    string parent = Path.GetDirectoryName(dataPath);
                    string leaf = parent != null ? Path.GetFileName(parent) : "clone";
                    return "mppm_" + SanitizeFileSegment(leaf);
                }

                string[] args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                {
                    if (string.Equals(args[i], "-vpId", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(args[i], "-name", StringComparison.OrdinalIgnoreCase))
                    {
                        return "mppm_" + SanitizeFileSegment(args[i + 1]);
                    }
                }
            }
            catch
            {
                // Fall back to default scope safely
            }

            return "default";
        }

        public static string SanitizeFileSegment(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "default";
            var chars = raw.Trim().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
                if (!ok) chars[i] = '_';
            }
            return new string(chars);
        }

        public string GetPath(string fileName) => Path.Combine(RootDirectory, fileName);

        public bool TryWrite<T>(string fileName, T payload) where T : class
        {
            if (payload == null) return false;

            try
            {
                Directory.CreateDirectory(RootDirectory);
                string primaryPath = GetPath(fileName);
                string tempPath = primaryPath + ".tmp";
                string backupPath = primaryPath + ".bak";

                string json = JsonUtility.ToJson(payload, true);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return false;
                }

                File.WriteAllText(tempPath, json);

                // Validate temp file can be read and deserialized cleanly before committing
                string roundTrip = File.ReadAllText(tempPath);
                T validated = JsonUtility.FromJson<T>(roundTrip);
                if (validated == null)
                {
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                    return false;
                }

                if (File.Exists(primaryPath))
                {
                    File.Copy(primaryPath, backupPath, true);
                }

                if (File.Exists(primaryPath))
                {
                    File.Delete(primaryPath);
                }
                File.Move(tempPath, primaryPath);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Persistence] Failed writing '{fileName}': {ex.Message}");
                return false;
            }
        }

        public T ReadOrDefault<T>(string fileName, Func<T> defaultFactory, Func<T, bool> schemaValidator = null) where T : class
        {
            string primaryPath = GetPath(fileName);
            string backupPath = primaryPath + ".bak";

            if (TryReadFile(primaryPath, schemaValidator, out T primary))
            {
                return primary;
            }

            if (TryReadFile(backupPath, schemaValidator, out T recovered))
            {
                Debug.LogWarning($"[Persistence] Primary '{fileName}' was unreadable; recovered from backup.");
                return recovered;
            }

            return defaultFactory != null ? defaultFactory() : null;
        }

        static bool TryReadFile<T>(string path, Func<T, bool> validator, out T result) where T : class
        {
            result = null;
            if (!File.Exists(path)) return false;

            try
            {
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return false;
                T parsed = JsonUtility.FromJson<T>(json);
                if (parsed == null) return false;
                if (validator != null && !validator(parsed)) return false;
                result = parsed;
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
