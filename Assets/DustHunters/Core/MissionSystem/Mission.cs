using System;

namespace DustHunters.Core.MissionSystem
{
    public enum MissionMode : byte
    {
        Decontamination = 0,
        Zen = 1
    }

    public sealed class MissionDefinition
    {
        public MissionMode Mode = MissionMode.Decontamination;
        public float CoverageTarget = 0.85f;
        public float SpotTarget = 0.7f;

        public static MissionDefinition Decontamination() => new MissionDefinition();

        public static MissionDefinition Zen() => new MissionDefinition { Mode = MissionMode.Zen, CoverageTarget = 1f, SpotTarget = 0f };
    }

    public sealed class MissionProgress
    {
        public MissionDefinition Definition = MissionDefinition.Decontamination();
        public float Coverage;
        public float CleanedArea;
        public int SpotsCleared;
        public int SpotsTotal;
        public int[] Captures = Array.Empty<int>();
        public double ActiveSeconds;
        public double GentleSeconds;
        public double TrackedSeconds;

        public int SpotsRequired => (int)MathF.Ceiling(SpotsTotal * Definition.SpotTarget);
        public bool CoverageReached => Coverage >= Definition.CoverageTarget;
        public bool SpotsReached => SpotsCleared >= SpotsRequired;
        public bool IsComplete => Definition.Mode != MissionMode.Zen && CoverageReached && SpotsReached;

        public float Completion
        {
            get
            {
                var coverage = Math.Clamp(Coverage / Definition.CoverageTarget, 0f, 1f);
                if (SpotsRequired == 0) return coverage;
                return coverage * 0.75f + Math.Clamp((float)SpotsCleared / SpotsRequired, 0f, 1f) * 0.25f;
            }
        }

        public float Precision => TrackedSeconds < 1.0 ? 0f : (float)(GentleSeconds / TrackedSeconds);

        public int CaptureCount
        {
            get
            {
                var sum = 0;
                foreach (var count in Captures) sum += count;
                return sum;
            }
        }
    }
}
