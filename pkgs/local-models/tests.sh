export LOCAL_MODELS_DIR_OVERRIDE=$PWD/models LOCAL_MODELS_MANIFEST_OVERRIDE=$PWD/manifest.tsv
mkdir models
printf 'org/a\ta.gguf\tdead\norg/b\tb.gguf\tbeef\n' >manifest.tsv
touch models/a.gguf
fail=0

got=$(local-models status) && { echo "FAIL: status exits 0 with a model missing"; fail=1; }
[ "$got" = "present  a.gguf
missing  b.gguf" ] || { echo "FAIL: status printed '$got'"; fail=1; }

touch models/b.gguf
local-models status >/dev/null || { echo "FAIL: status exits non-zero with every model present"; fail=1; }

local-models bogus 2>/dev/null && { echo "FAIL: an unknown command exits 0"; fail=1; }

[ $fail = 0 ] && touch "$out"
exit $fail
