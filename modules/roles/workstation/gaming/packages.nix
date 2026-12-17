{
  config,
  lib,
  pkgs,
  inputs,
  ...
}:
let
  cfg = config.custom.roles.workstation.gaming;
in
{
  imports = [ inputs.nix-flatpak.nixosModules.nix-flatpak ];

  config = lib.mkIf cfg.enable {
    # Per-game Steam settings (env, wrappers, args, update behaviour, Proton) live in steam-config.nix.
    services = {
      flatpak = {
        enable = true;
        packages = [ "com.usebottles.bottles" ];
        # Read-only, so a game installed from a download can't tamper with the other downloads.
        overrides."com.usebottles.bottles".Context.filesystems = [
          "${config.services.qbittorrent.serverConfig.BitTorrent.Session.DefaultSavePath}:ro"
        ];
        # Nothing else updates the flatpaks.
        update.onActivation = true;
      };

      sunshine = {
        enable = true;
        autoStart = false;
        capSysAdmin = true; # only needed for Wayland -- omit this when using with Xorg
        # Stream over Tailscale only (ports opened on tailscale0 below); flip to true for LAN clients.
        openFirewall = false;
      };
    };

    programs = {
      gamemode.enable = true;

      steam = {
        enable = true;
        gamescopeSession.enable = true;

        # Set here, not systemPackages: this wrapping is what lets protontricks see extraCompatPackages below.
        protontricks.enable = true;

        extraCompatPackages = with pkgs; [ proton-ge-bin ];
      };
      # to execute appimage games via steam
      appimage = {
        enable = true;
        binfmt = true;
      };
    };

    # Tailscale SSH is answered inside tailscaled, but Sunshine's ports go through the NixOS firewall; offsets mirror the module's.
    networking.firewall.interfaces.${config.services.tailscale.interfaceName} =
      let
        sunshinePorts = map (offset: config.services.sunshine.settings.port + offset);
      in
      {
        allowedTCPPorts = sunshinePorts [
          (-5)
          0
          1
          21
        ];
        allowedUDPPorts = sunshinePorts [
          9
          10
          11
          13
          21
        ];
      };

    # nix-flatpak's unit only orders after multi-user.target, so its first run at boot can race DNS.
    systemd.services.flatpak-managed-install = {
      wants = [ "network-online.target" ];
      after = [ "network-online.target" ];
    };

    # No modalias, so it's never autoloaded; Wine/Proton falls back to fsync without /dev/ntsync.
    boot.kernelModules = [ "ntsync" ];

    # nix-gaming tracks osu releases within a day; nixpkgs lags by weeks.
    nixpkgs.overlays = [
      inputs.nix-gaming.overlays.default
      # 11-19 fixed FSR 4 frame generation and replaced the broken 11-18; nixpkgs still ships 11-16.
      (_: prev: {
        proton-ge-bin =
          let
            version = "GE-Proton11-19";
          in
          if lib.versionOlder (lib.removePrefix "GE-Proton" prev.proton-ge-bin.version) "11-19" then
            # mkProtonBinDerivation consumes `variants`, so the x86_64 src and toolName are overridden directly.
            prev.proton-ge-bin.overrideAttrs {
              inherit version;
              toolName = "${version}-x86_64";
              src = prev.fetchzip {
                url = "https://github.com/GloriousEggroll/proton-ge-custom/releases/download/${version}/${version}-x86_64.tar.gz";
                hash = "sha256-Q4C1QvTd1Smnn4cisDpKZkmldcCVGdcdCBLLwsbTXr0=";
              };
            }
          else
            throw "nixpkgs' proton-ge-bin is now ${prev.proton-ge-bin.version}: drop the GE-Proton11-19 override in gaming/packages.nix";
      })
    ];

    environment.systemPackages = with pkgs; [
      # Gaming utils/deps
      mangohud
      wine
      me3
      limo # native mod manager; its desktop file takes Nexus's nxm:// "Mod Manager Download" links

      # osu-stable deps
      zenity
      desktop-file-utils
      cabextract

      # Games
      (osu-lazer-bin.override {
        gmrun_enable = false; # gamemoderun's LD_PRELOAD aborts bwrap on exit (FeralInteractive/gamemode#577)
        # nix-gaming's 64/44100 (1.3 ms) dragged the whole M2 graph down with it and went robotic once the 280 Hz monitor added load.
        pipewire_latency = "256/48000";
      })
      osu-stable # self-installing wine/proton wrapper; first run downloads ~400MB

      # Game launchers
      lutris
      heroic # Epic/GOG/Amazon
      cemu
      mgba # GB/GBC/GBA
      melonds # DS
      # https://www.protondb.com/ to verify if games run on loonix
      (prismlauncher.override {
        # Add binary required by some mod
        additionalPrograms = [ ffmpeg ];

        # Change Java runtimes available to Prism Launcher
        jdks = [
          graalvmPackages.graalvm-ce
          (zulu8.override { gtkSupport = false; }) # gtk2 deprecated; MC uses LWJGL, not Swing GTK L&F
          zulu17
          zulu
        ];
      })
    ];

    # mGBA's shaders at a path stable across updates, which its config.ini in the dotfiles names.
    environment.pathsToLink = [ "/share/mgba" ];

    # Steam's wrapper assigns STEAM_EXTRA_COMPAT_TOOLS_PATHS itself, overriding sessionVariables, so it isn't set here.
  };
}
