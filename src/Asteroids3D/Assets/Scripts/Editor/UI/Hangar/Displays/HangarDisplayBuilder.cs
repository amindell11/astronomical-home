using UI.Hangar.Displays.Range;
using UI.Projection;
using UI.Screens.Windows;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Hangar.Displays
{
    /// <summary>
    /// Builds the console's display rigs. Both glasses share one 737×704 design layout, top-left
    /// origin, fitted uniformly into the glass: a name row, a description, an inset panel and a lit
    /// footer block, each at the same height on both screens.
    /// </summary>
    public static class HangarDisplayBuilder
    {
        private const string LabelFontPath = "Assets/Visuals/Ui/Fonts/Rajdhani-Medium.ttf";
        private const string TitleFontPath = "Assets/Visuals/Ui/Fonts/Orbitron-Medium.ttf";
        private const int DesignWidth = 737;
        private const int DesignHeight = 704;
        private const string ScanlineMaterialPath = "Assets/Visuals/Hangar/Displays/ShipScanlines.mat";
        private const string ScanlineShader = "Hangar/ShipScanlines";

        private static readonly Rect Panel = new(40f, 184f, 657f, 300f);
        private static readonly Color Clear = new(0f, 0f, 0f, 0f);

        public static HangarMainDisplayView BuildMain(Transform parent, Vector3 localPosition, Vector2Int resolution,
            Rect content, Object feature)
        {
            var display = Rig(parent, "MainDisplay", localPosition, resolution, feature, out var canvas);
            var view = display.gameObject.AddComponent<HangarMainDisplayView>();
            LayoutMain(Fit(canvas, resolution, content), new SerializedObject(view));
            return view;
        }

        public static HangarWeaponDisplayView BuildWeapon(Transform parent, Vector3 localPosition,
            Vector2Int resolution, Rect content, Object feature, RangeLook look)
        {
            if (!look) throw new System.InvalidOperationException("The weapon glass needs its range look.");
            var display = Rig(parent, "WeaponDisplay", localPosition, resolution, feature, out var canvas);
            var view = display.gameObject.AddComponent<HangarWeaponDisplayView>();
            var range = display.gameObject.AddComponent<HangarRangeView>();
            var layout = Fit(canvas, resolution, content);
            LayoutWeaponDetails(layout, new SerializedObject(view));
            LayoutRange(layout, look, new SerializedObject(range));
            return view;
        }

        private static RectTransform Fit(RectTransform canvas, Vector2Int resolution, Rect content)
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
            layout.sizeDelta = new Vector2(DesignWidth, DesignHeight);
            var scale = Mathf.Min(content.width * resolution.x / DesignWidth, content.height * resolution.y / DesignHeight);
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
            const float width = DesignWidth;

            var body = Box(layout, "Body", new Rect(0f, 0f, width, DesignHeight));
            var bodyGroup = body.gameObject.AddComponent<CanvasGroup>();
            bodyGroup.interactable = false;
            bodyGroup.blocksRaycasts = false;
            InsetPanel(body);

            var silhouetteRect = new Rect(width * .5f - 100f, 236f, 200f, 200f);
            var silhouette = Box(body, "Silhouette", silhouetteRect).gameObject.AddComponent<RawImage>();
            silhouette.raycastTarget = false;
            silhouette.color = HangarPalette.Accent;
            silhouette.material = ScanlineMaterial();

            const float cellsWidth = 174f;
            var bars = new Object[HangarStats.Count];
            var rows = new[] { 236f, 322f, 408f };
            var hullFactors = new[]
            {
                new Vector2(.248f, .287f), new Vector2(.219f, .507f), new Vector2(.270f, .765f)
            };
            for (var i = 0; i < HangarStats.Count; i++)
            {
                var stat = (HangarStat)i;
                var right = i >= 3;
                var top = rows[i % 3];
                var x = right ? width - 64f - cellsWidth : 64f;
                var label = Text(body, stat.ToString(), labels, 17, right ? TextAnchor.UpperRight : TextAnchor.UpperLeft,
                    HangarPalette.Label, new Rect(x, top, cellsWidth, 22f));
                label.text = stat.ToString().ToUpperInvariant();
                var bar = Box(body, stat.ToString(), new Rect(x, top + 26f, cellsWidth, 10f));
                bars[i] = Bar(bar, right);
                var y = top + 31f;
                var from = right ? new Vector2(x - 10f, y) : new Vector2(x + cellsWidth + 10f, y);
                var elbow = from + new Vector2(right ? -28f : 28f, 0f);
                var factor = hullFactors[i % 3];
                var hull = new Vector2(silhouetteRect.x + factor.x * silhouetteRect.width,
                    silhouetteRect.y + factor.y * silhouetteRect.height);
                if (right) hull.x = width - hull.x;
                Leader(body, stat + "Leader", from, elbow, hull);
            }

            var footer = new Rect(Panel.x, 502f, Panel.width, 150f);
            LitBlock(body, "Keystone", footer);
            var iconBox = new Rect(78f, 524f, 104f, 104f);
            var boxFill = Box(body, "KeystoneBox", iconBox).gameObject.AddComponent<ChamferedShape>();
            boxFill.Chamfer = 16f;
            boxFill.Diagonal = true;
            boxFill.color = HangarPalette.GlassDark;
            boxFill.raycastTarget = false;
            var boxOutline = Outline(body, "KeystoneBoxOutline", iconBox, 1f, HangarPalette.Hair);
            boxOutline.Chamfer = 16f;
            boxOutline.Diagonal = true;
            var keystoneIcon = Box(body, "KeystoneIcon", new Rect(98f, 544f, 64f, 64f)).gameObject.AddComponent<Image>();
            keystoneIcon.color = HangarPalette.Ink;
            keystoneIcon.preserveAspect = true;
            keystoneIcon.raycastTarget = false;
            Text(body, "KeystoneLabel", labels, 17, TextAnchor.UpperLeft, HangarPalette.Accent,
                new Rect(206f, 528f, 300f, 22f)).text = "KEYSTONE";
            var keystoneName = Text(body, "KeystoneName", titles, 25, TextAnchor.UpperLeft, HangarPalette.Ink,
                new Rect(206f, 552f, 470f, 32f));
            var keystoneDescription = Text(body, "KeystoneDescription", labels, 22, TextAnchor.UpperLeft,
                HangarPalette.Body, new Rect(206f, 590f, 470f, 56f));
            keystoneDescription.supportRichText = false;
            LineHeight(keystoneDescription, 26f);

            var heading = Box(layout, "Heading", new Rect(0f, 0f, width, DesignHeight));
            var headingGroup = heading.gameObject.AddComponent<CanvasGroup>();
            headingGroup.interactable = false;
            headingGroup.blocksRaycasts = false;
            var title = Title(heading, titles, new Rect(40f, 35f, 430f, 48f));
            var position = PositionTag(heading, labels, 640f);
            var description = Heading(heading, labels);

            var band = new Rect(width * .5f - 154f, 306f, 308f, 60f);
            var lockBand = Box(layout, "LockBand", band);
            var backing = lockBand.gameObject.AddComponent<Image>();
            backing.color = HangarPalette.GlassDark;
            backing.raycastTarget = false;
            Outline(lockBand, "Outline", new Rect(0f, 0f, band.width, band.height), 3f, HangarPalette.Caution);
            var lockedText = Text(lockBand, "Text", labels, 34, TextAnchor.MiddleCenter, HangarPalette.Caution,
                new Rect(0f, 0f, band.width, band.height));
            lockedText.text = "LOCKED";
            lockBand.gameObject.SetActive(false);

            view.FindProperty("title").objectReferenceValue = title;
            view.FindProperty("position").objectReferenceValue = position;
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
            var labels = Font(LabelFontPath);
            var content = Box(layout, "Demo", new Rect(0f, 0f, DesignWidth, DesignHeight));
            var group = content.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            var interior = new Rect(Panel.x + 1f, Panel.y + 1f, Panel.width - 2f, Panel.height - 2f);
            var mask = Box(content, "LaneMask", interior);
            mask.gameObject.AddComponent<RectMask2D>();
            var laneInk = InkLayer(mask, "Lane", new Rect(-interior.x, -interior.y, DesignWidth, DesignHeight));

            var frameInk = InkLayer(content, "Frame", Panel);
            var frame = frameInk.rectTransform;
            var readout = Text(frame, "Readout", labels, 18, TextAnchor.UpperRight, HangarPalette.Label,
                new Rect(Panel.width - look.Pad - 360f, 14f, 360f, 23f));
            var caution = Text(frame, "CautionWord", labels, 18, TextAnchor.UpperLeft, HangarPalette.Caution,
                new Rect(42f, 14f, 420f, 23f));
            readout.horizontalOverflow = caution.horizontalOverflow = HorizontalWrapMode.Overflow;

            view.FindProperty("look").objectReferenceValue = look;
            view.FindProperty("laneInk").objectReferenceValue = laneInk;
            view.FindProperty("frameInk").objectReferenceValue = frameInk;
            view.FindProperty("readoutName").objectReferenceValue = readout;
            view.FindProperty("cautionWord").objectReferenceValue = caution;
            view.FindProperty("content").objectReferenceValue = group;
            view.FindProperty("designWidth").floatValue = DesignWidth;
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
            var labels = Font(LabelFontPath);
            var titles = Font(TitleFontPath);
            var primary = new Rect(Panel.x, 502f, 320f, 150f);
            var ordnance = new Rect(Panel.xMax - 320f, 502f, 320f, 150f);
            var primaryButton = ClearButton(layout, "PrimaryTab", primary);
            var ordnanceButton = ClearButton(layout, "OrdnanceTab", ordnance);

            var content = Box(layout, "Content", new Rect(0f, 0f, DesignWidth, DesignHeight));
            var group = content.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            InsetPanel(content);
            SlotTab(content, view.FindProperty("primaryTab"), "Primary", "PRIMARY", primary, primaryButton, labels,
                titles);
            SlotTab(content, view.FindProperty("ordnanceTab"), "Ordnance", "ORDNANCE", ordnance, ordnanceButton,
                labels, titles);

            var icon = WeaponIcon(content, "Icon", new Rect(124f, 32f, 52f, 52f));
            var title = Title(content, titles, new Rect(190f, 35f, 345f, 48f));
            var position = PositionTag(content, labels, Panel.xMax);
            var description = Heading(content, labels);

            view.FindProperty("icon").objectReferenceValue = icon;
            view.FindProperty("title").objectReferenceValue = title;
            view.FindProperty("position").objectReferenceValue = position;
            view.FindProperty("description").objectReferenceValue = description;
            view.FindProperty("content").objectReferenceValue = group;
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SlotTab(RectTransform parent, SerializedProperty tab, string name, string slot, Rect rect,
            Button button, Font labels, Font titles)
        {
            var lit = LitBlock(parent, name + "Lit", rect);
            var outline = Outline(parent, name + "Outline", rect, 1f, HangarPalette.Hair).gameObject;
            var icon = WeaponIcon(parent, name + "Icon", new Rect(rect.x + 22f, 549f, 56f, 56f));
            var slotLabel = Text(parent, name + "Slot", labels, 17, TextAnchor.UpperLeft, HangarPalette.Accent,
                new Rect(rect.x + 96f, 546f, 200f, 22f));
            slotLabel.text = slot;
            var weapon = Text(parent, name + "Weapon", titles, 24, TextAnchor.MiddleLeft, HangarPalette.Ink,
                new Rect(rect.x + 96f, 572f, 200f, 30f));
            weapon.resizeTextForBestFit = true;
            weapon.resizeTextMinSize = 18;
            weapon.resizeTextMaxSize = 24;
            weapon.verticalOverflow = VerticalWrapMode.Truncate;

            tab.FindPropertyRelative("button").objectReferenceValue = button;
            tab.FindPropertyRelative("lit").objectReferenceValue = lit;
            tab.FindPropertyRelative("outline").objectReferenceValue = outline;
            tab.FindPropertyRelative("icon").objectReferenceValue = icon;
            tab.FindPropertyRelative("slotLabel").objectReferenceValue = slotLabel;
            tab.FindPropertyRelative("weapon").objectReferenceValue = weapon;
        }

        private static Text Title(RectTransform parent, Font font, Rect rect)
        {
            var title = Text(parent, "Title", font, 38, TextAnchor.MiddleLeft, HangarPalette.Ink, rect);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 30;
            title.resizeTextMaxSize = 38;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            return title;
        }

        private static Text PositionTag(RectTransform parent, Font font, float right)
        {
            var tag = Text(parent, "Position", font, 18, TextAnchor.UpperRight, HangarPalette.Label,
                new Rect(right - 200f, 50f, 200f, 23f));
            tag.horizontalOverflow = HorizontalWrapMode.Overflow;
            return tag;
        }

        // The hairline under the name row, then the description: two lines at most, shrinking to fit.
        private static Text Heading(RectTransform parent, Font font)
        {
            Fill(parent, "Hairline", new Rect(Panel.x, 97f, Panel.width, 1f), HangarPalette.Hair);
            var description = Text(parent, "Description", font, 25, TextAnchor.UpperLeft, HangarPalette.Body,
                new Rect(Panel.x, 110f, Panel.width, 64f));
            description.supportRichText = false;
            description.resizeTextForBestFit = true;
            description.resizeTextMinSize = 22;
            description.resizeTextMaxSize = 25;
            description.verticalOverflow = VerticalWrapMode.Truncate;
            LineHeight(description, 30f);
            return description;
        }

        private static void InsetPanel(RectTransform parent)
        {
            Fill(parent, "Panel", Panel, HangarPalette.Panel);
            Outline(parent, "PanelOutline", Panel, 1f, HangarPalette.Hair);
            CornerTicks(parent, "PanelTicks", Panel, 14f, 2f, HangarPalette.Label);
        }

        private static GameObject LitBlock(RectTransform parent, string name, Rect rect)
        {
            var block = Fill(parent, name, rect, HangarPalette.Selected);
            Fill(block.rectTransform, "TopBar", new Rect(0f, 0f, rect.width, 3f), HangarPalette.Accent);
            return block.gameObject;
        }

        private static Image WeaponIcon(RectTransform parent, string name, Rect rect)
        {
            var icon = Box(parent, name, rect).gameObject.AddComponent<Image>();
            icon.color = HangarPalette.Ink;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = false;
            return icon;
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
            const float cellWidth = 30f;
            const float cellHeight = 10f;
            const float pitch = 36f;
            var width = bar.sizeDelta.x;
            var segments = new Object[HangarStats.Ranks];
            for (var c = 0; c < segments.Length; c++)
            {
                var cellX = right ? width - cellWidth - c * pitch : c * pitch;
                var cell = Box(bar, "Cell", new Rect(cellX, 0f, cellWidth, cellHeight)).gameObject.AddComponent<Image>();
                cell.color = HangarPalette.Unlit;
                cell.raycastTarget = false;
                segments[c] = cell;
            }

            var component = bar.gameObject.AddComponent<HangarStatBar>();
            var data = new SerializedObject(component);
            Assign(data.FindProperty("segments"), segments);
            data.ApplyModifiedPropertiesWithoutUndo();
            return component;
        }

        private static void CornerTicks(RectTransform parent, string name, Rect rect, float arm, float thickness,
            Color color)
        {
            var root = Box(parent, name, rect);
            foreach (var (cx, cy) in new[] { (0f, 0f), (1f, 0f), (0f, 1f), (1f, 1f) })
            {
                var x = cx * (rect.width - thickness);
                var y = cy * (rect.height - thickness);
                Fill(root, "Arm", new Rect(cx * (rect.width - arm), y, arm, thickness), color);
                Fill(root, "Arm", new Rect(x, cy * (rect.height - arm), thickness, arm), color);
            }
        }

        private static void Leader(RectTransform parent, string name, Vector2 from, Vector2 elbow, Vector2 hull)
        {
            Line(parent, name, from, elbow, 1.5f, HangarPalette.Hair);
            Line(parent, name, elbow, hull, 1.5f, HangarPalette.Hair);
            Fill(parent, name, new Rect(hull.x - 3f, hull.y - 3f, 6f, 6f), HangarPalette.Label);
        }

        private static Image Fill(RectTransform parent, string name, Rect rect, Color color)
        {
            var image = Box(parent, name, rect).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static ChamferedShape Outline(RectTransform parent, string name, Rect rect, float stroke, Color color)
        {
            var shape = Box(parent, name, rect).gameObject.AddComponent<ChamferedShape>();
            shape.Chamfer = 0f;
            shape.Stroke = stroke;
            shape.color = color;
            shape.raycastTarget = false;
            return shape;
        }

        // Sets the spacing so wrapped lines sit linePixels apart at the text's largest size.
        private static void LineHeight(Text text, float linePixels)
        {
            var font = text.font;
            if (font.lineHeight <= 0 || font.fontSize <= 0)
                throw new System.InvalidOperationException($"{font.name} reports no line height.");
            text.lineSpacing = linePixels / (text.fontSize * font.lineHeight / (float)font.fontSize);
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
