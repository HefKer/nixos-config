{
  callPackage,
  runCommandLocal,
  writeShellScriptBin,
}:
let
  # Both fakes only log, so a scan shows up as a "clamscan" line and a refusal as a critical notification.
  fakeClam = writeShellScriptBin "clamscan" ''echo "clamscan $*" >>"$LOG"'';
  fakeNotify = writeShellScriptBin "notify-send" ''echo "notify $*" >>"$LOG"'';
  # The paths are baked into the script, so they name the Linux sandbox's build dir.
  torrentScan = callPackage ./. {
    clamav = fakeClam;
    libnotify = fakeNotify;
    queue = "/build/queue";
    downloads = "/build/dl";
    keyFile = "/build/no-key";
    socks = "127.0.0.1:1";
  };
in
runCommandLocal "torrent-scan-tests" { nativeBuildInputs = [ torrentScan ]; } ''
  export LOG=/build/log
  fail=0
  # Runs one queued job naming $1, then checks the queue is empty and the log matches.
  job() {
    rm -rf /build/queue /build/dl /build/dl-evil /build/home /build/link
    mkdir -p /build/queue /build/dl/show /build/dl-evil /build/home
    : >"$LOG"
    echo secret >/build/home/secret
    echo x >/build/dl/show/file.zip
    echo x >/build/dl-evil/file.zip
    ln -s /build/home /build/dl/escape
    ln -s /build/dl /build/link
    printf '%s\n' "$1" >/build/queue/job
    timeout 10 torrent-scan >/dev/null 2>&1 || true
    [ -z "$(ls /build/queue)" ] || { echo "FAIL $2: job left in the queue"; fail=1; }
  }
  refused() {
    job "$1" "$2"
    if grep -q '^clamscan' "$LOG"; then echo "FAIL $2: scanned"; cat "$LOG"; fail=1; fi
    grep -q ' -u critical Torrent scan refused' "$LOG" || { echo "FAIL $2: no refusal notice"; fail=1; }
  }
  scanned() {
    job "$1" "$2"
    grep -q "^clamscan .* -- $3\$" "$LOG" || { echo "FAIL $2: not scanned"; cat "$LOG"; fail=1; }
    if grep -q 'refused' "$LOG"; then echo "FAIL $2: refused"; fail=1; fi
  }

  refused /build/home "home directory"
  refused /build/dl/escape "symlink out of downloads"
  refused /build/dl/../home "dotdot out of downloads"
  refused /build/dl-evil "sibling sharing the prefix"
  refused /build/dl-evil/file.zip "file in sibling"
  refused /build/dl/nope "missing path"
  scanned /build/dl/show "path under downloads" /build/dl/show
  scanned /build/dl "downloads itself" /build/dl
  scanned /build/dl/show/../show "dotdot staying inside" /build/dl/show

  # A downloads folder that is itself a symlink still works.
  rm -rf /build/dl-real
  job /build/dl/show "setup"
  mv /build/dl /build/dl-real && ln -s /build/dl-real /build/dl
  mkdir -p /build/queue
  : >"$LOG"
  echo /build/dl/show >/build/queue/job
  timeout 10 torrent-scan >/dev/null 2>&1 || true
  grep -q "^clamscan .* -- /build/dl-real/show\$" "$LOG" || { echo "FAIL symlinked downloads: not scanned"; cat "$LOG"; fail=1; }

  # A command-line path is the user's own request, unrestricted.
  : >"$LOG"
  torrent-scan /build/home >/dev/null 2>&1
  grep -q "^clamscan .* -- /build/home\$" "$LOG" || { echo "FAIL argument path: not scanned"; fail=1; }

  # Links inside a torrent are not followed by the scan.
  grep -q -- '--follow-dir-symlinks=0 --follow-file-symlinks=0' "$LOG" || { echo "FAIL symlink flags"; fail=1; }

  [ $fail -eq 0 ]
  touch $out
''
