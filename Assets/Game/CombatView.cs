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
        float[] flashes;
        int[] damage;
        LineRenderer arc;
        Material glow;
        MaterialPropertyBlock tint;
        float hurt;
        int alive;

        public void Bind(IGameServer game, Transform actor, Camera camera)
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
            tint = new MaterialPropertyBlock();
            glow = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            var model = actor.Find("Body").GetComponent<Renderer>().sharedMaterial;
            for (int i = 0; i < alive; i++)
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(body.GetComponent<Collider>());
                body.name = $"Sentinel {i + 1}";
                bodies[i] = body.transform;
                bodies[i].SetParent(transform, false);
                shells[i] = body.GetComponent<Renderer>();
                shells[i].sharedMaterial = model;
                var eye = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(eye.GetComponent<Collider>());
                eye.transform.SetParent(bodies[i], false);
                eye.transform.localPosition = new Vector3(0, .35f, .47f);
                eye.transform.localScale = new Vector3(.65f, .15f, .1f);
                eye.GetComponent<Renderer>().sharedMaterial = glow;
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
                flashes[index] = .32f;
                damage[index] = amount;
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
                float height = dead ? flashes[i] * 2.4f : enemy.Windup > 0 ? .59f : .76f;
                bodies[i].localScale = new Vector3(.82f, height, .82f);
                bodies[i].position = enemy.Position + Vector3.up * height;
                var forward = state.Position - enemy.Position;
                if (forward.sqrMagnitude > .001f) bodies[i].forward = forward;
                tint.SetColor("_BaseColor", flashes[i] > .2f ? Color.white :
                    enemy.Windup > 0 ? Gold : enemy.Alert ? Red : new Color(.47f,.24f,.55f));
                shells[i].SetPropertyBlock(tint);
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
                var p = view.WorldToScreenPoint(enemy.Position + Vector3.up * 1.94f);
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
