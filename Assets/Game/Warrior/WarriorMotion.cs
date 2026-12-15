using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Mater
{
    [RequireComponent(typeof(Animator))]
    public sealed class WarriorMotion : MonoBehaviour
    {
        public AnimationClip[] clips;
        enum Pose { Idle, Walk, Run, Combo1, Combo2, Combo3, Combo4, Dodge, Hit, Death }
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] tracks;
        IGameServer server;
        Pose pose;
        float elapsed, hitTime;

        void Awake()
        {
            graph = PlayableGraph.Create("Warrior");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "Body", GetComponent<Animator>());
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            tracks = new AnimationClipPlayable[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                tracks[i] = AnimationClipPlayable.Create(graph, clips[i]);
                graph.Connect(tracks[i], 0, mixer, i);
            }
            output.SetSourcePlayable(mixer);
            graph.Play();
        }

        public void Bind(IGameServer game)
        {
            if (server != null) server.Hit -= OnHit;
            server = game;
            server.Hit += OnHit;
            elapsed = hitTime = 0;
            pose = Pose.Idle;
        }

        void OnHit(int index, int amount)
        {
            if (index < 0) hitTime = clips[(int)Pose.Hit].length;
        }

        public void Render(float speed, float dt)
        {
            Pose next = server.Health <= 0 ? Pose.Death :
                server.Dodging ? Pose.Dodge :
                server.Combo > 0 ? Pose.Combo1 + (server.Combo - 1) :
                hitTime > 0 ? Pose.Hit :
                speed > 3 ? Pose.Run : speed > .05f ? Pose.Walk : Pose.Idle;
            hitTime -= dt;
            if (pose != next) elapsed = 0;
            pose = next;
            int index = (int)pose;
            float length = clips[index].length;
            float rate = pose == Pose.Run ? speed / 3.8f :
                pose == Pose.Walk ? Mathf.Max(.35f, speed / 1.55f) : 1;
            elapsed += dt * rate;
            float time = pose <= Pose.Run ? elapsed % length :
                pose == Pose.Dodge ? Mathf.Clamp01(elapsed / LocalGameServer.DodgeDuration) * length :
                server.Combo > 0 && pose != Pose.Death ? server.Swing * length : Mathf.Min(elapsed, length);
            tracks[index].SetTime(time);
            float blend = 1 - Mathf.Exp(-dt * (pose <= Pose.Run ? 19 : 52));
            float total = 0;
            for (int i = 0; i < tracks.Length; i++)
            {
                if (i == index) continue;
                float weight = mixer.GetInputWeight(i) * (1 - blend);
                mixer.SetInputWeight(i, weight);
                total += weight;
            }
            mixer.SetInputWeight(index, 1 - total);
            graph.Evaluate(0);
        }

        void OnDestroy()
        {
            if (server != null) server.Hit -= OnHit;
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
