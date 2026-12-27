# Our own Sun Haven BepInEx plugins, `mods` by folder name: each compiles against standin/ and is built only if its tests pass (README.md).
{
  lib,
  linkFarm,
  runCommandLocal,
  fetchzip,
  mono,
}:
let
  # The version the mod list's loader pack carries.
  bepinex = fetchzip {
    url = "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip";
    hash = "sha256-p8+85CO16Ofz69JTcF9Bm8uho1SbMlMpZgUpioNKLqM=";
    stripRoot = false;
  };
  build =
    name: src:
    runCommandLocal "sun-haven-mod-${name}" { nativeBuildInputs = [ mono ]; } ''
      export HOME=$PWD
      cp ${bepinex}/BepInEx/core/*.dll .
      mcs -target:library -out:UnityEngine.dll ${./standin}/UnityEngine.cs
      mcs -nowarn:414 -target:library -out:SunHaven.Core.dll -r:UnityEngine.dll ${./standin}/SunHaven.cs
      refs="-r:UnityEngine.dll -r:SunHaven.Core.dll -r:BepInEx.dll -r:0Harmony.dll"
      mcs -warnaserror -optimize -target:library -out:${name}.dll $refs ${src}/${name}.cs
      mcs -out:test.exe $refs -r:${name}.dll ${src}/Test.cs
      mono test.exe
      install -Dm644 -t $out ${name}.dll
    '';
  folders = lib.filterAttrs (_: type: type == "directory") (builtins.readDir ./mods);
  mods = lib.mapAttrs (name: _: build name (./mods + "/${name}")) folders;
in
linkFarm "sun-haven-mods" mods // { inherit mods bepinex; }
