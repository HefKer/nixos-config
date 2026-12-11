{
  android-tools,
  baseline ? import ../../phone/baseline,
  lib,
  nmap,
  coreutils,
  findutils,
  iproute2,
  gawk,
  gnugrep,
  gnused,
  jq,
  tailscale,
  symlinkJoin,
  writeShellApplication,
  writeText,
  writeTextDir,
}:
let
  # The script passes keys to the phone's shell unquoted and splits rows on tabs and lists on commas, so the data is held to that here.
  baselineRow =
    ns: key: value:
    let
      plain = pattern: v: lib.isString v && builtins.match pattern v != null;
      row = kind: v: "${ns}\t${key}\t${kind}\t${v}\n";
    in
    assert lib.assertMsg (plain "[A-Za-z0-9_.]+" key)
      "phone baseline: ${ns}.${key} is not a settings key";
    if lib.isAttrs value && lib.attrNames value == [ "contains" ] then
      assert lib.assertMsg (lib.all (plain "[^,\t\n]+") value.contains)
        "phone baseline: ${ns}.${key}.contains takes strings without commas";
      row "contains" (lib.concatStringsSep "," value.contains)
    else
      assert lib.assertMsg (plain "[^\t\n]*" value)
        "phone baseline: ${ns}.${key} takes a string or { contains = [ ... ]; }";
      row "is" value;
  baselineFile =
    assert lib.assertMsg (lib.all
      (
        ns:
        lib.elem ns [
          "global"
          "secure"
          "system"
        ]
      )
      (lib.attrNames baseline.settings)
    ) "phone baseline: settings takes only global, secure and system";
    writeText "phone-baseline.tsv" (
      lib.concatStrings (
        lib.concatLists (
          lib.mapAttrsToList (
            ns: keys: lib.mapAttrsToList (baselineRow ns) (lib.filterAttrs (_: value: value != null) keys)
          ) baseline.settings
        )
      )
    );

  phone-connect = writeShellApplication {
    name = "phone-connect";
    runtimeInputs = [
      android-tools
      nmap
      coreutils
      findutils
      gawk
      gnugrep
      iproute2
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
      name = "phone-alarm";
      runtimeInputs = [
        android-tools
        coreutils
        gnugrep
        gnused
        phone-connect
      ];
      text = builtins.readFile ./phone-alarm.sh;
    })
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
