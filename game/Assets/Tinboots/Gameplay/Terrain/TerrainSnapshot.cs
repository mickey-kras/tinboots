using System;
using System.IO;
using UnityEngine;

namespace Tinboots.Gameplay.Terrain
{
    /// <summary>Run-length encoded copy of a whole terrain grid, sent to players who join.</summary>
    public static class TerrainSnapshot
    {
        const int Magic = 0x54424D50; // "TBMP"
        const int Version = 2;

        public static byte[] Encode(TerrainGrid grid, uint seq)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(Magic);
            writer.Write(Version);
            writer.Write(grid.Width);
            writer.Write(grid.Height);
            writer.Write(grid.Origin.x);
            writer.Write(grid.Origin.y);
            writer.Write(seq);
            WriteRuns(writer, grid.Material);
            WriteRuns(writer, grid.Hp);
            WriteRuns(writer, grid.Mark);
            WriteRuns(writer, grid.Back);
            writer.Flush();
            return stream.ToArray();
        }

        public static TerrainGrid Decode(byte[] data, out uint seq)
        {
            using var stream = new MemoryStream(data);
            using var reader = new BinaryReader(stream);
            if (reader.ReadInt32() != Magic || reader.ReadInt32() != Version)
                throw new InvalidDataException("Not a Tinboots terrain snapshot.");
            int width = reader.ReadInt32();
            int height = reader.ReadInt32();
            var grid = new TerrainGrid(width, height)
            {
                Origin = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
            };
            seq = reader.ReadUInt32();
            ReadRuns(reader, grid.Material);
            ReadRuns(reader, grid.Hp);
            ReadRuns(reader, grid.Mark);
            ReadRuns(reader, grid.Back);
            grid.MarkAllDirty();
            return grid;
        }

        static void WriteRuns(BinaryWriter writer, byte[] values)
        {
            int i = 0;
            while (i < values.Length)
            {
                byte value = values[i];
                int run = 1;
                while (i + run < values.Length && values[i + run] == value)
                    run++;
                writer.Write(value);
                WriteVarInt(writer, run);
                i += run;
            }
        }

        static void ReadRuns(BinaryReader reader, byte[] values)
        {
            int i = 0;
            while (i < values.Length)
            {
                byte value = reader.ReadByte();
                int run = ReadVarInt(reader);
                if (run <= 0 || i + run > values.Length)
                    throw new InvalidDataException("Corrupt terrain snapshot.");
                Array.Fill(values, value, i, run);
                i += run;
            }
        }

        static void WriteVarInt(BinaryWriter writer, int value)
        {
            uint v = (uint)value;
            while (v >= 0x80)
            {
                writer.Write((byte)(v | 0x80));
                v >>= 7;
            }
            writer.Write((byte)v);
        }

        static int ReadVarInt(BinaryReader reader)
        {
            int result = 0;
            int shift = 0;
            while (true)
            {
                byte b = reader.ReadByte();
                result |= (b & 0x7F) << shift;
                if ((b & 0x80) == 0)
                    return result;
                shift += 7;
                if (shift > 28)
                    throw new InvalidDataException("Corrupt terrain snapshot.");
            }
        }
    }
}
