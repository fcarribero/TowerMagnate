using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TowerMagnate.Client.Core.Ui
{
    /// <summary>
    /// settings.json in a folder (persistentDataPath in the game). Load gives the defaults when the
    /// file is missing or cannot be read. Save writes a temporary file and renames it over the old
    /// one, like LocalSaveStore, so a failed write keeps the previous file.
    /// </summary>
    public sealed class SettingsStore
    {
        public const string FileName = "settings.json";
        const string TempSuffix = ".tmp";

        /// <summary>Arguments of runs that neither read nor write the file: shots, measured runs and tests.</summary>
        static readonly string[] RunsWithoutSettings = { "-tmShots", "-tmPerf", "-runTests" };

        readonly string directory;

        public SettingsStore(string directory)
        {
            this.directory = directory ?? throw new ArgumentNullException(nameof(directory));
        }

        /// <summary>Test hook: runs after the temporary file is written, before the rename.</summary>
        internal Action? AfterTempFileWritten;

        public string FilePath => Path.Combine(directory, FileName);

        /// <summary>True when a run with these command-line arguments reads and writes settings.json.</summary>
        public static bool UsedBy(IReadOnlyList<string> args) => !HasAny(args, RunsWithoutSettings);

        /// <summary>True when the command line sets the start speed (-tmSpeed), which then wins over the saved one.</summary>
        public static bool SpeedGiven(IReadOnlyList<string> args) => HasAny(args, new[] { "-tmSpeed" });

        public ClientSettings Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new ClientSettings();
                return ClientSettings.FromJson(File.ReadAllText(FilePath, Encoding.UTF8));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return new ClientSettings();
            }
        }

        /// <summary>Writes the settings; throws IOException or UnauthorizedAccessException when it cannot.</summary>
        public void Save(ClientSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            Directory.CreateDirectory(directory);
            var temp = FilePath + TempSuffix;
            File.WriteAllBytes(temp, new UTF8Encoding(false).GetBytes(settings.ToJson()));
            AfterTempFileWritten?.Invoke();
            if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
            else File.Move(temp, FilePath);
        }

        static bool HasAny(IReadOnlyList<string> args, string[] names)
        {
            if (args == null) return false;
            for (var index = 0; index < args.Count; index++)
            {
                if (Array.IndexOf(names, args[index]) >= 0) return true;
            }
            return false;
        }
    }
}
