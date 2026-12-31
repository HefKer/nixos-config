using System;
using System.Collections.Generic;
using System.Linq;
using Shared;
using UnityEngine;
using UnityEngine.UI;
using Wish;
using Button = UnityEngine.UI.Button;

namespace FarmRounds
{
    // A copy of a tracked quest's card, above the others. Without a quest the game hides the whole list.
    class Card
    {
        const float Width = 130f, Heading = 20f, Gap = 6f;

        readonly string name;
        QuestTrackingDescription card;
        readonly List<GameObject> lines = new List<GameObject>();

        internal Card(string name) { this.name = name; }

        internal void Show(QuestList log, Transform panel, string title, List<string> texts, Action<int> click)
        {
            if (texts.Count == 0 || !panel)
            {
                Remove();
                return;
            }
            if (!card)
            {
                var tracked = log.questLog.Values.Select(q => q.questTrackingDescription).FirstOrDefault(d => d);
                if (!tracked) return;
                lines.Clear();
                card = UnityEngine.Object.Instantiate(tracked, panel);
                card.gameObject.name = name;
                card.gameObject.SetActive(true);
                // Its own click would open a quest.
                card.enabled = false;
                card.questImage.gameObject.SetActive(false);
                // Every line one row, so each has its own place to click.
                card.questDescription.enableWordWrapping = false;
            }
            card.questName.text = title;
            var text = card.questDescription;
            text.text = string.Join("\n", texts.Select(t => "- " + t).ToArray());
            text.ForceMeshUpdate();
            var height = text.GetRenderedValues().y;
            var rect = card.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(Width, height + Heading);
            var body = text.transform.parent.GetComponent<RectTransform>();
            body.offsetMax = new Vector2(body.offsetMax.x, -Heading);
            body.offsetMin = new Vector2(body.offsetMax.x, 0f);
            var list = (RectTransform)panel;
            // What another mod has added is in here too.
            var top = list.sizeDelta.y;
            rect.anchoredPosition = new Vector2(67f, top + rect.sizeDelta.y / 2f);
            list.sizeDelta = new Vector2(list.sizeDelta.x, top + rect.sizeDelta.y + Gap);
            Clickable(click == null ? 0 : texts.Count, height / texts.Count, click);
        }

        void Clickable(int count, float row, Action<int> click)
        {
            for (var i = lines.Count; i < count; i++)
            {
                var line = new GameObject("Line " + i, typeof(RectTransform), typeof(Image), typeof(Button));
                line.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
                lines.Add(line);
            }
            for (var i = 0; i < lines.Count; i++)
            {
                lines[i].SetActive(i < count);
                if (i >= count) continue;
                Vanilla.Place(lines[i], card.transform, new Vector2(0.5f, 1f), new Vector2(0f, -Heading - row * (i + 0.5f)), new Vector2(Width, row));
                var at = i;
                var button = lines[i].GetComponent<Button>();
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => click(at));
            }
        }

        internal void Remove()
        {
            if (card) UnityEngine.Object.Destroy(card.gameObject);
            card = null;
            lines.Clear();
        }
    }
}
