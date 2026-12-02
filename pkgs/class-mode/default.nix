{
  coreutils,
  dms,
  gnugrep,
  networkmanager,
  wireplumber,
  writeShellApplication,
}:
writeShellApplication {
  name = "class-mode";
  runtimeInputs = [
    coreutils
    dms
    gnugrep
    networkmanager
    wireplumber
  ];
  text = builtins.readFile ./class-mode.sh;
}
