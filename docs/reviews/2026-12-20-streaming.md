# Agent streaming and browser recovery

## Findings

With 500 committed messages and growing ASCII output, 157 reads of the real runtime snapshot allocated **17.68 MB instead of 127.60 MB**, a reduction of 86.1%. The revised chat view model independently allocated **87.7% less** when refreshing the same number of rows.

| Committed messages | Prior history read, MB | Revised history read, MB | Prior view model, MB | Revised view model, MB |
| ---: | ---: | ---: | ---: | ---: |
| 1 | 0.345 | 0.100 | 0.879 | 0.780 |
| 100 | 22.094 | 0.100 | 5.065 | 1.153 |
| 500 | 110.014 | 0.100 | 21.613 | 2.660 |

History reads in this table isolate unchanged messages with empty provisional text. At 500 rows, 157 warmed reads fell from 110,014,296 bytes to 100,480 bytes. The runtime reuses only immutable protected rows when both the exact message list and workspace protection revision still match. A newly disclosed value or a discarded placeholder invalidates the projection. The runtime rechecks the revision after projecting all fields, releases cached history on clear and disposal, and always protects provisional output afresh. A new disclosure also masks the attachment preview's own filename.

All 303 focused runtime tests passed. New cases cover late disclosure, mutation attempts, placeholder pruning, clearing, disposal, Japanese and Chinese output, and secrets split across fragments. The view model still compares existing rows. The runtime still scans growing provisional text at each refresh.

### Progress and language

With 10,000 one-character chunks and one read after each 64 chunks, the provisional display was nonempty on **157 of 157** reads for repeated `yes ` and **0 of 157** reads for both `日本語。` and `已完成。`. Committed protection preserved all 10,000 characters in each case. The current guard waits for ASCII whitespace. The existing working indicator can show a busy state until commitment but cannot convey how much text has arrived.

Keep the guard. Report progress using a coarse received-character count or elapsed time independent of the withheld text. In a separate check, a synthetic disclosed multiword value remained masked at every character split after English, Japanese and Chinese prefixes. Keep split-boundary tests for unknown token formats and newly disclosed values as the protection rules evolve.

| Total characters | Reads | ASCII streaming mask, MB | Batched append simulation, MB |
| ---: | ---: | ---: | ---: |
| 2,500 | 40 | 1.184 | 0.112 |
| 5,000 | 79 | 4.508 | 0.418 |
| 10,000 | 157 | 17.582 | 1.615 |

Doubling output nearly quadrupled cumulative allocations in both loops. Accumulate fragments in a bounded buffer per generation. Measure masking separately before reusing any protected prefix, since a later disclosure can change what earlier text is safe to show.

## Browser recovery

A deterministic fake renderer reproduced an interrupted governed navigation that remained pending after 21 successful renderer replacements. The surface announced recovery while subsequent navigation returned `NavigationInProgress`. Disposal finally released the original caller. Two exit notifications from the same view produced one replacement. Queued failures after disposal created none, and a fresh simulated profile could navigate.

The browser recovery branch now completes the interrupted operation with a nonretryable renderer failure, drops only the old view's navigation drain after replacement, rejects queued navigation after disposal and ignores duplicate attempts following a terminal replacement failure. No action replays automatically. All 112 Release `BrowserSurfaceTests` passed, including cancellation before recovery, stale events, factory failure, repeated exits and disposal. The fixture uses the real surface with a recording view, public test destination policy and a queued dispatcher. It does not run CEF, switch real user profiles or exercise OS quit.

## Reproduction

- macOS arm64, repository SDK 10.0.405, .NET 10.0.16. One low-priority process, one logical processor exposed, tiered compilation disabled. One warmup and median of three runs. Bytes use `GC.GetAllocatedBytesForCurrentThread` and decimal MB. Builds ran concurrently and timing varied substantially across repetitions. Allocation counts were stable.
- Feed an immutable array of prebuilt assistant messages with stable IDs and short plain text to the actual `GovernedAgentRuntime.Snapshot` getter, with an empty provisional string and a real `WorkspaceChatSecrets` instance. Repeat with the same list in a new snapshot at each increasing 64-character prefix and verify the projected output. The isolated fixture seeds only the fields needed by the getter. No vault, model or network is used.
- Independently call the actual parameterless `AgentChatViewModel.Refresh` with a stub runtime supplying prebuilt snapshots and growing ASCII text. Assert the first committed row retains object identity. Compare the prior per-row construction loop and the revised `SynchronizeMessages` path. These are separate measurements, excluding drawing and frame scheduling.
- Bind the private `ProtectStreamingText` method once and supply cumulative prefixes every 64 characters plus the final partial batch. The append estimate separately reproduces `accumulated + string.Concat(fragments)` with prebuilt batches. It excludes event delivery, filtering and locking. Actual reads depend on 33 ms UI pacing and event batching. The values are cumulative managed allocations, not retained memory or end-to-end latency.
