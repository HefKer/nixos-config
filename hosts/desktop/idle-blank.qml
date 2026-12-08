import QtQuick
import Quickshell
import Quickshell.Wayland

// Black, not powered off (DPMS): OLED black pixels are off anyway, and a black surface wakes instantly.
ShellRoot {
    IdleMonitor {
        id: idle
        timeout: parseInt(Quickshell.env("IDLE_BLANK_SECONDS"))
        respectInhibitors: true
    }

    // Empty while the screen is unplugged.
    Variants {
        model: Quickshell.screens.filter(screen => screen.name === Quickshell.env("IDLE_BLANK_OUTPUT"))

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
