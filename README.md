# Two apps for the Uconnect 5" in the Alfa Romeo Giulietta

The 5-inch Uconnect radio in the Giulietta (built by Continental, who call it VP2) can run more than what Alfa put on it.
This project adds two full-screen apps to its APPS menu, with nothing but a USB stick. Radio, phone, settings and the original media
screens stay as they are.

*[Istruzioni in italiano](docs/installazione.md)*

![The APPS menu with MEDIA and DRIVE in the bottom row](docs/assets/readme/apps-menu.png)

## The apps

**MEDIA** shows what your phone is playing over Bluetooth, large enough to read at a glance. It switches to Bluetooth when you open it,
and shows the title, artist, album and time left. It also plays, pauses and skips. It works with music on a USB stick too.

| Night | Day |
|---|---|
| ![MEDIA at night](docs/assets/readme/media-night.png) | ![MEDIA by day](docs/assets/readme/media-day.png) |

**DRIVE** shows what the car already knows but doesn't tell you: turbo pressure, G-forces, power and torque, coolant temperature, your last trips,
and times for 0-100, 60-100 and 80-120. Tap the right or left half of the screen to change pages.

| Turbo and G-forces | Engine |
|---|---|
| ![Turbo page](docs/assets/readme/drive-live.png) | ![Engine page](docs/assets/readme/drive-engine.png) |
| **Trip** | **0-100** |
| ![Trip page](docs/assets/readme/drive-trip.png) | ![Sprint page](docs/assets/readme/drive-sprint.png) |

Both play a short animation when you turn the DNA switch:

![The Dynamic animation](docs/assets/dna-dynamic.gif)

## Will it work in my car?

It has been tested on **one car**: a 2016 Giulietta 1.6 JTDm with the TCT gearbox, 5-inch radio without navigation, software 12.00.24.01.

- **You need Uconnect LIVE.** Press APPS: if there is a Uconnect LIVE button, you have it. Without it the installer stops and changes nothing.
- **Other Giuliettas** with the same radio should work. DRIVE's numbers were checked on the 1.6 diesel only; turbo, power and fuel may be
  off with another engine.
- **Other cars** with a 5-inch Uconnect from the same years may have a close relative of this radio, but nobody has tried. DRIVE may show nothing there, or wrong numbers.
- **Other software versions** are untested. The installer checks the parts it relies on, but it does not check the version.

If you try it on a car that isn't the one above, please [open an issue](https://github.com/sl-ee-p/vp2-uconnect/issues) and say how it went.

## Install

> **The download is not out yet.** The USB stick has been rehearsed against a simulated radio. It will appear under
> [Releases](https://github.com/sl-ee-p/vp2-uconnect/releases) once it has also been tried in the car.

You need an empty USB stick formatted as FAT32, which is how most sticks up to 32 GB are sold.

1. Download `vp2-usb-install.zip` from [Releases](https://github.com/sl-ee-p/vp2-uconnect/releases) and unzip it onto the stick. The folder `AutoLaunch` must be at the top of the stick.
2. Park the car, ignition on, radio on.
3. Plug the stick in and leave it there for up to five minutes. The radio restarts by itself.
4. Press APPS. MEDIA and DRIVE are in the bottom row. Take the stick out.

To remove both apps, do the same with `vp2-usb-remove.zip`.

If nothing happened, put the stick back in your computer: `RESULT.txt` says what the installer did. More help is in the
[installation guide](docs/install.md).

## Before you try it

- This is a hobby project. It isn't made or approved by Alfa Romeo, Stellantis or Continental, and you use it at your own risk.
- The installer adds one folder and one registry entry per app. It doesn't replace any factory file and it isn't a firmware update.
- DRIVE only **reads** from the car. There is no code in it that sends anything.
- If a change ever stopped the radio from starting, we know of no way to repair it without opening it. That hasn't happened. During development
  the radio did reset itself twice while one of our test programs was running. Both times it worked normally after being switched on again.
- Set things up while parked, and use the timers only where it's allowed.

## How it works

The radio runs Windows CE 6. When a USB stick is plugged in, a factory program called AutoLauncher looks for a list of programs on it and runs those
whose checksum matches the list. Our installer starts that way, copies the apps and registers them the way the factory registers Uconnect LIVE.
The apps are written in C# for the .NET Compact Framework that is already on the radio.

The rest is in the [documentation](docs/README.md): how the radio is built, all 358 signals the car can send, how to write a plugin for
Uconnect LIVE, and a log of everything tried on the car, including what went wrong.

## Build it yourself

See [docs/building.md](docs/building.md). You need reference files from a copy of the radio's software. They belong to Continental, so they aren't in this repository.

## Licence

[MIT](LICENSE): use it, change it and pass it on, as long as the copyright notice stays with it. There is no warranty.

One part has its own licence: `android/VP2Companion/osmand-api` comes from [OsmAnd](https://github.com/osmandapp/OsmAnd) and is under
[GPL-3.0](android/VP2Companion/osmand-api/LICENSE). A companion app built with it has to follow the GPL-3.0 too. MEDIA and DRIVE don't use it.

## Names

Alfa Romeo, Giulietta, DNA and Uconnect are trademarks of their owners and are used here only to say what this software works with. The repository contains no
firmware and no factory files.
