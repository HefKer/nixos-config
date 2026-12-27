# Each game's mod list (ADR 0016), one tree per mod selection, run over the untouched install dir through a bwrap overlay at launch (ADR 0017).
{
  config,
  lib,
  pkgs,
  consts,
  ...
}:
let
  cfg = config.custom.roles.workstation.gaming.mods;

  lists = {
    cyberpunk-2077 = import ./cyberpunk-2077.nix;
    palworld = import ./palworld.nix;
    sons-of-the-forest = import ./sons-of-the-forest.nix;
    sun-haven = import ./sun-haven.nix;
  };

  select = import ./select.nix { inherit lib; };
  tree = pkgs.callPackage ./tree.nix {
    file = pkgs.callPackage ../../../../../pkgs/mod/file.nix { };
    own =
      (pkgs.callPackage ../../../../../pkgs/pal-mods { }).mods
      // (pkgs.callPackage ../../../../../pkgs/sun-haven-mods { }).mods;
  };

  script =
    name: file:
    pkgs.writeShellApplication {
      inherit name;
      runtimeInputs = with pkgs; [
        bubblewrap
        cage
        coreutils
        findutils
        gnugrep
        gnutar
        jq
        libnotify
        systemd
        util-linux
        zstd
      ];
      text = builtins.readFile file;
    };
  launch = script "mods-launch" ./launch.sh;
  backup = script "mods-backup" ./backup.sh;
  buildAlert = script "mods-build-alert" ./build-alert.sh;
  # Rendered at a fixed 80 columns, which the niri rule for app-id mods-keys fits: the pty still has its initial size here, so its width can't be asked for.
  showKeys = pkgs.writeShellApplication {
    name = "mods-keys";
    runtimeInputs = with pkgs; [
      glow
      less
    ];
    text = ''
      if [ ! -e "$1" ]; then
        printf '\n  No mod cheat sheet for this game yet, this file is missing:\n  %s\n\n  Any key closes.' "$1"
        read -rsn1
        exit 0
      fi
      sheet=$(CLICOLOR_FORCE=1 glow -s dark -w 80 "$1")
      LESS="" less -R -Ps'q closes, / searches' <<<"$sheet"
    '';
  };

  # The keys a mod list must set; with the optional ones in build's defaults, any other key fails eval instead of being ignored.
  required = [
    "appId"
    "title"
    "install"
    "build"
    "roots"
    "default"
    "selections"
    "mods"
  ];

  build =
    game: list:
    let
      defaults = {
        settings = [ ];
        owned = [ ];
        # Selections launched vanilla, each with the reason, while the others keep their mods.
        paused = { };
        state = _: [ ];
        # Game config: globs under the prefix's pfx/ for the game's own settings, shared by every selection and only backed up.
        config = [ ];
        # For mods-test: { log; ready; crashes; }, the loader's log in the install dir, the regex in it that means the main menu is up, and the crash dump dir under pfx/.
        loadTest = null;
        # steam-config-nix settings the mods need, e.g. a loader's DLL override.
        app = { };
      };
      l = defaults // list;
      unknown = lib.subtractLists (required ++ lib.attrNames defaults) (lib.attrNames list);
      picked = lib.mapAttrs (
        name: selection:
        select {
          inherit game name selection;
          inherit (l) build mods;
          paused = l.paused ? ${name};
        }
      ) l.selections;
      json = pkgs.writeText "mods-${game}.json" (
        builtins.toJSON {
          inherit game;
          inherit (l)
            appId
            config
            loadTest
            title
            build
            default
            paused
            ;
          inherit (cfg) library;
          install = "${cfg.library}/common/${l.install}";
          base = "${cfg.dir}/overlay/${game}";
          prefix = "${cfg.library}/compatdata/${l.appId}";
          selections = lib.mapAttrs (
            name: p:
            tree {
              inherit game name;
              inherit (l) roots;
              inherit (p) mods;
            }
          ) picked;
          # Mod settings: the game's globs plus each entry's, relative to the install dir.
          settings = lib.unique (l.settings ++ lib.concatMap (m: m.settings or [ ]) (lib.attrValues l.mods));
          owned = map (
            o:
            {
              file = false;
              save = false;
            }
            // o
          ) l.owned;
          # Loader state each selection renders at launch: { in; path; text; } from its mods.
          state = lib.mapAttrs (
            _: p:
            map (s: {
              inherit (s) "in" path;
              source = pkgs.writeText "mods-${game}-state" s.text;
            }) (l.state p.mods)
          ) picked;
        }
      );
      entries = map (sel: {
        inherit sel;
        label = if sel == "vanilla" then "${l.title} (vanilla)" else "${l.title} (mods: ${sel})";
      }) (lib.attrNames l.selections ++ [ "vanilla" ]);
    in
    assert lib.assertMsg (unknown == [ ]) "mods.${game}: unknown keys ${toString unknown}";
    assert lib.assertMsg (
      l.selections ? ${l.default}
    ) "mods.${game}: default ${l.default} isn't a selection";
    assert lib.assertMsg (
      !l.selections ? vanilla
    ) "mods.${game}: vanilla is the launch without mods, not a selection name";
    assert lib.assertMsg (lib.all (s: l.selections ? ${s} && l.paused.${s} != "") (
      lib.attrNames l.paused
    )) "mods.${game}: paused gives a selection the reason it waits";
    assert lib.assertMsg (lib.all (
      o:
      lib.elem o."in" [
        "prefix"
        "home"
      ]
    ) l.owned) "mods.${game}: an owned path is in prefix or home";
    assert lib.assertMsg (lib.all
      (
        p:
        lib.all (s: lib.any (o: o."in" == s."in" && lib.hasPrefix "${o.path}/" "${s.path}/") l.owned) (
          l.state p.mods
        )
      )
      (lib.attrValues picked)
    ) "mods.${game}: rendered loader state lies outside every owned path, so no launch would see it";
    {
      inherit json;
      warnings = lib.unique (lib.concatMap (p: p.warnings) (lib.attrValues picked));
      app.${l.appId} = l.app // {
        preHook = ''
          wrappers=(${lib.getExe launch} ${json} "''${wrappers[@]}")
        '';
      };
      desktop =
        map (
          e:
          pkgs.makeDesktopItem {
            name = "mods-${game}-${e.sel}";
            desktopName = e.label;
            exec = "mods-pick ${game} ${e.sel} --launch";
            icon = "steam_icon_${l.appId}";
            categories = [ "Game" ];
          }
        ) entries
        ++ [
          (pkgs.makeDesktopItem {
            name = "mods-keys-${game}";
            desktopName = "${l.title}: mod keys";
            exec = "wezterm start --always-new-process --class mods-keys -- ${lib.getExe showKeys} ${consts.home}/nixos/.scratch/notes/${game}-mods.md";
            icon = "steam_icon_${l.appId}";
            categories = [ "Game" ];
          })
        ];
      pick = {
        inherit (l) appId;
        selections = lib.attrNames l.selections;
      };
      test = {
        inherit json;
        inherit (l) loadTest;
      };
    };

  built = lib.mapAttrs build lists;
  picks = lib.mapAttrs (_: b: b.pick) built;

  # mods-pick GAME SELECTION [--ignore-build] [--launch]: the game's next launch within 5 minutes uses SELECTION; --launch first closes Steam if the patcher waits on it.
  pickScript = pkgs.writeShellApplication {
    name = "mods-pick";
    runtimeInputs = [
      pkgs.coreutils
      pkgs.jq
      pkgs.procps
      pkgs.systemd
    ];
    text = ''
      games=${lib.escapeShellArg (builtins.toJSON picks)}
      usage() { echo "usage: mods-pick GAME SELECTION|vanilla [--ignore-build] [--launch]; games and selections: $(jq -r 'to_entries[] | "\(.key): \(.value.selections | join(" "))"' <<<"$games" | paste -sd ';')" >&2; exit 2; }
      [ $# -ge 2 ] || usage
      game=$1 sel=$2 ignore="" launch=""
      shift 2
      for a; do
        case $a in
        --ignore-build) ignore="ignore-build" ;;
        --launch) launch=1 ;;
        *) usage ;;
        esac
      done
      app=$(jq -r --arg g "$game" --arg s "$sel" '.[$g] | select(. != null and ($s == "vanilla" or (.selections | index($s)))) | .appId' <<<"$games")
      [ -n "$app" ] || usage
      d=''${XDG_RUNTIME_DIR:-/run/user/$(id -u)}/mods
      mkdir -p "$d"
      printf '%s\n%s\n' "$sel" "$ignore" >"$d/$game.pick"
      echo "next launch of $game within 5 minutes: $sel''${ignore:+, build not checked}"
      [ -n "$launch" ] || exit 0
      # A rebuild that changed Steam's config leaves the patcher waiting for Steam to exit, so close Steam and let it write first, unless a game is running.
      patcher="steam-config-patcher@$(id -un).service"
      if [ "$(systemctl show -P ActiveState "$patcher")" = active ] && ! pgrep -u "$(id -u)" -f 'reaper.*SteamLaunch' >/dev/null; then
        echo "closing Steam so the patcher can apply the rebuild's config"
        steam -shutdown >/dev/null 2>&1 || true
        for _ in $(seq 120); do
          [ "$(systemctl show -P ActiveState "$patcher")" = active ] || break
          sleep 1
        done
      fi
      exec steam "steam://rungameid/$app"
    '';
  };
  testCmd = pkgs.writeShellApplication {
    name = "mods-test";
    runtimeInputs = with pkgs; [
      coreutils
      diffutils
      findutils
      gnugrep
      gnused
      grim
      jq
      procps
      systemd
      util-linux
    ];
    runtimeEnv = {
      MODS_GAMES = pkgs.writeText "mods-test-games.json" (
        builtins.toJSON (lib.mapAttrs (_: b: b.pick // b.test) built)
      );
      MODS_LAUNCH = lib.getExe launch;
    };
    text = builtins.readFile ./load-test.sh;
  };
  pickCompletions = pkgs.writeTextDir "share/fish/vendor_completions.d/mods-pick.fish" (
    ''
      complete -c mods-pick -f
      complete -c mods-pick -n 'test (count (commandline -opc)) = 1' -a '${toString (lib.attrNames picks)}'
      complete -c mods-pick -n 'test (count (commandline -opc)) -ge 3' -l ignore-build -d 'Skip the build check'
      complete -c mods-pick -n 'test (count (commandline -opc)) -ge 3' -l launch -d 'Start the game now'
    ''
    + lib.concatStrings (
      lib.mapAttrsToList (game: pick: ''
        complete -c mods-pick -n 'test (count (commandline -opc)) = 2; and test (commandline -opc)[2] = ${game}' -a '${
          toString (pick.selections ++ [ "vanilla" ])
        }'
      '') picks
    )
  );
  pickCmd = pkgs.symlinkJoin {
    name = "mods-pick";
    paths = [
      pickScript
      pickCompletions
    ];
    meta.mainProgram = "mods-pick";
  };
in
{
  imports = [ ./archive.nix ];

  options.custom.roles.workstation.gaming.mods.picks = lib.mkOption {
    type = lib.types.attrs;
    internal = true;
    readOnly = true;
    default = picks;
    description = "Each mod list's appId and selection names, for the commands that complete them.";
  };

  config = lib.mkIf config.custom.roles.workstation.gaming.enable {
    programs.steam.config.apps = lib.mkMerge (lib.mapAttrsToList (_: b: b.app) built);
    warnings = lib.concatMap (b: b.warnings) (lib.attrValues built);
    environment.systemPackages = [
      pickCmd
      testCmd
    ]
    ++ lib.concatMap (b: b.desktop) (lib.attrValues built);

    systemd.user.services = {
      mods-backup = {
        description = "Back up modded games' mod settings, saves and game config";
        serviceConfig = {
          Type = "oneshot";
          ExecStart = "${lib.getExe backup} ${cfg.dir}/backup ${
            lib.concatMapStringsSep " " (b: "${b.json}") (lib.attrValues built)
          }";
        };
      };
    }
    // lib.mapAttrs' (
      game: b:
      lib.nameValuePair "mods-build-alert-${game}" {
        description = "Notify when ${game}'s installed build isn't its mod list's verified one";
        # Also at login, for an update written while nothing watched.
        wantedBy = [ "graphical-session.target" ];
        partOf = [ "graphical-session.target" ];
        after = [ "graphical-session.target" ];
        # Steam writes the manifest in bursts, and a start limit hit would stop the path unit for good.
        startLimitIntervalSec = 0;
        serviceConfig = {
          Type = "oneshot";
          # A path unit misses writes made while its service runs, so let the burst end before reading.
          ExecStartPre = "${pkgs.coreutils}/bin/sleep 2";
          ExecStart = "${lib.getExe buildAlert} ${b.json}";
          # At login the notification daemon may not be up yet.
          Restart = "on-failure";
          RestartSec = 30;
        };
      }
    ) built;
    systemd.user.paths = lib.mapAttrs' (
      game: b:
      lib.nameValuePair "mods-build-alert-${game}" {
        description = "Watch ${game}'s Steam manifest for a new build";
        wantedBy = [ "graphical-session.target" ];
        partOf = [ "graphical-session.target" ];
        pathConfig.PathChanged = "${cfg.library}/appmanifest_${b.pick.appId}.acf";
      }
    ) built;
    systemd.user.timers.mods-backup = {
      wantedBy = [ "timers.target" ];
      timerConfig = {
        OnCalendar = "daily";
        Persistent = true;
      };
    };
  };
}
