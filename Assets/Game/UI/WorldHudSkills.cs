using UnityEngine;
using UnityEngine.InputSystem;

namespace Mater
{
    public sealed partial class WorldHud
    {
        public int Selected { get; private set; }=-1;
        public WarriorSkill Requested { get; private set; }
        int hovered=-1;
        string notice;
        float noticeUntil;
        static readonly string[] PadKeys={"X","A","B","Y"};
        static readonly string[] Details={
            "250%  •  2,5 m  •  Wybierz cel kliknięciem lub Tab / R3",
            "180%  •  Stożek 120° / 4 m  •  Ogłuszenie 0,75 s",
            "3 × 90%  •  3,5 m  •  Ruch 50% przez 1,2 s",
            "+20% szybkości ataku  •  +10% obrażeń przez 10 s"
        };

        bool Selectable(int i)
        {
            var e=game.Enemies[i];
            return e.Health>0 && e.Role!=Raider.Chest && (e.Position-game.Position).sqrMagnitude<=400;
        }

        public bool PickEnemy(Vector2 cursor)
        {
            float best=float.PositiveInfinity;
            Selected=-1;
            for(int i=0;i<game.Enemies.Count;i++)
            {
                if(!Selectable(i)) continue;
                var e=game.Enemies[i];
                var foot=player.Ground(e.Position);
                if(!camps || !camps.TryGetAnchor(e,out var top)) top=foot+Vector3.up*1.6f;
                var p=player.view.WorldToScreenPoint((foot+top)*.5f);
                if(p.z<=0) continue;
                float size=Mathf.Max(18,Vector2.Distance(p,player.view.WorldToScreenPoint(top)));
                float distance=Vector2.Distance(cursor,p)/size;
                if(distance<1.15f && distance<best){best=distance;Selected=i;}
            }
            return Selected>=0;
        }

        // Stable distance order, including ties in symmetrical packs.
        void CycleTarget()
        {
            float Distance(int i)=>(game.Enemies[i].Position-game.Position).sqrMagnitude;
            float current=Selected<0?-1:Distance(Selected);
            int next=-1,first=-1;
            for(int i=0;i<game.Enemies.Count;i++)
            {
                if(!Selectable(i)) continue;
                float d=Distance(i);
                if(first<0 || d<Distance(first)) first=i;
                if(d<current || d==current && i<=Selected) continue;
                if(next<0 || d<Distance(next)) next=i;
            }
            Selected=next<0?first:next;
        }

        static WarriorSkill ReadSkill(Keyboard keys,Gamepad pad)
        {
            bool rb=pad?.rightShoulder.isPressed==true;
            if(keys?.digit3Key.wasPressedThisFrame==true || rb && pad.buttonWest.wasPressedThisFrame) return WarriorSkill.HeavyStrike;
            if(keys?.digit4Key.wasPressedThisFrame==true || rb && pad.buttonSouth.wasPressedThisFrame) return WarriorSkill.GroundSlam;
            if(keys?.digit5Key.wasPressedThisFrame==true || rb && pad.buttonEast.wasPressedThisFrame) return WarriorSkill.BladeWhirlwind;
            if(keys?.digit6Key.wasPressedThisFrame==true || rb && pad.buttonNorth.wasPressedThisFrame) return WarriorSkill.BattleFury;
            return WarriorSkill.None;
        }

        public void ShowResult(CastResult result)
        {
            notice=result switch {
                CastResult.Locked=>$"Wymagany poziom {WarriorAbility.Get(Requested).Level}",
                CastResult.Busy=>"Trwa inny ruch",
                CastResult.CoolingDown=>"Umiejętność odnawia się",
                CastResult.LowMana=>"Za mało many",
                CastResult.SelectTarget=>"Wybierz przeciwnika  •  Klik / Tab / R3",
                CastResult.OutOfRange=>"Podejdź bliżej  •  Zasięg 2,5 m",
                _=>null
            };
            noticeUntil=notice==null?0:Time.time+1.35f;
        }

        Rect SkillRect(int i)=>new(Bar.x+612+109*i,Bar.y+22,92,95);

        void DrawFuryStatus()
        {
            float remaining=game.FuryRemaining;
            if(remaining<=0 || game.Health<=0) return;

            var spec=WarriorAbility.Get(WarriorSkill.BattleFury);
            var panel=new Rect(20,18,278,76);
            Box(panel,new Color(.66f,.49f,.28f,.95f));
            Box(new Rect(panel.x+2,panel.y+2,panel.width-4,panel.height-4),new Color(.075f,.045f,.035f,.97f));
            var icon=slots[spec.Slot-1];
            if(icon) GUI.DrawTexture(new Rect(panel.x+6,panel.y+6,64,64),icon);
            Text(new Rect(panel.x+70,panel.y+3,198,34),spec.Title,26);
            Text(new Rect(panel.x+70,panel.y+35,198,28),$"Aktywna  •  {Mathf.CeilToInt(remaining)} s",21);
            float fraction=Mathf.Clamp01(remaining/WarriorAbility.FuryDuration);
            Box(new Rect(panel.x+78,panel.y+64,182*fraction,4),new Color(1,.36f,.08f));
        }

        void DrawSkills()
        {
            bool pad=Gamepad.current?.rightShoulder.isPressed==true;
            for(int i=0;i<4;i++)
            {
                var skill=(WarriorSkill)(i+1);
                var spec=WarriorAbility.Get(skill);
                var r=SkillRect(i);
                float left=game.Cooldown(skill);
                bool locked=game.PlayerLevel<spec.Level;
                if(locked || left>0 || game.Mana<spec.Cost)
                    Box(new Rect(r.x,r.y+20,r.width,r.height-20),new Color(0,0,0,.62f));
                if(hovered==i || pad) Box(r,new Color(1,.75f,.2f,.15f));
                if(left>0) Text(r,$"{left:0.0}",27);
                string label=locked?$"Lv. {spec.Level}":$"{spec.Cost} MP";
                Text(new Rect(r.x,r.yMax-26,r.width,26),label,19);
                if(pad) Text(new Rect(r.x+28,r.y,64,25),"RB+"+PadKeys[i],18);
            }
            DrawFuryStatus();
            if(Time.time<noticeUntil && notice!=null)
                Text(new Rect(W/2-300,Bar.y-50,600,42),notice,25);
            else if(hovered>=0)
            {
                var spec=WarriorAbility.Get((WarriorSkill)(hovered+1));
                var r=new Rect(W/2-310,Bar.y-94,620,88);
                Box(r,new Color(.04f,.035f,.03f,.94f));
                Text(new Rect(r.x,r.y,620,44),$"{spec.Title}   •   {spec.Cost} MP   •   {spec.Cooldown} s   •   RB + {PadKeys[hovered]}",25);
                Text(new Rect(r.x,r.y+40,620,40),Details[hovered],21);
            }
        }
    }
}
