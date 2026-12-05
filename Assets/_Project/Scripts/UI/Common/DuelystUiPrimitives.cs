using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Panahon.V2.UI
{
    /// <summary>
    /// Shared Duelyst-theme Canvas & URP material factory helpers for Phase 2 scenes.
    /// </summary>
    public static class DuelystUiPrimitives
    {
        public static readonly Color BgDark = new Color(0.055f, 0.043f, 0.035f, 1f);
        public static readonly Color PanelDark = new Color(0.098f, 0.075f, 0.059f, 0.96f);
        public static readonly Color HeaderDark = new Color(0.145f, 0.106f, 0.078f, 0.98f);
        public static readonly Color CardDark = new Color(0.125f, 0.094f, 0.071f, 0.95f);
        public static readonly Color BtnDark = new Color(0.176f, 0.129f, 0.094f, 0.94f);
        public static readonly Color GoldAccent = new Color(0.961f, 0.720f, 0.180f, 1f);
        public static readonly Color GoldBorder = new Color(0.761f, 0.592f, 0.302f, 0.92f);
        public static readonly Color BronzeBorder = new Color(0.353f, 0.259f, 0.176f, 1f);
        public static readonly Color CyanAccent = new Color(0.220f, 0.741f, 0.973f, 1f);
        public static readonly Color TextPrimary = new Color(0.965f, 0.937f, 0.875f, 1f);
        public static readonly Color TextSecondary = new Color(0.722f, 0.651f, 0.565f, 1f);

        private static Font cachedFont;

        public static Font DefaultFont
        {
            get
            {
                if (cachedFont == null)
                {
                    cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                                 ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                return cachedFont;
            }
        }

        public static Canvas CreateRootCanvas(string name)
        {
            var obj = new GameObject(name);
            var canvas = obj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = obj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            obj.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreateSafeAreaRoot(Transform parent)
        {
            var safeObj = CreateStretchRect("SafeArea", parent);
            safeObj.AddComponent<SafeAreaPanel>();
            return safeObj.GetComponent<RectTransform>();
        }

        public static GameObject CreateStretchRect(string name, Transform parent)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return obj;
        }

        public static GameObject CreateStretchPanel(string name, Transform parent, Color fillColor)
        {
            var obj = CreateStretchRect(name, parent);
            var img = obj.AddComponent<Image>();
            img.color = fillColor;
            return obj;
        }

        public static GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 size, Vector2 anchoredPos)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;
            return obj;
        }

        public static Image AddFrame(GameObject obj, Color fillColor, Color borderColor)
        {
            var img = obj.AddComponent<Image>();
            img.color = fillColor;
            var outline = obj.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(1.6f, 1.6f);
            return img;
        }

        public static Text AddText(GameObject obj, string text, int fontSize, Color color, TextAnchor alignment = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var t = obj.AddComponent<Text>();
            t.text = text;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = alignment;
            t.fontStyle = style;
            t.supportRichText = true;
            t.font = DefaultFont;
            return t;
        }

        public static Button CreateButton(string name, string label, Transform parent, Vector2 anchoredPos, float width, float height,
            Color bgColor, Color borderColor, Color textColor, int fontSize = 13)
        {
            var btnObj = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(width, height), anchoredPos);
            Image bg = AddFrame(btnObj, bgColor, borderColor);
            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = bg;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.22f, 1.12f, 0.90f, 1f);
            cb.pressedColor = new Color(0.84f, 0.78f, 0.70f, 1f);
            btn.colors = cb;

            AddText(CreateStretchRect("Txt", btnObj.transform), label, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            return btn;
        }

        public static Dropdown CreateDropdown(string name, Transform parent, Vector2 anchoredPos, float width, float height, string[] options)
        {
            var ddObj = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(width, height), anchoredPos);
            Image bg = AddFrame(ddObj, new Color(0.07f, 0.052f, 0.04f, 0.98f), GoldBorder);
            Dropdown dd = ddObj.AddComponent<Dropdown>();
            dd.targetGraphic = bg;

            var lblObj = CreateStretchRect("Label", ddObj.transform);
            lblObj.GetComponent<RectTransform>().offsetMin = new Vector2(10, 0);
            lblObj.GetComponent<RectTransform>().offsetMax = new Vector2(-24, 0);
            dd.captionText = AddText(lblObj, options != null && options.Length > 0 ? options[0] : "", 11, TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);

            var arrowObj = CreateRect("Arrow", ddObj.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(20, 20), new Vector2(-12, 0));
            AddText(arrowObj, "v", 10, GoldAccent, TextAnchor.MiddleCenter, FontStyle.Bold);

            var template = CreateRect("Template", ddObj.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0, 160), Vector2.zero);
            template.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            AddFrame(template, PanelDark, GoldBorder);
            ScrollRect sr = template.AddComponent<ScrollRect>();
            sr.horizontal = false;

            var viewport = CreateStretchPanel("Viewport", template.transform, Color.clear);
            viewport.AddComponent<Mask>().showMaskGraphic = false;
            sr.viewport = viewport.GetComponent<RectTransform>();

            var content = CreateRect("Content", viewport.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0, 28), Vector2.zero);
            content.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            sr.content = content.GetComponent<RectTransform>();

            var item = CreateRect("Item", content.transform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0, 28), Vector2.zero);
            Toggle tgl = item.AddComponent<Toggle>();
            var itemBg = CreateStretchPanel("ItemBg", item.transform, new Color(1f, 1f, 1f, 0.04f));
            var itemCheck = CreateRect("Check", item.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10, 10), new Vector2(10, 0));
            var checkImg = itemCheck.AddComponent<Image>();
            checkImg.color = GoldAccent;
            var itemLbl = CreateStretchRect("ItemLbl", item.transform);
            itemLbl.GetComponent<RectTransform>().offsetMin = new Vector2(24, 0);
            itemLbl.GetComponent<RectTransform>().offsetMax = new Vector2(-8, 0);
            Text itemTxt = AddText(itemLbl, "Option", 11, TextPrimary, TextAnchor.MiddleLeft);

            tgl.targetGraphic = itemBg.GetComponent<Image>();
            tgl.graphic = checkImg;
            tgl.isOn = true;

            dd.template = template.GetComponent<RectTransform>();
            dd.itemText = itemTxt;
            dd.ClearOptions();
            if (options != null) dd.AddOptions(new List<string>(options));
            template.SetActive(false);
            return dd;
        }

        public static Material CreateUrpSafeMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                            ?? Shader.Find("Sprites/Default")
                            ?? Shader.Find("Standard");
            Material mat = new Material(shader);
            mat.color = color;
            return mat;
        }
    }
}
