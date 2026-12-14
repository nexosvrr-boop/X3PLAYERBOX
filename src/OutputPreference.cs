using System;
using System.IO;

namespace PlayParaXbox
{
    internal enum OutputMode
    {
        Xbox360,
        ParsecXbox360,
        SteamXbox360,
        DualShock4Ten,
        Direct,
        XboxOne,
        XboxSeries
    }

    internal sealed class OutputPreference
    {
        private readonly string path;

        public OutputPreference(string path)
        {
            this.path = path;
        }

        public OutputMode Load()
        {
            bool activateOnOpen;
            return Load(out activateOnOpen);
        }

        public OutputMode Load(out bool activateOnOpen)
        {
            bool hideDuplicates;
            return Load(out activateOnOpen, out hideDuplicates);
        }

        public OutputMode Load(out bool activateOnOpen, out bool hideDuplicates)
        {
            activateOnOpen = false;
            hideDuplicates = false;
            try
            {
                string[] lines = File.ReadAllLines(path);
                string saved = lines.Length == 0 ? "" : lines[0].Trim();
                for (int i = 1; i < lines.Length; i++)
                {
                    activateOnOpen |= lines[i].Trim() == "AtivarAoAbrir";
                    hideDuplicates |= lines[i].Trim() == "EvitarDuplicados";
                }
                // As opções antigas misturavam o programa de acesso remoto com o tipo de saída.
                if (saved == "DualShock4")
                    return OutputMode.ParsecXbox360;
                if (saved == "SteamRemotePlay")
                    return OutputMode.SteamXbox360;
                OutputMode mode;
                if (Enum.TryParse(saved, out mode) && Enum.IsDefined(typeof(OutputMode), mode))
                    return mode;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return OutputMode.Xbox360;
        }

        public void Save(OutputMode mode, bool activateOnOpen = false, bool hideDuplicates = false)
        {
            string temporary = path + ".tmp";
            try
            {
                string value = mode.ToString();
                if (activateOnOpen)
                    value += Environment.NewLine + "AtivarAoAbrir";
                if (hideDuplicates)
                    value += Environment.NewLine + "EvitarDuplicados";
                File.WriteAllText(temporary, value);
                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
    }
}
