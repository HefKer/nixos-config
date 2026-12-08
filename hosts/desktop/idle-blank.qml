import QtQuick
import Quickshell
import Quickshell.Wayland

ShellRoot {
    IdleMonitor {
        id: idle
        timeout: parseInt(Quickshell.env("IDLE_BLANK_SECONDS"))
        respectInhibitors: true
    }

    // By model, not connector, so it follows the panel across ports; empty while it's unplugged.
    Variants {
        model: Quickshell.screens.filter(screen => screen.model === Quickshell.env("IDLE_BLANK_MODEL"))

        PanelWindow {
            required property var modelData
            screen: modelData
            visible: idle.isIdle
            anchors {
                top: true
                bottom: true
                left: true
                right: true
            }
            color: "black"
            exclusionMode: ExclusionMode.Ignore
            // Takes the keyboard so the waking key doesn't land in a window nobody can see.
            WlrLayershell.layer: WlrLayer.Overlay
            WlrLayershell.namespace: "idle-blank"
            WlrLayershell.keyboardFocus: WlrKeyboardFocus.Exclusive
        }
    }
}
