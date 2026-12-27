using System;
using System.Collections.Generic;
using System.Linq;
using DustHunters.Core.Localization;
using DustHunters.Core.RoomPersistence;
using DustHunters.Core.SpatialMapping;
using DustHunters.Runtime.UserInterface;
using UnityEngine;
using Num = System.Numerics;

namespace DustHunters.Runtime.Game
{
    public sealed class RoomScreen : GameScreen
    {
        const int MaxListed = 4;
        bool _left;

        public override void Enter() => Refresh(null);

        void Refresh(string message)
        {
            Panel.Clear();
            Panel.Title(T("room.title"));
            Panel.Label(message ?? T("room.body"), 28, message != null ? Theme.Amber : Theme.Text);
            if (Game.ActiveRoom != null)
            {
                Panel.Button(Describe(Game.ActiveRoom), () => Game.Show(new RoomReviewScreen(Game.ActiveRoom.Model, Game.ActiveRoom.AnchorId)));
                Panel.Row(
                    (T("room.reset"), ResetMap, ButtonStyle.Normal),
                    (T("room.delete"), () => Delete(Game.ActiveRoom), ButtonStyle.Danger));
            }
            Panel.Button(T("room.scan"), () => Scan(false), Game.ActiveRoom == null ? ButtonStyle.Primary : ButtonStyle.Normal);
            Panel.Row(
                (T("room.rescan"), () => Scan(true), ButtonStyle.Normal),
                (T("room.manual"), () => Game.Show(new RoomFloorScreen()), ButtonStyle.Normal));
            var others = Game.Library.Rooms.Where(room => room != Game.ActiveRoom).Take(MaxListed).ToList();
            if (others.Count > 0)
            {
                Panel.Label(T("room.saved"), 26, Theme.Muted);
                foreach (var room in others) Panel.Row((Describe(room), () => Open(room), ButtonStyle.Normal), (T("room.delete"), () => Delete(room), ButtonStyle.Danger));
            }
            Panel.Button(T("common.back"), () => Game.Show(new HomeScreen()));
        }

        static string Describe(SavedRoom room) =>
            $"{room.Model.Name}  ·  {room.Grid.AccessibleArea.ToString("0.0", Texts.Culture)} m²";

        void ResetMap()
        {
            var grid = Game.ActiveRoom.Grid;
            Array.Clear(grid.SweptMask, 0, grid.Count);
            Array.Clear(grid.Passes, 0, grid.Count);
            Array.Clear(grid.LastCleanedMinute, 0, grid.Count);
            grid.Recount();
            Game.Library.SaveNow(Game.ActiveRoom);
            Refresh(null);
        }

        async void Open(SavedRoom room)
        {
            Busy();
            try
            {
                if (await Game.Platform.Localize(room.Model.Source, room.AnchorId))
                {
                    Game.ActivateRoom(room);
                    if (!_left) Game.Show(new HomeScreen());
                    return;
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
            if (!_left) Refresh(T("home.not_localized"));
        }

        async void Delete(SavedRoom room)
        {
            Busy();
            if (room == Game.ActiveRoom) Game.DeactivateRoom();
            try
            {
                await Game.Library.Delete(room);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
            if (!_left) Refresh(null);
        }

        async void Scan(bool allowSpaceSetup)
        {
            Busy();
            RoomScan scan;
            try
            {
                scan = await Game.Platform.ScanRoom(allowSpaceSetup);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                scan = new RoomScan(RoomScanStatus.Failed);
            }
            if (_left) return;
            if (scan.Status != RoomScanStatus.Success)
            {
                Refresh(T("room.error." + scan.Status));
                return;
            }
            var previous = Game.Library.Rooms.Find(room => room.AnchorId == scan.AnchorId);
            if (previous != null) scan.Room.MergeUserZones(previous.Model);
            Game.Show(new RoomReviewScreen(scan.Room, scan.AnchorId));
        }

        void Busy()
        {
            Panel.Clear();
            Panel.Title(T("room.title"));
            Panel.Label(T("room.scanning"));
            Panel.Button(T("common.cancel"), () => Game.Show(new HomeScreen()));
        }

        public override void Exit() => _left = true;
    }

    public sealed class RoomFloorScreen : GameScreen
    {
        bool _busy;
        bool _left;

        public override void Enter()
        {
            Game.DeactivateRoom();
            Panel.Title(T("room.title"));
            Panel.Label(T("room.floor"));
            Panel.Button(T("common.cancel"), () => Game.Show(new RoomScreen()));
        }

        public override void Tick()
        {
            if (_busy || !Game.Pointer.WorldPressed) return;
            _busy = true;
            Anchor(Game.Pointer.WorldTip);
        }

        async void Anchor(Vector3 floor)
        {
            var forward = Vector3.ProjectOnPlane(Game.Platform.Head.transform.forward, Vector3.up);
            var rotation = forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward, Vector3.up) : Quaternion.identity;
            Game.Audio.Play("point");
            try
            {
                var id = await Game.Platform.AnchorManualRoom(new Pose(floor, rotation));
                if (!_left) Game.Show(id == Guid.Empty ? (GameScreen)new RoomFloorScreen() : new RoomOutlineScreen(id));
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (!_left) Game.Show(new RoomFloorScreen());
            }
        }

        public override void Exit() => _left = true;
    }

    public abstract class PolygonScreen : GameScreen
    {
        const float CloseDistance = 0.12f;

        readonly List<Num.Vector2> _points = new List<Num.Vector2>();

        protected abstract ZoneKind? Kind { get; }
        protected abstract string Instruction(int count);
        protected abstract void Complete(List<Num.Vector2> points);
        protected abstract void Cancel();
        protected virtual float MinimumArea => 0.04f;

        public override void Enter() => Refresh(null);

        void Refresh(string message)
        {
            Panel.Clear();
            Panel.Title(T("room.title"));
            Panel.Label(message ?? Instruction(_points.Count), 28, message != null ? Theme.Amber : Theme.Text);
            if (_points.Count > 0) Panel.Button(T("common.undo"), Undo);
            if (_points.Count >= 3) Panel.Button(T("common.finish"), Finish, ButtonStyle.Primary);
            Panel.Button(T("common.cancel"), Cancel);
        }

        void Undo()
        {
            _points.RemoveAt(_points.Count - 1);
            Refresh(null);
        }

        void Finish()
        {
            if (Core.Geometry.Polygons.Area(_points) < MinimumArea)
            {
                Refresh(T("room.invalid"));
                return;
            }
            Complete(_points);
        }

        public override void Tick()
        {
            var pointer = Game.Pointer;
            Vector3? cursor = pointer.FloorHovered ? pointer.FloorPoint : (Vector3?)null;
            Game.Room.DrawDraft(_points, cursor, false, Kind);
            if (!pointer.FloorPressed) return;
            var point = pointer.FloorPlanar;
            if (_points.Count >= 3 && Num.Vector2.Distance(point, _points[0]) < CloseDistance)
            {
                Finish();
                return;
            }
            Game.Audio.Play("point", Game.RoomRoot.TransformPoint(pointer.FloorPoint));
            _points.Add(point);
            Refresh(null);
        }

        public override void Exit() => Game.Room.ClearDraft();
    }

    public sealed class RoomOutlineScreen : PolygonScreen
    {
        readonly Guid _anchor;

        public RoomOutlineScreen(Guid anchor) => _anchor = anchor;

        protected override ZoneKind? Kind => null;
        protected override float MinimumArea => 0.3f;
        protected override string Instruction(int count) => T("room.outline", count);

        protected override void Complete(List<Num.Vector2> points)
        {
            var room = new RoomModel { Source = RoomSource.Manual, Outline = points };
            Game.Show(new RoomReviewScreen(room, _anchor));
        }

        protected override void Cancel()
        {
            Game.Platform.Forget(RoomSource.Manual, _anchor);
            Game.Show(new RoomScreen());
        }
    }

    public sealed class ZoneScreen : PolygonScreen
    {
        readonly RoomModel _room;
        readonly Guid _anchor;
        readonly ZoneKind _kind;

        public ZoneScreen(RoomModel room, Guid anchor, ZoneKind kind)
        {
            _room = room;
            _anchor = anchor;
            _kind = kind;
        }

        protected override ZoneKind? Kind => _kind;
        protected override string Instruction(int count) => T("room.zone", count);

        protected override void Complete(List<Num.Vector2> points)
        {
            _room.Zones.Add(new Zone { Kind = _kind, Label = _kind.ToString().ToUpperInvariant(), Polygon = points, UserDefined = true });
            Cancel();
        }

        protected override void Cancel() => Game.Show(new RoomReviewScreen(_room, _anchor));
    }

    public sealed class RoomReviewScreen : GameScreen
    {
        readonly RoomModel _room;
        readonly Guid _anchor;

        public RoomReviewScreen(RoomModel room, Guid anchor)
        {
            _room = room;
            _anchor = anchor;
        }

        public override void Enter()
        {
            Game.Room.Bind(_room);
            Game.Room.SetZonesVisible(true);
            Panel.Title(T("room.title"));
            if (!_room.IsValid)
            {
                Panel.Label(T("room.invalid"), 30, Theme.Amber);
                Panel.Button(T("common.back"), () => Game.Show(new RoomScreen()));
                return;
            }
            var area = FloorGrid.Build(_room).AccessibleArea;
            Panel.Label(T("room.review", area.ToString("0.0", Texts.Culture)), 28);
            Panel.Row(
                (T("room.add_stairs"), () => Add(ZoneKind.Stairs), ButtonStyle.Danger),
                (T("room.add_excluded"), () => Add(ZoneKind.Excluded), ButtonStyle.Normal),
                (T("room.add_rug"), () => Add(ZoneKind.Rug), ButtonStyle.Normal));
            if (_room.Zones.Any(zone => zone.UserDefined)) Panel.Button(T("room.remove_zone"), RemoveLast);
            Panel.Button(T("room.validate"), Save, ButtonStyle.Primary);
            Panel.Button(T("common.cancel"), Cancel);
        }

        void Add(ZoneKind kind) => Game.Show(new ZoneScreen(_room, _anchor, kind));

        void RemoveLast()
        {
            _room.Zones.RemoveAt(_room.Zones.FindLastIndex(zone => zone.UserDefined));
            Game.Show(new RoomReviewScreen(_room, _anchor));
        }

        void Save()
        {
            if (string.IsNullOrEmpty(_room.Name)) _room.Name = T("room.default_name", Game.Library.Rooms.Count + 1);
            Game.ActivateRoom(Game.Library.Commit(_room, _anchor));
            Game.Audio.Play("locked");
            Game.Show(new HomeScreen());
        }

        void Cancel()
        {
            Game.Room.Bind(Game.ActiveRoom?.Model);
            Game.Show(new RoomScreen());
        }
    }
}
