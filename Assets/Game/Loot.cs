using System.Collections.Generic;
using UnityEngine;

namespace Mater
{
    [System.Serializable]
    public sealed class LootCatalog
    {
        public float goldChance, itemChance;
        public LootItem[] items;

        public static LootCatalog Load() =>
            JsonUtility.FromJson<LootCatalog>(Resources.Load<TextAsset>("Loot/Catalog").text);
    }

    [System.Serializable]
    public sealed class LootItem
    {
        public string id, name, description, source;
    }

    public sealed class GroundLoot
    {
        public readonly int Id, Gold;
        public readonly LootItem Item;
        public readonly string Owner, Label;
        public readonly Vector3 Origin, Position;
        public float Age { get; internal set; }

        internal GroundLoot(int id,string owner,Vector3 origin,Vector3 position,int gold,LootItem item)
        {
            Id=id;
            Owner=owner;
            Origin=origin;
            Position=position;
            Gold=gold;
            Item=item;
            Label=item==null ? $"Złoto × {gold}" : item.name;
        }
    }

    public sealed partial class LocalGameServer
    {
        public const float PickupRadius=3f;
        const float LootLifetime=90;
        public IReadOnlyList<GroundLoot> Drops=>drops;
        public int CollectedGold { get; private set; }
        public int CollectedItems { get; private set; }
        public event System.Action<GroundLoot> Collected;
        readonly List<GroundLoot> drops=new();
        readonly System.Random lootRandom=new();
        readonly LootCatalog catalog;
        int lastDropId;
        GroundLoot approaching;

        void DropLoot(Enemy enemy)
        {
            if(catalog==null) return;
            Vector3 side=Vector3.Cross(Vector3.up,Facing);
            Vector3 origin=enemy.Position;
            Vector3 Place(float offset)=>MoveOnGround(origin,origin+side*offset-Facing*.32f);
            if(lootRandom.NextDouble()<catalog.goldChance)
            {
                int level=Mathf.Max(1,enemy.Level);
                int amount=lootRandom.Next(1,4)+(level-1)/2;
                drops.Add(new GroundLoot(++lastDropId,PlayerName,origin,Place(-.56f),amount,null));
            }
            if(lootRandom.NextDouble()>=catalog.itemChance || catalog.items==null) return;
            string source=enemy.Camp==null?"wildlife":"bandit";
            LootItem chosen=null;
            int count=0;
            foreach(var item in catalog.items)
                if(item.source==source && lootRandom.Next(++count)==0) chosen=item;
            if(chosen!=null)
                drops.Add(new GroundLoot(++lastDropId,PlayerName,origin,Place(.56f),0,chosen));
        }

        void TickLoot(Intent input,float dt)
        {
            for(int i=drops.Count-1;i>=0;i--)
            {
                var drop=drops[i];
                drop.Age+=dt;
                if(drop.Age<LootLifetime) continue;
                if(drop==approaching) { approaching=null; target=null; }
                drops.RemoveAt(i);
            }
            if(Health<=0) return;
            if(input.Destination.HasValue || input.Move.sqrMagnitude>.0001f || input.Dodge ||
                input.Attack || input.Skill!=WarriorSkill.None)
            {
                if(approaching!=null) target=null;
                approaching=null;
            }
            if(input.Pickup!=0)
            {
                GroundLoot pick=null;
                float best=PickupRadius*PickupRadius;
                foreach(var drop in drops)
                {
                    if(drop.Owner!=PlayerName) continue;
                    float distance=(drop.Position-Position).sqrMagnitude;
                    if(input.Pickup==drop.Id) { pick=drop; break; }
                    if(input.Pickup==-1 && distance<=best) { best=distance; pick=drop; }
                }
                if(pick!=null)
                {
                    approaching=pick;
                    target=pick.Position;
                }
            }
            if(approaching==null) return;
            if((approaching.Position-Position).sqrMagnitude>PickupRadius*PickupRadius)
            {
                if(!target.HasValue) approaching=null;
                return;
            }
            var loot=approaching;
            approaching=null;
            target=null;
            if(loot.Owner!=PlayerName || !drops.Remove(loot)) return;
            CollectedGold+=loot.Gold;
            if(loot.Item!=null) CollectedItems++;
            Collected?.Invoke(loot);
        }
    }
}
