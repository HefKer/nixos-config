{
  config,
  lib,
  pkgs,
  inputs,
  ...
}:
{
  imports = [ inputs.steam-config-nix.nixosModules.default ];

  config = lib.mkIf config.custom.roles.workstation.gaming.enable {
    # Steam rewrites its config files on exit, so the patcher waits for it to close (the default), e.g. steam-update's windowless run.
    programs.steam.config = {
      enable = true;

      # Keyed by Steam app ID (the number in the store URL). Launch options set by hand in Steam get overwritten.
      apps = {
        "1281930" = {
          name = "tModLoader";
          # Native Wayland, so an xwayland-satellite crash can't take the game down.
          env.SDL_VIDEODRIVER = "wayland";
        };
        "1030300" = {
          name = "Hollow Knight: Silksong";
          wrappers = [ (lib.getExe' pkgs.mangohud "mangohud") ];
        };
        "1623730" = {
          name = "Palworld";
          # UE4SS ships its loader as dwmapi.dll, which Wine would take from its builtins.
          dllOverrides.dwmapi = "n,b";
        };
        "1091500" = {
          name = "Cyberpunk 2077";
          # GE-Proton, pinned in packages.nix, supplies the FSR 4 DLL the game needs to offer FSR 4.
          compatTool = "GE-Proton";
          env.PROTON_FSR4_UPGRADE = 1;
          # Wine prefers its builtin winmm/version.dll; RED4ext and Cyber Engine Tweaks ship their loaders as those DLLs.
          dllOverrides = {
            winmm = "n,b";
            version = "n,b";
          };
          # -skipStartScreen: with mods, the "press SPACE" screen can hang.
          args = [
            "--launcher-skip"
            "-skipStartScreen"
          ];
          # A patch breaks RED4ext and CET until they catch up; Steam has no "never", so this defers it to launch.
          updateBehavior = "onLaunch";
        };
      };
    };
  };
}
