using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using DustHunters.Core.SaveSystem;
using DustHunters.Core.SpatialMapping;

namespace DustHunters.Core.RoomPersistence
{
    public sealed class SavedRoom
    {
        public RoomModel Model;
        public FloorGrid Grid;
        public Guid AnchorId;
        public bool MissionInProgress;
    }

    public sealed class RoomRepository
    {
        const ushort Version = 1;
        const string Prefix = "room-";

        readonly SaveStore _store;

        public RoomRepository(SaveStore store) => _store = store;

        public void Save(SavedRoom room) => _store.Write(NameOf(room.Model.Id), Version, writer =>
        {
            var model = room.Model;
            writer.Write(model.Id.ToByteArray());
            writer.Write(room.AnchorId.ToByteArray());
            writer.Write(room.MissionInProgress);
            writer.Write(model.Name);
            writer.Write((byte)model.Source);
            writer.Write(model.MappingConfidence);
            WritePolygon(writer, model.Outline);
            writer.Write(model.Zones.Count);
            foreach (var zone in model.Zones)
            {
                writer.Write((byte)zone.Kind);
                writer.Write(zone.Label);
                writer.Write(zone.Height);
                writer.Write(zone.UserDefined);
                WritePolygon(writer, zone.Polygon);
            }
            var grid = room.Grid;
            writer.Write(grid.CellSize);
            writer.Write(grid.OriginX);
            writer.Write(grid.OriginY);
            writer.Write(grid.Width);
            writer.Write(grid.Height);
            foreach (var flag in grid.Flags) writer.Write((byte)flag);
            writer.Write(grid.SweptMask);
            writer.Write(grid.Passes);
            writer.Write(grid.Dust);
            writer.Write(grid.Confidence);
            foreach (var minute in grid.LastCleanedMinute) writer.Write(minute);
        });

        public SavedRoom Load(Guid id)
        {
            SavedRoom result = null;
            _store.TryRead(NameOf(id), (reader, _) => result = Read(reader));
            return result;
        }

        public List<SavedRoom> LoadAll()
        {
            var rooms = new List<SavedRoom>();
            foreach (var name in _store.Names(Prefix))
                _store.TryRead(name, (reader, _) => rooms.Add(Read(reader)));
            return rooms;
        }

        public void Delete(Guid id) => _store.Delete(NameOf(id));

        static string NameOf(Guid id) => Prefix + id.ToString("N");

        static SavedRoom Read(BinaryReader reader)
        {
            var model = new RoomModel { Id = new Guid(reader.ReadBytes(16)) };
            var room = new SavedRoom { Model = model, AnchorId = new Guid(reader.ReadBytes(16)), MissionInProgress = reader.ReadBoolean() };
            model.Name = reader.ReadString();
            model.Source = (RoomSource)reader.ReadByte();
            model.MappingConfidence = reader.ReadSingle();
            model.Outline = ReadPolygon(reader);
            var zones = reader.ReadInt32();
            for (var i = 0; i < zones; i++)
            {
                model.Zones.Add(new Zone
                {
                    Kind = (ZoneKind)reader.ReadByte(),
                    Label = reader.ReadString(),
                    Height = reader.ReadSingle(),
                    UserDefined = reader.ReadBoolean(),
                    Polygon = ReadPolygon(reader)
                });
            }
            var grid = new FloorGrid(reader.ReadSingle(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
            for (var i = 0; i < grid.Count; i++) grid.Flags[i] = (CellFlags)reader.ReadByte();
            ReadInto(reader, grid.SweptMask);
            ReadInto(reader, grid.Passes);
            ReadInto(reader, grid.Dust);
            ReadInto(reader, grid.Confidence);
            for (var i = 0; i < grid.Count; i++) grid.LastCleanedMinute[i] = reader.ReadUInt32();
            grid.Recount();
            room.Grid = grid;
            return room;
        }

        static void ReadInto(BinaryReader reader, byte[] target)
        {
            var data = reader.ReadBytes(target.Length);
            if (data.Length != target.Length) throw new EndOfStreamException();
            Buffer.BlockCopy(data, 0, target, 0, target.Length);
        }

        static void WritePolygon(BinaryWriter writer, List<Vector2> polygon)
        {
            writer.Write(polygon.Count);
            foreach (var point in polygon)
            {
                writer.Write(point.X);
                writer.Write(point.Y);
            }
        }

        static List<Vector2> ReadPolygon(BinaryReader reader)
        {
            var count = reader.ReadInt32();
            var polygon = new List<Vector2>(count);
            for (var i = 0; i < count; i++) polygon.Add(new Vector2(reader.ReadSingle(), reader.ReadSingle()));
            return polygon;
        }
    }
}
