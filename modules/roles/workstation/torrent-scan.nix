{
  config,
  lib,
  pkgs,
  consts,
  ...
}:
let
  cfg = config.custom.roles.workstation;
  downloads = config.services.qbittorrent.serverConfig.BitTorrent.Session.DefaultSavePath;
  spool = "${downloads}/.scan";
  queue = "${spool}/queue";
  secrets = ../../../secrets/shared.yaml;
  hasKey = lib.hasInfix "\nvirustotal-api-key:" "\n${builtins.readFile secrets}";

  torrentScan = pkgs.callPackage ../../../pkgs/torrent-scan {
    inherit queue downloads;
    keyFile = "/run/secrets/virustotal-api-key";
    socks = "${config.vpnNamespaces.proton.namespaceAddress}:1080";
  };

  # Runs as qbittorrent inside its sandbox, so it only hands the path over; the job appears whole through a rename.
  onFinished = pkgs.writeShellScript "torrent-finished" ''
    name=$(${pkgs.coreutils}/bin/date +%s%N)-$$
    printf '%s\n' "$1" > ${spool}/tmp/"$name"
    ${pkgs.coreutils}/bin/mv ${spool}/tmp/"$name" ${queue}/"$name"
  '';
in
{
  config = lib.mkIf cfg.enable {
    services.clamav.updater.enable = true;

    # Declared only once the key is in shared.yaml, as a missing key fails the build.
    sops.secrets.virustotal-api-key = lib.mkIf hasKey {
      sopsFile = secrets;
      owner = consts.username;
    };

    services.qbittorrent.serverConfig.AutoRun = {
      enabled = true;
      program = "${onFinished} \"%F\"";
    };

    environment.systemPackages = [ torrentScan ];

    systemd = {
      tmpfiles.settings.torrent-scan = lib.genAttrs [ spool queue "${spool}/tmp" ] (_: {
        d = {
          mode = "0775";
          user = "qbittorrent";
          group = "qbittorrent";
        };
      });

      user = {
        services.torrent-scan = {
          description = "Scan finished torrents with ClamAV and VirusTotal";
          serviceConfig = {
            Type = "oneshot";
            ExecStart = lib.getExe torrentScan;
            Nice = 10;
          };
        };
        paths.torrent-scan = {
          wantedBy = [ "graphical-session.target" ];
          pathConfig.DirectoryNotEmpty = queue;
        };
      };
    };
  };
}
