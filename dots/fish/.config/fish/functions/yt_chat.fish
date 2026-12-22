function yt_chat --description "Chat about a YouTube video transcript in Claude Code"
    if test (count $argv) -eq 0
        echo "Usage: yt_chat <video_id_or_url> [yt-transcript options]" >&2
        return 1
    end

    set tmpfile (mktemp -t yt_transcript_XXXXXX.txt); or return 1

    if not yt-transcript -o $tmpfile $argv
        rm -f $tmpfile
        return 1
    end

    claude "I want to discuss a YouTube video ($argv[1]). The transcript is at $tmpfile — please read it, then let's chat about it."
    rm -f $tmpfile
end
