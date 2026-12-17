using UnityEngine;

namespace Mater
{
    // One world-space emitter shared by the visible portions of all zones.
    sealed class ZoneEffects
    {
        readonly ParticleSystem motes;
        readonly System.Random random=new(737);
        readonly System.Func<Vector3,Vector3> ground;
        float budget;
        static readonly Color[] Colors={Color.white,new(1,.27f,.045f),new(.25f,.9f,1),
            new(.86f,.57f,.28f),new(.35f,.08f,.63f),new(1,.86f,.32f),new(.7f,.92f,1),new(.22f,.55f,1)};

        public ZoneEffects(GameObject owner,Material material,System.Func<Vector3,Vector3> sample)
        {
            ground=sample;
            motes=owner.AddComponent<ParticleSystem>();
            motes.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=motes.main;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.maxParticles=1100;
            var emission=motes.emission;
            emission.enabled=false;
            var shape=motes.shape;
            shape.enabled=false;
            var lifetime=motes.colorOverLifetime;
            lifetime.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.18f),new GradientAlphaKey(0,1)});
            lifetime.color=gradient;
            motes.GetComponent<ParticleSystemRenderer>().sharedMaterial=material;
            motes.Play();
        }

        float Unit() => (float)random.NextDouble();
        public void Render(ValeClimate climate,Vector3 player)
        {
            foreach(var zone in climate.Zones)
            {
                if(Vector3.Distance(player,zone.Center)>zone.Radius+48) continue;
                budget+=Time.deltaTime*28*zone.Power;
                while(budget>=1)
                {
                    budget--;
                    float angle=Unit()*Mathf.PI*2;
                    var dir=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    var p=zone.Center+dir*(zone.Radius*Unit()*.88f);
                    var sample=climate.Sample(p);
                    var kind=zone.Kind;
                    if(kind==Element.Lightning && sample.Lightning<.1f ||
                       kind==Element.Shadow && sample.Shadow<.1f) continue;
                    bool steam=kind==Element.Fire && sample.Steam>Unit();
                    bool haze=steam || kind==Element.Shadow || kind==Element.Earth || kind==Element.Water;
                    var color=steam?new Color(.83f,.93f,1):Colors[(int)kind];
                    color.a=haze?.16f:.72f;
                    float speed=kind==Element.Lightning?3:kind==Element.Fire?1.6f:haze?.33f:.61f;
                    var particle=new ParticleSystem.EmitParams{
                        position=ground(p)+Vector3.up*(.08f+Unit()*.44f),
                        velocity=dir*.25f+Vector3.up*speed,
                        startColor=color,startSize=haze?.45f+Unit()*.68f:.036f+Unit()*.072f,
                        startLifetime=kind==Element.Lightning?.36f:1.2f+Unit()*.95f
                    };
                    motes.Emit(particle,1);
                }
            }
        }
    }
}
