var log = "";
{ var path = "Assets/Prefabs/Ships/Bulwark.prefab"; var root = UnityEditor.PrefabUtility.LoadPrefabContents(path); try { var t = root.transform; var rcs = t.Find("ShipBaseRig/Thruster/Rcs");
  { var s = rcs.Find("BowLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.977000f, 0.622000f, z)); }
  { var s = rcs.Find("BowRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.977000f, 0.622000f, z)); }
  { var s = rcs.Find("SternLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.715000f, -0.515000f, z)); }
  { var s = rcs.Find("SternRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.715000f, -0.515000f, z)); }
  { var s = rcs.Find("BowForwardLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.675000f, 1.196000f, z)); }
  { var s = rcs.Find("BowForwardRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.675000f, 1.196000f, z)); }
  { var s = rcs.Find("RollLeftTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.902000f, 0.392000f, z)); }
  { var s = rcs.Find("RollLeftBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.796000f, -0.171000f, z)); }
  { var s = rcs.Find("RollRightTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.902000f, 0.392000f, z)); }
  { var s = rcs.Find("RollRightBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.796000f, -0.171000f, z)); }
  UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path); log += "Bulwark:10 "; } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); } }
{ var path = "Assets/Prefabs/Ships/BulwarkElite.prefab"; var root = UnityEditor.PrefabUtility.LoadPrefabContents(path); try { var t = root.transform; var rcs = t.Find("ShipBaseRig/Thruster/Rcs");
  { var s = rcs.Find("BowLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-1.251000f, 0.971000f, z)); }
  { var s = rcs.Find("BowRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(1.251000f, 0.971000f, z)); }
  { var s = rcs.Find("BowForwardLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-1.090000f, 1.343000f, z)); }
  { var s = rcs.Find("BowForwardRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(1.100000f, 1.343000f, z)); }
  { var s = rcs.Find("RollLeftTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-1.331000f, 0.725000f, z)); }
  { var s = rcs.Find("RollLeftBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-1.147000f, -0.030000f, z)); }
  { var s = rcs.Find("RollRightTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(1.331000f, 0.725000f, z)); }
  { var s = rcs.Find("RollRightBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(1.147000f, -0.030000f, z)); }
  UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path); log += "BulwarkElite:8 "; } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); } }
{ var path = "Assets/Prefabs/Ships/BulwarkMinion.prefab"; var root = UnityEditor.PrefabUtility.LoadPrefabContents(path); try { var t = root.transform; var rcs = t.Find("ShipBaseRig/Thruster/Rcs");
  { var s = rcs.Find("BowLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.643000f, 0.852000f, z)); }
  { var s = rcs.Find("BowRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.643000f, 0.852000f, z)); }
  { var s = rcs.Find("SternLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.699000f, -0.062000f, z)); }
  { var s = rcs.Find("SternRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.699000f, -0.062000f, z)); }
  { var s = rcs.Find("RollLeftTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.650000f, 0.683000f, z)); }
  { var s = rcs.Find("RollLeftBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.610000f, 0.218000f, z)); }
  { var s = rcs.Find("RollRightTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.650000f, 0.683000f, z)); }
  { var s = rcs.Find("RollRightBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.610000f, 0.218000f, z)); }
  UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path); log += "BulwarkMinion:8 "; } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); } }
{ var path = "Assets/Prefabs/Ships/BulwarkRival.prefab"; var root = UnityEditor.PrefabUtility.LoadPrefabContents(path); try { var t = root.transform; var rcs = t.Find("ShipBaseRig/Thruster/Rcs");
  { var s = rcs.Find("SternLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.561000f, -0.575000f, z)); }
  { var s = rcs.Find("SternRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.561000f, -0.575000f, z)); }
  { var s = rcs.Find("BowForwardLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.527000f, 1.375000f, z)); }
  { var s = rcs.Find("BowForwardRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.527000f, 1.375000f, z)); }
  { var s = rcs.Find("RollLeftTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.891000f, 0.353000f, z)); }
  { var s = rcs.Find("RollLeftBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.799000f, -0.172000f, z)); }
  { var s = rcs.Find("RollRightTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.891000f, 0.353000f, z)); }
  { var s = rcs.Find("RollRightBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.799000f, -0.172000f, z)); }
  UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path); log += "BulwarkRival:8 "; } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); } }
{ var path = "Assets/Prefabs/Ships/Crimson.prefab"; var root = UnityEditor.PrefabUtility.LoadPrefabContents(path); try { var t = root.transform; var rcs = t.Find("ShipBaseRig/Thruster/Rcs");
  { var s = rcs.Find("SternLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.355000f, -0.788000f, z)); }
  { var s = rcs.Find("SternRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.355000f, -0.788000f, z)); }
  { var s = rcs.Find("BowForwardLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.267000f, 0.350000f, z)); }
  { var s = rcs.Find("BowForwardRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.267000f, 0.350000f, z)); }
  { var s = rcs.Find("RollLeftTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.729000f, 0.187000f, z)); }
  { var s = rcs.Find("RollLeftBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.625000f, -0.413000f, z)); }
  { var s = rcs.Find("RollRightTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.729000f, 0.187000f, z)); }
  { var s = rcs.Find("RollRightBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.625000f, -0.413000f, z)); }
  UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path); log += "Crimson:8 "; } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); } }
{ var path = "Assets/Prefabs/Ships/Nightshade.prefab"; var root = UnityEditor.PrefabUtility.LoadPrefabContents(path); try { var t = root.transform; var rcs = t.Find("ShipBaseRig/Thruster/Rcs");
  { var s = rcs.Find("BowLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.525000f, 0.324000f, z)); }
  { var s = rcs.Find("BowRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.525000f, 0.324000f, z)); }
  { var s = rcs.Find("RollLeftBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.617000f, -0.233000f, z)); }
  { var s = rcs.Find("RollRightBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.617000f, -0.233000f, z)); }
  UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path); log += "Nightshade:4 "; } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); } }
{ var path = "Assets/Prefabs/Ships/NightshadeElite.prefab"; var root = UnityEditor.PrefabUtility.LoadPrefabContents(path); try { var t = root.transform; var rcs = t.Find("ShipBaseRig/Thruster/Rcs");
  { var s = rcs.Find("BowLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.984000f, 0.249000f, z)); }
  { var s = rcs.Find("BowRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.984000f, 0.249000f, z)); }
  { var s = rcs.Find("SternLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.976000f, -0.608000f, z)); }
  { var s = rcs.Find("SternRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.976000f, -0.608000f, z)); }
  { var s = rcs.Find("BowForwardLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.696000f, 0.717000f, z)); }
  { var s = rcs.Find("BowForwardRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.696000f, 0.717000f, z)); }
  { var s = rcs.Find("RollLeftTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-1.022000f, 0.086000f, z)); }
  { var s = rcs.Find("RollLeftBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-1.023000f, -0.435000f, z)); }
  { var s = rcs.Find("RollRightTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(1.022000f, 0.086000f, z)); }
  { var s = rcs.Find("RollRightBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(1.023000f, -0.435000f, z)); }
  UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path); log += "NightshadeElite:10 "; } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); } }
{ var path = "Assets/Prefabs/Ships/NightshadeMinion.prefab"; var root = UnityEditor.PrefabUtility.LoadPrefabContents(path); try { var t = root.transform; var rcs = t.Find("ShipBaseRig/Thruster/Rcs");
  { var s = rcs.Find("BowRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.550000f, 0.337000f, z)); }
  { var s = rcs.Find("RollLeftTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.567000f, 0.268000f, z)); }
  { var s = rcs.Find("RollLeftBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.587000f, -0.031000f, z)); }
  { var s = rcs.Find("RollRightTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.567000f, 0.268000f, z)); }
  { var s = rcs.Find("RollRightBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.587000f, -0.031000f, z)); }
  UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path); log += "NightshadeMinion:5 "; } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); } }
{ var path = "Assets/Prefabs/Ships/NightshadeRival.prefab"; var root = UnityEditor.PrefabUtility.LoadPrefabContents(path); try { var t = root.transform; var rcs = t.Find("ShipBaseRig/Thruster/Rcs");
  { var s = rcs.Find("BowLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.521000f, 0.321000f, z)); }
  { var s = rcs.Find("BowRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.521000f, 0.321000f, z)); }
  { var s = rcs.Find("RollLeftBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.603000f, -0.186000f, z)); }
  { var s = rcs.Find("RollRightBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.603000f, -0.186000f, z)); }
  UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path); log += "NightshadeRival:4 "; } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); } }
{ var path = "Assets/Prefabs/Ships/Valis.prefab"; var root = UnityEditor.PrefabUtility.LoadPrefabContents(path); try { var t = root.transform; var rcs = t.Find("ShipBaseRig/Thruster/Rcs");
  { var s = rcs.Find("BowLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.556000f, 0.349000f, z)); }
  { var s = rcs.Find("BowRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.556000f, 0.349000f, z)); }
  { var s = rcs.Find("SternLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-1.082000f, -0.445000f, z)); }
  { var s = rcs.Find("SternRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(1.082000f, -0.445000f, z)); }
  { var s = rcs.Find("RollLeftTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.855000f, 0.221000f, z)); }
  { var s = rcs.Find("RollRightTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.855000f, 0.221000f, z)); }
  UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path); log += "Valis:6 "; } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); } }
{ var path = "Assets/Prefabs/Ships/ValisElite.prefab"; var root = UnityEditor.PrefabUtility.LoadPrefabContents(path); try { var t = root.transform; var rcs = t.Find("ShipBaseRig/Thruster/Rcs");
  { var s = rcs.Find("BowLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.940000f, 0.338000f, z)); }
  { var s = rcs.Find("BowRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.930000f, 0.348000f, z)); }
  { var s = rcs.Find("SternLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-1.331000f, -0.725000f, z)); }
  { var s = rcs.Find("SternRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(1.331000f, -0.725000f, z)); }
  { var s = rcs.Find("BowForwardLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.298000f, 0.334000f, z)); }
  { var s = rcs.Find("BowForwardRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.298000f, 0.334000f, z)); }
  UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path); log += "ValisElite:6 "; } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); } }
{ var path = "Assets/Prefabs/Ships/ValisMinion.prefab"; var root = UnityEditor.PrefabUtility.LoadPrefabContents(path); try { var t = root.transform; var rcs = t.Find("ShipBaseRig/Thruster/Rcs");
  { var s = rcs.Find("RollLeftTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.334000f, 0.131000f, z)); }
  { var s = rcs.Find("RollLeftBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.444000f, -0.245000f, z)); }
  { var s = rcs.Find("RollRightTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.334000f, 0.131000f, z)); }
  { var s = rcs.Find("RollRightBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.444000f, -0.245000f, z)); }
  UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path); log += "ValisMinion:4 "; } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); } }
{ var path = "Assets/Prefabs/Ships/ValisRival.prefab"; var root = UnityEditor.PrefabUtility.LoadPrefabContents(path); try { var t = root.transform; var rcs = t.Find("ShipBaseRig/Thruster/Rcs");
  { var s = rcs.Find("BowLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.308000f, 0.470000f, z)); }
  { var s = rcs.Find("BowRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.308000f, 0.470000f, z)); }
  { var s = rcs.Find("SternLeft"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.943000f, -0.146000f, z)); }
  { var s = rcs.Find("SternRight"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.943000f, -0.146000f, z)); }
  { var s = rcs.Find("RollLeftTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.653000f, 0.306000f, z)); }
  { var s = rcs.Find("RollLeftBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.283000f, -0.273000f, z)); }
  { var s = rcs.Find("RollRightTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.653000f, 0.306000f, z)); }
  { var s = rcs.Find("RollRightBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.283000f, -0.273000f, z)); }
  UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path); log += "ValisRival:8 "; } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); } }
{ var path = "Assets/Prefabs/Ships/Vanguard.prefab"; var root = UnityEditor.PrefabUtility.LoadPrefabContents(path); try { var t = root.transform; var rcs = t.Find("ShipBaseRig/Thruster/Rcs");
  { var s = rcs.Find("RollLeftTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.384000f, 0.221000f, z)); }
  { var s = rcs.Find("RollLeftBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(-0.534000f, -0.293000f, z)); }
  { var s = rcs.Find("RollRightTop"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.384000f, 0.221000f, z)); }
  { var s = rcs.Find("RollRightBottom"); var z = t.InverseTransformPoint(s.position).z; s.position = t.TransformPoint(new UnityEngine.Vector3(0.534000f, -0.293000f, z)); }
  UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path); log += "Vanguard:4 "; } finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); } }
return log;
