// The Bastion props' shared motion profile.
UnityEditor.AssetDatabase.Refresh();
string path = "Assets/Settings/Game/SetDressingMotionFeel.asset";
var existing = UnityEditor.AssetDatabase.LoadAssetAtPath<Substrate.Sectors.Elements.SetDressing.Visual.SetDressingMotionFeelProfile>(path);
if (existing != null) return "profile exists";
var p = UnityEngine.ScriptableObject.CreateInstance<Substrate.Sectors.Elements.SetDressing.Visual.SetDressingMotionFeelProfile>();
UnityEditor.AssetDatabase.CreateAsset(p, path);
UnityEditor.AssetDatabase.SaveAssets();
return "profile created";
