# 63 — Beyond the factory Media screen, and phone notifications

*Written 2026-12-25 for the owner's two questions: what can VP2Media do that the factory Media screen cannot, and can the phone's notifications
appear over the screen without closing anything. Evidence labels as in docs/01 rule 8.*

## 1. Phone notifications

### 1.1 The factory's own message popup: works (DEVICE)

The factory HMI has a popup for incoming messages (`evPhoneIncomingSMS` → `PhOutsideSMSMessage`), fed by Bluetooth MAP, which every phone offers.
Tested with the Redmi, which the unit already had connected over MAP: a message put into its inbox (`content insert content://sms/inbox`, read 0) was
announced to the unit in the same second, and **the popup stood over the factory Radio**: "SMS", sender, time, and the buttons *Ascolta* (read aloud),
*Chiama*, *Ignora*, ✕. Nothing of ours runs on the unit for it, and nothing is closed.

| Seen | |
|---|---|
| Text of the message | **not shown**, only the sender and the time; *Ascolta* reads it aloud (STATIC; not tried) |
| Closing | **stays until touched** (one stood for about 5 min); a second message waits behind the first |
| Over our app | not seen: the test message was not sent (quoting mistake), then the unit switched off by its timer |
| Free text as the sender ("WhatsApp - Marco") | same: open |

WhatsApp and the like do not come through MAP by themselves. On Android a small app can read all notifications (`NotificationListenerService`, one
permission) and put a copy into the SMS inbox; that needs the `WRITE_SMS` right, given once over adb, or the app being the phone's SMS app. The copies
would have to be deleted again. On an iPhone only what iOS itself offers (UNKNOWN which apps).

### 1.2 A passive banner over factory screens: no (STATIC)

Only the program in focus may draw (`HS_CAFEGRAPHICSACCESSDLL` 0x10001524, docs/36, docs/40).

### 1.3 Our app, in two ways

| Way | What the driver sees | State |
|---|---|---|
| **Banner inside VP2Media** | sender and text for a few seconds over our own screen, then gone by itself | every part proven on its own: the phone link (docs/05: 154 KB/s, answers in 86–243 ms), partial repaint (docs/59 §12). To build: notification listener in VP2 Companion, banner in the app. Needs the companion on the owner's phone |
| **Popup from the background** | our screen comes up over Radio for a few seconds, then Radio again. The whole screen, not a strip | `ApplicationManager.RequestFocus(APP_PRIO1..3)` and `ReleaseFocus` (STATIC; HMI states `AppLow/Mid/HighPrioPopupShown`). That an unregistered program can come up over Radio and give the screen back is DEVICE (A2). Needs our app running beside LIVE (§3) |

**Recommendation:** the banner inside our app first; the factory popup as it is for real SMS; the background popup once §3 is proven.

## 2. What the app can do that the factory screen cannot

| | Idea | Needs | State |
|---|---|---|---|
| done | Bluetooth by itself on opening; the right title after every skip; seconds in step with the unit | — | on the unit |
| 1 | **Album cover** of what the phone plays (not possible over Bluetooth alone: `getAlbumArt` "not implemented" for BT, STATIC) | companion on the phone | link proven, decoding and drawing rehearsed |
| 2 | **Next songs, playlists, "like"** | companion | the phone's media session offers them; not started |
| 3 | **Lyrics** in step with the song | companion, a lyrics source | not started |
| 4 | **Next turn of the navigation** as a strip in the Media screen | companion | NavLink runs on the unit in LIVE (docs/03) |
| 5 | Notification banner | companion | §1.3 |
| 6 | Radio and music in one screen | two new reads and commands, each with a go | built, docs/60 |
| 7 | Shuffle and repeat over Bluetooth | — | the unit reads neither (11 and 2); `SetRandomMode` for BT untried |
| 8 | Songs heard on this trip | — | easy, file in our folder |
| no | Sound settings (bass, balance): no interface for C# apps, only a native one (docs/38 §2.2) | | |

Everything with "companion" needs VP2 Companion on the owner's own Android phone, or the Redmi staying in the car and only covering what plays on it.

## 3. Opening in 3 s instead of 14: both apps at once (STATIC, prepared, not run)

From tap to our first picture the unit needs about 14 s when Uconnect LIVE runs: 11 of them are "Chiusura applicazione". Reason found in
`CVTOAPPMANAGERDRV.DLL` `performStartApp` (0x100425c4): **if the app to start has `CategoryID` 1, AppManager looks for a running app of category 1
(`isCategoryRunning`) and stops it first.** We copied that 1 from UConnectApp. Any other number skips the step. All other uses of the number were read:
only 0 (configuration package), 254 and 255 (UpdateManager) are special; 2 is an ordinary, visible app.

- **Since 2026-12-28 `AppReg.cs` registers VP2Media with 1 again** (constant `Category`), as it has always been on the unit: that is what the public download needs, proved. For the way described here set it to 2.
- `AppReg.cs` registered with **CategoryID 2**. It takes effect with a new registration: `vp2app.py remove`, `install`, remote restart (docs/61 §4).
- Expected: LIVE keeps running, so NavLink and Hello too, and ours opens in about 3 s.
- Open: free memory with both running; which one the unit brings back after a restart; whether the APPS menu shows both as before.
- Back: register again with 1.
