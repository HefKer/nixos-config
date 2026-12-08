{
  # ideapad_acpi's conservation mode, offered as BAT*/charge_types' Long_Life; the deprecated conservation_mode attribute logs a deprecation warning.
  services.udev.extraRules = ''
    ACTION=="remove", GOTO="charge_cap_end"
    SUBSYSTEM!="power_supply", GOTO="charge_cap_end"
    KERNEL!="BAT*", GOTO="charge_cap_end"
    # charge_types arrives with a change event after add; the db flag keeps later change events from undoing a manual Standard.
    IMPORT{db}="CHARGE_CAP_APPLIED"
    ENV{CHARGE_CAP_APPLIED}=="1", GOTO="charge_cap_end"
    TEST!="charge_types", GOTO="charge_cap_end"
    ATTR{charge_types}!="*Long_Life*", GOTO="charge_cap_end"
    ATTR{charge_types}="Long_Life", ENV{CHARGE_CAP_APPLIED}="1"
    LABEL="charge_cap_end"
  '';
}
