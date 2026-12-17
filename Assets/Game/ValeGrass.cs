using UnityEngine;

namespace Mater
{
    // Terrain builds a billboard atlas. Keep the original cutouts and change vertex tints.
    sealed class ValeGrass
    {
        readonly Terrain terrain;
        readonly TerrainData original;
        readonly DetailPrototype[] plants;
        readonly Color[] healthy,dry;
        TerrainData runtime;
        Color last=Color.white;
        float nextChange;

        public ValeGrass(Terrain terrain)
        {
            this.terrain=terrain;
            original=terrain.terrainData;
            plants=original.detailPrototypes;
            healthy=new Color[plants.Length];
            dry=new Color[plants.Length];
            for(int i=0;i<plants.Length;i++)
            {
                healthy[i]=plants[i].healthyColor;
                dry[i]=plants[i].dryColor;
            }
        }

        public void Update(float snow,float wet,ElementSample local)
        {
            if(!terrain || plants.Length==0 || Time.time<nextChange) return;
            var tint=Color.Lerp(Color.white,new Color(.72f,.91f,.86f),wet);
            tint=Color.Lerp(tint,new Color(.46f,.28f,.19f),local.Fire);
            tint=Color.Lerp(tint,new Color(.72f,.6f,.49f),local.Earth);
            tint=Color.Lerp(tint,new Color(.55f,.39f,.79f),local.Shadow);
            tint=Color.Lerp(tint,new Color(1.1f,1.08f,.75f),local.Light);
            tint=Color.Lerp(tint,new Color(1.45f,1.15f,2.1f),snow);
            if(((Vector4)(last-tint)).sqrMagnitude<.008f && (tint!=Color.white || last==Color.white)) return;
            last=tint;
            nextChange=Time.time+1.5f;
            if(!runtime) runtime=Object.Instantiate(original);
            for(int i=0;i<plants.Length;i++)
            {
                plants[i].healthyColor=healthy[i]*tint;
                plants[i].dryColor=dry[i]*tint;
            }
            runtime.detailPrototypes=plants;
            if(terrain.terrainData!=runtime) terrain.terrainData=runtime;
        }

        public void Release()
        {
            if(terrain && runtime && terrain.terrainData==runtime) terrain.terrainData=original;
            if(runtime) Object.Destroy(runtime);
        }
    }
}
