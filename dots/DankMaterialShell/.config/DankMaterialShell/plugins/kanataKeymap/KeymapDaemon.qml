import QtQuick
import qs.Modules.Plugins

// The overlay inside the running DMS, so showing it spawns nothing: `dms ipc call kanataKeymap toggle`.
PluginComponent {
    KeymapOverlay {}
}
