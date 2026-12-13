{ lib, ... }:
{
  imports = [
    ./desktop
    ./laptop
    ./server
  ];

  options.custom.platform = lib.mkOption {
    type = lib.types.enum [
      "desktop"
      "laptop"
      "server"
    ];
    description = "The hardware class this host runs on; every host must pick exactly one.";
  };
}
