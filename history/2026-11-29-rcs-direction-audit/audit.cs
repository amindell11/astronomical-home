var n = "__SHIP__";
var outDir = "__OUT__";
var go = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/Prefabs/Ships/" + n + ".prefab");
var t = go.transform;
const float cell = 0.01f; const int G = 600; const float flame = 0.6f;
var grid = new bool[G, G];
foreach (var f in t.Find("ShipBaseRig/Hull").GetComponentsInChildren<UnityEngine.MeshFilter>(true)) {
  var m = f.sharedMesh; if (!m) continue; var v = m.vertices; var idx = m.triangles;
  var w = new UnityEngine.Vector2[v.Length];
  for (var i = 0; i < v.Length; i++) { var p = t.InverseTransformPoint(f.transform.TransformPoint(v[i])); w[i] = new UnityEngine.Vector2(p.x, p.y); }
  for (var i = 0; i < idx.Length; i += 3) {
    var a = w[idx[i]]; var b = w[idx[i+1]]; var c = w[idx[i+2]];
    int x0 = UnityEngine.Mathf.Max(0, UnityEngine.Mathf.FloorToInt(UnityEngine.Mathf.Min(a.x, UnityEngine.Mathf.Min(b.x, c.x)) / cell) + G/2);
    int x1 = UnityEngine.Mathf.Min(G-1, UnityEngine.Mathf.CeilToInt(UnityEngine.Mathf.Max(a.x, UnityEngine.Mathf.Max(b.x, c.x)) / cell) + G/2);
    int y0 = UnityEngine.Mathf.Max(0, UnityEngine.Mathf.FloorToInt(UnityEngine.Mathf.Min(a.y, UnityEngine.Mathf.Min(b.y, c.y)) / cell) + G/2);
    int y1 = UnityEngine.Mathf.Min(G-1, UnityEngine.Mathf.CeilToInt(UnityEngine.Mathf.Max(a.y, UnityEngine.Mathf.Max(b.y, c.y)) / cell) + G/2);
    for (var gx = x0; gx <= x1; gx++) for (var gy = y0; gy <= y1; gy++) {
      if (grid[gx,gy]) continue;
      var q = new UnityEngine.Vector2((gx - G/2 + 0.5f) * cell, (gy - G/2 + 0.5f) * cell);
      float d1 = (q.x-b.x)*(a.y-b.y)-(a.x-b.x)*(q.y-b.y), d2 = (q.x-c.x)*(b.y-c.y)-(b.x-c.x)*(q.y-c.y), d3 = (q.x-a.x)*(c.y-a.y)-(c.x-a.x)*(q.y-a.y);
      bool neg = d1<0||d2<0||d3<0, pos = d1>0||d2>0||d3>0; if (!(neg&&pos)) grid[gx,gy] = true; }
  }
}
System.Func<UnityEngine.Vector2, bool> In = q => { int gx = UnityEngine.Mathf.FloorToInt(q.x / cell) + G/2, gy = UnityEngine.Mathf.FloorToInt(q.y / cell) + G/2; return gx >= 0 && gy >= 0 && gx < G && gy < G && grid[gx,gy]; };
// Clear: the nozzle sits on the edge and the flame leaves the hull and stays out for its length.
System.Func<UnityEngine.Vector2, UnityEngine.Vector2, bool> Clear = (q, d) => {
  if (!In(q - d * 0.02f)) return false;
  for (var s = 0.02f; s <= flame; s += 0.01f) if (In(q + d * s)) return false;
  return true; };
var tex = new UnityEngine.Texture2D(G, G, UnityEngine.TextureFormat.RGB24, false);
for (var x = 0; x < G; x++) for (var y = 0; y < G; y++) tex.SetPixel(x, y, grid[x,y] ? UnityEngine.Color.white : UnityEngine.Color.black);
System.IO.File.WriteAllBytes(outDir + "/" + n + "-mask.png", tex.EncodeToPNG());
UnityEngine.Object.DestroyImmediate(tex);
float yMin = 1e9f, yMax = -1e9f;
for (var x = 0; x < G; x++) for (var y = 0; y < G; y++) if (grid[x,y]) { var yy = (y - G/2 + 0.5f) * cell; yMin = UnityEngine.Mathf.Min(yMin, yy); yMax = UnityEngine.Mathf.Max(yMax, yy); }
var mid = (yMin + yMax) / 2f;
var sb = new System.Text.StringBuilder();
sb.Append("{\"ship\":\"" + n + "\",\"mid\":" + mid.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + ",\"jets\":[");
var first = true;
foreach (UnityEngine.Transform s in t.Find("ShipBaseRig/Thruster/Rcs")) {
  var p3 = t.InverseTransformPoint(s.position); var u = t.InverseTransformDirection(s.up);
  var p = new UnityEngine.Vector2(p3.x, p3.y);
  var roll = s.name.StartsWith("Roll");
  var d = roll ? new UnityEngine.Vector2(UnityEngine.Mathf.Sign(p.x), 0f) : new UnityEngine.Vector2(-u.x, -u.y).normalized;
  var onHull = In(p);
  var edgeOk = Clear(p, d);
  var crosses = false; var outside = !In(p);
  for (var s2 = 0.02f; s2 <= flame; s2 += 0.01f) { var q = p + d * s2; if (outside && In(q)) { crosses = true; break; } if (!In(q)) outside = true; }
  // Nearest fix: a point on the edge whose flame runs clear, on the same end of the ship.
  var best = p; var bestDist = 1e9f; var found = edgeOk;
  if (!edgeOk) {
    for (var dx = -0.6f; dx <= 0.6f; dx += 0.01f) for (var dy = -0.6f; dy <= 0.6f; dy += 0.01f) {
      var q = p + new UnityEngine.Vector2(dx, dy);
      if (UnityEngine.Mathf.Sign(q.x) != UnityEngine.Mathf.Sign(p.x)) continue;
      if (UnityEngine.Mathf.Sign(q.y - mid) != UnityEngine.Mathf.Sign(p.y - mid) && !s.name.StartsWith("Roll")) continue;
      if (roll && UnityEngine.Mathf.Abs(dy) > 0.1f) continue;
      var dist = dx*dx + dy*dy; if (dist >= bestDist) continue;
      if (Clear(q, d)) { best = q; bestDist = dist; found = true; }
    }
  }
  var inv = System.Globalization.CultureInfo.InvariantCulture;
  if (!first) sb.Append(","); first = false;
  sb.Append("{\"name\":\"" + s.name + "\",\"x\":" + p.x.ToString("F3", inv) + ",\"y\":" + p.y.ToString("F3", inv) + ",\"z\":" + p3.z.ToString("F3", inv)
    + ",\"dx\":" + d.x.ToString("F3", inv) + ",\"dy\":" + d.y.ToString("F3", inv) + ",\"uz\":" + u.z.ToString("F3", inv)
    + ",\"onHull\":" + (onHull ? "true" : "false") + ",\"clear\":" + (edgeOk ? "true" : "false") + ",\"crosses\":" + (crosses ? "true" : "false")
    + ",\"found\":" + (found ? "true" : "false") + ",\"nx\":" + best.x.ToString("F3", inv) + ",\"ny\":" + best.y.ToString("F3", inv) + "}");
}
sb.Append("]}");
System.IO.File.WriteAllText(outDir + "/" + n + ".json", sb.ToString());
return "ok";
