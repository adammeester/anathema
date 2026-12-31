using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    // The bodies of enemies that were just killed. The enemy itself is gone in the frame it dies, with its health, collider and bar;
    // what falls over here is only its model, taken along from it, which nothing can hit and nobody has to hear about. So it is
    // drawn like, and together with, the models of the living, and costs what one of those does. Belongs to a run and goes with it.
    public sealed class SiegeFallen
    {
        // Falling at once. A wave wiped out by one blast is shown whole; of more than that, the one that has been falling longest is
        // taken away for the next, since it is nearly down and least to look at. Elites and bosses always fall to the end.
        public const int MostAtOnce = 60;

        readonly struct Body
        {
            public readonly SiegeModelHandle Figure;
            public readonly bool Kept;

            public Body(SiegeModelHandle figure, bool kept)
            {
                Figure = figure;
                Kept = kept;
            }
        }

        readonly Transform root;
        readonly List<Body> bodies = new List<Body>(); // in the order they fell

        public int Count => bodies.Count;
        public SiegeModelHandle this[int index] => bodies[index].Figure;

        public SiegeFallen(Transform run)
        {
            root = new GameObject("Fallen").transform;
            root.SetParent(run, false);
        }

        // Takes the model off an enemy that is about to be removed. Nothing for one without a model: a placeholder, or on a
        // dedicated server.
        public void Add(SiegeEnemy enemy)
        {
            SiegeModelHandle figure = enemy.Figure;
            if (figure == null || figure.Renderer == null || !figure.Die()) return;
            bool kept = enemy.Elite || enemy.IsBoss;
            if (bodies.Count >= MostAtOnce)
            {
                int first = bodies.FindIndex(b => !b.Kept);
                if (first >= 0) RemoveAt(first);
                else if (!kept) return;
            }
            enemy.Figure = null;
            figure.Renderer.transform.SetParent(root, true); // where it stood, turned as it was, at its size
            bodies.Add(new Body(figure, kept));
        }

        public void Advance(float seconds)
        {
            for (int i = bodies.Count - 1; i >= 0; i--)
            {
                bodies[i].Figure.Advance(seconds);
                if (bodies[i].Figure.Gone) RemoveAt(i);
            }
        }

        void RemoveAt(int index)
        {
            Object.Destroy(bodies[index].Figure.Renderer.gameObject);
            bodies.RemoveAt(index);
        }
    }
}
