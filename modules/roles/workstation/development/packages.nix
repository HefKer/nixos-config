{
  config,
  lib,
  pkgs,
  inputs,
  ...
}:
let
  cfg = config.custom.roles.workstation.development;
  llm-agents = inputs.llm-agents.packages.${pkgs.stdenv.hostPlatform.system};
in
{
  config = lib.mkIf cfg.enable {
    # A stable path for skills bundled with packages; a store path changes on every upgrade.
    environment.pathsToLink = [ "/share/skills" ];

    environment.systemPackages = with pkgs; [
      # -- CLI tools ---
      gh
      gh-dash
      yt-dlp # mc
      deno # mc
      hunk

      # --- File & Text Search/Manipulation CLI Tools ---
      jq
      sqlite # sqlite3 CLI
      file
      libxml2 # xmllint
      nmap
      dnsutils # dig

      # --- Audio ---
      pulseaudio # pactl client only; PipeWire stays the server, no daemon is enabled

      # --- Display / mirroring ---
      wl-mirror # mirror one Wayland output into a window
      wlr-randr # query/set output modes at runtime (resolution, position)

      # --- Phone (adb over Tailscale) ---
      android-tools
      scrcpy # watch and drive the phone screen
      (callPackage ../../../../pkgs/phone { tailscale = config.services.tailscale.package; })

      # --- Development Tools ---
      zed-editor

      # Compilers
      gcc
      gdb

      # AI (llm-agents.nix updates daily; nixpkgs lags by days to weeks)
      llm-agents.claude-code
      llm-agents.claude-desktop # voice conversations, which the terminal lacks
      sox # claude-code's /voice records through it
      llm-agents.opencode
      llm-agents.herdr
      llm-agents.collie
      (callPackage ../../../../pkgs/skillshare.nix { })
      (callPackage ../../../../pkgs/new-software { })
      (callPackage ../../../../pkgs/own-mods { })

      # Microsoft Power Platform
      (callPackage ../../../../pkgs/pac { })

      # Rust
      rustup

      # Python
      python313
      # Its docs look for tools/ outside Doc/ since sphinx 9.2; drop the doc override once nixos-unstable has the fix for NixOS/nixpkgs#607229
      (
        python314
        // {
          doc = python314.doc.overrideAttrs { preBuildSphinx = "ln -s Doc/tools tools"; };
        }
      )
      pyright
      ruff
      python313Packages.debugpy
      uv

      # Lua
      luajitPackages.luarocks
      stylua
      lua-language-server

      # Nix
      nixd
      nixfmt
      statix
      nix-search-tv # index behind fish's nixfind

      # Other Langs/Tools
      yaml-language-server
      markdownlint-cli2
      marksman
      fish-lsp
      taplo
      vscode-json-languageserver
      vscode-langservers-extracted

      # Shell Scripting
      bash-language-server
      shellcheck
      shfmt

      # Web Dev
      nodejs
      pnpm
    ];

    programs = {
      # nix-direnv keeps dev shells rooted so GC doesn't collect them
      direnv = {
        enable = true;
        nix-direnv.enable = true;
        silent = true;
        # `secret_env VAR key` in an .envrc exports a sops secret project-locally; stderr, since silent hides log_error.
        direnvrcExtra = ''
          secret_env() {
            local file=/run/secrets/$2
            watch_file "$file"
            if [[ ! -r $file ]]; then
              echo "secret_env: $file missing or unreadable: declare sops.secrets.$2 owned by the user, then rebuild" >&2
              return 1
            fi
            export "$1=$(<"$file")"
          }
        '';
      };
    };
  };
}
