// Unsaved capture scene: the Bastion armory, the player ship and the generator pod on the play plane (XY).
var old = UnityEngine.GameObject.Find("PROP_CAPTURE");
if (old != null) UnityEngine.Object.DestroyImmediate(old);
var root = new UnityEngine.GameObject("PROP_CAPTURE");
string dir = "Assets/Visuals/Environment/Props/Generator/";
var log = new System.Text.StringBuilder();

System.Func<string, UnityEngine.Vector3, UnityEngine.Quaternion, UnityEngine.GameObject> place = (path, pos, rot) =>
{
    var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);
    var go = (UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(asset);
    go.transform.SetParent(root.transform);
    go.transform.position = pos;
    go.transform.rotation = rot;
    return go;
};
var up = UnityEngine.Quaternion.Euler(-90f, 0f, 0f);   // model +Y (its top) toward the camera at -Z
place("Assets/Visuals/Environment/Stations/Armory/Bastion/Armory Bastion Model.prefab", new UnityEngine.Vector3(22f, 3f, 0f), up);
var ship = place("Assets/Prefabs/Ships/Vanguard.prefab", new UnityEngine.Vector3(0f, -5f, 0f), UnityEngine.Quaternion.identity);
var gen = place(dir + "Generator.fbx", new UnityEngine.Vector3(-7f, 0f, 0f), UnityEngine.Quaternion.Euler(-65f, 25f, 0f));

var contour = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>("Assets/Visuals/Environment/Stations/Outpost/Materials/Outpost Contour.mat");
var seen = new System.Collections.Generic.SortedSet<string>();
foreach (var r in gen.GetComponentsInChildren<UnityEngine.MeshRenderer>())
{
    string n = r.sharedMaterial != null ? r.sharedMaterial.name : "none";
    seen.Add(n);
    if (n == "prop contour") { r.sharedMaterial = contour; continue; }
    string key = n.StartsWith("prop ") ? n.Substring(5) : n;
    var m = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(dir + "Prop " + key + ".mat");
    if (m != null) r.sharedMaterial = m; else log.Append(" unmapped:" + n);
}
var lgo = new UnityEngine.GameObject("capture_light");
lgo.transform.SetParent(root.transform);
var l = lgo.AddComponent<UnityEngine.Light>();
l.type = UnityEngine.LightType.Directional;
l.intensity = 1.6f;
lgo.transform.rotation = UnityEngine.Quaternion.Euler(35f, 25f, 0f);
var sky = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>("Assets/Visuals/Locales/Sky/Locales/CopperTurquoise/Background.mat");
return "materials on fbx: " + string.Join(", ", seen) + log + " | ship rot " + ship.transform.rotation.eulerAngles + " | sky shader " + (sky != null ? sky.shader.name : "none");
