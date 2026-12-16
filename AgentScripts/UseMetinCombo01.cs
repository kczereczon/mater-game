using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class UseMetinCombo01
{
    const string Folder = "Assets/Game/Warrior/";
    static string Output(int step) => Folder + $"Animations/Combo{step:00}.anim";
    const string Player = Folder + "MaleWarriorPlayer.prefab";

    public static string ImportAndAssign()
    {
        return string.Join(", ", Enumerable.Range(1,4).Select(Bake)) + Assign();
    }

    [Serializable] public class Track { public Frame[] frames; }
    [Serializable] public class Frame { public Bone[] bones; public Vector3 blade; }
    [Serializable] public class Bone { public string name; public Quaternion q; }

    static string Bake(int step)
    {
        var root = PrefabUtility.LoadPrefabContents(Player);
        try
        {
            var frames = System.IO.File.ReadAllLines($"/private/tmp/mater-attack{step}.txt").Select(line=>{
                var tokens=line.Split(' ');
                float F(int i)=>float.Parse(tokens[i],System.Globalization.CultureInfo.InvariantCulture);
                return new Frame { blade=new Vector3(F(0),F(1),F(2)), bones=Enumerable.Range(0,15).Select(j=>{
                    int i=3+j*5;
                    return new Bone { name=tokens[i],q=new Quaternion(F(i+1),F(i+2),F(i+3),F(i+4)) };
                }).ToArray() };
            }).ToArray();
            var clip = new AnimationClip { name=$"Combo{step:00}", frameRate=60 };
            var skin=root.GetComponentInChildren<SkinnedMeshRenderer>();
            var bones=skin.bones;
            var bind=skin.sharedMesh.bindposes.Select(b=>(skin.transform.localToWorldMatrix*b.inverse).rotation).ToArray();
            var ids=frames[0].bones.Select(b=>Array.FindIndex(bones,x=>x.name==b.name)).ToArray();
            Transform Find(string name)=>bones.Single(x=>x.name==name);
            var hand=Find("HandR");
            var sword=hand.GetComponentInChildren<MeshFilter>().transform;
            var hips=Find("Hips");
            var left=Find("FootL");
            var right=Find("FootR");
            var center=hips.position;
            float hit=new[]{.525641f,.5f,.57265f,.734359f}[step-1]*30;
            var curves = new AnimationCurve[bones.Length,7];
            var previous = new Quaternion[bones.Length];
            Vector3 start=default;
            float travel=0;
            for(int frame=0;frame<=60;frame++)
            {
                float t=frame/60f;
                float sample=t<.36f ? hit*t/.36f : Mathf.Lerp(hit,frames.Length-1,(t-.36f)/.64f);
                int k=Mathf.Min((int)sample,frames.Length-2);
                var a=frames[k];
                var b=frames[k+1];
                float f=sample-k;
                hips.position=center;
                // Parent-first rotations in player space, independent of source bone rolls.
                for(int j=0;j<ids.Length;j++)
                {
                    int id=ids[j];
                    bones[id].rotation=root.transform.rotation*Quaternion.Slerp(a.bones[j].q,b.bones[j].q,f)
                        *Quaternion.Inverse(root.transform.rotation)*bind[id];
                }
                hand.rotation=Quaternion.FromToRotation(sword.up,root.transform.TransformDirection(
                    Vector3.Slerp(a.blade,b.blade,f)))*hand.rotation;
                float floor=Mathf.Min(root.transform.InverseTransformPoint(left.position).y,
                    root.transform.InverseTransformPoint(right.position).y);
                hips.position+=root.transform.TransformVector(Vector3.up*(.113f-floor));
                if(frame==0) start=hand.position;
                travel=Mathf.Max(travel,Vector3.Distance(start,hand.position));
                for(int i=0;i<bones.Length;i++)
                {
                    var q=bones[i].localRotation;
                    if(Quaternion.Dot(previous[i],q)<0) q=new Quaternion(-q.x,-q.y,-q.z,-q.w);
                    previous[i]=q;
                    for(int j=0;j<7;j++)
                    {
                        var curve=curves[i,j] ??= new AnimationCurve();
                        curve.AddKey(t,j<4?q[j]:bones[i].localPosition[j-4]);
                    }
                }
            }
            if(travel<.15f) throw new Exception("Insufficient hand motion");
            for(int i=0;i<bones.Length;i++)
                for(int j=0;j<7;j++)
                    clip.SetCurve(AnimationUtility.CalculateTransformPath(bones[i],root.transform),typeof(Transform),
                        j<4?"localRotation."+"xyzw"[j]:"localPosition."+"xyz"[j-4],curves[i,j]);
            clip.EnsureQuaternionContinuity();
            var output=Output(step);
            var saved=AssetDatabase.LoadAssetAtPath<AnimationClip>(output);
            if(!saved) AssetDatabase.CreateAsset(clip,output);
            else { EditorUtility.CopySerialized(clip,saved); clip=saved; EditorUtility.SetDirty(saved); }
            AssetDatabase.SaveAssetIfDirty(clip);
            return $"Baked {bones.Length} bones, hand excursion {travel:F2}";
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    public static string Assign()
    {
        var root=PrefabUtility.LoadPrefabContents(Player);
        try
        {
            var motion=root.GetComponent<Mater.WarriorMotion>();
            for(int step=1;step<=4;step++)
            {
                var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(Output(step));
                if(!clip || clip.humanMotion || motion.GetComponent<Animator>().isHuman) throw new Exception("Rig mismatch");
                motion.clips[2+step]=clip;
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(motion);
            PrefabUtility.SaveAsPrefabAsset(root,Player,out bool ok);
            if(!ok) throw new Exception("Save failed");
            return " assigned";
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
