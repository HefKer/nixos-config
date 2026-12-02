# Compares the phone with its baseline and, without --check, brings it back through phone-set.
# $baseline is a TSV of namespace, key, kind (is|contains) and value, prepended by the package.
# Exits 1 on drift (--check) or a change the phone refused, and 3 when the phone can't be read.
case ${1-} in
  --check) [ $# = 1 ] && check=1 ;;
  "") [ $# = 0 ] && check= ;;
  *) false ;;
esac || { echo "usage: phone-baseline [--check]" >&2; exit 2; }

ANDROID_SERIAL=${ANDROID_SERIAL:-$(phone-connect)} || exit 3
export ANDROID_SERIAL

status=0
while IFS=$'\t' read -r ns key kind want; do
  held=$(adb -s "$ANDROID_SERIAL" shell settings get "$ns" "$key" </dev/null) || {
    echo "phone-baseline: can't read $ns $key" >&2
    exit 3
  }
  case $kind in
    is)
      [ "$held" = "$want" ] && continue
      drift="holds '$held', baseline '$want'"
      target=$want
      ;;
    contains)
      [ "$held" = null ] && held=
      held=${held%,}
      # The phone rewrites the list in its own order, so only the missing entries are added.
      lacks=$(comm -13 <(tr , '\n' <<<"$held" | sort -u) <(tr , '\n' <<<"$want" | sort -u) | paste -sd,)
      [ -z "$lacks" ] && continue
      drift="lacks $lacks"
      target=${held:+$held,}$lacks
      ;;
  esac
  if [ -n "$check" ]; then
    echo "$ns $key $drift"
    status=1
  else
    phone-set "$ns" "$key" "$target" || status=1
  fi
done <"$baseline"
exit "$status"
