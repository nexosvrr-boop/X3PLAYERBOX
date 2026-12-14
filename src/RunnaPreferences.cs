using System;
using System.Collections.Generic;
using System.IO;

namespace PlayParaXbox
{
    internal sealed class RunnaPreferences
    {
        public const string FileName = "runna-preferencias.txt";
        private readonly string path;
        public bool Sound = true;
        public bool Welcome = true;
        public bool Interactions = true;

        public RunnaPreferences(string folder)
        {
            path = Path.Combine(folder, FileName);
            try
            {
                using (var stream = File.OpenRead(path))
                {
                    if (stream.Length > 256) throw new InvalidDataException();
                    using (var reader = new StreamReader(stream))
                    {
                        Sound = ReadFlag(reader);
                        Welcome = ReadFlag(reader);
                        Interactions = ReadFlag(reader);
                    }
                }
            }
            catch (FileNotFoundException) { }
            catch (InvalidDataException) { Silence(); }
            catch (IOException) { Silence(); }
            catch (UnauthorizedAccessException) { Silence(); }
        }

        private static bool ReadFlag(TextReader reader)
        {
            string flag = reader.ReadLine();
            if (flag != "1" && flag != "0") throw new InvalidDataException();
            return flag == "1";
        }

        private void Silence()
        {
            Sound = Welcome = Interactions = false;
        }

        public bool Save()
        {
            try
            {
                string[] flags = { Sound ? "1" : "0", Welcome ? "1" : "0", Interactions ? "1" : "0" };
                BackupStore.WriteFile(path, temp => File.WriteAllLines(temp, flags));
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }

    // A fala automática é descartável. Não acumulamos avisos para depois de uma partida.
    internal sealed class RunnaCues
    {
        private readonly Dictionary<string, long> repeated = new Dictionary<string, long>();
        private long availableAt;
        private string pending;
        private long queuedAt;

        public static string Greeting(int hour, bool alternate)
        {
            string period = hour >= 5 && hour < 12 ? "manha" : hour >= 12 && hour < 18 ? "tarde" : "noite";
            return period + (alternate ? "2" : "1");
        }

        public void Queue(string id, long now)
        {
            long next;
            if (String.IsNullOrEmpty(id) || now < availableAt || repeated.TryGetValue(id, out next) && now < next)
                return;
            pending = id;
            queuedAt = now;
        }

        public string Take(long now, bool canShow)
        {
            string id = pending;
            pending = null;
            if (!canShow || id == null || now - queuedAt > 1500) return null;
            repeated[id] = now + 30000;
            availableAt = now + 6000;
            return id;
        }
    }
}
