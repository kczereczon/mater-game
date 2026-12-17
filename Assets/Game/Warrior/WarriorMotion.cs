using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Mater
{
    [RequireComponent(typeof(Animator))]
    public sealed class WarriorMotion : MonoBehaviour
    {
        public AnimationClip[] clips;
        enum Pose { Idle, Walk, Run, Combo1, Combo2, Combo3, Combo4, Dodge, Hit, Death, Guard }
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] tracks;
        IGameServer server;
        Pose pose;
        float elapsed, hitTime;
        Transform chest, arm, elbow, hand, leftArm, leftElbow;


        void Awake()
        {
            chest = transform.Find("Warrior/Hips/Chest");
            if (chest)
            {
                arm = chest.Find("ArmR");
                elbow = chest.Find("ArmR/ElbowR");
                hand = chest.Find("ArmR/ElbowR/HandR");
                leftArm = chest.Find("ArmL");
                leftElbow = chest.Find("ArmL/ElbowL");
            }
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
            var skill = server.Casting;
            Pose next = server.Health <= 0 ? Pose.Death :
                server.Dodging ? Pose.Dodge :
                skill == WarriorSkill.BattleFury ? Pose.Idle :
                skill == WarriorSkill.HeavyStrike ? Pose.Combo3 :
                skill == WarriorSkill.GroundSlam ? Pose.Combo4 :
                skill == WarriorSkill.BladeWhirlwind ? Pose.Combo1 :
                server.Combo > 0 ? Pose.Combo1 + (server.Combo - 1) :
                hitTime > 0 ? Pose.Hit :
                server.Guarding && clips.Length > (int)Pose.Guard ? Pose.Guard :
                speed > (pose == Pose.Run ? 2.15f : 2.4f) ? Pose.Run : speed > .05f ? Pose.Walk : Pose.Idle;
            hitTime -= dt;
            if (pose != next)
            {
                bool sameGaitCycle = (pose == Pose.Walk && next == Pose.Run) ||
                                     (pose == Pose.Run && next == Pose.Walk);
                elapsed = sameGaitCycle
                    ? Mathf.Repeat(elapsed / clips[(int)pose].length, 1f) * clips[(int)next].length
                    : 0;
            }
            pose = next;
            int index = (int)pose;
            float length = clips[index].length;
            float rate = pose == Pose.Run ? speed / 5.4f :
                pose == Pose.Walk ? Mathf.Max(.2f, speed / 1.24f) : 1;
            elapsed += dt * rate;
            float time = pose == Pose.Guard ? length * .5f :
                pose <= Pose.Run ? elapsed % length :
                pose == Pose.Dodge ? Mathf.Clamp01(elapsed / LocalGameServer.DodgeDuration) * length :
                server.Combo > 0 && pose != Pose.Death ? server.Swing * length : Mathf.Min(elapsed, length);
            // Retiming keeps the contact pose on the server pulse.
            float windup = 0;
            if (skill != WarriorSkill.None && skill != WarriorSkill.BattleFury && pose != Pose.Death)
            {
                var spec = WarriorAbility.Get(skill);
                bool spin = skill == WarriorSkill.BladeWhirlwind;
                float duration = spin ? WarriorAbility.PulseInterval : spec.Duration;
                float phase = spin ? server.CastTime % duration : server.CastTime;
                float progress = phase < spec.Impact ? .36f * phase / spec.Impact :
                    Mathf.Lerp(.36f, 1, (phase - spec.Impact) / (duration - spec.Impact));
                time = length * progress;
                windup = Mathf.Sin(Mathf.PI * Mathf.Clamp01(phase / spec.Impact));
            }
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
            if (!chest || !arm || server.Health <= 0) return;
            if (skill == WarriorSkill.GroundSlam)
            {
                float slam = Mathf.Sin(Mathf.PI * Mathf.Clamp01((server.CastTime - .19f) / .31f));
                chest.Rotate(24 * slam - 14 * windup, 0, 0, Space.Self);
                arm.Rotate(0, 0, -56 * windup, Space.Self);
            }
            else if (skill == WarriorSkill.HeavyStrike)
                chest.Rotate(0, -26 * windup, 0, Space.Self);
            else if (skill == WarriorSkill.BattleFury)
                CastFury();
        }

        void CastFury()
        {
            var spec = WarriorAbility.Get(WarriorSkill.BattleFury);
            float time = server.CastTime;
            float lift = Mathf.SmoothStep(0, 1, time / spec.Impact);
            float release = Mathf.SmoothStep(0, 1, (time - spec.Impact) / (spec.Duration - spec.Impact));
            float weight = lift * (1 - release);
            var forward = server.Facing;
            var right = Vector3.Cross(Vector3.up, forward);
            // Brace, raise the sword on the aura pulse and settle back into idle.
            float brace = Mathf.Sin(Mathf.PI * Mathf.Clamp01(time / spec.Impact));
            chest.rotation = Quaternion.AngleAxis(18 * brace - 12 * weight, right) * chest.rotation;
            AimBone(arm, elbow, right * .65f + Vector3.up + forward * .35f, weight);
            AimBone(elbow, hand, Vector3.up + forward * .45f, weight);
            AimBone(leftArm, leftElbow, -right - Vector3.up * .45f - forward * .2f, weight);
        }

        static void AimBone(Transform bone, Transform tip, Vector3 direction, float weight)
        {
            if (!bone || !tip) return;
            var turn = Quaternion.FromToRotation(tip.position - bone.position, direction);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * bone.rotation;
        }

        void OnDestroy()
        {
            if (server != null) server.Hit -= OnHit;
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
