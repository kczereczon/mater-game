using System.Collections.Generic;
using UnityEngine;

namespace Mater
{
    public enum Raider { Sword, Archer, Berserker, Shaman, Guard, Executioner, Warlord, Chest }
    public enum RaidSkill { Slash, Arrow, HeavyArrow, Slam, Fire, Heal, Sweep, Charge }

    public sealed partial class Enemy
    {
        public CampBattle Camp;
        public string MobId;
        public int PrefabIndex;
        public Vector3 VisualScale=Vector3.one;
        public Color VisualTint=Color.white;
        public Vector3 RoamCenter;
        public float RoamRadius;
        public float RoamTimer;
        public Raider Role;
        public int Capacity = MaxHealth;
        public Vector3 Aim, Origin;
        public RaidSkill Skill;
        public float Radius, Length, Duration, Flash, Burst;
        internal int sequence;
        public bool Line => Length > 0;
        public bool Contains(Vector3 point)
        {
            if (!Line) return (point-Aim).sqrMagnitude <= Radius*Radius;
            var direction = (Aim-Origin).normalized;
            var offset = point-Origin;
            float along = Vector3.Dot(direction,offset);
            return along >= 0 && along <= Length && Mathf.Abs(Vector3.Cross(direction,offset).y) <= Radius;
        }
    }

    public sealed class CampBattle
    {
        public readonly Vector3 Center, Forward;
        public readonly List<Enemy> Units = new();
        public int Stage;
        public float Timer;

        public CampBattle(Vector3 center, Vector3 forward)
        {
            Center = center;
            Forward = forward;
            foreach (var role in new[]{Raider.Chest, Raider.Sword, Raider.Archer, Raider.Berserker,
                         Raider.Shaman, Raider.Guard, Raider.Executioner, Raider.Warlord})
                Units.Add(new Enemy { Camp=this, Role=role, Health=0 });
            Spawn(0,0,-12);
        }

        void Spawn(int index, float side, float depth)
        {
            var e=Units[index];
            e.Position=Center+Forward*depth+Vector3.Cross(Vector3.up,Forward)*side;
            e.Capacity=e.Health=index switch { 0=>40, 4=>55, 5=>110, 6=>165, 7=>260, _=>65 };
            e.cooldown=.5f+index*.17f;
            e.sequence=0;
            e.Flash=e.Burst=e.Windup=0;
        }

        public void Advance()
        {
            switch (++Stage)
            {
                case 1: Spawn(1,-2,-7); Spawn(2,3,-4); break;
                case 2: Spawn(3,-2,-5); Spawn(4,3,-2); break;
                case 3: Spawn(5,2,-6); Spawn(6,-2,-3); break;
                case 4: Spawn(7,0,-5); break;
                case 5: Timer=60; break;
                default: Stage=0; Spawn(0,0,-12); break;
            }
        }
    }

    public sealed partial class LocalGameServer
    {
        public IReadOnlyList<CampBattle> Camps { get; private set; }
        public void AddWildlife(List<Enemy> animals)
        {
            var units=new List<Enemy>(Enemies);
            units.AddRange(animals);
            Enemies=units;
        }

        public void SetCamps(List<CampBattle> camps)
        {
            Camps=camps;
            var units=new List<Enemy>();
            foreach(var camp in camps) units.AddRange(camp.Units);
            Enemies=units;
        }

        static readonly RaidSkill[][] Patterns = {
            new[]{RaidSkill.Slash}, new[]{RaidSkill.HeavyArrow,RaidSkill.Arrow},
            new[]{RaidSkill.Slam,RaidSkill.Slash}, new[]{RaidSkill.Fire,RaidSkill.Heal},
            new[]{RaidSkill.Charge,RaidSkill.Sweep}, new[]{RaidSkill.Slam,RaidSkill.Charge,RaidSkill.Sweep},
            new[]{RaidSkill.Charge,RaidSkill.Fire,RaidSkill.Sweep,RaidSkill.Slam}
        };

        void TickCamps(float dt)
        {
            foreach(var camp in Camps)
            {
                if(camp.Stage==5) { if((camp.Timer-=dt)<=0) camp.Advance(); continue; }
                bool alive=false;
                foreach(var e in camp.Units)
                {
                    if(e.Health<=0) continue;
                    alive=true;
                    e.Flash=Mathf.Max(0,e.Flash-dt);
                    e.Burst=Mathf.Max(0,e.Burst-dt);
                    if(e.Role==Raider.Chest) continue;
                    if((Position-camp.Center).sqrMagnitude>32*32)
                    {
                        e.Windup=0;
                        var home=camp.Center-camp.Forward*5;
                        if((e.Position-home).sqrMagnitude>.01f)
                            e.Position=MoveOnGround(e.Position,Vector3.MoveTowards(e.Position,home,dt*3));
                        continue;
                    }
                    if(e.Windup>0)
                    {
                        e.Windup=Mathf.Max(0,e.Windup-dt);
                        if(e.Windup==0) Resolve(e);
                        continue;
                    }
                    if(e.Burst>0) continue;
                    var pattern=Patterns[(int)e.Role];
                    var skill=pattern[e.sequence%pattern.Length];
                    float range=skill switch { RaidSkill.Arrow or RaidSkill.HeavyArrow or RaidSkill.Fire or RaidSkill.Heal=>13,
                        RaidSkill.Charge=>7, _=>2.1f };
                    var delta=Position-e.Position;
                    e.cooldown-=dt;
                    if(delta.magnitude>range)
                    {
                        var velocity=delta.normalized*3.4f;
                        foreach(var ally in camp.Units)
                        {
                            if(ally==e || ally.Health<=0) continue;
                            var gap=e.Position-ally.Position;
                            if(gap.sqrMagnitude<1.44f) velocity+=gap.normalized*((1.2f-gap.magnitude)*6);
                        }
                        e.Position=MoveOnGround(e.Position,e.Position+velocity*dt);
                        continue;
                    }
                    if(e.cooldown>0) continue;
                    e.sequence++;
                    e.Skill=skill;
                    e.Origin=e.Position;
                    e.Length=skill switch { RaidSkill.Arrow or RaidSkill.HeavyArrow=>15, RaidSkill.Charge=>8, _=>0 };
                    e.Radius=skill switch { RaidSkill.Arrow=>.45f,RaidSkill.HeavyArrow=>.9f,RaidSkill.Charge=>1.3f,
                        RaidSkill.Heal=>7,RaidSkill.Sweep=>3.6f,RaidSkill.Slam=>3,_=>1.75f };
                    e.Aim=e.Line ? e.Position+(delta.sqrMagnitude>.001f?delta.normalized:Facing)*e.Length :
                        skill==RaidSkill.Fire ? Position : skill==RaidSkill.Slash ? e.Position+delta*.55f : e.Position;
                    e.Duration=e.Windup=skill switch { RaidSkill.Slash or RaidSkill.Arrow=>.58f,RaidSkill.HeavyArrow=>1.35f,_=>1.05f };
                    e.cooldown=e.Duration+(e.Role==Raider.Warlord ? .8f : 1.45f);
                }
                if(!alive) camp.Advance();
            }
        }


        void ChaseWildlife(Enemy e,float dt)
        {
            var delta=Position-e.Position;
            float distance=delta.magnitude;
            e.Alert=distance<(e.Alert?13:8);
            e.cooldown-=dt;
            if(e.Windup>0)
            {
                e.Windup=Mathf.Max(0,e.Windup-dt);
                if(e.Windup==0 && distance<2.2f && !Dodging)
                {
                    if(!(Guarding && Vector3.Dot(Facing,-delta.normalized)>.5f))
                    { Health=Mathf.Max(0,Health-7); Hit?.Invoke(-1,7); }
                }
                return;
            }
            if(e.Alert && distance<2f && e.cooldown<=0){e.Windup=.62f;e.cooldown=2.2f;return;}
            Vector3 destination;
            float speed;
            if(e.Alert && distance>1.5f){destination=Position;speed=3.1f;}
            else
            {
                e.RoamTimer-=dt;
                if(e.RoamTimer<=0){e.RoamTimer=Random.Range(2f,5f);var a=Random.insideUnitCircle*e.RoamRadius;e.Aim=e.RoamCenter+new Vector3(a.x,0,a.y);}
                destination=e.Aim;speed=1.15f;
            }
            if((destination-e.Position).sqrMagnitude>.16f)
            {
                var velocity=(destination-e.Position).normalized*speed;
                foreach(var other in Enemies)
                {
                    if(other==e||other.Health<=0||other.MobId!=e.MobId)continue;
                    var gap=e.Position-other.Position;
                    if(gap.sqrMagnitude<1.8f)velocity+=gap.normalized*((1.35f-gap.magnitude)*3);
                }
                e.Position=MoveOnGround(e.Position,e.Position+velocity*dt);
            }
        }
        void Resolve(Enemy e)
        {
            e.Burst=.25f;
            if(e.Skill==RaidSkill.Heal)
            {
                foreach(var ally in e.Camp.Units)
                    if(ally.Health>0 && e.Contains(ally.Position)) ally.Health=Mathf.Min(ally.Capacity,ally.Health+16);
                return;
            }
            if(Dodging || !e.Contains(Position) || (Guarding && Vector3.Dot(Facing,(e.Position-Position).normalized)>.5f)) return;
            int amount=e.Skill switch { RaidSkill.HeavyArrow=>24,RaidSkill.Arrow or RaidSkill.Slash=>7,
                RaidSkill.Slam=>20,_=>14 };
            int damage=Mathf.Min(Health,amount);
            Health-=damage;
            Hit?.Invoke(-1,damage);
        }
    }
}
