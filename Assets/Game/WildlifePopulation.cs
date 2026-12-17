using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mater
{
    [Serializable] public sealed class WildlifeCatalog
    {
        public WildlifeSpecies[] variants;
        public WildlifePack[] packs;
        public float spacing,sizeMultiplier=1;
        public string[] meadow,forest,outer;
    }
    [Serializable] public sealed class WildlifeSpecies
    {
        public string id,prefab,biome,element,title;
        public float radius,intensity=1,fadeSeconds=6;
        public int hp,level;
        public bool neutral,nocturnal;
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

        public static bool InCity(Vector3 p) => Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.z))<=102;

        public static List<Enemy> Build(TextAsset json,Func<Vector3,bool> allowed=null)
        {
            var catalog=JsonUtility.FromJson<WildlifeCatalog>(json.text);
            var variants=new Dictionary<string,WildlifeSpecies>();
            for(int i=0;i<catalog.variants.Length;i++) variants[catalog.variants[i].id]=catalog.variants[i];
            var result=new List<Enemy>();
            var random=new System.Random(81273);
            var centers=new List<Vector3>();
            float separation=catalog.spacing*.6f;
            float Roll() => (float)random.NextDouble();
            Vector3 Offset(float distance)
            {
                float angle=Roll()*Mathf.PI*2;
                return new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*distance;
            }
            bool Clear(Vector3 point) => !InCity(point) && (allowed==null || allowed(point));

            void Spawn(Vector3 center,string[] members,float wander)
            {
                int first=result.Count;
                foreach(string id in members)
                {
                    if(!variants.TryGetValue(id,out var species)) continue;
                    Vector3 p=center;
                    bool found=false;
                    for(int trial=0;trial<18 && !found;trial++)
                    {
                        p=center+Offset(2f+Roll()*3.6f);
                        found=Clear(p);
                        for(int j=first;j<result.Count && found;j++)
                            found=(result[j].Position-p).sqrMagnitude>6.25f;
                    }
                    if(!found) continue;
                    float size=Mathf.Lerp(species.scale[0],species.scale[1],Roll())*catalog.sizeMultiplier;
                    if(species.prefab is "wild-boar" or "giant-monitor-lizard" or "tiger") size*=1.12f;
                    var tint=ColorFromHex(species.tint[random.Next(species.tint.Length)]);
                    Enum.TryParse<Element>(species.element,true,out var kind);
                    result.Add(new Enemy{
                        Title=species.title,Level=Mathf.Max(1,species.level),
                        Zone=kind==Element.None?null:new ElementalZone(kind,species.radius,species.intensity,species.fadeSeconds),
                        MobId=species.id,PrefabName=species.prefab,Neutral=species.neutral,
                        Nocturnal=species.nocturnal,Capacity=species.hp,Health=species.nocturnal?0:species.hp,
                        PackId=centers.Count,Position=p,RoamCenter=p,RoamRadius=wander,RoamTimer=1+(float)random.NextDouble()*4,
                        Aim=p,VisualScale=Vector3.one*size,VisualTint=tint
                    });
                }
                if(result.Count>first) centers.Add(center);
            }

            foreach(var pack in catalog.packs)
            {
                var anchor=new Vector3(pack.at[0],0,pack.at[1]);
                if(InCity(anchor)) continue;
                var center=anchor;
                for(int trial=0;trial<48 && !Clear(center);trial++)
                    center=anchor+Offset(2+trial*.55f);
                if(Clear(center)) Spawn(center,pack.members,pack.wander);
            }

            if(catalog.spacing<32) return result;
            int edge=Mathf.FloorToInt(720/catalog.spacing);
            for(int x=-edge;x<=edge;x++)
            for(int z=-edge;z<=edge;z++)
            {
                var anchor=new Vector3(x,0,z)*catalog.spacing;
                for(int trial=0;trial<10;trial++)
                {
                    var center=anchor+Offset(catalog.spacing*(.08f+.35f*Roll()));
                    float range=Mathf.Max(Mathf.Abs(center.x),Mathf.Abs(center.z));
                    if(range<115 || !Clear(center)) continue;
                    bool crowded=false;
                    foreach(var other in centers)
                        if((other-center).sqrMagnitude<separation*separation){crowded=true;break;}
                    if(crowded) continue;
                    var pool=range<220?catalog.meadow:range<500?catalog.forest:catalog.outer;
                    var leader=variants[pool[random.Next(pool.Length)]];
                    var members=new string[random.Next(3,6)];
                    members[0]=leader.id;
                    for(int j=1;j<members.Length;j++)
                        members[j]=leader.companions[random.Next(leader.companions.Length)];
                    Spawn(center,members,random.Next(6,12));
                    break;
                }
            }
            return result;
        }
    }
}
