# One directory merging the unpacked mod files; fails on a file outside the game's roots or one two mods ship differently.
{
  lib,
  runCommand,
  libarchive,
  file,
}:
{
  game,
  roots,
  mods,
}:
runCommand "mods-${game}" { nativeBuildInputs = [ libarchive ]; } ''
  set -euo pipefail
  roots=(${lib.escapeShellArgs roots})
  for r in "''${roots[@]}"; do mkdir -p "$out/$r"; done
  # Proton resolves paths case-insensitively, so clashes and roots compare lowercased.
  declare -A owner dirs
  ${lib.concatMapStrings (
    m:
    let
      name = lib.escapeShellArg m.name;
    in
    ''
      unpacked=$TMPDIR/unpacked
      rm -rf "$unpacked" && mkdir "$unpacked"
      bsdtar -xf ${
        file (
          builtins.intersectAttrs {
            name = null;
            hash = null;
            url = null;
            page = null;
          } m
        )
      } -C "$unpacked"
      src=$unpacked/${lib.escapeShellArg (if m.root == null then "" else m.root)}
      [ -d "$src" ] || { echo ${name}": no ${lib.escapeShellArg (toString m.root)} inside" >&2; exit 1; }
      link=$(find "$src" -type l -printf '%P\n' | head -1)
      [ -z "$link" ] || { echo ${name}" ships a symlink, $link" >&2; exit 1; }
      while IFS= read -r f; do
        top=''${f%%/*} dest=
        for r in "''${roots[@]}"; do [ "''${top,,}" = "''${r,,}" ] && dest=$r/''${f#*/}; done
        [ -n "$dest" ] && [ "$top" != "$f" ] || { echo ${name}" ships $f, outside the roots: ''${roots[*]}" >&2; exit 1; }
        key=''${dest,,} d=$dest
        while [[ $d == */* ]]; do
          d=''${d%/*} seen=''${dirs[''${d,,}]:-}
          [ -z "$seen" ] || [ "$seen" = "$d" ] || { echo ${name}" spells $seen as $d" >&2; exit 1; }
          dirs[''${d,,}]=$d
        done
        if [ -n "''${owner[$key]:-}" ]; then
          cmp -s "$src/$f" "$out/''${owner[$key]#*:}" ||
            { echo ${name}" and ''${owner[$key]%%:*} ship different $dest" >&2; exit 1; }
        else
          install -D -m 644 "$src/$f" "$out/$dest"
          owner[$key]=${name}:$dest
        fi
      done < <(cd "$src" && find . -type f -printf '%P\n')
    ''
  ) mods}
''
