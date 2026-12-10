{
  config,
  lib,
  osConfig,
  pkgs,
  ...
}:
let
  cfg = config.custom.home.steamUpdate;
  gameTimeout = 4 * 3600;
  steam-update = pkgs.callPackage ../../pkgs/steam-update {
    steam = osConfig.programs.steam.package;
    niri = osConfig.programs.niri.package;
  };
in
{
  options.custom.home.steamUpdate.waitForGames =
    lib.mkEnableOption "keeping the background Steam open until queued game updates finish, up to 4 hours"
    // {
      default = true;
    };

  config = {
    systemd.user.services.steam-update = {
      Unit = {
        Description = "Install Steam's client update in the background, then quit it";
        PartOf = [ "graphical-session.target" ];
        After = [ "graphical-session.target" ];
      };
      Service = {
        Type = "oneshot";
        ExecStart = lib.getExe steam-update;
        Environment = lib.optional cfg.waitForGames "STEAM_UPDATE_GAME_TIMEOUT=${toString gameTimeout}";
        TimeoutStartSec = if cfg.waitForGames then "${toString (gameTimeout + 15 * 60)}s" else "15min";
      };
    };

    systemd.user.timers.steam-update = {
      Unit = {
        Description = "Update Steam 10 minutes into each session and every 12 hours after";
        PartOf = [ "graphical-session.target" ];
      };
      Timer = {
        OnActiveSec = "10min";
        OnUnitActiveSec = "12h";
      };
      Install.WantedBy = [ "graphical-session.target" ];
    };
  };
}
