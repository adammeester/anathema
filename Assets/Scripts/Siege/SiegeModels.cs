using System.Collections.Generic;
using Anathema.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Anathema.Siege
{
    // The baked models of the common enemies (SiegeModelBaker), by the names of their files: "CinderKnives", "Goreplough"...
    public static class SiegeModels
    {
        static readonly Dictionary<string, SiegeModel> known = new Dictionary<string, SiegeModel>();

        // Null, with a warning the first time, for a name there is no model of.
        public static SiegeModel Load(string model)
        {
            if (known.TryGetValue(model, out SiegeModel found) && found != null) return found;
            if (known.ContainsKey(model)) return null;
            found = Resources.Load<SiegeModel>("Siege/Enemies/" + model);
            if (found == null) Debug.LogWarning("There is no Siege model called " + model);
            return known[model] = found;
        }

        // Ahead of time, so the first of them to come through a gate doesn't cost a hitch.
        public static void Preload(params string[] models)
        {
            foreach (string model in models) Load(model);
        }

        // Standing, weapons and horns included. Not what attacks hit: that goes by the kind (SiegeFigure).
        public static float Height(string model)
        {
            SiegeModel found = Load(model);
            return found != null ? found.Height : 0f;
        }

        // Puts the model under `body`, facing its +Z with the feet on its origin. Null on a dedicated server and for unknown names.
        // Whoever holds the handle calls Advance once a frame.
        public static SiegeModelHandle Show(string model, Transform body, float scale)
        {
            if (NetGame.IsDedicated) return null;
            SiegeModel found = Load(model);
            if (found == null) return null;
            var go = new GameObject("Model") { layer = body.gameObject.layer };
            go.transform.SetParent(body, false);
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = found.Mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = found.Material;
            renderer.lightProbeUsage = LightProbeUsage.Off; // probes would split a crowd into more batches
            return new SiegeModelHandle(found, renderer);
        }
    }

    // What one enemy's model is doing. Not a component: a crowd's are advanced from the enemies' own update.
    public sealed class SiegeModelHandle
    {
        const float BlendSeconds = 0.12f;
        // Legs this fast are a blur already. A faster one slides a little, which from above shows less.
        const float MinRate = 0.6f, MaxRate = 2.6f;

        static readonly int poseId = Shader.PropertyToID("_Pose"), leavingId = Shader.PropertyToID("_Leaving");
        static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        public readonly SiegeModel Model;
        public readonly MeshRenderer Renderer;

        int clip;
        float time, rate = 1f;    // seconds into the clip; how fast it runs
        float after = 1f;         // likewise, once an attack's blow has landed
        float raised, windup, waited; // a long wind-up: where in the clip it waits, how long it all takes, how much has passed
        float leaving, leavingRow;
        readonly float phase = Random.value;

        // The attack is still playing, its follow-through included.
        public bool Attacking => clip == SiegeModel.Attack;
        // Seconds into the clip it is playing, as animated.
        public float ClipTime => time;
        public int Clip => clip;

        // Before the blow, and with the weapon up, waiting for it.
        public bool WindingUp => Attacking && time < SiegeModel.Impact;
        public bool Holding => WindingUp && raised > 0f && time == raised;

        internal SiegeModelHandle(SiegeModel model, MeshRenderer renderer)
        {
            Model = model;
            Renderer = renderer;
            time = phase * Seconds(SiegeModel.Idle); // or a pack would breathe as one
            Apply();
        }

        float Seconds(int of) => Model.Clips[of].Seconds;

        // Walking at this many metres a second over the ground. Legs keep up with it; what floats keeps its own time.
        public void Move(float groundSpeed)
        {
            if (Attacking) return;
            float size = Renderer.transform.lossyScale.y;
            Play(SiegeModel.Move, phase);
            rate = Model.Stride > 0f && size > 0f ? Mathf.Clamp(groundSpeed * Seconds(SiegeModel.Move) / (Model.Stride * size), MinRate, MaxRate) : 1f;
        }

        public void Idle()
        {
            if (Attacking) return;
            Play(SiegeModel.Idle, phase);
            rate = 1f;
        }

        // From the start, its blow landing in `windup` seconds. It follows through at its own speed and goes on as before.
        // With `raised`, the time in the clip at which the weapon is up, a long wind-up isn't one slow swing: it is raised, held,
        // and comes down at its own speed just as the blow lands.
        public void Attack(float windup, float raised = 0f)
        {
            this.raised = raised;
            this.windup = Mathf.Max(0.05f, windup);
            waited = 0f;
            Leave();
            clip = SiegeModel.Attack;
            time = 0f;
            rate = SiegeModel.Impact / Mathf.Max(0.05f, windup);
            after = 1f;
        }

        // The attack has been called off.
        public void Cancel()
        {
            if (Attacking) Stop();
        }

        // It has fallen over, and there is nothing more to see.
        public bool Gone => clip == SiegeModel.Death && time >= Seconds(clip);

        // Plays once and stays on its last frame. False for a model that has none.
        public bool Die()
        {
            if (Seconds(SiegeModel.Death) <= 0f) return false;
            Leave();
            clip = SiegeModel.Death;
            time = 0f;
            rate = 1f;
            return true;
        }

        void Stop()
        {
            Leave();
            clip = SiegeModel.Idle;
            time = phase * Seconds(clip);
            rate = 1f;
        }

        void Play(int next, float from)
        {
            if (clip == next || clip == SiegeModel.Death) return;
            Leave();
            clip = next;
            time = from * Seconds(next);
        }

        // Fades out from the pose it is in now. That is still mostly the one before if it has only just begun to leave that: an
        // attack is called off in the very frame its owner is killed, and the body falls from the swing it was in.
        void Leave()
        {
            if (leaving < 0.5f) leavingRow = Mathf.Round(Row());
            leaving = 1f;
        }

        float Row() => Model.Clips[clip].First + Mathf.Clamp(time * SiegeModel.Fps, 0f, Model.Clips[clip].Last - Model.Clips[clip].First);

        // How long the weapon takes to go up at most, however long the wind-up is.
        const float RaiseSeconds = 0.6f;

        void WindUp(float seconds)
        {
            waited += seconds;
            float strike = Mathf.Min(SiegeModel.Impact - raised, windup * 0.5f), down = windup - strike, up = Mathf.Min(down, RaiseSeconds);
            if (waited < up) time = raised * waited / up;
            else if (waited < down) time = raised;
            else if (waited < windup) time = raised + (SiegeModel.Impact - raised) * (waited - down) / strike;
            else time = SiegeModel.Impact + (waited - windup) * after;
        }

        public void Advance(float seconds)
        {
            leaving = Mathf.Max(0f, leaving - seconds / BlendSeconds);
            float length = Seconds(clip);
            if (WindingUp && raised > 0f) WindUp(seconds);
            else if (Attacking)
            {
                float toImpact = SiegeModel.Impact - time;
                if (toImpact > 0f && seconds * rate > toImpact) time = SiegeModel.Impact + (seconds - toImpact / rate) * after;
                else time += seconds * (toImpact > 0f ? rate : after);
                if (time >= length) Stop();
            }
            else if (clip == SiegeModel.Death) time = Mathf.Min(length, time + seconds);
            else time = Mathf.Repeat(time + seconds * rate, length);
            Apply();
        }

        void Apply()
        {
            float row = Row(), whole = Mathf.Floor(row);
            block.SetVector(poseId, new Vector4(whole, Mathf.Min(whole + 1f, Model.Clips[clip].Last), row - whole, leavingRow));
            block.SetFloat(leavingId, leaving);
            Renderer.SetPropertyBlock(block);
        }

        // Where a shot leaves it (CastPoint, Bolt.L, Bolt.R, Mouth), in the world. False if the model has no such place.
        public bool TryGetSocket(string name, out Vector3 at)
        {
            foreach (SiegeModel.Socket socket in Model.Sockets)
                if (socket.Name == name)
                {
                    at = Renderer.transform.TransformPoint(socket.AtImpact);
                    return true;
                }
            at = Renderer.transform.position;
            return false;
        }
    }
}
