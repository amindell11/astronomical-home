var sb = new System.Text.StringBuilder();
var apply = true;
foreach (var n in new[]{"__SHIP__"}) {
  var path = "Assets/Prefabs/Ships/" + n + ".prefab";
  var root = UnityEditor.PrefabUtility.LoadPrefabContents(path);
  var changed = false;
  try {
    var t = root.transform;
    var tris = new System.Collections.Generic.List<UnityEngine.Vector2>();
    foreach (var f in t.Find("ShipBaseRig/Hull").GetComponentsInChildren<UnityEngine.MeshFilter>(true)) {
      var m = f.sharedMesh; if (!m) continue; var v = m.vertices; var idx = m.triangles;
      for (var i = 0; i < idx.Length; i++) { var p = t.InverseTransformPoint(f.transform.TransformPoint(v[idx[i]])); tris.Add(new UnityEngine.Vector2(p.x, p.y)); }
    }
    const float cell = 0.01f; const int G = 800; var grid = new bool[G, G];
    for (var i = 0; i < tris.Count; i += 3) {
      var a = tris[i]; var b = tris[i+1]; var c = tris[i+2];
      int x0 = UnityEngine.Mathf.FloorToInt(UnityEngine.Mathf.Min(a.x, UnityEngine.Mathf.Min(b.x, c.x)) / cell) + G/2, x1 = UnityEngine.Mathf.CeilToInt(UnityEngine.Mathf.Max(a.x, UnityEngine.Mathf.Max(b.x, c.x)) / cell) + G/2;
      int y0 = UnityEngine.Mathf.FloorToInt(UnityEngine.Mathf.Min(a.y, UnityEngine.Mathf.Min(b.y, c.y)) / cell) + G/2, y1 = UnityEngine.Mathf.CeilToInt(UnityEngine.Mathf.Max(a.y, UnityEngine.Mathf.Max(b.y, c.y)) / cell) + G/2;
      for (var gx = UnityEngine.Mathf.Max(0,x0); gx <= UnityEngine.Mathf.Min(G-1,x1); gx++)
      for (var gy = UnityEngine.Mathf.Max(0,y0); gy <= UnityEngine.Mathf.Min(G-1,y1); gy++) {
        if (grid[gx,gy]) continue;
        var q = new UnityEngine.Vector2((gx - G/2 + 0.5f) * cell, (gy - G/2 + 0.5f) * cell);
        float d1 = (q.x-b.x)*(a.y-b.y)-(a.x-b.x)*(q.y-b.y), d2 = (q.x-c.x)*(b.y-c.y)-(b.x-c.x)*(q.y-c.y), d3 = (q.x-a.x)*(c.y-a.y)-(c.x-a.x)*(q.y-a.y);
        bool neg = d1<0||d2<0||d3<0, pos = d1>0||d2>0||d3>0; if (!(neg&&pos)) grid[gx,gy] = true; }
    }
    System.Func<UnityEngine.Vector2, bool> Inside = q => { int gx = UnityEngine.Mathf.FloorToInt(q.x / cell) + G/2, gy = UnityEngine.Mathf.FloorToInt(q.y / cell) + G/2; return gx >= 0 && gy >= 0 && gx < G && gy < G && grid[gx,gy]; };
    var line = n + ":";
    foreach (UnityEngine.Transform socket in t.Find("ShipBaseRig/Thruster/Rcs")) {
      var p3 = t.InverseTransformPoint(socket.position);
      var p = new UnityEngine.Vector2(p3.x, p3.y);
      var up3 = t.InverseTransformDirection(socket.up);
      var dir = -new UnityEngine.Vector2(up3.x, up3.y);
      if (dir.magnitude < 0.3f) dir = new UnityEngine.Vector2(UnityEngine.Mathf.Sign(p.x), 0f);
      dir.Normalize();
      // Edge: the first point along the flame direction where the hull ends.
      float s = 0f; const float step = 0.005f;
      if (Inside(p)) { while (s < 1.5f && Inside(p + dir * (s + step))) s += step; }
      else { s = 0f; while (s > -1.5f && !Inside(p + dir * (s - step))) s -= step; if (s <= -1.5f) { line += $" {socket.name}:NO-HULL"; continue; } }
      if (UnityEngine.Mathf.Abs(s) > 0.25f) { line += $" {socket.name}:LEFT {(s>0?"buried":"floating")} {UnityEngine.Mathf.Abs(s):F2}"; }
      else if (UnityEngine.Mathf.Abs(s) > 0.02f) {
        var np = p + dir * s;
        line += $" {socket.name}:{(s>0?"buried":"floating")} {UnityEngine.Mathf.Abs(s):F2} ({p.x:F2},{p.y:F2})->({np.x:F2},{np.y:F2})";
        if (apply) { socket.position = t.TransformPoint(new UnityEngine.Vector3(np.x, np.y, p3.z)); changed = true; }
      }
    }
    if (changed) UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path);
    sb.AppendLine(line);
  } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); }
}
return sb.ToString();
