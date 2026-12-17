using UnityEditor;
using UnityEngine;
using System.Linq;
using System.IO;

public static class RigWildlife
{
    const string Folder="Assets/Game/Resources/WildlifeRig/";
    public static string Build()
    {
        if(EditorApplication.isPlaying) return "Stop play mode first";
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        var report="";
        foreach(var source in Resources.LoadAll<GameObject>("Wildlife"))
        {
            var root=new GameObject(source.name);
            try
            {
                var filter=source.GetComponentInChildren<MeshFilter>();
                var mesh=new Mesh{name=source.name};
                var basis=source.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                if(source.name.Contains("lynx")) basis=Matrix4x4.Rotate(Quaternion.Euler(0,90,0))*basis;
                mesh.CombineMeshes(new[]{new CombineInstance{mesh=filter.sharedMesh,transform=basis}});
                var b=mesh.bounds;
                bool bird=source.name.Contains("eagle");
                bool longTail=source.name.Contains("lizard");
                float h=b.size.y, z=b.size.z;
                float hip=h*(longTail?.31f:.44f);
                float split=longTail?.06f:0;
                var body=new GameObject("Body").transform;
                body.SetParent(root.transform,false);
                var bones=new Transform[6];
                bones[0]=body;
                for(int i=1;i<=5;i++)
                {
                    bool front=i<=2;
                    var bone=new GameObject(new[]{"","FrontLeft","FrontRight","RearLeft","RearRight","Head"}[i]).transform;
                    bone.SetParent(body,false);
                    bone.localPosition=i==5?new Vector3(0,h*.61f,z*.21f):
                        new Vector3((i%2==1?-1:1)*b.extents.x*.4f,bird && front?h*.57f:hip,
                            split+z*(front?.19f:-.19f));
                    bones[i]=bone;
                }
                var vertices=mesh.vertices;
                var weights=new BoneWeight[vertices.Length];
                for(int i=0;i<vertices.Length;i++)
                {
                    var p=vertices[i];
                    int side=p.x<0?0:1;
                    float limb=Mathf.InverseLerp(hip,hip*.39f,p.y)*Mathf.InverseLerp(0,z*.09f,Mathf.Abs(p.z-split));
                    int bone=(p.z>split?1:3)+side;
                    if(bird)
                    {
                        limb=Mathf.InverseLerp(.1f,.32f,Mathf.Abs(p.x));
                        bone=1+side;
                    }
                    float head=Mathf.InverseLerp(.18f,.39f,p.z/z)*Mathf.InverseLerp(.26f,.57f,p.y/h)*(1-limb);
                    weights[i]=new BoneWeight{boneIndex0=0,weight0=1-limb-head,boneIndex1=bone,weight1=limb,boneIndex2=5,weight2=head};
                }
                mesh.boneWeights=weights;
                mesh.bindposes=bones.Select(t=>t.worldToLocalMatrix).ToArray();
                var path=Folder+source.name;
                var prior=AssetDatabase.LoadAssetAtPath<Mesh>(path+".asset");
                if(prior){EditorUtility.CopySerialized(mesh,prior);Object.DestroyImmediate(mesh);mesh=prior;}
                else AssetDatabase.CreateAsset(mesh,path+".asset");
                var skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();
                skin.bones=bones;
                skin.rootBone=body;
                skin.sharedMesh=mesh;
                skin.sharedMaterial=filter.GetComponent<MeshRenderer>().sharedMaterial;
                skin.localBounds=new Bounds(b.center,b.size+Vector3.one*.7f);
                root.transform.localScale=source.transform.localScale;
                if(!PrefabUtility.SaveAsPrefabAsset(root,path+".prefab")) throw new System.Exception(path);
                report+=source.name+" "+mesh.vertexCount+" "+skin.sharedMaterial.name+"\n";
            }
            finally{Object.DestroyImmediate(root);}
        }
        AssetDatabase.SaveAssets();
        return report;
    }
}
