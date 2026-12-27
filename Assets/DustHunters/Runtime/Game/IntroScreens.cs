using DustHunters.Runtime.UserInterface;

namespace DustHunters.Runtime.Game
{
    public sealed class WelcomeScreen : GameScreen
    {
        public override void Enter()
        {
            Panel.Title(T("welcome.title"));
            Panel.Label(T("app.tagline"), 32, Theme.Amber);
            Panel.Label(T("welcome.body"), 28);
            Panel.Row(
                (T("settings.language"), ToggleLanguage, ButtonStyle.Normal),
                (T("common.continue"), () => Game.Show(new SafetyScreen()), ButtonStyle.Primary));
        }

        void ToggleLanguage()
        {
            SettingsScreen.ToggleLanguage(Game);
            Game.Show(new WelcomeScreen());
        }
    }

    public sealed class SafetyScreen : GameScreen
    {
        public override void Enter()
        {
            Panel.Title(T("safety.title"));
            Panel.Label(T("safety.body"), 28);
            Panel.Button(T("safety.accept"), () => Game.Show(new PermissionsScreen()), ButtonStyle.Primary);
        }
    }

    public sealed class PermissionsScreen : GameScreen
    {
        bool _asked;

        public override void Enter()
        {
            Panel.Title(T("permissions.title"));
            Panel.Label(T("permissions.body"), 28);
            if (!_asked) Panel.Button(T("permissions.ask"), Ask, ButtonStyle.Primary);
            Panel.Button(T("common.continue"), Continue, _asked ? ButtonStyle.Primary : ButtonStyle.Normal);
        }

        void Ask()
        {
            _asked = true;
            Game.Platform.RequestPermissions();
            Panel.Clear();
            Enter();
        }

        void Continue()
        {
            Game.Settings.Introduced = true;
            Game.SaveSettings();
            Game.Show(new LoadingScreen());
        }
    }

    public sealed class LoadingScreen : GameScreen
    {
        public override void Enter()
        {
            Panel.Title(T("app.title"));
            Panel.Label(T("common.wait"));
            Load();
        }

        async void Load()
        {
            Core.RoomPersistence.SavedRoom room = null;
            try
            {
                room = await Game.Library.FindCurrent();
            }
            catch (System.Exception error)
            {
                UnityEngine.Debug.LogException(error);
            }
            if (room != null) Game.ActivateRoom(room);
            Game.Show(new HomeScreen());
        }
    }
}
