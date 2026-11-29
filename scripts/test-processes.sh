#!/usr/bin/env bash
# Prints the test processes a test project runs in, one "<trx suffix>|<filter>"
# line each, for check.sh and test-section.sh.
#
# Avalonia's GlyphRun keeps, in a static field, the render interface of the
# first headless session in the process that shapes text. The app tests that
# draw with Skia therefore cannot share a process with the headless-drawing
# ones (see AgentAttachmentHeadlessApplication), so a project that holds them
# runs twice: everything else, then only the Skia trait.
set -euo pipefail

project="${1:?Usage: test-processes.sh <project.csproj>}"
project_directory="$(dirname "${project}")"

if grep -qs -F 'SkiaHeadless.Trait' "${project_directory}"/*.cs; then
    printf '%s\n' '|Rendering!=Skia' '.Skia|Rendering=Skia'
else
    printf '%s\n' '|'
fi
