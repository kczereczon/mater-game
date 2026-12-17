using UnityEngine;

namespace Mater
{
    public enum Weather { Clear, Cloudy, Rain, Storm, Mist, Snow }

    // One hour per cycle. Minute zero is sunrise. The simulation owns the clock.
    public sealed class ValeClimate
    {
        public float Seconds { get; private set; } = 600;
        public float OverrideTime = -1;
        public float DayTime => Mathf.Repeat(OverrideTime>=0?OverrideTime:Seconds,3600);
        public bool Night => DayTime>=2400;
        public Weather Current { get; private set; }
        public float Cloud, Rain, Storm, Fog, Snow, Shadow;
        public float Moisture { get; private set; }
        public float Cover { get; private set; }
        public float LocalFrost { get; private set; }
        public readonly System.Collections.Generic.List<ElementalZone> Zones=new();
        public ElementSample Local { get; private set; }
        public ElementSample Sample(Vector3 p) => ElementSample.Read(Zones,p,Rain);
        public bool Conducts(Vector3 p)
        {
            var sample=Sample(p);
            return sample.Earth<.55f && sample.Ice<.65f && (Rain>.45f || sample.Water>.35f);
        }
        readonly System.Random random=new(81273);
        readonly float[] previous=new float[6];
        float start, next=1080, duration=45;
        int sequence;
        static readonly Weather[] cycle={Weather.Cloudy,Weather.Rain,Weather.Storm,Weather.Mist,Weather.Snow,Weather.Clear};

        public void Set(Weather weather,float seconds)
        {
            for(int i=0;i<previous.Length;i++) previous[i]=Weight((Weather)i);
            start=Seconds;
            duration=seconds;
            Current=weather;
            next=start+random.Next(480,901);
        }

        float Weight(Weather weather)
        {
            float t=duration<=0?1:Mathf.SmoothStep(0,1,(Seconds-start)/duration);
            return Mathf.Lerp(previous[(int)weather],weather==Current?1:0,t);
        }

        public void Advance(float dt,IGameServer game)
        {
            Seconds+=dt;
            if(OverrideTime<0 && Seconds>=next) Set(cycle[sequence++%cycle.Length],random.Next(30,61));
            Zones.Clear();
            for(int i=0;i<game.Enemies.Count;i++)
            {
                var e=game.Enemies[i];
                if(e.Nocturnal)
                {
                    if(Night && !e.SpawnedTonight)
                    {
                        e.SpawnedTonight=true;
                        if(e.Health<=0)
                        {
                            e.Position=e.Aim=e.RoamCenter;
                            e.Health=e.Capacity;
                            e.Windup=e.Burst=e.Flash=e.knockbackTime=e.cooldown=0;
                            e.Alert=false;
                        }
                    }
                    if(!Night)
                    {
                        e.SpawnedTonight=false;
                        if(!e.Alert) e.Health=0;
                    }
                }
                if(e.Zone==null) continue;
                e.Zone.Advance(e.Position,e.Health>0,dt);
                if(e.Zone.Power>0) Zones.Add(e.Zone);
            }
            Local=Sample(game.Position);
            float frost=Local.Ice,dark=Local.Shadow,mist=Local.Steam;
            float blend=1-Mathf.Exp(-dt*.85f);
            LocalFrost=Mathf.Lerp(LocalFrost,frost,blend);
            Shadow=Mathf.Lerp(Shadow,dark,blend);
            Snow=Mathf.Lerp(Snow,Mathf.Max(frost,Weight(Weather.Snow)),blend);
            float snowfall=Weight(Weather.Snow);
            float rainRate=Weight(Weather.Rain)*.68f+Weight(Weather.Storm);
            float dryingTime=Mathf.Lerp(120,240,Night?1:Mathf.Max(Fog,1-Weight(Weather.Clear)));
            float oldCover=Cover;
            Cover=Mathf.Clamp01(Cover+dt*(snowfall/60-(1-snowfall)*(1+rainRate*2)/dryingTime));
            float melt=Mathf.Max(0,oldCover-Cover);
            Moisture=Mathf.Clamp01(Moisture+dt*(rainRate/32-(1-rainRate)/dryingTime)+melt*1.65f);
            Storm=Weight(Weather.Storm)*(1-Snow);
            Rain=Weight(Weather.Rain)*(1-Snow)*.68f+Storm;
            Fog=Mathf.Lerp(Fog,Mathf.Max(Mathf.Max(Weight(Weather.Mist),mist),Mathf.Max(Shadow*.85f,Snow*.5f)),blend);
            Cloud=Mathf.Clamp01(1-Weight(Weather.Clear)+Snow*.8f+Shadow);
        }
    }

    public sealed partial class LocalGameServer
    {
        public ValeClimate Climate { get; set; }
        public event System.Action<int,int> Arc;

        void Discharge(int source)
        {
            int target=-1;
            float best=25;
            for(int i=0;i<Enemies.Count;i++)
            {
                var e=Enemies[i];
                if(i==source || e.Health<=0 || e.Role==Raider.Chest || (e.Neutral && !e.Alert)) continue;
                float d=(e.Position-Enemies[source].Position).sqrMagnitude;
                if(d>=best || !Climate.Conducts(e.Position)) continue;
                target=i;
                best=d;
            }
            if(target<0) return;
            var victim=Enemies[target];
            int damage=Mathf.Min(victim.Health,Climate.Storm>.5f || Climate.Sample(victim.Position).Lightning>.35f?16:10);
            victim.Health-=damage;
            if(victim.Health==0) Fall(victim,Enemies[source].Position,1.4f);
            victim.Flash=.13f;
            Arc?.Invoke(source,target);
            Hit?.Invoke(target,damage);
        }
    }
}
