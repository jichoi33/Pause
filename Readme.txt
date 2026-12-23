Pause 3.3 for Windows 10 and 11

Extract the ZIP and run Install.cmd after your current break ends.
The release includes Pause.exe. Source builds use the Windows .NET Framework compiler.
Approve the Windows prompt if needed to update the logon task.

Open Pause on the desktop. Choose a preset or enter 1 to 1440 whole minutes.
Click Start Break or press Enter. Before starting, you can click Cancel or
press Escape to close the picker. Click 5-second test for an immediate preview without saving a session.

During a break, the countdown covers all monitors. Pause blocks ordinary
keyboard and mouse input. There is no in-app shortcut to end a break early.
Windows security controls (Ctrl+Alt+Delete) remain available. System tools,
privileged apps, touch, stylus and other input devices can bypass the overlay.

When time expires, input is released. Click Done to stop the sound and exit.
The celebration shows the planned duration, including time asleep or powered off.
Pause does not track activity. Signing back in resumes the saved deadline.
A session from an older version may finish without a duration label.

For upgrade compatibility, Pause uses the existing %LOCALAPPDATA%\Lock20
folder and Lock20-Resume task name. Use the new Pause desktop shortcut.
To uninstall, remove the task named in task-name.txt in Task Scheduler,
then delete the installation folder and the two Pause desktop shortcuts.

Select Check for Updates in the duration picker and confirm to install a new
release. Pause checks the executable against the SHA-256 value published
with the release, then restarts. The previous binary is kept as Pause.previous.

Select Sound to choose a local MP3 or mono/stereo PCM or float WAV.
Set volume (0% mutes), start and length in seconds (up to 300 seconds).
Preview plays the selected section. Click Save to keep your changes.
Choose Use default and Save to return to the built-in Crystal chime.
Pause saves the source copy, clip and settings in %LOCALAPPDATA%\Pause\Sound.
They stay local across updates. To clear sound data, close Pause and delete
that folder. This does not affect the original file.
