#include <stddef.h>
#include <ghostty/vt.h>

#if GHOSTTY_ASURA_EXTENSION_ABI != 2u
#error "Unexpected Asura libghostty-vt extension ABI"
#endif

_Static_assert(GHOSTTY_TERMINAL_OPT_PROGRESS_REPORT == 30, "Wrong progress option");
_Static_assert(GHOSTTY_TERMINAL_OPT_SEMANTIC_PROMPT == 31, "Wrong OSC 133 option");
_Static_assert(GHOSTTY_TERMINAL_OPT_PROGRAM_STATUS == 32, "Wrong OSC 7501 option");
_Static_assert(sizeof(GhosttyTerminalProgressReport) == 16, "Wrong progress layout");
_Static_assert(offsetof(GhosttyTerminalProgressReport, state) == 8, "Wrong progress state");
_Static_assert(offsetof(GhosttyTerminalProgressReport, progress) == 12, "Wrong progress value");

int main(void) {
  return ghostty_asura_extension_abi() ==
                 GHOSTTY_ASURA_EXTENSION_ABI
             ? 0
             : 1;
}
