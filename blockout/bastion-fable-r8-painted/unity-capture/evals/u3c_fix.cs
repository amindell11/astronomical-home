string dir = "Assets/Visuals/Environment/Props/Generator/";
var root = UnityEngine.GameObject.Find("PROP_CAPTURE").transform;
var gen = root.Find("Generator");
var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(dir + "Generator.fbx");
var imported = asset.transform.localRotation;
// Model top toward the camera, then tipped the way a placed prop would sit.
gen.rotation = UnityEngine.Quaternion.Euler(25f, 20f, 0f) * UnityEngine.Quaternion.Euler(-90f, 0f, 0f) * imported;
foreach (var pair in new[] { new[] { "lamp", "2.0,0.62,0.16" }, new[] { "hot", "2.2,0.5,0.1" }, new[] { "win", "1.8,0.7,0.25" } })
{
    var m = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(dir + "Prop " + pair[0] + ".mat");
    var v = pair[1].Split(',');
    m.SetColor("_EmissionColor", new UnityEngine.Color(float.Parse(v[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(v[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(v[2], System.Globalization.CultureInfo.InvariantCulture), 1f));
    UnityEditor.EditorUtility.SetDirty(m);
}
return "imported root rot " + imported.eulerAngles + " scale " + asset.transform.localScale + " gen now " + gen.rotation.eulerAngles;
