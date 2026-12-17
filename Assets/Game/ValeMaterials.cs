using System.Collections.Generic;
using UnityEngine;

namespace Mater
{
    sealed class ValeMaterials
    {
        readonly Shader shader=Resources.Load<Shader>("ValeLit");
        readonly Dictionary<Material,Material> copies=new();
        readonly List<Material> slots=new();
        readonly Dictionary<Renderer,Material[]> originals=new();
        readonly Vector4[] fields=new Vector4[16];
        readonly float[] powers=new float[16];
        public bool Nearby { get; private set; }

        static Vector4 Response(string name)
        {
            name=name.ToLowerInvariant();
            if(name=="river") return new Vector4(.97f,0,1,1);
            if(name.Contains("stone") || name.Contains("rock") || name.Contains("tile"))
                return new Vector4(.94f,1,.75f,0);
            if(name.Contains("wood") || name.Contains("fence") || name.Contains("palisade"))
                return new Vector4(.63f,.9f,1.3f,0);
            if(name.Contains("warrior") || name.StartsWith("raid") || name.Contains("hostile") ||
                name.Contains("boar") || name.Contains("beast") || name.Contains("stag") ||
                name.Contains("tiger") || name.Contains("giant-"))
                return new Vector4(.54f,.34f,1.55f,0);
            return new Vector4(.79f,.89f,1,0);
        }

        public void Apply(Renderer renderer,bool persistent)
        {
            if(!shader || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) return;
            renderer.GetSharedMaterials(slots);
            bool changed=false;
            for(int i=0;i<slots.Count;i++)
            {
                var source=slots[i];
                if(!source || source.shader.name!="Universal Render Pipeline/Lit" ||
                    source.GetFloat("_Surface")!=0 || source.IsKeywordEnabled("_ALPHATEST_ON")) continue;
                if(!copies.TryGetValue(source,out var copy))
                {
                    copy=new Material(source){shader=shader};
                    copy.SetVector("_WeatherResponse",Response(source.name));
                    copies.Add(source,copy);
                }
                slots[i]=copy;
                changed=true;
            }
            if(!changed) return;
            if(persistent) originals[renderer]=renderer.sharedMaterials;
            renderer.SetSharedMaterials(slots);
        }

        public void Publish(ValeClimate climate,IGameServer game)
        {
            int count=0;
            Nearby=false;
            foreach(var zone in climate.Zones)
            {
                float gap=Vector3.Distance(zone.Center,game.Position)-zone.Radius;
                if(gap>270 || count>=fields.Length) continue;
                if(gap<31) Nearby=true;
                fields[count]=new Vector4(zone.Center.x,zone.Center.z,1/zone.Radius,(int)zone.Kind);
                powers[count++]=zone.Power;
            }
            Shader.SetGlobalVectorArray("_ValeFields",fields);
            Shader.SetGlobalFloatArray("_ValePowers",powers);
            Shader.SetGlobalInt("_ValeCount",count);
            Shader.SetGlobalVector("_ValeClimate",new Vector4(climate.Moisture,climate.Cover,climate.Rain,Time.time));
        }

        public void Release()
        {
            foreach(var pair in originals) if(pair.Key) pair.Key.sharedMaterials=pair.Value;
            foreach(var material in copies.Values) Object.Destroy(material);
            Shader.SetGlobalVector("_ValeClimate",Vector4.zero);
            Shader.SetGlobalInt("_ValeCount",0);
        }
    }
}
