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

        public void Bind(IGameServer game, Transform actor, Camera camera, Material model)
        {
            if (state != null) state.Hit -= OnHit;
            state = game;
            view = camera;
            state.Hit += OnHit;
            hurt = 0;
            alive = game.Enemies.Count;
            flashes = new float[alive];
            damage = new int[alive];
            if (bodies != null) return;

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
                var body = prefab ? Instantiate(prefab, transform) : GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = $"Wild creature {i + 1}";
                bodies[i] = body.transform;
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
                var enemy = state.Enemies[index];
                hitBursts[index].transform.position = enemy.Position + Vector3.up * .8f;
                hitBursts[index].Emit(12);
            }
        }

        public void Render()
        {
            hurt -= Time.deltaTime;
            alive = 0;
            for (int i = 0; i < bodies.Length; i++)
            {
                var enemy = state.Enemies[i];
                flashes[i] = Mathf.Max(0, flashes[i] - Time.deltaTime);
                bool dead = enemy.Health == 0;
                if (!dead) alive++;
                bodies[i].gameObject.SetActive(!dead || flashes[i] > 0);
                if (!bodies[i].gameObject.activeSelf) continue;
                float deadScale = dead ? Mathf.Max(.01f, flashes[i]) : 1f;
                bodies[i].position = enemy.Position + Vector3.up * (dead ? .02f : 0);
                bodies[i].localScale = baseScales[i] * deadScale;
                var forward = state.Position - enemy.Position;
                if (forward.sqrMagnitude > .001f)
                {
                    bodies[i].rotation = Quaternion.LookRotation(forward);
                }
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
            for (int i = 0; i < bodies.Length; i++)
            {
                var enemy = state.Enemies[i];
                if (!bodies[i].gameObject.activeSelf) continue;
                var p = view.WorldToScreenPoint(enemy.Position + Vector3.up * 2.1f);
                if (p.z <= 0) continue;
                float x = p.x / scale, y = height - p.y / scale;
                Box(x-25,y,50,6,Ink);
                Box(x-24,y+1,48f*enemy.Health/Enemy.MaxHealth,4,enemy.Windup > 0 ? Gold : Red);
                if (flashes[i] > 0)
                    GUI.Label(new Rect(x-12,y-44+flashes[i]*60,60,24), damage[i].ToString(),label);
            }

            Box(16,16,288,72,Ink);
            GUI.Label(new Rect(28,22,265,24), $"HP  {state.Health} / {LocalGameServer.MaxHealth}    Wrogowie  {alive}",label);
            Box(28,49,264,8,Color.black);
            Box(28,49,264f*state.Health/LocalGameServer.MaxHealth,8,hurt > 0 ? Red : Cyan);
            Box(28,65,264*(1-state.DodgeCooldown/.85f),4,Gold);
            if (state.Combo > 0 && state.Health > 0)
                GUI.Label(new Rect(width/2-52,height*.68f,150,26), $"COMBO   {state.Combo} / 4",label);
            label.alignment = TextAnchor.MiddleCenter;
            Box(0,height-38,width,38,Ink);
            GUI.Label(new Rect(0,height-38,width,38),"Spacja / X   Atak       Shift / B   Unik       R / Start   Od nowa",label);
            if (alive == 0 || state.Health == 0)
            {
                Box(0,height/2-35,width,70,Ink);
                label.fontSize = 24;
                GUI.Label(new Rect(0,height/2-35,width,70),alive == 0 ? "Arena oczyszczona" : "Porażka",label);
            }
            GUI.matrix = prior;
        }
    }
}
