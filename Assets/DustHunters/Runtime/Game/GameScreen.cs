using DustHunters.Core.Localization;
using DustHunters.Runtime.UserInterface;

namespace DustHunters.Runtime.Game
{
    public abstract class GameScreen
    {
        protected GameRoot Game { get; private set; }
        protected Panel Panel => Game.Panel;

        public void Attach(GameRoot game) => Game = game;

        public abstract void Enter();

        public virtual void Tick()
        {
        }

        public virtual void Exit()
        {
        }

        public virtual bool ShowRays => true;
        public virtual bool NeedsTracking => false;
        public virtual bool OwnsTracker => false;

        protected static string T(string key) => Texts.Get(key);
        protected static string T(string key, params object[] values) => Texts.Get(key, values);
        protected static string Percent(float value) => ((int)System.Math.Floor(value * 100f + 0.001f)).ToString();
    }
}
