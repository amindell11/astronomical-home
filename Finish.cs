using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using UnityEditor; using UnityEngine; using UnityEngine.Rendering;
public static class Finish {
  public static string Run(string outDir) {
    Directory.CreateDirectory(outDir);
    var ship = AssetDatabase.LoadAssetAtPath<Ships.Ship>("Assets/Prefabs/Ships/Apsis.prefab");
    var t = System.AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("UI.Screens.ShipSilhouettes")).First(x=>x!=null);
    t.GetMethod("BakeShip", BindingFlags.NonPublic|BindingFlags.Static).Invoke(null, new object[]{ship, "Assets/Resources/"+UI.Hangar.Displays.HangarMainDisplayView.SilhouetteFolder, 512});
    t.GetMethod("BakeShip", BindingFlags.NonPublic|BindingFlags.Static).Invoke(null, new object[]{ship, "Assets/Resources/RunRecap/Ships", 128});
    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Visuals/Ships/Apsis/Breakup/Apsis burst.anim");
    var prior = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
    try {
      var i=0; foreach (var f in new[]{0f,.05f,.15f,.3f,.5f,.8f}) Shot("Assets/Visuals/Ships/Apsis/Breakup/ApsisBreakup.prefab", Quaternion.identity, clip, f*clip.length, 3.4f, Path.Combine(outDir,"burst"+(i++)+".png"));
      Shot("Assets/Prefabs/Ships/Apsis.prefab", Quaternion.Euler(-50,0,0)*Quaternion.Euler(0,0,150), null,0,1.6f, Path.Combine(outDir,"hero-front.png"));
      Shot("Assets/Prefabs/Ships/Apsis.prefab", Quaternion.Euler(-50,0,0)*Quaternion.Euler(0,0,-30), null,0,1.6f, Path.Combine(outDir,"hero-aft.png"));
      Shot("Assets/Prefabs/Ships/Apsis.prefab", Quaternion.Euler(0,180,0), null,0,1.6f, Path.Combine(outDir,"hero-bottom.png"));
      Shot("Assets/Prefabs/Ships/Apsis.prefab", Quaternion.Euler(0,40,0), null,0,1.6f, Path.Combine(outDir,"hero-bank.png"));
    } finally { ShaderUtil.allowAsyncCompilation = prior; }
    return "clip "+clip.length;
  }
  static void Shot(string prefab, Quaternion turn, AnimationClip clip, float time, float size, string file) {
    var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene(); var am=RenderSettings.ambientMode; var al=RenderSettings.ambientLight; var fog=RenderSettings.fog; var sun=RenderSettings.sun;
    try {
      RenderSettings.fog=false; RenderSettings.ambientMode=AmbientMode.Flat; RenderSettings.ambientLight=new Color(.24f,.24f,.24f);
      var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefab),scene);
      if (clip) clip.SampleAnimation(go,time);
      if (clip) { var hull=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ships/Apsis.prefab").transform.Find("ShipBaseRig/Hull/Hull"); go.transform.rotation=Quaternion.Inverse(hull.root.rotation)*hull.rotation; go.transform.localScale=hull.lossyScale; } else go.transform.rotation=turn*go.transform.rotation;
      if (!clip) foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled=AnimationUtility.CalculateTransformPath(r.transform,go.transform).StartsWith("ShipBaseRig/Hull/");
      foreach (var c in go.GetComponentsInChildren<Canvas>(true)) c.gameObject.SetActive(false);
      var g=new GameObject("key"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g,scene); var l=g.AddComponent<Light>(); l.type=LightType.Directional; l.intensity=1.6f; l.transform.rotation=Quaternion.Euler(20,-25,0); RenderSettings.sun=l;
      var cg=new GameObject("cam"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cg,scene); var cam=cg.AddComponent<Camera>(); cam.scene=scene; cam.orthographic=true; cam.orthographicSize=size; cam.transform.position=new Vector3(0,0,-30); cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=new Color(.035f,.04f,.05f); cam.farClipPlane=100; cam.allowHDR=false;
      var rt=new RenderTexture(900,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){antiAliasing=4}; cam.targetTexture=rt; cam.Render(); cam.Render(); RenderTexture.active=rt; var x=new Texture2D(900,900,TextureFormat.RGB24,false); x.ReadPixels(new Rect(0,0,900,900),0,0); x.Apply(); File.WriteAllBytes(file,x.EncodeToPNG()); RenderTexture.active=null; cam.targetTexture=null; Object.DestroyImmediate(rt); Object.DestroyImmediate(x);
    } finally { RenderSettings.ambientMode=am; RenderSettings.ambientLight=al; RenderSettings.fog=fog; RenderSettings.sun=sun; UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);}
  }
}
