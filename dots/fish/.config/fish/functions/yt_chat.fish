function yt_chat --description "Chat about a YouTube video transcript in Claude Code"
    if test (count $argv) -eq 0; or contains -- -h $argv; or contains -- --help $argv
        echo "Usage: yt_chat <video_id_or_url> [yt-transcript options]" >&2
        return 1
    end

    set tmpfile (mktemp -t yt_transcript_XXXXXX.txt); or return 1

    # Last, so it wins over an -o among the options.
    if not yt-transcript $argv -o $tmpfile
        rm -f $tmpfile
        return 1
    end

    claude "I want to discuss a YouTube video ($argv[1]). The transcript is at $tmpfile — please read it, then let's chat about it."
    rm -f $tmpfile
end
