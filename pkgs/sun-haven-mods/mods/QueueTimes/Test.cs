using TMPro;
using UnityEngine;
using Wish;
using static Testing;

static class Test
{
    const int Iron = 1201, Mithril = 1204;
    static QueueTimes.Plugin plugin;
    static CraftingTable table;
    static CraftingUI ui;

    static void Table(params ItemCraftInfo[] queue)
    {
        plugin = Launch<QueueTimes.Plugin>(QueueTimes.Plugin.Id);
        Player.Instance = new Player();
        NotificationStack.Instance = new NotificationStack();
        Tooltip.Instance = new Tooltip();
        Settings.DaySpeedMultiplier = 1f;
        table = new CraftingTable();
        ui = table.Ui;
        foreach (var craft in queue) table.Data.items.Add(craft);
        table.Open();
        Later();
    }

    static ItemCraftInfo Craft(int item, float minutes, int makes = 1) { return new ItemCraftInfo { item = new NormalItem(item), craftTime = minutes, amount = makes }; }

    static void Later()
    {
        Time.unscaledTime += 1f;
        Call(plugin, "Update");
    }

    static string Hover(int picture)
    {
        foreach (var image in ui.craftingQueueImages) image.Deselect();
        ui.craftingQueueImages[picture].Select();
        return Tooltip.Instance.description;
    }

    static string Total
    {
        get
        {
            var t = ui.screenProgressSlider.transform.parent.Find(QueueTimes.Plugin.TotalName);
            return t.gameObject.activeSelf ? t.GetComponent<TextMeshProUGUI>().text : null;
        }
    }

    static int Main()
    {
        foreach (var time in new System.Collections.Generic.Dictionary<float, string> { { 0.2f, "1 minute" }, { 15f, "15 minutes" }, { 60f, "1 hour" }, { 90f, "1.5 hours" } })
        {
            Table(Craft(Iron, time.Key));
            Is(Total, "Total: " + time.Value, "worded as the game does");
        }

        Table(Craft(Iron, 30f), Craft(Iron, 30f), Craft(Mithril, 60f, 2));
        Is(Total, "Total: 2 hours", "on the queue");
        Is(Hover(0), "<b>Each:</b> 30 minutes\n<b>All ready in:</b> 1 hour\n<b>Whole queue:</b> 2 hours\n\nitem 1201", "a stack, above the item's own text");
        Is(Hover(1), "<b>Each 2:</b> 1 hour\n<b>Ready in:</b> 2 hours\n<b>Whole queue:</b> 2 hours\n\nitem 1204", "the next one waits for the first");
        ui.value = 0.5f;
        Later();
        Is(Total, "Total: 1.8 hours", "counting down");
        Is(Tooltip.Instance.description.Contains("Whole queue:</b> 1.8 hours"), true, "the open tooltip too");
        Is(Tooltip.Instance.description.IndexOf("Each") == Tooltip.Instance.description.LastIndexOf("Each"), true, "without piling up");
        Settings.DaySpeedMultiplier = 0.5f;
        Later();
        Is(Total, "Total: 3.5 hours", "at another day speed, as the recipe list shows it");

        foreach (var image in ui.craftingQueueImages) image.Deselect();
        Tooltip.Instance.SetText("Bag", "in the bag");
        Is(Tooltip.Instance.description, "in the bag", "other tooltips stay as they are");
        table.Data.items.Clear();
        Later();
        Is(Total, null, "an empty queue says nothing");
        ui.cancelButton.gameObject.SetActive(false);
        Later();
        ui.cancelButton.gameObject.SetActive(true);
        Is(Hover(0), "item 1201", "a closed window is let go");
        ui.craftingQueueImages[0].Deselect();

        Table(Craft(Mithril, 60f));
        Is(Hover(0), "<b>Each:</b> 1 hour\n<b>Ready in:</b> 1 hour\n\nitem 1204", "one craft alone");
        ui.craftingQueueImages = null;
        Later();
        Later();
        Is(NotificationStack.Instance.shown[0], "Queue Times: crafting queue times is off, the game changed", "told");
        Tooltip.Instance.SetText("Bag", "in the bag");
        Is(Tooltip.Instance.description, "in the bag", "tooltips go on");
        return Done();
    }
}
