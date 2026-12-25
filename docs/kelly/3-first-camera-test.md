# Guide 3: a quick check on one iPad

This checks that the app runs on a real iPad: the camera, finding surfaces, saving a room and showing the creature (an
orange ball for now). It takes about 5 minutes. Use the **iPad A16**, because Guide 4 starts with it.

## Install it

1. Plug the iPad into the PC and unlock it.
2. Open **Sideloadly** and check that the iPad is listed at the top.
3. In File Explorer, open `C:\AI projects\creature-hunt\build`.
4. Drag **CreatureHunt-f0e72b1.ipa** onto the big **IPA** box. It is a different file from InstallTest.ipa.
5. Use the same Apple account as before, then click **Start**.
6. Wait until it says it is done.

## Try it

If you see a small gear in the top right corner, you have a newer version. To get to the test screen, hold the gear for 3
seconds, type the answer to the sum, tap **OK**, and tap **Test screen**. A newer version always opens at the start screen, so
do this again every time you have closed the app.

1. On the iPad, open **Creature Hunt** and hold it sideways. You may see a Unity logo first.
2. When it asks to use the camera, tap **Allow**. You should see the room live.
3. Look at the white line at the very bottom. It should end in **Build f0e72b1**.
4. Tap **Scan** and walk slowly around for about a minute, pointing at the floor and furniture. Colored surfaces with a
   word on them should appear.
5. Point the dot in the middle at the floor. It turns green. Tap **Place creature**. An orange ball should appear there.
6. When **Save room** is no longer grey, tap it. The yellow text should say `Saved room (save 1, ...)`.
7. Tap **Host**. When it asks to find devices on your local network, tap **Allow**. After 20 seconds it may say
   `Can't find the other iPad...`. That is expected, because there is no other iPad yet.
8. Close the app fully: swipe up from the bottom edge and stop in the middle, then swipe Creature Hunt up and away.
9. Open it again. (In a newer version: the gear and the sum first.) Wait until the white line says `ARKit: tracking`, then
   tap **Reopen room** and look around. The orange ball should come back where you put it, usually within 30 seconds.
10. Tap **Results**, then **Close**.

If every step worked, go on to Guide 4.

## What to tell Claude

- which step was the first that did not work, if any, and what you saw
- whether the ball came back in the right place after step 9
- whether the picture stayed smooth, stuttered, or the app closed by itself
- any yellow message, word for word or as a photo, with your email address hidden

## If something goes wrong

| What you see | Try this |
|---|---|
| `Creature Hunt can't see...` or a black screen | Settings, **Apps**, **Creature Hunt**, turn **Camera** on, then close the app fully and open it again |
| The app closes by itself | Open it once more. If it closes again, tell Claude at which step |
| "Untrusted Developer" | Settings, **General**, **VPN & Device Management**, tap the account, tap **Trust** |
| "maximum number of installed apps" | A free account allows 3 of these apps per iPad. Delete one you do not need |
