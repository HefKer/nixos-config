{
  nixpkgs.hostPlatform = "x86_64-linux";

  boot = {
    initrd.availableKernelModules = [
      "xhci_pci"
      "ahci"
      "nvme"
      "usb_storage"
      "usbhid"
      "sd_mod"
    ];
    initrd.kernelModules = [ ];
    kernelModules = [ ];
    extraModulePackages = [ ];
    # The onboard ALC897 slept after 10 s of silence and crackled waking up, heard on IEMs in its front jack.
    extraModprobeConfig = "options snd_hda_intel power_save=0";
  };
}
