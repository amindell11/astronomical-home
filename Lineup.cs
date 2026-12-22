using System; using System.Collections.Generic; using System.IO; using System.Linq; using UnityEditor; using UnityEngine; using UnityEngine.Rendering;
public static class Lineup {
  static readonly string[] Fleet = { "Crimson","Nightshade","Apsis","Vanguard","Valis","Bulwark" };
  public static string Run(string outDir) {
    Directory.CreateDirectory(outDir);
    var prior = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
    var log = "";
    try {
      foreach (var game in new[]{false,true}) {
        var suffix = game ? "-game-light" : "";
        Shot(Fleet, Quaternion.identity, game, 2400, 520, Path.Combine(outDir, "fleet"+suffix+".png"), ref log);
        Shot(Fleet, Quaternion.identity, game, 1024, 222, Path.Combine(outDir, "fleet-small"+suffix+".png"), ref log);
        Shot(new[]{"Apsis"}, Quaternion.identity, game, 1000, 1000, Path.Combine(outDir, "apsis-top"+suffix+".png"), ref log);
      }
      Shot(new[]{"Apsis"}, Quaternion.Euler(0,35,0), true, 900, 900, Path.Combine(outDir, "apsis-bank.png"), ref log);
      Shot(new[]{"Apsis"}, Quaternion.Euler(-55,0,0)*Quaternion.Euler(0,0,150), true, 900, 900, Path.Combine(outDir, "apsis-quarter-front.png"), ref log);
      Shot(new[]{"Apsis"}, Quaternion.Euler(-55,0,0)*Quaternion.Euler(0,0,-30), true, 900, 900, Path.Combine(outDir, "apsis-quarter-aft.png"), ref log);
      Shot(new[]{"Apsis"}, Quaternion.Euler(0,180,0), true, 900, 900, Path.Combine(outDir, "apsis-bottom.png"), ref log);
    } finally { ShaderUtil.allowAsyncCompilation = prior; }
    return log;
  }
  static void Shot(string[] names, Quaternion turn, bool game, int w, int h, string file, ref string log) {
    var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
    var amb = RenderSettings.ambientMode; var col = RenderSettings.ambientLight; var fog = RenderSettings.fog; var sun = RenderSettings.sun;
    try {
      RenderSettings.fog = false; RenderSettings.ambientMode = AmbientMode.Flat;
      RenderSettings.ambientLight = game ? new Color(.42f,.44f,.48f) : new Color(.24f,.24f,.24f);
      var visible = new List<Renderer>();
      for (var i = 0; i < names.Length; i++) {
        var ship = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ships/"+names[i]+".prefab"), scene);
        ship.transform.SetPositionAndRotation(new Vector3((i-(names.Length-1)*.5f)*3.5f,0,0), turn);
        foreach (var c in ship.GetComponentsInChildren<Canvas>(true)) c.gameObject.SetActive(false);
        foreach (var r in ship.GetComponentsInChildren<Renderer>(true)) {
          r.enabled = AnimationUtility.CalculateTransformPath(r.transform, ship.transform).StartsWith("ShipBaseRig/Hull/");
          if (r.enabled) visible.Add(r);
        }
        var own = visible.Where(r => r.transform.IsChildOf(ship.transform)).ToArray(); var ob = own[0].bounds; foreach (var r in own) ob.Encapsulate(r.bounds);
        if (!game && names.Length > 1) log += names[i]+" "+ob.size.ToString("F2")+"; ";
      }
      if (game) { var l = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scenes/Lighting.prefab"), scene); foreach (var x in l.GetComponentsInChildren<Light>(true)) { x.shadows = LightShadows.None; if (x.type==LightType.Directional) RenderSettings.sun = x; } }
      else { var g = new GameObject("key"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, scene); var l = g.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.6f; l.transform.rotation = Quaternion.Euler(20,-25,0); RenderSettings.sun = l; }
      var b = visible[0].bounds; foreach (var r in visible) b.Encapsulate(r.bounds);
      var cg = new GameObject("cam"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cg, scene);
      var cam = cg.AddComponent<Camera>(); cam.scene = scene; cam.orthographic = true; cam.aspect = (float)w/h; cam.orthographicSize = Mathf.Max(b.extents.x/cam.aspect, b.extents.y)*1.08f;
      cam.transform.position = new Vector3(b.center.x,b.center.y,-30); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.035f,.04f,.05f); cam.farClipPlane = 100; cam.allowHDR = false;
      var rt = new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){antiAliasing=4}; cam.targetTexture = rt; cam.Render(); cam.Render(); RenderTexture.active = rt;
      var t = new Texture2D(w,h,TextureFormat.RGB24,false); t.ReadPixels(new Rect(0,0,w,h),0,0); t.Apply(); File.WriteAllBytes(file,t.EncodeToPNG());
      RenderTexture.active = null; cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(t);
    } finally { RenderSettings.ambientMode = amb; RenderSettings.ambientLight = col; RenderSettings.fog = fog; RenderSettings.sun = sun; UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
  }
}
