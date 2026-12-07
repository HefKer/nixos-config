import Quickshell
import Quickshell.Io
import Quickshell.Wayland

// The keymap as a layer-shell overlay on the focused screen, in a quickshell of its own that exits when it closes.
// kanata-keymap starts it, or closes it with `ipc call kanataKeymap toggle`.
ShellRoot {
    IpcHandler {
        target: "kanataKeymap"

        function toggle(): void {
            Qt.quit();
        }
    }

    PanelWindow {
        id: win
        // No anchors: niri centres the surface on the focused output.
        // Half a wide screen, at least 960 px but never past the screen's edges, so the vertical monitor and the laptop get usable keys;
        // then narrowed until one layer fits in 85% of the screen's height. 150 stands in for the header, which wraps with the width.
        readonly property real sw: screen?.width ?? 1920
        readonly property real sh: screen?.height ?? 1080
        implicitWidth: Math.round(Math.min(sw * 0.95, Math.max(960, sw * 0.5), (sh * 0.85 - 150) / view.layerAspect))
        // Tall enough for one whole layer; a search scrolls.
        implicitHeight: Math.round(view.chromeHeight + (implicitWidth - 24) * view.layerAspect)
        color: "transparent"
        exclusionMode: ExclusionMode.Ignore
        WlrLayershell.layer: WlrLayer.Overlay
        WlrLayershell.namespace: "kanata-keymap"
        WlrLayershell.keyboardFocus: WlrKeyboardFocus.Exclusive

        KeymapView {
            id: view
            anchors.fill: parent
            onCloseRequested: Qt.quit()
        }
    }
}
