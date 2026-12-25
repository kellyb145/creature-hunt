# Guide 4: the two-iPad test

This checks the three things the whole game depends on:

- Both iPads see the creature in the same real spot.
- A saved room opens again on another day.
- A room can be saved again with more in it.

There are still no real creatures. The creature is an orange ball.

It takes two sittings:

- **Day 1:** about 30 minutes, with both iPads.
- **Day 2:** about 15 minutes, with one iPad, at least 8 hours later and within 7 days. Choose a time when the light is like Day 1.

Do not install another version of Creature Hunt between Day 1 and Day 2.

If you see a small gear in the top right corner, you have a newer version. To get to the test screen, hold the gear for 3
seconds, type the answer to the sum, tap **OK**, and tap **Test screen**. A newer version always opens at the start screen, so
do this again every time you have closed the app.

Do not update iPadOS on either iPad between now and Day 2. The two iPads must have the same version to work together.

**On Day 1, from Scan until the last Measure, keep both iPads in Creature Hunt.** The app keeps the screens on, but if
either iPad locks, goes to the Home Screen, or takes a call or FaceTime, the positions afterwards can be off without any
sign of it. If that happens, start Day 1 again from **Scan and save the room**.

If you ever do Day 1 again, first delete Creature Hunt from both iPads and install it again, so that old readings are
not mixed in with the new ones.

## What is on the screen

- **Buttons:** Scan, Save room, Reopen room, Host, Join, Place creature, Measure, Results. A grey button cannot be used yet, and a grey line near the bottom says why.
- **The dot** in the middle is where the iPad is aiming. It is green on a surface and red when it is not on one.
- **Yellow text** at the top is a message or a problem.
- **The white line** at the very bottom is the status, for example `ARKit: tracking | Shared: Together | Room 1 | Peers 1 | Build f0e72b1`.
- **Flat surfaces** the iPad has found are colored, with a word on them.

## Before you start

1. Stick a masking tape **X** on the floor near the middle of the room, about a foot across. A rug or a floor with a pattern works better than a plain shiny floor.
2. Turn on the lights you normally use in that room.
3. The **first iPad** is the iPad A16. It saves the room and is in charge. The iPad 9th gen is the **second iPad**.
4. On the first iPad, open Settings, **Privacy & Security**, **App Privacy Report**, and tap **Turn On App Privacy Report**.
   This shows afterwards whether Creature Hunt talked to anything besides the other iPad.

## Day 1: install on both iPads

Do this once for each iPad.

1. Plug the iPad into the PC and unlock it.
2. Open **Sideloadly** and check that the iPad is listed at the top.
3. In File Explorer, open `C:\AI projects\creature-hunt\build`.
4. Drag **CreatureHunt-f0e72b1.ipa** onto the big **IPA** box.
5. Use the same Apple account as before, then click **Start**, and wait until it says it is done. It replaces the earlier Creature Hunt.
6. On the iPad, open **Creature Hunt**, hold it sideways, and tap **Allow** for the camera.
7. Check that the status line ends in **Build f0e72b1**.

## Day 1: scan and save the room (first iPad)

1. Stand on the X, holding the first iPad, and tap **Scan**.
2. Walk slowly around the room for about a minute. Point the iPad at the floor, the furniture and the walls. Colored surfaces appear as it finds them.
3. When **Save room** stops being grey, tap it. The yellow text says `Saved room (save 1, ...)`.

## Day 1: join the iPads (both iPads)

1. On the first iPad, tap **Host**.
2. On the second iPad, tap **Join**.
3. On both iPads, tap **Allow** when it asks to find devices on your local network. Until both have done this, the first
   iPad may show `Can't find the other iPad...`. That is expected. It only matters if it is still there 30 seconds after
   both have tapped **Allow**.
4. Stand side by side near the X, both iPads pointing at the same part of the room.
5. Watch the status lines. The first iPad goes `Connecting`, `SendingMap`, `LiningUp`, then `Together`. The second goes
   `WaitingForMap`, `LiningUp`, then `Together`. Lining up can take a minute. Point the second iPad slowly at the places
   the first iPad scanned.
6. When both say `Shared: Together`, **start a 6-minute timer** on your phone. Do not tap **Host** or **Join** again from
   now on. It would start the count over.

## Day 1: place and measure (both iPads)

1. On the first iPad, put the dot exactly on the center of the X and tap **Place creature**. An orange ball appears on the X.
2. Look at the second iPad: the ball should be on the X there too.
3. On each iPad, put the dot on the center of the X and tap **Measure**. The yellow text says how many centimeters it
   measured. Only tap **Measure** when aiming at the X. If you tap it by mistake, tell Claude, because every reading
   counts.
4. Walk around the room with both iPads for the rest of the 6 minutes, at a normal pace. Look under and behind things.
5. When the timer goes off, come back to the X. On each iPad, aim at the center of the X again and tap **Measure** again.

## Day 1: surfaces and saving again

1. Walk past a table, a chair, the couch and a wall with the first iPad. Note the word on each colored surface:
   `floor`, `table`, `seat`, `wall` or `other`.
2. On the first iPad, tap **Save room** again. The yellow text should now say `save 2`.

## Day 1: results (both iPads)

1. On each iPad, tap **Results**, then take a screenshot:
   - **First iPad (A16):** press the top button and a volume button together.
   - **Second iPad (9th gen):** press the top button and the Home button together.
2. If the text goes past the bottom, scroll and take another screenshot.
3. Tap **Close**.

## Day 2: reopen the room (first iPad only)

At least 8 hours later, within 7 days, in similar light. Do these steps 5 times:

1. Stand near the X and open **Creature Hunt**.
2. In a newer version, do the gear and the sum first. Wait until the status line says `ARKit: tracking`. **Reopen room** stays grey until then.
3. Tap **Reopen room** and look around where you scanned on Day 1.
4. Wait until the orange ball appears, or until the yellow `This room doesn't look familiar...` message appears. That
   takes up to 30 seconds. Only then does the try count. Note whether the ball is on the X.
5. Close the app fully: swipe up from the bottom edge and stop in the middle, then swipe Creature Hunt up and away.

Then open the app once more (in a newer version: the gear and the sum first), tap **Results** and take a screenshot.

## What to tell Claude

- the **Results** screenshots: Day 1 from both iPads, Day 2 from the first iPad
- whether the orange ball sat on the X on both iPads on Day 1, and after each reopen on Day 2
- the words you saw on the table, chair, couch and wall
- any yellow message, word for word
- on the first iPad after Day 1: Settings, **Privacy & Security**, **App Privacy Report**. Is **Creature Hunt** listed
  under network activity, and if so, which addresses? It should not be there at all.
- anything odd, such as stutters, the app closing, or a button that stayed grey with a reason that made no sense

To get screenshots to the PC, email them to yourself or use whatever you usually use, then drag them into this chat.

## If something goes wrong

| What you see | Try this |
|---|---|
| `Can't find the other iPad...`, still there 30 seconds after both tapped Allow | Settings, **Apps**, **Creature Hunt**, turn **Local Network** on, on both iPads. Then close the app fully on both and start Day 1 again from **Scan and save the room** |
| `Creature Hunt can't see...` or a black screen | Settings, **Apps**, **Creature Hunt**, turn **Camera** on, then close the app fully and open it again |
| `Both iPads chose Host...` or `Both iPads chose Join...` | Do what it says |
| `These iPads have different iPadOS versions...` | Stop and tell Claude |
| The second iPad stays on `LiningUp` | Stand where the first iPad started, then point slowly at the same walls and furniture |
| `This room doesn't look familiar...` on Day 2 | That counts as a try. Close the app fully and do the next try |
| "Untrusted Developer" | Settings, **General**, **VPN & Device Management**, tap the account, tap **Trust** |
| "maximum number of installed apps" | A free account allows 3 of these apps per iPad. Delete one you do not need |
