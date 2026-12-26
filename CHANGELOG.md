# Changelog

## 0.1.1

- Fixed the Singularity deletion effect by rendering the outgoing snapshot independently of the board layout and coordinating the remaining cards' movement.
- Reduced unnecessary allocations by enumerating realized note containers and caching the actual unsaved-changes state.
- Improved checklist scrollbar spacing while retaining the original auto-hiding appearance.
- Added the MSIX distribution path, package-local data storage and packaged startup support.
- Documented the Windows performance and memory audit. In the measured 120-cycle workload, cumulative managed allocations decreased from 80.8 MiB to 44.8 MiB. The measured request to open the board with 50 notes decreased from 503 ms to 377 ms. These results apply to the tested system and workload.

## 0.1.0

- Initial portable Windows release with sticky notes, checklists, global shortcut, system tray, local JSON storage, adjustable board transparency and configurable animations.
