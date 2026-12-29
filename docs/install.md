# Installing MEDIA and DRIVE

*[In italiano](installazione.md)*

The short version is in the [README](../README.md#install). This page is for when you want more detail or something didn't work.

## What you need

- An Alfa Romeo Giulietta with the 5-inch Uconnect radio. Only one has been tested so far, see [the README](../README.md#will-it-work-in-my-car).
- **Uconnect LIVE** in the APPS menu.
- A USB stick you can erase, formatted as FAT32. Windows offers FAT32 for sticks up to 32 GB (right-click the stick, Format). On a Mac use Disk
  Utility and choose "MS-DOS (FAT)".

## Preparing the stick

Unzip `vp2-usb-install.zip` onto the empty stick. It should look like this:

```
AutoLaunch/
LICENSE.txt
READ ME - LEGGIMI.txt
```

The usual mistake is a folder in between, such as `vp2-usb-install/AutoLaunch`. The radio only looks at the top of the stick. Don't start the `.exe` files on
your computer: they are for the radio.

## In the car

1. Park. Ignition on, engine off is fine. Radio on.
2. Plug the stick into the car's USB port. The radio may jump to its own media screen; that is normal.
3. Wait up to five minutes and don't pull the stick out. If the radio has only just been switched on, the installer first waits until it has been running for
   three minutes.
4. The radio restarts by itself, once.
5. Press APPS. MEDIA and DRIVE are there. Take the stick out.

The first time you open an app takes several seconds. Uconnect LIVE and MEDIA are never open together: opening one closes the other.

## Updating

Use the newer `vp2-usb-install.zip` in the same way. The installer closes the apps and replaces their files. The radio doesn't restart this time; open the
apps again from APPS.

## Removing

Unzip `vp2-usb-remove.zip` onto the empty stick and plug it in as above. After the restart both apps are gone from the menu, along with their files and settings.
**That includes DRIVE's saved trips, best times and wear log** (a line per drive with battery, warm-up and wheel speeds; it never leaves the radio by itself). An update keeps them.

## The songs you saved

A tap on the title in MEDIA saves the song. To get the list, plug in either stick, even if there is nothing to update: `SONGS - BRANI.txt` is then at the top of it, one line per song with
date, artist and title. `vp2-usb-remove.zip` brings the list out before it removes the app.

## If something didn't work

Look at the stick on a computer. `RESULT.txt` is written by the installer.

| What you see | What it means |
|---|---|
| No `RESULT.txt` | The radio never started the installer. Check that `AutoLaunch` is at the top of the stick and that the stick is FAT32, or try another stick |
| "this unit has no Uconnect LIVE" | The apps rely on it. Nothing was changed |
| "this unit is not like the one we tested on" | The installer found something it doesn't know and stopped. Nothing was changed |
| "the app does not close" | Switch the radio off and on, then try again |
| "something went wrong" | A step failed. On a first installation, what had been copied is taken out again |
| "two earlier runs did not finish" | Please don't keep trying. Open an issue |

For the last three, [open an issue](https://github.com/sl-ee-p/vp2-uconnect/issues) and attach the folder `AutoLaunch/LOG` from the stick. It holds what the
installer did and, after a removal, the radio's list of apps. There is no personal data in it.

## The factory's DNA message

The radio has its own message for the DNA switch, and it covers our animation. You can turn it off in the radio's settings, at the bottom of the list ("Messaggi DNA" in Italian).
