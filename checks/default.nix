{
  pkgs,
  consts,
  nixpkgs,
  nixosConfigurations,
  templates,
  src,
  nixSrc,
}:
let
  inherit (pkgs) lib;

  # Each host's exact link set, target in $HOME -> source under the root; a swapped host variant fails here.
  expectedLinks = lib.genAttrs [ "desktop" "lenovo" ] (
    host:
    sharedLinks
    // {
      ".config/niri-host.kdl" = "niri/host/${host}.kdl";
    }
    // lib.optionalAttrs (host == "desktop") {
      ".pi/agent/models.json" = "pi/.pi/agent/models.json";
    }
  );
  sharedLinks = {
    ".config/atuin" = "atuin/.config/atuin";
    ".claude-hulio/CLAUDE.md" = "claude/.claude/CLAUDE.md";
    ".claude-hulio/commands" = "claude/.claude/commands";
    ".claude-hulio/keybindings.json" = "claude/.claude/keybindings.json";
    ".claude/CLAUDE.md" = "claude/.claude/CLAUDE.md";
    ".claude/bin" = "claude/.claude/bin";
    ".claude/commands" = "claude/.claude/commands";
    ".claude/hooks" = "claude/.claude/hooks";
    ".claude/keybindings.json" = "claude/.claude/keybindings.json";
    ".claude/statusline.sh" = "claude/.claude/statusline.sh";
    ".config/backlog" = "backlog/.config/backlog";
    ".config/bind-palette" = "bind-palette/.config/bind-palette";
    ".config/btop" = "btop/.config/btop";
    ".config/DankMaterialShell" = "DankMaterialShell/.config/DankMaterialShell";
    ".config/Dux Shell" = "DankMaterialShell/.config/DankMaterialShell";
    ".config/fastfetch" = "fastfetch/.config/fastfetch";
    ".config/fish" = "fish/.config/fish";
    ".config/fuzzel" = "fuzzel/.config/fuzzel";
    ".config/go-palette" = "go-palette/.config/go-palette";
    ".config/git/allowed_signers" = "git/.config/git/allowed_signers";
    ".config/git/config" = "git/.config/git/config";
    ".config/git/ignore" = "git/.config/git/ignore";
    ".config/herdr/config.toml" = "herdr/.config/herdr/config.toml";
    ".config/herdr/plugins/config/jhochenbaum.hunkdiff" =
      "herdr/.config/herdr/plugins/config/jhochenbaum.hunkdiff";
    ".config/herdr/plugins/config/ntindle.herdr-resurrect" =
      "herdr/.config/herdr/plugins/config/ntindle.herdr-resurrect";
    ".config/herdr-auto-title/config.env" = "herdr/.config/herdr-auto-title/config.env";
    ".config/hunk/config.toml" = "hunk/.config/hunk/config.toml";
    ".config/lazygit/config.yml" = "lazygit/.config/lazygit/config.yml";
    ".config/marksman" = "marksman/.config/marksman";
    ".config/mgba/config.ini" = "mgba/.config/mgba/config.ini";
    ".config/mimeapps.list" = "xdg/.config/mimeapps.list";
    ".config/mpv" = "mpv/.config/mpv";
    ".config/niri" = "niri/.config/niri";
    ".config/nvim" = "nvim/.config/nvim";
    ".config/qutebrowser" = "qutebrowser/.config/qutebrowser";
    ".config/starship.toml" = "starship/.config/starship.toml";
    ".config/tealdeer" = "tealdeer/.config/tealdeer";
    ".local/share/Terraria/tModLoader/modpacks-src" =
      "tmodloader/.local/share/Terraria/tModLoader/modpacks-src";
    ".config/vesktop/settings.json" = "vesktop/.config/vesktop/settings.json";
    ".config/vesktop/settings" = "vesktop/.config/vesktop/settings";
    ".config/voxtype" = "voxtype/.config/voxtype";
    ".config/wezterm" = "wezterm/.config/wezterm";
    ".config/wlr-which-key" = "wlr-which-key/.config/wlr-which-key";
    ".config/xdg-desktop-portal-termfilechooser" =
      "xdg-desktop-portal-termfilechooser/.config/xdg-desktop-portal-termfilechooser";
    ".config/yazi" = "yazi/.config/yazi";
    ".config/yt-dlp" = "yt-dlp/.config/yt-dlp";
    ".local/bin/qute-sandbox" = "scripts/qute-sandbox";
    ".local/bin/jev" = "scripts/jev";
    ".local/bin/proxy-watch" = "scripts/proxy-watch";
    ".local/bin/proxy-why" = "scripts/proxy-why";
    ".local/bin/session-find" = "scripts/session-find";
    ".local/bin/ytdl" = "scripts/ytdl";
    ".local/share/qutebrowser/userscripts" = "qutebrowser/.local/share/qutebrowser/userscripts";
  };

  # Link sources the tree lacks, as "host: source"; pathExists reads names only, so nothing under dots/ is copied to the store.
  missingSources = lib.concatLists (
    lib.mapAttrsToList (
      host: expected:
      map (source: "${host}: ${source}") (
        lib.filter (source: !builtins.pathExists (../dots + "/${source}")) (
          lib.unique (lib.attrValues expected)
        )
      )
    ) expectedLinks
  );

  # Shell lines checking one host, built from the home.file set home-manager actually produces.
  linkChecks =
    host: expected:
    let
      inherit (nixosConfigurations.${host}) config;
      root = lib.escapeShellArg config.home-manager.extraSpecialArgs.dotfilesRoot;
      files = lib.filter (f: f.enable) (
        builtins.attrValues config.home-manager.users.${consts.username}.home.file
      );
      pairs = lib.mapAttrsToList (t: src: "${t}=${src}") expected;
    in
    ''
      produced=""
      root ${host} ${root}
    ''
    + lib.concatMapStrings (f: ''
      entry ${root} ${lib.escapeShellArg f.target} ${f.source}
    '') files
    + ''
      compare ${host} ${root} ${lib.escapeShellArg (lib.concatStringsSep "\n" (lib.sort lib.lessThan pairs))}
    '';

  # Fails, printing the matches, when `search` (run from the repo root) prints anything; src leaves out dots/, as these rules are about the flake's own Nix code.
  noMatches =
    name: message: search:
    pkgs.runCommandLocal "check-${name}" { } ''
      cd ${src}
      hits=$(${search} || true)
      if [ -n "$hits" ]; then
        echo "${message}"
        echo "$hits"
        exit 1
      fi
      touch $out
    '';
in
{
  # Every .nix file, dots/ included, from a source holding nothing else.
  format = pkgs.runCommandLocal "check-format" { nativeBuildInputs = [ pkgs.nixfmt ]; } ''
    cd ${nixSrc}
    find . -name '*.nix' -exec nixfmt --check {} +
    touch $out
  '';

  # Health probes and unit grants are contributions any module adds next to what they cover, not switches.
  custom-set-only-in-hosts =
    noMatches "custom-set-only-in-hosts" "custom.* is switched on only in hosts/*/default.nix:"
      "grep -rnE '^\\s*custom(\\.[A-Za-z.-]+)?\\s*=' --include='*.nix' . | grep -vE '^\\./hosts/[^/]+/default\\.nix:|^[^:]+:[0-9]+:\\s*custom\\.(health\\.probes|unitGrants)\\.'";

  # Paths from before the dotfiles moved into this repo (ADR-0012); a script still reaching for one breaks silently.
  no-stale-paths =
    let
      text = lib.fileset.toSource {
        root = ../.;
        fileset = lib.fileset.difference (lib.fileset.unions (
          map lib.fileset.maybeMissing [
            ../dots
            ../pkgs
            ../.claude
          ]
        )) (lib.fileset.fileFilter (file: lib.any file.hasExt binaryExts) ../.);
      };
      binaryExts = [
        "jxl"
        "png"
        "jpg"
        "jpeg"
        "webp"
        "gif"
        "ico"
        "ttf"
        "otf"
        "woff"
        "woff2"
      ];
    in
    pkgs.runCommandLocal "check-no-stale-paths" { } ''
      cd ${text}
      hits=$(grep -rnIE '(~|/home/[^/[:space:]]+|HOME[]})"'"'"' +.]*)/dots([^[:alnum:]_-]|$)|nixos/main([^[:alnum:]_-]|$)' . || true)
      if [ -n "$hits" ]; then
        echo "stale paths from before the dotfiles moved to ~/nixos/dots (ADR-0012):"
        echo "$hits"
        exit 1
      fi
      touch $out
    '';

  hosts-are-plain =
    noMatches "hosts-are-plain"
      "host files other than default.nix are plain config, with no options or mkIf:"
      "grep -rnE 'mkIf|mkOption|mkEnableOption' --include='*.nix' hosts | grep -v '/default\\.nix:'";

  one-switch-per-role =
    noMatches "one-switch-per-role"
      "roles and sub-roles get one switch each, in their default.nix; a one-host part goes in hosts/<name>/:"
      "grep -rnE 'mkEnableOption' --include='*.nix' modules/roles | grep -v '/default\\.nix:'";

  no-hardcoded-consts =
    noMatches "no-hardcoded-consts" "use consts (lib/consts.nix) instead of these literals:"
      "grep -rnF -e '\"${consts.username}\"' -e '${consts.home}' -e '${consts.timeZone}' -e '${consts.defaultLocale}' --include='*.nix' . | grep -v '^\\./lib/consts\\.nix:'";

  one-line-comments =
    noMatches "one-line-comments"
      "code comments are one line (CODING_STANDARDS.md); a comment line directly under another counts as its continuation, so merge them or move one:"
      "find . -name '*.nix' -exec awk 'FNR==1{p=0} /^[[:space:]]*#/{if(p)print FILENAME\":\"FNR\": \"$0; p=1; next} {p=0}' {} +";

  # An expanded header lands in curl's argv, which any local user can read; `@<(printf …)` and `@file` pass.
  no-secret-in-curl-argv =
    noMatches "no-secret-in-curl-argv"
      "a curl header argument holds a shell expansion, visible in the process list; pass it as --header @<(printf …), as pkgs/torrent-scan does:"
      "grep -rnP --include='*.nix' --include='*.sh' \"(?<![\\w-])(-[A-Za-z]*H|--header)(\\s+|=)?+(?![\\\"']?@)('[^']*'|\\\"[^\\\"\\$]*\\\"|[^\\s'\\\"\\$;|&])*(\\\"[^\\\"\\$]*)?\\\\$\" .";

  # filestatus trusts the sops metadata, so values are inspected too; only key paths are printed, never values; dots/ is skipped, since spotting a plaintext credential in a dotfile needs a secret scanner, not sops.
  secrets-encrypted =
    pkgs.runCommandLocal "check-secrets-encrypted"
      {
        nativeBuildInputs = [
          pkgs.sops
          pkgs.yq-go
        ];
      }
      ''
        cd ${src}
        fail=0
        while IFS= read -r f; do
          if ! sops filestatus "$f" 2>/dev/null | grep -q '"encrypted":true'; then
            echo "$f: not sops-encrypted"
            fail=1
            continue
          fi
          if ! plain=$(yq 'del(.sops) | .. | select(tag != "!!map" and tag != "!!seq") | select(tag != "!!str" or (test("^ENC\\[AES256_GCM,") | not)) | path | join(".")' "$f" 2>/dev/null); then
            echo "$f: not readable as yaml"
            fail=1
          elif [ -n "$plain" ]; then
            echo "$f: plaintext values under:"
            echo "$plain"
            fail=1
          fi
          # sops-install-secrets refuses a value sops stored as a number or bool, failing the switch.
          typed=$(yq 'del(.sops) | .. | select(tag == "!!str" and test(",type:(int|float|bool)\\]$")) | path | join(".")' "$f" 2>/dev/null || true)
          if [ -n "$typed" ]; then
            echo "$f: non-string values, which sops-install-secrets refuses; re-enter them as quoted strings, under:"
            echo "$typed"
            fail=1
          fi
        done < <(find secrets ! -type d)
        if [ "$fail" != 0 ]; then exit 1; fi
        touch $out
      '';

  unit-grants = import ./unit-grants.nix { inherit pkgs consts; };

  summon = (pkgs.callPackage ../pkgs/summon { }).tests;

  local-models = (pkgs.callPackage ../pkgs/local-models { }).tests;

  backlog = pkgs.callPackage ../pkgs/backlog/tests.nix { };

  # Its mods' tests run in the build, the template's among them.
  pal-mods = pkgs.callPackage ../pkgs/pal-mods { };

  sun-haven-mods = pkgs.callPackage ../pkgs/sun-haven-mods { };

  repeat = pkgs.callPackage ../pkgs/repeat/tests.nix { };

  restart-app = pkgs.callPackage ../pkgs/restart-app/tests.nix { };

  health = pkgs.callPackage ../pkgs/health/tests.nix { };

  phone = pkgs.callPackage ../pkgs/phone/tests.nix { };

  phone-automations = pkgs.callPackage ../homes/modules/phone/tests.nix { };

  sync-resolve = pkgs.callPackage ../pkgs/sync-resolve/tests.nix { };

  alarm = pkgs.callPackage ../pkgs/alarm/tests.nix { };

  gcal-alarms = pkgs.callPackage ../pkgs/gcal-alarms/tests.nix { };

  area-label = pkgs.callPackage ../pkgs/area-label/tests.nix { };

  torrent-scan = pkgs.callPackage ../pkgs/torrent-scan/tests.nix { };

  voxtype-compare = pkgs.callPackage ../pkgs/voxtype-compare/tests.nix { };

  mic-scenarios = pkgs.callPackage ../pkgs/mic-scenarios/tests.nix { };

  yt-transcript = pkgs.callPackage ../pkgs/yt-transcript/tests.nix { };

  nvim-prompt-table =
    let
      nvim = lib.fileset.toSource {
        root = ../dots/nvim;
        fileset = lib.fileset.unions [
          ../dots/nvim/.config/nvim/lua/config/prompt_table.lua
          ../dots/nvim/.config/nvim/lua/config/prompt_wire.lua
          ../dots/nvim/.config/nvim/lua/config/pr_merge.lua
          ../dots/nvim/.config/nvim/lua/config/prompt.lua
          ../dots/nvim/.config/nvim/lua/config/prompt_queue.lua
          ../dots/nvim/.config/nvim/lua/config/prompt_handoff.lua
          ../dots/nvim/.config/nvim/lua/config/prompt_pending.lua
          ../dots/nvim/.config/nvim/lua/config/prompt_session.lua
          ../dots/nvim/tests/prompt_table.lua
          ../dots/nvim/tests/prompt_wire.lua
          ../dots/nvim/tests/pr_merge.lua
          ../dots/nvim/tests/prompt_view.lua
          ../dots/nvim/tests/prompt_session.lua
        ];
      };
    in
    pkgs.runCommandLocal "check-nvim-prompt-table" { nativeBuildInputs = [ pkgs.neovim ]; } ''
      export HOME=$PWD
      nvim --headless -u NONE -l ${nvim}/tests/prompt_table.lua ${nvim}/.config/nvim
      nvim --headless -u NONE -l ${nvim}/tests/prompt_wire.lua ${nvim}/.config/nvim
      nvim --headless -u NONE -l ${nvim}/tests/pr_merge.lua ${nvim}/.config/nvim
      nvim --headless -u NONE -l ${nvim}/tests/prompt_view.lua ${nvim}/.config/nvim
      nvim --headless -u NONE -l ${nvim}/tests/prompt_session.lua ${nvim}/.config/nvim
      touch $out
    '';

  # The script is loose (ADR-0010) and deletes branches and worktrees, so what it keeps is pinned here.
  git-prune-merged =
    let
      scripts = lib.fileset.toSource {
        root = ../dots/scripts;
        fileset = lib.fileset.unions [
          ../dots/scripts/git-prune-merged
          ../dots/scripts/tests/git-prune-merged
        ];
      };
    in
    pkgs.runCommandLocal "check-git-prune-merged" { nativeBuildInputs = [ pkgs.git ]; } ''
      bash ${scripts}/tests/git-prune-merged
      touch $out
    '';

  # The flake-trap guard (ADR-0001); readlink never follows a link, so the root needn't exist.
  dotfiles = pkgs.runCommandLocal "check-dotfiles" { } ''
    fail=0
    ${lib.optionalString (missingSources != [ ]) ''
      echo "link sources missing from dots/ (untracked files are invisible to the flake):"
      echo ${lib.escapeShellArg (lib.concatLines missingSources)}
      fail=1
    ''}
    root() {
      case "$2" in /nix/store/*) echo "$1: dotfiles root $2 is in the store"; fail=1 ;; esac
    }
    # Records target=source for every built source that is an out-of-store symlink into the root.
    entry() {
      if actual=$(readlink "$3") && [ "''${actual#"$1"/}" != "$actual" ]; then
        produced="$produced$2=''${actual#"$1"/}"$'\n'
      fi
    }
    compare() {
      got=$(printf '%s' "$produced" | sort)
      if [ "$got" != "$3" ]; then
        echo "$1: out-of-store links into $2 are '$got', expected '$3'"
        fail=1
      fi
    }
    ${lib.concatStrings (lib.mapAttrsToList linkChecks expectedLinks)}
    if [ "$fail" != 0 ]; then exit 1; fi
    touch $out
  '';

  syncthing-peers =
    let
      table = import ../homes/modules/syncthing/table.nix;
      unknown = lib.concatLists (
        lib.mapAttrsToList (
          folder: row: map (peer: "${folder}: ${peer}") (lib.filter (peer: !table.peers ? ${peer}) row.peers)
        ) table.folders
      );
      # Discovery is off, so a peer without its Tailscale address could never be reached.
      unaddressed = lib.attrNames (lib.filterAttrs (_: peer: !peer ? address) table.peers);
    in
    pkgs.runCommandLocal "check-syncthing-peers" { } ''
      ${lib.optionalString (unknown != [ ]) ''
        echo "Syncthing folder rows name peers missing from the peer table:"
        echo ${lib.escapeShellArg (lib.concatLines unknown)}
        exit 1
      ''}
      ${lib.optionalString (unaddressed != [ ]) ''
        echo "Syncthing peers with no Tailscale address:"
        echo ${lib.escapeShellArg (lib.concatLines unaddressed)}
        exit 1
      ''}
      touch $out
    '';

  # Each template's own flake, evaluated against this nixpkgs, builds its package and devShell from the baseline files.
  flake-templates = pkgs.linkFarm "check-templates" (
    lib.concatLists (
      lib.mapAttrsToList (
        name: template:
        let
          outputs = (import "${template.path}/flake.nix").outputs { inherit nixpkgs; };
          baseline = pkgs.runCommandLocal "check-template-${name}-baseline" { } ''
            cd ${template.path}
            for f in flake.nix .envrc AGENTS.md CLAUDE.md README.md CHANGELOG.md; do
              [ -f "$f" ] || { echo "templates.${name}: $f missing"; exit 1; }
            done
            grep -qx 'use flake' .envrc || { echo "templates.${name}: .envrc lacks use flake"; exit 1; }
            grep -qx '@AGENTS.md' CLAUDE.md || { echo "templates.${name}: CLAUDE.md lacks @AGENTS.md"; exit 1; }
            touch $out
          '';
        in
        [
          {
            name = "${name}-baseline";
            path = baseline;
          }
          {
            name = "${name}-package";
            path = outputs.packages.${pkgs.stdenv.hostPlatform.system}.default;
          }
          {
            name = "${name}-devshell";
            path = outputs.devShells.${pkgs.stdenv.hostPlatform.system}.default;
          }
        ]
      ) templates
    )
  );

  # Its unit tests run in the build.
  attention = pkgs.callPackage ../pkgs/attention { };

  game-focus-watcher =
    pkgs.runCommandLocal "check-game-focus-watcher" { nativeBuildInputs = [ pkgs.python3 ]; }
      ''
        python3 ${../pkgs/game-focus-watcher/test.py} ${../pkgs/game-focus-watcher/game-focus-watcher.py}
        touch $out
      '';

  class-mode = pkgs.runCommandLocal "check-class-mode" { } ''
    bash ${../pkgs/class-mode/test.sh} ${../pkgs/class-mode/class-mode.sh}
    touch $out
  '';

  voxtype-call-mute =
    pkgs.runCommandLocal "check-voxtype-call-mute" { nativeBuildInputs = [ pkgs.jq ]; }
      ''
        bash ${../pkgs/voxtype-call-mute/test.sh} ${../pkgs/voxtype-call-mute/voxtype-call-mute.sh}
        touch $out
      '';

  voxtype-log = pkgs.runCommandLocal "check-voxtype-log" { nativeBuildInputs = [ pkgs.python3 ]; } ''
    python3 ${../pkgs/voxtype-log/test.py} ${../pkgs/voxtype-log/voxtype-log.py}
    touch $out
  '';

  # The package among the inputs builds it, so writePython3Bin's flake8 runs here too.
  voxtype-clean =
    pkgs.runCommandLocal "check-voxtype-clean"
      {
        nativeBuildInputs = [
          pkgs.python3
          (pkgs.callPackage ../pkgs/voxtype-clean { dms = pkgs.hello; })
        ];
      }
      ''
        python3 ${../pkgs/voxtype-clean/test.py} ${../pkgs/voxtype-clean/voxtype-clean.py}
        touch $out
      '';

  call-overlay =
    pkgs.runCommandLocal "check-call-overlay" { nativeBuildInputs = [ pkgs.python3 ]; }
      ''
        python3 ${../pkgs/call-overlay/test.py} ${../pkgs/call-overlay/call_overlay.py}
        touch $out
      '';

  # Its unit tests run in the build; they test matching alone, so the tools it runs are stand-ins.
  voxtype-command = pkgs.callPackage ../pkgs/voxtype-command {
    dms = pkgs.hello;
    voxtype = pkgs.hello;
    voxtype-dictate = pkgs.hello;
  };

  # Its unit tests run in the build.
  muted-talk = pkgs.callPackage ../pkgs/muted-talk { dms = pkgs.hello; };

  # Its unit tests run in the build.
  say = pkgs.callPackage ../pkgs/say { };

  # Its unit tests run in the build.
  go-palette = pkgs.callPackage ../pkgs/go-palette { scripts = "/scripts"; };

  # Its unit tests run in the build.
  tool-call-check = pkgs.callPackage ../pkgs/tool-call-check {
    port = 1;
    models = [ "m" ];
  };

  notify-focus =
    pkgs.runCommandLocal "check-notify-focus" { nativeBuildInputs = [ pkgs.python3 ]; }
      ''
        python3 ${../pkgs/notify-focus/test.py} ${../pkgs/notify-focus/notify-focus.py}
        touch $out
      '';
}
