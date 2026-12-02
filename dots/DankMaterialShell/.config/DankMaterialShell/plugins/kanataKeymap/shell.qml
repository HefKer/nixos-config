import Quickshell

// The overlay without DMS, a quickshell of its own that shows the keymap at once and exits when it closes:
// `qs -p DIR ipc call kanataKeymap toggle 2>/dev/null || qs -p DIR -d` toggles it with no process left between.
ShellRoot {
    KeymapOverlay {
        shown: true
        onShownChanged: if (!shown)
            Qt.quit()
    }
}
