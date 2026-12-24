using UnityEngine;
using UnityEngine.InputSystem;

namespace DinnerRush
{
    /// <summary>
    /// Optional in-game debug view for demos: press F1 to show every AI character's current state as a
    /// label over its head in the Game view (the same text the Scene-view gizmos show).
    /// </summary>
    public class DebugOverlay : MonoBehaviour
    {
        public bool show;
        GUIStyle style;

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) show = !show;
        }

        void OnGUI()
        {
            if (!show) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontSize = 13, fontStyle = FontStyle.Bold };
            }

            // Keep the text readable on high-resolution screens.
            style.fontSize = Mathf.Max(12, Mathf.RoundToInt(Screen.height / 62f));
            float w = style.fontSize * 28f, h = style.fontSize * 7f;

            foreach (AICharacter ai in AICharacter.All)
            {
                Vector3 screen = cam.WorldToScreenPoint(ai.transform.position + Vector3.up * ai.labelHeight);
                if (screen.z < 0f) continue;
                var rect = new Rect(screen.x - w / 2f, Screen.height - screen.y - h, w, h);
                // Black shadow first so the text is readable on any background.
                style.normal.textColor = Color.black;
                GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), ai.DebugState, style);
                style.normal.textColor = ai.DebugColor;
                GUI.Label(rect, ai.DebugState, style);
            }

            style.normal.textColor = Color.white;
            DirectorAI d = DirectorAI.Instance;
            string info = "AI DEBUG (F1 to hide)";
            if (d != null) info += "\nDirector: stress " + d.Stress.ToString("0.00") + ", spawn interval x" + d.SpawnIntervalMultiplier.ToString("0.00");
            style.alignment = TextAnchor.UpperLeft;
            GUI.Label(new Rect(12f, Screen.height - h * 0.6f, w * 2f, h * 0.6f), info, style);
            style.alignment = TextAnchor.LowerCenter;
        }
    }
}
