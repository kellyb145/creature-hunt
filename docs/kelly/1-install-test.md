# Guide 1: put the test app on both iPads

This checks one thing: can a home-made app be installed on the iPads for free? You do it once on each
iPad. Set aside about an hour, with both iPads, a charging cable that fits your PC, and your phone.

A few button names may differ slightly from what is written here, because Sideloadly does not publish
its exact Windows wording. If something looks different, stop and send a photo.

## Part A: a separate Apple account

Sideloadly needs an Apple account password, so use a new account made only for this. Never use your
main one.

Make it in the **Apple Music** app on the PC. The account.apple.com website kept refusing to send the
phone code, and this way worked.

1. Get an email address that has never been used with Apple. The simplest is a new free Gmail address
   made just for this. Adding `+ipad` to an existing Gmail address was tried and Apple refused it.
2. Open **Apple Music**. If it is signed in as you, sign out there first.
3. Click **Sign In** at the bottom of the left side, then **Sign In** again.
4. Click **Create New Apple Account**.
5. Enter the new email address, a new password that you do not use anywhere else, and your country.
   If it asks for a birthday, use your own adult one.
6. For payment, choose **None**.
7. Open the email Apple sends to the new address and verify it.
8. Do **not** sign in to this account on the iPads.

## Part B: set up the PC

1. Click **Start**, type `iTunes`, and look. If iTunes or iCloud is already there from the Microsoft
   Store, right-click it and choose **Uninstall**. Apple Music can stay.
2. Download iTunes from Apple: **https://www.apple.com/itunes/download/win64**
3. Open **https://sideloadly.io**. Type it yourself, because lookalike sites such as sideloadly.org
   exist.
4. On that page, click **Web iCloud**. The file is called `iCloudSetup.exe` and comes from Apple.
5. On the same page, click **Windows**. The file is called `SideloadlySetup64.exe`.
6. **Stop here and tell Claude "downloaded".** Claude checks that the files are genuine before you
   open them.
7. Run the iTunes installer and click through it.
8. Run the iCloud installer and click through it. You do not need to sign in.
9. Restart the PC.
10. Run the Sideloadly installer. Sideloadly does not sign its installer, so Windows may say it does
    not recognise the app. Once Claude has checked the file, click **More info**, then **Run anyway**.
    If Norton blocks it, stop and tell Claude. Do not turn Norton off.

## Part C: the first iPad

Get it ready:

1. On the iPad, open **Settings**, tap **General**, tap **About**. Write down the **iPadOS Version**.
2. Plug the iPad into the PC and unlock it.
3. If the iPad asks whether to trust this computer, tap **Trust** and enter its passcode.
4. If Apple Music is installed on the PC, iTunes will not show the iPad. That is fine. Carry on.

Install the app:

5. Open **Sideloadly**. The iPad's name should appear at the top.
6. In File Explorer, open `C:\AI projects\creature-hunt\build`.
7. Drag **InstallTest.ipa** onto the big **IPA** box in Sideloadly.
8. In the Apple ID box, type the email address of the new account from Part A.
9. Click **Start**.
10. Type the new account's password when asked, then the code Apple sends to your phone.
11. Wait until it says it is done. If it shows an error, take a photo and go to "If something goes
    wrong" below.

Allow it on the iPad:

12. Open **Settings**, tap **General**, tap **VPN & Device Management**.
13. Tap the new account's email address, then tap **Trust**, then **Trust** again.
14. Go back to **Settings**, tap **Privacy & Security**, scroll to the bottom, and tap **Developer
    Mode**.
15. Turn the switch on and tap **Restart**.
16. After the restart, unlock the iPad, tap **Enable**, and enter the passcode.
17. On the home screen, tap **Install Test**.

You should see **It works!** and a line like `Build 96c7295`.

## Part D: the second iPad

Do all of Part C again with the other iPad. Use the same new Apple account.

## Part E: check that it can be renewed

Free installs stop opening after 7 days unless they are renewed.

1. With one iPad still plugged in, drag **InstallTest.ipa** into Sideloadly again and click **Start**.
2. Open **Install Test** on that iPad and check that it still works.
3. In Sideloadly, look for an automatic refresh option and leave it on.
4. Once a week, plug each iPad into the PC with the PC on, and unlock it. Leave it for a few minutes.
   Sideloadly runs in the background and renews apps that are close to expiring.

### Optional: renew over Wi-Fi

This is still being tested. iTunes cannot do it while Apple Music is installed on the PC, because iTunes
then shows only podcasts and audiobooks. Apple's free **Apple Devices** app from the Microsoft Store has
the setting instead: plug in the iPad, click its name, click **General**, tick **Show this iPad when on
Wi-Fi**, and click **Apply**.

Apple Devices asks to remove an older Apple program. That is the part of iTunes that Sideloadly talks to.
After saying yes, installing by cable still worked, but the iPads did not show up over Wi-Fi. To go back, uninstall Apple Devices, run the iTunes installer again and
choose **Repair**, then restart the PC.

## What to tell Claude

For each iPad:

- the iPadOS version
- whether **It works!** appeared
- the code after the word **Build**
- any error, word for word or as a photo

Also say whether Part E worked. Hide the email address in any photo you send.

## If something goes wrong

| What you see | Try this |
|---|---|
| Sideloadly shows no iPad | Unlock the iPad, tap Trust, try another cable or port, open iTunes, then restart the PC |
| No **Developer Mode** in Settings | It appears only after an install attempt. Unplug the iPad, plug it back in, and look again |
| `InstallProhibited` | Settings, Screen Time, Content & Privacy Restrictions, iTunes & App Store Purchases, Installing Apps, **Allow** |
| `NP_E_CONN_FAILED` or `AFC_E_MUX_ERROR` | The Microsoft Store iTunes is still installed. Remove it and install the one from Part B |
| `anisette` in the message | Wait a few minutes and try again |
| "maximum number of installed apps" | A free account allows 3 of these apps per iPad. Remove one |
| Anything else | Send a photo. If Sideloadly will not work at all, the MacBook is the backup |
