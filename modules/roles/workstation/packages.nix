{
  config,
  lib,
  pkgs,
  inputs,
  consts,
  secrets,
  ...
}:
let
  cfg = config.custom.roles.workstation;
  inherit (secrets) sharedUserSecret;
  # The reader userscript's interpreter (dots): node with readability-cli's Readability, jsdom and DOMPurify
  quteReaderNode = pkgs.writeShellApplication {
    name = "qute-reader-node";
    runtimeInputs = [ pkgs.nodejs ];
    text = ''
      export NODE_PATH=${pkgs.readability-cli}/lib/node_modules/readability-cli/node_modules
      exec node "$@"
    '';
  };
in
{
  config = lib.mkIf cfg.enable {
    users.users.${consts.username}.shell = pkgs.fish;
    environment.localBinInPath = true;

    # meme-add reads Klipy GIFs through Klipy's API, since its pages sit behind a Cloudflare bot check.
    sops.secrets.klipy-api = {
      sopsFile = ../../../secrets/shared.yaml;
      owner = consts.username;
    };

    # ~/nixos/dots/scripts/jev reads the TypeSafe API key here; without it, it decrypts the key through rbw on every call.
    sops.secrets.jev-key = {
      sopsFile = ../../../secrets/shared.yaml;
      owner = consts.username;
    };

    # mpv-anilist-updater reads its AniList token here instead of beside the script.
    sops.secrets.anilist-token = {
      sopsFile = ../../../secrets/shared.yaml;
      owner = consts.username;
    };

    # gcal-alarms reads the main Google Calendar's secret iCal address here; declared once its key is in shared.yaml.
    sops.secrets.gcal-ics-url = sharedUserSecret "gcal-ics-url";

    # ~/dev/SeatWatch's .envrc reads these through direnv's secret_env; each is declared once its key is in shared.yaml.
    sops.secrets.seatwatch-api-token = sharedUserSecret "seatwatch-api-token";
    sops.secrets.seatwatch-discord-token = sharedUserSecret "seatwatch-discord-token";
    sops.secrets.seatwatch-discord-guild-id = sharedUserSecret "seatwatch-discord-guild-id";
    sops.secrets.seatwatch-contact = sharedUserSecret "seatwatch-contact";

    # sops reads the user's age key from Bitwarden; host keys decrypt at activation without it.
    environment.sessionVariables = {
      SOPS_AGE_KEY_CMD = "rbw get sops-age-key";
      EDITOR = "nvim";
      SUDO_EDITOR = "nvim";
    };

    # Insecure for trusting eMudhra's roots, which ~/.pki/nssdb distrusts (certutil); the pinned version makes a bump re-raise it.
    nixpkgs.config.permittedInsecurePackages = [ "qutebrowser-3.7.0" ];

    nixpkgs.overlays = [
      # pykeepass, a qutebrowser dependency, has tests pyotp 2.12 rejects for short secrets; drop once nixos-unstable has nixpkgs' own patch
      (final: prev: {
        pythonPackagesExtensions = prev.pythonPackagesExtensions ++ [
          (_: pyPrev: {
            pykeepass = pyPrev.pykeepass.overridePythonAttrs (old: {
              patches = (old.patches or [ ]) ++ [
                (final.fetchurl {
                  url = "https://raw.githubusercontent.com/NixOS/nixpkgs/bc9a10b04a7fb20eeab497b01ed3201dff07b422/pkgs/development/python-modules/pykeepass/fix-tests-with-pyotp-2.12.patch";
                  hash = "sha256-wvbvXkmqLKQPyTy0VcsoS3MZCWpKpysTYTMClWRg7Yg=";
                })
              ];
            });
          })
        ];
      })
      # The metadata check wants the name ranger's setup.py declares; drop once nixos-unstable has nixpkgs' rename
      (final: prev: {
        ranger = prev.ranger.overridePythonAttrs { pname = "ranger-fm"; };
      })
      # build.rs writes the man page and completions one directory deeper under the new cargo's layout; drop once nixos-unstable has NixOS/nixpkgs#607648
      (final: prev: {
        kmon = prev.kmon.overrideAttrs (old: {
          postInstall = lib.replaceStrings [ "$releaseDir/../" ] [ "$releaseDir/" ] old.postInstall;
        });
      })
      # The Vulkan build downloads shaderc's sources, which the sandbox blocks; on llama-cpp since whisper-cpp overrides that, not llama-cpp-vulkan; drop once nixos-unstable has NixOS/nixpkgs#605331
      (final: prev: {
        llama-cpp = prev.llama-cpp.overrideAttrs (
          old:
          let
            vulkan = lib.elem (lib.cmakeBool "GGML_VULKAN" true) old.cmakeFlags;
            shadercSources = final.runCommand "llama-cpp-shaderc-sources" { } ''
              cp -r --no-preserve=mode ${final.shaderc.src} $out
              ln -s ${final.glslang.src} $out/third_party/glslang
              ln -s ${final.spirv-tools.src} $out/third_party/spirv-tools
              ln -s ${final.spirv-headers.src} $out/third_party/spirv-headers
            '';
          in
          {
            nativeBuildInputs = old.nativeBuildInputs ++ lib.optional vulkan final.python3;
            cmakeFlags =
              old.cmakeFlags
              ++ lib.optional vulkan (lib.cmakeFeature "GGML_VULKAN_SHADERC_SOURCE_DIR" "${shadercSources}");
          }
        );
      })
      # DRM, plus caret.js's <style> via textContent: Trusted Types pages (YouTube, GitHub) reject its innerHTML, aborting caret mode
      (final: prev: {
        qutebrowser = (prev.qutebrowser.override { enableWideVine = true; }).overrideAttrs (old: {
          postPatch = (old.postPatch or "") + ''
            substituteInPlace qutebrowser/javascript/caret.js \
              --replace-fail 'node.innerHTML = style;' 'node.textContent = style;'
          '';
        });
      })
      # CiscoCollabHost re-execs argv[0], which execve can't resolve if it's a bare name from PATH
      (final: prev: {
        webex = prev.webex.overrideAttrs (old: {
          nativeBuildInputs = (old.nativeBuildInputs or [ ]) ++ [ final.makeWrapper ];
          postFixup = (old.postFixup or "") + ''
            rm "$out/bin/webex"
            makeWrapper "$out/opt/Webex/bin/CiscoCollabHost" "$out/bin/webex" \
              --argv0 "$out/opt/Webex/bin/CiscoCollabHost"
          '';
        });
      })
    ];

    environment.systemPackages = with pkgs; [
      # --- Terminal Utils ---
      wezterm
      atuin
      # tldr; its config lives in dots/.
      tealdeer
      fastfetch
      fzf
      eza
      proton-vpn-cli
      starship
      yazi
      # mimeapps.list opens directories with this: yazi.desktop is Terminal=true, which xdg-open runs with no terminal, so yazi dies at once.
      (makeDesktopItem {
        name = "yazi-wezterm";
        desktopName = "Yazi (WezTerm)";
        icon = "yazi";
        exec = "wezterm start --always-new-process --class yazi -- yazi %f";
        # A mount point (a USB drive udiskie opens) types as inode/mount-point, not inode/directory.
        mimeTypes = [
          "inode/directory"
          "inode/mount-point"
        ];
        categories = [
          "System"
          "FileManager"
        ];
        noDisplay = true;
      })
      # The DMS launcher's entry for ~/nixos/dots/scripts/claude-duet; its name matches the app-id, so the window gets this icon.
      (makeDesktopItem {
        name = "claude-duet";
        desktopName = "Claude Duet";
        icon = "qutebrowser";
        exec = "${consts.home}/nixos/dots/scripts/claude-duet";
        categories = [ "Network" ];
      })
      # The launcher's entry for ~/nixos/dots/scripts/rebuild.
      (makeDesktopItem {
        name = "rebuild";
        desktopName = "Rebuild System";
        icon = "nix-snowflake";
        exec = "${consts.home}/nixos/dots/scripts/rebuild";
        keywords = [
          "nrs"
          "nixos"
          "switch"
        ];
        categories = [ "System" ];
      })
      mediainfo # yazi's "Show media info" opener
      exiftool # yazi's "Show EXIF" opener
      ripdrag # yazi's `c r`: drag files out of the terminal
      python313Packages.youtube-transcript-api
      # yt_chat and yt_summarize (dots) run it; without the local-ai sub-role it only fetches captions, sparing the host the 1.6 GB model.
      (callPackage ../../../pkgs/yt-transcript (
        lib.optionalAttrs (!cfg.local-ai.enable) { model = null; }
      ))
      rclone
      yq
      translate-shell # `def` fish func: dict/translate lookups
      oscclip # osc-copy/osc-paste: pipe to local clipboard over SSH via OSC 52
      wiremix
      wl-clipboard
      # claude-shot --gui and qute-sandbox (dots): a headless cage to run a GUI app in, wtype to type into it, grim to shoot it
      cage
      grim
      wtype

      tree-sitter
      # File conversions
      imagemagick
      pandoc
      ffmpeg
      poppler-utils # pdftotext, pdfinfo, pdftoppm, ...
      # snacks.image in nvim: PDFs, LaTeX math, Mermaid diagrams
      ghostscript
      tectonic
      mermaid-cli

      # --- System Information & Diagnostics ---
      pciutils
      usbutils
      hwinfo
      kmon

      # --- Disk & Filesystem Utilities ---
      rsync
      os-prober
      trash-cli

      # --- Archiving & Compression ---
      unzip
      gzip

      # --- GUI Applications ---
      nautilus
      obsidian
      # Vencord from the store, with VcPresets, QuickActions (repo vc-actions) and VcShrink built in, rather than the copy Vesktop downloads.
      (vesktop.override {
        withSystemVencord = true;
        vencord = callPackage ../../../pkgs/vencord-userplugins {
          plugins = {
            vcPresets = inputs.vc-presets;
            vcActions = inputs.vc-actions;
            vcShrink = inputs.vc-shrink;
          };
        };
      })
      signal-desktop
      fluxer-bin # Discord-like chat (fluxer.app)
      teams-for-linux
      zoom-us
      super-productivity
      cheese
      kdePackages.kdeconnect-kde
      zapzap # Whatsapp
      webex
      czkawka
      moonlight-qt
      slack
      # repeat, for niri's Mod+Period: replays the last repeatable action (meme-pick, sound-pick, backlog prompt, ...).
      (callPackage ../../../pkgs/repeat { })
      # audio-pick, for the desktop leader's o a: a fuzzel menu of outputs, the pick chimed on, repeatable on Mod+Period.
      (callPackage ../../../pkgs/audio-pick { })
      # meme-pick/meme-add and sound-pick/sound-add/sound-stop/sound-volume, for niri's Mod+G bind and the desktop leader's m group.
      (callPackage ../../../pkgs/memes {
        library = "${consts.home}/memes";
        sink = "soundboard-in";
        klipyKey = config.sops.secrets.klipy-api.path;
      })
      # share-cast-target, which Vesktop's VcPresets runs to answer the Share Screen dialog unattended.
      (callPackage ../../../pkgs/share-cast-target { niri = config.programs.niri.package; })
      # window-pick, for niri's Mod+P: fuzzel over every open window.
      (callPackage ../../../pkgs/window-pick { })
      # Focuses or launches an app, cycling its windows on repeats, for niri's Mod+Alt summon binds.
      (callPackage ../../../pkgs/summon { })
      # smart-shot, for niri's Shift+Print: click an object, Jev's Box crops the screenshot to it.
      (callPackage ../../../pkgs/smart-shot { niri = config.programs.niri.package; })

      # Image manipulation
      inkscape
      pinta
      imv # image viewer
      wf-recorder # DMS Quick Capture's fallback recording backend, behind gpu-screen-recorder below
      psmisc # killall: how Quick Capture stops a recording
      libnotify # notify-send: Quick Capture's recording-saved and error notifications
      (tesseract.override { enableLanguages = [ "eng" ]; }) # Quick Capture's OCR tool (O in the editor) only reads English
      zbar # zbarimg: Quick Capture's QR scanner

      # Documents
      zathura
      onlyoffice-desktopeditors
      xwayland-satellite # req by onlyoffice

      # --- TUIs ---
      btop
      impala # wifi
      bluetui
      kalker # calculator

      # --- cool stuff ---
      ani-cli
      tint

      # --- browsers ---
      inputs.helium.packages.${stdenv.hostPlatform.system}.default
      inputs.zen-browser.packages.${stdenv.hostPlatform.system}.default

      # qutebrowser
      qutebrowser # https://github.com/nixos/nixpkgs/issues/508998
      quteReaderNode
      nss.tools # certutil: edit QtWebEngine's ~/.pki/nssdb trust store
      ranger
      rbw # rust bitwarden
      # Editing secrets, keyed through rbw
      sops
      age
      ssh-to-age
      inputs.qutewarden.packages.${stdenv.hostPlatform.system}.default
      pinentry-curses
      pinentry-qt
      rofi
      fuzzel
      yt-dlp
      (mpv.override {
        scripts = [
          mpvScripts.uosc
          mpvScripts.sponsorblock
          mpvScripts.thumbfast # timeline hover previews, drawn by uosc
          mpvScripts.mpris # media keys, playerctl, DMS media widget
          mpvScripts.memo # recently played menu, opened in uosc
          (callPackage ../../../pkgs/mpv-anilist-updater {
            tokenPath = config.sops.secrets.anilist-token.path;
          }) # AniList progress at 85%
        ];
      })

      # --- Virtualization ---
      libvirt
    ];

    programs = {
      neovim.enable = true;
      # .gitattributes puts DMS's settings.json through this: hiding a bar writes "visible": false there, which is state, not a setting.
      git.config.filter.dms-bar-visible.clean =
        ''${pkgs.gnused}/bin/sed -E 's/^(      "visible": )false,$/\1true,/' '';
      fish.enable = true;
      zoxide.enable = true;
      bat.enable = true;
      lazygit.enable = true;
      pay-respects.enable = true;
      starship.enable = true;
      firefox.enable = true;
      localsend.enable = true;
      kdeconnect.enable = true;
      gpu-screen-recorder.enable = true; # Quick Capture's preferred backend; unlike wf-recorder it records a whole monitor without asking which
      obs-studio = {
        enable = true;
        plugins = with pkgs.obs-studio-plugins; [
          obs-backgroundremoval
          obs-pipewire-audio-capture
        ];
      };
      gnupg.agent = {
        # for rbw
        enable = true;
        pinentryPackage = pkgs.pinentry-curses;
      };
    };

    systemd.user = {
      services.trash-empty = {
        description = "Empty trash deleted more than 30 days ago";
        serviceConfig = {
          Type = "oneshot";
          ExecStart = "${pkgs.trash-cli}/bin/trash-empty 30";
        };
      };
      timers.trash-empty = {
        wantedBy = [ "timers.target" ];
        timerConfig = {
          OnCalendar = "daily";
          Persistent = true;
        };
      };
    };
  };
}
