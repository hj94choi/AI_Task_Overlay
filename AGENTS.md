# Codex Buddy contributor guide

- See [README.md](README.md) for setup, user controls, data boundaries, and build commands.
- See [RELEASE.md](RELEASE.md) before committing or packaging. Keep user artwork, sound files, logs, credentials and binaries out of Git.
- SessionMonitor reads local events. Activity owns displayed state. Overlay owns the status window and passive sprite. MenuDismissal handles popup lifetime. CharacterSounds and TaskSound have independent settings.
- ProfileTransfer moves the active artwork and cues as one .buddy file. Keep user bundles private. See ProfileTransferTests and TransferFileTests for isolated migration and rejection coverage.
- Run `.\Build_Codex_Buddy.cmd` on an interactive Windows desktop. Use synthetic fixtures for config writes, session events and sound tests. Do not capture other windows or play test audio automatically.
- Exercise the native link and installer as described in the release checklist. Preserve the user's existing shortcuts, selected sounds, artwork and location.
