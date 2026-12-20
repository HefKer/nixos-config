# mods-backup DEST CONFIG...: a dated tarball in DEST of each game's settings-glob files, owned dirs, vanilla saves and the game's config-glob files in its prefix, no caches.
shopt -s nullglob
dest=$1
shift
stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT

for cfg in "$@"; do
  get() { jq -r "$1" "$cfg"; }
  game=$(get .game) base=$(get .base) prefix=$(get .prefix)
  mapfile -t globs < <(jq -r '.settings[]' "$cfg")
  for dir in "$base"/*/; do
    sel=$(basename "$dir")
    [ -d "$dir/upper" ] || continue
    while IFS= read -r f; do
      for g in "${globs[@]}"; do
        # shellcheck disable=SC2053 # $g is a glob on purpose
        if [[ ${f,,} == ${g,,} ]]; then
          install -D -m 644 "$dir/upper/$f" "$stage/$game/$sel/settings/$f"
          break
        fi
      done
    done < <(cd "$dir/upper" && find . -type f -printf '%P\n')
    [ ! -d "$dir/owned" ] || { mkdir -p "$stage/$game/$sel" && cp -a "$dir/owned" "$stage/$game/$sel/owned"; }
  done
  while IFS=$'\t' read -r in path; do
    case $in in
    prefix) real=$prefix/pfx/$path ;;
    home) real=$HOME/$path ;;
    esac
    [ ! -e "$real" ] || { mkdir -p "$stage/$game/vanilla/$in/$(dirname "$path")" && cp -a "$real" "$stage/$game/vanilla/$in/$path"; }
  done < <(jq -r '.owned[] | select(.save) | [.in, .path] | @tsv' "$cfg")
  # Each config glob is searched from its literal leading dirs only, not the whole prefix.
  while IFS= read -r g; do
    lit=${g%%[*?[]*}
    root=$prefix/pfx
    [[ $lit != */* ]] || root=$root/${lit%/*}
    [ -d "$root" ] || continue
    while IFS= read -r f; do
      rel=${f#"$prefix/pfx/"}
      # shellcheck disable=SC2053 # $g is a glob on purpose
      if [[ $rel == $g ]]; then
        install -D -m 644 "$f" "$stage/$game/config/$rel"
      fi
    done < <(find "$root" -type f)
  done < <(jq -r '.config[]' "$cfg")
done

mkdir -p "$dest"
tar --zstd -C "$stage" -cf "$dest/$(date +%Y%m%d-%H%M%S).tar.zst" .
old=("$dest"/*.tar.zst)
[ ${#old[@]} -le 14 ] || rm -f "${old[@]:0:${#old[@]}-14}"
