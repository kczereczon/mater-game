using UnityEngine;
using System.Collections.Generic;

namespace Mater
{
    // Numeric order is shared with ValeMoisture.hlsl.
    public enum Element { None, Fire, Water, Earth, Shadow, Light, Ice, Lightning }

    public sealed class ElementalZone
    {
        public readonly Element Kind;
        public readonly float Radius;
        public Vector3 Center { get; private set; }
        public float Power { get; private set; }
        readonly float intensity,fade;

        public ElementalZone(Element kind,float radius,float strength=1,float fadeSeconds=6)
        {
            Kind=kind;
            Radius=Mathf.Max(1,radius);
            intensity=Mathf.Clamp01(strength);
            fade=Mathf.Max(.1f,fadeSeconds);
        }

        public void Advance(Vector3 center,bool alive,float dt)
        {
            if(alive) Center=center;
            Power=Mathf.MoveTowards(Power,alive?intensity:0,dt*intensity/(alive?2:fade));
        }

        public float At(Vector3 p) => Power*Mathf.SmoothStep(0,1,
            Mathf.InverseLerp(Radius,Radius*.22f,Vector3.Distance(p,Center)));
    }

    public struct ElementSample
    {
        public float Fire,Water,Earth,Shadow,Light,Ice,Lightning,Steam,Lava,Holy;
        public static ElementSample Read(List<ElementalZone> zones,Vector3 point,float rain)
        {
            ElementSample s=default;
            foreach(var zone in zones)
            {
                float v=zone.At(point);
                switch(zone.Kind)
                {
                    case Element.Fire: s.Fire=Mathf.Max(s.Fire,v); break;
                    case Element.Water: s.Water=Mathf.Max(s.Water,v); break;
                    case Element.Earth: s.Earth=Mathf.Max(s.Earth,v); break;
                    case Element.Shadow: s.Shadow=Mathf.Max(s.Shadow,v); break;
                    case Element.Light: s.Light=Mathf.Max(s.Light,v); break;
                    case Element.Ice: s.Ice=Mathf.Max(s.Ice,v); break;
                    case Element.Lightning: s.Lightning=Mathf.Max(s.Lightning,v); break;
                }
            }
            s.Shadow*=1-s.Light;
            s.Lightning*=1-s.Earth;
            float melt=s.Ice*s.Fire;
            s.Ice-=melt;
            s.Water=Mathf.Max(s.Water,melt);
            s.Steam=s.Fire*Mathf.Max(rain,s.Water);
            s.Fire-=s.Steam;
            s.Lava=s.Fire*s.Earth;
            s.Holy=s.Fire*s.Light;
            s.Ice=Mathf.Clamp01(s.Ice*(1+s.Water));
            return s;
        }
    }
}
