{
  fetchurl,
  lib,
  makeWrapper,
  python3,
  quickshell,
  runtimeShell,
  # Draw the Wooting 60HE v2's split spacebar (left space, middle key, right space) instead of a 60%'s one.
  splitSpacebar ? false,
  # Each kanata instance's TCP port, for the viewer to follow the layer it's on.
  ports ? [ ],
  stdenvNoCC,
  systemd,
}:
let
  # keymap-drawer otherwise downloads this at draw time.
  layout = fetchurl {
    url = "https://raw.githubusercontent.com/qmk/qmk_firmware/4791cfae1af0bc15a0bd8417c5195bf482b87605/layouts/default/60_ansi/info.json";
    hash = "sha256-/nkxw7F2i69HlZqWA0M3v6ICWCVKenBr/QW4mQL2FWw=";
  };
  # datamodel-code-generator, a build dependency, is marked broken for capping isort below 9; drop once nixos-unstable has its 0.116.0
  keymapDrawerPython = python3.override {
    packageOverrides = _: prev: {
      datamodel-code-generator = prev.datamodel-code-generator.overridePythonAttrs (old: {
        pythonRelaxDeps = [ "isort" ];
        doCheck = false;
        meta = old.meta // {
          broken = false;
        };
      });
    };
  };
  python = python3.withPackages (ps: [ ps.pyyaml ]);
  qs = lib.getExe' quickshell "qs";
  # For the overlay, which starts the render service when the cache is missing.
  systemdBin = lib.makeBinPath [ systemd ];
in
stdenvNoCC.mkDerivation {
  pname = "kanata-keymap";
  version = "0.3.0";
  src = ./.;
  nativeBuildInputs = [ makeWrapper ];
  installPhase = ''
    install -Dm644 -t $out/share/kanata-keymap keymap_data.py follow.py
    install -Dm644 -t $out/share/kanata-keymap/overlay overlay/*.qml
    makeWrapper ${lib.getExe python} $out/bin/kanata-keymap-render \
      --add-flags $out/share/kanata-keymap/keymap_data.py \
      --set KEYMAP_DRAWER ${lib.getExe' keymapDrawerPython.pkgs.keymap-drawer "keymap"} \
      --set KEYMAP_LAYOUT ${layout}${lib.optionalString splitSpacebar " --set KEYMAP_SPLIT 1"}
    makeWrapper ${lib.getExe python} $out/bin/kanata-keymap-follow \
      --add-flags "$out/share/kanata-keymap/follow.py ${lib.concatMapStringsSep " " toString ports}"
    # An open overlay answers IPC and closes; --no-duplicate stops a press landing before it answers from starting a second.
    cat >$out/bin/kanata-keymap <<EOF
    #!${runtimeShell}
    usage="Usage: kanata-keymap
    Toggles the keymap overlay: opens it, or closes an open one. In it, a number
    key picks a layer and / searches. kanata-keymap-render redraws its images."
    case "\''${1-}" in
      "") ;;
      -h | --help) echo "\$usage"; exit 0 ;;
      *) echo "\$usage" >&2; exit 2 ;;
    esac
    export PATH=${systemdBin}:\$PATH
    export KANATA_KEYMAP_FOLLOW=$out/bin/kanata-keymap-follow
    overlay=$out/share/kanata-keymap/overlay
    ${qs} -p \$overlay ipc call kanataKeymap toggle 2>/dev/null ||
      exec ${qs} -p \$overlay --no-duplicate --daemonize
    EOF
    chmod +x $out/bin/kanata-keymap
  '';
  meta.mainProgram = "kanata-keymap";
}
