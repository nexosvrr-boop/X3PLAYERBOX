using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Resources;
using System.Text;

namespace PlayParaXbox
{
    internal sealed class RunnaLine
    {
        public readonly string Id;
        public readonly string Pose;
        public readonly string Question;
        public readonly string Caption;
        public readonly string Interaction;

        public RunnaLine(string id, string pose, string question, string caption, string interaction)
        {
            Id = id;
            Pose = pose;
            Question = question;
            Caption = caption;
            Interaction = interaction;
        }

        public override string ToString() { return Interaction.Length > 0 ? Interaction : Question; }
    }

    internal static class RunnaAssets
    {
        private static readonly ResourceManager Media = new ResourceManager("PlayParaXbox.Runna", typeof(RunnaAssets).Assembly);

        public static RunnaLine[] ReadLines()
        {
            using (var reader = new StreamReader(Open("roteiro.tsv"), Encoding.UTF8))
                return reader.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(row => row.Split('\t'))
                    .Select(row => new RunnaLine(row[0], row[1], row[2], row[3], row.Length > 5 ? row[5] : "")).ToArray();
        }

        public static Stream Open(string name)
        {
            var data = Media.GetObject(name, CultureInfo.InvariantCulture) as byte[];
            if (data == null)
                throw new FileNotFoundException("O recurso da Runna não está no executável.", name);
            return new MemoryStream(data, false);
        }

        public static int WaveDuration(Stream stream)
        {
            var header = new byte[44];
            int read = stream.Read(header, 0, header.Length);
            stream.Position = 0;
            if (read != header.Length || Encoding.ASCII.GetString(header, 0, 4) != "RIFF"
                || Encoding.ASCII.GetString(header, 8, 8) != "WAVEfmt "
                || Encoding.ASCII.GetString(header, 36, 4) != "data"
                || BitConverter.ToInt16(header, 20) != 1)
                throw new InvalidDataException("Formato de áudio da Runna inválido.");
            int rate = BitConverter.ToInt32(header, 28);
            int length = BitConverter.ToInt32(header, 40);
            if (rate <= 0 || length <= 0 || length > stream.Length - header.Length)
                throw new InvalidDataException("Duração de áudio da Runna inválida.");
            return (int)(1000L * length / rate);
        }
    }
}
