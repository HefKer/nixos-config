# Plain data, also read by checks/: a host builds only the folder rows whose peers include it.
let
  workstations = [
    "desktop"
    "lenovo"
  ];
  staggered = days: {
    type = "staggered";
    maxAgeDays = days;
  };
  trashcan = days: {
    type = "trashcan";
    maxAgeDays = days;
  };
in
{
  # Peers dial each other here, over Tailscale only.
  port = 22000;
  tailnet = "tail827fb7.ts.net";

  # Device IDs are public keys; a peer named after a host is that host, also dialled at <dnsName>.<tailnet> (dnsName defaults to its name). Read one with `nix run nixpkgs#syncthing -- device-id`.
  peers = {
    desktop = {
      id = "GTGPGV7-IG4TW7R-SNXTIVC-ZWFKAAE-WDEMBKF-CFXT7NX-HT7ITHX-VAHQSA5";
      address = "100.75.119.89";
    };
    lenovo = {
      id = "B6QRXT2-62YMLWX-TVMBC6L-ZTJIDRT-MLI6GFD-NK6PXWR-WLNYBKK-WUNWHQI";
      address = "100.90.76.120";
    };
    phone = {
      id = "32NQBTH-U4ZQR7J-EA5YTDY-Y3LJ5QH-S3KPBG6-ZRE74KW-Y2DOA6W-JZNNZA4";
      address = "100.87.103.16";
      # Its tailnet machine name isn't "phone"; renaming it there would let this line go.
      dnsName = null;
    };
  };

  # Folder IDs must match on every peer; changing one orphans the folder.
  folders = {
    Projects = {
      id = "qcgdf-fxdnt";
      path = "01-Projects";
      peers = workstations;
      versioning = staggered 90;
    };
    Areas = {
      id = "vsjrm-wazna";
      path = "02-Areas";
      peers = workstations;
      versioning = staggered 90;
    };
    Resources = {
      id = "el7ue-cpyvj";
      path = "03-Resources";
      peers = workstations;
      versioning = staggered 90;
    };
    Archive = {
      id = "em9ys-geh2a";
      path = "04-Archive";
      peers = workstations;
      versioning = trashcan 90;
      exclude = [ "(?d).smart-env" ];
    };
    polaris = {
      id = "yfobb-xze03";
      path = "polaris";
      peers = workstations ++ [ "phone" ];
      versioning = staggered 90;
      ignorePerms = true;
      exclude = [ "(?d).obsidian/workspace*" ];
    };
    csa-polaris = {
      id = "2yp7g-btpu3";
      path = "csa-polaris";
      peers = workstations;
      versioning = staggered 90;
    };
    nixos = {
      id = "qx9dv-ea6wq";
      path = "nixos";
      peers = workstations;
      versioning = trashcan 14;
      exclude = [
        "*.bak*"
        "// DMS writes this host's monitor layout here"
        "/dots/niri/.config/niri/dms/outputs.kdl"
        "(?d)/dots/niri/.config/niri/config.kdl.backup*"
        "(?d)/dots/DankMaterialShell/.config/DankMaterialShell/.firstlaunch"
        "(?d)/dots/DankMaterialShell/.config/DankMaterialShell/.changelog-*"
        "// lidAwake, soundboard, micStatus, alarms, attention and claudeLimits are local plugins kept in git, not clones"
        "!/dots/DankMaterialShell/.config/DankMaterialShell/plugins/lidAwake"
        "!/dots/DankMaterialShell/.config/DankMaterialShell/plugins/soundboard"
        "!/dots/DankMaterialShell/.config/DankMaterialShell/plugins/micStatus"
        "!/dots/DankMaterialShell/.config/DankMaterialShell/plugins/alarms"
        "!/dots/DankMaterialShell/.config/DankMaterialShell/plugins/attention"
        "!/dots/DankMaterialShell/.config/DankMaterialShell/plugins/claudeLimits"
        "// DMS plugin clones: not deletable, re-cloning isn't free"
        "/dots/DankMaterialShell/.config/DankMaterialShell/plugins"
        "// fish universal variables hold machine-local paths"
        "/dots/fish/.config/fish/fish_variables"
      ];
    };
    dev = {
      id = "zgaqy-fpma6";
      path = "dev";
      peers = workstations;
      versioning = trashcan 14;
    };
    Pictures = {
      id = "p9fxe-rffiz";
      path = "Pictures";
      peers = workstations;
      versioning = trashcan 90;
    };
    Memes = {
      id = "qrohy-2id38";
      path = "memes";
      peers = workstations;
      versioning = trashcan 90;
    };
    "Phone Images" = {
      id = "zoktz-z7nsz";
      path = "Phone";
      peers = [
        "desktop"
        "phone"
      ];
      versioning = trashcan 90;
      ignorePerms = true;
    };
    # ROMs with their battery saves beside them; versioned so a corrupted save can be rolled back.
    Games = {
      id = "gg5k3-gupgx";
      path = "games";
      peers = workstations ++ [ "phone" ];
      versioning = staggered 30;
      ignorePerms = true;
    };
    # One file per alarm, read by the alarm command on each host.
    alarms = {
      id = "ha1jq-rn4g0";
      path = ".local/state/alarms";
      peers = workstations;
      # A dismiss should stop the other host's ring within a second or two, not after Syncthing's default 10 s batching.
      watcherDelay = 1;
    };
    Downloads = {
      id = "yftau-peu5g";
      path = "Downloads";
      peers = workstations;
    };

    # Transcripts, nested in .claude (which ignores the path) so conflict copies are kept, not dropped as app state.
    ".claude projects" = {
      id = "j2elg-en973";
      path = ".claude/projects";
      peers = workstations;
    };

    # App-state folders: only the named paths sync.
    ".claude" = {
      id = "awqza-4tmhz";
      path = ".claude";
      peers = workstations;
      syncOnly = [
        "sessions"
        "file-history"
        "plugins/installed_plugins.json"
        "plugins/known_marketplaces.json"
        "skills"
        "settings.json"
      ];
    };
    # The hulio account's pair of the two above; settings.json is merged at launch on each host, so only the override syncs.
    ".claude-hulio projects" = {
      id = "3uvis-hcvkx";
      path = ".claude-hulio/projects";
      peers = workstations;
    };
    ".claude-hulio" = {
      id = "tkly4-c85ww";
      path = ".claude-hulio";
      peers = workstations;
      syncOnly = [
        "sessions"
        "file-history"
        "plugins/installed_plugins.json"
        "plugins/known_marketplaces.json"
        "settings.override.json"
      ];
    };
    ".local qutebrowser" = {
      id = "jmvq4-pxakp";
      path = ".local/share/qutebrowser";
      peers = workstations;
      syncOnly = [ "sessions" ];
      # Each host writes its own open tabs here on quit; synced, the last host to quit overwrote the other's.
      exclude = [ "/sessions/default.yml" ];
    };
  };
}
