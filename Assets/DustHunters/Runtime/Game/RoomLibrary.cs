using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DustHunters.Core.RoomPersistence;
using DustHunters.Core.SpatialMapping;
using UnityEngine;

namespace DustHunters.Runtime.Game
{
    public sealed class RoomLibrary
    {
        readonly RoomRepository _repository;
        readonly XrPlatform _platform;
        Task _saving = Task.CompletedTask;

        public RoomLibrary(RoomRepository repository, XrPlatform platform)
        {
            _repository = repository;
            _platform = platform;
            Rooms = repository.LoadAll();
        }

        public List<SavedRoom> Rooms { get; private set; }

        public async Task<SavedRoom> FindCurrent()
        {
            foreach (var room in Rooms)
                if (await _platform.Localize(room.Model.Source, room.AnchorId))
                    return room;
            return null;
        }

        public SavedRoom Commit(RoomModel model, Guid anchorId)
        {
            var previous = Rooms.Find(room => room.AnchorId == anchorId);
            if (previous != null)
            {
                model.Id = previous.Model.Id;
                model.Name = previous.Model.Name;
            }
            var saved = new SavedRoom { Model = model, AnchorId = anchorId, Grid = FloorGrid.Build(model) };
            if (previous != null)
            {
                saved.Grid.CopyHistoryFrom(previous.Grid);
                Rooms.Remove(previous);
            }
            Rooms.Insert(0, saved);
            SaveNow(saved);
            return saved;
        }

        public void SaveInBackground(SavedRoom room)
        {
            if (!_saving.IsCompleted) return;
            _saving = Task.Run(() => _repository.Save(room));
            _saving.ContinueWith(task => Debug.LogException(task.Exception), TaskContinuationOptions.OnlyOnFaulted);
        }

        public void SaveNow(SavedRoom room)
        {
            Settle();
            try
            {
                _repository.Save(room);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }

        public async Task Delete(SavedRoom room)
        {
            Settle();
            Rooms.Remove(room);
            _repository.Delete(room.Model.Id);
            await _platform.Forget(room.Model.Source, room.AnchorId);
        }

        public async Task Clear()
        {
            foreach (var room in Rooms.ToArray()) await Delete(room);
        }

        void Settle()
        {
            try
            {
                _saving.Wait();
            }
            catch (AggregateException)
            {
            }
        }
    }
}
