# Every mod file once under archive/<sha256>/ with its record.json, the dir to back up; also in the store under a GC root.
shopt -s nullglob
archive=$MOD_DIR/archive
roots=$MOD_DIR/roots
appname=(-H "Application-Name: mod" -H "Application-Version: 1")

die() {
  echo "mod: $*" >&2
  exit 1
}

usage() {
  cat >&2 <<'EOF2'
mod fetch SOURCE [--from PAGE] [--name NAME]   archive a mod file and print its Nix entry
mod restore                                    re-add every archived file to the Nix store
mod list                                       one line per archived file
SOURCE: a GitHub release asset or Thunderstore /package/download/ URL; a Nexus file as an nxm:// link,
  a nexusmods.com URL with file_id, or nexus:GAME/MOD/FILE; a Workshop item URL or workshop:ID; any
  https URL; or a local file or directory, e.g. a hand download (--from names the page it came from).
EOF2
  exit 2
}

# Store names allow only [A-Za-z0-9+._?=-] and can't start with a dot.
storename() {
  local n
  n=$(printf '%s' "$1" | tr -c 'A-Za-z0-9+._?=-' _)
  [[ $n == .* ]] && n=_$n
  printf '%s' "$n"
}

nexus_gql() {
  curl -fsS https://api.nexusmods.com/v2/graphql "${appname[@]}" -H 'content-type: application/json' \
    -d "$(jq -nc --arg q "$1" --argjson v "$2" '{query: $q, variables: $v}')"
}

nexus_key() {
  if [ -n "${NEXUS_API_KEY:-}" ]; then
    printf '%s' "$NEXUS_API_KEY"
  elif [ -r "$NEXUS_API_KEY_FILE" ]; then
    cat "$NEXUS_API_KEY_FILE"
  fi
}

# Sets the record fields for Nexus file $3 of mod $2 in game $1, from the keyless v2 API.
nexus_meta() {
  local game=$1 modid=$2 fileid=$3 gid info file
  gid=$(nexus_gql 'query($d:String!){game(domainName:$d){id}}' "$(jq -nc --arg d "$game" '{d:$d}')" |
    jq -er '.data.game.id') || die "no Nexus game $game"
  info=$(nexus_gql 'query($m:ID!,$g:ID!){mod(modId:$m,gameId:$g){name} modFiles(modId:$m,gameId:$g){fileId name version uri detectedFileExtension category}}' \
    "$(jq -nc --arg m "$modid" --arg g "$gid" '{m:$m,g:$g}')")
  file=$(jq -c --argjson f "$fileid" '.data.modFiles[] | select(.fileId == $f)' <<<"$info")
  [ -n "$file" ] || die "Nexus mod $game/$modid has no file $fileid"
  source=nexus mod=$modid fid=$fileid
  title=$(jq -r '.data.mod.name' <<<"$info")
  version=$(jq -r '.version' <<<"$file")
  # Newer uploads have a CDN path for a uri, so their name is built from the title, file id and extension.
  name=$(jq -r 'if (.uri | contains("/")) then "\(.name)-\(.fileId)" + (if .detectedFileExtension then ".\(.detectedFileExtension)" else "" end) else .uri end' <<<"$file")
  page="https://www.nexusmods.com/$game/mods/$modid?tab=files&file_id=$fileid"
  [ "$(jq -r .category <<<"$file")" != REMOVED ] || echo "mod: Nexus lists $name as removed" >&2
}

# Downloads Nexus file $3 of mod $2 in game $1 to $tmp/dl; $4 is an nxm:// link's query, which a free account needs.
nexus_download() {
  local key q link
  key=$(nexus_key)
  [ -n "$key" ] || die "a Nexus download needs an API key (NEXUS_API_KEY or $NEXUS_API_KEY_FILE); without Premium, also the nxm:// link from the site's Mod Manager Download button. Or download it by hand and run: mod fetch FILE --from '$page'"
  q=$(sed -E 's/(^|&)user_id=[^&]*//g; s/^&//' <<<"$4")
  link=$(curl -fsS "${appname[@]}" -H "apikey: $key" \
    "https://api.nexusmods.com/v1/games/$1/mods/$2/files/$3/download_link.json${q:+?$q}" | jq -er '.[0].URI') ||
    die "Nexus refused the download link (free accounts need a fresh nxm:// link)"
  curl -fsSL --retry 3 -o "$tmp/dl" "${link// /%20}"
}

# Sets the record fields for Workshop item $1, from the keyless Steam web API.
workshop_meta() {
  local d
  d=$(curl -fsS https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/ \
    -d itemcount=1 -d "publishedfileids[0]=$1" | jq -ce '.response.publishedfiledetails[0] | select(.result == 1)') ||
    die "no Workshop item $1"
  source=workshop mod=$1 fid=$(jq -r .hcontent_file <<<"$d")
  game=$(jq -r .consumer_app_id <<<"$d")
  title=$(jq -r .title <<<"$d")
  version=$(jq -r .time_updated <<<"$d")
  name=workshop-$game-$1-$version.tar
  page="https://steamcommunity.com/sharedfiles/filedetails/?id=$1"
}

# Packs directory $1 into $tmp/dl, byte-identical for identical contents.
pack() {
  tar --sort=name --mtime=@0 --owner=0 --group=0 --numeric-owner --format=gnu -C "$1" -cf "$tmp/dl" .
}

# Names what a Palworld package in directory $1 says it depends on; authors leave some out, so the page has the last word.
dependencies() {
  local deps
  [ -f "$1/Info.json" ] || return 0
  deps=$(jq -r '.Dependencies // [] | join(", ")' "$1/Info.json" 2>/dev/null) || {
    echo "mod: can't read the dependencies in Info.json; check the mod's page" >&2
    return 0
  }
  echo "mod: Info.json lists dependencies: ${deps:-none}; check the mod's page for others" >&2
}

# Sets the record fields from SOURCE ($1); url is set only for a source whose URL always serves these bytes.
resolve() {
  local s=$1 re
  source=url game='' mod='' fid='' version='' title='' url='' page='' name='' nxq=''
  re='^https://github\.com/([^/]+/[^/]+)/releases/download/([^/]+)/([^/?#]+)$'
  if [[ $s =~ $re ]]; then
    source=github mod=${BASH_REMATCH[1]} version=${BASH_REMATCH[2]} name=${BASH_REMATCH[3]} url=$s
    page="https://github.com/$mod/releases/tag/$version"
    return
  fi
  re='^https://thunderstore\.io/package/download/([^/]+)/([^/]+)/([^/]+)/?$'
  if [[ $s =~ $re ]]; then
    source=thunderstore mod=${BASH_REMATCH[1]}/${BASH_REMATCH[2]} version=${BASH_REMATCH[3]} url=$s
    name=${BASH_REMATCH[1]}-${BASH_REMATCH[2]}-$version.zip
    page="https://thunderstore.io/package/${BASH_REMATCH[1]}/${BASH_REMATCH[2]}/"
    return
  fi
  re='^nxm://([^/]+)/mods/([0-9]+)/files/([0-9]+)\??(.*)$'
  if [[ $s =~ $re ]]; then
    game=${BASH_REMATCH[1]} nxq=${BASH_REMATCH[4]}
    nexus_meta "$game" "${BASH_REMATCH[2]}" "${BASH_REMATCH[3]}"
    return
  fi
  re='^https://(www\.)?nexusmods\.com/([^/]+)/mods/([0-9]+)'
  if [[ $s =~ $re ]]; then
    game=${BASH_REMATCH[2]}
    local m=${BASH_REMATCH[3]} f
    f=$(grep -oP '[?&]file_id=\K[0-9]+' <<<"$s") || die "name the file: add ?tab=files&file_id=N from the file's Files-tab link to $s"
    nexus_meta "$game" "$m" "$f"
    return
  fi
  re='^nexus:([^/]+)/([0-9]+)/([0-9]+)$'
  if [[ $s =~ $re ]]; then
    game=${BASH_REMATCH[1]}
    nexus_meta "$game" "${BASH_REMATCH[2]}" "${BASH_REMATCH[3]}"
    return
  fi
  re='^(https://steamcommunity\.com/(sharedfiles|workshop)/filedetails/\?(.*&)?id=|workshop:)([0-9]+)'
  if [[ $s =~ $re ]]; then
    workshop_meta "${BASH_REMATCH[4]}"
    return
  fi
  [[ $s == https://* ]] || die "not a source mod knows: $s"
  [[ $s != https://github.com/*/releases/latest/* ]] || die "pin a release: use the asset's /releases/download/TAG/ URL"
  url=$s page=$s
  name=$(basename "${s%%[?#]*}")
}

# Identifies a hand-downloaded Nexus file by its md5, which the keyless v2 API indexes.
nexus_by_md5() {
  local hits
  hits=$(nexus_gql 'query($m:[String!]!){fileHashes(md5s:$m){modFile{fileId modId game{domainName}}}}' \
    "$(jq -nc --arg m "$(md5sum "$1" | cut -d' ' -f1)" '{m:[$m]}')" |
    jq -c '[.data.fileHashes[]?.modFile | select(. != null)] | unique')
  [ "$(jq length <<<"$hits")" = 1 ] || return 1
  game=$(jq -r '.[0].game.domainName' <<<"$hits")
  nexus_meta "$game" "$(jq -r '.[0].modId' <<<"$hits")" "$(jq -r '.[0].fileId' <<<"$hits")"
}

fetch() {
  local src='' from='' rename=''
  while (($#)); do
    case $1 in
      --from) from=${2?--from needs a page}; shift 2 ;;
      --name) rename=${2?--name needs a name}; shift 2 ;;
      -*) usage ;;
      *) [ -z "$src" ] || usage; src=$1; shift ;;
    esac
  done
  [ -n "$src" ] || usage

  mkdir -p "$archive" "$roots"
  tmp=$(mktemp -d "$archive/.fetch-XXXXXX")
  trap 'rm -rf "$tmp"' EXIT

  if [ -e "$src" ]; then
    local path
    path=$(realpath "$src")
    if [ -n "$from" ]; then
      resolve "$from"
    elif [ -f "$path" ] && nexus_by_md5 "$path"; then
      echo "mod: Nexus knows this file as $page" >&2
    else
      source=local game='' mod='' fid='' version='' title='' url='' page='' name=''
    fi
    # A hand download only matches a pinned URL's bytes when it is that release asset; a page's name isn't the file's.
    [[ $source == github || $source == thunderstore ]] && [ -f "$path" ] || url=''
    [ "$source" != url ] || name=''
    if [ -d "$path" ]; then
      pack "$path"
      dependencies "$path"
      [ -n "$name" ] || name=$(basename "$path").tar
    else
      cp "$path" "$tmp/dl"
      [ -n "$name" ] || name=$(basename "$path")
    fi
  else
    [ -z "$from" ] || die "--from is for a local file"
    resolve "$src"
    case $source in
      nexus) nexus_download "$game" "$mod" "$fid" "$nxq" ;;
      workshop)
        # Its own HOME, as in tml-packs: steamcmd given the real one rewrites the Steam client's library list.
        # Kept between runs, since steamcmd re-downloads itself into an empty one; outside /tmp, which steam-run hides.
        local sc=${XDG_CACHE_HOME:-$HOME/.cache}/mod/steamcmd
        local item=$sc/steamapps/workshop/content/$game/$mod
        mkdir -p "$sc"
        # steamcmd failing leaves an earlier run's copy in place, which would be archived as this version.
        rm -rf -- "${item:?}"
        HOME=$sc/home steamcmd +force_install_dir "$sc" +login anonymous \
          +workshop_download_item "$game" "$mod" +quit >&2 || true
        if [ ! -d "$item" ]; then
          echo "mod: anonymous steamcmd can't download app $game's items; asking Steam, which subscribes you to it" >&2
          item=$(steam-item "$STEAM_API" "$game" "$mod" "$version") ||
            die "Steam didn't deliver the item either; subscribe at $page, then run: mod fetch STEAM_LIBRARY/steamapps/workshop/content/$game/$mod --from '$page'"
        fi
        pack "$item"
        dependencies "$item"
        ;;
      *) curl -fsSL --retry 3 -o "$tmp/dl" "$src" ;;
    esac
  fi
  if [ -n "$rename" ]; then name=$rename; fi
  [ -n "$name" ] || die "can't tell the file's name; pass --name"

  local hex sri dir store
  hex=$(sha256sum "$tmp/dl" | cut -d' ' -f1)
  sri=sha256-$(tr a-f A-F <<<"$hex" | basenc --base16 -d | base64 -w0)
  dir=$archive/$hex
  local original=$name
  if [ -f "$dir/record.json" ]; then
    name=$(jq -r .name "$dir/record.json")
    original=$(jq -r .original "$dir/record.json")
    echo "mod: already archived as $name" >&2
  else
    name=$(storename "$name")
    mkdir -p "$dir"
    mv "$tmp/dl" "$dir/$name"
    chmod 444 "$dir/$name"
  fi
  # Kept as first recorded, except that a hand download's record gains the ids a later --from names.
  if [ ! -f "$dir/record.json" ] || { [ "$(jq -r .source "$dir/record.json")" = local ] && [ "$source" != local ]; }; then
    jq -n --arg name "$name" --arg original "$original" --arg hash "$sri" --arg source "$source" \
      --arg game "$game" --arg mod "$mod" --arg file "$fid" --arg version "$version" --arg title "$title" \
      --arg url "$url" --arg page "$page" --arg fetched "$(date -u +%FT%TZ)" --argjson size "$(stat -c %s "$dir/$name")" \
      '{$name, $original, $hash, $size, $source, $game, $mod, $file, $version, $title, $url, $page, $fetched}
       | with_entries(select(.value != ""))' >"$tmp/record.json"
    mv "$tmp/record.json" "$dir/record.json"
  fi
  store=$(add "$dir")
  echo "mod: $store" >&2
  jq -r '"{ name = \(.name | tojson); hash = \(.hash | tojson);"
    + (if .url then " url = \(.url | tojson);" else "" end)
    + (if .page then " page = \(.page | tojson);" else "" end) + " }"' "$dir/record.json"
}

# Adds archive entry $1's file to the store under a GC root and prints its store path.
add() {
  local name store
  name=$(jq -r .name "$1/record.json")
  store=$(nix-store --add-fixed sha256 "$1/$name")
  nix-store --add-root "$roots/$(basename "$1")-$name" --realise "$store" >/dev/null
  echo "$store"
}

case ${1:-} in
  fetch) shift; fetch "$@" ;;
  restore)
    mkdir -p "$roots"
    for r in "$archive"/*/record.json; do
      add "$(dirname "$r")"
    done
    ;;
  list)
    for r in "$archive"/*/record.json; do
      jq -r '[.name, .source, .version // "-", .hash] | @tsv' "$r"
    done
    ;;
  *) usage ;;
esac
