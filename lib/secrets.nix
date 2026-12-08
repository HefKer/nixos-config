{ lib, consts }:
rec {
  shared = ../secrets/shared.yaml;

  # sops-nix fails the build on a declared secret whose key is missing from its file, so such declarations test this first.
  hasKey = file: key: lib.hasInfix "\n${key}:" "\n${builtins.readFile file}";

  # A user-owned secret from shared.yaml, declared only once its key is there.
  sharedUserSecret =
    key:
    lib.mkIf (hasKey shared key) {
      sopsFile = shared;
      owner = consts.username;
    };
}
