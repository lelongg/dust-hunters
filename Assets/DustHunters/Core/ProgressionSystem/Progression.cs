using System;
using System.Collections.Generic;
using DustHunters.Core.ContaminationSystem;
using DustHunters.Core.CreatureSystem;
using DustHunters.Core.MissionSystem;

namespace DustHunters.Core.ProgressionSystem
{
    public sealed class SessionRecord
    {
        public Guid RoomId;
        public uint Minute;
        public float DurationSeconds;
        public float Coverage;
        public float CleanedArea;
        public int Captures;
        public int Experience;
        public bool Completed;
    }

    public sealed class MissionReward
    {
        public int CoverageExperience;
        public int DecontaminationExperience;
        public int CaptureExperience;
        public int PrecisionExperience;
        public int CompletionExperience;
        public int LevelBefore;
        public int LevelAfter;
        public readonly List<string> NewSpecies = new List<string>();
        public readonly List<string> NewAchievements = new List<string>();

        public int Total => CoverageExperience + DecontaminationExperience + CaptureExperience + PrecisionExperience + CompletionExperience;
    }

    public sealed class PlayerProfile
    {
        public const int MaxHistory = 500;

        public static readonly string[] AchievementIds =
            { "first_mission", "ten_missions", "hundred_square_meters", "meticulous", "full_bestiary" };

        public int Experience;
        public float LifetimeArea;
        public double LifetimeSeconds;
        public int MissionsCompleted;
        public readonly int[,] Captures = new int[Bestiary.All.Length, 3];
        public readonly HashSet<string> Achievements = new HashSet<string>();
        public readonly List<SessionRecord> History = new List<SessionRecord>();

        public int Level => LevelFor(Experience);
        public int LevelStart => ExperienceFor(Level);
        public int NextLevel => ExperienceFor(Level + 1);

        public static int ExperienceFor(int level) => 50 * (level - 1) * level;

        public static int LevelFor(int experience)
        {
            var level = 1;
            while (ExperienceFor(level + 1) <= experience) level++;
            return level;
        }

        public int CapturesOf(int species)
        {
            var sum = 0;
            for (var variant = 0; variant < Captures.GetLength(1); variant++) sum += Captures[species, variant];
            return sum;
        }

        public MissionReward Apply(MissionProgress progress, IReadOnlyList<ContaminationSpot> spots,
            IReadOnlyList<Creature> creatures, Guid roomId, uint minute)
        {
            var reward = new MissionReward { LevelBefore = Level };
            reward.CoverageExperience = (int)MathF.Round(progress.CleanedArea * 10f);
            foreach (var spot in spots)
                if (!spot.Active)
                    reward.DecontaminationExperience += spot.Spec.Experience;
            foreach (var creature in creatures)
            {
                if (creature.State != CreatureState.Captured) continue;
                var index = Bestiary.IndexOf(creature.Species.Id);
                if (CapturesOf(index) == 0) reward.NewSpecies.Add(creature.Species.Id);
                Captures[index, creature.Variant]++;
                reward.CaptureExperience += creature.Species.Experience;
            }
            reward.PrecisionExperience = (int)MathF.Round(reward.CoverageExperience * progress.Precision * 0.3f);
            if (progress.IsComplete) reward.CompletionExperience = 50;

            Experience += reward.Total;
            LifetimeArea += progress.CleanedArea;
            LifetimeSeconds += progress.ActiveSeconds;
            if (progress.IsComplete) MissionsCompleted++;
            Unlock(reward, "first_mission", MissionsCompleted >= 1);
            Unlock(reward, "ten_missions", MissionsCompleted >= 10);
            Unlock(reward, "hundred_square_meters", LifetimeArea >= 100f);
            Unlock(reward, "meticulous", progress.Coverage >= 0.97f);
            Unlock(reward, "full_bestiary", CapturesOf(0) > 0 && CapturesOf(1) > 0 && CapturesOf(2) > 0);
            reward.LevelAfter = Level;

            History.Add(new SessionRecord
            {
                RoomId = roomId,
                Minute = minute,
                DurationSeconds = (float)progress.ActiveSeconds,
                Coverage = progress.Coverage,
                CleanedArea = progress.CleanedArea,
                Captures = progress.CaptureCount,
                Experience = reward.Total,
                Completed = progress.IsComplete
            });
            if (History.Count > MaxHistory) History.RemoveAt(0);
            return reward;
        }

        void Unlock(MissionReward reward, string id, bool condition)
        {
            if (condition && Achievements.Add(id)) reward.NewAchievements.Add(id);
        }
    }
}
