using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using DustHunters.Core.FiducialTracking;

namespace DustHunters.Core.VacuumTracking
{
    public sealed class FrameTrackerWorker : IVacuumTracker, IDisposable
    {
        readonly IFrameProcessor _processor;
        readonly ConcurrentQueue<TrackerSample> _samples = new ConcurrentQueue<TrackerSample>();
        readonly AutoResetEvent _signal = new AutoResetEvent(false);
        readonly object _gate = new object();
        readonly Thread _thread;
        CameraFrame _free = new CameraFrame();
        CameraFrame _pending;
        CameraFrame _spare = new CameraFrame();
        VacuumProfile _nextProfile;
        volatile bool _running = true;

        public FrameTrackerWorker(TrackingMethod method, IFrameProcessor processor)
        {
            Method = method;
            _processor = processor;
            _thread = new Thread(Run) { IsBackground = true, Name = "VacuumTracking", Priority = ThreadPriority.BelowNormal };
            _thread.Start();
        }

        public TrackingMethod Method { get; }
        public bool IsAvailable => _running && FrameCount > 0;
        public int FrameCount { get; private set; }
        public int DetectionCount { get; private set; }
        public int DroppedFrames { get; private set; }
        public float LastProcessingMilliseconds { get; private set; }
        public Exception LastError { get; private set; }

        public void SetProfile(VacuumProfile profile)
        {
            lock (_gate) _nextProfile = profile;
            while (_samples.TryDequeue(out _)) { }
        }

        public CameraFrame BeginFrame()
        {
            lock (_gate)
            {
                var frame = _free ?? _spare;
                if (frame == null)
                {
                    frame = _pending;
                    _pending = null;
                    DroppedFrames++;
                }
                else if (ReferenceEquals(frame, _free))
                {
                    _free = null;
                }
                else
                {
                    _spare = null;
                }
                return frame;
            }
        }

        public void SubmitFrame(CameraFrame frame)
        {
            lock (_gate)
            {
                if (_pending != null)
                {
                    Recycle(_pending);
                    DroppedFrames++;
                }
                _pending = frame;
            }
            _signal.Set();
        }

        public bool TryDequeue(out TrackerSample sample) => _samples.TryDequeue(out sample);

        void Recycle(CameraFrame frame)
        {
            if (_free == null) _free = frame;
            else _spare = frame;
        }

        void Run()
        {
            var clock = new Stopwatch();
            while (_running)
            {
                _signal.WaitOne(200);
                CameraFrame frame;
                VacuumProfile profile;
                lock (_gate)
                {
                    frame = _pending;
                    _pending = null;
                    profile = _nextProfile;
                    _nextProfile = null;
                }
                if (profile != null) _processor.SetProfile(profile);
                if (frame == null) continue;
                clock.Restart();
                try
                {
                    frame.Decode();
                    if (_processor.Process(frame, out var sample))
                    {
                        _samples.Enqueue(sample);
                        DetectionCount++;
                    }
                }
                catch (Exception error)
                {
                    LastError = error;
                }
                LastProcessingMilliseconds = (float)clock.Elapsed.TotalMilliseconds;
                FrameCount++;
                lock (_gate) Recycle(frame);
            }
        }

        public void Dispose()
        {
            _running = false;
            _signal.Set();
            _thread.Join(500);
            _signal.Dispose();
        }
    }
}
