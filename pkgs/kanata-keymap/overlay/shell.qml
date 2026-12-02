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
        // No anchors: niri centres the surface on the focused output.
        implicitWidth: Math.round((screen?.width ?? 1920) * 0.5)
        // One layer at half a 1920 px screen's width; a search scrolls.
        implicitHeight: 490
        color: "transparent"
        exclusionMode: ExclusionMode.Ignore
        WlrLayershell.layer: WlrLayer.Overlay
        WlrLayershell.namespace: "kanata-keymap"
        WlrLayershell.keyboardFocus: WlrKeyboardFocus.Exclusive

        KeymapView {
            anchors.fill: parent
            onCloseRequested: Qt.quit()
        }
    }
}
