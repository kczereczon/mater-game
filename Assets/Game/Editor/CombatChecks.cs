using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Mater
{
    public static class CombatChecks
    {
        static void Check(bool success, string message)
        {
            if (!success) throw new InvalidOperationException(message);
        }

        [MenuItem("Mater/Run combat checks")]
        public static void Run()
        {
            var attack = new Intent(Vector3.zero, attack: true);
            foreach (int fps in new[] { 30, 60, 120 })
            {
                var game = new LocalGameServer();
                game.Step(default, 1.65f);
                Check(game.Enemies.Count == 20 && game.Enemies.Count(e => e.Alert) == 5, "Aggro");
                var hits = new HashSet<(int, int)>();
                game.Hit += (i, amount) =>
                {
                    if (i >= 0) Check(hits.Add((game.Combo, i)), "Repeated hit");
                };
                for (int i = 0; i < fps * 2; i++) game.Step(attack, 1f / fps);
                Check(hits.Count(h => h.Item1 == 1) >= 2, "Multiple targets");
                Check(hits.Select(h => h.Item1).Distinct().Count() == 4, "Four swings");
                Check(game.Enemies.Any(e => e.Health == 0), "Enemy death");
                game.Step(default, 1);
                Check(game.Combo == 0, "Release attack");
            }

            var reverse = new LocalGameServer();
            reverse.Step(default, 1.65f);
            reverse.Step(new Intent(Vector3.back, attack: true), .2f);
            Check(reverse.Enemies.All(e => e.Health == Enemy.MaxHealth), "Hit behind player");

            var dodge = new LocalGameServer();
            for (int i = 0; i < 180 && !dodge.Enemies.Any(e => e.Windup > 0 && e.Windup < .06f); i++)
                dodge.Step(default, 1f / 60);
            Check(dodge.Enemies.Any(e => e.Windup > 0), "Enemy windup");
            dodge.Step(new Intent(Vector3.forward, dodge: true), .1f);
            Check(dodge.Dodging && dodge.Health == LocalGameServer.MaxHealth, "Dodge immunity");
            dodge.Step(new Intent(Vector3.back, dodge: true), .15f);
            Check(!dodge.Dodging && dodge.Position.z > 3, "Dodge cooldown");

            var idle = new LocalGameServer();
            idle.Step(default, 30);
            Check(idle.Health == 0, "Player death");
            WarriorChecks.Run();
            LootChecks.Run();
            Debug.Log("Combat checks passed");
        }
    }
}
