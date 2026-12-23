# Pause

A minimal screen break timer for Windows 10 and 11. Choose 15, 30, 45, 60, 75 or 90 minutes, or type a custom duration from 1 to 1440 minutes. Pause shows the remaining time on all monitors, then celebrates the completed break.

## Install

Download [Pause-Windows.zip](https://github.com/jichoi33/Pause/releases/latest/download/Pause-Windows.zip), extract it and run Install.cmd. Open **Pause** on the desktop. Click **5-second test** to preview the break and completion screens immediately. Installation registers a per-user sign-in task. Source builds need the .NET Framework 4.8 Developer Pack and internet access. Build.cmd verifies and embeds NLayer 1.16.0 from NuGet. See [Readme.txt](Readme.txt) for details and removal instructions.

## Update

Choose **Check for Updates** in the duration picker. Confirm the version to download and restart. Pause verifies the release checksum and assembly version before replacing the executable. It contacts GitHub only when requested.

## Celebration sound

Click **Sound** and choose an MP3 or a mono/stereo PCM or 32-bit float WAV. Set volume (0% mutes), start and length in seconds (up to 300 seconds). Use **Preview** to listen, then **Save**. **Use default** selects the [original Crystal chime](MUSIC.md). **Cancel** discards edits.

Pause keeps a local copy, playback clip and settings in %LOCALAPPDATA%\Pause\Sound, outside the installation. You can move the original after saving. App updates leave this folder intact. No audio is uploaded. Delete this folder with Pause closed to clear sound data.

## Publish

Change the assembly version in Pause.cs to a new X.Y.Z.0 and push to main. GitHub Actions builds the Windows executable and publishes vX.Y.Z with a checksum manifest and an installation ZIP. Existing releases are skipped. The updater covers the executable. Changes to the sign-in task or external assets may require running the installer.
