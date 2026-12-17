using UnityEngine;

namespace Mater
{
    public enum WarriorSkill { None, HeavyStrike, GroundSlam, BladeWhirlwind, BattleFury }
    public enum CastResult { None, Success, Locked, Busy, CoolingDown, LowMana, SelectTarget, OutOfRange }

    public readonly struct WarriorAbility
    {
        public readonly string Id, Title;
        public readonly int Slot, Level, Cost;
        public readonly float Cooldown, Range, Power, Duration, Impact;
        WarriorAbility(string id, string title, int slot, int level, int cost, float cooldown,
                       float range, float power, float duration, float impact)
        {
            Id=id; Title=title; Slot=slot; Level=level; Cost=cost; Cooldown=cooldown;
            Range=range; Power=power; Duration=duration; Impact=impact;
        }

        public const float FuryDuration=10, PulseInterval=.4f, StunDuration=.75f, ConeAngle=120;
        static readonly WarriorAbility[] Catalog={
            default,
            new("warrior_heavy_strike","Rozcięcie",3,1,10,5,2.5f,2.5f,.46f,.16f),
            new("warrior_ground_slam","Uderzenie ziemi",4,5,20,8,4,1.8f,.62f,.29f),
            new("warrior_blade_whirlwind","Wir ostrzy",5,10,30,12,3.5f,.9f,1.2f,.2f),
            new("warrior_battle_fury","Furia bojowa",6,15,25,30,0,0,.55f,.30f)
        };
        public static WarriorAbility Get(WarriorSkill skill) => Catalog[(int)skill];
    }

    public sealed partial class Enemy
    {
        public bool StunImmune { get; set; }
        public float StunRemaining { get; internal set; }
        internal bool TickStun(float dt)
        {
            if(StunRemaining<=0) return false;
            StunRemaining=Mathf.Max(0,StunRemaining-dt);
            return true;
        }
    }

    public sealed partial class LocalGameServer
    {
        public const int BaseDamage=20;
        public float MaxMana => 100;
        public float Mana { get; private set; }=100;
        public WarriorSkill Casting { get; private set; }
        public float CastTime { get; private set; }
        public float FuryRemaining { get; private set; }
        public const float BaseAttackSpeed=.65f;
        public float AttackSpeed => BaseAttackSpeed*(FuryRemaining>0 ? 1.2f : 1);
        public float PhysicalMultiplier => FuryRemaining>0 ? 1.1f : 1;
        public CastResult LastCast { get; private set; }
        public event System.Action<WarriorSkill> SkillPulse;
        readonly float[] cooldowns=new float[5];
        public float Cooldown(WarriorSkill skill) => cooldowns[(int)skill];
        float regenDelay;
        int pulse, victim;

        CastResult StartCast(WarriorSkill skill,int selected)
        {
            if((uint)skill>=cooldowns.Length || skill==WarriorSkill.None) return CastResult.None;
            var spec=WarriorAbility.Get(skill);
            if(PlayerLevel<spec.Level) return CastResult.Locked;
            if(Dodging || Casting!=WarriorSkill.None) return CastResult.Busy;
            if(Cooldown(skill)>0) return CastResult.CoolingDown;
            if(Mana<spec.Cost) return CastResult.LowMana;
            bool focused=(uint)selected<Enemies.Count && Enemies[selected].Health>0 &&
                Enemies[selected].Role!=Raider.Chest;
            if(skill==WarriorSkill.HeavyStrike && !focused) return CastResult.SelectTarget;
            if(focused && (skill==WarriorSkill.HeavyStrike || skill==WarriorSkill.GroundSlam))
            {
                var delta=Enemies[selected].Position-Position;
                if(skill==WarriorSkill.HeavyStrike)
                {
                    if(delta.sqrMagnitude>spec.Range*spec.Range) return CastResult.OutOfRange;
                    victim=selected;
                }
                if(delta.sqrMagnitude>.00001f) Facing=delta.normalized;
            }
            Mana-=spec.Cost;
            regenDelay=2;
            cooldowns[(int)skill]=spec.Cooldown;
            Combo=0;
            Guarding=false;
            target=null;
            Casting=skill;
            CastTime=0;
            pulse=0;
            return CastResult.Success;
        }

        void TickResources(float dt)
        {
            for(int i=1;i<cooldowns.Length;i++) cooldowns[i]=Countdown(cooldowns[i],dt);
            FuryRemaining=Countdown(FuryRemaining,dt);
            if(regenDelay>0) regenDelay=Countdown(regenDelay,dt);
            else Mana=Mathf.Min(MaxMana,Mana+5*dt);
        }

        static float Countdown(float time,float dt) => time<=dt+.0001f ? 0 : time-dt;

        void TickCast(Intent input,float dt)
        {
            var spec=WarriorAbility.Get(Casting);
            bool spin=Casting==WarriorSkill.BladeWhirlwind;
            if(spin)
            {
                float stride=runSpeed*.5f*Mathf.Min(dt,spec.Duration-CastTime);
                var step=target.HasValue ? Vector3.ClampMagnitude(target.Value-Position,stride)
                    : Vector3.ClampMagnitude(input.Move,1)*stride;
                Position=MovePlayer(Position+step);
                if(target==Position) target=null;
            }
            CastTime+=dt;
            if(Casting==WarriorSkill.BattleFury)
            {
                if(pulse==0 && CastTime+.00001f>=spec.Impact)
                {
                    pulse++;
                    FuryRemaining=WarriorAbility.FuryDuration;
                    SkillPulse?.Invoke(Casting);
                }
            }
            else if(pulse<(spin?3:1) && CastTime+.00001f>=spec.Impact+pulse*WarriorAbility.PulseInterval)
            {
                pulse++;
                StrikeId++;
                SkillPulse?.Invoke(Casting);
                bool single=Casting==WarriorSkill.HeavyStrike;
                int end=single?victim+1:Enemies.Count;
                for(int i=single?victim:0;i<end;i++)
                {
                    var e=Enemies[i];
                    if(e.Health<=0 || e.Role==Raider.Chest) continue;
                    var delta=e.Position-Position;
                    if(delta.sqrMagnitude>spec.Range*spec.Range) continue;
                    if(Casting==WarriorSkill.GroundSlam)
                    {
                        if(Vector3.Dot(Facing,delta)<delta.magnitude*Mathf.Cos(WarriorAbility.ConeAngle*.5f*Mathf.Deg2Rad)) continue;
                        if(!e.StunImmune && e.Role!=Raider.Warlord)
                        {
                            e.StunRemaining=WarriorAbility.StunDuration;
                            e.Windup=e.Burst=0;
                        }
                    }
                    PhysicalHit(i,BaseDamage*spec.Power,false);
                }
            }
            if(CastTime+.00001f>=spec.Duration) Casting=WarriorSkill.None;
        }

        void PhysicalHit(int index,float amount,bool finisher)
        {
            var enemy=Enemies[index];
            int damage=Mathf.Min(enemy.Health,Mathf.RoundToInt(amount*PhysicalMultiplier));
            enemy.Health-=damage;
            if(enemy.Health==0) Fall(enemy,Position,finisher?2.45f:1.65f);
            else if(enemy.Neutral) enemy.Alert=true;
            enemy.Flash=.13f;
            if(finisher && enemy.Health>0 && enemy.Camp==null)
            {
                enemy.knockback=Facing*8.5f;
                enemy.knockbackTime=.22f;
            }
            Hit?.Invoke(index,damage);
        }
    }
}
