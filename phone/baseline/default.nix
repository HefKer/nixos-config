# Each `<namespace>.<key>` holds an exact value or `{ contains = [ ... ]; }` for a comma list the phone also writes; null is unmanaged.
{
  settings = {
    global.adb_wifi_enabled = "1";
    secure = {
      # Android runs one VPN at a time, and Proton VPN takes turns with Tailscale.
      always_on_vpn_app = null;
      notification_history_enabled = "1";
      # Status bar icons to hide. One UI and Good Lock keep their own entries in the same list.
      icon_blacklist.contains = [
        "vpn"
        "nfc"
        "alarm_clock"
      ];
    };
  };
}
