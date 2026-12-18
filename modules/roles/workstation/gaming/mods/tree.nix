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
  mkdir -p ${lib.concatMapStringsSep " " (r: "$out/${lib.escapeShellArg r}") roots}
  roots=(${lib.escapeShellArgs roots})
  owner=$TMPDIR/owner
  : >"$owner"
  ${lib.concatMapStrings (m: ''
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
    [ -d "$src" ] || { echo "${m.name}: no ${toString m.root} inside" >&2; exit 1; }
    (cd "$src" && find . -type f -printf '%P\n') | while IFS= read -r f; do
      top=''${f%%/*}
      ok=
      for r in "''${roots[@]}"; do [ "$top" = "$r" ] && ok=1; done
      [ -n "$ok" ] || { echo "${m.name} ships $f, outside the roots: ''${roots[*]}" >&2; exit 1; }
      if [ -e "$out/$f" ]; then
        cmp -s "$src/$f" "$out/$f" ||
          { echo "${m.name} and $(grep -F -x -A1 -- "$f" "$owner" | tail -1) ship different $f" >&2; exit 1; }
      else
        install -D -m 644 "$src/$f" "$out/$f"
        printf '%s\n%s\n' "$f" ${lib.escapeShellArg m.name} >>"$owner"
      fi
    done
  '') mods}
''
