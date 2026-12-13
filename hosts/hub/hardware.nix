{ config, lib, ... }:
{
  nixpkgs.hostPlatform = "x86_64-linux";

  boot = {
    # Guessed from the board (PRIME Z390-A) until the install's hardware scan replaces it (nixos-issues#420).
    initrd.availableKernelModules = [
      "xhci_pci"
      "ahci"
      "nvme"
      "usb_storage"
      "usbhid"
      "sd_mod"
    ];
    initrd.kernelModules = [ ];
    kernelModules = [ "kvm-intel" ];
    extraModulePackages = [ ];
  };

  hardware.cpu.intel.updateMicrocode = lib.mkDefault config.hardware.enableRedistributableFirmware;
}
