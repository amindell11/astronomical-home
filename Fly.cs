using System.Linq; using System.Reflection; using UnityEngine; using UnityEngine.SceneManagement; using UnityEditor;
public static class Fly {
  const BindingFlags F = BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
  public static string Launch(string sector) {
    QualitySettings.SetQualityLevel(2, true);
    var offer = AssetDatabase.LoadMainAssetAtPath("Assets/Settings/Ships/PlayerLoadout.asset");
    var ships = offer.GetType().GetField("ships", F); var apsis = AssetDatabase.LoadAssetAtPath<Ships.Ship>("Assets/Prefabs/Ships/Apsis.prefab");
    var list = (Ships.Ship[])ships.GetValue(offer); if (!list.Contains(apsis)) ships.SetValue(offer, list.Append(apsis).ToArray());
    var host = Object.FindObjectsByType<Game.GameHost>(FindObjectsInactive.Include, FindObjectsSortMode.None)[0];
    var f = typeof(Game.GameHost).GetField("evidenceSetup", F); var e = System.Activator.CreateInstance(f.FieldType, true);
    void Set(string n,string v)=>f.FieldType.GetField(n,F).SetValue(e,v);
    Set("id","apsis"); Set("label","apsis"); Set("instruction","Apsis"); Set("sector",sector); Set("ship","Apsis"); f.SetValue(host,e);
    host.gameObject.SetActive(true); return "launched";
  }
  public static string Prep() {
    UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/InitScene.unity");
    var host = Object.FindObjectsByType<Game.GameHost>(FindObjectsInactive.Include, FindObjectsSortMode.None)[0]; host.gameObject.SetActive(false);
    EditorApplication.isPlaying = true; return "entering";
  }
  public static string State() => string.Join("; ", Object.FindObjectsByType<Ships.Ship>(FindObjectsSortMode.None).Select(s=>s.name+" "+s.transform.position+" v"+s.Rigidbody.linearVelocity.magnitude.ToString("F1")))+" t"+Time.time+" q"+QualitySettings.GetQualityLevel();
}
