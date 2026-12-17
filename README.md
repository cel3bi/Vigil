# Vigil 🔒

Lock your PC without stopping what it's doing. A simple, free app for Windows!

![Vigil](docs/images/demo.gif)

[![Download](https://img.shields.io/github/v/release/celubos/Vigil?label=download&color=2f8f76)](https://github.com/celubos/Vigil/releases/latest/download/Vigil.exe) [![License](https://img.shields.io/badge/license-GPL--3.0-blue)](LICENSE)

## How does it work?

Press `Ctrl+Alt+L` when you walk away. Every screen goes black, and your keyboard and mouse stop working. Your downloads, games, renders and bots keep running like nothing happened.

When you're back, type your PIN and press Enter. That's it.

And if someone else tries to guess it? Your screens flash red, the alarm goes off at full volume, and Vigil can send a photo of them to your phone.

## Download

- [Windows](https://github.com/celubos/Vigil/releases/latest/download/Vigil.exe)

Then:

1. Open `Vigil.exe`
2. Click **Quick** and pick a PIN
3. Click **Finish**

Done! Press `Ctrl+Alt+L` to lock.

NOTE: Windows may say it "protected your PC". This is because Microsoft requires a costly certificate to remove that message (I'm not going to pay for that). Click **More info**, then **Run anyway**.

## Features

What makes it different from the normal Windows lock?

- Free and open source
- Nothing stops: everything you left running keeps going
- Simple: pick a PIN and you're done
- Private: no account, no ads, no tracking. It never goes online unless you turn on alerts or Discord
- Alarm: choose from 8 sounds or use your own, as loud as your speakers go
- Alerts: get a message on Discord (or [ntfy](https://ntfy.sh)) when someone touches your PC
- Camera: takes a photo and video of whoever set off the alarm
- Save the photos on your PC, in Google Drive, or both
- Every monitor is up to you: black, turned off, a clock, a picture, or left on
- A second PIN, in case someone makes you unlock it. It works like normal, but secretly sends you an alert
- USB alarm: know when someone plugs something in
- Can lock by itself when you walk away
- Lock it from Discord: type `/lock` in your server. `/status` tells you if it's locked. Nothing in Discord can unlock it
- Make it yours: themes, colors, your own picture, a note like "Back at 3"
- Hard to get around: `Alt+Tab`, the Windows key and Task Manager are blocked. If someone kills Vigil, the real Windows lock takes over

## Make it yours

Open **Vigil Settings** from the Start menu. You can change pretty much everything.

| | |
|---|---|
| ![Alarm](docs/images/alarm.png) | ![Monitors](docs/images/monitors.png) |
| ![Look](docs/images/look.png) | ![Camera](docs/images/camera.png) |

## Get alerts on your phone

Vigil walks you through it in the setup. The short version:

1. Make your own Discord server (it's free)
2. Go to **Server Settings > Integrations > Webhooks** and click **New Webhook**
3. Click **Copy Webhook URL** and paste it into Vigil

Keep that link to yourself. Anyone who has it can post in your channel.

## Lock it from Discord

Forgot to lock before you left? Type `/lock` in your Discord server and your PC locks. Type `/status` to see if it's locked.

1. Open **Vigil Settings > Alerts > Lock from Discord**
2. Click **Open the Developer Portal**, then **New Application**, and call it Vigil
3. Click **Bot**, then **Reset Token**, then **Copy**
4. Paste it into Vigil and click **Connect**
5. Add the bot to your server

Only admins can use it, and only in servers you own. Nothing in Discord can unlock your PC. Keep the token to yourself.

## A word of warning

Vigil stops people at your desk: roommates, siblings, coworkers. It does not stop a thief who takes the whole PC.

- **Set a Windows password.** Without one, anyone can press `Ctrl+Alt+Del` and walk right in
- Someone can still restart your PC or pull the plug
- Music and notifications still make noise
- The alarm is **LOUD** and flashes your screens. Turn that off in the settings if flashing lights bother you or anyone near you
- If you turn the camera on, tell the people you live with. Don't use it where people expect privacy

**You use this app at your own risk! I am not responsible for anything that happens to your PC, your ears or your friendships.**

## FAQ

- Q: I forgot my PIN!
- A: Press `Ctrl+Alt+Del` and sign in to Windows like normal. Then open Vigil Settings and click **Forgot it?**

- Q: It's stuck. Help!
- A: `Ctrl+Alt+Del` always gets you out. Worst case, hold the power button until the PC turns off.

- Q: One of my monitors stayed off
- A: Press its power button, or open Vigil again.

- Q: Can I still get in from my phone or another PC?
- A: Yes, with [RustDesk](https://rustdesk.com). Turn on **RustDesk while locked** in the settings.

- Q: Does it slow my PC down?
- A: No. It isn't even running until you lock (unless you want it to lock by itself or from Discord).

- Q: Is it safe? Does it steal my PIN?
- A: Nope. Your PIN is scrambled, encrypted, and never leaves your PC. See the code for yourself!

- Q: Does it work on Windows 10?
- A: Probably, but it's only tested on Windows 11.

- Q: Mac? Linux?
- A: Sorry, Windows only.

## Troubleshooting

- My antivirus doesn't like it: Vigil blocks the keyboard and covers your screens, which looks scary to an antivirus. [Let me know](https://github.com/celubos/Vigil/issues) which one it is
- Something else is broken: [open an issue](https://github.com/celubos/Vigil/issues) and add the log from **Settings > General > Log**

## Uninstall

**Settings > Apps > Installed apps > Vigil > Uninstall**

## Build it yourself

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download), then:

```bash
git clone https://github.com/celubos/Vigil
cd Vigil
dotnet publish src/Vigil -c Release -o out
```

Your `Vigil.exe` is in the `out` folder.

## Contributing

See [CONTRIBUTING.md](./CONTRIBUTING.md).

Found a way past the lock? Please [tell me privately](./SECURITY.md) first.

## License

[GPL-3.0](LICENSE). Use it, change it, share it. If you share your version, keep it open source too.

---

Made with ❤️ by [celubos](https://github.com/celubos)
