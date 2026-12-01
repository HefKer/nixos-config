# Usage: local-models [status|pull]
# status lists each declared model as present or missing and exits 1 if any is missing.
# pull downloads the missing ones from Hugging Face, resuming partial files, and verifies each sha256.
manifest=${LOCAL_MODELS_MANIFEST_OVERRIDE:-$LOCAL_MODELS_MANIFEST}
dir=${LOCAL_MODELS_DIR_OVERRIDE:-$LOCAL_MODELS_DIR}
cmd=${1:-status}

case $cmd in
status | pull) ;;
*)
  echo "usage: local-models [status|pull]" >&2
  exit 2
  ;;
esac

missing=0
while IFS=$'\t' read -r repo file sha; do
  [ -n "$file" ] || continue
  if [ -f "$dir/$file" ]; then
    echo "present  $file"
    continue
  fi
  if [ "$cmd" = status ]; then
    echo "missing  $file"
    missing=1
    continue
  fi
  echo "pulling  $file"
  curl --fail --location --continue-at - --progress-bar \
    --output "$dir/$file.part" "https://huggingface.co/$repo/resolve/main/$file"
  if ! echo "$sha  $dir/$file.part" | sha256sum --check --status; then
    rm "$dir/$file.part"
    echo "sha256 mismatch for $file; removed the download, pull again" >&2
    exit 1
  fi
  mv "$dir/$file.part" "$dir/$file"
done <"$manifest"
exit $missing
