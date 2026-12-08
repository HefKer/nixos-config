{
  clamav,
  coreutils,
  curl,
  findutils,
  jq,
  libnotify,
  writeShellApplication,
  # Holds one file per finished torrent, each naming its content path.
  queue,
  # Queued paths must resolve to this folder or below it.
  downloads,
  # Read only when present, so VirusTotal is skipped until the key is in sops.
  keyFile,
  # VirusTotal is asked through this SOCKS proxy, so it never sees the home IP.
  socks,
}:
writeShellApplication {
  name = "torrent-scan";
  runtimeInputs = [
    clamav
    coreutils
    curl
    findutils
    jq
    libnotify
  ];
  text = ''
    notify() {
      notify-send -a "Torrent scan" "$@" || true
    }

    # VirusTotal's free tier allows 4 lookups a minute and 500 a day.
    max_lookups=60

    scan() {
      local path=$1 name
      name=$(basename "$path")
      if [ ! -e "$path" ]; then
        notify "$name" "Gone before it could be scanned."
        return
      fi

      local -a files=()
      mapfile -d "" files < <(find "$path" -type f \( -iname '*.exe' -o -iname '*.dll' \
        -o -iname '*.scr' -o -iname '*.msi' -o -iname '*.zip' -o -iname '*.7z' \
        -o -iname '*.rar' -o -iname '*.iso' \) -print0)
      local plan="ClamAV"
      [ -r "${keyFile}" ] && plan+=", then ''${#files[@]} files on VirusTotal"
      notify -u low "Scanning $name" "$plan"
      echo "scanning $path"

      local bad=0 clam clam_rc=0
      # --follow-*=0: a link inside a torrent must not lead the scan out of the folder; --alert-encrypted reports archives it can't open.
      clam=$(clamscan --recursive --follow-dir-symlinks=0 --follow-file-symlinks=0 --infected --no-summary --alert-encrypted --database=/var/lib/clamav \
        --max-filesize=2000M --max-scansize=4000M -- "$path" 2>&1) || clam_rc=$?
      echo "$clam"
      local clam_line
      case $clam_rc in
        0) clam_line="ClamAV: clean" ;;
        1)
          bad=1
          clam_line="ClamAV: $(grep -c ' FOUND$' <<<"$clam") found: $(sed -n 's/.*: \(.*\) FOUND$/\1/p' <<<"$clam" | sort -u | head -3 | paste -sd, -)"
          ;;
        *) clam_line="ClamAV: scan failed, see journalctl --user -u torrent-scan" ;;
      esac

      local vt_line
      if [ ! -r "${keyFile}" ]; then
        vt_line="VirusTotal: skipped, no API key"
      elif [ ''${#files[@]} -eq 0 ]; then
        vt_line="VirusTotal: no executables or archives"
      else
        local f hash resp code body mal total label worst=0 worst_line="" flagged=0 unknown=0 failed=0 checked=0
        for f in "''${files[@]:0:$max_lookups}"; do
          [ $checked -gt 0 ] && sleep 15
          checked=$((checked + 1))
          hash=$(sha256sum "$f" | cut -d" " -f1)
          # The key goes in through a file descriptor, so it never shows in the process list.
          resp=$(curl --silent --socks5-hostname "${socks}" \
            --header @<(printf 'x-apikey: %s\n' "$(<"${keyFile}")") \
            --write-out '\n%{http_code}' \
            "https://www.virustotal.com/api/v3/files/$hash") || true
          code=''${resp##*$'\n'}
          body=''${resp%$'\n'*}
          case $code in
            200)
              if ! read -r mal total label < <(jq -r '.data.attributes
                | (.last_analysis_stats | [.malicious // 0, (.malicious // 0) + (.suspicious // 0) + (.undetected // 0) + (.harmless // 0)])
                + [.popular_threat_classification.suggested_threat_label // "-"]
                | @tsv' <<<"$body"); then
                echo "unreadable answer $f"
                failed=$((failed + 1))
                continue
              fi
              echo "$mal/$total $label $f"
              if [ "$mal" -gt 0 ]; then flagged=$((flagged + 1)); fi
              if [ "$mal" -gt "$worst" ]; then
                worst=$mal
                worst_line="worst $mal/$total: $(basename "$f") ($label)"
              fi
              ;;
            404)
              echo "unknown $f"
              unknown=$((unknown + 1))
              ;;
            *)
              echo "lookup failed ($code) $f"
              failed=$((failed + 1))
              ;;
          esac
        done
        vt_line="VirusTotal: $checked checked, $flagged flagged"
        [ -n "$worst_line" ] && vt_line+=", $worst_line"
        [ $unknown -gt 0 ] && vt_line+=", $unknown never seen"
        [ $failed -gt 0 ] && vt_line+=", $failed lookups failed"
        [ ''${#files[@]} -gt $max_lookups ] && vt_line+=", $((''${#files[@]} - max_lookups)) skipped"
        # A few generic engine hits are usual for old cracks and no-CD patches; ten or more is not.
        [ "$worst" -ge 10 ] && bad=1
      fi

      if [ $bad -eq 1 ]; then
        notify -u critical "⚠ $name" "$clam_line"$'\n'"$vt_line"
      else
        notify "$name" "$clam_line"$'\n'"$vt_line"
      fi
    }

    if [ $# -gt 0 ]; then
      for path in "$@"; do scan "$(realpath -- "$path")"; done
      exit 0
    fi

    shopt -s nullglob
    while pending=("${queue}"/*) && [ ''${#pending[@]} -gt 0 ]; do
      for job in "''${pending[@]}"; do
        path=$(<"$job")
        # Removed before checking or scanning, so a refused or crashing job can't retrigger the path unit forever.
        rm -f -- "$job"
        # Resolved first, so a symlink or .. can't pass as inside; compared on a path boundary, so "<downloads>-evil" doesn't.
        if ! resolved=$(realpath -e -- "$path" 2>/dev/null); then
          notify -u critical "Torrent scan refused" "$path: does not exist"
          continue
        fi
        if ! root=$(realpath -e -- "${downloads}"); then
          notify -u critical "Torrent scan refused" "$path: the downloads folder ${downloads} is missing"
          continue
        fi
        if [ "$resolved" != "$root" ] && [[ $resolved != "$root"/* ]]; then
          notify -u critical "Torrent scan refused" "$path resolves to $resolved, outside ${downloads}"
          continue
        fi
        scan "$resolved"
      done
    done
  '';
}
