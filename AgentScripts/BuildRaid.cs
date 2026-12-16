using UnityEngine;
using UnityEditor;
using Mater;
using System.Linq;
using System.IO;

public static class BuildRaid
{
    const string Folder="Assets/Game/Raid/";
    const string Output=Folder+"Resources/Raid/";
    static readonly float[] sizes={1.8f,1.76f,1.98f,1.84f,2,2.18f,2.38f,1.45f,
        1.18f,1.43f,1.35f,1.95f,2.35f,1.78f,1.62f,.72f,.98f};
    static Transform Child(Transform parent,string name,Vector3 position)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition=position;
        return t;
    }

    static T Save<T>(T asset,string path) where T:UnityEngine.Object
    {
        var old=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!old) { AssetDatabase.CreateAsset(asset,path); return asset; }
        EditorUtility.CopySerialized(asset,old);
        EditorUtility.SetDirty(old);
        AssetDatabase.SaveAssetIfDirty(old);
        return old;
    }

    static string PathFor(int i)=>Folder+"Models/Raid"+i;
    static Material Surface(int i)
    {
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(PathFor(i)+".jpg");
        if(!texture) throw new System.Exception("Missing texture "+i);
        var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Raid"+i};
        mat.SetTexture("_BaseMap",texture);
        mat.SetFloat("_Smoothness",.23f);
        return Save(mat,PathFor(i)+".mat");
    }

    static Mesh Model(int i)
    {
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(PathFor(i)+".fbx");
        var mf=model.GetComponentInChildren<MeshFilter>();
        var mesh=new Mesh{name="Raid"+i};
        mesh.CombineMeshes(new[]{new CombineInstance{mesh=mf.sharedMesh,transform=mf.transform.localToWorldMatrix}});
        var b=mesh.bounds;
        var scale=sizes[i]/(i<7?b.size.y:Mathf.Max(b.size.x,b.size.y,b.size.z));
        var vertices=mesh.vertices;
        for(int j=0;j<vertices.Length;j++)
            vertices[j]=(vertices[j]-b.center+Vector3.up*b.extents.y)*scale;
        mesh.vertices=vertices;
        mesh.RecalculateBounds();
        return mesh;
    }

    static void Equip(Transform parent,int i,Vector3 pos,Vector3 angles,float grip)
    {
        var t=Child(parent,"Gear"+i,pos);
        t.localEulerAngles=angles;
        var mesh=Model(i);
        var holder=Child(t,"Mesh",Vector3.down*mesh.bounds.size.y*grip);
        holder.gameObject.AddComponent<MeshFilter>().sharedMesh=Save(mesh,PathFor(i)+".asset");
        holder.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Surface(i);
    }

    static void Rig(Transform body,int i)
    {
        var mesh=Model(i);
        float h=sizes[i];
        var v=mesh.vertices;
        float reach=mesh.bounds.extents.x;
        float y=v.Where(p=>Mathf.Abs(p.x)>reach*.75f).Average(p=>p.y);
        float shoulder=.117f*h;
        var bones=new[]{body,Child(body,"RightArm",new Vector3(shoulder,y,0)),
            Child(body,"LeftArm",new Vector3(-shoulder,y,0)),
            Child(body,"RightLeg",new Vector3(.065f*h,.45f*h,0)),
            Child(body,"LeftLeg",new Vector3(-.065f*h,.45f*h,0))};
        var weights=new BoneWeight[v.Length];
        for(int j=0;j<v.Length;j++)
        {
            var p=v[j];
            float x=Mathf.Abs(p.x)/h;
            bool leg=p.y<h*.46f;
            float w=leg ? Mathf.InverseLerp(.46f,.28f,p.y/h)*Mathf.InverseLerp(0,.045f,x)
                : Mathf.InverseLerp(.09f,.166f,x)*Mathf.InverseLerp(.16f,.08f,Mathf.Abs(p.y-y)/h);
            // The archer's shoulder strap and fletching follow the torso.
            if(i==1 && !leg) w*=Mathf.InverseLerp(.065f,.035f,(p.y-y)/h)
                * Mathf.InverseLerp(-.06f,-.035f,p.z/h);
            weights[j]=new BoneWeight{boneIndex0=(leg?3:1)+(p.x<0?1:0),weight0=w,boneIndex1=0,weight1=1-w};
        }
        mesh.boneWeights=weights;
        mesh.bindposes=bones.Select(b=>b.worldToLocalMatrix*body.localToWorldMatrix).ToArray();
        var skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();
        skin.rootBone=body;
        skin.bones=bones;
        skin.sharedMesh=Save(mesh,PathFor(i)+".asset");
        skin.sharedMaterial=Surface(i);
        skin.localBounds=new Bounds(Vector3.up*h*.5f,Vector3.one*h*1.6f);
        bones[1].localEulerAngles=new Vector3(0,0,-66);
        bones[2].localEulerAngles=new Vector3(0,0,72);
        var correction=new[]{0f,0f,.065f,.045f,.17f,.11f,.045f}[i];
        var palm=new Vector3(reach-shoulder-.06f*h,0,0)
            + Quaternion.Inverse(bones[1].localRotation)*Vector3.left*correction;
        Equip(bones[1],8+i,palm,
            new Vector3(i==1?0:30,0,66),i switch{1=>.5f,3 or 4=>.34f,_=>.16f});
        if(i==1) Equip(body,15,new Vector3(-.07f,1.17f,-.21f),new Vector3(0,0,-25),.5f);
    }

    public static string Build()
    {
        Directory.CreateDirectory(Output);
        AssetDatabase.Refresh();
        Save(new Material(Shader.Find("Mater/RaidGlow")){name="Glow"},Output+"Glow.mat");
        var result="";
        for(int i=0;i<=8;i++)
        {
            if(!File.Exists(PathFor(i==8?16:i)+".fbx") ||
               (i<7 && !File.Exists(PathFor(8+i)+".fbx")) ||
               (i==1 && !File.Exists(PathFor(15)+".fbx"))) continue;
            string name=i==8?"Arrow":((Raider)i).ToString();
            var root=new GameObject(name);
            try
            {
                var body=Child(root.transform,"Body",Vector3.zero);
                if(i<7) Rig(body,i);
                else Equip(body,i==7?7:16,Vector3.zero,i==7?Vector3.zero:Vector3.right*90,i==7?0:.5f);
                PrefabUtility.SaveAsPrefabAsset(root,Output+name+".prefab",out bool ok);
                if(!ok) throw new System.Exception(name);
                result+=name+" ";
            }
            finally { Object.DestroyImmediate(root); }
        }
        return result;
    }
}
