using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using DustHunters.Core.FiducialTracking;
using DustHunters.Core.Geometry;
using DustHunters.Core.MarkerlessTracking;
using DustHunters.Core.Simulation;
using DustHunters.Core.VacuumTracking;

var scenarios = new (string Name, Action<SyntheticScene> Setup, float Speed, int Blur)[]
{
    ("Parquet clair", _ => { }, 0.6f, 1),
    ("Parquet sombre", s => s.Floor = FloorStyle.DarkParquet, 0.6f, 1),
    ("Carrelage blanc", s => s.Floor = FloorStyle.WhiteTiles, 0.6f, 1),
    ("Tapis à motifs", s => s.Floor = FloorStyle.PatternedRug, 0.6f, 1),
    ("Sol brillant", s => s.Gloss = 1f, 0.6f, 1),
    ("Pénombre", s => { s.LightGain = 0.35f; s.NoiseSigma = 5f; }, 0.6f, 1),
    ("Mouvement rapide", _ => { }, 1.4f, 5),
    ("Occultation 25 %", s => s.Occlusion = 0.25f, 0.6f, 1),
    ("Tête noire unie", s => s.HeadDetails = false, 0.6f, 1),
    ("Tête noire unie, sol sombre", s => { s.HeadDetails = false; s.Floor = FloorStyle.DarkParquet; s.HeadBrightness = 45f; }, 0.6f, 1)
};
var frames = args.Length > 0 ? int.Parse(args[0]) : 60;
Console.WriteLine("| Scénario | Méthode | Suivi | Erreur médiane | Erreur p95 | Angle p95 | Hauteur p95 | Écarts > 5 cm | Calcul |");
Console.WriteLine("|---|---|---|---|---|---|---|---|---|");
var filter = args.Length > 1 ? args[1] : "";
foreach (var scenario in scenarios.Where(s => s.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)))
    foreach (var marker in args.Length > 2 ? new[] { args[2] == "marqueur" } : new[] { true, false })
        Run(scenario.Name, scenario.Setup, scenario.Speed, scenario.Blur, marker);

void Run(string name, Action<SyntheticScene> setup, float speed, int blur, bool marker)
{
    const float rate = 30f;
    var scene = new SyntheticScene { ShowMarker = marker, MarkerOffset = new Vector2(0.085f, 0f) };
    var occlusion = new SyntheticScene();
    setup(scene);
    setup(occlusion);
    scene.Occlusion = 0f;
    var frame = new CameraFrame { HasSpace = true };
    var profile = VacuumProfile.Uncalibrated(marker ? TrackingMethod.Marker : TrackingMethod.Markerless);
    profile.SetHeadToTracker(new Pose3(new Vector3(marker ? 0.085f : 0f, scene.HeadHeight, 0f), Quaternion.Identity));
    var rest = new PlanarPose(new Vector2(0.1f, 1.0f), 0.1f);
    var trackability = 1f;
    if (!marker)
    {
        var builder = new HeadTemplateBuilder(rest, scene.HeadWidth, scene.HeadLength, scene.HeadHeight);
        for (var i = 0; i < HeadTemplateBuilder.RequiredFrames; i++)
        {
            frame.Time = i / rate;
            frame.CameraPose = Camera(i / rate);
            scene.Render(frame, 1280, 960, rest, 0f);
            builder.Add(frame);
        }
        profile.Template = builder.Build();
        trackability = profile.Template.Trackability;
    }
    scene.Occlusion = occlusion.Occlusion;
    IFrameProcessor processor = marker ? new MarkerFrameProcessor() : new MarkerlessFrameProcessor();
    processor.SetProfile(profile);
    var estimator = new HeadPoseEstimator(profile);
    var errors = new List<float>();
    var yawErrors = new List<float>();
    var heights = new List<float>();
    var clock = new Stopwatch();
    var gross = 0;
    for (var i = 0; i < frames; i++)
    {
        var time = 10f + i / rate;
        var truth = Path(i / rate, speed);
        frame.Time = time;
        frame.CameraPose = Camera(time);
        if (blur > 1) scene.Render(frame, 1280, 960, Path((i - 0.3f) / rate, speed), Path((i + 0.3f) / rate, speed), 0f, blur);
        else scene.Render(frame, 1280, 960, truth, 0f);
        clock.Start();
        var found = processor.Process(frame, out var sample);
        clock.Stop();
        if (!found && Environment.GetEnvironmentVariable("TRACE") != null && processor is MarkerlessFrameProcessor lost)
        {
            var probe = new MarkerlessFrameProcessor();
            probe.SetProfile(profile);
            probe.SeedPose(truth, frame.Time - 0.03, 0);
            var ok = probe.Process(frame, out var seeded);
            Console.WriteLine($"{i} lost score {lost.LastScore:0.00} distinct {lost.LastDistinctness:0.00} | seeded {ok} {probe.LastScore:0.00} {probe.LastDistinctness:0.00}");
        }
        if (!found) continue;
        var state = estimator.Submit(sample);
        if (Environment.GetEnvironmentVariable("TRACE") != null && processor is MarkerlessFrameProcessor trace)
            Console.WriteLine($"{i} score {trace.LastScore:0.00} distinct {trace.LastDistinctness:0.00} conf {sample.Confidence:0.00} pos {Vector2.Distance(state.Pose.Position, truth.Position) * 100f:0.0} yaw {Angles.Delta(state.Pose.Yaw, truth.Yaw) * Angles.Rad2Deg:0.0} {state.Status}");
        if (!state.CanClean) continue;
        var error = Vector2.Distance(state.Pose.Position, truth.Position) * 100f;
        if (error > 5f) gross++;
        errors.Add(error);
        yawErrors.Add(MathF.Abs(Angles.Delta(state.Pose.Yaw, truth.Yaw)) * Angles.Rad2Deg);
        heights.Add(MathF.Abs(state.Height) * 100f);
    }
    var method = marker ? "marqueur" : $"sans marqueur ({trackability:0.00})";
    Console.WriteLine($"| {name} | {method} | {100f * errors.Count / frames:0} % | {Percentile(errors, 0.5f):0.0} cm | {Percentile(errors, 0.95f):0.0} cm | {Percentile(yawErrors, 0.95f):0.0}° | {Percentile(heights, 0.95f):0.0} cm | {gross} | {clock.Elapsed.TotalMilliseconds / frames:0} ms |");
}

static float Percentile(List<float> values, float p)
{
    if (values.Count == 0) return float.NaN;
    values.Sort();
    return values[(int)((values.Count - 1) * p)];
}

static PlanarPose Path(float t, float speed)
{
    var stroke = MathF.Sin(t * speed / 0.35f) * 0.35f;
    return new PlanarPose(new Vector2(0.1f + 0.12f * MathF.Sin(t * 0.9f), 1.0f + stroke), 0.1f + 0.35f * MathF.Sin(t * 1.3f));
}

static Pose3 Camera(float t)
{
    var eye = new Vector3(0.04f * MathF.Sin(t * 1.7f), 1.62f + 0.02f * MathF.Sin(t * 3.1f), 0.03f * MathF.Cos(t * 1.1f));
    return SyntheticScene.LookAt(eye, new Vector3(0.1f + 0.1f * MathF.Sin(t * 2.3f), 0f, 1.0f + 0.1f * MathF.Cos(t * 1.9f)));
}
