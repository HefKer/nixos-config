function ask_local --description "Ask a local model (llama-swap on :11435) about stdin"
    # The instruction goes in the system message and stdin in the user message, so text
    # read from stdin is data the instruction applies to. The model has no tools either way.
    # Exit status: 0 answer printed, 1 error, 2 stdin longer than the model's context.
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
    or return 1

    set error_type (printf '%s' $response | jq -r '.error.type // empty' 2>/dev/null)
    if test "$error_type" = exceed_context_size_error
        return 2
    end
    printf '%s' $response | jq -er '.choices[0].message.content // empty' 2>/dev/null
    or begin
        echo "ask_local: $_flag_model failed: "(printf '%s' $response | jq -r '.error.message // .' 2>/dev/null; or printf '%s' $response) >&2
        return 1
    end
end
