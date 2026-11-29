var ship = UnityEngine.GameObject.Find("PROP_CAPTURE").transform.Find("Vanguard");
var sb = new System.Text.StringBuilder();
foreach (var r in ship.GetComponentsInChildren<UnityEngine.Renderer>(true))
{
    var mf = r.GetComponent<UnityEngine.MeshFilter>();
    string mesh = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "-";
    bool keep = r is UnityEngine.MeshRenderer && mesh != "Quad" && mesh != "Plane" && mesh != "-";
    r.enabled = keep;
    sb.Append(r.GetType().Name + ":" + r.name + ":" + mesh + (keep ? "+ " : "- "));
}
return sb.ToString();
