using UnityEngine;
using UnityEditor;
using System.IO;

public static class RaidPreview
{
    public static string Render()
    {
        var util=new PreviewRenderUtility();
        try
        {
            var cam=util.camera;
            cam.orthographic=true;
            cam.orthographicSize=1.65f;
            cam.transform.position=new Vector3(0,1.35f,6);
            cam.transform.rotation=Quaternion.Euler(0,180,0);
            cam.nearClipPlane=.1f;
            cam.farClipPlane=20;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.27f,.32f,.38f);
            util.lights[0].intensity=1.6f;
            util.lights[0].transform.rotation=Quaternion.Euler(30,150,0);
            util.lights[1].intensity=1;
            util.ambientColor=Color.gray;
            var names=new[]{"Sword","Archer","Berserker","Shaman","Guard","Executioner","Warlord","Chest"};
            for(int i=0;i<8;i++)
            {
                var prefab=Resources.Load<GameObject>("Raid/"+names[i]);
                if(!prefab) continue;
                var go=UnityEngine.Object.Instantiate(prefab);
                util.AddSingleGO(go);
                go.transform.position=new Vector3((3.5f-i)*1.62f,0,0);
            }
            util.BeginStaticPreview(new Rect(0,0,1600,400));
            util.Render(true);
            var tex=util.EndStaticPreview();
            File.WriteAllBytes("/private/tmp/raidpreview.png",tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return "OK";
        }
        finally { util.Cleanup(); }
    }
}
