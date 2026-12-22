using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace ParticleCourse.GazeDemo
{
    public sealed class GazeDemoView : MonoBehaviour
    {
        private static readonly Color Background = Hex("07111F");
        private static readonly Color Panel = Hex("10233A");
        private static readonly Color PanelDark = Hex("0B192A");
        private static readonly Color Cyan = Hex("42D4F4");
        private static readonly Color Green = Hex("70E1A1");
        private static readonly Color Amber = Hex("FFBD59");
        private static readonly Color Muted = Hex("9FB4C9");
        private static readonly Color Grid = Hex("28445E");

        private const string PreviewRelativePath = "OpenFaceBridge/runtime/latest_frame.jpg";

        private Font font;
        private Text sourceText;
        private Text valuesText;
        private Text stateText;
        private Text progressText;
        private Text targetText;
        private Text previewPlaceholder;
        private Image progressFill;
        private Image targetPanel;
        private Image gazeDot;
        private RawImage previewImage;
        private AspectRatioFitter previewAspect;
        private Texture2D previewTexture;
        private Sprite circleSprite;
        private Vector2 gazeDotOrigin;
        private float nextPreviewRefresh;
        private DateTime lastPreviewWriteUtc;

        private void Awake()
        {
            BuildInterface();
        }

        public void Render(
            Vector2 gaze,
            bool lookingRight,
            float progress,
            bool showEffect,
            string source,
            float confidence,
            bool invertYaw)
        {
            if (sourceText == null)
            {
                return;
            }

            bool isLive = source.StartsWith("OPENFACE", StringComparison.Ordinal);
            sourceText.text = isLive ? source : "WAITING FOR OPENFACE  |  KEYBOARD FALLBACK";
            sourceText.color = isLive ? Green : Amber;

            valuesText.text =
                $"YAW  {gaze.x:+0.000;-0.000;0.000} rad     " +
                $"PITCH  {gaze.y:+0.000;-0.000;0.000} rad     " +
                $"CONF  {confidence:0.00}";

            stateText.text = lookingRight ? "RIGHT GAZE DETECTED" : "LOOK RIGHT TO ACTIVATE";
            stateText.color = lookingRight ? Cyan : Muted;
            progressFill.fillAmount = progress;
            progressText.text = $"DWELL PROGRESS   {progress * 100f:0}%";

            float gazeX = Mathf.Clamp(gaze.x / 0.32f, -1f, 1f) * 92f;
            float gazeY = Mathf.Clamp(gaze.y / 0.28f, -1f, 1f) * 92f;
            gazeDot.rectTransform.anchoredPosition = gazeDotOrigin + new Vector2(gazeX, -gazeY);
            gazeDot.color = lookingRight ? Green : Cyan;

            targetPanel.gameObject.SetActive(showEffect);
            if (showEffect)
            {
                float pulse = 0.97f + 0.03f * Mathf.Sin(Time.unscaledTime * 8f);
                targetPanel.rectTransform.localScale = Vector3.one * pulse;
                targetText.text = "ACTION TRIGGERED\nRight-gaze dwell completed";
            }

            TryRefreshPreview();
        }

        private void BuildInterface()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            Canvas canvas = CreateObject<Canvas>("Gaze Demo Canvas", transform);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.matchWidthOrHeight = 0.5f;
            canvas.gameObject.AddComponent<GraphicRaycaster>();

            RectTransform root = CreatePanel("Background", canvas.transform, Background);
            Stretch(root);

            RectTransform brandLine = CreatePanel("Brand accent", root, Cyan);
            SetRect(brandLine, new Vector2(60f, -48f), new Vector2(8f, 76f), new Vector2(0f, 1f));

            Text title = CreateText("Title", root, "OPENFACE GAZE LAB", 40, Color.white, FontStyle.Bold);
            SetRect(title.rectTransform, new Vector2(88f, -44f), new Vector2(650f, 55f), new Vector2(0f, 1f));

            Text subtitle = CreateText(
                "Subtitle",
                root,
                "Live camera analysis  /  yaw + pitch features  /  Unity dwell interaction",
                18,
                Muted,
                FontStyle.Normal);
            SetRect(subtitle.rectTransform, new Vector2(90f, -98f), new Vector2(850f, 32f), new Vector2(0f, 1f));

            RectTransform badge = CreatePanel("Source badge", root, PanelDark);
            SetRect(badge, new Vector2(-60f, -58f), new Vector2(470f, 52f), new Vector2(1f, 1f));
            sourceText = CreateText("Source", badge, "WAITING FOR OPENFACE", 16, Amber, FontStyle.Bold);
            Stretch(sourceText.rectTransform, 18f, 18f, 6f, 6f);
            sourceText.alignment = TextAnchor.MiddleCenter;

            BuildCameraPanel(root);
            BuildAnalyticsPanel(root);

            targetPanel = CreatePanel("Activated effect", root, Hex("176B4B")).GetComponent<Image>();
            SetRect(targetPanel.rectTransform, new Vector2(-60f, -132f), new Vector2(490f, 92f), new Vector2(1f, 1f));
            targetText = CreateText("Target message", targetPanel.transform, string.Empty, 20, Color.white, FontStyle.Bold);
            Stretch(targetText.rectTransform, 24f, 24f, 12f, 12f);
            targetText.alignment = TextAnchor.MiddleCenter;
            targetPanel.gameObject.SetActive(false);

            Text footer = CreateText(
                "Footer",
                root,
                "BÀI TẬP 2   /   OpenFace 3.0 feature extraction   /   UDP localhost :5052",
                14,
                Muted,
                FontStyle.Normal);
            SetRect(footer.rectTransform, new Vector2(60f, 24f), new Vector2(1000f, 28f), new Vector2(0f, 0f));
        }

        private void BuildCameraPanel(Transform root)
        {
            RectTransform panel = CreatePanel("Live camera panel", root, Panel);
            SetRect(panel, new Vector2(60f, -150f), new Vector2(960f, 670f), new Vector2(0f, 1f));

            Text heading = CreateText("Camera heading", panel, "LIVE OPENFACE CAMERA", 19, Cyan, FontStyle.Bold);
            SetRect(heading.rectTransform, new Vector2(30f, -24f), new Vector2(430f, 36f), new Vector2(0f, 1f));

            Text privacy = CreateText("Privacy", panel, "LOCAL PROCESSING  /  FRAME PREVIEW", 13, Green, FontStyle.Bold);
            SetRect(privacy.rectTransform, new Vector2(-30f, -28f), new Vector2(360f, 30f), new Vector2(1f, 1f));
            privacy.alignment = TextAnchor.UpperRight;

            RectTransform previewBorder = CreatePanel("Camera preview border", panel, Cyan);
            SetRect(previewBorder, new Vector2(30f, -78f), new Vector2(900f, 506f), new Vector2(0f, 1f));

            RectTransform previewSurface = CreatePanel("Camera preview surface", previewBorder, Hex("050B13"));
            Stretch(previewSurface, 4f, 4f, 4f, 4f);

            previewImage = CreateObject<RawImage>("OpenFace frame", previewSurface);
            Stretch(previewImage.rectTransform);
            previewImage.color = Color.white;
            previewImage.raycastTarget = false;
            previewAspect = previewImage.gameObject.AddComponent<AspectRatioFitter>();
            previewAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            previewAspect.aspectRatio = 4f / 3f;

            previewPlaceholder = CreateText(
                "Preview placeholder",
                previewSurface,
                "WAITING FOR ANNOTATED CAMERA FRAME\nRun gaze_bridge.py and keep the terminal open",
                20,
                Muted,
                FontStyle.Bold);
            Stretch(previewPlaceholder.rectTransform, 40f, 40f, 40f, 40f);
            previewPlaceholder.alignment = TextAnchor.MiddleCenter;

            RectTransform metricsBar = CreatePanel("Camera metrics", panel, PanelDark);
            SetRect(metricsBar, new Vector2(30f, -600f), new Vector2(900f, 42f), new Vector2(0f, 1f));
            valuesText = CreateText("Values", metricsBar, string.Empty, 16, Color.white, FontStyle.Bold);
            Stretch(valuesText.rectTransform, 18f, 18f, 7f, 7f);
            valuesText.alignment = TextAnchor.MiddleCenter;
        }

        private void BuildAnalyticsPanel(Transform root)
        {
            RectTransform panel = CreatePanel("Gaze analytics panel", root, PanelDark);
            SetRect(panel, new Vector2(1050f, -150f), new Vector2(490f, 670f), new Vector2(0f, 1f));

            Text heading = CreateText("Analytics heading", panel, "GAZE EVENT", 19, Cyan, FontStyle.Bold);
            SetRect(heading.rectTransform, new Vector2(30f, -24f), new Vector2(260f, 36f), new Vector2(0f, 1f));

            Text rule = CreateText(
                "Rule",
                panel,
                "RIGHT THRESHOLD   +0.15 rad\nDWELL TIME          1.50 s",
                15,
                Muted,
                FontStyle.Normal);
            SetRect(rule.rectTransform, new Vector2(30f, -66f), new Vector2(420f, 62f), new Vector2(0f, 1f));

            RectTransform gazePad = CreatePanel("Gaze position plot", panel, Grid);
            SetRect(gazePad, new Vector2(110f, -145f), new Vector2(270f, 270f), new Vector2(0f, 1f));
            Image gazePadImage = gazePad.GetComponent<Image>();
            gazePadImage.sprite = GetCircleSprite();
            gazePadImage.color = Hex("172C42");

            RectTransform horizontal = CreatePanel("Plot horizontal axis", gazePad, Grid);
            SetRect(horizontal, new Vector2(20f, -134f), new Vector2(230f, 2f), new Vector2(0f, 1f));
            RectTransform vertical = CreatePanel("Plot vertical axis", gazePad, Grid);
            SetRect(vertical, new Vector2(134f, -20f), new Vector2(2f, 230f), new Vector2(0f, 1f));

            RectTransform rightZone = CreatePanel("Right gaze threshold", gazePad, new Color(Green.r, Green.g, Green.b, 0.18f));
            SetRect(rightZone, new Vector2(205f, -58f), new Vector2(42f, 154f), new Vector2(0f, 1f));

            gazeDot = CreatePanel("Gaze point", gazePad, Cyan).GetComponent<Image>();
            gazeDot.sprite = GetCircleSprite();
            SetRectWithPivot(
                gazeDot.rectTransform,
                new Vector2(135f, -135f),
                new Vector2(28f, 28f),
                new Vector2(0f, 1f),
                new Vector2(0.5f, 0.5f));
            gazeDotOrigin = gazeDot.rectTransform.anchoredPosition;

            Text leftLabel = CreateText("Left label", gazePad, "LEFT", 11, Muted, FontStyle.Bold);
            SetRect(leftLabel.rectTransform, new Vector2(15f, -120f), new Vector2(55f, 20f), new Vector2(0f, 1f));
            Text rightLabel = CreateText("Right label", gazePad, "RIGHT", 11, Green, FontStyle.Bold);
            SetRect(rightLabel.rectTransform, new Vector2(-12f, -120f), new Vector2(65f, 20f), new Vector2(1f, 1f));
            rightLabel.alignment = TextAnchor.UpperRight;

            stateText = CreateText("State", panel, "LOOK RIGHT TO ACTIVATE", 18, Muted, FontStyle.Bold);
            SetRect(stateText.rectTransform, new Vector2(30f, -445f), new Vector2(430f, 34f), new Vector2(0f, 1f));
            stateText.alignment = TextAnchor.MiddleCenter;

            progressText = CreateText("Progress label", panel, "DWELL PROGRESS   0%", 14, Muted, FontStyle.Bold);
            SetRect(progressText.rectTransform, new Vector2(30f, -495f), new Vector2(430f, 26f), new Vector2(0f, 1f));

            RectTransform progressBackground = CreatePanel("Progress background", panel, Hex("20364D"));
            SetRect(progressBackground, new Vector2(30f, -530f), new Vector2(430f, 28f), new Vector2(0f, 1f));
            progressFill = CreatePanel("Progress fill", progressBackground, Cyan).GetComponent<Image>();
            Stretch(progressFill.rectTransform);
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Horizontal;
            progressFill.fillOrigin = 0;
            progressFill.fillAmount = 0f;

            Text help = CreateText(
                "Help",
                panel,
                "SPACE  calibrate center     I  invert yaw     R  reset\nArrow keys remain available when OpenFace is offline",
                14,
                Muted,
                FontStyle.Normal);
            SetRect(help.rectTransform, new Vector2(30f, -585f), new Vector2(430f, 62f), new Vector2(0f, 1f));
            help.alignment = TextAnchor.MiddleLeft;
        }

        private void TryRefreshPreview()
        {
            if (Time.unscaledTime < nextPreviewRefresh)
            {
                return;
            }

            nextPreviewRefresh = Time.unscaledTime + 0.12f;
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string previewPath = Path.Combine(projectRoot, PreviewRelativePath);
            if (!File.Exists(previewPath))
            {
                SetPreviewOffline();
                return;
            }

            DateTime writeUtc = File.GetLastWriteTimeUtc(previewPath);
            if ((DateTime.UtcNow - writeUtc).TotalSeconds > 2.0)
            {
                SetPreviewOffline();
                return;
            }

            if (writeUtc == lastPreviewWriteUtc)
            {
                return;
            }

            try
            {
                byte[] bytes;
                using (FileStream stream = new FileStream(
                           previewPath,
                           FileMode.Open,
                           FileAccess.Read,
                           FileShare.ReadWrite | FileShare.Delete))
                {
                    bytes = new byte[stream.Length];
                    int offset = 0;
                    while (offset < bytes.Length)
                    {
                        int read = stream.Read(bytes, offset, bytes.Length - offset);
                        if (read <= 0)
                        {
                            break;
                        }

                        offset += read;
                    }
                }

                if (previewTexture == null)
                {
                    previewTexture = new Texture2D(2, 2, TextureFormat.RGB24, false)
                    {
                        name = "OpenFace live preview",
                        filterMode = FilterMode.Bilinear
                    };
                }

                if (previewTexture.LoadImage(bytes, false))
                {
                    previewImage.texture = previewTexture;
                    previewImage.color = Color.white;
                    EnsurePreviewAspect();
                    previewAspect.aspectRatio = (float)previewTexture.width / previewTexture.height;
                    previewPlaceholder.gameObject.SetActive(false);
                    lastPreviewWriteUtc = writeUtc;
                }
            }
            catch (IOException)
            {
                // Python may be replacing the frame. Try again on the next refresh.
            }
        }

        private void EnsurePreviewAspect()
        {
            if (previewAspect != null || previewImage == null)
            {
                return;
            }

            previewAspect = previewImage.GetComponent<AspectRatioFitter>();
            if (previewAspect == null)
            {
                previewAspect = previewImage.gameObject.AddComponent<AspectRatioFitter>();
            }

            previewAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        }

        private void SetPreviewOffline()
        {
            previewPlaceholder.text =
                "CAMERA PREVIEW OFFLINE\nRestart gaze_bridge.py to show annotated tracking";
            previewPlaceholder.gameObject.SetActive(true);
            previewImage.color = new Color(0.25f, 0.32f, 0.4f, 0.35f);
        }

        private void OnDestroy()
        {
            if (previewTexture != null)
            {
                Destroy(previewTexture);
            }

            if (circleSprite != null)
            {
                Texture2D texture = circleSprite.texture;
                Destroy(circleSprite);
                if (texture != null)
                {
                    Destroy(texture);
                }
            }
        }

        private Sprite GetCircleSprite()
        {
            if (circleSprite != null)
            {
                return circleSprite;
            }

            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Runtime circle",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color[] pixels = new Color[size * size];
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            float radius = size * 0.48f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), center);
                    float alpha = Mathf.Clamp01(radius - distance + 1f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            circleSprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f);
            circleSprite.name = "Runtime circle sprite";
            circleSprite.hideFlags = HideFlags.HideAndDontSave;
            return circleSprite;
        }

        private RectTransform CreatePanel(string name, Transform parent, Color color)
        {
            Image image = CreateObject<Image>(name, parent);
            image.color = color;
            image.raycastTarget = false;
            return image.rectTransform;
        }

        private Text CreateText(string name, Transform parent, string value, int size, Color color, FontStyle style)
        {
            Text text = CreateObject<Text>(name, parent);
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static T CreateObject<T>(string name, Transform parent) where T : Component
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform), typeof(T));
            gameObject.transform.SetParent(parent, false);
            return gameObject.GetComponent<T>();
        }

        private static void Stretch(RectTransform rect, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private static void SetRect(RectTransform rect, Vector2 anchoredPosition, Vector2 size, Vector2 anchor)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }

        private static void SetRectWithPivot(
            RectTransform rect,
            Vector2 anchoredPosition,
            Vector2 size,
            Vector2 anchor,
            Vector2 pivot)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }

        private static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString("#" + value, out Color color);
            return color;
        }
    }
}
