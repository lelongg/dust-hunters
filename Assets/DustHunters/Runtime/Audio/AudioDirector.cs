using System.Collections.Generic;
using UnityEngine;

namespace DustHunters.Runtime.Audio
{
    public sealed class AudioDirector : MonoBehaviour
    {
        const int Voices = 12;

        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> _lastPlayed = new Dictionary<string, float>();
        readonly AudioSource[] _voices = new AudioSource[Voices];
        AudioSource _ambience;
        AudioSource _suction;
        int _next;
        float _suctionTarget;

        public float EffectsVolume { get; set; } = 0.8f;
        public float MusicVolume { get; set; } = 0.35f;
        public bool AmbienceActive { get; set; }

        public static AudioDirector Create()
        {
            var director = new GameObject("Audio").AddComponent<AudioDirector>();
            foreach (var clip in Resources.LoadAll<AudioClip>("Audio")) director._clips[clip.name] = clip;
            for (var i = 0; i < Voices; i++) director._voices[i] = director.CreateSource("Voice " + i, false);
            director._ambience = director.CreateSource("Ambience", true, "ambience");
            director._suction = director.CreateSource("Suction", true, "suction");
            return director;
        }

        AudioSource CreateSource(string name, bool loop, string clip = null)
        {
            var host = new GameObject(name);
            host.transform.SetParent(transform, false);
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 0.5f;
            source.maxDistance = 8f;
            if (clip == null || !_clips.TryGetValue(clip, out var asset)) return source;
            source.clip = asset;
            source.volume = 0f;
            source.Play();
            return source;
        }

        public void Play(string name, Vector3? position = null, float volume = 1f, float pitch = 1f, float minInterval = 0.04f)
        {
            if (!_clips.TryGetValue(name, out var clip)) return;
            if (_lastPlayed.TryGetValue(name, out var last) && Time.unscaledTime - last < minInterval) return;
            _lastPlayed[name] = Time.unscaledTime;
            var voice = _voices[_next];
            _next = (_next + 1) % Voices;
            voice.Stop();
            voice.clip = clip;
            voice.volume = volume * EffectsVolume;
            voice.pitch = pitch;
            voice.spatialBlend = position.HasValue ? 1f : 0f;
            if (position.HasValue) voice.transform.position = position.Value;
            voice.Play();
        }

        public void SetSuction(bool active, Vector3 position, float speed)
        {
            _suctionTarget = active ? Mathf.Clamp01(0.12f + speed * 0.35f) : 0f;
            _suction.transform.position = position;
            _suction.spatialBlend = 1f;
            _suction.pitch = Mathf.Lerp(_suction.pitch, 0.9f + Mathf.Clamp01(speed) * 0.25f, Time.deltaTime * 6f);
        }

        void Update()
        {
            var step = Time.unscaledDeltaTime * 2.5f;
            _suction.volume = Mathf.MoveTowards(_suction.volume, _suctionTarget * EffectsVolume, step);
            _ambience.volume = Mathf.MoveTowards(_ambience.volume, AmbienceActive ? MusicVolume * 0.6f : 0f, step * 0.2f);
        }
    }
}
