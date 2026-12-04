import QtQuick
import Quickshell
import Quickshell.Io
import qs.Common
import qs.Services
import qs.Widgets
import qs.DCommon.Widgets
import qs.Modules.Plugins

// Default source's mute state, live from PipeWire through AudioService, and the soundboard mic's
// active mic voice by name (from `mic-voice current`). Left click toggles mute, middle click
// toggles the voice, right click opens the voice picker.
PluginComponent {
    id: root

    readonly property bool muted: AudioService.source?.audio?.muted ?? true
    readonly property string icon: muted ? "mic_off" : "mic"
    readonly property color tint: muted ? Theme.error : Theme.primary
    property string voice: "normal"
    readonly property bool voiceOn: voice !== "normal" && voice !== ""

    pillClickAction: () => AudioService.toggleMicMute()
    pillRightClickAction: () => pickProc.running = true

    Process {
        id: currentProc
        command: ["mic-voice", "current"]
        stdout: StdioCollector {
            onStreamFinished: root.voice = text.trim()
        }
    }

    Process {
        id: toggleProc
        command: ["mic-voice", "toggle"]
        onExited: currentProc.running = true
    }

    Process {
        id: pickProc
        command: ["mic-voice", "pick"]
        onExited: currentProc.running = true
    }

    // The voice also changes from binds and from mic-watch's reset, so it is polled.
    Timer {
        interval: 1000
        running: root.effectiveVisible
        repeat: true
        triggeredOnStart: true
        onTriggered: currentProc.running = true
    }

    // The pill takes only left and right clicks, so a middle click falls through to this.
    component MiddleClick: Item {
        signal middleClicked
        default property alias content: box.data
        implicitWidth: box.childrenRect.width
        implicitHeight: box.childrenRect.height

        Item {
            id: box
            anchors.fill: parent
        }

        MouseArea {
            anchors.fill: parent
            acceptedButtons: Qt.MiddleButton
            onClicked: parent.middleClicked()
        }
    }

    horizontalBarPill: Component {
        MiddleClick {
            onMiddleClicked: toggleProc.running = true

            Row {
                spacing: Theme.spacingXS

                DIcon {
                    name: root.icon
                    color: root.tint
                    size: root.iconSize
                    anchors.verticalCenter: parent.verticalCenter
                }

                StyledText {
                    visible: root.voiceOn
                    text: root.voice
                    color: Theme.primary
                    font.pixelSize: root.textSize
                    anchors.verticalCenter: parent.verticalCenter
                }
            }
        }
    }

    verticalBarPill: Component {
        MiddleClick {
            onMiddleClicked: toggleProc.running = true

            Column {
                spacing: 0

                DIcon {
                    name: root.icon
                    color: root.tint
                    size: root.iconSize
                    anchors.horizontalCenter: parent.horizontalCenter
                }

                DIcon {
                    visible: root.voiceOn
                    name: "record_voice_over"
                    color: Theme.primary
                    size: root.iconSize
                    anchors.horizontalCenter: parent.horizontalCenter
                }
            }
        }
    }
}
