{
  android-tools,
  baseline ? import ../../phone/baseline,
  lib,
  nmap,
  coreutils,
  gawk,
  gnugrep,
  jq,
  tailscale,
  symlinkJoin,
  writeShellApplication,
  writeText,
  writeTextDir,
}:
let
  # One line per managed setting: namespace, key, kind, value.
  baselineRows = lib.concatLists (
    lib.mapAttrsToList (
      ns:
      lib.mapAttrsToList (
        key: value:
        assert lib.assertMsg (lib.elem ns [
          "global"
          "secure"
          "system"
        ]) "phone baseline: ${ns} is not a settings namespace";
        if value ? contains then
          "${ns}\t${key}\tcontains\t${lib.concatStringsSep "," value.contains}"
        else
          "${ns}\t${key}\tis\t${value}"
      )
    ) (lib.mapAttrs (_: lib.filterAttrs (_: value: value != null)) baseline.settings)
  );
  baselineFile = writeText "phone-baseline.tsv" (lib.concatMapStrings (row: row + "\n") baselineRows);

  phone-connect = writeShellApplication {
    name = "phone-connect";
    runtimeInputs = [
      android-tools
      nmap
      coreutils
      gawk
      gnugrep
      jq
      tailscale
    ];
    text = builtins.readFile ./phone-connect.sh;
  };
  phone-set = writeShellApplication {
    name = "phone-set";
    runtimeInputs = [
      android-tools
      coreutils
      phone-connect
    ];
    text = builtins.readFile ./phone-set.sh;
  };
in
symlinkJoin {
  name = "phone";
  paths = [
    phone-connect
    phone-set
    (writeShellApplication {
      name = "phone-baseline";
      runtimeInputs = [
        android-tools
        coreutils
        phone-connect
        phone-set
      ];
      text = "baseline=${baselineFile}\n" + builtins.readFile ./phone-baseline.sh;
    })
    (writeShellApplication {
      name = "phone-context";
      runtimeInputs = [
        coreutils
        gawk
        jq
        tailscale
      ];
      text = builtins.readFile ./phone-context.sh;
    })
    (writeTextDir "share/skills/phone/phone/SKILL.md" (builtins.readFile ./SKILL.md))
  ];
}
