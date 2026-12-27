using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace DustHunters.Core.SaveSystem
{
    public sealed class SaveStore
    {
        const uint Magic = 0x53484455;
        const string Extension = ".dhs";

        readonly string _root;

        public SaveStore(string root) => _root = root;

        public string Root => _root;

        public void Write(string name, ushort version, Action<BinaryWriter> body)
        {
            Directory.CreateDirectory(_root);
            byte[] payload;
            using (var buffer = new MemoryStream())
            {
                using (var deflate = new DeflateStream(buffer, CompressionLevel.Fastest, true))
                using (var writer = new BinaryWriter(deflate))
                    body(writer);
                payload = buffer.ToArray();
            }
            var path = PathOf(name);
            var temporary = path + ".tmp";
            using (var file = new FileStream(temporary, FileMode.Create, FileAccess.Write))
            using (var writer = new BinaryWriter(file))
            {
                writer.Write(Magic);
                writer.Write(version);
                writer.Write(payload.Length);
                writer.Write(Crc32.Compute(payload));
                writer.Write(payload);
                writer.Flush();
                file.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
            else File.Move(temporary, path);
        }

        public bool TryRead(string name, Action<BinaryReader, ushort> body)
        {
            var path = PathOf(name);
            return TryReadFile(path, body) || TryReadFile(path + ".bak", body);
        }

        public IEnumerable<string> Names(string prefix)
        {
            if (!Directory.Exists(_root)) yield break;
            foreach (var file in Directory.GetFiles(_root, prefix + "*" + Extension))
                yield return Path.GetFileNameWithoutExtension(file);
        }

        public void Delete(string name)
        {
            var path = PathOf(name);
            foreach (var file in new[] { path, path + ".bak", path + ".tmp" })
                if (File.Exists(file))
                    File.Delete(file);
        }

        public void DeleteEverything()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        string PathOf(string name) => Path.Combine(_root, name + Extension);

        static bool TryReadFile(string path, Action<BinaryReader, ushort> body)
        {
            if (!File.Exists(path)) return false;
            try
            {
                byte[] payload;
                ushort version;
                using (var reader = new BinaryReader(File.OpenRead(path)))
                {
                    if (reader.ReadUInt32() != Magic) return false;
                    version = reader.ReadUInt16();
                    var length = reader.ReadInt32();
                    var checksum = reader.ReadUInt32();
                    payload = reader.ReadBytes(length);
                    if (payload.Length != length || Crc32.Compute(payload) != checksum) return false;
                }
                using (var deflate = new DeflateStream(new MemoryStream(payload), CompressionMode.Decompress))
                using (var reader = new BinaryReader(deflate))
                    body(reader, version);
                return true;
            }
            catch (Exception error) when (error is IOException || error is InvalidDataException || error is ArgumentException)
            {
                return false;
            }
        }
    }

    public static class Crc32
    {
        static readonly uint[] Table = BuildTable();

        public static uint Compute(byte[] data)
        {
            var crc = 0xFFFFFFFFu;
            foreach (var value in data) crc = Table[(crc ^ value) & 0xFF] ^ crc >> 8;
            return ~crc;
        }

        static uint[] BuildTable()
        {
            var table = new uint[256];
            for (var i = 0u; i < 256; i++)
            {
                var value = i;
                for (var bit = 0; bit < 8; bit++) value = (value & 1) != 0 ? 0xEDB88320u ^ value >> 1 : value >> 1;
                table[i] = value;
            }
            return table;
        }
    }
}
