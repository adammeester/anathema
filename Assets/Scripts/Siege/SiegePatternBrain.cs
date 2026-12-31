using System;
using System.Collections.Generic;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Siege
{
    // For a common enemy whose attack is more than one mark: several at once, or one after another. Everything it still had
    // going ends when it is stopped, stunned or killed, as a single mark does. Only while a blow that can't be interrupted is
    // winding up does the rest go on with it.
    public abstract class SiegePatternBrain : SiegeBrain
    {
        readonly List<KeyValuePair<float, Action>> timed = new List<KeyValuePair<float, Action>>();
        readonly List<int> extras = new List<int>(); // hazards it laid down beside its attack

        // Whoever overrides this calls it as well, or its marks would outlive it.
        protected override void Started() => Me.Health.Died += (_, __) => DropPlans();

        // Dead, or the run is over: nothing begins any more, not even the rest of what it was just doing.
        bool Over => Game == null || Game.Finished || Game.Shrine == null || Me == null || Me.Health.IsDead;

        public sealed override void Tick()
        {
            if (Over) return;
            RunTimed();
            if (!Over) Think();
        }

        // What it does next, once a frame while no attack of its own is winding up.
        protected abstract void Think();

        public override void TickDuringAttack() => RunTimed();

        public sealed override void Interrupted() => DropPlans();
        public sealed override void Held() => DropPlans();

        // For more to forget with it, such as which step of a pattern came next. Runs every frame it is held, and when it dies.
        protected virtual void DropPlans()
        {
            timed.Clear();
            if (Game != null)
                foreach (int id in extras)
                    if (SiegeHazard.Pending(id)) Game.CancelHazard(id);
            extras.Clear();
        }

        // Another mark beside the attack in progress. It doesn't hold its owner in place, and its Recovery and Interruptible count
        // for nothing.
        protected void Extra(SiegeAttack attack)
        {
            if (Over) return;
            extras.RemoveAll(id => !SiegeHazard.Pending(id));
            extras.Add(Game.StartHazard(Me, attack));
        }

        // Does something later on, unless it is stopped before. Runs while it walks about as well as during its attack.
        protected void After(float seconds, Action action)
        {
            if (!Over) timed.Add(new KeyValuePair<float, Action>(Time.time + seconds, action));
        }

        void RunTimed()
        {
            // One of them may be the end of its owner, and then the list is empty.
            for (int i = 0; i < timed.Count && !Over; i++)
            {
                KeyValuePair<float, Action> t = timed[i];
                if (Time.time < t.Key) continue;
                timed.RemoveAt(i--);
                if (Time.time < t.Key + 0.4f) t.Value(); // long overdue: it couldn't act in between
            }
        }

        // Marked ground its owner faces as it strikes.
        protected HazardSpec CircleAt(Vector3 at, float radius, float windup)
        {
            HazardSpec spec = HazardSpec.Circle(at, radius, windup);
            spec.Direction = Toward(at);
            return spec;
        }
    }
}
