using UnityEngine;

namespace Mater
{
    public sealed class ValeWeather : MonoBehaviour
    {
        public bool preview;
        public Weather previewWeather;
        [Range(0,60)] public float previewMinute=10;
        readonly ValeClimate climate=new();
        LocalGameServer game;
        ValeMaterials materials;
        ValeGrass grass;
        ZoneEffects effects;
        internal void Coat(Transform root)
        {
            foreach(var r in root.GetComponentsInChildren<Renderer>(true)) materials.Apply(r,false);
        }

        Camera eye;
        Transform actor;
        System.Func<Vector3,Vector3> ground;
        Light sun;
        Quaternion rotation;
        Color sky,horizon,earth,lightColor,background,fog;
        float intensity,near,far;
        ParticleSystem rain,snow;
        Material flakes,surface;
        internal Material Mist => flakes;
        Mesh patch;
        MeshRenderer cover;
        const int N=81;
        readonly Vector3[] vertices=new Vector3[N*N];
        LineRenderer arc;
        float arcUntil,nextFlash,flashTime=-10;
        AudioSource shower,thunder;
        readonly System.Random random=new(1603);
        Weather last, resume;
        bool wasPreview;

        public void Bind(LocalGameServer server,Camera camera,Transform player,System.Func<Vector3,Vector3> sample)
        {
            if(game!=null) game.Arc-=Discharge;
            game=server;
            game.Climate=climate;
            game.Arc+=Discharge;
            if(eye) return;
            eye=camera;
            materials=new ValeMaterials();
            var terrain=GetComponent<Playground>().landscape.GetComponent<Terrain>();
            if(terrain) grass=new ValeGrass(terrain);
            foreach(var root in gameObject.scene.GetRootGameObjects())
                foreach(var r in root.GetComponentsInChildren<Renderer>(true)) materials.Apply(r,true);
            actor=player;
            ground=sample;
            sun=RenderSettings.sun;
            if(sun)
            {
                rotation=sun.transform.rotation;
                lightColor=sun.color;
                intensity=sun.intensity;
            }
            sky=RenderSettings.ambientSkyColor;
            horizon=RenderSettings.ambientEquatorColor;
            earth=RenderSettings.ambientGroundColor;
            background=eye.backgroundColor;
            fog=RenderSettings.fogColor;
            near=RenderSettings.fogStartDistance;
            far=RenderSettings.fogEndDistance;
            flakes=new Material(Resources.Load<Shader>("ValeSurface"));
            surface=new Material(flakes);
            effects=new ZoneEffects(Child("Elemental motes"),flakes,sample);
            rain=Precipitation(false);
            snow=Precipitation(true);
            shower=Sound(false);
            thunder=Sound(true);
            arc=Child("Wet discharge").AddComponent<LineRenderer>();
            arc.sharedMaterial=Resources.Load<Material>("Raid/Glow");
            arc.startColor=arc.endColor=new Color(.32f,.78f,1);
            arc.widthMultiplier=.085f;
            arc.positionCount=12;
            arc.enabled=false;
            var tile=Child("Ground moisture");
            patch=new Mesh{name="Weather surface"};
            patch.MarkDynamic();
            var uv=new Vector2[N*N];
            var indices=new int[(N-1)*(N-1)*6];
            int k=0;
            for(int i=0;i<vertices.Length;i++)
            {
                uv[i]=new Vector2(i%N,i/N)/(N-1);
                if(i%N==N-1 || i/N==N-1) continue;
                indices[k++]=i; indices[k++]=i+N; indices[k++]=i+1;
                indices[k++]=i+1; indices[k++]=i+N; indices[k++]=i+N+1;
            }
            patch.vertices=vertices;
            patch.uv=uv;
            patch.triangles=indices;
            tile.AddComponent<MeshFilter>().sharedMesh=patch;
            cover=tile.AddComponent<MeshRenderer>();
            cover.sharedMaterial=surface;
            cover.enabled=false;
        }

        GameObject Child(string label)
        {
            var obj=new GameObject(label);
            obj.transform.SetParent(transform,false);
            return obj;
        }

        ParticleSystem Precipitation(bool ice)
        {
            var ps=Child(ice?"Snow":"Rain").AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startSpeed=0;
            main.startLifetime=ice?7:1.55f;
            main.startColor=ice?new Color(.92f,.97f,1,.91f):new Color(.65f,.8f,.94f,.52f);
            main.startSize=ice?new ParticleSystem.MinMaxCurve(.045f,.125f):new ParticleSystem.MinMaxCurve(.025f,.045f);
            main.maxParticles=4200;
            var shape=ps.shape;
            shape.shapeType=ParticleSystemShapeType.Box;
            shape.scale=new Vector3(38,1,38);
            var velocity=ps.velocityOverLifetime;
            velocity.enabled=true;
            velocity.space=ParticleSystemSimulationSpace.World;
            velocity.x=ice?.55f:2;
            velocity.y=ice?-2.4f:-17;
            velocity.z=.38f;
            var noise=ps.noise;
            noise.enabled=ice;
            noise.strength=.6f;
            noise.frequency=.38f;
            var draw=ps.GetComponent<ParticleSystemRenderer>();
            draw.sharedMaterial=flakes;
            if(!ice){draw.renderMode=ParticleSystemRenderMode.Stretch;draw.velocityScale=.038f;draw.lengthScale=1;}
            Emit(ps,0);
            ps.Play();
            return ps;
        }

        static void Emit(ParticleSystem ps,float rate)
        {
            var emission=ps.emission;
            emission.rateOverTime=rate;
        }

        AudioSource Sound(bool boom)
        {
            const int rate=22050;
            var source=Child(boom?"Thunder":"Rain ambience").AddComponent<AudioSource>();
            var samples=new float[rate*(boom?4:8)];
            float low=0,slow=0;
            for(int i=0;i<samples.Length;i++)
            {
                float n=(float)random.NextDouble()*2-1;
                low+=(n-low)*(boom?.04f:.54f);
                slow+=(low-slow)*.045f;
                float t=(float)i/rate;
                samples[i]=boom?Mathf.Clamp((slow*6+low*.7f)*Mathf.Exp(-t*1.25f)*Mathf.Clamp01(t*50),-1,1):
                    (low-slow)*(.48f+.08f*Mathf.Sin(t*Mathf.PI));
            }
            source.clip=AudioClip.Create(source.name,samples.Length,1,rate,false);
            source.clip.SetData(samples,0);
            source.loop=!boom;
            source.volume=boom?.65f:0;
            if(!boom) source.Play();
            return source;
        }

        void Discharge(int a,int b)
        {
            var start=ground(game.Enemies[a].Position)+Vector3.up*.68f;
            var end=ground(game.Enemies[b].Position)+Vector3.up*.68f;
            for(int i=0;i<12;i++)
                arc.SetPosition(i,Vector3.Lerp(start,end,i/11f)+Vector3.up*(i==0||i==11?0:(float)random.NextDouble()*.45f-.16f));
            arcUntil=Time.time+.2f;
        }

        void Update()
        {
            if(preview && !wasPreview) resume=climate.Current;
            if(!preview && wasPreview) climate.Set(resume,3);
            if(preview && (!wasPreview || last!=previewWeather))
            {
                climate.Set(previewWeather,0);
                last=previewWeather;
            }
            wasPreview=preview;
            climate.OverrideTime=preview?previewMinute*60:-1;
        }

        void LateUpdate()
        {
            if(!eye) return;
            float time=climate.DayTime;
            float altitude=time<2400?Mathf.Sin(time*Mathf.PI/2400):-Mathf.Sin((time-2400)*Mathf.PI/1200);
            float daylight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.17f,.26f,altitude));
            float sunset=1-Mathf.SmoothStep(0,1,Mathf.Abs(altitude)*2.8f);
            float cloud=climate.Cloud;
            float dark=climate.Shadow;
            float wet=climate.Rain;
            float ice=climate.Snow;
            if(climate.Storm>.5f && Time.time>=nextFlash)
            {
                flashTime=Time.time;
                nextFlash=Time.time+random.Next(9,24);
                thunder.PlayDelayed(.8f+(float)random.NextDouble()*1.8f);
            }
            float flash=Mathf.Exp(-12*(Time.time-flashTime));
            var tint=Color.Lerp(new Color(.29f,.42f,.72f),Color.white,daylight);
            tint=Color.Lerp(tint,new Color(1,.54f,.34f),sunset*.55f);
            tint=Color.Lerp(tint,new Color(.63f,.78f,.98f),ice*.5f);
            tint=Color.Lerp(tint,new Color(.43f,.31f,.62f),dark*.8f);
            var local=climate.Local;
            tint=Color.Lerp(tint,new Color(1,.51f,.27f),local.Fire*.48f);
            tint=Color.Lerp(tint,new Color(1,.9f,.55f),local.Light*.5f);
            tint=Color.Lerp(tint,new Color(.47f,.87f,.95f),local.Water*.32f);
            tint=Color.Lerp(tint,new Color(.56f,.64f,1),local.Lightning*.36f);
            float brightness=Mathf.Lerp(.48f,1,daylight)*(1-.28f*cloud-.17f*climate.Storm)+flash*.64f;
            brightness+=local.Light*.23f+local.Lightning*.06f*Mathf.Sin(Time.time*7);
            if(sun)
            {
                sun.transform.rotation=Quaternion.Euler(9+Mathf.Abs(altitude)*49,rotation.eulerAngles.y+(time-600)*.1f,0);
                sun.color=Color.Lerp(lightColor*tint,new Color(.69f,.81f,1),cloud*.68f);
                sun.intensity=intensity*(.28f+.72f*daylight)*(1-.65f*cloud)*(1-.45f*dark)+flash*3;
            }
            RenderSettings.ambientSkyColor=sky*tint*brightness;
            RenderSettings.ambientEquatorColor=horizon*tint*brightness;
            RenderSettings.ambientGroundColor=earth*tint*brightness;
            var air=Color.Lerp(fog,new Color(.68f,.71f,.77f),cloud)*tint*brightness;
            air.a=1;
            eye.backgroundColor=RenderSettings.fogColor=air;
            float density=Mathf.Max(climate.Fog,wet*.61f);
            RenderSettings.fogStartDistance=Mathf.Lerp(near,3,density);
            RenderSettings.fogEndDistance=Mathf.Lerp(far,57,density);
            var center=(actor.position+eye.transform.position)*.5f;
            rain.transform.position=center+Vector3.up*13;
            snow.transform.position=center+Vector3.up*10;
            Emit(rain,wet*2450);
            Emit(snow,ice*530);
            shower.volume=wet*.34f;
            arc.enabled=Time.time<arcUntil;
            materials.Publish(climate,game);
            float coating=Mathf.Max(climate.Cover,climate.LocalFrost);
            effects.Render(climate,game.Position);
            grass?.Update(coating,Mathf.Max(climate.Moisture,local.Water),local);
            UpdateSurface(climate.Moisture,coating,brightness);
        }

        void UpdateSurface(float wet,float ice,float brightness)
        {
            bool visible=materials.Nearby || wet+ice>.01f;
            if(visible && (!cover.enabled || (cover.transform.position-actor.position).sqrMagnitude>9))
            {
                cover.transform.position=actor.position;
                for(int i=0;i<vertices.Length;i++)
                {
                    var p=actor.position+new Vector3(i%N-N/2,0,i/N-N/2)*.75f;
                    vertices[i]=ground(p)-actor.position+Vector3.up*.035f;
                }
                patch.vertices=vertices;
                patch.RecalculateBounds();
            }
            cover.enabled=visible;
            if(visible) surface.SetVector("_Climate",new Vector4(wet,ice,brightness,1));
        }

        void OnDestroy()
        {
            if(game!=null) game.Arc-=Discharge;
            materials?.Release();
            grass?.Release();
            if(sun){sun.transform.rotation=rotation;sun.color=lightColor;sun.intensity=intensity;}
            if(eye) eye.backgroundColor=background;
            RenderSettings.fogColor=fog;
            RenderSettings.fogStartDistance=near;
            RenderSettings.fogEndDistance=far;
            RenderSettings.ambientSkyColor=sky;
            RenderSettings.ambientEquatorColor=horizon;
            RenderSettings.ambientGroundColor=earth;
            if(shower) Destroy(shower.clip);
            if(thunder) Destroy(thunder.clip);
            Destroy(patch);
            Destroy(surface);
            Destroy(flakes);
        }
    }
}
