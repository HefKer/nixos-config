[ -n "$serial" ] || exit 0
# Drift (exit 1) is already printed as findings; any other failure fails the probe, which health reports.
ANDROID_SERIAL=$serial phone-baseline --check || [ $? = 1 ]
