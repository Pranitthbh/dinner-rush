using UnityEngine;
using UnityEngine.UI;

namespace DinnerRush
{
    /// <summary>
    /// Short text that rises from a point in the world and fades out, e.g. "+0.2 (star)  Happy customer"
    /// whenever the rating changes, or "+$15" when a customer pays.
    /// </summary>
    public class FloatingPopup : MonoBehaviour
    {
        const float Lifetime = 1.8f;
        const float RisePixels = 70f;

        Vector3 worldPosition;
        RectTransform layer;
        RectTransform rect;
        CanvasGroup group;
        float age;

        /// <param name="starSprite">Pass a sprite to show a star after the main text (rating popups).</param>
        public static FloatingPopup Create(RectTransform layer, Vector3 worldPosition, string text, string subText,
            Color color, Sprite starSprite, Font font)
        {
            var go = new GameObject("Popup " + text, typeof(RectTransform), typeof(CanvasGroup));
            var p = go.AddComponent<FloatingPopup>();
            p.rect = (RectTransform)go.transform;
            p.rect.SetParent(layer, false);
            p.rect.sizeDelta = Vector2.zero;
            p.layer = layer;
            p.worldPosition = worldPosition;
            p.group = go.GetComponent<CanvasGroup>();
            p.group.blocksRaycasts = false;

            Text main = NewText(p.rect, font, text, 38, color, new Vector2(starSprite != null ? -20f : 0f, 0f));

            if (starSprite != null)
            {
                var starGo = new GameObject("Star", typeof(RectTransform));
                starGo.transform.SetParent(p.rect, false);
                var img = starGo.AddComponent<Image>();
                img.sprite = starSprite;
                img.color = new Color(1f, 0.82f, 0.2f);
                img.raycastTarget = false;
                img.rectTransform.sizeDelta = new Vector2(38f, 38f);
                img.rectTransform.anchoredPosition = new Vector2(main.preferredWidth * 0.5f + 4f, 2f);
            }

            if (!string.IsNullOrEmpty(subText))
                NewText(p.rect, font, subText, 20, Color.white, new Vector2(0f, -32f));

            p.UpdatePosition();
            return p;
        }

        static Text NewText(RectTransform parent, Font font, string text, int size, Color color, Vector2 pos)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.rectTransform.sizeDelta = new Vector2(400f, 50f);
            t.rectTransform.anchoredPosition = pos;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        void Update()
        {
            // Unscaled time: popups created on the last frame of a night still finish their animation.
            age += Time.unscaledDeltaTime;
            if (age >= Lifetime) { Destroy(gameObject); return; }
            UpdatePosition();
        }

        void UpdatePosition()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            float t = age / Lifetime;

            Vector3 screen = cam.WorldToScreenPoint(worldPosition);
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screen, null, out local);
            rect.anchoredPosition = local + Vector2.up * (RisePixels * Mathf.Sqrt(t));   // fast at first, then slowing
            rect.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(age / 0.15f)); // little "pop"
            group.alpha = t < 0.65f ? 1f : Mathf.InverseLerp(1f, 0.65f, t);
        }
    }
}
