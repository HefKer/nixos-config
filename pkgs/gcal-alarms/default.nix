{
  lib,
  python3Packages,
  writers,
  # The alarm package gcal-alarms sets alarms through, built for the synced store.
  alarm,
  # A file holding the calendar's secret iCal address (a sops secret).
  urlFile,
}:
writers.writePython3Bin "gcal-alarms"
  {
    libraries = with python3Packages; [
      icalendar
      recurring-ical-events
    ];
    flakeIgnore = [ "E501" ];
  }
  (
    lib.replaceStrings [ "@alarm@" "@urlFile@" ] [ (lib.getExe alarm) urlFile ] (
      builtins.readFile ./gcal-alarms.py
    )
  )
