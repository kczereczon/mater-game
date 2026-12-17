using UnityEngine;

namespace Mater
{
    // Geometry is pooled and sampled against the same terrain as the character.
    public sealed class WarriorEffects : MonoBehaviour
    {
        IGameServer game;
        Playground scene;
        Material glow;
        LineRenderer selection, slash, wave;
        readonly LineRenderer[] flames=new LineRenderer[12];
        readonly LineRenderer[] cracks=new LineRenderer[6];
        ParticleSystem dust;
        float cutAge, waveAge;
        Vector3 origin, direction, cutOrigin, cutDirection;
        bool spinning;

        public void Bind(Playground owner,IGameServer server)
        {
            if(game!=null) game.SkillPulse-=Pulse;
            game=server;
            scene=owner;
            game.SkillPulse+=Pulse;
            cutAge=waveAge=10;
            if(selection)
            {
                dust.Clear();
                return;
            }
            glow=Resources.Load<Material>("Raid/Glow");
            selection=Line("Selected enemy",40);
            slash=Line("Blade ribbon",52);
            wave=Line("Slam wave",34);
            var taper=new AnimationCurve(new Keyframe(0,0),new Keyframe(.28f,1),new Keyframe(1,0));
            for(int i=0;i<flames.Length;i++)
            {
                flames[i]=Line("Fury wisp",12);
                flames[i].widthCurve=taper;
            }
            for(int i=0;i<cracks.Length;i++) cracks[i]=Line("Slam fissure",10);
            dust=Particles("Ground dust",new Color(.72f,.52f,.29f,.6f),.22f);
        }

        void OnDestroy()
        {
            if(game!=null) game.SkillPulse-=Pulse;
        }

        LineRenderer Line(string label,int count)
        {
            var line=new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(transform,false);
            line.sharedMaterial=glow;
            line.useWorldSpace=true;
            line.positionCount=count;
            line.enabled=false;
            return line;
        }

        ParticleSystem Particles(string label,Color color,float size)
        {
            var fx=new GameObject(label).AddComponent<ParticleSystem>();
            fx.transform.SetParent(transform,false);
            fx.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=fx.main;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.25f,.62f);
            main.startColor=color;
            main.startSize=new ParticleSystem.MinMaxCurve(size*.4f,size);
            main.startSpeed=0;
            main.playOnAwake=false;
            var emission=fx.emission;
            emission.enabled=false;
            var shape=fx.shape;
            shape.enabled=false;
            fx.GetComponent<ParticleSystemRenderer>().sharedMaterial=glow;
            fx.Play();
            return fx;
        }

        void Pulse(WarriorSkill skill)
        {
            if(skill==WarriorSkill.BattleFury) return;
            if(skill!=WarriorSkill.GroundSlam)
            {
                spinning=skill==WarriorSkill.BladeWhirlwind;
                cutOrigin=scene.Ground(game.Position);
                cutDirection=game.Facing;
                cutAge=0;
                return;
            }
            waveAge=0;
            origin=game.Position;
            direction=game.Facing;
            for(int i=0;i<cracks.Length;i++)
            {
                var line=cracks[i];
                var ray=Quaternion.Euler(0,-50+20*i,0)*direction;
                for(int j=0;j<line.positionCount;j++)
                {
                    var p=origin+ray*(.55f+j*.36f)+Vector3.Cross(ray,Vector3.up)*(.13f*Mathf.Sin(7*i+4*j));
                    line.SetPosition(j,scene.Ground(p)+Vector3.up*.055f);
                    dust.Emit(new ParticleSystem.EmitParams{position=scene.Ground(p)+Vector3.up*.1f,
                        velocity=ray*.85f+Vector3.up*(.4f+.13f*j)},1);
                }
            }
        }

        void RenderFury()
        {
            float remaining=game.FuryRemaining;
            float age=WarriorAbility.FuryDuration-remaining;
            float flare=1-Mathf.SmoothStep(0,1,age/.55f);
            float fade=Mathf.Clamp01(remaining/.38f);
            for(int i=0;i<flames.Length;i++)
            {
                var line=flames[i];
                line.enabled=remaining>0 && (i<7 || flare>0);
                if(!line.enabled) continue;

                // Offset the rising strokes so they never reset in unison.
                float phase=Mathf.Repeat(i*.618f+age*(1.05f+.13f*(i%4)),1);
                float intensity=Mathf.Sin(phase*Mathf.PI)*fade*(i<7?1:flare);
                line.widthMultiplier=.085f+.135f*flare;
                line.startColor=new Color(1,.19f,.018f,intensity*(.67f+.3f*flare));
                line.endColor=new Color(1,.028f,.004f,0);
                var radial=Quaternion.Euler(0,i*137.5f+age*38,0)*Vector3.forward;
                var tangent=Vector3.Cross(Vector3.up,radial);
                for(int j=0;j<line.positionCount;j++)
                {
                    float t=(float)j/(line.positionCount-1);
                    float height=.08f+phase*1.08f+t*(.56f+.43f*flare);
                    float radius=.39f+.19f*flare+.06f*Mathf.Sin(phase*5+t*4+i);
                    float drift=.09f*Mathf.Sin(t*5+phase*6+i)+.1f*t;
                    line.SetPosition(j,scene.actor.position+Vector3.up*height+radial*radius+tangent*drift);
                }
            }
        }

        static void Paint(LineRenderer line,float width,Color color)
        {
            line.enabled=true;
            line.startWidth=line.endWidth=width;
            line.startColor=line.endColor=color;
        }

        void Arc(LineRenderer line,Vector3 center,Vector3 forward,float radius,float degrees,float height,bool terrain)
        {
            for(int i=0;i<line.positionCount;i++)
            {
                float t=(float)i/(line.positionCount-1);
                var p=center+Quaternion.Euler(0,(t-.5f)*degrees,0)*forward*radius;
                if(terrain) p=scene.Ground(p);
                line.SetPosition(i,p+Vector3.up*(height+(terrain?0:.28f*(.5f-t))));
            }
        }

        public void Render(int selected)
        {
            selection.enabled=selected>=0 && game.Enemies[selected].Health>0;
            if(selection.enabled)
            {
                Paint(selection,.085f,new Color(.12f,.86f,1,.92f));
                Arc(selection,game.Enemies[selected].Position,Vector3.forward,.84f,360,.09f,true);
            }
            slash.enabled=cutAge<.23f;
            if(slash.enabled)
            {
                float t=cutAge/.23f;
                Paint(slash,.24f*(1-t),spinning?new Color(.25f,.84f,1,1-t):new Color(1,.63f,.19f,1-t));
                slash.startWidth=.01f;
                Arc(slash,cutOrigin,Quaternion.Euler(0,110*t-45,0)*cutDirection,
                    spinning?2.45f+t:1.75f+.6f*t,spinning?340:104,1,false);
            }
            wave.enabled=waveAge<.32f;
            if(wave.enabled)
            {
                float t=waveAge/.32f;
                Paint(wave,.32f*(1-t),new Color(1,.55f,.13f,1-t));
                Arc(wave,origin,direction,.55f+3.45f*t,WarriorAbility.ConeAngle,.13f,true);
            }
            foreach(var line in cracks)
            {
                line.enabled=waveAge<.85f;
                if(line.enabled) Paint(line,.075f,new Color(.93f,.18f,.02f,1-waveAge/.85f));
            }
            RenderFury();
            cutAge+=Time.deltaTime;
            waveAge+=Time.deltaTime;
        }
    }
}
