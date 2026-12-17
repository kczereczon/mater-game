using UnityEngine;
using UnityEngine.InputSystem;

namespace Mater
{
    public sealed class Playground : MonoBehaviour
    {
        public Camera view;
        public Transform actor;
        public bool exploration;
        public TerrainCollider landscape;
        public float waterLevel;
        float Limit => landscape ? landscape.terrainData.size.x * .5f - 1 : LocalGameServer.Limit;

        [Min(1)] public int startingLevel = 1;
        WarriorEffects effects;
        internal Vector3 Ground(Vector3 point)
        {
            if (landscape)
            {
                var local = point - landscape.transform.position;
                var data = landscape.terrainData;
                point.y = landscape.transform.position.y +
                    data.GetInterpolatedHeight(local.x / data.size.x, local.z / data.size.z);
            }
            return point;
        }
        public BoxCollider[] obstacles = new BoxCollider[0];
        IGameServer server;
        WorldHud hud;
        LootCatalog loot;
        CombatView combat;
        CampView raids;
        ValeWeather weather;
        WarriorMotion warrior;
        public Material enemyMaterial;
        public GameObject[] creaturePrefabs;
        public TextAsset wildlifeCatalog;
        InputAction move;
        [SerializeField, Min(0), Tooltip("Automatic camera turn in degrees per second at full sideways input. Set to 0 to disable.")]
        float autoCameraRotationSpeed = 20f;
        [SerializeField, Range(0, 2)] float skillShakeStrength = 1;
        int shakenStrike;
        float shakeStart, shakeDuration, shakeAngle;
        float yaw;
        float pitch = 38;
        float distance = 10;
        Vector2 orbit = new Vector2(0, 38);
        float targetDistance = 10;
        bool dragging;
        Vector2 cursorStart;

        void Awake()
        {
            warrior = actor.GetComponentInChildren<WarriorMotion>();
            move = InputSystem.actions.FindAction("Player/Move", true);
            if (exploration)
            {
                orbit.y = pitch = 18;
                raids = gameObject.AddComponent<CampView>();
                if (landscape) weather = gameObject.AddComponent<ValeWeather>();
            }
            else
                combat = gameObject.AddComponent<CombatView>();
            hud = gameObject.AddComponent<WorldHud>();
            effects = gameObject.AddComponent<WarriorEffects>();
            loot = LootCatalog.Load();
            ResetFight();
            UpdateCamera();
        }

        void ResetFight()
        {
            var bounds = System.Array.ConvertAll(obstacles, box => box.bounds);
            var local = landscape
                ? new LocalGameServer(false, bounds, Limit, 5, p => Ground(p).y >= waterLevel, startingLevel, loot)
                : new LocalGameServer(!exploration, bounds, runSpeed: 5, playerLevel: startingLevel, loot: loot);
            if (server != null) server.Hit -= ShakeOnHit;
            server = local;
            server.Hit += ShakeOnHit;
            shakenStrike = -1;
            shakeDuration = 0;
            effects.Bind(this,local);
            if (weather) weather.Bind(local, view, actor, Ground);
            if (raids != null)
            {
                raids.Bind(local, view, Ground);
                if (exploration && wildlifeCatalog)
                {
                    bool Allowed(Vector3 point)
                    {
                        foreach(var camp in local.Camps)
                            if((point-camp.Center).sqrMagnitude<38*38) return false;
                        foreach(var box in bounds)
                            if(Mathf.Abs(point.x-box.center.x)<box.extents.x+1 &&
                               Mathf.Abs(point.z-box.center.z)<box.extents.z+1) return false;
                        if(!landscape) return true;
                        var pos=point-landscape.transform.position;
                        var data=landscape.terrainData;
                        return Ground(point).y>waterLevel+.65f &&
                            data.GetSteepness(pos.x/data.size.x,pos.z/data.size.z)<29;
                    }
                    local.AddWildlife(WildlifePopulation.Build(wildlifeCatalog,Allowed));
                }
            }
            if (combat != null)
            {
                combat.creaturePrefabs = creaturePrefabs;
                combat.Bind(server, actor, view, enemyMaterial, raids);
            }
            if (hud) hud.Bind(server, exploration);
            if (warrior != null) warrior.Bind(server);
            actor.SetPositionAndRotation(Ground(server.Position), Quaternion.identity);
        }

        public static Vector3 RelativeMove(Vector2 axes, float yaw)
        {
            return Quaternion.Euler(0, yaw, 0) * new Vector3(axes.x, 0, axes.y);
        }

        void ReleaseCursor()
        {
            if (!dragging) return;
            dragging = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (Application.isFocused)
                Mouse.current?.WarpCursorPosition(cursorStart);
        }

        void OnDisable() => ReleaseCursor();

        void OnApplicationFocus(bool focused)
        {
            if (!focused) ReleaseCursor();
        }

        void ReadCamera(Mouse mouse, Gamepad pad, float dt)
        {
            if (mouse == null || (!mouse.rightButton.isPressed && !mouse.middleButton.isPressed))
                ReleaseCursor();
            else if (!dragging && (mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame))
            {
                cursorStart = mouse.position.ReadValue();
                dragging = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else if (dragging && Cursor.lockState != CursorLockMode.Locked)
                ReleaseCursor();
            else if (dragging)
                orbit += Vector2.Scale(mouse.delta.ReadValue(), new Vector2(.2f, -.2f));

            if (mouse != null)
                targetDistance -= mouse.scroll.ReadValue().y * .012f;
            if (pad != null)
            {
                orbit += Vector2.Scale(pad.rightStick.ReadValue(), new Vector2(160, -100)) * dt;
                targetDistance += (pad.leftTrigger.ReadValue() - pad.rightTrigger.ReadValue()) * 9 * dt;
            }

            orbit.y = Mathf.Clamp(orbit.y, 18, 75);
            targetDistance = Mathf.Clamp(targetDistance, 4, 18);
            float blend = 1 - Mathf.Exp(-22 * dt);
            yaw = Mathf.Lerp(yaw, orbit.x, blend);
            pitch = Mathf.Lerp(pitch, orbit.y, blend);
            distance = Mathf.Lerp(distance, targetDistance, blend);
        }

        void Update()
        {
            var mouse = Mouse.current;
            bool overHud = hud.HandlePointer();
            ReadCamera(overHud ? null : mouse, Gamepad.current, Time.deltaTime);
            var axes = move.ReadValue<Vector2>();
            var look = Gamepad.current?.rightStick.ReadValue() ?? Vector2.zero;
            if (!dragging && look.sqrMagnitude < .0001f && server.Health > 0 && !server.Dodging)
            {
                // Fold backward diagonals onto forward ones so reversing alone never turns the camera.
                float turn = Mathf.Atan2(axes.x, Mathf.Abs(axes.y)) / (Mathf.PI * .5f);
                orbit.x += turn * Mathf.Clamp01(axes.magnitude) * autoCameraRotationSpeed * Time.deltaTime;
            }
            var direction = RelativeMove(axes, yaw);
            Vector3? destination = null;
            if (!overHud && mouse != null && mouse.leftButton.wasPressedThisFrame && !dragging && !hud.PickEnemy(mouse.position.ReadValue()))
            {
                var ray = view.ScreenPointToRay(mouse.position.ReadValue());
                if (landscape)
                {
                    if (landscape.Raycast(ray, out var hit, view.farClipPlane))
                        destination = new Vector3(hit.point.x, 0, hit.point.z);
                }
                else if (new Plane(Vector3.up, 0).Raycast(ray, out float depth))
                {
                    var point = ray.GetPoint(depth);
                    if (Mathf.Max(Mathf.Abs(point.x), Mathf.Abs(point.z)) <= LocalGameServer.Limit)
                        destination = new Vector3(point.x, 0, point.z);
                }
            }

            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (keys?.rKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true)
                ResetFight();

            bool attack = (landscape || !exploration) && (keys?.spaceKey.isPressed == true || pad?.buttonWest.isPressed == true && !pad.rightShoulder.isPressed);
            bool dodge = keys?.leftShiftKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true && !pad.rightShoulder.isPressed;
            bool guard = (landscape || !exploration) && (keys?.qKey.isPressed == true || pad?.leftShoulder.isPressed == true);
            var skill = landscape || !exploration ? hud.Requested : WarriorSkill.None;
            server.Step(new Intent(direction, destination, attack, dodge, guard, skill, hud.Selected, hud.Pickup), Time.deltaTime);
            if (skill != WarriorSkill.None) hud.ShowResult(server.LastCast);
            if (warrior != null && Time.deltaTime > 0)
                warrior.Render(Vector3.Distance(actor.position, Ground(server.Position)) / Time.deltaTime, Time.deltaTime);
            var rotation = Quaternion.LookRotation(server.Facing);
            if (server.Casting == WarriorSkill.BladeWhirlwind)
                rotation *= Quaternion.Euler(0, 360 * server.CastTime / WarriorAbility.PulseInterval, 0);
            actor.SetPositionAndRotation(Ground(server.Position), rotation);
            effects.Render(hud.Selected);
            if (combat != null) combat.Render();
            if (raids != null) raids.Render(Time.deltaTime);
            UpdateCamera();
        }

        void ShakeOnHit(int index, int damage)
        {
            if (index < 0 || damage <= 0 || shakenStrike == server.StrikeId) return;
            switch (server.Casting)
            {
                case WarriorSkill.GroundSlam: shakeAngle = .84f; shakeDuration = .23f; break;
                case WarriorSkill.HeavyStrike: shakeAngle = .48f; shakeDuration = .15f; break;
                case WarriorSkill.BladeWhirlwind: shakeAngle = .26f; shakeDuration = .11f; break;
                default: return;
            }
            shakenStrike = server.StrikeId;
            shakeStart = Time.time;
        }

        void OnDestroy()
        {
            if (server != null) server.Hit -= ShakeOnHit;
        }

        void UpdateCamera()
        {
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            var focus = actor.position + Vector3.up;
            var back = rotation * Vector3.back;
            float radius = distance;
            if (landscape && Physics.SphereCast(focus, .24f, back, out var hit, distance))
                radius = Mathf.Max(.5f, hit.distance - .1f);
            // Only perturb the rendered view. Orbit, movement and collision keep their original axes.
            float age = Time.time - shakeStart;
            if (age < shakeDuration && skillShakeStrength > 0)
            {
                float fade = 1 - age / shakeDuration;
                float kick = skillShakeStrength * shakeAngle * fade * fade;
                rotation *= Quaternion.Euler(kick * Mathf.Cos(age * 88), kick * .55f * Mathf.Sin(age * 113), 0);
            }
            view.transform.SetPositionAndRotation(focus + back * radius, rotation);
        }
    }
}
