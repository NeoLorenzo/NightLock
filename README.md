# NightLock

NightLock locks your Windows PC during the sleep hours you set, and keeps locking it again if you unlock it.
It never shuts down or closes anything, so unsaved work and overnight jobs (builds, downloads, AI agents) keep running.

<img src="docs/settings.png" alt="The NightLock settings window: schedule, messages, overnight-jobs check and the on/off switch" width="560">

## What it does

With the default settings (lock from 00:00 to 08:00):

- **23:30**: a small countdown appears in the top-right corner: "Bedtime in 29:59".
- **23:59**: an alarm plays and a full-screen message appears on every monitor telling you to save everything.
  You can dismiss it to finish saving; the countdown keeps going.
- **00:00**: the PC locks.
- **If you unlock before 08:00**: a full-screen message on every monitor reminds you why you set this up,
  and the PC locks again after 5 minutes. Each later unlock that night gets half as long as the one before
  (2.5 minutes, then 1.25, and so on, down to 10 seconds).
- **If the PC was off at midnight**: the same happens when you sign in.
- **If the PC slept through to the morning**: nothing locks.

Every time, message and duration can be changed in the settings window.

## Overnight jobs and sleep

Locking doesn't pause anything. **Sleep and hibernate do.** If Windows is set to sleep after some idle time,
it will go to sleep while locked, and every program stops until you wake it. The settings window reads your
power plan, plugged in and on battery separately, and warns you if the PC will sleep while plugged in, with a
button to open Windows power settings, where you can set sleep to "Never". If it only sleeps on battery, it tells
you to leave it plugged in overnight.

## Install

1. Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) if you don't have it.
2. Download `NightLock.exe` from the releases page and open it.
3. Adjust the settings, then click **Turn on**.

Turning it on copies NightLock to `%LOCALAPPDATA%\NightLock`, adds it to the Start menu, and creates one scheduled
task, "NightLock", for your user. The task runs at the warning time, when you sign in, and every time you unlock.
No admin rights needed.

To change settings later, search for NightLock in the Start menu. To remove it, click **Turn off** (which also
removes the Start menu entry), then delete `%LOCALAPPDATA%\NightLock`.

## It's not a prison

NightLock adds friction rather than making escape impossible. You can still end it in Task Manager or turn it off
in its settings. That's on purpose: it's for people who want a firm nudge to go to bed, not for locking out
someone else.

## Build from source

```powershell
dotnet test
dotnet publish src\NightLock -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

`NightLock.exe --preview` shows the unlock screen for 20 seconds without locking.

## License

MIT
