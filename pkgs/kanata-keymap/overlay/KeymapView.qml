import QtQuick
import Quickshell
import QtQuick.Window
import Quickshell.Io

// The kanata keymap, drawn from kanata-keymap-render's keymap-drawer SVG and its key data: one layer at a time,
// 1-9 h l to switch, / to search every layer, and it follows kanata's layer as it changes, so holding a layer key
// shows that layer and releasing it shows the one under it. The SVG is restyled here, with DMS's matugen palette as inline
// attributes, since Qt's SVG renderer ignores keymap-drawer's dominant-baseline and paint-order.
// Sizes and fonts are literal rather than DMS's Theme, since it runs in a quickshell of its own, without DMS.
Item {
    id: root

    signal closeRequested

    readonly property string cacheDir: (Quickshell.env("XDG_CACHE_HOME") || Quickshell.env("HOME") + "/.cache")
    readonly property string font: "JetBrainsMono Nerd Font"

    property int current: 0
    property alias query: search.text
    readonly property bool searching: query.trim() !== ""
    readonly property var keymap: {
        try {
            return JSON.parse(keymapJson.text());
        } catch (e) {
            return null;
        }
    }
    readonly property var drawing: parseSvg(keymapSvg.text())
    readonly property var theme: themeOf(colors.text())
    // Height over width of the tallest layer as drawn, and the header and margins around it: shell.qml sizes the window from them.
    readonly property real layerAspect: drawing && drawing.layers.length ? Math.max(...drawing.layers.map(l => l.height - 46)) / drawing.width : 0.38
    readonly property real chromeHeight: header.height + 36
    readonly property var hits: {
        const q = query.trim();
        if (!q || !keymap)
            return [];
        const r = new RegExp("(^|[^a-z0-9])" + q.toLowerCase().replace(/[.*+?^${}()|[\]\\]/g, "\\$&"));
        // Qt's JavaScript has no flatMap.
        const out = [];
        keymap.layers.forEach((l, i) => l.keys.forEach(k => {
                if (r.test(k.search))
                    out.push({
                        "l": l.name,
                        "i": i,
                        "k": k
                    });
            }));
        return out;
    }
    readonly property var perLayer: keymap ? keymap.layers.map((_, i) => hits.filter(h => h.i === i).length) : []

    FileView {
        id: keymapJson
        path: root.cacheDir + "/kanata-keymap/keymap.json"
        blockLoading: true
        watchChanges: true
        onFileChanged: reload()
        // Before the first render, or after a failed one, there is nothing to show yet.
        onLoadFailed: renderer.running = true
    }
    FileView {
        id: keymapSvg
        path: root.cacheDir + "/kanata-keymap/keymap.svg"
        blockLoading: true
        watchChanges: true
        onFileChanged: reload()
    }
    FileView {
        id: colors
        path: root.cacheDir + "/DankMaterialShell/dms-colors.json"
        blockLoading: true
        watchChanges: true
        onFileChanged: reload()
    }
    Process {
        id: renderer
        command: ["systemctl", "--user", "start", "kanata-keymap-render.service"]
        onExited: {
            keymapJson.reload();
            keymapSvg.reload();
        }
    }

    // kanata-keymap-follow prints each layer kanata changes to.
    Process {
        command: [Quickshell.env("KANATA_KEYMAP_FOLLOW") || "kanata-keymap-follow"]
        running: true
        stdout: SplitParser {
            onRead: line => {
                const i = root.keymap ? root.keymap.layers.findIndex(l => l.name === line.trim()) : -1;
                if (i >= 0)
                    root.current = i;
            }
        }
    }

    function esc(text) {
        return String(text).replace(/&/g, "&amp;").replace(/</g, "&lt;");
    }

    function mix(a, b, t) {
        const pa = [1, 3, 5].map(i => parseInt(a.substr(i, 2), 16));
        const pb = [1, 3, 5].map(i => parseInt(b.substr(i, 2), 16));
        return "#" + pa.map((x, i) => Math.round(x + (pb[i] - x) * t).toString(16).padStart(2, "0")).join("");
    }

    function themeOf(text) {
        let c = {};
        try {
            const dms = JSON.parse(text);
            c = dms.colors[dms.mode || "dark"] || {};
        } catch (e) {}
        const g = (k, d) => c[k] || d;
        const key = g("surface_container_high", "#2b2930"), sub = g("on_surface_variant", "#cac4d0");
        return {
            "bg": g("surface", "#1d1b20"),
            "key": key,
            "border": g("outline", "#938f99"),
            "legend": g("on_surface", "#e6e0e9"),
            "sub": sub,
            "dim": mix(key, sub, 0.45),
            "held": g("primary_container", "#4f378b"),
            "onHeld": g("on_primary_container", "#eaddff"),
            "hit": g("tertiary", "#efb8c8"),
            "onHit": g("on_tertiary", "#492532"),
            "accent": g("primary", "#d0bcff")
        };
    }

    // keymap-drawer stacks one <g class="layer-NAME"> per layer, each holding a label and one <g> per key.
    function parseSvg(text) {
        const head = text.match(/<svg[^>]*>/);
        if (!head)
            return null;
        const width = +head[0].match(/width="([\d.]+)"/)[1], height = +head[0].match(/height="([\d.]+)"/)[1];
        const re = /<g transform="translate\(([-\d.]+), ([-\d.]+)\)" class="layer-([^"]+)">/g;
        const starts = [];
        let m;
        while ((m = re.exec(text)))
            starts.push({
                "at": m.index,
                "y": +m[2]
            });
        const end = text.lastIndexOf("</svg>");
        return {
            "width": width,
            "height": height,
            "layers": starts.map((s, i) => ({
                        "y": s.y,
                        "height": (i + 1 < starts.length ? starts[i + 1].y : height) - s.y,
                        "body": text.slice(s.at, i + 1 < starts.length ? starts[i + 1].at : end)
                    }))
        };
    }

    function textAttrs(cls, fill) {
        // Qt draws text from its baseline: shift keymap-drawer's middle and hanging baselines by hand.
        if (/\blabel\b/.test(cls))
            return {
                "dy": 5,
                "size": 14,
                "fill": theme.accent,
                "extra": ' font-weight="bold" text-anchor="start"'
            };
        if (/\b(hold|shifted|left|right)\b/.test(cls))
            return {
                "dy": /shifted/.test(cls) ? 9 : 0,
                "size": 11,
                "fill": fill || theme.sub,
                "extra": ""
            };
        return {
            "dy": 5,
            "size": 14,
            "fill": fill || (/\b(trans|inherited)\b/.test(cls) ? theme.dim : theme.legend),
            "extra": ""
        };
    }

    function restyleText(x, y, cls, content, fill) {
        const a = textAttrs(cls, fill);
        const line = (ly, c) => `<text x="${x}" y="${ly + a.dy}" font-size="${a.size}" fill="${a.fill}"${a.extra || ' text-anchor="middle"'}>${c}</text>`;
        // Qt ignores a <tspan>'s x and dy, so a legend keymap-drawer split into lines becomes one <text> per line.
        const re = /<tspan x="[^"]*" dy="([-\d.]+)em">([\s\S]*?)<\/tspan>/g;
        let m, ly = +y, out = "";
        while ((m = re.exec(content)))
            out += line(ly += m[1] * a.size, m[2]);
        if (out)
            return out;
        // A <tspan style="font-size: 64%"> is relative to its <text>, which Qt doesn't resolve.
        return line(+y, content.replace(/style="font-size: ([\d.]+)%"/g, (_, p) => `font-size="${Math.round(a.size * p / 100)}"`));
    }

    function restyleLayer(li, withLabel) {
        const keys = {};
        for (const k of keymap.layers[li].keys)
            keys[k.pos] = k;
        const hit = {};
        for (const h of hits)
            if (h.i === li)
                hit[h.k.pos] = true;
        let body = drawing.layers[li].body;
        body = body.replace(/<text x="([-\d.]+)" y="([-\d.]+)" class="label"[^>]*>([\s\S]*?)<\/text>/g, (_, x, y, c) => withLabel ? restyleText(x, y, "label", c) : "");
        return body.replace(/<g transform="([^"]*)" class="key (held )?keypos-(\d+)">([\s\S]*?)<\/g>/g, (_, transform, drawnHeld, pos, inner) => {
            const k = keys[pos] || {}, isHit = !!hit[pos], held = !!(k.held || drawnHeld);
            const fill = isHit ? theme.onHit : held ? theme.onHeld : "";
            let out = inner.replace(/<rect ([^>]*?)class="key(?: held)?"\/>/, (_, attrs) => `<rect ${attrs}fill="${isHit ? theme.hit : held ? theme.held : theme.key}" stroke="${isHit ? theme.hit : theme.border}" stroke-width="1"/>`);
            out = out.replace(/<text x="([-\d.]+)" y="([-\d.]+)" class="([^"]*)">([\s\S]*?)<\/text>/g, (_, x, y, cls, c) => restyleText(x, y, cls, c, fill));
            // keymap-drawer leaves keys a layer doesn't map blank; they fall through to defsrc, so name it, dimmed.
            if (k.inherited && !/<text/.test(inner))
                out += restyleText(0, 0, "inherited", esc(k.src), fill);
            return `<g transform="${transform}">${out}</g>`;
        });
    }

    readonly property string svg: {
        if (!keymap || !drawing || drawing.layers.length !== keymap.layers.length)
            return "";
        const w = drawing.width, open = (y, h) => `<svg xmlns="http://www.w3.org/2000/svg" font-family="${font}" viewBox="0 ${y} ${w} ${h}" width="${w}" height="${h}">`;
        if (!searching) {
            const l = drawing.layers[current];
            return open(l.y + 46, l.height - 46) + restyleLayer(current, false) + "</svg>";
        }
        return open(0, drawing.height) + drawing.layers.map((_, i) => `<g opacity="${perLayer[i] ? 1 : 0.3}">${restyleLayer(i, true)}</g>`).join("") + "</svg>";
    }

    function step(by) {
        const n = keymap.layers.length;
        current = (current + by + n) % n;
    }

    Rectangle {
        anchors.fill: parent
        color: root.theme.bg
        radius: 12
        border.color: root.theme.border
        border.width: 1
    }

    Column {
        id: header
        anchors {
            top: parent.top
            left: parent.left
            right: parent.right
            margins: 12
        }
        spacing: 6

        Flow {
            width: parent.width
            spacing: 4

            Repeater {
                model: root.keymap ? root.keymap.layers : []

                Rectangle {
                    required property var modelData
                    required property int index
                    readonly property bool on: index === root.current && !root.searching
                    readonly property int count: root.perLayer[index] || 0
                    width: tab.implicitWidth + 16
                    height: tab.implicitHeight + 6
                    radius: 6
                    color: on ? root.theme.held : "transparent"
                    border.color: on ? root.theme.held : count ? root.theme.hit : root.theme.border

                    Text {
                        id: tab
                        anchors.centerIn: parent
                        font.family: root.font
                        font.pixelSize: 14
                        textFormat: Text.RichText
                        color: parent.on ? root.theme.onHeld : parent.count ? root.theme.hit : root.theme.sub
                        text: `${index + 1} ${modelData.name}` + (parent.count ? `<sup>${parent.count}</sup>` : "")
                    }
                    MouseArea {
                        anchors.fill: parent
                        onClicked: {
                            root.current = index;
                            search.text = "";
                        }
                    }
                }
            }
        }

        Rectangle {
            width: parent.width
            height: search.implicitHeight + 10
            radius: 6
            color: root.theme.key
            border.color: search.activeFocus ? root.theme.accent : root.theme.border

            TextInput {
                id: search
                anchors {
                    fill: parent
                    leftMargin: 8
                    rightMargin: 8
                }
                verticalAlignment: TextInput.AlignVCenter
                font.family: root.font
                font.pixelSize: 14
                color: root.theme.legend
                selectionColor: root.theme.held
                clip: true

                Text {
                    anchors.fill: parent
                    verticalAlignment: Text.AlignVCenter
                    visible: !search.text
                    font: search.font
                    color: root.theme.dim
                    text: "/ search: legend or alias (esc, ⌫, spc, @cap…)"
                }

                Keys.onPressed: event => {
                    if (event.key === Qt.Key_Escape) {
                        text = "";
                        root.forceActiveFocus();
                        event.accepted = true;
                    } else if (event.key === Qt.Key_Return || event.key === Qt.Key_Enter) {
                        const withHits = [...new Set(root.hits.map(h => h.i))];
                        if (withHits.length) {
                            root.current = withHits.find(i => i > root.current) ?? withHits[0];
                            text = "";
                            root.forceActiveFocus();
                        }
                        event.accepted = true;
                    }
                }
            }
        }

        Text {
            font.family: root.font
            font.pixelSize: 12
            color: root.theme.dim
            text: "1-9 h l: layer (or hold its key) · / search · Enter: next layer with hits · Esc: clear / close"
        }
    }

    Flickable {
        id: scroll
        anchors {
            top: header.bottom
            left: parent.left
            right: parent.right
            bottom: parent.bottom
            margins: 12
        }
        clip: true
        contentHeight: body.height
        boundsBehavior: Flickable.StopAtBounds

        Column {
            id: body
            width: scroll.width
            spacing: 6

            Text {
                width: parent.width
                visible: root.searching
                font.family: root.font
                font.pixelSize: 14
                textFormat: Text.StyledText
                color: root.theme.sub
                text: {
                    const pre = s => root.esc(s).replace(/ /g, "&nbsp;");
                    if (!root.hits.length)
                        return "no match";
                    return root.hits.map(h => `<font color="${root.theme.hit}">${pre(h.l.padEnd(11))}</font>&nbsp;` + pre(`${h.k.src.padEnd(5)} ${(h.k.t + (h.k.h ? " / " + h.k.h : "")).padEnd(14)} ${h.k.raw || (h.k.inherited ? "(unmapped: defsrc)" : "")}`)).join("<br>");
                }
            }

            Image {
                width: parent.width
                height: implicitWidth ? width * implicitHeight / implicitWidth : 0
                sourceSize.width: width * Screen.devicePixelRatio
                cache: false
                smooth: true
                source: root.svg ? "data:image/svg+xml;utf8," + encodeURIComponent(root.svg) : ""
            }
        }
    }

    focus: true
    Keys.onPressed: event => {
        const n = keymap ? keymap.layers.length : 0;
        const t = event.text;
        if (event.key === Qt.Key_Escape) {
            if (search.text)
                search.text = "";
            else
                closeRequested();
        } else if (t === "/") {
            search.forceActiveFocus();
        } else if (/^[1-9]$/.test(t) && +t <= n) {
            current = +t - 1;
        } else if (n && (t === "l" || event.key === Qt.Key_Right || event.key === Qt.Key_Tab)) {
            step(1);
        } else if (n && (t === "h" || event.key === Qt.Key_Left)) {
            step(-1);
        } else if (t === "q") {
            closeRequested();
        } else {
            return;
        }
        event.accepted = true;
    }
}
