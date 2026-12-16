using UnityEditor;
using UnityEngine;
using System.IO;
using System.Linq;

public static class SetupWildlife
{
    public static string Configure()
    {
        const string src="Assets/Game/TripoLibrary/Prefabs/Creatures/";
        const string dst="Assets/Game/Resources/Wildlife/";
        Directory.CreateDirectory(dst);
        foreach(var name in new[]{"hostile-red-fox","wild-boar","hostile-forest-wolf","hostile-eurasian-lynx","hostile-wild-macaque","hostile-brown-bear","mountain-stag","takin-beast","tiger","giant-monitor-lizard","giant-mountain-eagle"})
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(src+name+".prefab");
            if(!prefab) throw new System.Exception("Missing "+name);
            var path=dst+name+".prefab";
            if(!File.Exists(path)) PrefabUtility.SaveAsPrefabAsset(prefab,path);
        }
        AssetDatabase.Refresh();
        var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/CloudVale.unity",UnityEditor.SceneManagement.OpenSceneMode.Single);
        foreach(var p in Object.FindObjectsByType<Mater.Playground>())
            if(p.exploration)
            {
                var so=new SerializedObject(p);
                so.FindProperty("wildlifeCatalog").objectReferenceValue=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Game/WildlifeCatalog.json");
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(p);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            }
        if(!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene)) throw new System.Exception("Could not save CloudVale");
        return "Configured wildlife resources and CloudVale";
    }
}
