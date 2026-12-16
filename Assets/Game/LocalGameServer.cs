using System.Collections.Generic;
using UnityEngine;

namespace Mater
{
    public readonly struct Intent
    {
        public readonly Vector3 Move;
        public readonly Vector3? Destination;
        public readonly bool Attack, Dodge, Guard;
        public Intent(Vector3 move, Vector3? destination = null, bool attack = false, bool dodge = false, bool guard = false)
        {
            Move = move;
            Destination = destination;
            Attack = attack;
            Dodge = dodge;
            Guard = guard;
        }
    }

    public sealed partial class Enemy
    {
        public const int MaxHealth = 100;
        public Vector3 Position { get; internal set; }
        public int Health { get; internal set; } = MaxHealth;
        public bool Alert { get; internal set; }
        public float Windup { get; internal set; }
        internal float cooldown;
        internal Vector3 knockback;
        internal float knockbackTime;
    }

    public interface IGameServer
    {
        Vector3 Position { get; }
        Vector3 Facing { get; }
        int Health { get; }
        int Combo { get; }
        float Swing { get; }
        bool Dodging { get; }
        bool Guarding { get; }
        float DodgeCooldown { get; }
        IReadOnlyList<Enemy> Enemies { get; }
        event System.Action<int,int> Hit; // Target index (-1 for player), damage.
        void Step(Intent input, float seconds);
    }

    public sealed partial class LocalGameServer : IGameServer
    {
        public const float DodgeDuration = .2f;
        public const float Limit = 19.5f;
        public const float Reach = 3.2f;
        public const float HalfAngle = 72;
        public const int MaxHealth = 150;
        static readonly float[] Durations = { .34f, .32f, .36f, .56f };
        static readonly int[] Damage = { 20, 22, 24, 40 };
        public Vector3 Position { get; private set; }
        public Vector3 Facing { get; private set; } = Vector3.forward;
        public int Health { get; private set; } = MaxHealth;
        public int Combo { get; private set; }
        public float Swing => Combo == 0 ? 0 : elapsed / Durations[Combo - 1];
        public bool Guarding { get; private set; }
        public bool Dodging => dash > 0;
        public float DodgeCooldown { get; private set; }
        public IReadOnlyList<Enemy> Enemies { get; private set; }
        public event System.Action<int,int> Hit;
        Vector3? target;
        float dash, elapsed;

        readonly Bounds[] obstacles;
        readonly float limit, runSpeed;
        readonly System.Func<Vector3, bool> walkable;

        public LocalGameServer(bool spawnEnemies = true, Bounds[] obstacles = null,
            float limit = Limit, float runSpeed = 6, System.Func<Vector3, bool> walkable = null)
        {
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
            if (Health == 0 || seconds <= 0) return;
            if (input.Destination.HasValue) target = Bound(input.Destination.Value);
            if (input.Move.sqrMagnitude > .0001f) target = null;
            if (input.Dodge && DodgeCooldown <= 0)
            {
                if (input.Move.sqrMagnitude > .0001f) Facing = input.Move.normalized;
                target = null;
                Combo = 0;
                dash = DodgeDuration;
                DodgeCooldown = .85f;
            }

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
            Guarding = input.Guard && !Dodging && Combo == 0;
            if (Dodging)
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
                    if (elapsed < impact && elapsed + dt >= impact) Strike();
                    elapsed += dt;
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
        }

        void Strike()
        {
            for (int i = 0; i < Enemies.Count; i++)
            {
                var enemy = Enemies[i];
                var offset = enemy.Position - Position;
                if (enemy.Health == 0 || offset.sqrMagnitude > Reach * Reach ||
                    Vector3.Dot(Facing, offset.normalized) < Mathf.Cos(HalfAngle * Mathf.Deg2Rad)) continue;
                int damage = Mathf.Min(enemy.Health, Damage[Combo - 1]);
                enemy.Health -= damage;
                if (enemy.Camp != null) enemy.Flash = .13f;
                if (Combo == 4 && enemy.Health > 0 && enemy.Camp == null)
                {
                    enemy.knockback = Facing * 8.5f;
                    enemy.knockbackTime = .22f;
                }
                Hit?.Invoke(i, damage);
            }
        }

        void Chase(int index, float dt)
        {
            var enemy = Enemies[index];
            var delta = Position - enemy.Position;
            float distance = delta.magnitude;
            if (enemy.knockbackTime > 0)
            {
                float push = Mathf.Min(dt, enemy.knockbackTime);
                enemy.Position = Bound(enemy.Position + enemy.knockback * push);
                enemy.knockbackTime -= push;
                enemy.knockback *= Mathf.Exp(-8 * push);
                return;
            }
            enemy.Alert = distance < (enemy.Alert ? 11 : 7.5f);
            enemy.cooldown -= dt;
            if (enemy.Windup > 0)
            {
                enemy.Windup -= dt;
                if (enemy.Windup <= 0 && distance < 2 && !Dodging)
                {
                    if (Guarding && Vector3.Dot(Facing, -delta.normalized) > .5f) return;
                    int damage = Mathf.Min(Health, 5);
                    Health -= damage;
                    Hit?.Invoke(-1, damage);
                }
                return;
            }
            if (!enemy.Alert) return;
            if (distance < 1.65f && enemy.cooldown <= 0)
            {
                enemy.Windup = .45f;
                enemy.cooldown = 2;
            }
            var velocity = delta.normalized * Mathf.Clamp((distance - 1.3f) * 5, -3, 2.6f);
            foreach (var other in Enemies)
            {
                if (other == enemy || other.Health == 0) continue;
                var gap = enemy.Position - other.Position;
                if (gap.sqrMagnitude < 1) velocity += gap.normalized * ((1 - gap.magnitude) * 9);
            }
            enemy.Position = Bound(enemy.Position + velocity * dt);
        }
    }
}
