// Paint masks are data, not colour: linear, like the stations' masks.
string dir = "Assets/Visuals/Environment/Props/Generator/";
int changed = 0;
foreach (var name in new[] { "Shadow", "Light", "Ink", "Region" })
{
    var imp = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(dir + name + ".png");
    if (imp == null) return "missing importer for " + name;
    if (imp.sRGBTexture || imp.alphaIsTransparency)
    {
        imp.sRGBTexture = false;
        imp.alphaIsTransparency = false;
        imp.SaveAndReimport();
        changed++;
    }
}
return "linear masks, reimported " + changed;
