using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Mater.ValeLayout;
using static UnityEngine.Mathf;
using Random = System.Random;

namespace Mater
{
    public sealed class ValeBuilder
    {
        const string Folder="Assets/Game/CloudVale/";
        const string ScenePath="Assets/Scenes/CloudVale.unity";
        readonly Dictionary<string,GameObject> models=new();
        readonly List<BoxCollider> obstacles=new();
        readonly Transform[,] chunks=new Transform[6,6];
        readonly Random random=new(1742);
        ValeLayout map;
        TerrainData data;
        Transform parent;
        float Range(float low,float high) => Lerp(low,high,(float)random.NextDouble());

        public static string Build()
        {
            if(Application.isPlaying || SceneManager.sceneCount!=1 || SceneManager.GetActiveScene().isDirty)
                throw new System.InvalidOperationException("Save your scene and exit play mode first.");
            if(System.IO.File.Exists(ScenePath))
                throw new System.InvalidOperationException("CloudVale already exists.");
            return new ValeBuilder().Create();
        }

        string Create()
        {
            var previous=SceneManager.GetActiveScene();
            const string sourcePath="Assets/Scenes/JadeVillage.unity";
            var source=previous.path==sourcePath ? previous : EditorSceneManager.OpenScene(sourcePath,OpenSceneMode.Additive);
            var roots=source.GetRootGameObjects();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var player=Object.Instantiate(roots.First(g=>g.name=="Village Player")).GetComponent<Playground>();
            player.name="Vale Traveler";
            var sun=Object.Instantiate(roots.First(g=>g.name=="Morning sun"));
            sun.name="Late morning";
            sun.transform.rotation=Quaternion.Euler(43,-36,0);
            RenderSettings.sun=sun.GetComponent<Light>();
            RenderSettings.fog=true;
            RenderSettings.fogColor=new Color(.69f,.79f,.84f);
            RenderSettings.fogMode=FogMode.Linear;
            RenderSettings.fogStartDistance=90;
            RenderSettings.fogEndDistance=255;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.76f,.83f,.94f);
            RenderSettings.ambientEquatorColor=new Color(.63f,.65f,.7f);
            RenderSettings.ambientGroundColor=new Color(.49f,.42f,.34f);

            if(!AssetDatabase.IsValidFolder("Assets/Game/CloudVale")) AssetDatabase.CreateFolder("Assets/Game","CloudVale");
            map=new ValeLayout();
            foreach(var id in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Game/TripoLibrary/Prefabs"}))
            {
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(id));
                models[asset.name]=asset;
            }
            models["JadeGate"]=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/JadeGate/JadeGate.prefab");
            Landscape();
            Town();
            Outposts();
            Wilderness();
            player.landscape=Terrain.activeTerrains.First(t=>t.terrainData==data).GetComponent<TerrainCollider>();
            player.obstacles=obstacles.ToArray();
            player.waterLevel=Sea;
            player.actor.position=new Vector3(0,Ground(0,0),0);
            player.view.farClipPlane=260;
            player.view.transform.SetPositionAndRotation(new Vector3(0,Ground(0,0)+4.09f,-9.51f),Quaternion.Euler(18,0,0));
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            if(!EditorSceneManager.SaveScene(scene,ScenePath)) throw new System.IO.IOException(ScenePath);
            if(source!=previous) EditorSceneManager.CloseScene(source,true);
            EditorSceneManager.CloseScene(previous,true);
            SceneView.lastActiveSceneView?.LookAt(new Vector3(0,23,15),Quaternion.Euler(38,-26,0),80);
            return string.Join(", ",map.totals.Select((n,i)=>$"{(Zone)i} {100.0*n/ValeLayout.Grid/ValeLayout.Grid:F2}%"));
        }

        void Landscape()
        {
            data=AssetDatabase.LoadAssetAtPath<TerrainData>(Folder+"Vale.asset") ?? new TerrainData { heightmapResolution=2049,alphamapResolution=ValeLayout.Grid,size=new Vector3(1536,150,1536) };
            if(!AssetDatabase.Contains(data)) AssetDatabase.CreateAsset(data,Folder+"Vale.asset");
            data.SetHeights(0,0,map.heights);
            string[] names={"ground-mixed-grass-and-dirt","ground-dark-grass-and-moss",
                "ground-dark-forest-floor-leaves-and-stones","ground-brown-dirt-and-pebbles",
                "ground-irregular-rustic-cobblestone","stone-grey-slate-paving",
                "ground-light-sandy-gravel","stone-moss-covered-rock"};
            data.terrainLayers=names.Select((name,i)=>{
                var tex=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/ValeTextures/"+name+".png") ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/"+name+".png");
                if(!tex) throw new System.IO.FileNotFoundException(name);
                var existing=AssetDatabase.LoadAssetAtPath<TerrainLayer>(Folder+name+".terrainlayer");
                if(existing) return existing;
                var layer=new TerrainLayer{diffuseTexture=tex,tileSize=Vector2.one*(i==5?4:i==7?12:6)};
                AssetDatabase.CreateAsset(layer,Folder+name+".terrainlayer");
                return layer;
            }).ToArray();
            data.SetAlphamaps(0,0,map.Paint());
            var land=Terrain.CreateTerrainGameObject(data);
            land.name="Cloud Vale";
            land.transform.position=new Vector3(-768,0,-768);
            var terrain=land.GetComponent<Terrain>();
            terrain.drawInstanced=true;
            terrain.heightmapPixelError=3;
            terrain.basemapDistance=270;
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Ground.mat") ?? new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));
            if(!AssetDatabase.Contains(mat)) AssetDatabase.CreateAsset(mat,Folder+"Ground.mat");
            terrain.materialTemplate=mat;
            var water=GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name="Reed River and twin lakes";
            Object.DestroyImmediate(water.GetComponent<Collider>());
            water.transform.position=Vector3.up*Sea;
            water.transform.localScale=Vector3.one*153.6f;
            var surface=AssetDatabase.LoadAssetAtPath<Material>(Folder+"River.mat") ?? new Material(Shader.Find("Universal Render Pipeline/Lit"));
            surface.SetColor("_BaseColor",new Color(.13f,.34f,.36f));
            surface.SetFloat("_Smoothness",.86f);
            if(!AssetDatabase.Contains(surface)) AssetDatabase.CreateAsset(surface,Folder+"River.mat");
            EditorUtility.SetDirty(surface);
            AssetDatabase.SaveAssetIfDirty(surface);
            water.GetComponent<Renderer>().sharedMaterial=surface;
            water.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var world=new GameObject("Districts • 256 m").transform;
            for(int j=0;j<6;j++)
            for(int i=0;i<6;i++)
            {
                var group=new GameObject($"Sector {i+1}-{j+1}").transform;
                group.SetParent(world);
                group.position=new Vector3(i*256-768,0,j*256-768);
                chunks[j,i]=group;
            }
        }

        float Ground(float x,float z) => data.GetInterpolatedHeight((x+768)/1536,(z+768)/1536);
        Transform Sector(float x,float z) => chunks[Clamp((int)((z+768)/256),0,5),Clamp((int)((x+768)/256),0,5)];
        void Group(string name,float x,float z)
        {
            parent=new GameObject(name).transform;
            parent.SetParent(Sector(x,z));
            parent.position=new Vector3(x,Ground(x,z),z);
        }

        // Fit each imported model from its renderer bounds, including nested import rotations.
        void Place(string key,float x,float z,float size,float yaw=0,float solid=0,float sink=0)
        {
            var g=(GameObject)PrefabUtility.InstantiatePrefab(models[key],parent?parent:Sector(x,z));
            var t=g.transform;
            t.rotation=Quaternion.Euler(0,yaw,0);
            var renderers=g.GetComponentsInChildren<Renderer>();
            Bounds BoundsOf()
            {
                var b=renderers[0].bounds;
                foreach(var renderer in renderers) b.Encapsulate(renderer.bounds);
                return b;
            }
            var b=BoundsOf();
            t.localScale*=size/Max(b.size.y,Max(b.size.x,b.size.z));
            b=BoundsOf();
            t.position+=new Vector3(x-b.center.x,Ground(x,z)-b.min.y-sink,z-b.center.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            if(solid<=0) return;
            var box=g.AddComponent<BoxCollider>();
            b=BoundsOf();
            box.center=t.InverseTransformPoint(b.center);
            var scale=t.lossyScale;
            var extent=Quaternion.Inverse(t.rotation)*b.size;
            box.size=new Vector3(Abs(extent.x)*solid/scale.x,b.size.y/scale.y,Abs(extent.z)*solid/scale.z);
            obstacles.Add(box);
        }

        void Town()
        {
            Group("Bell Square • caravan exchange",0,0);
            Place("traditional-village-well",0,13,4,0,.7f);
            Place("traditional-mountain-temple",0,76,31,180,.72f);
            for(int side=-1;side<=1;side+=2)
            {
                Place("traditional-east-asian-watchtower",side*19,61,17,0,.7f);
                Place("weeping-willow",side*32,71,16);
                Place("ancient-stone-pillar",side*6,56,6,0,.75f);
                for(int k=0;k<4;k++)
                {
                    float z=k*7-10;
                    Place("traditional-market-stall",side*13,z+(k<2?-1:1),4.6f,side*90,.85f);
                    Place(k%2==0?"grain-sack":"traditional-ceramic-storage-jar",side*10.4f,z+1,1.25f);
                    Place("traditional-wooden-lantern",side*8,21+k*9,4);
                }
                Place("rustic-wooden-merchant-cart",side*21,-16,4,90);
                Place("traditional-garden-lantern",side*5,10,3.8f);
                Place("traditional-garden-lantern",side*6,-15,3.8f);
                for(int k=0;k<3;k++)
                {
                    Place("mature-oak-tree",side*22,23+k*8,12+k*2);
                    Place("rustic-wooden-village-bench",side*18,23+k*8,3,side*90);
                }
            }
            Group("Silk Street • inn and forge",0,-36);
            Place("traditional-east-asian-inn",-33,13,18,-90,.78f);
            Place("east-asian-village-blacksmith",33,13,18,90,.7f);
            Place("blacksmith-anvil",21,10,2);
            Place("rustic-wooden-weapon-rack",21,14,3,90);
            Place("traditional-east-asian-shop",14,-35,14,180,.7f);
            Place("traditional-village-warehouse",-29,-31,20,180,.8f);
            Place("traditional-east-asian-shop",30,-31,19,180,.75f);
            for(int i=0;i<6;i++)
                Place(i%2==0?"rustic-wooden-storage-barrel":"rustic-wooden-cargo-crate",-24+i*1.6f,-21,1.5f,i*13);

            for(int side=-1;side<=1;side+=2)
            {
                Group(side<0?"Mulberry Court":"Potters' Court",side*70,0);
                for(int row=-2;row<=2;row++)
                {
                    if(row==0 || side>0 && row>0 || side<0 && row==-1) continue;
                    float z=row*31;
                    Place("traditional-east-asian-house",side*63,z,17,90*side,.72f);
                    Place("traditional-east-asian-house-3d-model-1",side*84,z,15,-90*side,.7f);
                    Place("mature-birch-tree",side*74,z+9,13);
                    Place("traditional-paper-lantern",side*54,z+6,2);
                    Place("traditional-garden-lantern",side*51,z-6,3);
                }
                if(side<0) Place("traditional-village-well",-71,14,3,0,.8f);
                Place("traditional-east-asian-house",side*30,33,16,0,.75f);
                Place("traditional-east-asian-house",side*28,-68,17,180,.72f);
                for(int k=0;k<8;k++)
                    Place("mature-birch-tree",side*(35+k*7),-84+Range(-3,3),Range(11,17));
                Group(side<0?"West rampart":"East rampart",side*98,0);
                for(int k=-7;k<=7;k++)
                {
                    if(k==0) continue;
                    Place("stone-wall",side*98,k*13,13.2f,90,.96f,.15f);
                    Place("stone-wall",k*13,side*98,13.2f,0,.96f,.15f);
                }
                foreach(int corner in new[]{-1,1})
                {
                    Place("traditional-east-asian-watchtower",side*98,corner*98,23,0,.75f);
                    Place("traditional-wooden-lantern",side*6,corner*91,5);
                    Place("traditional-wooden-lantern",side*91,corner*6,5);
                }
                Place("JadeGate",0,side*98,19,side==1?180:0);
                Place("JadeGate",side*98,0,19,90*side);
                Group(side<0?"Pilgrims' garden":"Moon Observatory",side*166,0);
                Place(side<0?"ancient-ritual-altar":"mysterious-elemental-monolith",side*153,19,11,0,.55f);
                for(int k=0;k<12;k++)
                {
                    float a=PI*k/6;
                    Place(k%3==0?"weeping-willow":"traditional-garden-lantern",side*153+Cos(a)*13,19+Sin(a)*13,k%3==0?14:3);
                }
            }
            Group("Willow Pond",72,45);
            Place("weeping-willow",57,18,18);
            Place("weeping-willow",85,65,21);
            Place("weeping-willow",55,67,13);
            Place("traditional-garden-lantern",58,39,4);
            Place("traditional-garden-lantern",58,55,4);
            Place("rustic-wooden-village-bench",54,48,4,90);
            Place("ancient-stone-obelisk",73,81,8);
            for(int i=0;i<24;i++)
            {
                float a=i*PI/12;
                Place("mossy-forest-boulder",72+Cos(a)*13,46+Sin(a)*24,2+i%4,i*37,0,.65f);
            }
            Group("West • tea court",-72,-25);
            Place("traditional-east-asian-inn",-85,-26,19,90,.8f);
            for(int i=0;i<3;i++)
            {
                float z=-17-i*8;
                Place("rustic-wooden-table",-68,z,3);
                Place("rustic-wooden-village-bench",-68,z-2,2);
                Place("rustic-wooden-village-bench",-68,z+2,2,180);
                Place("traditional-wooden-lantern",-74,z,4);
                Place("mature-birch-tree",-58,z,12+i*2);
            }
            for(int i=0;i<52;i++)
            {
                float a=i*PI/26;
                Place("wild-meadow-flowers",-69+Cos(a)*14,-25+Sin(a)*14,1.3f,i*73);
            }
            Group("North • Gate of Echoes",0,165);
            Place("ancient-teleportation-gateway",0,161,22,90);
            Group("South • caravan yard",0,-152);
            for(int k=0;k<3;k++)
            {
                Place("traditional-village-warehouse",-26,-126-k*20,18,-90,.75f,.3f);
                Place("rustic-wooden-merchant-cart",-11,-126-k*20,5,45);
            }
        }

        void Outposts()
        {
            string[] names={"Raven Pass","Salt Road","Black Pine","Red Banner","Iron Hollow","Ash Circle","River Raiders"};
            string[] loot={"wooden-prisoner-cage","stolen-merchant-supplies","animal-hide-drying-rack",
                "rustic-wooden-weapon-rack","blacksmith-anvil","ancient-ritual-altar","rustic-wooden-merchant-cart"};
            for(int n=0;n<Camps.Length;n++)
            {
                var p=Camps[n];
                Group($"Camp {n+1} • {names[n]}",p.x,p.y);
                float angle=Round(Atan2(p.x,p.y)*Rad2Deg/90)*90;
                void Prop(string key,float x,float z,float size,float yaw=0,float solid=0)
                {
                    var q=Quaternion.Euler(0,angle,0)*new Vector3(x,0,z);
                    Place(key,p.x+q.x,p.y+q.z,size,yaw+angle,solid,.07f);
                }
                Prop("bandit-camp-entrance",0,-23,10);
                Prop("rustic-campfire",0,0,3);
                Prop("large-bandit-tent",0,14,11,0,.68f);
                Prop("rustic-bandit-watchtower",n%2==0?18:-18,17,15+n,0,.7f);
                for(int i=0;i<4;i++)
                {
                    float a=i*PI/2+n;
                    Prop(loot[n],Cos(a)*36,Sin(a)*36,3+i*.3f,i*90);
                }
                Prop(loot[n],-6,5,4);
                Prop("stolen-merchant-supplies",7,8,3);
                Prop("rustic-wooden-table",5,0,3);
                for(int side=-1;side<=1;side+=2)
                {
                    Prop("bandit-tent",side*14,-6,8,side*90,.7f);
                    if(n%3!=1 || side<0) Prop("bandit-tent",side*14,5,7,side*90,.7f);
                    else Prop("wooden-prisoner-cage",side*14,5,6,90,.8f);
                    Prop("bandit-faction-banner",side*6,-21,5);
                    Prop("rustic-standing-torch",side*4,-9,2.4f);
                    Prop("rustic-wooden-barricade",side*9,-28,5,side*30);
                    for(int i=-2;i<=2;i++)
                    {
                        if(i!=0) Prop("wooden-defensive-palisade",i*9,side*23,9,0,.95f);
                        if(i!=0 || n%2==0) Prop("wooden-defensive-palisade",side*23,i*9,9,90,.95f);
                    }
                    Prop("ancient-dead-tree",side*33,16,14);
                    Prop("rustic-bandit-watchtower",side*49,-41,12,0,.7f);
                    Prop("bandit-faction-banner",side*48,-46,5);
                }
            }
            string[] sites={"Sunken Oracle","Thunder Cairn","Den of the White Fang","Broken Court"};
            string[] landmark={"ancient-ritual-altar","mysterious-elemental-monolith","rock-cave-entrance","ancient-teleportation-gateway"};
            string[] beasts={"giant-forest-spider","hostile-brown-bear","tiger","giant-monitor-lizard"};
            for(int n=0;n<4;n++)
            {
                var p=Sanctums[n];
                Group(sites[n],p.x,p.y);
                Place(landmark[n],p.x,p.y+19,22,n==3?90:0,0,.4f);
                Place(beasts[n],p.x,p.y,5);
                for(int k=0;k<16;k++)
                {
                    if(k%4==0) continue;
                    float a=k*PI/8;
                    Place(k%3==0?"broken-ancient-stone-pillar":"ancient-stone-pillar",
                        p.x+Cos(a)*29,p.y+Sin(a)*29,Range(6,15),0,.65f,.4f);
                    Place(k%2==0?"ruined-ancient-temple-wall":"ancient-dead-tree",
                        p.x+Cos(a)*43,p.y+Sin(a)*43,Range(13,20),-k*22.5f,0,1.3f);
                }
            }
        }

        void Wilderness()
        {
            parent=null;
            string[] trees={"mature-forest-pine-tree","mature-oak-tree","mature-birch-tree","ancient-mountain-pine"};
            string[] rock={"mountain-cliff","mountain-cliff-corner","natural-mountain-rock-formation"};
            for(int j=0;j<192;j++)
            for(int i=0;i<192;i++)
            {
                float x=i*8-764+Range(-3,3),z=j*8-764+Range(-3,3);
                var zone=map.zones[Cell(z),Cell(x)];
                float r=Sqrt(x*x+z*z);
                float roll=Range(0,1);
                if(map.roads[Cell(z),Cell(x)]<8 || Ground(x,z)<Sea+.3f) continue;
                if(zone==Zone.Ridge)
                {
                    if(roll<.064f) Place(rock[random.Next(3)],x,z,Range(23,56),Range(0,360),0,11);
                    continue;
                }
                if(zone==Zone.Town && (Max(Abs(x),Abs(z))<108 || Abs(r-176)<9 ||
                    Abs(x)<42 || Abs(z)<42)) continue;
                var point=new Vector2(x,z);
                if(zone==Zone.Camp && Camps.Any(p=>(point-p).sqrMagnitude<62*62)) continue;
                if(zone==Zone.Ruin && Sanctums.Any(p=>(point-p).sqrMagnitude<53*53)) continue;
                if(zone==Zone.Water) continue;
                if(Ground(x,z)<Sea+2 && roll<.18f)
                    Place("weeping-willow",x,z,Range(10,18),Range(0,360),0,.45f);
                else if(roll<(zone==Zone.Forest?.58f:zone==Zone.Town?.15f:.044f))
                    Place(trees[random.Next(4)],x,z,Range(11,21),Range(0,360),0,.42f);
                else if(roll>.973f)
                    Place(i%3==0?"mossy-forest-boulder":"dense-forest-bush",x,z,Range(2,5),Range(0,360),0,.35f);
                else if(zone==Zone.Meadow && roll>.963f)
                    Place(i%2==0?"wild-boar":"hostile-red-fox",x,z,1.6f,Range(0,360));
            }
        }
    }
}
