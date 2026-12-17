{
  description = "Nixos config flake";

  inputs = {
    nixpkgs.url = "github:nixos/nixpkgs/nixos-unstable";

    home-manager = {
      url = "github:nix-community/home-manager";
      inputs.nixpkgs.follows = "nixpkgs";
    };

    helium = {
      url = "github:AlvaroParker/helium-nix";
      inputs.nixpkgs.follows = "nixpkgs";
    };

    zen-browser = {
      url = "github:0xc000022070/zen-browser-flake";
      inputs.nixpkgs.follows = "nixpkgs";
      inputs.home-manager.follows = "home-manager";
    };

    # Not `follows`-ed: cache.numtide.com only hits against its own nixpkgs pin.
    llm-agents.url = "github:numtide/llm-agents.nix";

    # Not `follows`-ed: its cachix cache is built against its own nixpkgs pin.
    nix-gaming.url = "github:fufexan/nix-gaming";

    # Prebuilt weekly nix-index database, so comma and command-not-found need no local `nix-index` run.
    nix-index-database = {
      url = "github:nix-community/nix-index-database";
      inputs.nixpkgs.follows = "nixpkgs";
    };

    nix-flatpak.url = "github:gmodena/nix-flatpak";

    # Declares a host's partitions and filesystems, so nixos-anywhere can create them on a blank disk.
    disko = {
      url = "github:nix-community/disko";
      inputs.nixpkgs.follows = "nixpkgs";
    };

    sops-nix = {
      url = "github:Mic92/sops-nix";
      inputs.nixpkgs.follows = "nixpkgs";
    };

    spicetify-nix = {
      url = "github:Gerg-L/spicetify-nix";
      inputs.nixpkgs.follows = "nixpkgs";
    };

    # Vencord userplugins, built into Vesktop's Vencord by pkgs/vencord-userplugins.
    vc-presets = {
      url = "github:HefKer/vc-presets";
      flake = false;
    };
    vc-actions = {
      url = "github:HefKer/vc-actions";
      flake = false;
    };
    vc-shrink = {
      url = "github:HefKer/vc-shrink";
      flake = false;
    };

    vpn-confinement.url = "github:Maroka-chan/VPN-Confinement";

    steam-config-nix = {
      url = "github:different-name/steam-config-nix";
      inputs.nixpkgs.follows = "nixpkgs";
    };

    qutewarden = {
      url = "github:HefKer/qutewarden";
      inputs.nixpkgs.follows = "nixpkgs";
      inputs.home-manager.follows = "home-manager";
    };
  };

  outputs =
    { self, nixpkgs, ... }@inputs:
    let
      system = "x86_64-linux";
      inherit (nixpkgs) lib;
      consts = import ./lib/consts.nix;
      secrets = import ./lib/secrets.nix { inherit lib consts; };
      inherit (consts) username home;

      pkgs = import nixpkgs {
        inherit system;
        config.allowUnfree = true;
      };
    in
    {
      nixosConfigurations = {
        desktop = lib.nixosSystem {
          specialArgs = {
            inherit inputs consts secrets;
          };
          modules = [
            ./modules
            ./hosts/desktop
          ];
        };

        lenovo = lib.nixosSystem {
          specialArgs = {
            inherit inputs consts secrets;
          };
          modules = [
            ./modules
            ./hosts/lenovo
          ];
        };

        hub = lib.nixosSystem {
          specialArgs = {
            inherit inputs consts secrets;
          };
          modules = [
            ./modules
            ./hosts/hub
          ];
        };

        lat5430 = lib.nixosSystem {
          specialArgs = {
            inherit inputs consts secrets;
          };
          modules = [
            ./modules
            ./hosts/lat5430
          ];
        };
      };

      formatter.${system} = pkgs.nixfmt-tree;

      packages.${system} = import ./lib/packages.nix { inherit lib pkgs; };

      templates = {
        python = {
          path = ./templates/python;
          description = "Project with uv: devShell, packages.default, agent docs";
        };
        rust = {
          path = ./templates/rust;
          description = "Rust project: devShell, packages.default, agent docs";
        };
        bare = {
          path = ./templates/bare;
          description = "Project with an empty devShell, a shell packages.default, agent docs";
        };
      };

      checks.${system} = import ./checks {
        inherit pkgs consts;
        inherit nixpkgs;
        inherit (self) nixosConfigurations templates;
        # Filtered sources copy only what they keep, so a dots/ wallpaper never reaches the store on a check run.
        src = lib.fileset.toSource {
          root = ./.;
          fileset = lib.fileset.difference ./. (lib.fileset.maybeMissing ./dots);
        };
        nixSrc = lib.fileset.toSource {
          root = ./.;
          fileset = lib.fileset.fileFilter (file: file.hasExt "nix") ./.;
        };
      };
    };
}
