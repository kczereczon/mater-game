#if UNITY_EDITOR
using System;
using UnityEngine;
using static Mater.WarriorSkill;

namespace Mater
{
    // Same assembly for access to simulation setters, excluded from player builds.
    public static class WarriorChecks
    {
        static void Check(bool ok,string message)
        {
            if(!ok) throw new InvalidOperationException(message);
        }

        static Intent Cast(WarriorSkill skill,int selected=-1)=>new(Vector3.zero,skill:skill,selected:selected);
        static Enemy At(float x,float z)=>new(){Position=new Vector3(x,0,z),Neutral=true};
        static LocalGameServer Arena(params Enemy[] targets)
        {
            var game=new LocalGameServer(false,playerLevel:15);
            game.AddWildlife(new(targets));
            return game;
        }

        public static void Run()
        {
            foreach(var skill in new[]{GroundSlam,BladeWhirlwind,BattleFury})
            {
                var game=new LocalGameServer(false,playerLevel:WarriorAbility.Get(skill).Level-1);
                game.Step(Cast(skill),.01f);
                Check(game.LastCast==CastResult.Locked && game.Mana==100,"Level gate");
            }
            var hit=Arena(At(-2.5f,0),At(-2,0),At(0,2.51f));
            hit.Step(Cast(HeavyStrike),.01f);
            Check(hit.LastCast==CastResult.SelectTarget,"No selection");
            hit.Step(Cast(HeavyStrike,2),.01f);
            Check(hit.LastCast==CastResult.OutOfRange && hit.Mana==100,"Range");
            hit.Step(Cast(HeavyStrike,0),.5f);
            Check(hit.Enemies[0].Health==50 && hit.Enemies[1].Health==100 && hit.Facing==Vector3.left,"Single target");
            hit.Step(Cast(HeavyStrike,1),.01f);
            Check(hit.LastCast==CastResult.CoolingDown && hit.Mana==90,"Cooldown");
            hit.Step(default,4.49f);
            Check(hit.Cooldown(HeavyStrike)==0,"5 seconds");

            var focused=Arena(At(0,2),At(-2,0),At(-2,1),At(-5,0));
            focused.Step(Cast(GroundSlam,1),.01f);
            Check(focused.Facing==Vector3.left,"Slam faces focus at cast start");
            focused.Step(new Intent(Vector3.forward,selected:0),.30f);
            Check(focused.Enemies[0].Health==100 && focused.Enemies[1].Health==64 &&
                focused.Enemies[2].Health==64 && focused.Enemies[3].Health==100,"Locked focused cone");
            var slam=Arena(At(0,4),At(3,2),At(-3,1),At(0,-1),At(0,4.01f),At(0,2));
            slam.Enemies[1].Role=Raider.Warlord;
            slam.Enemies[5].StunImmune=true;
            slam.Step(new Intent(Vector3.back,skill:GroundSlam),.31f);
            int[] hp={64,64,100,100,100,64};
            for(int i=0;i<hp.Length;i++) Check(slam.Enemies[i].Health==hp[i],"Cone "+i);
            Check(slam.Enemies[0].StunRemaining>.70f && slam.Enemies[1].StunRemaining==0 &&
                slam.Enemies[5].StunRemaining==0,"Stun immunity");
            slam.Step(default,.76f);
            Check(slam.Enemies[0].StunRemaining==0 && slam.Enemies[0].Health==64,"Stun expiry");

            foreach(int fps in new[]{30,60,120})
            {
                var spin=Arena(At(0,-1),At(0,1));
                int pulses=0;
                spin.SkillPulse+=_=>pulses++;
                for(int i=0;i<fps*6/5;i++)
                {
                    if(i==fps/3) spin.Enemies[1].Position=Vector3.forward*18;
                    spin.Step(new Intent(Vector3.right,skill:i==0?BladeWhirlwind:None),1f/fps);
                }
                Check(spin.Enemies[0].Health==46 && spin.Enemies[1].Health==82 && pulses==3,"Whirlwind "+fps);
                Check(Mathf.Abs(spin.Position.x-3.6f)<.001f && spin.Casting==None,"Movement");
            }
            var basic=Arena(At(0,2));
            basic.Step(new Intent(Vector3.zero,attack:true),.17f);
            Check(basic.Enemies[0].Health==100,"Slower base swing");
            basic.Step(default,.03f);
            Check(basic.Enemies[0].Health==80,"Base swing contact");
            var buff=Arena(At(0,2));
            int activations=0;
            buff.SkillPulse+=skill=>{if(skill==BattleFury) activations++;};
            buff.Step(Cast(BattleFury),.28f);
            Check(buff.Casting==BattleFury && buff.FuryRemaining==0 && activations==0,"Fury windup");
            buff.Step(default,.03f);
            Check(buff.FuryRemaining>9.98f && activations==1,"Fury activation");
            buff.Step(default,.25f);
            Check(buff.Casting==None && activations==1,"Fury recovery");
            buff.Step(Cast(BattleFury),.01f);
            Check(buff.Mana==75 && buff.Enemies[0].Health==100 && buff.AttackSpeed==LocalGameServer.BaseAttackSpeed*1.2f,"Fury stacking");
            buff.Step(new Intent(Vector3.zero,attack:true),.17f);
            Check(buff.Enemies[0].Health==78,"Faster combo");
            buff.Step(Cast(HeavyStrike,0),.5f);
            Check(buff.Enemies[0].Health==23 && Mathf.Abs(buff.Cooldown(HeavyStrike)-4.5f)<.001f,"Fury damage");
            buff.Step(default,9.04f);
            Check(buff.FuryRemaining>0,"Full ten-second effect");
            buff.Step(default,.04f);
            Check(buff.PhysicalMultiplier==1 && buff.AttackSpeed==LocalGameServer.BaseAttackSpeed && Mathf.Abs(buff.Cooldown(BattleFury)-19.68f)<.002f,"Fury expiry");
            Debug.Log("Warrior checks passed");
        }
    }
}
#endif
