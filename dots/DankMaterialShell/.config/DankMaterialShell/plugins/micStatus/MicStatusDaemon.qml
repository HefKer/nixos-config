import QtQuick
import Quickshell
import Quickshell.Io
import Quickshell.Services.Pipewire
import qs.Services
import qs.Modules.Plugins

// `dms ipc call micStatus flash` (muted-talk, when the user talks into the muted mic) blinks every
// bar's mic icon. The handler lives here, as each bar's widget instance would claim the target again.
// It also keeps a "Calls can't hear you" toast up while the mic's way into the soundboard mic is muted
// (voxtype-call-mute, during dictation), read from PipeWire's own state so it never shows for a mute
// that didn't happen. voxtype-toast says the same in its own toast, which goes first.
PluginComponent {
    id: root

    readonly property string toastCategory: "call-mute"
    readonly property PwNode callPath: Pipewire.nodes.values.find(n => n.name === "soundboard-pass.out") ?? null
    readonly property bool hiddenFromCalls: callPath?.audio?.muted ?? false

    onHiddenFromCallsChanged: {
        if (hiddenFromCalls)
            keepToast();
        else
            ToastService.dismissCategory(toastCategory);
    }

    function keepToast() {
        if (!ToastService.toastVisible)
            ToastService.showInfo("Calls can't hear you", "", "", toastCategory);
        if (ToastService.currentCategory !== toastCategory)
            return;
        // Only one toast shows at a time, so voxtype's would wait behind this one for the whole take.
        if (ToastService.toastQueue.some(t => t.category === "voxtype"))
            ToastService.hideToast();
        else
            ToastService.stopTimer();
    }

    // A node's mute is only live while something tracks it.
    PwObjectTracker {
        objects: root.callPath ? [root.callPath] : []
    }

    // Polled, as ToastService changes its queue in place, which signals nothing.
    Timer {
        interval: 200
        running: root.hiddenFromCalls
        repeat: true
        onTriggered: root.keepToast()
    }

    IpcHandler {
        target: "micStatus"

        function flash(): string {
            PluginService.setGlobalVar("micStatus", "flash", Date.now());
            return "OK";
        }
    }
}
