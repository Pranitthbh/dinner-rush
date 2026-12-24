using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DinnerRush.EditorTools
{
    /// <summary>Third part of the builder: the canvas with the start screen, HUD and end screens.</summary>
    public static partial class DinnerRushBuilder
    {
        static readonly Color Gold = new Color(1f, 0.8f, 0.25f);
        static readonly Color CardColor = new Color(0.13f, 0.11f, 0.17f, 0.97f);
        static readonly Color BarColor = new Color(0.1f, 0.09f, 0.13f, 0.78f);
        static readonly Color Green = new Color(0.25f, 0.68f, 0.38f);
        static readonly Color Red = new Color(0.82f, 0.3f, 0.28f);
        static readonly Color Grey = new Color(0.36f, 0.36f, 0.44f);
        static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);

        static void BuildUI()
        {
            // ---- canvas ----
            var canvasGo = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var eventSystem = new GameObject("EventSystem", typeof(EventSystem));
            var module = eventSystem.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();

            var ui = canvasGo.AddComponent<UIManager>();
            var hud = canvasGo.AddComponent<HUDController>();
            ui.headingFont = headingFont;
            ui.bodyFont = bodyFont;
            ui.roundedSprite = roundedSprite;
            ui.starSprite = starSprite;
            hud.config = gameConfig;
            Transform root = canvasGo.transform;

            // Layer for bubbles and popups that follow 3D objects (drawn below the HUD and the screens).
            ui.worldLayer = Stretch("WorldLayer", root);

            BuildHUD(ui, hud, root);
            BuildMainMenu(ui, root);
            BuildNightComplete(ui, root);
            BuildGameOver(ui, root);
            BuildGameCompleted(ui, root);
        }

        // =====================================================================
        //  HUD
        // =====================================================================

        static void BuildHUD(UIManager ui, HUDController hud, Transform root)
        {
            RectTransform panel = Stretch("HUD", root);
            ui.hudPanel = panel.gameObject;

            // Top-left: night + timer.
            Image left = Img("NightBox", panel, roundedSprite, BarColor, new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(330f, 120f));
            hud.nightText = Txt("NightText", left.transform, "NIGHT 1 / 5", headingFont, 28, Gold, TextAnchor.MiddleCenter, Centre, new Vector2(0f, 30f), new Vector2(320f, 40f));
            hud.timerText = Txt("TimerText", left.transform, "2:00", headingFont, 52, Color.white, TextAnchor.MiddleCenter, Centre, new Vector2(0f, -20f), new Vector2(320f, 60f));

            // Top-centre: star rating.
            Image mid = Img("RatingBox", panel, roundedSprite, BarColor, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(470f, 96f));
            hud.stars = Stars("Stars", mid.transform, new Vector2(-50f, 0f), 62f);
            hud.ratingText = Txt("RatingText", mid.transform, "5.0", headingFont, 40, Color.white, TextAnchor.MiddleCenter, Centre, new Vector2(178f, 0f), new Vector2(110f, 60f));

            // Top-right: money.
            Image right = Img("MoneyBox", panel, roundedSprite, BarColor, new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(260f, 96f));
            hud.moneyText = Txt("MoneyText", right.transform, "$0", headingFont, 48, Gold, TextAnchor.MiddleCenter, Centre, Vector2.zero, new Vector2(250f, 70f));

            // Bottom-centre: interaction hint.
            hud.promptText = Txt("PromptText", panel, "", headingFont, 36, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1400f, 60f), true);

            // Bottom-left: order tickets in hand.
            Image tickets = Img("TicketsBox", panel, roundedSprite, BarColor, new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(560f, 112f));
            hud.ticketsLabel = Txt("TicketsLabel", tickets.transform, "NO ORDERS IN HAND", bodyFont, 18, Color.white, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(18f, -8f), new Vector2(530f, 26f));
            hud.ticketsContainer = NewRect("Tickets", tickets.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 10f), new Vector2(530f, 60f));
            var layout = hud.ticketsContainer.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = false; layout.childControlHeight = false;
            layout.childForceExpandWidth = false; layout.childForceExpandHeight = false;

            // Bottom-right: inspector distraction status + controls reminder.
            Image distract = Img("DistractBox", panel, roundedSprite, BarColor, new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(430f, 112f));
            hud.distractText = Txt("DistractText", distract.transform, "", headingFont, 24, new Color(0.55f, 0.82f, 1f), TextAnchor.MiddleCenter, Centre, new Vector2(0f, 20f), new Vector2(420f, 40f));
            Txt("Controls", distract.transform, "WASD MOVE   E INTERACT   F1 AI DEBUG", bodyFont, 15, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleCenter, Centre, new Vector2(0f, -26f), new Vector2(420f, 30f));

            // Centre: "NIGHT X" banner.
            hud.bannerText = Txt("Banner", panel, "NIGHT 1", headingFont, 120, Gold, TextAnchor.MiddleCenter, Centre, new Vector2(0f, 120f), new Vector2(1400f, 160f), true);
        }

        // =====================================================================
        //  START SCREEN
        // =====================================================================

        static void BuildMainMenu(UIManager ui, Transform root)
        {
            RectTransform panel = ScreenPanel("MainMenu", root, new Color(0.05f, 0.04f, 0.08f, 0.72f));
            ui.mainMenuPanel = panel.gameObject;

            Txt("Title", panel, "DINNER RUSH", headingFont, 150, Gold, TextAnchor.MiddleCenter, Centre, new Vector2(0f, 300f), new Vector2(1700f, 190f), true);
            Txt("Subtitle", panel, "SURVIVE 5 NIGHTS. KEEP YOUR RATING ABOVE 3 STARS.", bodyFont, 30, Color.white, TextAnchor.MiddleCenter, Centre, new Vector2(0f, 180f), new Vector2(1500f, 50f), true);

            ui.startButton = Btn("StartButton", panel, "START GAME", new Vector2(0f, 30f), new Vector2(460f, 100f), Green);
            ui.howToPlayButton = Btn("HowToPlayButton", panel, "HOW TO PLAY", new Vector2(0f, -90f), new Vector2(460f, 100f), Grey);
            ui.quitButton = Btn("QuitButton", panel, "QUIT", new Vector2(0f, -210f), new Vector2(460f, 100f), Red);

            // ---- How to Play ----
            RectTransform how = ScreenPanel("HowToPlay", panel, new Color(0f, 0f, 0f, 0.6f));
            ui.howToPlayPanel = how.gameObject;
            RectTransform card = Card(how, new Vector2(1300f, 900f));
            Txt("Title", card, "HOW TO PLAY", headingFont, 60, Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1200f, 80f));
            string body =
                "<color=#FFCC40>CONTROLS</color>\n" +
                "WASD / ARROWS - MOVE\n" +
                "E - TAKE AN ORDER, THEN HAND IT TO THE CHEF AT THE PASS\n" +
                "F - DISTRACT THE HEALTH INSPECTOR (HAS A COOLDOWN)\n\n" +
                "<color=#FFCC40>YOUR JOB</color>\n" +
                "1. CUSTOMERS SIT DOWN AND SHOW THE MEAL THEY WANT.\n" +
                "2. WALK UP TO THEM AND PRESS E TO TAKE THE ORDER.\n" +
                "3. CARRY THE ORDERS TO THE PASS (THE COUNTER IN THE KITCHEN WALL) AND PRESS E.\n" +
                "4. THE CHEF COOKS AND THE WAITERS SERVE. SLOW SERVICE COSTS STARS.\n" +
                "5. WAITERS SOMETIMES SPILL FOOD. SPILLS AND DIRTY PLATES ATTRACT RATS!\n" +
                "6. RUN AT RATS TO CHASE THEM BACK INTO THEIR HOLES.\n" +
                "7. THE INSPECTOR REMOVES STARS FOR RATS, SPILLS AND DIRTY PLATES HE SEES.\n" +
                "    DISTRACT HIM WITH F WHILE YOUR STAFF CLEANS UP.\n\n" +
                "<color=#FFCC40>GOAL</color>\n" +
                "FINISH ALL 5 NIGHTS (2 MINUTES EACH) WITH A RATING ABOVE 3 STARS.\n" +
                "AT 1 STAR THE INSPECTOR CLOSES THE RESTAURANT.";
            Text bodyText = Txt("Body", card, body, bodyFont, 25, Color.white, TextAnchor.UpperLeft, Centre, new Vector2(0f, -10f), new Vector2(1160f, 620f));
            bodyText.supportRichText = true;
            bodyText.lineSpacing = 1.15f;
            ui.howToPlayCloseButton = Btn("CloseButton", card, "GOT IT", new Vector2(0f, -385f), new Vector2(320f, 80f), Green);
        }

        // =====================================================================
        //  END SCREENS
        // =====================================================================

        static void BuildNightComplete(UIManager ui, Transform root)
        {
            RectTransform panel = ScreenPanel("NightComplete", root, new Color(0f, 0f, 0f, 0.6f));
            ui.nightCompletePanel = panel.gameObject;
            RectTransform card = Card(panel, new Vector2(900f, 760f));
            ui.nightCompleteTitle = Txt("Title", card, "NIGHT 1 COMPLETE", headingFont, 62, Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(860f, 80f));
            ui.nightCompleteStars = Stars("Stars", card, new Vector2(0f, 190f), 84f);
            ui.nightCompleteStats = Txt("Stats", card, "", bodyFont, 34, Color.white, TextAnchor.MiddleCenter, Centre, new Vector2(0f, -30f), new Vector2(820f, 300f));
            ui.nightCompleteStats.lineSpacing = 1.25f;
            ui.nextNightButton = Btn("NextNightButton", card, "NEXT NIGHT", new Vector2(0f, -300f), new Vector2(420f, 96f), Green);
        }

        static void BuildGameOver(UIManager ui, Transform root)
        {
            RectTransform panel = ScreenPanel("GameOver", root, new Color(0.15f, 0f, 0f, 0.7f));
            ui.gameOverPanel = panel.gameObject;
            RectTransform card = Card(panel, new Vector2(1000f, 760f));
            Txt("Title", card, "GAME OVER", headingFont, 90, Red, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(960f, 110f));
            ui.gameOverReason = Txt("Reason", card, "", bodyFont, 34, Color.white, TextAnchor.MiddleCenter, Centre, new Vector2(0f, 150f), new Vector2(920f, 130f));
            ui.gameOverStats = Txt("Stats", card, "", bodyFont, 28, new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleCenter, Centre, new Vector2(0f, -40f), new Vector2(920f, 230f));
            ui.gameOverStats.lineSpacing = 1.2f;
            ui.retryButton = Btn("RetryButton", card, "RETRY", new Vector2(-210f, -300f), new Vector2(380f, 96f), Green);
            ui.gameOverMenuButton = Btn("MenuButton", card, "MAIN MENU", new Vector2(210f, -300f), new Vector2(380f, 96f), Grey);
        }

        static void BuildGameCompleted(UIManager ui, Transform root)
        {
            RectTransform panel = ScreenPanel("GameCompleted", root, new Color(0f, 0.08f, 0.02f, 0.65f));
            ui.gameCompletedPanel = panel.gameObject;
            RectTransform card = Card(panel, new Vector2(1000f, 760f));
            Txt("Title", card, "GAME COMPLETED!", headingFont, 76, Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(960f, 100f));
            ui.completedStars = Stars("Stars", card, new Vector2(0f, 170f), 90f);
            ui.completedStats = Txt("Stats", card, "", bodyFont, 34, Color.white, TextAnchor.MiddleCenter, Centre, new Vector2(0f, -50f), new Vector2(920f, 260f));
            ui.completedStats.lineSpacing = 1.25f;
            ui.playAgainButton = Btn("PlayAgainButton", card, "PLAY AGAIN", new Vector2(-210f, -300f), new Vector2(380f, 96f), Green);
            ui.completedMenuButton = Btn("MenuButton", card, "MAIN MENU", new Vector2(210f, -300f), new Vector2(380f, 96f), Grey);
        }

        // =====================================================================
        //  UI HELPERS
        // =====================================================================

        /// <summary>RectTransform anchored to one point of its parent. The pivot equals the anchor.</summary>
        static RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>RectTransform that fills its parent.</summary>
        static RectTransform Stretch(string name, Transform parent)
        {
            return NewRect(name, parent, Vector2.zero, Vector2.one, Centre, Vector2.zero, Vector2.zero);
        }

        /// <summary>Full-screen dimmed background for a menu screen.</summary>
        static RectTransform ScreenPanel(string name, Transform parent, Color dim)
        {
            RectTransform rt = Stretch(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = dim;
            return rt;
        }

        /// <summary>Rounded dark panel in the middle of a screen.</summary>
        static RectTransform Card(Transform parent, Vector2 size)
        {
            Image img = Img("Card", parent, roundedSprite, CardColor, Centre, Vector2.zero, size);
            return img.rectTransform;
        }

        static Image Img(string name, Transform parent, Sprite sprite, Color color, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            RectTransform rt = NewRect(name, parent, anchor, anchor, anchor, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        static Text Txt(string name, Transform parent, string text, Font font, int size, Color color, TextAnchor align,
            Vector2 anchor, Vector2 pos, Vector2 rectSize, bool outline = false)
        {
            RectTransform rt = NewRect(name, parent, anchor, anchor, anchor, pos, rectSize);
            var t = rt.gameObject.AddComponent<Text>();
            t.text = text;
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = false;
            if (outline)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0f, 0f, 0f, 0.9f);
                o.effectDistance = new Vector2(3f, -3f);
            }
            return t;
        }

        static Button Btn(string name, Transform parent, string label, Vector2 pos, Vector2 size, Color color)
        {
            Image img = Img(name, parent, roundedSprite, color, Centre, pos, size);
            img.raycastTarget = true;
            var button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            Txt("Label", img.transform, label, headingFont, Mathf.RoundToInt(size.y * 0.4f), Color.white, TextAnchor.MiddleCenter, Centre, Vector2.zero, size);
            return button;
        }

        /// <summary>Five stars; each is a dark background star with a gold, horizontally filled star on top.</summary>
        static StarDisplay Stars(string name, Transform parent, Vector2 pos, float starSize)
        {
            RectTransform rt = NewRect(name, parent, Centre, Centre, Centre, pos, new Vector2(starSize * 5f, starSize));
            var display = rt.gameObject.AddComponent<StarDisplay>();
            display.fills = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                Vector2 p = new Vector2((i - 2) * starSize, 0f);
                Image back = Img("StarBack" + i, rt, starSprite, new Color(0f, 0f, 0f, 0.55f), Centre, p, Vector2.one * starSize * 0.94f);
                back.type = Image.Type.Simple;
                Image fill = Img("StarFill" + i, rt, starSprite, Gold, Centre, p, Vector2.one * starSize * 0.94f);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = (int)Image.OriginHorizontal.Left;
                fill.fillAmount = 1f;
                display.fills[i] = fill;
            }
            return display;
        }
    }
}
