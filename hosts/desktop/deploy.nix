{
  config,
  lib,
  secrets,
  ...
}:
let
  hasSigningKey = secrets.hasKey ../../secrets/desktop.yaml "nix-signing-key";
in
{
  # Runs aarch64 binaries through QEMU, so this machine builds the Pi's SD image and its rebuilds.
  boot.binfmt.emulatedSystems = [ "aarch64-linux" ];

  # Signs every path built here from then on, which is what lets a headless host accept one over `--target-host`; its public half is consts.nixSigningPublicKey.
  sops.secrets = lib.optionalAttrs hasSigningKey { nix-signing-key = { }; };
  nix.settings = lib.optionalAttrs hasSigningKey {
    secret-key-files = [ config.sops.secrets.nix-signing-key.path ];
  };
}
