# Our own Palworld UE4SS mods, `mods` by folder name: each is its folder plus shared/, built only if its tests pass (README.md).
{
  lib,
  linkFarm,
  runCommandLocal,
  lua5_4,
}:
let
  build =
    name: src:
    runCommandLocal "pal-mod-${name}" { nativeBuildInputs = [ lua5_4 ]; } ''
      cp -r --no-preserve=mode ${src} mod
      cp --no-preserve=mode ${./shared}/*.lua mod/Scripts/
      export LOCALAPPDATA=$PWD/appdata
      mkdir -p "$LOCALAPPDATA/Pal/Saved"
      # UE4SS runs Lua 5.4.
      find mod ${./tests} -name '*.lua' -exec luac -p {} \;
      export LUA_PATH="${./tests}/?.lua;$PWD/mod/Scripts/?.lua"
      lua ${./tests}/shared.lua
      lua mod/test.lua "$PWD/mod"
      rm mod/test.lua
      touch mod/enabled.txt
      mv mod $out
    '';
  folders = lib.filterAttrs (_: type: type == "directory") (builtins.readDir ./mods);
  mods = lib.mapAttrs (name: _: build name (./mods + "/${name}")) folders;
in
(linkFarm "pal-mods" (mods // { template = build "template" ./template; }))
// {
  inherit mods;
}
