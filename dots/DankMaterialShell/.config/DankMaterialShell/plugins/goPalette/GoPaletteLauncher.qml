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
    property double asked: 0
    // The search row `go-palette search` gave for searchedFor, the query it last resolved.
    property var searchRow: null
    property string searchedFor: ""
    property string searchWanted: ""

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
                for (const line of text.split("\n")) {
                    try {
                        if (line)
                            next.push(JSON.parse(line));
                    } catch (e) {}
                }
                root.rows = next;
                root.updated();
            }
        }
    }

    property Process searcher: Process {
        property string query: ""
        command: ["go-palette", "search", query]
        stdout: StdioCollector {
            onStreamFinished: {
                let row = null;
                try {
                    if (text.trim())
                        row = JSON.parse(text);
                } catch (e) {}
                root.searchRow = row;
                root.searchedFor = root.searcher.query;
                root.updated();
            }
        }
        onExited: root.search(root.searchWanted)
    }

    function updated() {
        itemsChanged();
        if (pluginService && typeof pluginService.requestLauncherUpdate === "function")
            pluginService.requestLauncherUpdate("goPalette");
    }

    // One resolve at a time; a query typed meanwhile is resolved once the running one ends.
    function search(q) {
        searchWanted = q;
        if (searcher.running || q === searchedFor)
            return;
        // Only `<engine> <text>` can search, so a query without a space needs no process.
        if (!/\s/.test(q)) {
            searchRow = null;
            searchedFor = q;
            return;
        }
        searcher.query = q;
        searcher.running = true;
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

        search(q);
        if (searchRow && searchedFor === q)
            items.push(item(searchRow));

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
        // Kinds stay in the order go-palette lists them; within one, a name match comes before a match on its detail.
        const kinds = [...new Set(rows.map(r => r.kind))];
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
