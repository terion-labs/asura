source "$GHOSTTY_RESOURCES_DIR/shell-integration/fish/vendor_conf.d/ghostty-shell-integration.fish"
status is-interactive; or return

function __asura_codex_setup --on-event fish_prompt
    functions -e __asura_codex_setup
    if command -sq codex; and not functions -q codex; and not abbr --query codex
        function codex --wraps codex
            /bin/sh "$GHOSTTY_RESOURCES_DIR/asura/codex.sh" $argv
        end
    end
end
