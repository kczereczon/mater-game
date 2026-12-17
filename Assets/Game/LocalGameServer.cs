using System.Collections.Generic;
using UnityEngine;

namespace Mater
{
    public readonly struct Intent
    {
        public readonly Vector3 Move;
        public readonly Vector3? Destination;
        public readonly WarriorSkill Skill;
        public readonly int Selected;
        public readonly int Pickup; // 0: none, -1: nearest, positive: explicit drop ID.
        public readonly bool Attack, Dodge, Guard;
        public Intent(Vector3 move, Vector3? destination = null, bool attack = false, bool dodge = false, bool guard = false,
                      WarriorSkill skill = WarriorSkill.None, int selected = -1, int pickup = 0)
        {
            Move = move;
            Destination = destination;
            Attack = attack;
            Dodge = dodge;
            Guard = guard;
            Skill = skill;
            Selected = selected;
            Pickup = pickup;
        }
    }

    public sealed partial class Enemy
    {
        public const int MaxHealth = 100;
        public int Level { get; internal set; } = 1;
        public Vector3 Position { get; internal set; }
        public int Health { get; internal set; } = MaxHealth;
        public bool Alert { get; internal set; }
        public bool Neutral { get; internal set; }
        public float Windup { get; internal set; }
        internal float cooldown;
        internal Vector3 Landing;
        internal Vector3 knockback;
        internal float knockbackTime;
    }

    public interface IGameServer
    {
        IReadOnlyList<GroundLoot> Drops { get; }
        int CollectedGold { get; }
        int CollectedItems { get; }
        event System.Action<GroundLoot> Collected;
        float Mana { get; }
        float MaxMana { get; }
        float Cooldown(WarriorSkill skill);
        float FuryRemaining { get; }
        WarriorSkill Casting { get; }
        float CastTime { get; }
        CastResult LastCast { get; }
        event System.Action<WarriorSkill> SkillPulse;
        string PlayerName { get; }
        int PlayerLevel { get; }
        Vector3 Position { get; }
        Vector3 Facing { get; }
        int Health { get; }
        int Combo { get; }
        float Swing { get; }
        bool Dodging { get; }
        bool Guarding { get; }
        float DodgeCooldown { get; }
        IReadOnlyList<Enemy> Enemies { get; }
        int StrikeId { get; }
        event System.Action<int,int> Hit; // Target index (-1 for player), damage.
        void Step(Intent input, float seconds);
    }

    public sealed partial class LocalGameServer : IGameServer
    {
        public string PlayerName => "Furismo";
        public int PlayerLevel { get; }
        public const float DodgeDuration = .2f;
        public const float Limit = 19.5f;
        public const float Reach = 3.2f;
        public const float HalfAngle = 72;
        public const int MaxHealth = 150;
        static readonly float[] Durations = { .34f, .32f, .36f, .56f };
        static readonly int[] Damage = { BaseDamage, 22, 24, 40 };
        public Vector3 Position { get; private set; }
        public Vector3 Facing { get; private set; } = Vector3.forward;
        public int Health { get; private set; } = MaxHealth;
        public int Combo { get; private set; }
        public float Swing => Combo == 0 ? 0 : elapsed / Durations[Combo - 1];
        public bool Guarding { get; private set; }
        public bool Dodging => dash > 0;
        public float DodgeCooldown { get; private set; }
        public IReadOnlyList<Enemy> Enemies { get; private set; }
        public int StrikeId { get; private set; }
        public event System.Action<int,int> Hit;
        Vector3? target;
        float dash, elapsed;

        readonly Bounds[] obstacles;
        readonly float limit, runSpeed;
        readonly System.Func<Vector3, bool> walkable;

        public LocalGameServer(bool spawnEnemies = true, Bounds[] obstacles = null,
            float limit = Limit, float runSpeed = 6, System.Func<Vector3, bool> walkable = null, int playerLevel = 1, LootCatalog loot = null)
        {
            catalog = loot;
            PlayerLevel = Mathf.Max(1, playerLevel);
            this.limit = limit;
            this.runSpeed = runSpeed;
            this.walkable = walkable;
            this.obstacles = obstacles ?? System.Array.Empty<Bounds>();
            if (!spawnEnemies)
            {
                Enemies = System.Array.Empty<Enemy>();
                return;
            }
            var group = new List<Enemy>();
            foreach (var center in new[] { Vector3.forward * 6, Vector3.left * 13,
                                          Vector3.right * 13, Vector3.back * 13 })
                for (int i = -2; i <= 2; i++)
                    group.Add(new Enemy { Position = center + Quaternion.Euler(0, 90, 0)
                        * center.normalized * (1.3f * i) + center.normalized * Mathf.Abs(i) * .5f });
            Enemies = group;
        }

        public void Step(Intent input, float seconds)
        {
            if (seconds <= 0) return;
            Climate?.Advance(seconds,this);
            TickLoot(input,seconds);
            if (Health == 0) return;
            if (input.Destination.HasValue) target = Bound(input.Destination.Value);
            if (input.Move.sqrMagnitude > .0001f) target = null;
            if (input.Dodge && DodgeCooldown <= 0 && Casting == WarriorSkill.None)
            {
                if (input.Move.sqrMagnitude > .0001f) Facing = input.Move.normalized;
                target = null;
                Combo = 0;
                dash = DodgeDuration;
                DodgeCooldown = .85f;
            }

            LastCast = StartCast(input.Skill, input.Selected);

            // Subdivide long frames so the strike and dodge windows are preserved.
            while (seconds > 0 && Health > 0)
            {
                float dt = Mathf.Min(seconds, 1f / 60);
                Tick(input, dt);
                seconds -= dt;
            }
        }

        Vector3 Bound(Vector3 p) => new Vector3(Mathf.Clamp(p.x, -limit, limit), 0,
                                                       Mathf.Clamp(p.z, -limit, limit));

        // Resolve each axis separately so the player slides along static walls.
        Vector3 MovePlayer(Vector3 next)
        {
            next = MoveOnGround(Position, next);
            if (next == Position) target = null;
            return next;
        }

        Vector3 MoveOnGround(Vector3 origin, Vector3 next)
        {
            next = Bound(next);
            const float radius = .42f;
            foreach (var box in obstacles)
            {
                var min = box.min - Vector3.one * radius;
                var max = box.max + Vector3.one * radius;
                if (origin.z > min.z && origin.z < max.z && next.x > min.x && next.x < max.x)
                    next.x = origin.x <= min.x ? min.x : max.x;
                if (next.x > min.x && next.x < max.x && next.z > min.z && next.z < max.z)
                    next.z = origin.z <= min.z ? min.z : max.z;
            }
            if (walkable != null && !walkable(next))
            {
                var slide = new Vector3(next.x, 0, origin.z);
                if (slide == origin || !walkable(slide)) slide = new Vector3(origin.x, 0, next.z);
                next = walkable(slide) ? slide : origin;
            }
            return next;
        }

        void Tick(Intent input, float dt)
        {
            DodgeCooldown = Mathf.Max(0, DodgeCooldown - dt);
            TickResources(dt);
            Guarding = input.Guard && !Dodging && Combo == 0 && Casting == WarriorSkill.None;
            if (Casting != WarriorSkill.None) TickCast(input, dt);
            else if (Dodging)
                Position = MovePlayer(Position + Facing * (16 * Mathf.Min(dt, dash)));
            else
            {
                var move = target.HasValue ? target.Value - Position : input.Move;
                if (Combo == 0 && move.sqrMagnitude > .0001f) Facing = move.normalized;
                if (Combo == 0 && !Guarding && input.Attack)
                {
                    Combo = 1;
                    elapsed = 0;
                }
                float stride = (Guarding ? 1.4f : Combo > 0 ? 2f : runSpeed) * dt;
                Position = MovePlayer(Position + (target.HasValue ? Vector3.ClampMagnitude(move, stride)
                    : Vector3.ClampMagnitude(move, 1) * stride));
                if (target.HasValue && Position == target.Value) target = null;

                if (Combo > 0)
                {
                    float duration = Durations[Combo - 1];
                    float impact = duration * .36f;
                    // One crossing per swing, regardless of render frame rate.
                    if (elapsed < impact && elapsed + dt * AttackSpeed >= impact) Strike();
                    elapsed += dt * AttackSpeed;
                    if (elapsed >= duration)
                    {
                        elapsed -= duration;
                        Combo = input.Attack ? Combo % 4 + 1 : 0;
                        if (move.sqrMagnitude > .0001f) Facing = move.normalized;
                    }
                }
            }

            for (int i = 0; i < Enemies.Count && Health > 0; i++)
                if (Enemies[i].Health > 0 && Enemies[i].Camp == null) Chase(i, dt);
            if (Camps != null) TickCamps(dt);
            dash = Mathf.Max(0, dash - dt);
            if (Health == 0)
            {
                Casting = WarriorSkill.None;
                FuryRemaining = 0;
            }
        }

        void Strike()
        {
            StrikeId++;
            int conductor = -1;
            for (int i = 0; i < Enemies.Count; i++)
            {
                var enemy = Enemies[i];
                var offset = enemy.Position - Position;
                if (enemy.Health == 0 || offset.sqrMagnitude > Reach * Reach ||
                    Vector3.Dot(Facing, offset.normalized) < Mathf.Cos(HalfAngle * Mathf.Deg2Rad)) continue;
                PhysicalHit(i, Damage[Combo - 1], Combo == 4);
                if (Combo == 4 && Climate?.Conducts(enemy.Position) == true && enemy.Role != Raider.Chest && conductor < 0)
                    conductor = i;
            }
            if (conductor >= 0) Discharge(conductor);
        }

        void Fall(Enemy enemy, Vector3 source, float distance)
        {
            enemy.Alert = false;
            enemy.Windup = enemy.Burst = 0;
            enemy.Landing = enemy.Position;
            if (enemy.Role == Raider.Chest) return;
            DropLoot(enemy);
            var direction = (enemy.Position-source).normalized;
            if (direction.sqrMagnitude < .01f) direction=Facing;
            for (int i=1;i<=12;i++)
            {
                var point=enemy.Position+direction*(distance*i/12);
                if (enemy.MobId!=null && WildlifePopulation.InCity(point)) break;
                if ((MoveOnGround(enemy.Landing,point)-point).sqrMagnitude>.0001f) break;
                enemy.Landing=point;
            }
        }

        Vector3 MoveWild(Vector3 from,Vector3 to)
        {
            var next=MoveOnGround(from,to);
            return WildlifePopulation.InCity(next)?from:next;
        }

        void Chase(int index, float dt)
        {
            var enemy = Enemies[index];
            var delta = Position - enemy.Position;
            bool wild = enemy.MobId != null;
            if (wild && !enemy.Alert && enemy.knockbackTime <= 0 && delta.sqrMagnitude > 125*125) return;
            bool safe = wild && WildlifePopulation.InCity(Position);
            if (safe)
            {
                enemy.Alert = false;
                enemy.Windup = 0;
            }
            float distance = delta.magnitude;
            enemy.Flash = Mathf.Max(0, enemy.Flash - dt);
            enemy.Burst = Mathf.Max(0, enemy.Burst - dt);
            if (enemy.TickStun(dt)) return;
            if (enemy.knockbackTime > 0)
            {
                float push = Mathf.Min(dt, enemy.knockbackTime);
                var pushed = enemy.Position + enemy.knockback * push;
                enemy.Position = wild ? MoveWild(enemy.Position,pushed) : Bound(pushed);
                enemy.knockbackTime -= push;
                enemy.knockback *= Mathf.Exp(-8 * push);
                return;
            }
            enemy.Alert = !safe && (enemy.Alert ? distance < 11f : !enemy.Neutral && distance < Mathf.Lerp(7.5f, 4f, Climate?.Fog ?? 0));
            enemy.cooldown -= dt;
            if (enemy.Windup > 0)
            {
                enemy.Windup = Mathf.Max(0, enemy.Windup - dt);
                if (enemy.Windup == 0) enemy.Burst = .25f;
                if (enemy.Windup <= 0 && distance < 2 && !Dodging)
                {
                    if (Guarding && Vector3.Dot(Facing, -delta.normalized) > .5f) return;
                    int damage = Mathf.Min(Health, 5);
                    Health -= damage;
                    Hit?.Invoke(-1, damage);
                }
                return;
            }
            if (!enemy.Alert)
            {
                if (enemy.MobId != null) Roam(enemy, dt);
                return;
            }
            if (distance < 1.65f && enemy.cooldown <= 0)
            {
                enemy.Duration = enemy.Windup = .45f;
                enemy.cooldown = 2;
            }
            var velocity = delta.normalized * Mathf.Clamp((distance - 1.3f) * 5, -3, 2.6f);
            foreach (var other in Enemies)
            {
                if (other == enemy || other.Health == 0) continue;
                var gap = enemy.Position - other.Position;
                if (gap.sqrMagnitude < 1) velocity += gap.normalized * ((1 - gap.magnitude) * 9);
            }
            var next = enemy.Position + velocity * dt;
            enemy.Position = wild ? MoveWild(enemy.Position,next) : MoveOnGround(enemy.Position,next);
        }
    }
}
