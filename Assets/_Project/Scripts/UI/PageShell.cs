using System;
using Cryptforge.Art;
using Cryptforge.Localisation;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // A full page over a panel, on the forge's painted plates (AchievementsView, SettingsView): a root canvas of its own, a
    // backdrop that stops every tap, the surface in the safe area, the title on its plate and Back at its left. PageLayout has
    // the numbers. Built once by its view, which shows, fills and destroys it; name begins every object's.
    internal sealed class PageShell
    {
        public readonly GameObject Canvas;
        public readonly RectTransform Surface;
        public readonly Text Title;
        public readonly Button Back;

        private readonly string _name;
        private readonly ScreenArtSet _screens;
        private readonly Font _font;

        public PageShell(MonoBehaviour owner, string canvasName, string name, int sortingOrder, ScreenArtSet screens, Font font)
        {
            _name = name;
            _screens = screens;
            _font = font;
            // A root canvas: one under the forge's would be nested and its scaler ignored.
            Canvas = new GameObject(canvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas.layer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 0;
            if (Canvas.scene != owner.gameObject.scene && owner.gameObject.scene.IsValid())
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(Canvas, owner.gameObject.scene);
            var canvas = Canvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = Canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0f;

            Image backdrop = AchievementUi.Part(Canvas.transform, name + " Backdrop");
            AchievementUi.Stretch(backdrop.rectTransform, 0f, 0f, 0f, 0f);
            backdrop.color = new Color(.02f, .02f, .04f, .94f);
            backdrop.raycastTarget = true;
            var safe = new GameObject(name + " Safe Area", typeof(RectTransform));
            safe.layer = Canvas.layer;
            safe.transform.SetParent(Canvas.transform, false);
            AchievementUi.Stretch((RectTransform)safe.transform, 0f, 0f, 0f, 0f);
            safe.AddComponent<SafeAreaFitter>();

            Image surface = AchievementUi.Part(safe.transform, name + " Surface");
            Surface = surface.rectTransform;
            AchievementUi.Stretch(Surface, PageLayout.Side, PageLayout.End, PageLayout.Side, PageLayout.End);
            AchievementUi.Dress(surface, screens != null ? screens.Surface : null, new Color(.09f, .08f, .11f, .97f));

            Image plate = AchievementUi.Part(Surface, name + " Title Plate");
            float plateWidth = screens != null ? screens.HeaderPlateWidth : 600f;
            AchievementUi.Dress(plate, screens != null ? screens.HeaderPlate : null, AchievementUi.Smoke);
            // At the plate's own height, as the forge's: its studs stay round.
            float plateHeight = screens != null ? screens.HeaderPlate.rect.height : PageLayout.TitleHeight;
            Centre(plate.rectTransform, PageLayout.TitleTop + (PageLayout.TitleHeight - plateHeight) / 2f, plateWidth, plateHeight);
            Title = AchievementUi.Label(Surface, name + " Title", font, 50, 30, TextAnchor.MiddleCenter, AchievementUi.Bright, FontStyle.Bold);
            Centre(Title.rectTransform, PageLayout.TitleTop + 8f, plateWidth - 170f, PageLayout.TitleHeight - 16f);

            Back = MakeButton(Surface, name + " Back", 34, out Text back);
            AchievementUi.Place((RectTransform)Back.transform, PageLayout.BackLeft, PageLayout.TitleTop, PageLayout.BackWidth, PageLayout.TitleHeight);
            LocalisedLabel.Bind(back, () => Loc.Text("achievements.back", "‹ Back"));
        }

        // A list that scrolls up and down, its content hung from its top; the caller places the viewport and sizes the content.
        public ScrollRect AddList(string listName, string contentName)
        {
            var viewport = new GameObject(_name + " " + listName, typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            viewport.layer = Canvas.layer;
            viewport.transform.SetParent(Surface, false);
            // Clear, but there: a drag that begins between two rows scrolls too.
            viewport.GetComponent<Image>().color = Color.clear;
            var made = new GameObject(_name + " " + contentName, typeof(RectTransform));
            made.layer = Canvas.layer;
            var content = (RectTransform)made.transform;
            content.SetParent(viewport.transform, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1f);
            // A new RectTransform is 100 wider and taller than its anchors: a label measured before the list has its length would
            // wrap later than it is drawn.
            content.sizeDelta = Vector2.zero;
            var scroll = viewport.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.viewport = (RectTransform)viewport.transform;
            scroll.content = content;
            scroll.scrollSensitivity = 40f;
            return scroll;
        }

        public Button MakeButton(Transform parent, string name, int size, out Text label, bool primary = false)
        {
            var button = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            button.layer = parent.gameObject.layer;
            button.transform.SetParent(parent, false);
            var made = button.GetComponent<Button>();
            made.targetGraphic = button.GetComponent<Image>();
            AchievementUi.Paint(made, _screens, primary);
            label = AchievementUi.Label(button.transform, name + " Label", _font, size, 20, TextAnchor.MiddleCenter, AchievementUi.Bright, FontStyle.Bold);
            AchievementUi.Stretch(label.rectTransform, 14f, 8f, 14f, 8f);
            return made;
        }

        public static void Centre(RectTransform rect, float top, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -top);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
