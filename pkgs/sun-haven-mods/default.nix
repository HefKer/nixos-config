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
      stub() { mcs -nowarn:414 -target:library -out:"$1.dll" "''${@:3}" "$2"; }
      stub UnityEngine ${./standin}/UnityEngine.cs
      stub UnityEngine.UI ${./standin}/UnityEngine.UI.cs -r:UnityEngine.dll
      stub Unity.TextMeshPro ${./standin}/TextMeshPro.cs -r:UnityEngine.dll -r:UnityEngine.UI.dll
      stub PSS.Database ${./standin}/PSS.Database.cs -r:UnityEngine.dll
      stub ZeroFormatter ${./standin}/ZeroFormatter.cs
      stub SunHaven.Core ${./standin}/SunHaven.cs -r:UnityEngine.dll -r:UnityEngine.UI.dll -r:Unity.TextMeshPro.dll -r:PSS.Database.dll -r:ZeroFormatter.dll
      refs="-r:UnityEngine.dll -r:UnityEngine.UI.dll -r:Unity.TextMeshPro.dll -r:PSS.Database.dll -r:ZeroFormatter.dll -r:SunHaven.Core.dll -r:BepInEx.dll -r:0Harmony.dll"
      # A shared data file goes into the mods whose own code names it.
      data=$(for f in ${./shared}/*.txt; do grep -rqF "\"$(basename $f)\"" ${src} && echo "-resource:$f,$(basename $f)"; done || true)
      mcs -warnaserror -optimize -target:library -out:${name}.dll $refs $data $(find ${src} -name '*.txt' -printf '-resource:%p,%f ') \
        $(find ${./shared} -name '*.cs' ! -name Testing.cs) $(find ${src} -name '*.cs' ! -name Test.cs)
      mcs -out:test.exe $refs -r:${name}.dll ${./shared}/Testing.cs ${src}/Test.cs
      cp ${./shared}/recipes.txt .
      mono test.exe
      install -Dm644 -t $out ${name}.dll
    '';
  folders = lib.filterAttrs (_: type: type == "directory") (builtins.readDir ./mods);
  mods = lib.mapAttrs (name: _: build name (./mods + "/${name}")) folders;
in
linkFarm "sun-haven-mods" mods // { inherit mods bepinex; }
