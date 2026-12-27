using System;
using DustHunters.Core.CreatureSystem;
using DustHunters.Core.Localization;
using DustHunters.Core.MissionSystem;
using DustHunters.Core.ProgressionSystem;
using DustHunters.Runtime.Rendering;
using DustHunters.Runtime.UserInterface;
using UnityEngine;

namespace DustHunters.Runtime.Game
{
    public sealed class HomeScreen : GameScreen
    {
        bool _localized;

        public override void Enter()
        {
            Game.Audio.AmbienceActive = true;
            Game.Room.SetZonesVisible(true);
            Panel.Title(T("app.title"));
            var player = Game.Player;
            Panel.Label(T("home.level", player.Level, player.Experience, player.NextLevel), 26, Theme.Muted);
            var bar = Panel.Bar(Theme.Amber);
            bar.fillAmount = Mathf.InverseLerp(player.LevelStart, player.NextLevel, player.Experience);

            var hasRoom = Game.ActiveRoom != null;
            _localized = Game.Platform.RoomLocalized;
            if (!hasRoom)
            {
                Panel.Label(T("home.need_room"), 30, Theme.Amber);
                Panel.Button(T("home.room"), () => Game.Show(new RoomScreen()), ButtonStyle.Primary);
            }
            else if (!Game.HasVacuum)
            {
                Panel.Label(T("home.need_vacuum"), 30, Theme.Amber);
                Panel.Button(T("home.vacuum"), () => Game.Show(new VacuumScreen()), ButtonStyle.Primary);
            }
            else if (!_localized)
            {
                Panel.Label(T("home.not_localized"), 30, Theme.Amber);
            }
            else
            {
                Panel.Label(T("home.ready", Game.ActiveRoom.Model.Name, Game.ActiveRoom.Grid.AccessibleArea.ToString("0.0", Texts.Culture)), 30);
                Panel.Row(
                    (T("home.play"), () => Game.Show(new AlignScreen(MissionDefinition.Decontamination())), ButtonStyle.Primary),
                    (T("home.zen"), () => Game.Show(new AlignScreen(MissionDefinition.Zen())), ButtonStyle.Normal));
            }
            Panel.Row(
                (T("home.room"), () => Game.Show(new RoomScreen()), ButtonStyle.Normal),
                (T("home.vacuum"), () => Game.Show(new VacuumScreen()), ButtonStyle.Normal));
            Panel.Row(
                (T("home.bestiary"), () => Game.Show(new BestiaryScreen()), ButtonStyle.Normal),
                (T("home.progress"), () => Game.Show(new ProgressScreen()), ButtonStyle.Normal),
                (T("home.settings"), () => Game.Show(new SettingsScreen()), ButtonStyle.Normal));
        }

        public override void Tick()
        {
            if (Game.ActiveRoom != null && Game.Platform.RoomLocalized != _localized) Game.Show(new HomeScreen());
        }
    }

    public sealed class BestiaryScreen : GameScreen
    {
        GameObject _model;
        Material _material;
        MaterialPropertyBlock _properties;
        int _index;
        int _variant;

        public override void Enter()
        {
            _material = Materials.Create("Creature");
            _properties = new MaterialPropertyBlock();
            _model = new GameObject("Bestiary model");
            _model.AddComponent<MeshFilter>();
            _model.AddComponent<MeshRenderer>().sharedMaterial = _material;
            Refresh();
        }

        void Refresh()
        {
            var species = Bestiary.All[_index];
            var captures = Game.Player.CapturesOf(_index);
            var known = captures > 0;
            var variants = 0;
            for (var i = 0; i < species.Variants; i++)
                if (Game.Player.Captures[_index, i] > 0)
                    variants++;
            Panel.Clear();
            Panel.Title(T("bestiary.title"));
            Panel.Label(known ? T("species." + species.Id) : T("bestiary.unknown"), 40, known ? Theme.Text : Theme.Muted);
            Panel.Label(T("rarity." + species.Rarity), 26, Theme.Amber);
            Panel.Label(known ? T("species." + species.Id + ".info") : "…", 28, null, TextAnchor.UpperLeft, null, 2);
            Panel.Label(T("bestiary.count", captures, variants, species.Variants), 26, Theme.Muted);
            Panel.Row(("‹", () => Move(-1), ButtonStyle.Normal), ("›", () => Move(1), ButtonStyle.Normal));
            Panel.Button(T("common.back"), () => Game.Show(new HomeScreen()));

            _variant = 0;
            while (known && _variant < species.Variants - 1 && Game.Player.Captures[_index, _variant] == 0) _variant++;
            _model.GetComponent<MeshFilter>().sharedMesh = Meshes.Creature(species.Id, _variant, true);
            var tint = known ? Vector4.one : new Vector4(0.03f, 0.05f, 0.06f, 1f);
            _properties.SetVector("_Tint", tint);
            _properties.SetVector("_Animation", new Vector4(0f, 0f, 0f, 1.5f));
            _model.GetComponent<MeshRenderer>().SetPropertyBlock(_properties);
        }

        void Move(int step)
        {
            _index = (_index + step + Bestiary.All.Length) % Bestiary.All.Length;
            Refresh();
        }

        public override void Tick()
        {
            var panel = Panel.transform;
            var side = 400f * Panel.MetersPerUnit + 0.16f;
            _model.transform.position = panel.position + panel.right * side - panel.up * 0.08f - panel.forward * 0.05f;
            _model.transform.rotation = Quaternion.LookRotation(-panel.forward, Vector3.up) * Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.7f) * 40f, 0f);
            _model.transform.localScale = Vector3.one * 0.17f;
        }

        public override void Exit()
        {
            UnityEngine.Object.Destroy(_model);
            UnityEngine.Object.Destroy(_material);
        }
    }

    public sealed class ProgressScreen : GameScreen
    {
        public override void Enter()
        {
            var player = Game.Player;
            Panel.Title(T("progress.title"));
            Panel.Label(T("progress.body", player.Level, player.Experience, player.MissionsCompleted,
                player.LifetimeArea.ToString("0", Texts.Culture), Texts.Duration(player.LifetimeSeconds)));
            if (player.History.Count > 0) Panel.Picture(DrawHistory(player), 150f);
            Panel.Label(T("progress.achievements"), 32, Theme.Cyan);
            foreach (var id in PlayerProfile.AchievementIds)
            {
                var unlocked = player.Achievements.Contains(id);
                Panel.Label((unlocked ? "• " : "– ") + T("achievement." + id), 27, unlocked ? Theme.Text : Theme.Muted);
            }
            Panel.Button(T("common.back"), () => Game.Show(new HomeScreen()));
        }

        Texture2D _chart;

        Texture2D DrawHistory(PlayerProfile player)
        {
            const int bars = 20;
            const int width = 340;
            const int height = 75;
            var pixels = new Color32[width * height];
            var first = Math.Max(0, player.History.Count - bars);
            for (var i = first; i < player.History.Count; i++)
            {
                var record = player.History[i];
                var top = Math.Max(2, (int)(record.Coverage * (height - 1)));
                Color32 color = record.Completed ? Theme.Green : Theme.Cyan;
                var left = (i - first) * width / bars + 2;
                for (var y = 0; y < top; y++)
                for (var x = left; x < left + width / bars - 4; x++)
                    pixels[y * width + x] = color;
            }
            _chart = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            _chart.SetPixels32(pixels);
            _chart.Apply();
            return _chart;
        }

        public override void Exit() => UnityEngine.Object.Destroy(_chart);
    }

    public sealed class SettingsScreen : GameScreen
    {
        bool _confirming;

        public override void Enter() => Refresh();

        void Refresh()
        {
            Panel.Clear();
            if (_confirming)
            {
                Panel.Title(T("settings.delete_title"));
                Panel.Label(T("settings.delete_body"));
                Panel.Button(T("common.cancel"), () => Confirm(false), ButtonStyle.Primary);
                Panel.Button(T("settings.delete_confirm"), Erase, ButtonStyle.Danger);
                return;
            }
            var settings = Game.Settings;
            Panel.Title(T("settings.title"));
            Panel.Button(T("settings.language"), () => Change(() => ToggleLanguage(Game)));
            Panel.Stepper($"{T("settings.effects")}  {Percent(settings.EffectsVolume)} %",
                () => Change(() => settings.EffectsVolume = Step(settings.EffectsVolume, -0.1f)),
                () => Change(() => settings.EffectsVolume = Step(settings.EffectsVolume, 0.1f)));
            Panel.Stepper($"{T("settings.music")}  {Percent(settings.MusicVolume)} %",
                () => Change(() => settings.MusicVolume = Step(settings.MusicVolume, -0.1f)),
                () => Change(() => settings.MusicVolume = Step(settings.MusicVolume, 0.1f)));
            Panel.Button(T("settings.reduced", OnOff(settings.ReducedEffects)), () => Change(() => settings.ReducedEffects = !settings.ReducedEffects));
            Panel.Button(T("settings.diagnostics", OnOff(settings.ShowDiagnostics)), () => Change(() => settings.ShowDiagnostics = !settings.ShowDiagnostics));
            Panel.Button(T("settings.delete"), () => Confirm(true), ButtonStyle.Danger);
            Panel.Button(T("common.back"), () => Game.Show(new HomeScreen()));
            Panel.Label(T("settings.credits", Application.version), 22, Theme.Muted);
        }

        void Change(Action change)
        {
            change();
            Game.SaveSettings();
            Refresh();
        }

        void Confirm(bool confirming)
        {
            _confirming = confirming;
            Refresh();
        }

        async void Erase()
        {
            Panel.Clear();
            Panel.Label(T("common.wait"));
            try
            {
                await Game.EraseEverything();
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Game.Show(new HomeScreen());
            }
        }

        static float Step(float value, float delta) => Mathf.Clamp01(Mathf.Round((value + delta) * 10f) / 10f);
        static string OnOff(bool value) => T(value ? "common.yes" : "common.no");

        public static void ToggleLanguage(GameRoot game)
        {
            game.Settings.Language = game.Settings.Language == Texts.French ? Texts.English : Texts.French;
            game.SaveSettings();
        }
    }
}
