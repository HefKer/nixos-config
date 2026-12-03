import QtQuick
import Quickshell
import Quickshell.Io

// Display only: `go-palette list` gives the rows and `go-palette go ID` goes to one. getItems is synchronous,
// so it answers from the last list and asks for a fresh one, which updates the launcher when it lands.
QtObject {
    id: root

    property var pluginService: null
    property string trigger: "g "

    signal itemsChanged

    property var rows: []
    property var engines: ({})
    property double asked: 0

    readonly property var icons: ({
            "oneoff": "material:bolt",
            "agent": "material:smart_toy",
            "quickmark": "material:bookmark",
            "engine": "material:travel_explore",
            "search": "material:search"
        })

    property Process lister: Process {
        command: ["go-palette", "list"]
        stdout: StdioCollector {
            onStreamFinished: {
                const next = [];
                const engines = {};
                for (const line of text.split("\n")) {
                    if (!line)
                        continue;
                    try {
                        const row = JSON.parse(line);
                        next.push(row);
                        if (row.kind === "engine")
                            engines[row.name] = true;
                    } catch (e) {}
                }
                root.rows = next;
                root.engines = engines;
                root.itemsChanged();
                if (root.pluginService && typeof root.pluginService.requestLauncherUpdate === "function")
                    root.pluginService.requestLauncherUpdate("goPalette");
            }
        }
    }

    function refresh() {
        if (lister.running || Date.now() - asked < 2000)
            return;
        asked = Date.now();
        lister.running = true;
    }

    function item(row) {
        return {
            name: row.name,
            icon: icons[row.kind] || "material:near_me",
            comment: row.detail,
            action: "go:" + row.id,
            categories: ["Go palette"]
        };
    }

    function getItems(query) {
        refresh();
        const q = (query || "").trim();
        const items = [];

        // `<engine> <text>` searches; text without a known engine prefix never does.
        const m = q.match(/^(\S+)\s+(.+)$/);
        if (m && engines[m[1]])
            items.push(item({
                "kind": "search",
                "name": "Search " + m[1] + ": " + m[2],
                "detail": "in qutebrowser",
                "id": "search:" + m[1] + " " + m[2]
            }));

        const tokens = q.toLowerCase().split(/\s+/).filter(t => t);
        const byName = [];
        const byDetail = [];
        for (const row of rows) {
            const name = row.name.toLowerCase();
            const all = name + " " + (row.detail || "").toLowerCase();
            if (!tokens.every(t => all.includes(t)))
                continue;
            (tokens.every(t => name.includes(t)) ? byName : byDetail).push(row);
        }
        // Kinds stay in the listed order; within one, a name match comes before a match on its detail.
        const kinds = ["oneoff", "agent", "quickmark", "engine"];
        for (const kind of kinds) {
            for (const row of byName)
                if (row.kind === kind)
                    items.push(item(row));
            for (const row of byDetail)
                if (row.kind === kind)
                    items.push(item(row));
        }
        // Pre-scored so DMS keeps this order instead of re-scoring by name, which a search row's name wouldn't survive.
        for (let i = 0; i < items.length; i++)
            items[i]._preScored = 2000 - i;
        return items;
    }

    function executeItem(item) {
        if (!item || !item.action || !item.action.startsWith("go:"))
            return;
        Quickshell.execDetached(["go-palette", "go", item.action.substring(3)]);
    }
}
