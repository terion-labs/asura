// Run alongside the extracted AppImage libraries with the packaged subprocess.
#include "exclr8cef.h"
#include <stdbool.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>

static bool page_executed;
static bool browser_closed;
static bool frame_painted;

static void paint(int browser_id, const void *pixels, int width, int height) {
    (void)browser_id;
    if (pixels && width > 0 && height > 0)
        frame_painted = true;
}

static void title_changed(int browser_id, const char *title) {
    (void)browser_id;
    if (title && strcmp(title, "Asura renderer ready") == 0)
        page_executed = true;
}

static void closed(int browser_id) {
    (void)browser_id;
    browser_closed = true;
}

static void pump(void) {
    excef_do_message_loop_work();
    usleep(5000);
}

int main(int argc, char **argv) {
    excef_init_settings settings = {0};
    settings.root_cache_path = getenv("HOME");
    excef_set_init_settings(&settings);
    if (argc != 2 || excef_initialize_offscreen(1, argv, argv[1], NULL) != 0)
        return 1;

    excef_set_title_change_callback(title_changed);
    excef_set_browser_closed_callback(closed);
    int browser = excef_create_offscreen_browser(320, 240, 1.0f,
        "data:text/html,<script>setTimeout(()=>document.title='Asura renderer ready',2000)</script>",
        paint);
    if (browser <= 0)
        return 1;

    // The caller bounds the whole probe, including startup and shutdown.
    while (!page_executed || !frame_painted)
        pump();
    excef_close_browser(browser, 1);
    while (!browser_closed)
        pump();
    excef_shutdown();
    puts("The packaged Chromium renderer executed JavaScript.");
    return 0;
}
