# Ghostty restores the original ZDOTDIR and sources the user's .zshenv.
builtin source "$GHOSTTY_RESOURCES_DIR/shell-integration/zsh/.zshenv"
[[ -o interactive ]] || return

# Defer until after .zshrc so user commands always take precedence.
function _asura_codex_setup {
    emulate -L zsh
    precmd_functions=(${precmd_functions:#_asura_codex_setup})
    unfunction _asura_codex_setup
    if (( ! ${+aliases[codex]} && ! ${+functions[codex]} )) && builtin whence -p codex >/dev/null; then
        function codex { /bin/sh "$GHOSTTY_RESOURCES_DIR/asura/codex.sh" "$@" }
    fi
}
typeset -ga precmd_functions
precmd_functions+=(_asura_codex_setup)
