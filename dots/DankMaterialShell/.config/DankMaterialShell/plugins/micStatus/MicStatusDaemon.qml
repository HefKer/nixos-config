import QtQuick
import Quickshell
import Quickshell.Io
import qs.Services
import qs.Modules.Plugins

// `dms ipc call micStatus flash` (muted-talk, when the user talks into the muted mic) blinks every
// bar's mic icon. The handler lives here, as each bar's widget instance would claim the target again.
PluginComponent {
    IpcHandler {
        target: "micStatus"

        function flash(): string {
            PluginService.setGlobalVar("micStatus", "flash", Date.now());
            return "OK";
        }
    }
}
