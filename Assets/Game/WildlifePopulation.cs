using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mater
{
    [Serializable] public sealed class WildlifeCatalog
    {
        public WildlifeSpecies[] variants;
        public WildlifePack[] packs;
    }
    [Serializable] public sealed class WildlifeSpecies
    {
        public string id,prefab,biome;
        public int hp;
        public float[] scale;
        public string[] tint,companions;
    }
    [Serializable] public sealed class WildlifePack
    {
        public string id,zone;
        public float[] at;
        public string[] members;
        public float wander;
    }
    public static class WildlifePopulation
    {
        static Color ColorFromHex(string hex)
        {
            if(ColorUtility.TryParseHtmlString(hex,out var color)) return color;
            return Color.white;
        }

        public static List<Enemy> Build(TextAsset json,Func<Vector3,Vector3> ground)
        {
            var catalog=JsonUtility.FromJson<WildlifeCatalog>(json.text);
            var variants=new Dictionary<string,(WildlifeSpecies,int)>();
            for(int i=0;i<catalog.variants.Length;i++) variants[catalog.variants[i].id]=(catalog.variants[i],i);
            var result=new List<Enemy>();
            var random=new System.Random(81273);
            foreach(var pack in catalog.packs)
            {
                var center=new Vector3(pack.at[0],0,pack.at[1]);
                for(int i=0;i<pack.members.Length;i++)
                {
                    if(!variants.TryGetValue(pack.members[i],out var entry)) continue;
                    var (species,prefab)=entry;
                    double angle=random.NextDouble()*Math.PI*2;
                    float radius=1.2f+(float)random.NextDouble()*2.2f;
                    var p=center+new Vector3(Mathf.Cos((float)angle)*radius,0,Mathf.Sin((float)angle)*radius);
                    p=ground(p);
                    float size=Mathf.Lerp(species.scale[0],species.scale[1],(float)random.NextDouble());
                    var tint=ColorFromHex(species.tint[random.Next(species.tint.Length)]);
                    result.Add(new Enemy{
                        MobId=species.id,PrefabIndex=prefab,Capacity=species.hp,Health=species.hp,
                        Position=p,RoamCenter=center,RoamRadius=pack.wander,RoamTimer=1+(float)random.NextDouble()*4,
                        Aim=center,VisualScale=Vector3.one*size,VisualTint=tint
                    });
                }
            }
            return result;
        }
    }
}
