import QtQuick
import Quickshell
import Quickshell.Io
import Quickshell.Services.Pipewire
import qs.Common
import qs.Services
import qs.Widgets
import qs.DCommon.Widgets
import qs.Modules.Plugins

// Default source's mute state, live from PipeWire through AudioService, and the soundboard mic's
// active mic voice by name (from `mic-voice current`). Left click toggles mute, middle click
// toggles the voice, right click opens the voice picker. The daemon's flash IPC blinks the icon.
// "Calls can't hear you" shows while the mic's way into the soundboard mic is muted (voxtype-call-mute,
// during dictation), read from PipeWire's own state so it never shows for a mute that didn't happen.
PluginComponent {
    id: root

    readonly property bool muted: AudioService.source?.audio?.muted ?? true
    readonly property string icon: muted ? "mic_off" : "mic"
    readonly property color tint: muted ? Theme.error : Theme.primary
    property string voice: "normal"
    property real flashOpacity: 1
    readonly property bool voiceOn: voice !== "normal" && voice !== ""

    readonly property PwNode callPath: Pipewire.nodes.values.find(n => n.name === "soundboard-pass.out") ?? null
    readonly property bool hiddenFromCalls: callPath?.audio?.muted ?? false

    // A node's mute is only live while something tracks it.
    PwObjectTracker {
        objects: root.callPath ? [root.callPath] : []
    }

    onMutedChanged: if (!muted) {
        flashAnim.stop();
        flashOpacity = 1;
    }

    Connections {
        target: PluginService

        function onGlobalVarChanged(pluginId, varName) {
            if (pluginId === "micStatus" && varName === "flash" && root.muted)
                flashAnim.restart();
        }
    }

    SequentialAnimation {
        id: flashAnim
        loops: 4
        onStopped: root.flashOpacity = 1

        NumberAnimation {
            target: root
            property: "flashOpacity"
            to: 0.15
            duration: 150
        }

        NumberAnimation {
            target: root
            property: "flashOpacity"
            to: 1
            duration: 150
        }
    }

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
                    opacity: root.flashOpacity
                    size: root.iconSize
                    anchors.verticalCenter: parent.verticalCenter
                }

                DIcon {
                    visible: root.hiddenFromCalls
                    name: "voice_over_off"
                    color: Theme.success
                    size: root.iconSize
                    anchors.verticalCenter: parent.verticalCenter
                }

                StyledText {
                    visible: root.hiddenFromCalls
                    text: "Calls can't hear you"
                    color: Theme.success
                    font.pixelSize: root.textSize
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
                    opacity: root.flashOpacity
                    size: root.iconSize
                    anchors.horizontalCenter: parent.horizontalCenter
                }

                DIcon {
                    visible: root.hiddenFromCalls
                    name: "voice_over_off"
                    color: Theme.success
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
