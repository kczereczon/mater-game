using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Mater
{
    public static class ValeFoliage
    {
        const int Resolution = 2048;
        const string Folder = "Assets/Game/CloudVale/";
        enum Plant { ShortGrass, WildGrass, Straw, Fern, Nettle, Daisy, Buttercup, Poppy, Lupine, Reed }

        public static string PlantVale()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.isDirty || scene.path != "Assets/Scenes/CloudVale.unity")
                throw new InvalidOperationException("Open the saved CloudVale scene in Edit Mode.");
            var terrain = GameObject.Find("Cloud Vale").GetComponent<Terrain>();
            var data = terrain.terrainData;
            if (AssetDatabase.GetAssetPath(data) != Folder + "Vale.asset" || data.detailPrototypes.Length != 0)
                throw new InvalidOperationException("Expected the original empty CloudVale detail layers.");
            var result = Paint(terrain);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save CloudVale.");
            return result;
        }

        internal static string Paint(Terrain terrain)
        {
            var data = terrain.terrainData;
            var prototypes = new List<DetailPrototype>();
            var ranges = new Dictionary<Plant,(int start,int count)>();
            void Add(Plant family, int count, float low, float high, float width)
            {
                ranges.Add(family, (prototypes.Count,count));
                for (int i = 1; i <= count; i++)
                {
                    var path = $"{Folder}Foliage/{family}{i}.png";
                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    if (!texture) throw new System.IO.FileNotFoundException(path);
                    prototypes.Add(new DetailPrototype {
                        prototypeTexture = texture, renderMode = DetailRenderMode.GrassBillboard,
                        minHeight = low, maxHeight = high, minWidth = low * width, maxWidth = high * width,
                        noiseSeed = 1301 + prototypes.Count, noiseSpread = .32f,
                        healthyColor = family <= Plant.WildGrass ? new Color(.72f,1f,.88f) : Color.white,
                        dryColor = family <= Plant.WildGrass ? new Color(.83f,.92f,.65f) : new Color(.9f,.93f,.81f),
                        positionJitter = 1
                    });
                }
            }
            Add(Plant.ShortGrass,4,.23f,.42f,2.1f);
            Add(Plant.WildGrass,4,.42f,.78f,1.35f);
            Add(Plant.Straw,3,.2f,.5f,1.2f);
            Add(Plant.Fern,3,.4f,.8f,1.35f);
            Add(Plant.Nettle,3,.2f,.45f,1.2f);
            Add(Plant.Daisy,2,.25f,.45f,1.15f);
            Add(Plant.Buttercup,2,.2f,.4f,1.2f);
            Add(Plant.Poppy,2,.3f,.55f,1.1f);
            Add(Plant.Lupine,2,.25f,.5f,1.1f);
            Add(Plant.Reed,3,.8f,1.5f,1);

            var mask = new bool[Resolution,Resolution];
            var origin = terrain.transform.position;
            float cell = data.size.x / Resolution;
            foreach (var box in terrain.gameObject.scene.GetRootGameObjects())
            foreach (var collider in box.GetComponentsInChildren<BoxCollider>())
            {
                var bounds = collider.bounds;
                bounds.Expand(2.4f);
                var a = (bounds.min - origin) / cell;
                var b = (bounds.max - origin) / cell;
                for (int z = Max(0,FloorToInt(a.z)); z <= Min(Resolution-1,CeilToInt(b.z)); z++)
                for (int x = Max(0,FloorToInt(a.x)); x <= Min(Resolution-1,CeilToInt(b.x)); x++)
                    mask[z,x] = true;
            }

            var ground = data.GetAlphamaps(0,0,data.alphamapWidth,data.alphamapHeight);
            var heights = data.GetHeights(0,0,Resolution+1,Resolution+1);
            var ids = new byte[Resolution,Resolution];
            var undergrowth = new byte[Resolution,Resolution];
            var density = new byte[Resolution,Resolution];
            var random = new System.Random(2719);
            int total = 0;
            for (int z=0; z<Resolution; z++)
            for (int x=0; x<Resolution; x++)
            {
                if (mask[z,x]) continue;
                int u=x/2, v=z/2;
                float h = heights[z,x]*data.size.y;
                float slope = Max(Abs(heights[z+1,x]-heights[z,x]), Abs(heights[z,x+1]-heights[z,x]))*data.size.y/cell;
                if (h < ValeLayout.Sea+.25f || slope>.85f || ground[v,u,7]>.15f ||
                    ground[v,u,4]+ground[v,u,5]>.08f) continue;
                float wx=(x+.5f)*cell+origin.x, wz=(z+.5f)*cell+origin.z;
                bool town = Max(Abs(wx),Abs(wz))<102;
                bool shore = h < ValeLayout.Sea+1.15f;
                bool camp = ground[v,u,3]>.3f && Array.Exists(ValeLayout.Camps,
                    p => (p-new Vector2(wx,wz)).sqrMagnitude<35*35);
                if (ground[v,u,3]>.16f && !camp) continue;
                if (shore && (Abs(wz)<6 || Abs(wz-495)<6 || Abs(wz+548)<6 ||
                    Abs(wz+236+(wx+274)*32/286)<6)) continue;
                float patch = PerlinNoise(x*.065f+3,z*.065f+8);
                double roll = random.NextDouble();
                int amount = 1;
                Plant family;
                if (shore)
                {
                    if (patch<.43f || roll>.66) continue;
                    family=Plant.Reed;
                    amount=2;
                }
                else if (camp || ground[v,u,2]>.2f && ground[v,u,2]<.5f)
                {
                    if (roll>(camp?.06:.52)) continue;
                    family=Plant.Straw;
                }
                else if (ground[v,u,2]>.6f)
                {
                    if (roll>.64) continue;
                    family=patch>.56f ? Plant.Fern : patch>.4f ? Plant.Nettle : Plant.ShortGrass;
                }
                else
                {
                    if (roll>.985) continue;
                    bool flowers=patch>(town?.55f:.63f) && roll<.65;
                    if (flowers)
                        family=(Plant)((int)Plant.Daisy+Min(3,(int)(PerlinNoise(x*.012f+32,z*.012f)*4)));
                    else if (patch>(town?.65f:.51f) && roll<.74) family=Plant.WildGrass;
                    else family=Plant.ShortGrass;
                    amount=flowers ? 2 : family==Plant.WildGrass ? 3 : patch>.47f ? 5 : 4;
                    if (family!=Plant.ShortGrass)
                    {
                        undergrowth[z,x]=(byte)(1+(x/38+z/41)%4);
                        total+=3;
                    }
                }
                var range=ranges[family];
                // Keep neighbouring cells in the same variety to limit batches per patch.
                int variant = (x/38*13 + z/41*7 + (int)(patch*2)) % range.count;
                ids[z,x]=(byte)(range.start+variant+1);
                density[z,x]=(byte)amount;
                total+=amount;
            }
            data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            data.SetDetailResolution(Resolution,32);
            data.detailPrototypes=prototypes.ToArray();
            var layer=new int[Resolution,Resolution];
            for (int i=0;i<prototypes.Count;i++)
            {
                for (int z=0;z<Resolution;z++)
                for (int x=0;x<Resolution;x++)
                    layer[z,x]=ids[z,x]==i+1 ? density[z,x] : undergrowth[z,x]==i+1 ? 3 : 0;
                data.SetDetailLayer(0,0,i,layer);
            }
            terrain.detailObjectDistance=78;
            terrain.detailObjectDensity=.94f;
            terrain.drawTreesAndFoliage=true;
            terrain.Flush();
            return $"{prototypes.Count} layers, {total} instances before density scaling";
        }
    }
}
