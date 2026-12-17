# Ghostty restores ENV and loads the user's profile and rc files.
builtin source "$GHOSTTY_RESOURCES_DIR/shell-integration/bash/ghostty.bash"
if [[ $- == *i* ]] && builtin type -P codex >/dev/null &&
    ! builtin alias codex &>/dev/null && ! builtin declare -F codex >/dev/null; then
    function codex { /bin/sh "$GHOSTTY_RESOURCES_DIR/asura/codex.sh" "$@"; }
fi
