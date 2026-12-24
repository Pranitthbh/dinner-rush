using UnityEngine;
using UnityEngine.UI;

namespace DinnerRush
{
    /// <summary>
    /// Small UI element that floats above something in the 3D world: an order bubble with a meal icon,
    /// a patience / cooking progress bar and a short text mark ("!", "?", "...").
    /// It lives on the screen-space canvas and follows its target's screen position every frame.
    /// Created through UIManager.CreateIndicator().
    /// </summary>
    public class WorldIndicator : MonoBehaviour
    {
        Transform target;
        Vector3 worldOffset;
        RectTransform layer;
        RectTransform rect;
        CanvasGroup group;

        Image bubble, icon, barBack, barFill;
        Text label;
        bool visible = true;

        public static WorldIndicator Create(RectTransform layer, Transform target, Vector3 worldOffset,
            Sprite roundedSprite, Font font)
        {
            var go = new GameObject("Indicator (" + target.name + ")", typeof(RectTransform), typeof(CanvasGroup));
            var ind = go.AddComponent<WorldIndicator>();
            ind.rect = (RectTransform)go.transform;
            ind.rect.SetParent(layer, false);
            ind.rect.sizeDelta = Vector2.zero;
            ind.layer = layer;
            ind.target = target;
            ind.worldOffset = worldOffset;
            ind.group = go.GetComponent<CanvasGroup>();
            ind.group.blocksRaycasts = false;
            ind.group.interactable = false;

            // White speech bubble with the meal icon inside.
            ind.bubble = NewImage("Bubble", ind.rect, roundedSprite, new Color(1f, 1f, 1f, 0.95f), new Vector2(0f, 26f), new Vector2(60f, 60f));
            ind.bubble.type = Image.Type.Sliced;
            ind.icon = NewImage("Icon", ind.bubble.rectTransform, null, Color.white, Vector2.zero, new Vector2(50f, 50f));
            ind.icon.preserveAspect = true;

            // Progress bar under the bubble.
            ind.barBack = NewImage("BarBack", ind.rect, roundedSprite, new Color(0.1f, 0.1f, 0.12f, 0.85f), new Vector2(0f, -14f), new Vector2(64f, 12f));
            ind.barBack.type = Image.Type.Sliced;
            ind.barFill = NewImage("BarFill", ind.barBack.rectTransform, null, Color.green, Vector2.zero, new Vector2(58f, 6f));
            ind.barFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            ind.barFill.rectTransform.anchoredPosition = new Vector2(-29f, 0f);
            ind.barBack.gameObject.SetActive(false);

            // Text mark ("!", "?", ...).
            var textGo = new GameObject("Label", typeof(RectTransform));
            textGo.transform.SetParent(ind.rect, false);
            ind.label = textGo.AddComponent<Text>();
            ind.label.font = font;
            ind.label.fontSize = 34;
            ind.label.alignment = TextAnchor.MiddleCenter;
            ind.label.horizontalOverflow = HorizontalWrapMode.Overflow;
            ind.label.verticalOverflow = VerticalWrapMode.Overflow;
            ind.label.raycastTarget = false;
            var outline = textGo.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);
            ind.label.rectTransform.sizeDelta = new Vector2(120f, 50f);
            ind.label.text = "";

            ind.SetIcon(null);
            return ind;
        }

        static Image NewImage(string name, RectTransform parent, Sprite sprite, Color color, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = size;
            return img;
        }

        public void Show(bool show)
        {
            visible = show;
            if (group != null) group.alpha = show ? 1f : 0f;
        }

        /// <summary>Meal icon inside the bubble. Passing null hides the bubble (text-only indicator).</summary>
        public void SetIcon(Sprite sprite)
        {
            bool has = sprite != null;
            bubble.gameObject.SetActive(has);
            icon.sprite = sprite;
            // With a bubble the text mark sits at its top-right corner; without one it is centred.
            label.rectTransform.anchoredPosition = has ? new Vector2(34f, 54f) : new Vector2(0f, 26f);
            label.fontSize = has ? 34 : 44;
        }

        /// <summary>Progress bar, value 0..1.</summary>
        public void SetBar(float value, Color color)
        {
            barBack.gameObject.SetActive(true);
            barFill.color = color;
            barFill.rectTransform.sizeDelta = new Vector2(58f * Mathf.Clamp01(value), 6f);
        }

        public void HideBar() { barBack.gameObject.SetActive(false); }

        public void SetLabel(string text, Color color)
        {
            label.text = text;
            label.color = color;
        }

        void LateUpdate()
        {
            if (target == null) { Destroy(gameObject); return; }
            Camera cam = Camera.main;
            if (cam == null || !visible) return;

            // World position -> screen position -> position inside the canvas layer.
            Vector3 screen = cam.WorldToScreenPoint(target.position + worldOffset);
            if (screen.z < 0f) { group.alpha = 0f; return; }
            group.alpha = 1f;
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screen, null, out local);
            rect.anchoredPosition = local;
        }
    }
}
