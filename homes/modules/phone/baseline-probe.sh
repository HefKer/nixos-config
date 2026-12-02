[ -n "$serial" ] || exit 0
# Drift is the finding, so its exit status is not this probe's failure.
ANDROID_SERIAL=$serial phone-baseline --check || true
