using UnityEngine;

namespace Mater
{
    public sealed class CombatView : MonoBehaviour
    {
        static readonly Color Red = new Color(.92f, .22f, .16f);
        static readonly Color Cyan = new Color(.1f, .88f, .95f);
        static readonly Color Gold = new Color(1, .73f, .18f);
        static readonly Color Ink = new Color(.025f, .045f, .08f, .92f);
        IGameServer state;
        Camera view;
        Transform[] bodies;
        EnemyMotion[] motions;
        EnemyFall[] fallen;
        Renderer[] shells;
        Vector3[] baseScales;
        ParticleSystem[] hitBursts;
        public GameObject[] creaturePrefabs;
        float[] flashes;
        int[] damage;
        LineRenderer arc;
        Material glow;
        MaterialPropertyBlock tint;
        float hurt;
        int alive;
        CampView raids;

        public void Bind(IGameServer game, Transform actor, Camera camera, Material model, CampView camps = null)
        {
            if (state != null) state.Hit -= OnHit;
            raids = camps;
            state = game;
            view = camera;
            state.Hit += OnHit;
            hurt = 0;
            alive = game.Enemies.Count;
            flashes = new float[alive];
            damage = new int[alive];
            fallen = new EnemyFall[alive];
            if (bodies != null)
            {
                for(int i=0;i<bodies.Length;i++)
                {
                    bodies[i].rotation=Quaternion.identity;
                    bodies[i].gameObject.SetActive(true);
                }
                return;
            }

            if (raids) alive = 0;
            motions = new EnemyMotion[alive];
            bodies = new Transform[alive];
            shells = new Renderer[alive];
            baseScales = new Vector3[alive];
            hitBursts = new ParticleSystem[alive];
            tint = new MaterialPropertyBlock();
            glow = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            for (int i = 0; i < alive; i++)
            {
                GameObject prefab = creaturePrefabs != null && creaturePrefabs.Length > 0
                    ? creaturePrefabs[i % creaturePrefabs.Length] : null;
                if (prefab) prefab = Resources.Load<GameObject>("WildlifeRig/" + prefab.name) ?? prefab;
                var body = prefab ? Instantiate(prefab, transform) : GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = $"Wild creature {i + 1}";
                bodies[i] = body.transform;
                motions[i] = new EnemyMotion(body.transform, state.Enemies[i], prefab ? prefab.name : "");
                shells[i] = body.GetComponentInChildren<Renderer>();
                if (!prefab)
                {
                    Destroy(body.GetComponent<Collider>());
                    shells[i].sharedMaterial = model;
                }
                else
                {
                    foreach (var collider in body.GetComponentsInChildren<Collider>())
                        Destroy(collider);
                    body.transform.localScale = prefab.transform.localScale * 1.1f;
                    var renderers = body.GetComponentsInChildren<Renderer>();
                    var bounds = renderers[0].bounds;
                    foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                    body.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                }
                baseScales[i] = body.transform.localScale;
                var burstObject = new GameObject("Hit spark");
                burstObject.transform.SetParent(transform, false);
                var burst = burstObject.AddComponent<ParticleSystem>();
                burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = burst.main;
                main.loop = false;
                main.playOnAwake = false;
                main.duration = .18f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.12f, .24f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(.07f, .16f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f,.88f,.48f), Color.white);
                main.maxParticles = 24;
                var emission = burst.emission;
                emission.enabled = false;
                var shape = burst.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = .2f;
                var color = burst.colorOverLifetime;
                color.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(1,.48f,.12f),1)},
                    new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});
                color.color = gradient;
                var particleRenderer = burst.GetComponent<ParticleSystemRenderer>();
                particleRenderer.material = glow;
                particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
                hitBursts[i] = burst;
            }

            arc = new GameObject("Attack arc").AddComponent<LineRenderer>();
            arc.transform.SetParent(actor, false);
            arc.sharedMaterial = glow;
            arc.useWorldSpace = false;
            arc.positionCount = 25;
            arc.startWidth = .04f;
            arc.endWidth = .24f;
        }

        void OnDestroy()
        {
            if (state != null) state.Hit -= OnHit;
            Destroy(glow);
        }

        void OnHit(int index, int amount)
        {
            if (index < 0) hurt = .22f;
            else
            {
                flashes[index] = .2f;
                damage[index] = amount;
                if (raids) return;
                var enemy = state.Enemies[index];
                if(enemy.Health==0) fallen[index]=new EnemyFall(bodies[index],enemy);
                hitBursts[index].transform.position = enemy.Position + Vector3.up * .8f;
                hitBursts[index].Emit(12);
            }
        }

        public void Render()
        {
            hurt -= Time.deltaTime;
            alive = 0;
            if (raids)
                for(int i=0;i<flashes.Length;i++) flashes[i]=Mathf.Max(0,flashes[i]-Time.deltaTime);
            for (int i = 0; i < bodies.Length; i++)
            {
                var enemy = state.Enemies[i];
                flashes[i] = Mathf.Max(0, flashes[i] - Time.deltaTime);
                if(enemy.Health==0)
                {
                    if(fallen[i]!=null && !fallen[i].Render())
                    {
                        bodies[i].gameObject.SetActive(false);
                        fallen[i]=null;
                    }
                    continue;
                }
                alive++;
                bodies[i].position=enemy.Position;
                bodies[i].localScale=baseScales[i];
                motions[i].Render(enemy, state.Position, Time.deltaTime);
                if (flashes[i] > .2f)
                {
                    float strength = flashes[i] / .2f;
                    tint.SetColor("_BaseColor", Color.Lerp(Color.white, Color.clear, 1-strength));
                    tint.SetColor("_Color", Color.Lerp(Color.white, Color.clear, 1-strength));
                    foreach(var renderer in bodies[i].GetComponentsInChildren<Renderer>())
                        renderer.SetPropertyBlock(tint);
                }
                else
                    foreach(var renderer in bodies[i].GetComponentsInChildren<Renderer>())
                        renderer.SetPropertyBlock(null);
            }

            arc.enabled = state.Health > 0 && (state.Dodging || state.Combo > 0 && state.Swing < .72f);
            if (!arc.enabled) return;
            glow.color = state.Dodging ? Cyan : state.Combo == 4 ? Gold : Color.white;
            for (int i = 0; i < arc.positionCount; i++)
            {
                float t = i / (arc.positionCount - 1f);
                float sweep = Mathf.Clamp01(state.Swing / .52f);
                float angle = state.Dodging ? t * 360 : (state.Combo % 2 == 0 ? -1 : 1)
                    * LocalGameServer.HalfAngle * (2 * t * sweep - 1);
                var offset = Quaternion.Euler(0, angle, 0) * Vector3.forward;
                arc.SetPosition(i, offset * (state.Dodging ? .8f : LocalGameServer.Reach)
                    + Vector3.up * (state.Dodging ? .15f : .45f + t * .6f));
            }
        }

        static void Box(float x, float y, float w, float h, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void OnGUI()
        {
            if (state == null || Event.current.type != EventType.Repaint) return;
            float scale = Mathf.Clamp(Screen.height / 800f, .8f, 2);
            var prior = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float width = Screen.width / scale, height = Screen.height / scale;
            var label = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
            label.normal.textColor = Color.white;
            var title = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontSize = 14, fontStyle = FontStyle.Normal };
            for (int i = 0; i < state.Enemies.Count; i++)
            {
                var enemy = state.Enemies[i];
                if (enemy.Health == 0 || (enemy.Position-state.Position).sqrMagnitude > 35*35) continue;
                Vector3 point = enemy.Position + Vector3.up*2.1f;
                if (raids && !raids.TryGetAnchor(enemy, out point)) continue;
                var p = view.WorldToScreenPoint(point);
                if (p.z <= 0) continue;
                float x = p.x / scale, y = height - p.y / scale;
                float half = enemy.Capacity > 100 ? 72 : 44;
                Box(x-half,y,half*2,7,Ink);
                Box(x-half+1,y+1,(half*2-2)*enemy.Health/enemy.Capacity,5,enemy.Windup > 0 ? Gold : Red);
                if (raids)
                {
                    Box(x-68,y-20,136,20,Ink);
                    GUI.Label(new Rect(x-68,y-20,136,20),CampView.Caption(enemy),title);
                }
                if (!raids)
                {
                    var caption=$"Lv. {enemy.Level}  {WorldHud.EnemyName(enemy,i)}";
                    title.normal.textColor=new Color(0,0,0,.84f);
                    GUI.Label(new Rect(x-79,y-19,160,20),caption,title);
                    title.normal.textColor=Gold;
                    GUI.Label(new Rect(x-80,y-20,160,20),caption,title);
                }
                if (flashes[i] > 0)
                    GUI.Label(new Rect(x-12,y-56+flashes[i]*60,60,24), damage[i].ToString(),label);
            }

            label.alignment = TextAnchor.MiddleCenter;
            if ((!raids && alive == 0) || state.Health == 0)
            {
                Box(0,height/2-35,width,70,Ink);
                label.fontSize = 24;
                GUI.Label(new Rect(0,height/2-35,width,70),state.Health == 0 ? "Porażka • R / Start" : "Arena oczyszczona",label);
            }
            GUI.matrix = prior;
        }
    }
}
