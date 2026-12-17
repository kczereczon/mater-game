#if UNITY_EDITOR
using UnityEngine;

namespace Mater
{
    public static class LootChecks
    {
        static void Check(bool success,string message)
        {
            if(!success) throw new System.InvalidOperationException(message);
        }

        public static void Run()
        {
            var catalog=LootCatalog.Load();
            catalog.goldChance=catalog.itemChance=1;
            LocalGameServer Fight(int level,Raider role=Raider.Sword)
            {
                var game=new LocalGameServer(false,loot:catalog);
                game.AddWildlife(new(){new Enemy{Position=Vector3.forward*2,Level=level,Health=1,Role=role,Neutral=true}});
                game.Step(new Intent(Vector3.zero,attack:true),.6f);
                return game;
            }
            Check(Fight(1,Raider.Chest).Drops.Count==0,"Chest dropped mob loot");
            var game=Fight(1);
            Check(game.Drops.Count==2 && game.Drops[0].Gold is >=1 and <=3,"Level one loot");
            var gold=game.Drops[0];
            var item=game.Drops[1];
            Check(gold.Owner==game.PlayerName && item.Owner==game.PlayerName && item.Item.source=="wildlife" &&
                  !string.IsNullOrEmpty(item.Item.description),"Loot metadata");
            game.Step(new Intent(Vector3.back),1);
            game.Step(new Intent(Vector3.zero,pickup:-1),.01f);
            Check(game.Drops.Count==2,"Nearest pickup range");
            game.Step(new Intent(Vector3.zero,pickup:item.Id),.01f);
            Check(game.CollectedItems==0,"Remote pickup");
            for(int i=0;i<80;i++) game.Step(default,.02f);
            Check(game.CollectedItems==1 && game.Drops.Count==1,"Walk to item");
            game.Step(new Intent(Vector3.zero,pickup:item.Id),.02f);
            Check(game.CollectedItems==1 && game.Drops.Count==1,"Duplicate pickup");
            game.Step(new Intent(Vector3.forward),.12f);
            game.Step(new Intent(Vector3.zero,pickup:-1),.01f);
            Check(game.CollectedGold==gold.Gold && game.Drops.Count==0,"Collect nearest gold");
            var high=Fight(21);
            Check(high.Drops[0].Gold is >=11 and <=13,"Level scaling");
            high.Step(default,91);
            Check(high.Drops.Count==0,"Expired loot");
            catalog.goldChance=catalog.itemChance=0;
            Check(Fight(1).Drops.Count==0,"Disabled loot");
        }
    }
}
#endif
