{
  boot.loader = {
    systemd-boot.enable = false;

    grub = {
      enable = true;
      devices = [ "nodev" ];
      efiSupport = true;
      # Installed at the ESP's fallback path, which any firmware boots; an NVRAM entry stays behind on the old motherboard.
      efiInstallAsRemovable = true;
      useOSProber = false;
      extraEntries = ''
        menuentry "Windows" {
          insmod part_gpt
          insmod fat
          insmod search_fs_uuid
          insmod chain
          sleep 5
          search --no-floppy --fs-uuid --set=root CE76-3D21
          chainloader /EFI/Microsoft/Boot/bootmgfw.efi
        }
      '';
    };
  };
}
