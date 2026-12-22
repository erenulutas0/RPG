using System.Collections.Generic;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Cryptforge.Tests
{
    // Every place a finger can press under a root, as the pointer finds it: each shown graphic that takes a raycast, with
    // its padding, under the object that would answer the press or the tap.
    internal static class TouchAreas
    {
        // A backdrop that answers a tap anywhere is no target of its own.
        private const float Backdrop = .6f;

        // Every target's size against the least a finger needs, in its own units (a panel scaled down to a short screen is
        // judged as it is laid out: least is larger for one), and every pair against each other. Returns how many targets it saw.
        internal static int Check(Transform root, string page, List<string> problems, float least = HudLayout.TouchFloor)
        {
            var targets = new Dictionary<GameObject, Rect>();
            var sizes = new Dictionary<GameObject, Vector2>();
            Rect whole = ((RectTransform)root).rect;
            foreach (Graphic graphic in root.GetComponentsInChildren<Graphic>(false))
            {
                if (!graphic.raycastTarget || !graphic.isActiveAndEnabled)
                    continue;
                GameObject answers = ExecuteEvents.GetEventHandler<IPointerClickHandler>(graphic.gameObject);
                if (answers == null)
                    answers = ExecuteEvents.GetEventHandler<IPointerDownHandler>(graphic.gameObject);
                if (answers == null)
                    continue;
                Rect local = graphic.rectTransform.rect;
                Vector4 padding = graphic.raycastPadding;
                local = Rect.MinMaxRect(local.xMin + padding.x, local.yMin + padding.y, local.xMax - padding.z, local.yMax - padding.w);
                Rect area = In(root, graphic.rectTransform, local);
                if (area.width > whole.width * Backdrop && area.height > whole.height * Backdrop)
                    continue;
                targets[answers] = targets.TryGetValue(answers, out Rect known)
                    ? Rect.MinMaxRect(Mathf.Min(known.xMin, area.xMin), Mathf.Min(known.yMin, area.yMin), Mathf.Max(known.xMax, area.xMax),
                        Mathf.Max(known.yMax, area.yMax))
                    : area;
                sizes[answers] = Vector2.Max(sizes.TryGetValue(answers, out Vector2 size) ? size : Vector2.zero, local.size);
            }
            var names = new List<GameObject>(targets.Keys);
            for (int i = 0; i < names.Count; i++)
            {
                Vector2 size = sizes[names[i]];
                if (Mathf.Min(size.x, size.y) < least)
                    problems.Add($"{page}: {names[i].name} takes a touch of {size.x:0} x {size.y:0}");
                for (int j = i + 1; j < names.Count; j++)
                {
                    Rect a = targets[names[i]], b = targets[names[j]];
                    float across = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                    float down = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    if (across > .5f && down > .5f)
                        problems.Add($"{page}: {names[i].name} and {names[j].name} share {across:0} x {down:0}");
                }
            }
            return names.Count;
        }

        // A press just inside each edge of a target's padded touch reaches it through its canvas's raycaster: no panel, plate
        // or label lies over the part its picture does not cover. Only where that point is on the screen.
        internal static void AssertAnswersAtItsEdges(Graphic graphic)
        {
            // A graphic its canvas has not placed yet has no depth, and the raycaster passes over it.
            Canvas.ForceUpdateCanvases();
            var raycaster = graphic.canvas.rootCanvas.GetComponent<GraphicRaycaster>();
            Rect rect = graphic.rectTransform.rect;
            Vector4 padding = graphic.raycastPadding;
            Rect touch = Rect.MinMaxRect(rect.xMin + padding.x, rect.yMin + padding.y, rect.xMax - padding.z, rect.yMax - padding.w);
            Assert.That(touch.width * touch.height, Is.GreaterThan(rect.width * rect.height), graphic.name + " has its touch grown.");
            foreach (Vector2 at in new[] { new Vector2(touch.center.x, touch.yMax - 1f), new Vector2(touch.center.x, touch.yMin + 1f),
                         new Vector2(touch.xMin + 1f, touch.center.y), new Vector2(touch.xMax - 1f, touch.center.y) })
            {
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, graphic.rectTransform.TransformPoint(at));
                if (screen.x < 1f || screen.y < 1f || screen.x > Screen.width - 1f || screen.y > Screen.height - 1f)
                    continue;
                var hits = new List<RaycastResult>();
                raycaster.Raycast(new PointerEventData(EventSystem.current) { position = screen }, hits);
                Assert.That(hits, Is.Not.Empty, $"{graphic.name} at {at}");
                Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject),
                    Is.SameAs(ExecuteEvents.GetEventHandler<IPointerClickHandler>(graphic.gameObject)), $"{graphic.name} at {at}");
            }
        }

        private static Rect In(Transform root, RectTransform rect, Rect local)
        {
            Vector3 a = root.InverseTransformPoint(rect.TransformPoint(new Vector3(local.xMin, local.yMin)));
            Vector3 b = root.InverseTransformPoint(rect.TransformPoint(new Vector3(local.xMax, local.yMax)));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }
    }
}
