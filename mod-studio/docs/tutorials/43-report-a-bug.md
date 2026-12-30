# 43. Reporting a bug in Mod Studio

## What it's for

Something in Mod Studio itself went wrong: a screen stayed blank, a button did nothing, something you made wasn't
saved. **Report a bug** sends what happened, with Mod Studio's logs, to the LoKR modding report server, where whoever
makes Mod Studio reads it. You see what goes with it first, and nothing leaves your computer until you press **Send**.

A problem in the game itself (in a fight, on the map) has its own **Report a bug**, in the game's options window.

## Before you start

- Nothing: it works from any screen, with or without the game running.

## Open it

1. Press **Settings** in the bar. **Report a bug** is the first section. Press **Report a bug…**.

   Where Mod Studio shows a failure of its own, it has a **Report a bug…** button beside it too, which opens the same
   window with the failure's words already in **What happened?**. For example, a quick fight that couldn't be started,
   or one the game's rules stopped in ([tutorial 40](40-quick-fight.md)).

Mod Studio takes a picture of itself as it was, without the Settings window, when you open it.

## Say what happened

2. In **What happened?**, write what you did, what you expected, and what happened instead. A report can't be sent
   without it (up to 4000 characters).
3. In **Contact**, put a Discord name or an email if you want an answer. You can leave it empty.

## Choose what goes with it

4. Look at **What goes with it**:
   - **A summary and Mod Studio's logs** always go. The summary says Mod Studio's version, your system, the game it's
     linked to, where you were (the screen, the mod, the character or ability open), what you did last and Mod
     Studio's settings. Your home folder is written as `~`, and nothing that looks like a password or a key is
     included.
   - **The game link's log**, **The mods list** (each mod's name and version) and **A picture of Mod Studio** are
     ticked. Untick any you'd rather keep.
   - **The open mod's files** is not ticked. Tick it when the problem is about your mod's files: they go with it, up to
     8 MiB in all, and a file over 2 MiB is left out (the summary names each file left out). It can't be ticked when no
     mod is open.

## Send it

5. Press **Send**. Mod Studio makes the report, saves it on your computer, then sends it, showing how far it got.
   **Cancel** stops sending (the saved report stays).
6. When the server has it, the window says **Sent, report** and an id, such as `20261225-7f3a9c`. Press **Copy id**
   and mention the id when you ask for help: it is how your report is found. **Show the folder** opens the folder the
   report is saved in.

Instead of sending:

- **Save only** saves the report without sending it, and says where.
- **Look at it first** saves it and opens its folder, so you can open the zip and read every file before you decide.
  When you're happy with it, press **Send**: it makes the report again, as the ticks say, and sends that.

## When it isn't sent

The window says **Not sent** and why, in plain words, and where the report is saved anyway. The usual reasons:

- **No network**, or **the report server didn't answer**: check your connection and press **Send** again later.
- **Too many reports came from your address**: the server takes a few reports at a time from each address; it says
  how long to wait.
- **The report is bigger than the server takes** (16 MiB): untick **The open mod's files** and send again.
- **The report server is full for now**: try again in a few days, or send the saved zip another way.

## Where reports are kept

Every report Mod Studio makes is a zip in the `reports` folder of Mod Studio's settings folder, the last 10 kept: on
Linux `~/.config/unity3d/LokrModding/LoKR Mod Studio/reports`, on Windows `AppData\LocalLow\LokrModding\LoKR Mod
Studio\reports` in your user folder. The window says where. Reports sent are kept on the report server
for 180 days.

You can also send a saved zip by hand to whoever makes the mod or the program the problem is about.
