import QtQuick
import Quickshell
import Quickshell.Io
import Quickshell.Wayland

// The keymap viewer as a layer-shell overlay on the focused screen, toggled over IPC:
// `<dms|qs -p DIR> ipc call kanataKeymap toggle`. Nothing of it exists while it is hidden.
Scope {
    id: root

    property bool shown: false

    IpcHandler {
        target: "kanataKeymap"

        function toggle(): void {
            root.shown = !root.shown;
        }
        function show(): void {
            root.shown = true;
        }
        function hide(): void {
            root.shown = false;
        }
    }

    LazyLoader {
        active: root.shown

        PanelWindow {
            // No anchors: niri centres the surface on the focused output.
            implicitWidth: Math.round((screen?.width ?? 1920) * 0.5)
            // One layer at half a 1920 px screen's width, as the qutebrowser viewer's niri rule; a search scrolls.
            implicitHeight: 490
            color: "transparent"
            exclusionMode: ExclusionMode.Ignore
            WlrLayershell.layer: WlrLayer.Overlay
            WlrLayershell.namespace: "kanata-keymap"
            WlrLayershell.keyboardFocus: WlrKeyboardFocus.Exclusive

            KeymapView {
                anchors.fill: parent
                onCloseRequested: root.shown = false
            }
        }
    }
}
