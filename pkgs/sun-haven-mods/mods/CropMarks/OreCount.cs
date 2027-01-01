using System.Collections.Generic;
using System.Linq;
using Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wish;

namespace CropMarks
{
    // A row above the toolbar: each kind of ore on this floor with how many are left. It comes and goes with the toolbar.
    class OreCount
    {
        const float Cell = 42f, Icon = 18f, Above = 10f, Letters = 15f;
        // What the pickaxe in hand can't break.
        static readonly Color faint = new Color(1f, 1f, 1f, 0.4f);

        GameObject row;
        string shown;

        internal void Hide()
        {
            if (row) row.SetActive(false);
        }

        // `kinds`: how many of each, and whether this pickaxe breaks them.
        internal void Show(RectTransform bar, Dictionary<ItemData, KeyValuePair<int, bool>> kinds)
        {
            if (row) row.SetActive(true);
            else
            {
                row = new GameObject("OreCount", typeof(RectTransform), typeof(LayoutElement));
                // The toolbar lines its children up as slots.
                row.GetComponent<LayoutElement>().ignoreLayout = true;
                Vanilla.Place(row, bar, new Vector2(0.5f, 1f), new Vector2(0f, Above), new Vector2(0f, Icon));
            }
            var now = string.Join(",", kinds.Select(k => k.Key.id + "x" + k.Value.Key + k.Value.Value).ToArray());
            if (row.transform.childCount > 0 && now == shown) return;
            shown = now;
            var place = row.transform;
            for (var i = place.childCount - 1; i >= 0; i--) Object.Destroy(place.GetChild(i).gameObject);
            var like = bar.GetComponentsInChildren<TextMeshProUGUI>(true)[0];
            if (kinds.Count == 0)
            {
                Write(place, like, "No ore left", 0f, TextAlignmentOptions.Center, Color.white);
                return;
            }
            var x = -Cell * kinds.Count / 2f;
            foreach (var kind in kinds.OrderBy(k => k.Key.id))
            {
                var color = kind.Value.Value ? Color.white : faint;
                var picture = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                Vanilla.Place(picture, place, new Vector2(0.5f, 0.5f), new Vector2(x + Icon / 2f, 0f), new Vector2(Icon, Icon));
                var image = picture.GetComponent<Image>();
                image.sprite = kind.Key.icon;
                image.color = color;
                image.preserveAspect = true;
                image.raycastTarget = false;
                Write(place, like, kind.Value.Key.ToString(), x + Icon + 2f + Cell / 2f, TextAlignmentOptions.Left, color);
                x += Cell;
            }
        }

        static void Write(Transform place, TMP_Text like, string text, float x, TextAlignmentOptions side, Color color)
        {
            var label = Vanilla.Label("Text", place, new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(Cell, Letters * 2f), like, Letters);
            label.alignment = side;
            label.color = color;
            label.text = text;
        }
    }
}
