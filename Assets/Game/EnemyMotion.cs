using UnityEngine;

namespace Mater
{
    // All offsets are relative to the simulation root, including lunges.
    sealed class EnemyMotion
    {
        readonly Transform root, body, left, right, arm, offhand, head, bow;
        readonly Vector3[] rest;
        readonly bool bird, heavy, quick;
        readonly float seed;
        Vector3 last;
        float phase, gait;

        public EnemyMotion(Transform root, Enemy enemy, string model)
        {
            this.root=root;
            last=enemy.Position;
            seed=phase=Mathf.Repeat(last.x*7+last.z*13,Mathf.PI*2);
            body=root.Find("Body");
            if(!body) return;
            head=body.Find("Head");
            left=body.Find(head?"RearLeft":"LeftLeg");
            right=body.Find(head?"RearRight":"RightLeg");
            arm=body.Find(head?"FrontRight":"RightArm");
            offhand=body.Find(head?"FrontLeft":"LeftArm");
            if(left && right && arm && offhand)
                rest=new[]{left.localPosition,right.localPosition,arm.localPosition,offhand.localPosition};
            if(enemy.Role==Raider.Archer && arm) bow=arm.Find("Gear9");
            bird=model=="giant-mountain-eagle";
            heavy=model is "wild-boar" or "takin-beast" or "mountain-stag" or "hostile-brown-bear";
            quick=model is "hostile-red-fox" or "hostile-eurasian-lynx";
        }

        static float Ease(float from,float to,float t) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,t));

        void Step(Transform limb,int index,float angle,float swing)
        {
            limb.localRotation=Quaternion.Euler(angle,0,0);
            float height=rest[index].y;
            float lift=height*.13f*gait*Mathf.Max(0,swing);
            float arc=height*(1-Mathf.Cos(angle*Mathf.Deg2Rad));
            limb.localPosition=rest[index]+Vector3.up*(lift-arc-body.localPosition.y);
        }

        LineRenderer[] aggro;
        void ShowAggro(Enemy e,System.Func<Vector3,Vector3> ground)
        {
            if(!e.Alert || e.Health<=0)
            {
                if(aggro!=null)
                    foreach(var line in aggro) line.enabled=false;
                return;
            }
            if(aggro==null)
            {
                var material=Resources.Load<Material>("Raid/Glow");
                aggro=new LineRenderer[4];
                for(int i=0;i<aggro.Length;i++)
                {
                    var line=new GameObject("Aggro").AddComponent<LineRenderer>();
                    line.transform.SetParent(root,false);
                    line.sharedMaterial=material;
                    line.useWorldSpace=true;
                    line.positionCount=9;
                    line.widthMultiplier=.16f;
                    line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    line.receiveShadows=false;
                    aggro[i]=line;
                }
            }
            float pulse=.5f+.5f*Mathf.Sin(Time.time*7);
            float radius=Mathf.Max(.76f,root.localScale.x*.61f);
            var amber=new Color(1,.46f,.025f,.51f+.49f*pulse);
            for(int i=0;i<aggro.Length;i++)
            {
                var line=aggro[i];
                line.enabled=true;
                line.startColor=line.endColor=amber;
                for(int j=0;j<line.positionCount;j++)
                {
                    float a=(i*90+(j-4)*6)*Mathf.Deg2Rad;
                    var p=e.Position+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*radius;
                    line.SetPosition(j,(ground==null?p:ground(p))+Vector3.up*.19f);
                }
            }
        }

        public void Render(Enemy e,Vector3 player,float dt,System.Func<Vector3,Vector3> ground=null)
        {
            ShowAggro(e,ground);
            var step=e.Position-last;
            last=e.Position;
            float distance=step.magnitude;
            bool walking=distance>.0001f && e.knockbackTime<=0;
            bool casting=e.Windup>0 || e.Burst>0;
            var facing=player-e.Position;
            if(e.Camp!=null && casting && (e.Line || e.Skill==RaidSkill.Fire || e.Skill==RaidSkill.Slash))
                facing=e.Aim-e.Origin;
            else if(walking && !casting && (e.Camp!=null || !e.Alert)) facing=step;
            else if(!e.Alert && e.Camp==null && !casting) facing=Vector3.zero;
            if(facing.sqrMagnitude>.0001f)
                root.rotation=Quaternion.RotateTowards(root.rotation,Quaternion.LookRotation(facing),dt*(heavy?360:600));
            if(!body || !left || !right || !arm || !offhand) return;

            float stride=head?(quick?.83f:heavy?1.32f:1.08f)*root.localScale.y:1.86f;
            if(walking) phase=Mathf.Repeat(phase+distance*2*Mathf.PI/stride,2*Mathf.PI);
            gait=Mathf.MoveTowards(gait,walking?Mathf.Clamp01(distance/Mathf.Max(.001f,dt*2.35f)):0,dt*8);
            float walk=Mathf.Sin(phase)*gait;
            float breath=Mathf.Sin(Time.time*(quick?3.7f:2.5f)+seed);
            float progress=e.Windup>0?1-e.Windup/e.Duration:e.Burst>0?1:0;
            float recover=Ease(0,.25f,e.Burst);
            float release=Ease(e.Skill is RaidSkill.Arrow or RaidSkill.HeavyArrow?.58f:.69f,1,progress);
            float load=Ease(0,.63f,progress)*(1-release);
            float strike=release*(e.Windup>0?1:recover);
            float recoil=Mathf.Sin(Mathf.PI*Mathf.Clamp01(e.Flash/.13f));
            float swing=Mathf.Cos(phase);
            if(head)
            {
                float reach=heavy?.23f:quick?.38f:.32f;
                float bob=.018f*gait*Mathf.Abs(Mathf.Cos(phase));
                body.localPosition=new Vector3(0,bob-.035f*load+.024f*strike,-.09f*load+reach*strike-.045f*recoil);
                Step(left,0,29*walk,-swing);
                Step(right,1,-29*walk,swing);
                body.localRotation=Quaternion.Euler(-5*recoil+3*load,2*walk,1.6f*walk);
                head.localRotation=Quaternion.Euler(2*breath+3*walk+(heavy?26:-12)*load+(heavy?-9:16)*strike-13*recoil,0,0);
                if(bird)
                {
                    float flap=16*Mathf.Sin(Time.time*11+seed)+20*load-28*strike;
                    arm.localRotation=Quaternion.Euler(0,0,flap);
                    offhand.localRotation=Quaternion.Euler(0,0,-flap);
                }
                else
                {
                    Step(arm,2,29*walk-20*strike,-swing);
                    Step(offhand,3,-29*walk-20*strike,swing);
                }
                return;
            }

            float twist=0, lean=0, lift=0, support=0, sweep=0, drive=.24f;
            switch(e.Skill)
            {
                case RaidSkill.Arrow:
                case RaidSkill.HeavyArrow:
                    twist=-32*load-15*strike;
                    lift=80*load+64*strike;
                    support=52*load+25*strike;
                    drive=0;
                    break;
                case RaidSkill.Fire:
                case RaidSkill.Heal:
                    lift=133*load+72*strike;
                    support=102*load+64*strike;
                    lean=-6*load+7*strike;
                    drive=.05f;
                    break;
                case RaidSkill.Slam:
                    lift=148*load+28*strike;
                    support=97*load+25*strike;
                    lean=-8*load+17*strike;
                    break;
                case RaidSkill.Charge:
                    lift=29*load+82*strike;
                    lean=6*load+13*strike;
                    drive=.51f;
                    break;
                default:
                    float arc=e.Skill==RaidSkill.Sweep?74:42;
                    twist=arc*(load-strike);
                    lift=91*load+56*strike;
                    sweep=34*load-38*strike;
                    support=20*strike;
                    break;
            }
            body.localPosition=new Vector3(0,.035f*gait*Mathf.Abs(Mathf.Cos(phase)),drive*strike-.09f*load);
            Step(left,0,29*walk,-swing);
            Step(right,1,-29*walk,swing);
            body.localRotation=Quaternion.Euler(4*gait+lean-8*recoil,twist+4*walk,0);
            arm.localRotation=Quaternion.Euler(-lift+22*walk-7-2*breath,sweep,-66);
            offhand.localRotation=Quaternion.Euler(-support-22*walk-6+2*breath,0,72);
            if(bow) bow.rotation=root.rotation;
        }
    }
}
