using System;
using System.IO;
using System.Numerics;
using DustHunters.Core.CreatureSystem;
using DustHunters.Core.Geometry;
using DustHunters.Core.MarkerlessTracking;
using DustHunters.Core.ProgressionSystem;
using DustHunters.Core.VacuumTracking;

namespace DustHunters.Core.SaveSystem
{
    public sealed class GameSettings
    {
        public string Language = "";
        public float EffectsVolume = 0.8f;
        public float MusicVolume = 0.35f;
        public bool ShowDiagnostics;
        public bool ReducedEffects;
        public bool Introduced;
    }

    public sealed class GameRepository
    {
        const ushort Version = 1;

        public readonly SaveStore Store;

        public GameRepository(SaveStore store) => Store = store;

        public void SaveSettings(GameSettings settings) => Store.Write("settings", Version, writer =>
        {
            writer.Write(settings.Language);
            writer.Write(settings.EffectsVolume);
            writer.Write(settings.MusicVolume);
            writer.Write(settings.ShowDiagnostics);
            writer.Write(settings.ReducedEffects);
            writer.Write(settings.Introduced);
        });

        public GameSettings LoadSettings()
        {
            var settings = new GameSettings();
            var loaded = Store.TryRead("settings", (reader, _) =>
            {
                settings.Language = reader.ReadString();
                settings.EffectsVolume = reader.ReadSingle();
                settings.MusicVolume = reader.ReadSingle();
                settings.ShowDiagnostics = reader.ReadBoolean();
                settings.ReducedEffects = reader.ReadBoolean();
                settings.Introduced = reader.ReadBoolean();
            });
            return loaded ? settings : new GameSettings();
        }

        public void SaveVacuum(VacuumProfile profile) => Store.Write("vacuum", Version, writer =>
        {
            writer.Write(profile.Name);
            writer.Write((byte)profile.Method);
            writer.Write(profile.Width);
            writer.Write(profile.Length);
            WritePose(writer, profile.HeadToTracker);
            writer.Write(profile.MarkerId);
            writer.Write(profile.MarkerSize);
            writer.Write(profile.ResidualMeters);
            writer.Write(profile.Calibrated);
            writer.Write(profile.Template != null);
            if (profile.Template != null) WriteTemplate(writer, profile.Template);
        });

        public VacuumProfile LoadVacuum()
        {
            VacuumProfile profile = null;
            Store.TryRead("vacuum", (reader, _) =>
            {
                var loaded = new VacuumProfile
                {
                    Name = reader.ReadString(),
                    Method = (TrackingMethod)reader.ReadByte(),
                    Width = reader.ReadSingle(),
                    Length = reader.ReadSingle()
                };
                loaded.SetHeadToTracker(ReadPose(reader));
                loaded.MarkerId = reader.ReadInt32();
                loaded.MarkerSize = reader.ReadSingle();
                loaded.ResidualMeters = reader.ReadSingle();
                loaded.Calibrated = reader.ReadBoolean();
                if (reader.ReadBoolean()) loaded.Template = ReadTemplate(reader);
                if (loaded.HasPlausibleSize) profile = loaded;
            });
            return profile;
        }

        public void SavePlayer(PlayerProfile player) => Store.Write("player", Version, writer =>
        {
            writer.Write(player.Experience);
            writer.Write(player.LifetimeArea);
            writer.Write(player.LifetimeSeconds);
            writer.Write(player.MissionsCompleted);
            writer.Write(Bestiary.All.Length);
            for (var species = 0; species < Bestiary.All.Length; species++)
            {
                writer.Write(Bestiary.All[species].Id);
                for (var variant = 0; variant < 3; variant++) writer.Write(player.Captures[species, variant]);
            }
            writer.Write(player.Achievements.Count);
            foreach (var achievement in player.Achievements) writer.Write(achievement);
            writer.Write(player.History.Count);
            foreach (var record in player.History)
            {
                writer.Write(record.RoomId.ToByteArray());
                writer.Write(record.Minute);
                writer.Write(record.DurationSeconds);
                writer.Write(record.Coverage);
                writer.Write(record.CleanedArea);
                writer.Write(record.Captures);
                writer.Write(record.Experience);
                writer.Write(record.Completed);
            }
        });

        public PlayerProfile LoadPlayer()
        {
            PlayerProfile result = null;
            Store.TryRead("player", (reader, _) =>
            {
                var player = new PlayerProfile
                {
                    Experience = reader.ReadInt32(),
                    LifetimeArea = reader.ReadSingle(),
                    LifetimeSeconds = reader.ReadDouble(),
                    MissionsCompleted = reader.ReadInt32()
                };
                var species = reader.ReadInt32();
                for (var i = 0; i < species; i++)
                {
                    var index = Bestiary.IndexOf(reader.ReadString());
                    for (var variant = 0; variant < 3; variant++)
                    {
                        var count = reader.ReadInt32();
                        if (index >= 0) player.Captures[index, variant] = count;
                    }
                }
                var achievements = reader.ReadInt32();
                for (var i = 0; i < achievements; i++) player.Achievements.Add(reader.ReadString());
                var records = reader.ReadInt32();
                for (var i = 0; i < records; i++)
                {
                    player.History.Add(new SessionRecord
                    {
                        RoomId = new Guid(reader.ReadBytes(16)),
                        Minute = reader.ReadUInt32(),
                        DurationSeconds = reader.ReadSingle(),
                        Coverage = reader.ReadSingle(),
                        CleanedArea = reader.ReadSingle(),
                        Captures = reader.ReadInt32(),
                        Experience = reader.ReadInt32(),
                        Completed = reader.ReadBoolean()
                    });
                }
                result = player;
            });
            return result ?? new PlayerProfile();
        }

        static void WriteTemplate(BinaryWriter writer, HeadTemplate template)
        {
            writer.Write(template.Width);
            writer.Write(template.Length);
            writer.Write(template.SurfaceHeight);
            writer.Write(template.Trackability);
            writer.Write(template.Values.Length);
            foreach (var value in template.Values) writer.Write((byte)Math.Clamp(value, 0f, 255f));
        }

        static HeadTemplate ReadTemplate(BinaryReader reader)
        {
            var width = reader.ReadSingle();
            var length = reader.ReadSingle();
            var height = reader.ReadSingle();
            var trackability = reader.ReadSingle();
            var values = new float[reader.ReadInt32()];
            for (var i = 0; i < values.Length; i++) values[i] = reader.ReadByte();
            return new HeadTemplate(width, length, height, trackability, values);
        }

        static void WritePose(BinaryWriter writer, Pose3 pose)
        {
            writer.Write(pose.Position.X);
            writer.Write(pose.Position.Y);
            writer.Write(pose.Position.Z);
            writer.Write(pose.Rotation.X);
            writer.Write(pose.Rotation.Y);
            writer.Write(pose.Rotation.Z);
            writer.Write(pose.Rotation.W);
        }

        static Pose3 ReadPose(BinaryReader reader) => new Pose3(
            new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
            new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
    }
}
