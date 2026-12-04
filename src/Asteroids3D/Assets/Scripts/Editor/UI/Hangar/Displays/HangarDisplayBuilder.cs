using UI.Hangar.Displays.Range;
using UI.Projection;
using UI.Screens.Windows;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Hangar.Displays
{
    /// <summary>
    /// Builds the console's display rigs. Each layout is authored at a design size,
    /// top-left origin, and fitted uniformly into that glass's content rectangle.
    /// </summary>
    public static class HangarDisplayBuilder
    {
        private const string LabelFontPath = "Assets/Visuals/Ui/Fonts/Rajdhani-Medium.ttf";
        private const string TitleFontPath = "Assets/Visuals/Ui/Fonts/Orbitron-Medium.ttf";
        private const int MainDesignWidth = 737;
        private const int MainDesignHeight = 704;
        private const int WeaponDesignWidth = 786;
        private const int WeaponDesignHeight = 647;
        private const string ScanlineMaterialPath = "Assets/Visuals/Hangar/Displays/ShipScanlines.mat";
        private const string ScanlineShader = "Hangar/ShipScanlines";

        private static readonly Color Ink = new(.84f, .92f, 1f, 1f);
        private static readonly Color Label = new(.62f, .70f, .78f, 1f);
        private static readonly Color Description = new(.88f, .92f, .97f, 1f);
        private static readonly Color LeaderInk = new(.45f, .58f, .68f, 1f);
        private static readonly Color Locked = new(1f, .42f, .32f, 1f);
        private static readonly Color BlueWhite = new(.62f, .80f, 1f, 1f);
        private static readonly Color Clear = new(0f, 0f, 0f, 0f);

        public static HangarMainDisplayView BuildMain(Transform parent, Vector3 localPosition, Vector2Int resolution,
            Rect content, Object feature)
        {
            var display = Rig(parent, "MainDisplay", localPosition, resolution, feature, out var canvas);
            var view = display.gameObject.AddComponent<HangarMainDisplayView>();
            LayoutMain(Fit(canvas, resolution, content, MainDesignWidth, MainDesignHeight),
                new SerializedObject(view));
            return view;
        }

        public static HangarWeaponDisplayView BuildWeapon(Transform parent, Vector3 localPosition,
            Vector2Int resolution, Rect content, Object feature, RangeLook look)
        {
            if (!look) throw new System.InvalidOperationException("The weapon glass needs its range look.");
            var display = Rig(parent, "WeaponDisplay", localPosition, resolution, feature, out var canvas);
            var view = display.gameObject.AddComponent<HangarWeaponDisplayView>();
            var range = display.gameObject.AddComponent<HangarRangeView>();
            var layout = Fit(canvas, resolution, content, WeaponDesignWidth, WeaponDesignHeight);
            LayoutWeaponDetails(layout, new SerializedObject(view));
            LayoutRange(layout, look, new SerializedObject(range));
            return view;
        }

        private static RectTransform Fit(RectTransform canvas, Vector2Int resolution, Rect content,
            int designWidth, int designHeight)
        {
            var frameObject = new GameObject("Content", typeof(RectTransform));
            frameObject.transform.SetParent(canvas, false);
            var frame = frameObject.GetComponent<RectTransform>();
            frame.anchorMin = new Vector2(content.xMin, content.yMin);
            frame.anchorMax = new Vector2(content.xMax, content.yMax);
            frame.offsetMin = frame.offsetMax = Vector2.zero;

            var layoutObject = new GameObject("Layout", typeof(RectTransform));
            layoutObject.transform.SetParent(frame, false);
            var layout = layoutObject.GetComponent<RectTransform>();
            layout.anchorMin = layout.anchorMax = new Vector2(.5f, .5f);
            layout.pivot = new Vector2(.5f, .5f);
            layout.anchoredPosition = Vector2.zero;
            layout.sizeDelta = new Vector2(designWidth, designHeight);
            var scale = Mathf.Min(content.width * resolution.x / designWidth, content.height * resolution.y / designHeight);
            layout.localScale = new Vector3(scale, scale, scale);
            return layout;
        }

        private static HangarDisplay Rig(Transform parent, string name, Vector3 localPosition, Vector2Int resolution,
            Object feature, out RectTransform canvasRect)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPosition;

            var cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(root.transform, false);
            var camera = cameraObject.AddComponent<Camera>();

            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(root.transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            canvasRect = canvas.GetComponent<RectTransform>();
            HangarDisplay.Configure(camera, canvas, scaler, resolution);

            var imageObject = new GameObject("CanopyImage");
            imageObject.transform.SetParent(root.transform, false);
            var image = imageObject.AddComponent<CanopyImage>();
            var imageData = new SerializedObject(image);
            imageData.FindProperty("feature").objectReferenceValue = feature;
            imageData.ApplyModifiedPropertiesWithoutUndo();

            var display = root.AddComponent<HangarDisplay>();
            var data = new SerializedObject(display);
            data.FindProperty("displayCamera").objectReferenceValue = camera;
            data.FindProperty("canvas").objectReferenceValue = canvas;
            data.FindProperty("image").objectReferenceValue = image;
            data.FindProperty("resolution").vector2IntValue = resolution;
            data.ApplyModifiedPropertiesWithoutUndo();
            return display;
        }

        private static void LayoutMain(RectTransform layout, SerializedObject view)
        {
            var labels = Font(LabelFontPath);
            var titles = Font(TitleFontPath);
            var width = (float)MainDesignWidth;

            var body = Box(layout, "Body", new Rect(0f, 0f, width, MainDesignHeight));
            var bodyGroup = body.gameObject.AddComponent<CanvasGroup>();
            bodyGroup.interactable = false;
            bodyGroup.blocksRaycasts = false;

            var silhouetteRect = new Rect(232.5f, 184f, 272f, 272f);
            var silhouette = Box(body, "Silhouette", silhouetteRect).gameObject.AddComponent<RawImage>();
            silhouette.raycastTarget = false;
            silhouette.color = BlueWhite;
            silhouette.material = ScanlineMaterial();

            var bars = new Object[HangarStats.Count];
            var rows = new[] { 186f, 286f, 386f };
            var hullFactors = new[]
            {
                new Vector2(.248f, .287f), new Vector2(.219f, .507f), new Vector2(.270f, .765f)
            };
            for (var i = 0; i < HangarStats.Count; i++)
            {
                var stat = (HangarStat)i;
                var right = i >= 3;
                var y = rows[i % 3];
                var x = right ? width - 40f - 150f : 40f;
                var label = Text(body, stat.ToString(), labels, 27, right ? TextAnchor.UpperRight : TextAnchor.UpperLeft,
                    Label, new Rect(x, y, 150f, 34f));
                label.text = stat.ToString().ToUpperInvariant();
                var bar = Box(body, stat.ToString(), new Rect(x, y + 40f, 150f, 16f));
                bars[i] = Bar(bar, right);
                var from = right ? new Vector2(x - 10f, y + 48f) : new Vector2(x + 160f, y + 48f);
                var elbow = right ? new Vector2(x - 32f, y + 48f) : new Vector2(x + 182f, y + 48f);
                var factor = hullFactors[i % 3];
                var hull = new Vector2(silhouetteRect.x + factor.x * silhouetteRect.width,
                    silhouetteRect.y + factor.y * silhouetteRect.height);
                if (right) hull.x = width - hull.x;
                Leader(body, stat + "Leader", from, elbow, hull);
            }

            var keystoneBox = Box(body, "KeystoneBox", new Rect(36f, 484f, 186f, 186f));
            var keystoneShape = keystoneBox.gameObject.AddComponent<ChamferedShape>();
            keystoneShape.Chamfer = 20f;
            keystoneShape.Stroke = 4f;
            keystoneShape.color = LeaderInk;
            keystoneShape.raycastTarget = false;
            var keystoneIcon = Box(body, "KeystoneIcon", new Rect(61f, 509f, 136f, 136f)).gameObject.AddComponent<Image>();
            keystoneIcon.color = Ink;
            keystoneIcon.preserveAspect = true;
            keystoneIcon.raycastTarget = false;
            var keystoneName = Text(body, "KeystoneName", labels, 46, TextAnchor.MiddleLeft, Ink,
                new Rect(250f, 494f, 450f, 64f));
            var keystoneDescription = Text(body, "KeystoneDescription", labels, 31, TextAnchor.UpperLeft, Description,
                new Rect(250f, 566f, 451f, 120f));
            keystoneDescription.supportRichText = false;

            var heading = Box(layout, "Heading", new Rect(0f, 0f, width, MainDesignHeight));
            var headingGroup = heading.gameObject.AddComponent<CanvasGroup>();
            headingGroup.interactable = false;
            headingGroup.blocksRaycasts = false;
            var title = Text(heading, "Title", titles, 56, TextAnchor.MiddleLeft, Ink, new Rect(36f, 14f, 574f, 76f));
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 40;
            title.resizeTextMaxSize = 56;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            var description = Text(heading, "Description", labels, 30, TextAnchor.UpperLeft, Description,
                new Rect(36f, 98f, 665f, 80f));
            description.supportRichText = false;
            description.lineSpacing = 1f;

            var band = new Rect(214.5f, 290f, 308f, 60f);
            var lockBand = Box(layout, "LockBand", band);
            var backing = lockBand.gameObject.AddComponent<Image>();
            backing.color = new Color(.012f, .022f, .06f, 1f);
            backing.raycastTarget = false;
            var outline = Box(lockBand, "Outline", new Rect(0f, 0f, band.width, band.height));
            var outlineShape = outline.gameObject.AddComponent<ChamferedShape>();
            outlineShape.Chamfer = 0f;
            outlineShape.Stroke = 3f;
            outlineShape.color = Locked;
            outlineShape.raycastTarget = false;
            var lockedText = Text(lockBand, "Text", titles, 32, TextAnchor.MiddleCenter, Locked,
                new Rect(0f, 0f, band.width, band.height));
            lockedText.text = "LOCKED";
            lockBand.gameObject.SetActive(false);

            view.FindProperty("title").objectReferenceValue = title;
            view.FindProperty("description").objectReferenceValue = description;
            view.FindProperty("heading").objectReferenceValue = headingGroup;
            view.FindProperty("body").objectReferenceValue = bodyGroup;
            view.FindProperty("lockBand").objectReferenceValue = lockBand.gameObject;
            view.FindProperty("silhouette").objectReferenceValue = silhouette;
            Assign(view.FindProperty("bars"), bars);
            view.FindProperty("keystoneIcon").objectReferenceValue = keystoneIcon;
            view.FindProperty("keystoneName").objectReferenceValue = keystoneName;
            view.FindProperty("keystoneDescription").objectReferenceValue = keystoneDescription;
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void LayoutRange(RectTransform layout, RangeLook look, SerializedObject view)
        {
            var titles = Font(TitleFontPath);
            var content = Box(layout, "Demo", new Rect(0f, 0f, WeaponDesignWidth, WeaponDesignHeight));
            var group = content.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            var maskHeight = look.FloorY - look.LaneTop;
            var mask = Box(content, "LaneMask", new Rect(0f, look.LaneTop, WeaponDesignWidth, maskHeight));
            mask.gameObject.AddComponent<RectMask2D>();
            var laneInk = InkLayer(mask, "Lane", new Rect(0f, -look.LaneTop, WeaponDesignWidth, WeaponDesignHeight));

            var band = Box(content, "ReadoutBand", new Rect(0f, 475f, WeaponDesignWidth, 49f));
            var frameInk = InkLayer(band, "Frame", new Rect(0f, 0f, WeaponDesignWidth, 49f));
            var readout = Text(band, "Readout", titles, 19, TextAnchor.LowerRight, BlueWhite,
                new Rect(WeaponDesignWidth - 360f, 11f, 360f, 24f));
            var caution = Text(band, "CautionWord", titles, 20, TextAnchor.MiddleLeft, Locked,
                new Rect(look.Pad + 30f, 11f, 420f, 28f));
            readout.horizontalOverflow = caution.horizontalOverflow = HorizontalWrapMode.Overflow;

            view.FindProperty("look").objectReferenceValue = look;
            view.FindProperty("laneInk").objectReferenceValue = laneInk;
            view.FindProperty("frameInk").objectReferenceValue = frameInk;
            view.FindProperty("readoutName").objectReferenceValue = readout;
            view.FindProperty("cautionWord").objectReferenceValue = caution;
            view.FindProperty("content").objectReferenceValue = group;
            view.FindProperty("designWidth").floatValue = WeaponDesignWidth;
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        private static RangeInk InkLayer(RectTransform parent, string name, Rect rect)
        {
            var ink = Box(parent, name, rect).gameObject.AddComponent<RangeInk>();
            ink.color = Color.white;
            ink.raycastTarget = false;
            return ink;
        }

        private static void LayoutWeaponDetails(RectTransform layout, SerializedObject view)
        {
            var titles = Font(TitleFontPath);
            var primary = new Rect(30f, 536f, 354f, 91f);
            var ordnance = new Rect(402f, 536f, 354f, 91f);
            var primaryTab = ClearButton(layout, "PrimaryTab", primary);
            var ordnanceTab = ClearButton(layout, "OrdnanceTab", ordnance);

            var content = Box(layout, "Content", new Rect(0f, 0f, WeaponDesignWidth, WeaponDesignHeight));
            var group = content.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            TabLabel(content, "PrimarySlot", titles, "PRIMARY", primary);
            var primaryWeapon = TabWeapon(content, "PrimaryWeapon", titles, primary);
            var primaryIcon = WeaponIcon(content, "PrimaryIcon", new Rect(primary.x + 11f, primary.y + 14f, 62f, 62f));
            var primaryBracket = CornerBrackets(content, "PrimaryBracket", primary, 20f, 3f, BlueWhite);
            TabLabel(content, "OrdnanceSlot", titles, "ORDNANCE", ordnance);
            var ordnanceWeapon = TabWeapon(content, "OrdnanceWeapon", titles, ordnance);
            var ordnanceIcon = WeaponIcon(content, "OrdnanceIcon", new Rect(ordnance.x + 11f, ordnance.y + 14f, 62f, 62f));
            var ordnanceBracket = CornerBrackets(content, "OrdnanceBracket", ordnance, 20f, 3f, BlueWhite);

            var icon = WeaponIcon(content, "Icon", new Rect(91f, 18f, 123f, 123f));
            var title = Text(content, "Title", titles, 52, TextAnchor.MiddleLeft, Ink, new Rect(235f, 45f, 515f, 62f));
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 40;
            title.resizeTextMaxSize = 52;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            var description = Text(content, "Description", titles, 30, TextAnchor.UpperLeft, Description,
                new Rect(30f, 157f, 726f, 118f));
            description.lineSpacing = 1f;
            description.resizeTextForBestFit = true;
            description.resizeTextMinSize = 28;
            description.resizeTextMaxSize = 30;
            description.supportRichText = false;

            Line(content, "HeadingRule", new Vector2(30f, 139f), new Vector2(756f, 139f), 1.4f, LeaderInk);
            Line(content, "FooterRule", new Vector2(30f, 524f), new Vector2(756f, 524f), 1.4f, LeaderInk);
            Line(content, "TabRule", new Vector2(393f, 540f), new Vector2(393f, 622f), 1.4f, LeaderInk);

            view.FindProperty("primaryTab").objectReferenceValue = primaryTab;
            view.FindProperty("ordnanceTab").objectReferenceValue = ordnanceTab;
            view.FindProperty("primaryTabWeapon").objectReferenceValue = primaryWeapon;
            view.FindProperty("ordnanceTabWeapon").objectReferenceValue = ordnanceWeapon;
            view.FindProperty("primaryTabIcon").objectReferenceValue = primaryIcon;
            view.FindProperty("ordnanceTabIcon").objectReferenceValue = ordnanceIcon;
            view.FindProperty("primaryBracket").objectReferenceValue = primaryBracket;
            view.FindProperty("ordnanceBracket").objectReferenceValue = ordnanceBracket;
            view.FindProperty("icon").objectReferenceValue = icon;
            view.FindProperty("title").objectReferenceValue = title;
            view.FindProperty("description").objectReferenceValue = description;
            view.FindProperty("content").objectReferenceValue = group;
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Image WeaponIcon(RectTransform parent, string name, Rect rect)
        {
            var icon = Box(parent, name, rect).gameObject.AddComponent<Image>();
            icon.color = Ink;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = false;
            return icon;
        }

        private static void TabLabel(RectTransform parent, string name, Font font, string value, Rect tab)
        {
            Text(parent, name, font, 22, TextAnchor.MiddleLeft, BlueWhite,
                new Rect(tab.x + 88f, tab.y + 8f, 250f, 29f)).text = value;
        }

        private static Text TabWeapon(RectTransform parent, string name, Font font, Rect tab)
        {
            var text = Text(parent, name, font, 28, TextAnchor.MiddleLeft, Ink,
                new Rect(tab.x + 85f, tab.y + 39f, 259f, 36f));
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 18;
            text.resizeTextMaxSize = 28;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static Button ClearButton(RectTransform parent, string name, Rect rect)
        {
            var box = Box(parent, name, rect).gameObject;
            var face = box.AddComponent<Image>();
            face.color = Clear;
            face.raycastTarget = true;
            var button = box.AddComponent<Button>();
            button.targetGraphic = face;
            button.transition = Selectable.Transition.None;
            return button;
        }

        private static HangarStatBar Bar(RectTransform bar, bool right)
        {
            const float cellWidth = 25f;
            const float cellHeight = 16f;
            const float pitch = 31f;
            const float width = 150f;
            var segments = new Object[HangarStats.Ranks];
            for (var c = 0; c < segments.Length; c++)
            {
                var cellX = right ? width - cellWidth - c * pitch : c * pitch;
                var cell = Box(bar, "Cell", new Rect(cellX, 0f, cellWidth, cellHeight)).gameObject.AddComponent<Image>();
                cell.color = HangarStatBar.Unlit;
                cell.raycastTarget = false;
                segments[c] = cell;
            }

            var component = bar.gameObject.AddComponent<HangarStatBar>();
            var data = new SerializedObject(component);
            Assign(data.FindProperty("segments"), segments);
            data.ApplyModifiedPropertiesWithoutUndo();
            return component;
        }

        private static GameObject CornerBrackets(RectTransform parent, string name, Rect rect, float arm,
            float thickness, Color color)
        {
            var root = Box(parent, name, rect);
            foreach (var (cx, cy) in new[] { (0f, 0f), (1f, 0f), (0f, 1f), (1f, 1f) })
            {
                var x = cx * (rect.width - thickness);
                var y = cy * (rect.height - thickness);
                foreach (var armRect in new[]
                         {
                             new Rect(cx * (rect.width - arm), y, arm, thickness),
                             new Rect(x, cy * (rect.height - arm), thickness, arm)
                         })
                {
                    var image = Box(root, "Arm", armRect).gameObject.AddComponent<Image>();
                    image.color = color;
                    image.raycastTarget = false;
                }
            }
            root.gameObject.SetActive(false);
            return root.gameObject;
        }

        private static void Leader(RectTransform parent, string name, Vector2 from, Vector2 elbow, Vector2 hull)
        {
            Line(parent, name, from, elbow, 2f, LeaderInk);
            Line(parent, name, elbow, hull, 2f, LeaderInk);
            var dot = Box(parent, name, new Rect(hull.x - 3f, hull.y - 3f, 6f, 6f)).gameObject.AddComponent<Image>();
            dot.color = LeaderInk;
            dot.raycastTarget = false;
        }

        private static void Line(RectTransform parent, string name, Vector2 from, Vector2 to, float thickness, Color color)
        {
            var delta = to - from;
            var length = delta.magnitude;
            var line = Box(parent, name, new Rect(from.x, from.y - thickness * .5f, length, thickness));
            line.pivot = new Vector2(0f, .5f);
            line.anchoredPosition = new Vector2(from.x, -from.y);
            line.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            var image = line.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        private static Text Text(RectTransform parent, string name, Font font, int size, TextAnchor alignment, Color color, Rect rect)
        {
            var text = Box(parent, name, rect).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static RectTransform Box(RectTransform parent, string name, Rect rect)
        {
            var box = new GameObject(name, typeof(RectTransform));
            box.transform.SetParent(parent, false);
            var transform = box.GetComponent<RectTransform>();
            transform.anchorMin = transform.anchorMax = new Vector2(0f, 1f);
            transform.pivot = new Vector2(0f, 1f);
            transform.anchoredPosition = new Vector2(rect.x, -rect.y);
            transform.sizeDelta = rect.size;
            return transform;
        }

        private static Font Font(string path)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(path);
            if (!font) throw new System.InvalidOperationException($"Hangar displays need the font at {path}.");
            return font;
        }

        private static Material ScanlineMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(ScanlineMaterialPath);
            if (material) return material;
            var shader = Shader.Find(ScanlineShader);
            if (!shader)
                throw new System.InvalidOperationException($"Hangar displays need the shader {ScanlineShader}.");
            material = new Material(shader) { name = "ShipScanlines" };
            AssetDatabase.CreateAsset(material, ScanlineMaterialPath);
            return material;
        }

        private static void Assign(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
