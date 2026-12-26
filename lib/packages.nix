# The flake's packages: every pkgs/ entry that builds with `callPackage { }`, less the exclusions.
{ lib, pkgs }:
let
  excluded = {
    alarm = "needs store, the synced alarm folder";
    bind-palette = "needs kanataKeymap, the dotfiles' keymap";
    flake-update-check = "needs repo, the checkout it watches, and dms";
    gcal-alarms = "needs alarm built for the synced store, and urlFile, a sops secret";
    go-palette = "needs scripts, the dotfiles' scripts dir";
    health = "needs probes from its module";
    herdr-plugins-sync = "needs plugins from its module";
    kanata-misfires = "needs keymapDir, ports and defcfg from its module";
    memes = "needs library, sink and klipyKey from its module";
    mic-scenarios = "needs node, the host's interface input";
    mic-watch = "needs dms and the module's mic-voice";
    mod = "needs dir, the host's mod archive, lists and picks";
    mpv-anilist-updater = "needs tokenPath, a sops secret";
    sync-resolve = "needs folders, the synced folder list";
    tool-call-check = "needs port and models from its module";
    torrent-scan = "needs queue, downloads, keyFile and socks from its module";
    vencord-userplugins = "needs plugins, the vc-* flake inputs";
    voxtype-command = "needs dms, voxtype and voxtype-dictate from its module";
    voxtype-models = "an attrset of model files, not one package";
  };
  all = lib.mapAttrs' (
    entry: _:
    lib.nameValuePair (lib.removeSuffix ".nix" entry) (pkgs.callPackage (../pkgs + "/${entry}") { })
  ) (builtins.readDir ../pkgs);
  stale = lib.attrNames (removeAttrs excluded (lib.attrNames all));
in
assert lib.assertMsg (stale == [ ]) "lib/packages.nix excludes missing pkgs: ${toString stale}";
removeAttrs all (lib.attrNames excluded)
