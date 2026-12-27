using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DustHunters.Runtime.UserInterface
{
    public enum ButtonStyle
    {
        Normal,
        Primary,
        Danger
    }

    public sealed class PanelButton
    {
        public RectTransform Area;
        public Image Background;
        public Image Outline;
        public Text Label;
        public Action Pressed;
        public Color Accent;
        public bool Interactable = true;
        public float Hover;
        public bool Hovered;
    }

    public sealed class Panel : MonoBehaviour
    {
        public const float MetersPerUnit = 0.001f;
        const float Padding = 34f;
        const float Spacing = 14f;

        readonly List<PanelButton> _buttons = new List<PanelButton>();
        RectTransform _root;
        RectTransform _content;
        float _width;
        float _cursor;

        public event Action<PanelButton> ButtonHovered;
        public event Action<PanelButton> ButtonPressed;

        public float Height { get; private set; }

        public static Panel Create(Transform parent, string name, float width)
        {
            var host = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            host.transform.SetParent(parent, false);
            var panel = host.AddComponent<Panel>();
            panel._width = width;
            panel._root = (RectTransform)host.transform;
            panel._root.localScale = Vector3.one * MetersPerUnit;
            host.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            host.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            panel.Clear();
            return panel;
        }

        float Inner => _width - Padding * 2f;

        public void Clear()
        {
            _buttons.Clear();
            if (_content) Destroy(_content.gameObject);
            _content = Rect("Content", _root);
            Stretch(_content);
            var background = AddImage(_content, "Background", Theme.Panel, Theme.Ink);
            background.type = Image.Type.Sliced;
            Stretch(background.rectTransform);
            var border = AddImage(_content, "Border", Theme.Border, Theme.Cyan * new Color(1f, 1f, 1f, 0.7f));
            border.type = Image.Type.Sliced;
            Stretch(border.rectTransform);
            _cursor = Padding;
            Resize();
        }

        public Text Title(string text)
        {
            var label = Label(text, 46, Theme.Cyan, TextAnchor.MiddleLeft, Theme.TitleFont);
            var line = AddImage(_content, "Line", Theme.Solid, Theme.Cyan * new Color(1f, 1f, 1f, 0.45f));
            Place(line.rectTransform, Padding, _cursor - 4f, Inner, 2f);
            _cursor += 14f;
            Resize();
            return label;
        }

        public Text Label(string text, int size = 30, Color? color = null, TextAnchor anchor = TextAnchor.UpperLeft, Font font = null, int reserveLines = 0)
        {
            var label = AddText(_content, text, size, color ?? Theme.Text, anchor, font ? font : Theme.BodyFont);
            var settings = label.GetGenerationSettings(new Vector2(Inner, 0f));
            var height = label.cachedTextGeneratorForLayout.GetPreferredHeight(text, settings) / label.pixelsPerUnit;
            height = Mathf.Max(height, size * 1.2f * Mathf.Max(1, reserveLines));
            Place(label.rectTransform, Padding, _cursor, Inner, height);
            _cursor += height + Spacing;
            Resize();
            return label;
        }

        public PanelButton Button(string text, Action pressed, ButtonStyle style = ButtonStyle.Normal) => Row((text, pressed, style))[0];

        public PanelButton[] Row(params (string Text, Action Pressed, ButtonStyle Style)[] entries)
        {
            const float height = 78f;
            var width = (Inner - Spacing * (entries.Length - 1)) / entries.Length;
            var result = new PanelButton[entries.Length];
            for (var i = 0; i < entries.Length; i++)
                result[i] = CreateButton(entries[i].Text, entries[i].Pressed, entries[i].Style, Padding + i * (width + Spacing), _cursor, width, height);
            _cursor += height + Spacing;
            Resize();
            return result;
        }

        public Text Stepper(string text, Action decrease, Action increase)
        {
            const float height = 70f;
            const float side = 92f;
            CreateButton("−", decrease, ButtonStyle.Normal, Padding, _cursor, side, height);
            CreateButton("+", increase, ButtonStyle.Normal, _width - Padding - side, _cursor, side, height);
            var label = AddText(_content, text, 29, Theme.Text, TextAnchor.MiddleCenter, Theme.BodyFont);
            Place(label.rectTransform, Padding + side + 8f, _cursor, Inner - side * 2f - 16f, height);
            _cursor += height + Spacing;
            Resize();
            return label;
        }

        public Image Bar(Color color)
        {
            const float height = 16f;
            var track = AddImage(_content, "Track", Theme.Solid, new Color(1f, 1f, 1f, 0.14f));
            Place(track.rectTransform, Padding, _cursor, Inner, height);
            var fill = AddImage(track.rectTransform, "Fill", Theme.Solid, color);
            Stretch(fill.rectTransform);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0f;
            _cursor += height + Spacing;
            Resize();
            return fill;
        }

        public (Image Ring, Text Value) Gauge(float size)
        {
            var track = AddImage(_content, "Gauge track", Theme.Ring, new Color(1f, 1f, 1f, 0.14f));
            Place(track.rectTransform, (_width - size) * 0.5f, _cursor, size, size);
            var ring = AddImage(track.rectTransform, "Gauge", Theme.Ring, Theme.Cyan);
            Stretch(ring.rectTransform);
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ring.fillAmount = 0f;
            var value = AddText(track.rectTransform, "", (int)(size * 0.26f), Theme.Text, TextAnchor.MiddleCenter, Theme.TitleFont);
            Stretch(value.rectTransform);
            _cursor += size + Spacing;
            Resize();
            return (ring, value);
        }

        public RawImage Picture(Texture texture, float height)
        {
            var host = Rect("Picture", _content);
            var image = host.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            Place(host, Padding, _cursor, Inner, height);
            _cursor += height + Spacing;
            Resize();
            return image;
        }

        public bool Raycast(Ray ray, out float distance, out PanelButton button)
        {
            button = null;
            distance = 0f;
            if (!isActiveAndEnabled) return false;
            var plane = new Plane(-_root.forward, _root.position);
            if (Vector3.Dot(ray.direction, _root.forward) <= 0f || !plane.Raycast(ray, out distance)) return false;
            var local = _root.InverseTransformPoint(ray.GetPoint(distance));
            if (!_root.rect.Contains(local)) return false;
            foreach (var candidate in _buttons)
            {
                if (!candidate.Interactable || !candidate.Area.gameObject.activeInHierarchy) continue;
                var point = candidate.Area.InverseTransformPoint(ray.GetPoint(distance));
                if (!candidate.Area.rect.Contains(point)) continue;
                button = candidate;
                break;
            }
            return true;
        }

        public void Hover(PanelButton button)
        {
            if (button == null) return;
            if (!button.Hovered && button.Hover < 0.05f) ButtonHovered?.Invoke(button);
            button.Hovered = true;
        }

        public void Press(PanelButton button)
        {
            ButtonPressed?.Invoke(button);
            button.Pressed?.Invoke();
        }

        void LateUpdate()
        {
            foreach (var button in _buttons)
            {
                button.Hover = Mathf.MoveTowards(button.Hover, button.Hovered && button.Interactable ? 1f : 0f, Time.unscaledDeltaTime * 8f);
                button.Hovered = false;
                button.Background.color = Color.Lerp(Theme.ButtonIdle, Theme.ButtonHover, button.Hover);
                button.Outline.color = button.Accent * new Color(1f, 1f, 1f, button.Interactable ? 0.55f + 0.45f * button.Hover : 0.2f);
                button.Label.color = button.Interactable ? Theme.Text : Theme.Muted * new Color(1f, 1f, 1f, 0.5f);
            }
        }

        PanelButton CreateButton(string text, Action pressed, ButtonStyle style, float x, float y, float width, float height)
        {
            var background = AddImage(_content, "Button", Theme.Panel, Theme.ButtonIdle);
            background.type = Image.Type.Sliced;
            Place(background.rectTransform, x, y, width, height);
            var accent = style == ButtonStyle.Danger ? Theme.Coral : style == ButtonStyle.Primary ? Theme.Green : Theme.Cyan;
            var outline = AddImage(background.rectTransform, "Outline", Theme.Border, accent);
            outline.type = Image.Type.Sliced;
            Stretch(outline.rectTransform);
            var label = AddText(background.rectTransform, text, 30, Theme.Text, TextAnchor.MiddleCenter, Theme.TitleFont);
            Stretch(label.rectTransform, 10f);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 18;
            label.resizeTextMaxSize = 30;
            var button = new PanelButton { Area = background.rectTransform, Background = background, Outline = outline, Label = label, Pressed = pressed, Accent = accent };
            _buttons.Add(button);
            return button;
        }

        void Resize()
        {
            Height = _cursor + Padding - Spacing;
            _root.sizeDelta = new Vector2(_width, Height);
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var host = new GameObject(name, typeof(RectTransform));
            host.transform.SetParent(parent, false);
            return (RectTransform)host.transform;
        }

        static Image AddImage(Transform parent, string name, Sprite sprite, Color color)
        {
            var image = Rect(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static Text AddText(Transform parent, string text, int size, Color color, TextAnchor anchor, Font font)
        {
            var label = Rect("Text", parent).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.alignment = anchor;
            label.text = text;
            label.lineSpacing = 0.95f;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
        }

        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
