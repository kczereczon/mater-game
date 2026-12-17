using UnityEngine;

namespace Mater
{
    // A visual snapshot independent of the next wave or respawn of this enemy.
    sealed class EnemyFall
    {
        const float Duration=35f;
        readonly Transform root;
        readonly Vector3 start,end,center;
        readonly Quaternion initial,landed;
        readonly float lift,started;
        readonly System.Func<Vector3,Vector3> ground;
        bool settled;

        public EnemyFall(Transform model,Enemy enemy,System.Func<Vector3,Vector3> sample=null)
        {
            root=model;
            ground=sample;
            started=Time.time;
            start=enemy.Position;
            end=enemy.Landing;
            initial=model.rotation;
            bool humanoid=enemy.Camp!=null;
            float side=Vector3.Dot(model.right,end-start)>0?-1:1;
            var slope=Quaternion.identity;
            if(ground!=null)
            {
                var across=ground(end+Vector3.right*.55f)-ground(end-Vector3.right*.55f);
                var along=ground(end+Vector3.forward*.55f)-ground(end-Vector3.forward*.55f);
                slope=Quaternion.FromToRotation(Vector3.up,Vector3.Cross(along,across).normalized);
            }
            landed=slope*initial*(humanoid?Quaternion.Euler(-90,0,0):Quaternion.Euler(0,0,90*side));

            foreach(var line in root.GetComponentsInChildren<LineRenderer>()) line.enabled=false;
            foreach(var fx in root.GetComponentsInChildren<ParticleSystem>())
                fx.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            // Measure the actual pose once so broad and narrow animals rest at different heights.
            var skin=root.GetComponentInChildren<SkinnedMeshRenderer>();
            if(skin)
            {
                // Skin in world space with the same bind poses as the renderer.
                // This includes the root scale exactly once, even under a scaled rig.
                var mesh=skin.sharedMesh;
                var matrices=mesh.bindposes;
                var bones=skin.bones;
                for(int i=0;i<matrices.Length;i++)
                    matrices[i]=bones[i].localToWorldMatrix*matrices[i];
                var vertices=mesh.vertices;
                var weights=mesh.boneWeights;
                var toRoot=Quaternion.Inverse(initial);
                var points=new Vector3[Mathf.Min(1024,vertices.Length)];
                if(points.Length>0 && weights.Length==vertices.Length)
                {
                    var bounds=new Bounds();
                    for(int i=0;i<points.Length;i++)
                    {
                        int index=i*vertices.Length/points.Length;
                        var v=vertices[index];
                        var w=weights[index];
                        var world=matrices[w.boneIndex0].MultiplyPoint3x4(v)*w.weight0
                            +matrices[w.boneIndex1].MultiplyPoint3x4(v)*w.weight1
                            +matrices[w.boneIndex2].MultiplyPoint3x4(v)*w.weight2
                            +matrices[w.boneIndex3].MultiplyPoint3x4(v)*w.weight3;
                        points[i]=toRoot*(world-root.position);
                        if(i==0) bounds.center=points[i];
                        else bounds.Encapsulate(points[i]);
                    }
                    center=bounds.center;
                    // Settle onto the flank, ignoring isolated paws, tusks and gear.
                    var floor=ground==null?end:ground(end);
                    var gaps=new float[points.Length];
                    for(int i=0;i<gaps.Length;i++)
                    {
                        var p=floor+landed*(points[i]-center);
                        gaps[i]=p.y-(ground==null?0:ground(p).y);
                    }
                    System.Array.Sort(gaps);
                    lift=-gaps[gaps.Length/10]-.025f;
                }
            }
        }

        public bool Render()
        {
            float age=Time.time-started;
            if(age>=Duration) return false;
            if(settled && age<Duration-1.6f) return true;
            float t=Mathf.Clamp01(age/.52f);
            float travel=1-(1-t)*(1-t);
            var position=Vector3.Lerp(start,end,travel);
            if(ground!=null) position=ground(position);
            float turn=Mathf.SmoothStep(0,1,t);
            var rotation=Quaternion.Slerp(initial,landed,turn);
            float sink=Mathf.SmoothStep(0,1,Mathf.InverseLerp(Duration-1.6f,Duration,age));
            float height=Mathf.Lerp(center.y,lift,turn)+2.5f*t*(1-t)-sink*(2*Mathf.Abs(lift)+.9f);
            var offset=Vector3.Lerp(initial*center,Vector3.zero,turn);
            offset.y=height;
            root.SetPositionAndRotation(position+offset-rotation*center,rotation);
            settled=t>=1;
            return true;
        }

        public void Remove() => Object.Destroy(root.gameObject);
    }
}
