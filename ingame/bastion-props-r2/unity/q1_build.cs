// Prefab: a root carrying SetDressingMotion, the model under it, materials mapped, sway bones wired.
string name = "PROPNAME";
string dir = "Assets/Visuals/Environment/Props/Bastion/" + name + "/";
string shared = "Assets/Visuals/Environment/Props/Bastion/Materials/Bastion Prop ";
var region = new System.Collections.Generic.Dictionary<string, string> {
    { "bone", "Red" }, { "canvas", "Oxblood" }, { "ochre", "Bone" }, { "blue", "Dull Bone" }, { "brick", "Steel" }, { "slate", "Dark Steel" } };
var lamps = new System.Collections.Generic.Dictionary<string, string> { { "lamp", "Lamp" }, { "hot", "Reactor" }, { "win", "Window" }, { "shield", "Shield" } };
var model = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(dir + name + ".fbx");
if (model == null) return "no model for " + name;
var feel = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.ScriptableObject>("Assets/Settings/Game/SetDressingMotionFeel.asset");
if (feel == null) return "no profile";
var root = new UnityEngine.GameObject(name);
var go = (UnityEngine.GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(model);
go.name = "Model";
go.transform.SetParent(root.transform, false);
var contour = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>("Assets/Visuals/Environment/Stations/Outpost/Materials/Outpost Contour.mat");
string unmapped = "";
int skinned = 0;
foreach (var r in go.GetComponentsInChildren<UnityEngine.Renderer>())
{
    var smr = r as UnityEngine.SkinnedMeshRenderer;
    if (smr != null) { skinned++; smr.updateWhenOffscreen = true; }
    string n = r.sharedMaterial != null ? r.sharedMaterial.name : "none";
    if (n == "prop contour") { r.sharedMaterial = contour; continue; }
    if (lamps.ContainsKey(n)) { r.sharedMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(shared + lamps[n] + ".mat"); continue; }
    string key = n.StartsWith("prop ") ? n.Substring(5) : n;
    if (!region.ContainsKey(key)) { unmapped += " " + n; continue; }
    var m = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(dir + name + " " + region[key] + ".mat");
    if (m == null) { unmapped += " nomat:" + key; continue; }
    r.sharedMaterial = m;
}
var parts = new System.Collections.Generic.SortedDictionary<string, System.Collections.Generic.SortedDictionary<int, UnityEngine.Transform>>();
foreach (var t in go.GetComponentsInChildren<UnityEngine.Transform>())
{
    int at = t.name.LastIndexOf(".sway");
    if (at < 0) continue;
    string part = t.name.Substring(0, at);
    if (!parts.ContainsKey(part)) parts[part] = new System.Collections.Generic.SortedDictionary<int, UnityEngine.Transform>();
    parts[part][int.Parse(t.name.Substring(at + 5))] = t;
}
var motion = root.AddComponent<Substrate.Sectors.Elements.SetDressing.Visual.SetDressingMotion>();
var so = new UnityEditor.SerializedObject(motion);
so.FindProperty("feel").objectReferenceValue = feel;
so.FindProperty("model").objectReferenceValue = go.transform;
var arr = so.FindProperty("looseParts");
arr.arraySize = parts.Count;
int pi = 0;
string info = "";
foreach (var kv in parts)
{
    var el = arr.GetArrayElementAtIndex(pi++);
    var bones = el.FindPropertyRelative("bones");
    bones.arraySize = kv.Value.Count;
    int bi = 0;
    UnityEngine.Transform last = null;
    foreach (var b in kv.Value) { bones.GetArrayElementAtIndex(bi++).objectReferenceValue = b.Value; last = b.Value; }
    float reach = root.transform.InverseTransformVector(last.position - last.parent.position).magnitude;
    el.FindPropertyRelative("reach").floatValue = reach;
    info += " " + kv.Key + ":" + kv.Value.Count + "b/" + reach.ToString("0.00");
}
so.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, dir + name + ".prefab");
UnityEngine.Object.DestroyImmediate(root);
return name + ": skinned " + skinned + info + (unmapped != "" ? " UNMAPPED" + unmapped : "");
