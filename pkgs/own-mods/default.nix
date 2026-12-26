{ runCommandLocal }:
runCommandLocal "own-mods-skill" { } ''
  mkdir -p $out/share/skills/own-mods
  cp -r ${./skill} $out/share/skills/own-mods/own-mods
''
