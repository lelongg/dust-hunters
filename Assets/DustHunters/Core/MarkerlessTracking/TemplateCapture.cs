using DustHunters.Core.FiducialTracking;
using DustHunters.Core.VacuumTracking;

namespace DustHunters.Core.MarkerlessTracking
{
    public sealed class TemplateCapture : IFrameProcessor
    {
        readonly HeadTemplateBuilder _builder;
        volatile HeadTemplate _result;
        volatile int _frames;

        public TemplateCapture(HeadTemplateBuilder builder) => _builder = builder;

        public HeadTemplate Result => _result;
        public float Progress => (float)_frames / HeadTemplateBuilder.RequiredFrames;

        public void SetProfile(VacuumProfile profile)
        {
        }

        public bool Process(CameraFrame frame, out TrackerSample sample)
        {
            sample = default;
            if (_result != null || !_builder.Add(frame)) return false;
            _frames = _builder.FrameCount;
            if (_builder.IsReady) _result = _builder.Build();
            return false;
        }
    }
}
