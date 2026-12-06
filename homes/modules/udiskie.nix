let
  # Filesystem UUIDs from `lsblk -f` that mount on plug-in; none, so every drive (BACKUP_2TB is 6DF6-6099) waits for a click.
  automountUuids = [ ];
in
{
  services.udiskie = {
    enable = true;
    automount = true;
    notify = true;
    tray = "auto";
    settings = {
      # First matching rule wins, so the catch-all goes last.
      device_config =
        map (uuid: {
          id_uuid = uuid;
          automount = true;
        }) automountUuids
        ++ [ { automount = false; } ];
      # udiskie drops the notification's Mount button when automount is on.
      notification_actions.device_added = [ "mount" ];
    };
  };
}
