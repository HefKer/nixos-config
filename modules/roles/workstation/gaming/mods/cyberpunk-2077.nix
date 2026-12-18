# Mod list for Cyberpunk 2077 (ADR 0016); entries are what `mod fetch` prints, plus side, type and requires.
{
  appId = "1091500";
  # Every mod unpacks over the install dir; a file outside these fails the build.
  roots = [
    "archive"
    "bin"
    "engine"
    "mods"
    "r6"
    "red4ext"
  ];

  selection = {
    types = [
      "visual"
      "performance"
      "qol"
      "fix"
      "content"
    ];
    playthrough = null;
  };

  mods = {
    red4ext = {
      name = "red4ext-1.32.1.zip";
      hash = "sha256-iZ4we6d1z9SktY5g0YcVnsMGCnN1OHsHysqN7ejGIsE=";
      url = "https://github.com/wopss/RED4ext/releases/download/v1.32.1/red4ext-1.32.1.zip";
      page = "https://github.com/wopss/RED4ext/releases/tag/v1.32.1";
      side = "client";
      type = "library";
    };
    cet = {
      name = "cet_1_39_2.zip";
      hash = "sha256-DC3kOgIiHnfFuoCwfNAW7ELZxZ9eT9shs5GwOnd/tHE=";
      url = "https://github.com/maximegmd/CyberEngineTweaks/releases/download/v1.39.2/cet_1_39_2.zip";
      page = "https://github.com/maximegmd/CyberEngineTweaks/releases/tag/v1.39.2";
      side = "client";
      type = "library";
    };
    redscript = {
      name = "redscript-v1.0.5-windows.zip";
      hash = "sha256-Q5LAADLnrSg9dIPlKnGrMnn8+jp8V/RV93Bhb6g7KWc=";
      url = "https://github.com/jac3km4/redscript/releases/download/v1.0.5/redscript-v1.0.5-windows.zip";
      page = "https://github.com/jac3km4/redscript/releases/tag/v1.0.5";
      side = "client";
      type = "library";
    };
    archivexl = {
      name = "ArchiveXL-1.29.1.zip";
      hash = "sha256-Pu3vC/B9JWY7NU4ZlSDyPB8Ih1Nu5t85DnyxEaZGCoY=";
      url = "https://github.com/psiberx/cp2077-archive-xl/releases/download/v1.29.1/ArchiveXL-1.29.1.zip";
      page = "https://github.com/psiberx/cp2077-archive-xl/releases/tag/v1.29.1";
      side = "client";
      type = "library";
      requires = [ "red4ext" ];
    };
    tweakxl = {
      name = "TweakXL-1.13.1.zip";
      hash = "sha256-bMUTiW1FD4KBoY8gyhITncdoAICLzZgBRtL6wtQyoc0=";
      url = "https://github.com/psiberx/cp2077-tweak-xl/releases/download/v1.13.1/TweakXL-1.13.1.zip";
      page = "https://github.com/psiberx/cp2077-tweak-xl/releases/tag/v1.13.1";
      side = "client";
      type = "library";
      requires = [ "red4ext" ];
    };
    codeware = {
      name = "Codeware-1.22.2.zip";
      hash = "sha256-yJ2lfhG0Nu+uWEPg9RA01oOOTDlfDbrqLFlRkpMRNEo=";
      url = "https://github.com/psiberx/cp2077-codeware/releases/download/v1.22.2/Codeware-1.22.2.zip";
      page = "https://github.com/psiberx/cp2077-codeware/releases/tag/v1.22.2";
      side = "client";
      type = "library";
      requires = [
        "red4ext"
        "redscript"
      ];
    };
    mod-settings = {
      name = "mod_settings_v0.2.39.zip";
      hash = "sha256-j+h7UloJl2ItYWi4NwMee0jhgdJ+p/lsmLgwdUxBZ80=";
      url = "https://github.com/jackhumbert/mod_settings/releases/download/v0.2.39/mod_settings_v0.2.39.zip";
      page = "https://github.com/jackhumbert/mod_settings/releases/tag/v0.2.39";
      side = "client";
      type = "library";
      requires = [
        "red4ext"
        "redscript"
        "archivexl"
      ];
    };
  };
}
