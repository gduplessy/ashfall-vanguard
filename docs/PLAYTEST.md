# Gameplay comparisons

Use a fresh reviewer for each comparison. The builder should see the verdict and the relevant timestamps only after the reviewer has chosen a winner. This follows the [original Claude of Duty prompt](https://github.com/mshumer/Claude-of-Duty/blob/main/prompt.md) and [Gauntlet Loop](https://somethingbig.ai/gauntlet-loop) approach.

## Reproduce the trace

1. Run the Windows preview capture commands in the [README](../README.md#common-commands) with a new capture name. The player uses a fresh in-memory save. It opens the map and formation, checks a hero swap, restores the original leaders and plays a 15-second mouse trace in each mode. Interactive play uses the normal save.
2. Review the menu, map, formation and hero images. Confirm both videos contain 450 visible frames and the player log contains no exceptions. Check the log for stripped post-processing effects separately. A black or truncated replay is invalid.
3. Compare matching windows from the previous build and the candidate. For external comparisons, use locally available footage and preserve the original aspect ratio. Keep the answer key outside the review folder. The commands emit two anonymous, silent 30 fps clips and print the answer to the caller.
4. Give a reviewer only the two clip paths and the criteria below. Ask for a forced choice, timestamps, the strongest objection to the winner and the limits of the evidence. Inspect the failure frame, change the game and repeat with a new reviewer.

| Mode | Candidate window | Reference window | Review criteria |
| --- | --- | --- | --- |
| Lane | Zone 1, 0–8 s | [They Are Coming!](https://apps.apple.com/us/app/they-are-coming/id1588867216), 11.5–19.5 s | Steering, gate legibility, squad growth, pickup feedback and engagement |
| Arena | Zone 5, 1.5–9.5 s | [Galaxy of Heroes](https://apps.apple.com/us/app/star-wars-galaxy-of-heroes/id921022358), 15–23 s | Readable decisions, attack warnings, hit reactions and tactical consequences |

Both reference windows came from promotional footage. The arena montage includes cuts. These reviews measure visible action in short samples. They cannot establish live input latency, audio quality, thermal load or sustained device performance. Reference media stays out of the game and repository.

## Full battles

Run `tools/preview.ps1 -Capture full-battles -FullRun` with a new capture name. The first 450 frames of each mode are encoded as usual. Steering continues beyond the preview window. The player captures one still every five seconds after the opening and waits up to 120 seconds of replay time per battle for a report. A loss also counts as a completed fight. Review `result-lane.jpg` and `result-arena.jpg` for the actual outcomes. This trace takes Zone 5 directly after Zone 1 and does not model a typical campaign loadout.

The separate `victory.jpg`, `nextZone.jpg`, `ratedMap.jpg` and `defeat.jpg` screens use isolated sample outcomes to check layout and button routing. They are separate from the gameplay results. A fixed 30 Hz recording cannot measure phone frame rate.

## Regression checks

- Check the opening crew rescue on both sides (odd and even campaign zones). Collecting it grants three soldiers once. Passing it costs nothing. In both cases the hint should switch to gate selection.
- Verify that the first gate is readable at frame zero. Confirm the panels fade over the formation while the numbers stay visible.
- Follow the first targeted squad from the slam warning through the evacuation and impact. Check the next supply drop against the cast announcement.
- Exercise overlapping hazards, pausing during effects, repeated battle entry, muted audio and retreat in interactive play.
- Run the simulator, balance sweep and Unity EditMode suite after gameplay changes. Verify touch and shader behavior separately on the target Android GPU.
