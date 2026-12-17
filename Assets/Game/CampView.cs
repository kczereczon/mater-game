using System.Collections.Generic;
using UnityEngine;

namespace Mater
{
    public sealed class CampView : MonoBehaviour
    {
        sealed class Figure
        {
            public Transform root, body, arrow;
            public LineRenderer outline, pulse;
            public ParticleSystem aura;
            public EnemyMotion motion;
            public float height;
        }

        readonly Dictionary<Enemy,Figure> figures=new();
        readonly List<EnemyFall> fallen=new();
        readonly List<Enemy> expired=new();
        readonly List<CampBattle> camps=new();
        readonly Queue<ParticleSystem> sparks=new();
        static readonly string[] Names={"Szermierz","Łucznik","Berserker","Szaman","Strażnik","Kat • elita","Wódz bandytów","Rozbij skrzynię"};
        static readonly string[] Moves={"Cięcie","Strzała","Potężna strzała","Wstrząs","Ogień","Leczenie","Wir","Przebicie"};
        IGameServer state;
        System.Func<Vector3,Vector3> ground;
        Camera eye;
        Material glow;


        public void Bind(LocalGameServer game, Camera cameraView, System.Func<Vector3,Vector3> sample)
        {
            if(state!=null) state.Hit-=Impact;
            foreach(var figure in figures.Values) Destroy(figure.root.gameObject);
            figures.Clear();
            foreach(var body in fallen) body.Remove();
            fallen.Clear();
            camps.Clear();
            eye=cameraView;
            state=game;
            state.Hit+=Impact;
            ground=sample;
            glow=Resources.Load<Material>("Raid/Glow");
            foreach(var node in FindObjectsByType<Transform>())
            {
                if(!node.name.StartsWith("Camp ")) continue;
                var gate=node.Find("bandit-camp-entrance");
                if(!gate) continue;
                var center=Vector3.Scale(node.position,new Vector3(1,0,1));
                var axis=Vector3.ProjectOnPlane(center-gate.position,Vector3.up).normalized;
                camps.Add(new CampBattle(center,axis));
            }
            game.SetCamps(camps);
        }

        void Impact(int index,int damage)
        {
            var target=index<0?null:state.Enemies[index];
            bool broken=target!=null && target.Role==Raider.Chest && target.Health==0;
            if(target!=null && target.Health==0 && !broken && figures.Remove(target,out var figure))
            {
                if(figure.arrow) figure.arrow.gameObject.SetActive(false);
                fallen.Add(new EnemyFall(figure.root,target,ground));
            }
            var point=ground(target?.Position??state.Position);
            ParticleSystem fx;
            if(sparks.Count<4)
            {
                fx=new GameObject("Raid impact").AddComponent<ParticleSystem>();
                fx.transform.SetParent(transform,false);
                fx.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var emission=fx.emission;
                emission.enabled=false;
                var shape=fx.shape;
                shape.shapeType=ParticleSystemShapeType.Sphere;
                shape.radius=.15f;
                var renderer=fx.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial=glow;
                renderer.renderMode=ParticleSystemRenderMode.Stretch;
                renderer.velocityScale=.045f;
                renderer.lengthScale=1.6f;
                var settings=fx.main;
                settings.playOnAwake=false;
                settings.loop=false;
                settings.gravityModifier=1;
                settings.simulationSpace=ParticleSystemSimulationSpace.World;
            }
            else fx=sparks.Dequeue();
            sparks.Enqueue(fx);
            fx.transform.position=point+Vector3.up*(broken?.6f:1f);
            var main=fx.main;
            main.startColor=index<0?Color.red:broken?new Color(1,.67f,.12f):new Color(1,.88f,.58f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(2,broken?7:4);
            main.startSize=new ParticleSystem.MinMaxCurve(.045f,broken?.19f:.095f);
            main.startLifetime=new ParticleSystem.MinMaxCurve(.1f,broken?.55f:.26f);
            fx.Play();
            fx.Emit(broken?64:14);
        }

        void OnDestroy()
        {
            if(state!=null) state.Hit-=Impact;
        }

        LineRenderer Ring(Transform root,string label)
        {
            var line=new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(root,false);
            line.sharedMaterial=glow;
            line.loop=true;
            line.numCornerVertices=4;
            line.useWorldSpace=true;
            line.enabled=false;
            return line;
        }

        Figure Create(Enemy e)
        {
            var prefab=e.MobId==null?Resources.Load<GameObject>("Raid/"+e.Role):Resources.Load<GameObject>("WildlifeRig/"+e.PrefabName);
            if(!prefab) prefab=Resources.Load<GameObject>("Wildlife/"+e.PrefabName);
            if(!prefab) prefab=Resources.Load<GameObject>("Raid/Sword");
            var facing=e.Camp!=null?-e.Camp.Forward:state.Position-e.Position;
            if(facing.sqrMagnitude<.001f) facing=Vector3.forward;
            var root=Instantiate(prefab,ground(e.Position),
                Quaternion.LookRotation(facing),transform).transform;
            var f=new Figure {root=root,body=root.Find("Body"),
                motion=new EnemyMotion(root,e,e.PrefabName),
                outline=Ring(root,"Danger"),pulse=Ring(root,"Countdown")};
            if(e.MobId!=null)
            {
                root.localScale=e.VisualScale;
                foreach(var renderer in root.GetComponentsInChildren<Renderer>())
                {
                    var block=new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(block);
                    block.SetColor("_BaseColor",e.VisualTint);
                    block.SetColor("_Color",e.VisualTint);
                    renderer.SetPropertyBlock(block);
                }
            }
            if(e.Zone!=null)
            {
                f.aura=new GameObject("Elemental mist").AddComponent<ParticleSystem>();
                f.aura.transform.SetParent(root,false);
                var main=f.aura.main;
                main.loop=true; main.startLifetime=1.35f; main.startSpeed=.13f;
                main.startSize=new ParticleSystem.MinMaxCurve(.13f,.34f);
                var mist=e.VisualTint; mist.a=.24f; main.startColor=mist; main.simulationSpace=ParticleSystemSimulationSpace.Local;
                var emission=f.aura.emission; emission.rateOverTime=5;
                var shape=f.aura.shape; shape.shapeType=ParticleSystemShapeType.Sphere; shape.radius=.65f;
                var rend=f.aura.GetComponent<ParticleSystemRenderer>();
                rend.sharedMaterial=TryGetComponent<ValeWeather>(out var sky)?sky.Mist:glow; rend.renderMode=ParticleSystemRenderMode.Billboard;
            }
            if(e.Role==Raider.Archer)
            {
                f.arrow=Instantiate(Resources.Load<GameObject>("Raid/Arrow"),root).transform;
                f.arrow.gameObject.SetActive(false);
            }
            if(TryGetComponent<ValeWeather>(out var weather)) weather.Coat(root);
            var skin=root.GetComponentInChildren<SkinnedMeshRenderer>();
            f.height=skin ? skin.sharedMesh.bounds.max.y*skin.transform.lossyScale.y : 1.4f;
            return f;
        }

        void Draw(LineRenderer line,Enemy e,float scale,float width,Color color,float elevation)
        {
            line.enabled=true;
            line.startColor=line.endColor=color;
            line.widthMultiplier=width;
            line.positionCount=e.Line?4:48;
            for(int i=0;i<line.positionCount;i++)
            {
                Vector3 p;
                if(e.Line)
                {
                    var side=Vector3.Cross(Vector3.up,(e.Aim-e.Origin).normalized);
                    p=Vector3.Lerp(e.Origin,e.Aim,i==1||i==2?scale:0)+side*(i<2?e.Radius:-e.Radius);
                }
                else
                {
                    float angle=i*Mathf.PI/24;
                    p=e.Aim+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*e.Radius*scale;
                }
                line.SetPosition(i,ground(p)+Vector3.up*elevation);
            }
        }

        public void Render(float dt)
        {
            for(int i=fallen.Count-1;i>=0;i--)
            {
                if(fallen[i].Render()) continue;
                fallen[i].Remove();
                fallen.RemoveAt(i);
            }
            expired.Clear();
            foreach(var pair in figures)
                if(pair.Key.Health<=0 || (pair.Key.Position-state.Position).sqrMagnitude>10000)
                    expired.Add(pair.Key);
            foreach(var e in expired)
            {
                Destroy(figures[e].root.gameObject);
                figures.Remove(e);
            }
            foreach(var e in state.Enemies)
            {
                if(e.Health<=0 || (e.Position-state.Position).sqrMagnitude>10000) continue;
                if(!figures.TryGetValue(e,out var f)) figures[e]=f=Create(e);
                f.root.position=ground(e.Position);
                if(e.Role==Raider.Chest)
                {
                    f.body.localScale=Vector3.one*(1-.07f*Mathf.Sin(Mathf.PI*e.Flash/.13f));
                    continue;
                }
                f.motion.Render(e,state.Position,dt,ground);
                if(e.MobId!=null) continue;
                float strike=e.Burst/.25f;
                float cast=e.Windup>0?1-e.Windup/e.Duration:0;
                f.outline.enabled=f.pulse.enabled=false;
                if(f.arrow) f.arrow.gameObject.SetActive(false);
                if(e.Windup<=0 && strike<=0) continue;
                Color tint=e.Skill==RaidSkill.Heal?Color.green:e.Skill==RaidSkill.HeavyArrow?
                    new Color(1,.54f,.03f):new Color(1,.12f,.04f);
                Draw(f.outline,e,1,.18f+strike*.24f,tint,.19f);
                Draw(f.pulse,e,strike>0?1-strike:cast,.12f,strike>0?Color.white:tint,.21f+strike*.4f);
                if(f.arrow && e.Windup>0 && e.Windup<=.22f)
                {
                    f.arrow.gameObject.SetActive(true);
                    var axis=(e.Aim-e.Origin).normalized;
                    float reach=Mathf.Clamp(Vector3.Dot(state.Position-e.Origin,axis),1,e.Length);
                    f.arrow.SetPositionAndRotation(ground(e.Origin+axis*reach*(1-e.Windup/.22f))+Vector3.up,
                        Quaternion.LookRotation(e.Aim-e.Origin));
                }
            }
        }

        public static string RoleName(Enemy e) => Names[(int)e.Role];
        public static string Caption(Enemy e) => e.Windup>0?Moves[(int)e.Skill]:RoleName(e);

        public bool TryGetAnchor(Enemy e,out Vector3 point)
        {
            point=default;
            if(!figures.TryGetValue(e,out var f)) return false;
            point=f.root.position+Vector3.up*(f.height+.14f);
            return true;
        }

        void OnGUI()
        {
            if(state==null || !eye) return;
            foreach(var camp in camps)
            {
                if((camp.Center-state.Position).sqrMagnitude>35*35) continue;
                string status=state.Health<=0?"Porażka • R / Start":camp.Stage==0?"Zniszcz skrzynię • Spacja / X":
                    camp.Stage==5?"Obóz oczyszczony":$"Fala {camp.Stage} / 4";
                GUI.Box(new Rect(Screen.width/2-160,Screen.height*.135f,320,30),status);
            }
        }
    }
}
