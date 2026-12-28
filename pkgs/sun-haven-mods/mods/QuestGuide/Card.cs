using System;
using UnityEngine;
using UnityEngine.UI;
using Wish;

namespace QuestGuide
{
    // The guide on screen: a copy of the game's own tracked-quest card, with an arrow in it.
    public class Card
    {
        // In the units of the game's screen layout, which is 540 high.
        const float Width = 190f, Header = 20f, Edge = 6f, Small = 0.75f, FromTop = 10f;
        // The game's help bars: where the first one ends, and how much each further one takes.
        const float BarsEnd = 60f, NextBar = 32f;

        readonly QuestTrackingDescription card;
        readonly RectTransform rect, text;
        readonly Image arrow;
        string shown;

        public readonly string Quest;
        public bool Gone { get { return !card || !arrow; } }

        public Card(string quest, QuestTrackingDescription tracked, Transform screen)
        {
            Quest = quest;
            card = UnityEngine.Object.Instantiate(tracked, screen);
            card.gameObject.name = "QuestGuide";
            // Clicks go through it to the world.
            var group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            rect = card.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.localScale = new Vector3(Small, Small, 1f);
            Below(0);
            var header = card.questName.transform.parent.GetComponent<RectTransform>();
            header.sizeDelta = new Vector2(Width, Header);
            header.anchoredPosition = new Vector2(Width / 2f, 0f);
            text = card.questDescription.GetComponent<RectTransform>();

            var picture = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
            var place = picture.GetComponent<RectTransform>();
            place.SetParent(card.transform, false);
            // The middle of the card's body, below its header.
            place.anchorMin = place.anchorMax = new Vector2(0f, 0.5f);
            place.pivot = new Vector2(0f, 0.5f);
            place.anchoredPosition = new Vector2(Edge, -Header / 2f);
            place.sizeDelta = new Vector2(Arrow.Size, Arrow.Size);
            arrow = picture.GetComponent<Image>();
            arrow.raycastTarget = false;
        }

        public void Show(bool on)
        {
            if (card.gameObject.activeSelf != on) card.gameObject.SetActive(on);
        }

        // At the top, or under the game's help bars ("You have unspent skill points...") while there are any.
        public void Below(int bars)
        {
            rect.anchoredPosition = new Vector2(0f, -(bars == 0 ? FromTop : BarsEnd + NextBar * (bars - 1)));
        }

        public void Set(string title, string body, float? angle)
        {
            if (angle.HasValue) arrow.sprite = Arrow.Pointing(angle.Value);
            var key = title + "\n" + body + angle.HasValue;
            if (key == shown) return;
            shown = key;
            arrow.gameObject.SetActive(angle.HasValue);
            card.questName.text = title;
            card.questDescription.text = body;
            var left = angle.HasValue ? Edge * 2f + Arrow.Size : Edge;
            var high = card.questDescription.GetPreferredValues(body, Width - left - Edge, 1000f).y;
            text.offsetMin = new Vector2(left, 0f);
            text.offsetMax = new Vector2(-Edge, -Edge / 2f);
            rect.sizeDelta = new Vector2(Width, Header + Math.Max(high, angle.HasValue ? Arrow.Size : 0f) + Edge * 1.5f);
        }

        public void Remove()
        {
            if (card) UnityEngine.Object.Destroy(card.gameObject);
        }
    }
}
