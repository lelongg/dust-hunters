using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using DustHunters.Core.VacuumTracking;

namespace DustHunters.Core.Diagnostics
{
    public sealed class TrackingDiagnostics
    {
        const int Capacity = 5400;

        readonly HeadState[] _states = new HeadState[Capacity];
        readonly float[] _latencies = new float[Capacity];
        int _count;
        int _next;
        Vector2 _measureStart;
        bool _measuring;

        public int Count => _count;
        public float MeasuredDistance { get; private set; }

        public void Record(in HeadState state, double now)
        {
            if (_count > 0 && At(0).Time == state.Time && At(0).Status == state.Status) return;
            _states[_next] = state;
            _latencies[_next] = (float)(now - state.Time);
            _next = (_next + 1) % Capacity;
            _count = Math.Min(_count + 1, Capacity);
            if (_measuring && state.CanClean) MeasuredDistance = Vector2.Distance(_measureStart, state.Pose.Position);
        }

        public void BeginMeasure(in HeadState state)
        {
            _measuring = state.CanClean;
            _measureStart = state.Pose.Position;
            MeasuredDistance = 0f;
        }

        public TrackingSummary Summarize(double windowSeconds)
        {
            var summary = new TrackingSummary();
            if (_count == 0) return summary;
            var newest = At(0).Time;
            var mean = Vector2.Zero;
            var valid = 0;
            var total = 0;
            var latency = 0f;
            var oldest = newest;
            for (var i = 0; i < _count; i++)
            {
                var state = At(i);
                if (newest - state.Time > windowSeconds) break;
                total++;
                oldest = state.Time;
                latency += _latencies[Index(i)];
                if (!state.CanClean) continue;
                valid++;
                mean += state.Pose.Position;
            }
            if (valid > 0) mean /= valid;
            var variance = 0f;
            for (var i = 0; i < total; i++)
            {
                var state = At(i);
                if (state.CanClean) variance += Vector2.DistanceSquared(state.Pose.Position, mean);
            }
            summary.SampleRate = newest > oldest ? (float)((total - 1) / (newest - oldest)) : 0f;
            summary.ValidRatio = (float)valid / total;
            summary.Jitter = valid > 1 ? MathF.Sqrt(variance / valid) : 0f;
            summary.LatencyMilliseconds = latency / total * 1000f;
            return summary;
        }

        public string ToCsv()
        {
            var culture = CultureInfo.InvariantCulture;
            var builder = new StringBuilder("time,x,z,yaw_deg,height,speed,confidence,status,stroke,latency_ms\n");
            for (var i = _count - 1; i >= 0; i--)
            {
                var state = At(i);
                builder.Append(state.Time.ToString("0.000", culture)).Append(',')
                    .Append(state.Pose.Position.X.ToString("0.0000", culture)).Append(',')
                    .Append(state.Pose.Position.Y.ToString("0.0000", culture)).Append(',')
                    .Append((state.Pose.Yaw * Geometry.Angles.Rad2Deg).ToString("0.00", culture)).Append(',')
                    .Append(state.Height.ToString("0.0000", culture)).Append(',')
                    .Append(state.Speed.ToString("0.000", culture)).Append(',')
                    .Append(state.Confidence.ToString("0.00", culture)).Append(',')
                    .Append(state.Status).Append(',')
                    .Append(state.StrokeId).Append(',')
                    .Append((_latencies[Index(i)] * 1000f).ToString("0.0", culture)).Append('\n');
            }
            return builder.ToString();
        }

        int Index(int age) => (_next - 1 - age + Capacity * 2) % Capacity;

        HeadState At(int age) => _states[Index(age)];
    }

    public struct TrackingSummary
    {
        public float SampleRate;
        public float ValidRatio;
        public float Jitter;
        public float LatencyMilliseconds;
    }
}
