// One drawn-surface material per palette region, copied from the Bastion armory's so lighting settings match.
string dir = "Assets/Visuals/Environment/Props/Generator/";
string source = "Assets/Visuals/Environment/Stations/Armory/Bastion/Armory Bastion Bone.mat";
var keys = new[] { "bone", "canvas", "ochre", "blue", "brick", "slate" };
var hex = new[] { "#8C2731", "#5A1923", "#DCC9AA", "#B5A186", "#45404A", "#28252B" };
System.Func<string, UnityEngine.Texture2D> tex = n => UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Texture2D>(dir + n + ".png");
UnityEngine.Color bone, red;
UnityEngine.ColorUtility.TryParseHtmlString("#DCC9AA", out bone);
UnityEngine.ColorUtility.TryParseHtmlString("#8C2731", out red);
for (int i = 0; i < keys.Length; i++)
{
    string path = dir + "Prop " + keys[i] + ".mat";
    if (UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(path) == null)
        UnityEditor.AssetDatabase.CopyAsset(source, path);
    var m = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(path);
    UnityEngine.Color c;
    UnityEngine.ColorUtility.TryParseHtmlString(hex[i], out c);
    m.SetColor("_PaperColor", c);
    var lin = c.linear * 2f;
    m.SetColor("_PaintLightColor", new UnityEngine.Color(UnityEngine.Mathf.Min(1f, lin.r), UnityEngine.Mathf.Min(1f, lin.g), UnityEngine.Mathf.Min(1f, lin.b), 1f).gamma);
    m.SetTexture("_PaintShadowMap", tex("Shadow"));
    m.SetTexture("_PaintLightMap", tex("Light"));
    m.SetTexture("_PaintInkMap", tex("Ink"));
    // Region mask: R bone livery, G red livery, A the part's own colour.
    m.SetTexture("_PaintRegionMask0", tex("Region"));
    m.SetFloat("_PaintRegionCount", 4f);
    m.SetColor("_PaintRegionColor0", bone);
    m.SetColor("_PaintRegionColor1", red);
    m.SetColor("_PaintRegionColor2", UnityEngine.Color.black);
    m.SetColor("_PaintRegionColor3", c);
    UnityEditor.EditorUtility.SetDirty(m);
}
foreach (var lamp in new[] { "lamp", "hot", "win" })
{
    string path = dir + "Prop " + lamp + ".mat";
    if (UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(path) == null)
        UnityEditor.AssetDatabase.CopyAsset("Assets/Visuals/Environment/Stations/Outpost/Materials/Outpost Window.mat", path);
}
UnityEditor.AssetDatabase.SaveAssets();
return "materials ready";
