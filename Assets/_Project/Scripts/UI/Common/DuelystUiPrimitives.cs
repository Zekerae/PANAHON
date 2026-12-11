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
        public static readonly Color BgDark = new Color(0.012f, 0.040f, 0.052f, 1f);
        public static readonly Color PanelDark = new Color(0.025f, 0.090f, 0.102f, 0.96f);
        public static readonly Color HeaderDark = new Color(0.035f, 0.125f, 0.125f, 0.98f);
        public static readonly Color CardDark = new Color(0.055f, 0.145f, 0.148f, 0.96f);
        public static readonly Color BtnDark = new Color(0.075f, 0.185f, 0.178f, 0.98f);
        public static readonly Color GoldAccent = new Color(0.965f, 0.745f, 0.310f, 1f);
        public static readonly Color GoldBorder = new Color(0.835f, 0.560f, 0.200f, 0.78f);
        public static readonly Color BronzeBorder = new Color(0.270f, 0.790f, 0.690f, 0.48f);
        public static readonly Color CyanAccent = new Color(0.260f, 0.920f, 0.760f, 1f);
        public static readonly Color TextPrimary = new Color(0.925f, 0.965f, 0.885f, 1f);
        public static readonly Color TextSecondary = new Color(0.565f, 0.760f, 0.705f, 1f);

        private static Font cachedFont;
        private static Sprite cachedRoundedRectSprite;
        private static Material cachedSpriteMaterial;
        private static readonly Dictionary<string, Sprite> pixelUiSpriteCache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> pixelUtilityIconCache = new Dictionary<string, Sprite>();
        private static Sprite[] pixelUiAtlasSprites;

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
            if (cachedRoundedRectSprite == null) cachedRoundedRectSprite = Resources.Load<Sprite>("UI_RoundedRect");
            if (cachedRoundedRectSprite != null)
            {
                img.sprite = cachedRoundedRectSprite;
                img.type = Image.Type.Sliced;
            }
            var outline = obj.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(1.6f, 1.6f);
            return img;
        }

        public static Sprite GetPixelUiSprite(string assetName, float borderPixels = 0f)
        {
            if (string.IsNullOrEmpty(assetName)) return null;
            string key = assetName + "|" + borderPixels.ToString("0.##");
            if (pixelUiSpriteCache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

            int atlasSlice = PixelUiAtlasSlice(assetName);
            if (atlasSlice >= 0)
            {
                if (pixelUiAtlasSprites == null)
                    pixelUiAtlasSprites = Resources.LoadAll<Sprite>("UI/PixelUI/PixelUIAtlas");
                string expectedName = $"01_Unity_Pixel_UI_SpriteSheet_Transparent_{atlasSlice}";
                for (int i = 0; i < pixelUiAtlasSprites.Length; i++)
                {
                    Sprite source = pixelUiAtlasSprites[i];
                    if (source == null || source.name != expectedName) continue;
                    source.texture.filterMode = FilterMode.Point;
                    source.texture.wrapMode = TextureWrapMode.Clamp;
                    Sprite result = source;
                    if (borderPixels > 0f)
                    {
                        Vector4 atlasBorder = new Vector4(borderPixels, borderPixels, borderPixels, borderPixels);
                        result = Sprite.Create(source.texture, source.rect, new Vector2(0.5f, 0.5f),
                            source.pixelsPerUnit, 0, SpriteMeshType.FullRect, atlasBorder);
                        result.name = $"PixelUI_{assetName}";
                    }
                    pixelUiSpriteCache[key] = result;
                    return result;
                }
            }

            Texture2D texture = Resources.Load<Texture2D>($"UI/PixelUI/{assetName}");
            if (texture == null) return null;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            Vector4 border = new Vector4(borderPixels, borderPixels, borderPixels, borderPixels);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sprite.name = $"PixelUI_{assetName}";
            pixelUiSpriteCache[key] = sprite;
            return sprite;
        }

        private static int PixelUiAtlasSlice(string assetName)
        {
            switch (assetName)
            {
                case "TopBar": return 0;
                case "EventFrame": return 2;
                case "MissionPanel": return 3;
                case "ActionDock": return 4;
                case "ButtonNeutral": return 14;
                case "ButtonPrimary": return 18;
                case "SettingsIcon": return 19;
                default: return -1;
            }
        }

        public static Image ApplyPixelButtonIcon(Button button, string iconName, float size = 24f)
        {
            if (button == null) return null;
            Text label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.text = string.Empty;
                label.enabled = false;
            }

            var iconRoot = CreateRect("PixelIcon", button.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(size, size), Vector2.zero);
            var icon = iconRoot.AddComponent<Image>();
            icon.sprite = GetPixelUtilityIcon(iconName);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            return icon;
        }

        public static Sprite GetPixelUtilityIcon(string iconName)
        {
            if (string.IsNullOrEmpty(iconName)) return null;
            if (iconName == "Settings") return GetPixelUiSprite("SettingsIcon");
            if (pixelUtilityIconCache.TryGetValue(iconName, out Sprite cached) && cached != null) return cached;

            const int side = 24;
            var texture = new Texture2D(side, side, TextureFormat.RGBA32, false);
            texture.name = $"PixelUtilityIcon_{iconName}";
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[side * side];
            var dark = new Color32(58, 39, 25, 255);
            var gold = new Color32(212, 160, 67, 255);
            var parchment = new Color32(241, 214, 158, 255);
            var teal = new Color32(56, 184, 164, 255);
            var red = new Color32(218, 76, 57, 255);

            switch (iconName)
            {
                case "SoundOn":
                case "SoundOff":
                    FillIconRect(pixels, side, 2, 8, 5, 8, dark);
                    FillIconRect(pixels, side, 6, 6, 5, 12, dark);
                    FillIconRect(pixels, side, 3, 9, 3, 6, gold);
                    FillIconRect(pixels, side, 7, 8, 3, 8, parchment);
                    if (iconName == "SoundOn")
                    {
                        SetIconPixel(pixels, side, 14, 9, teal); SetIconPixel(pixels, side, 15, 10, teal);
                        SetIconPixel(pixels, side, 15, 13, teal); SetIconPixel(pixels, side, 14, 14, teal);
                        SetIconPixel(pixels, side, 18, 6, gold); SetIconPixel(pixels, side, 19, 8, gold);
                        SetIconPixel(pixels, side, 20, 10, gold); SetIconPixel(pixels, side, 20, 13, gold);
                        SetIconPixel(pixels, side, 19, 16, gold); SetIconPixel(pixels, side, 18, 18, gold);
                    }
                    else
                    {
                        for (int i = 0; i < 7; i++)
                        {
                            SetIconPixel(pixels, side, 15 + i, 6 + i, dark);
                            SetIconPixel(pixels, side, 16 + i, 6 + i, red);
                            SetIconPixel(pixels, side, 15 + i, 17 - i, dark);
                            SetIconPixel(pixels, side, 16 + i, 17 - i, red);
                        }
                    }
                    break;

                case "Guide":
                    FillIconRect(pixels, side, 2, 4, 10, 16, dark);
                    FillIconRect(pixels, side, 12, 4, 10, 16, dark);
                    FillIconRect(pixels, side, 4, 6, 7, 12, parchment);
                    FillIconRect(pixels, side, 13, 6, 7, 12, parchment);
                    FillIconRect(pixels, side, 11, 4, 2, 16, gold);
                    FillIconRect(pixels, side, 5, 8, 5, 1, gold);
                    FillIconRect(pixels, side, 5, 11, 5, 1, teal);
                    FillIconRect(pixels, side, 14, 8, 5, 1, gold);
                    FillIconRect(pixels, side, 14, 11, 5, 1, teal);
                    break;

                case "Exit":
                    FillIconRect(pixels, side, 3, 2, 13, 20, dark);
                    FillIconRect(pixels, side, 5, 4, 9, 16, gold);
                    FillIconRect(pixels, side, 7, 6, 5, 12, parchment);
                    SetIconPixel(pixels, side, 10, 11, dark);
                    FillIconRect(pixels, side, 14, 10, 7, 3, teal);
                    SetIconPixel(pixels, side, 19, 7, gold); SetIconPixel(pixels, side, 20, 8, gold);
                    SetIconPixel(pixels, side, 21, 9, gold); SetIconPixel(pixels, side, 22, 10, gold);
                    SetIconPixel(pixels, side, 21, 13, gold); SetIconPixel(pixels, side, 20, 14, gold);
                    SetIconPixel(pixels, side, 19, 15, gold);
                    break;

                case "Quests":
                    FillIconRect(pixels, side, 4, 3, 15, 18, dark);
                    FillIconRect(pixels, side, 6, 5, 11, 14, parchment);
                    FillIconRect(pixels, side, 8, 7, 6, 1, teal);
                    FillIconRect(pixels, side, 8, 10, 8, 1, gold);
                    FillIconRect(pixels, side, 8, 13, 5, 1, gold);
                    SetIconPixel(pixels, side, 18, 17, dark); SetIconPixel(pixels, side, 19, 18, gold);
                    SetIconPixel(pixels, side, 20, 17, dark); SetIconPixel(pixels, side, 19, 16, parchment);
                    break;

                case "Profile":
                    FillIconRect(pixels, side, 8, 14, 8, 7, dark);
                    FillIconRect(pixels, side, 6, 4, 12, 8, dark);
                    FillIconRect(pixels, side, 8, 6, 8, 7, gold);
                    FillIconRect(pixels, side, 6, 16, 12, 4, gold);
                    FillIconRect(pixels, side, 8, 17, 8, 3, parchment);
                    break;

                case "Friends":
                    FillIconRect(pixels, side, 3, 5, 7, 7, dark);
                    FillIconRect(pixels, side, 13, 4, 8, 8, dark);
                    FillIconRect(pixels, side, 5, 7, 4, 4, gold);
                    FillIconRect(pixels, side, 15, 6, 4, 4, parchment);
                    FillIconRect(pixels, side, 2, 14, 10, 7, dark);
                    FillIconRect(pixels, side, 12, 14, 10, 7, dark);
                    FillIconRect(pixels, side, 4, 16, 6, 3, teal);
                    FillIconRect(pixels, side, 14, 16, 6, 3, gold);
                    break;

                default:
                    FillIconRect(pixels, side, 4, 4, 16, 16, dark);
                    FillIconRect(pixels, side, 6, 6, 12, 12, gold);
                    break;
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            var sprite = Sprite.Create(texture, new Rect(0, 0, side, side), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = $"PixelUtilityIcon_{iconName}";
            pixelUtilityIconCache[iconName] = sprite;
            return sprite;
        }

        private static void FillIconRect(Color32[] pixels, int side, int x, int y, int width, int height, Color32 color)
        {
            for (int px = x; px < x + width; px++)
                for (int py = y; py < y + height; py++)
                    SetIconPixel(pixels, side, px, py, color);
        }

        private static void SetIconPixel(Color32[] pixels, int side, int x, int y, Color32 color)
        {
            if (x < 0 || x >= side || y < 0 || y >= side) return;
            pixels[y * side + x] = color;
        }

        public static void ApplyPixelButtonSkin(Button button, bool primary)
        {
            if (button == null) return;
            Image image = button.GetComponent<Image>();
            Sprite sprite = GetPixelUiSprite(primary ? "ButtonPrimary" : "ButtonNeutral", 12f);
            if (image != null && sprite != null)
            {
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
                image.color = Color.white;
            }
            var label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                // Dark text only works on the light pixel sprite. When the sprite is
                // missing the button keeps its dark frame color, so use light text there
                // instead of invisible dark-on-dark.
                label.color = sprite != null
                    ? new Color(0.24f, 0.16f, 0.09f, 1f)
                    : TextPrimary;
            }
        }

        public static Material GetSpriteMaterial()
        {
            if (cachedSpriteMaterial != null) return cachedSpriteMaterial;
            Shader spriteShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default")
                                  ?? Shader.Find("Sprites/Default")
                                  ?? Shader.Find("Unlit/Transparent");
            if (spriteShader != null) cachedSpriteMaterial = new Material(spriteShader);
            return cachedSpriteMaterial;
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

        public static Material CreateTexturedUnlitMaterial(Texture texture)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                            ?? Shader.Find("Unlit/Texture")
                            ?? Shader.Find("Sprites/Default");
            if (shader == null) return null;
            var mat = new Material(shader) { color = Color.white };
            if (texture != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", texture);
            }
            return mat;
        }
    }

}
