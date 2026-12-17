#!/bin/sh
# Execute in place so the terminal still sees Codex as its foreground process.
# Keep the argument vector intact, including prompts with whitespace or quotes.
if [ -z "${ASURA_CODEX_MCP:-}" ] || [ -z "${ASURA_PIPE:-}" ] || [ -z "${ASURA_SESSION_KEY:-}" ]; then
    exec codex "$@"
fi

daemon=yes
value=
positional=no
for arg do
    if [ -n "$value" ]; then
        case "$value:$arg" in
            config:mcp_servers.asura_terminal[.=]*) exec codex "$@" ;;
        esac
        value=
        continue
    fi
    case "$arg" in
        --) break ;;
        --remote|--remote=*|--remote-auth-token-env*|--cloud|--env|--env=*|--help|-h|--version|-V)
            exec codex "$@" ;;
        --no-daemon) daemon=no ;;
        -c|--config) value=config ;;
        -cmcp_servers.asura_terminal[.=]*|-c=mcp_servers.asura_terminal[.=]*|--config=mcp_servers.asura_terminal[.=]*)
            exec codex "$@" ;;
        --enable|--disable|-i|--image|-m|--model|--local-provider|-p|--profile|-s|--sandbox|-C|--cd|--add-dir|-a|--ask-for-approval)
            value=option ;;
        -*) ;;
        *)
            if [ "$positional" = no ]; then
                case "$arg" in
                    agents|exec|e|review|login|logout|mcp|mcp-server|plugin|\
                    app-server|remote-control|app|completion|update|doctor|sandbox|\
                    debug|queue|archive|delete|\
                    migrate-rollouts|migrate-nfs-db|unarchive|\
                    exec-server|features|help|cloud|apply|a)
                        exec codex "$@" ;;
                esac
                positional=yes
            fi ;;
    esac
done
if [ "$daemon" = yes ]; then
    set -- --no-daemon "$@"
fi
exec codex -c "$ASURA_CODEX_MCP" "$@"
