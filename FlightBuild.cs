using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ships;
using Ships.Loadout;
using Ships.Presentation;
using Ships.Visuals.Breakup;
using UnityEditor;
using UnityEngine;

public static class FlightBuild
{
    const string Dir = "Assets/Visuals/Ships/Apsis/";
    const string Prefab = "Assets/Prefabs/Ships/Apsis.prefab";
    const string Contour = "Assets/Visuals/Contours/Actor Contour.mat";
    const string Palette = "apsis";
    const float TotalLength = 4.25f, SourceLength = 4.0918f, RootScale = 1.35f;
    static float ShipLength;
    const string BreakupJson = "../../art/ships/apsis/breakup.json";

    [Serializable] class Piece { public string id; public float[] offset; public float[] spin; public float lifetime; public float delay; }
    [Serializable] class Breakup { public float lifetime, fade_duration, soot, burst_seconds, burst_fraction, drift_start, drift_fraction; public Piece[] pieces; }

    public static string Run(string length)
    {
        ShipLength = float.Parse(length, System.Globalization.CultureInfo.InvariantCulture);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Flatten();
        var hull = Import(Dir + "Apsis.fbx");
        BuildChassis(hull, AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "Breakup/ApsisBreakup.prefab"));
        Twin();
        AssetDatabase.SaveAssets();
        return "built";
    }

    static void Flatten()
    {
        var folder = Dir + "Materials/" + Palette + "/";
        if (!AssetDatabase.LoadAssetAtPath<Material>(folder + "Apsis Sphere.mat"))
        {
            AssetDatabase.CopyAsset(folder + "Apsis Charcoal.mat", folder + "Apsis Sphere.mat");
            AssetDatabase.LoadAssetAtPath<Material>(folder + "Apsis Sphere.mat").SetColor("_PaperColor", new Color(.07f, .075f, .13f));
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { folder.TrimEnd('/') }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            foreach (var map in new[] { "_PaintInkMap", "_PaintLightMap", "_PaintShadowMap" }) m.SetTexture(map, null);
            foreach (var strength in new[] { "_PaintInkStrength", "_PaintLightStrength", "_PaintShadowStrength" }) m.SetFloat(strength, 0f);
            m.SetTexture("_EmissionMap", null);
            EditorUtility.SetDirty(m);
        }
    }

    static GameObject Import(string path)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        foreach (var id in importer.GetExternalObjectMap().Keys.ToArray()) importer.RemoveRemap(id);
        importer.globalScale = 1f;
        importer.useFileScale = false;
        importer.weldVertices = false;
        importer.isReadable = true;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.importNormals = ModelImporterNormals.Import;
        importer.SaveAndReimport();
        var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (path == Dir + "Apsis.fbx")
        {
            var size = root.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Hull").Select(f => f.sharedMesh.bounds.size).First();
            unit = ShipLength / RootScale * (SourceLength / TotalLength) / size.y;
        }
        importer.globalScale = unit;
        foreach (var name in root.GetComponentsInChildren<MeshRenderer>().Where(r => r.name != "Collider").SelectMany(r => r.sharedMaterials).Where(m => m).Select(m => m.name).Distinct())
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(name == "Contour" ? Contour : $"{Dir}Materials/{Palette}/{name}.mat");
            if (!material) throw new Exception("no material " + name);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
        }
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }
    static float unit;

    static readonly Quaternion Turn = Quaternion.Euler(0, 180, 0);

    static GameObject BuildDebris(GameObject model)
    {
        var spec = Newtonsoft.Json.JsonConvert.DeserializeObject<Breakup>(File.ReadAllText(BreakupJson));
        var root = new GameObject("ApsisBreakup");
        var clip = new AnimationClip { legacy = true, name = "Apsis burst", wrapMode = WrapMode.ClampForever };
        var renderers = new List<(Renderer r, float life)>();
        foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
        {
            var piece = spec.pieces.SingleOrDefault(p => p.id.Replace(' ', '_') == filter.name.Replace(' ', '_'));
            if (piece == null) throw new Exception("no breakup entry for " + filter.name);
            var pivot = new GameObject(piece.id).transform;
            pivot.SetParent(root.transform, false);
            // The debris root takes the hull's own pose, so pieces stay in mesh space.
            var centre = filter.sharedMesh.bounds.center;
            pivot.localPosition = centre;
            var surface = new GameObject("Surface") { layer = LayerMask.NameToLayer("Default") };
            surface.transform.SetParent(pivot, false);
            surface.transform.localPosition = -centre;
            surface.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = filter.GetComponent<MeshRenderer>().sharedMaterials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderers.Add((renderer, piece.lifetime));
            // Offsets are authored nose +Y, right +X, up +Z; mesh space has X flipped.
            var offset = new Vector3(-piece.offset[0], piece.offset[1], piece.offset[2]) / RootScale;
            var spin = new Vector3(piece.spin[0], -piece.spin[1], -piece.spin[2]);
            Animate(clip, piece.id, spec, centre, offset, spin);
        }
        AssetDatabase.DeleteAsset(Dir + "Breakup/Apsis burst.anim");
        AssetDatabase.CreateAsset(clip, Dir + "Breakup/Apsis burst.anim");
        var motion = root.AddComponent<Animation>();
        motion.playAutomatically = false;
        motion.clip = clip;
        motion.AddClip(clip, clip.name);
        root.SetActive(false);
        var debris = root.AddComponent<ShipBreakupDebris>();
        root.SetActive(true);
        var so = new SerializedObject(debris);
        var list = so.FindProperty("pieces");
        list.arraySize = renderers.Count;
        for (var i = 0; i < renderers.Count; i++)
        {
            list.GetArrayElementAtIndex(i).FindPropertyRelative("renderer").objectReferenceValue = renderers[i].r;
            list.GetArrayElementAtIndex(i).FindPropertyRelative("lifetime").floatValue = renderers[i].life;
        }
        so.FindProperty("motion").objectReferenceValue = motion;
        so.FindProperty("lifetime").floatValue = spec.lifetime;
        so.FindProperty("fadeDuration").floatValue = spec.fade_duration;
        so.FindProperty("soot").floatValue = spec.soot;
        so.FindProperty("paintQueue").intValue = 3100;
        so.ApplyModifiedPropertiesWithoutUndo();
        var saved = PrefabUtility.SaveAsPrefabAsset(root, Dir + "Breakup/ApsisBreakup.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        return saved;
    }

    static void Animate(AnimationClip clip, string path, Breakup s, Vector3 from, Vector3 offset, Vector3 spin)
    {
        var times = new[] { 0f, s.burst_seconds, s.drift_start, s.lifetime };
        var share = new[] { 0f, s.burst_fraction, s.drift_fraction, 1f };
        var position = Enumerable.Range(0, 3).Select(a => new AnimationCurve(times.Select((t, i) => new Keyframe(t, from[a] + offset[a] * share[i])).ToArray())).ToArray();
        var turns = share.Select(f => Quaternion.Euler(spin * f)).ToArray();
        var rotation = Enumerable.Range(0, 4).Select(a => new AnimationCurve(times.Select((t, i) => new Keyframe(t, turns[i][a])).ToArray())).ToArray();
        for (var k = 0; k < 4; k++)
        {
            foreach (var c in position) c.SmoothTangents(k, 0);
            foreach (var c in rotation) c.SmoothTangents(k, 0);
        }
        for (var a = 0; a < 3; a++) clip.SetCurve(path, typeof(Transform), "localPosition." + "xyz"[a], position[a]);
        for (var a = 0; a < 4; a++) clip.SetCurve(path, typeof(Transform), "localRotation." + "xyzw"[a], rotation[a]);
        clip.EnsureQuaternionContinuity();
    }

    static Ship BuildChassis(GameObject model, GameObject debris)
    {
        var meshes = model.GetComponentsInChildren<MeshFilter>(true).ToDictionary(f => f.name);
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        var root = (GameObject)PrefabUtility.InstantiatePrefab(existing ? existing : AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ships/ShipBase.prefab"));
        root.name = "Apsis";
        root.transform.localScale = Vector3.one * RootScale;
        var slot = root.transform.Find("ShipBaseRig/Hull");
        var surfaces = new List<Renderer>();
        Transform hull = slot.Find("Hull");
        if (!hull)
        {
            hull = new GameObject("Hull").transform;
            hull.SetParent(slot, false);
        }
        foreach (var role in new[] { "Hull", "Canopy", "Cores" })
        {
            var t = role == "Hull" ? hull : hull.Find(role);
            if (!t) { t = new GameObject(role).transform; t.SetParent(hull, false); }
            if (role == "Hull") t.localRotation = Turn;
            t.gameObject.layer = LayerMask.NameToLayer("Ship");
            var filter = t.GetComponent<MeshFilter>(); if (!filter) filter = t.gameObject.AddComponent<MeshFilter>();
            var renderer = t.GetComponent<MeshRenderer>(); if (!renderer) renderer = t.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh = meshes[role].sharedMesh;
            renderer.sharedMaterials = meshes[role].GetComponent<MeshRenderer>().sharedMaterials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            surfaces.Add(renderer);
        }
        var group = hull.GetComponent<UnityEngine.Rendering.SortingGroup>();
        if (!group) group = hull.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
        var donor = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ships/Nightshade.prefab").GetComponentInChildren<UnityEngine.Rendering.SortingGroup>(true);
        group.sortingLayerID = donor.sortingLayerID;
        group.sortingOrder = donor.sortingOrder;

        var collider = root.transform.Find("Mesh");
        collider.localRotation = Turn;
        collider.GetComponent<MeshCollider>().sharedMesh = meshes["Collider"].sharedMesh;

        var vertices = meshes["Hull"].sharedMesh.vertices;
        void Socket(string path, float x, float y, float? z = null)
        {
            var height = z ?? SurfaceHeight(vertices, x, y);
            root.transform.Find(path).position = root.transform.TransformPoint(new Vector3(x, y, -height) * SourceScale(vertices));
        }
        Socket("Hardpoints/Centre", 0f, 1.77f, -.41f);
        foreach (var (side, sign) in new[] { ("Left", -1f), ("Right", 1f) })
        {
            Socket("Hardpoints/" + side, sign * .275f, 1.505f, -.43f);
            Socket("ShipBaseRig/Thruster/Rcs/Bow" + side, sign * 1.42f, 1.15f);
            Socket("ShipBaseRig/Thruster/Rcs/Stern" + side, sign * .54f, -2.3f);
            Socket("ShipBaseRig/Thruster/Rcs/BowForward" + side, sign * 1.13f, 1.52f);
            Socket("ShipBaseRig/Thruster/Rcs/Roll" + side + "Top", sign * 2.02f, .1f);
            Socket("ShipBaseRig/Thruster/Rcs/Roll" + side + "Bottom", sign * 1.78f, -.9f);
        }
        Socket("ShipBaseRig/Thruster/EngineExhaust", 0f, -1.6309f, .3074f);
        root.transform.Find("ShipBaseRig/MinimapMarker").localScale = Vector3.one * 4.5f;

        var body = root.GetComponent<Rigidbody>();
        body.mass = 800f;
        body.automaticInertiaTensor = false;
        body.inertiaTensor = new Vector3(315f, 211f, 360f);
        body.inertiaTensorRotation = Quaternion.identity;

        var rig = root.transform.Find("ShipBaseRig");
        var view = new SerializedObject(rig.GetComponent<ShipVisualRig>());
        var list = view.FindProperty("silhouette");
        list.arraySize = surfaces.Count;
        for (var i = 0; i < surfaces.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = surfaces[i];
        view.ApplyModifiedPropertiesWithoutUndo();
        var burst = new SerializedObject(rig.GetComponent<ShipBreakupVisual>());
        burst.FindProperty("hull").objectReferenceValue = hull;
        burst.FindProperty("debrisPrefab").objectReferenceValue = debris.GetComponent<ShipBreakupDebris>();
        burst.ApplyModifiedPropertiesWithoutUndo();

        var saved = PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        UnityEngine.Object.DestroyImmediate(root);
        return saved.GetComponent<Ship>();
    }

    // The repel twin is the same ship with its own keystone and text.
    static void Twin()
    {
        const string twin = "Assets/Prefabs/Ships/ApsisPush.prefab";
        var old = new SerializedObject(AssetDatabase.LoadAssetAtPath<Ship>(twin));
        var kit = old.FindProperty("keystone").objectReferenceValue;
        var text = old.FindProperty("hangarKeystoneDescription").stringValue;
        File.Copy(Prefab, twin, true);
        AssetDatabase.ImportAsset(twin, ImportAssetOptions.ForceUpdate);
        var root = PrefabUtility.LoadPrefabContents(twin);
        root.name = "ApsisPush";
        var so = new SerializedObject(root.GetComponent<Ship>());
        so.FindProperty("keystone").objectReferenceValue = kit;
        so.FindProperty("hangarKeystoneDescription").stringValue = text;
        so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(root, twin);
        PrefabUtility.UnloadPrefabContents(root);
    }

    static float SourceScale(Vector3[] vertices) => (vertices.Max(v => v.y) - vertices.Min(v => v.y)) / SourceLength;

    static float SurfaceHeight(Vector3[] vertices, float x, float y)
    {
        var k = SourceScale(vertices);
        return vertices.OrderBy(v => (new Vector2(-v.x, v.y) / k - new Vector2(x, y)).sqrMagnitude).Take(24).Average(v => v.z) / k;
    }

    static void Catalog(Ship ship)
    {
        var catalog = new SerializedObject(AssetDatabase.LoadAssetAtPath<ItemCatalog>(ItemCatalog.AssetPath));
        var list = catalog.FindProperty("chassis");
        for (var i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == ship) return;
        list.arraySize++;
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = ship;
        catalog.ApplyModifiedPropertiesWithoutUndo();
    }
}
