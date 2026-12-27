using System;
using DustHunters.Core.MissionSystem;
using DustHunters.Core.Localization;
using DustHunters.Core.SafetyManager;
using DustHunters.Core.Session;
using DustHunters.Runtime.Game;
using DustHunters.Runtime.Rendering;
using UnityEngine;
using UnityEngine.UI;

namespace DustHunters.Runtime.UserInterface
{
    public sealed class Hud
    {
        const float RefreshInterval = 0.2f;
        const float FollowAngle = 38f;

        readonly GameRoot _game;
        readonly Panel _panel;
        readonly CoverageMap _map;
        readonly Image _ring;
        readonly Text _coverage;
        readonly Text _status;
        readonly Text _counts;
        readonly Text _notice;
        readonly Text _diagnostics;
        float _nextRefresh;
        float _yaw;
        float _targetYaw;

        public Hud(GameRoot game, Action pause, Action inspect, Action finish)
        {
            _game = game;
            _map = new CoverageMap(game.ActiveRoom.Grid);
            _panel = game.CreatePanel("HUD", 470f);
            _status = _panel.Label("", 30, Theme.Cyan, TextAnchor.MiddleCenter, Theme.TitleFont);
            var gauge = _panel.Gauge(210f);
            _ring = gauge.Ring;
            _coverage = gauge.Value;
            _counts = _panel.Label("", 27, null, TextAnchor.MiddleCenter, null, 3);
            var picture = _panel.Picture(_map.Texture, 170f);
            var width = Mathf.Min(picture.rectTransform.sizeDelta.x, 170f * _map.Aspect);
            picture.rectTransform.sizeDelta = new Vector2(width, width / _map.Aspect);
            picture.rectTransform.anchoredPosition = new Vector2((470f - width) * 0.5f, picture.rectTransform.anchoredPosition.y);
            _notice = _panel.Label("", 27, Theme.Amber, TextAnchor.MiddleCenter, Theme.TitleFont, 2);
            _panel.Row((Texts.Get("hud.pause"), pause, ButtonStyle.Normal), (Texts.Get("hud.finish"), finish, ButtonStyle.Primary));
            _panel.Button(Texts.Get("hud.inspect"), inspect);
            if (game.Settings.ShowDiagnostics) _diagnostics = _panel.Label("", 21, Theme.Muted, TextAnchor.UpperLeft, null, 8);
            _yaw = _targetYaw = HeadYaw();
        }

        public void SetVisible(bool visible)
        {
            if (visible && !_panel.gameObject.activeSelf) _yaw = _targetYaw = HeadYaw();
            _panel.gameObject.SetActive(visible);
        }

        float HeadYaw() => _game.Platform.Head.transform.eulerAngles.y;

        public void Tick(GameSession session)
        {
            Follow();
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            var progress = session.Progress;
            var head = session.Head;
            _map.Refresh(head.CanClean ? head.Pose : (Core.Geometry.PlanarPose?)null);
            _ring.fillAmount = progress.Coverage;
            _ring.color = progress.CoverageReached ? Theme.Green : Theme.Cyan;
            _coverage.text = (int)(progress.Coverage * 100f) + " %";
            _status.text = Texts.Get("status." + head.Status);
            _status.color = VacuumView.ColorOf(head.Status);
            var goal = progress.Definition.Mode == MissionMode.Zen
                ? Texts.Get("hud.coverage")
                : Texts.Get("hud.goal", (int)(progress.Definition.CoverageTarget * 100f));
            _counts.text = $"{goal}\n{Texts.Get("hud.spots")}  {progress.SpotsCleared} / {progress.SpotsTotal}\n{Texts.Get("hud.creatures")}  {progress.CaptureCount}";
            var warning = session.Safety.Warning;
            _notice.color = warning == SafetyWarning.None ? Theme.Green : warning == SafetyWarning.HazardAhead ? Theme.Coral : Theme.Amber;
            _notice.text = warning != SafetyWarning.None ? Texts.Get("warning." + warning) : progress.IsComplete ? Texts.Get("hud.complete") : "";
            if (_diagnostics) _diagnostics.text = DiagnosticsText.Compose(_game);
        }

        void Follow()
        {
            var head = _game.Platform.Head.transform;
            if (Mathf.Abs(Mathf.DeltaAngle(_targetYaw, HeadYaw())) > FollowAngle) _targetYaw = HeadYaw();
            _yaw = Mathf.LerpAngle(_yaw, _targetYaw, 1f - Mathf.Exp(-3f * Time.deltaTime));
            var position = head.position + Quaternion.Euler(0f, _yaw + 27f, 0f) * new Vector3(0f, -0.3f, 0.95f);
            _panel.transform.SetPositionAndRotation(position, Quaternion.LookRotation(position - head.position));
        }

        public void Dispose()
        {
            _game.Pointer.Remove(_panel);
            UnityEngine.Object.Destroy(_panel.gameObject);
            _map.Dispose();
        }
    }
}
