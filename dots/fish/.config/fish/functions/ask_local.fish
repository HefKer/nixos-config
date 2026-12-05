function ask_local --description "Ask a local model (llama-swap on :11435) about stdin"
    # Exit status: 0 answer printed, 1 error, 2 stdin plus answer outgrew the model's context.
    argparse 'm/model=' -- $argv; or return 1
    if test (count $argv) -ne 1
        echo "Usage: ask_local [-m model] <instruction> < input" >&2
        return 1
    end
    set -q _flag_model; or set _flag_model utility

    # A command substitution doesn't see the function's stdin, so read it first.
    read -z input
    set response (printf '%s' $input | jq -Rs --arg model $_flag_model --arg instruction $argv[1] \
        '{model: $model, messages: [{role: "system", content: $instruction}, {role: "user", content: .}]}' \
        | curl -sS http://localhost:11435/v1/chat/completions \
            -H 'Content-Type: application/json' -d @- | string collect)
    # string collect fails on empty input, which is what a failed curl leaves.
    or return 1

    # A prompt that fits but leaves no room for the answer comes back cut off, not as an error.
    set overflow (printf '%s' $response \
        | jq -r '.error.type == "exceed_context_size_error" or .choices[0].finish_reason == "length"' 2>/dev/null)
    test "$overflow" = true; and return 2
    printf '%s' $response | jq -er '.choices[0].message.content // empty' 2>/dev/null
    or begin
        echo "ask_local: $_flag_model failed: "(printf '%s' $response | jq -r '.error.message // .' 2>/dev/null; or printf '%s' $response) >&2
        return 1
    end
end
