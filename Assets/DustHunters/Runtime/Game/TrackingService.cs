using System;
using System.Collections.Generic;
using DustHunters.Core.ControllerTracking;
using DustHunters.Core.FiducialTracking;
using DustHunters.Core.Geometry;
using DustHunters.Core.MarkerlessTracking;
using DustHunters.Core.VacuumTracking;
using UnityEngine;

namespace DustHunters.Runtime.Game
{
    public sealed class TrackingService : IDisposable
    {
        readonly XrPlatform _platform;
        FrameTrackerWorker _worker;
        FrameTrackerWorker _captureWorker;
        MarkerlessFrameProcessor _markerless;

        public TrackingService(XrPlatform platform) => _platform = platform;

        public IVacuumTracker Tracker { get; private set; }
        public TemplateCapture Capture { get; private set; }
        public float ProcessingMilliseconds => _worker?.LastProcessingMilliseconds ?? 0f;
        public string LastError => _worker?.LastError?.Message ?? _captureWorker?.LastError?.Message ?? _platform.CameraError;
        public bool NeedsAlignment => _markerless != null;

        public void Use(VacuumProfile profile)
        {
            Stop();
            switch (profile.Method)
            {
                case TrackingMethod.Marker:
                    Start(TrackingMethod.Marker, new MarkerFrameProcessor());
                    break;
                case TrackingMethod.Markerless:
                    _markerless = new MarkerlessFrameProcessor();
                    Start(TrackingMethod.Markerless, _markerless);
                    break;
                case TrackingMethod.Controller:
                    var controller = new ControllerTracker();
                    _platform.ControllerHand = profile.MarkerId;
                    _platform.ControllerSink = controller;
                    Tracker = controller;
                    break;
                case TrackingMethod.Simulated:
                    Tracker = _platform.SimulatedTracker;
                    break;
            }
            Tracker?.SetProfile(profile);
        }

        void Start(TrackingMethod method, IFrameProcessor processor)
        {
            _worker = new FrameTrackerWorker(method, processor);
            _platform.CameraSink = _worker;
            Tracker = _worker;
        }

        public void BeginCapture(PlanarPose head, float width, float length, float height)
        {
            Stop();
            Capture = new TemplateCapture(new HeadTemplateBuilder(head, width, length, height));
            _captureWorker = new FrameTrackerWorker(TrackingMethod.Markerless, Capture);
            _platform.CameraSink = _captureWorker;
        }

        public void Seed(PlanarPose pose) => _markerless?.RequestSeed(pose);

        public void Drain(List<Pose3> poses)
        {
            while (Tracker != null && Tracker.TryDequeue(out var sample)) poses.Add(sample.Pose);
        }

        public void Stop()
        {
            _platform.CameraSink = null;
            _platform.ControllerSink = null;
            _worker?.Dispose();
            _captureWorker?.Dispose();
            _worker = null;
            _captureWorker = null;
            _markerless = null;
            Capture = null;
            Tracker = null;
        }

        public void Dispose() => Stop();
    }
}
