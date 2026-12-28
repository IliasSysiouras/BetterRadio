BetterRadio - Internet Radio Player
====================================

FRESH INSTALL
-------------
1. Run BetterRadio-Setup.exe
2. Launch BetterRadio from the desktop shortcut or Start Menu
3. Click "+ Add station" to add your first radio station

MIGRATING FROM ANOTHER PC
--------------------------
Stations only (recommended):
  1. On your OLD PC: Settings (gear icon) > Stations backup > Export...
     and save the .json file
  2. On your NEW PC: install BetterRadio, then Settings > Stations backup >
     Import... and pick that file
  Import adds stations to the existing list and skips ones already there
  (same stream URL).

Stations AND settings (volume, autoplay, etc.):
  On your OLD PC:
    1. Open File Explorer and paste this in the address bar:
         %APPDATA%\BetterRadio
    2. Copy the entire BetterRadio folder (contains settings.txt and stations.json)
  On your NEW PC:
    1. Run BetterRadio-Setup.exe
    2. Open File Explorer and paste this in the address bar:
         %APPDATA%
    3. Paste the BetterRadio folder there
    4. Launch BetterRadio - all your stations and settings will be restored

ADDING A STATION
-----------------
1. Click "+ Add station" at the bottom of the sidebar
2. Fill in the fields:
     NAME       - Station name (e.g. "Vanilla Radio")
     STREAM URL - Direct stream URL, http:// or https:// (e.g. https://stream.example.com:8012/stream)
     LOGO URL   - (Optional) http:// or https:// URL to a station logo image
3. Click "Add"
4. The station appears in the sidebar - click it to start listening

   Tip: You can find stream URLs on station websites or directories
   like radio-browser.info. Look for direct MP3/AAC stream links.

MANAGING STATIONS
------------------
  Edit     - Hover over a station and click the pencil icon
  Delete   - Click the X on a station, then click again to confirm
  Favorite - Click the star to pin a station to the top of the list
  Reorder  - Drag a station up or down (favorites and other stations
             are ordered separately)

SLEEP TIMER
-----------
Settings > Sleep timer: Off / 15m / 30m / 60m. Playback fades out over the
last 20 seconds and stops. The remaining time shows in the top bar.
The timer is not kept after closing the app.

SETTINGS & DATA
---------------
All user data is stored in:  %APPDATA%\BetterRadio\

  settings.txt  - Volume level, last station, autoplay preference
  stations.json - All stations (name, stream URL, logo, favorites)

BUILD
-----
Run build.cmd from the source folder (needs .NET Framework 4.x csc.exe and
NSIS 3.x). Produces BetterRadio.exe and ..\BetterRadio-Setup.exe.

Code signing (recommended - unsigned, rarely-seen binaries are what antivirus
machine-learning engines such as Trend Micro Apex One PML tend to flag):
  1. Import a code-signing certificate into Cert:\CurrentUser\My
     (or use a token/HSM whose cert shows up there).
  2. set SIGN_THUMBPRINT=<the certificate's SHA1 thumbprint>
     optional: set SIGN_TS=<RFC 3161 timestamp URL>  (default DigiCert)
     optional: set SIGNTOOL=<path to signtool.exe>   (default: PATH, then Windows SDK)
  3. Run build.cmd. BetterRadio.exe, Uninstall.exe and BetterRadio-Setup.exe
     are signed and verified. Needs NSIS 3.08+ and the Windows SDK signtool.
  Without SIGN_THUMBPRINT the build is unsigned and prints a warning.
  An internal-CA or self-signed certificate only helps on machines that
  trust that CA (deploy it via GPO/Intune); signtool verify /pa will fail
  on the build PC if it doesn't trust the chain.

UNINSTALL
---------
Via Windows Settings > Apps > BetterRadio, or run Uninstall.exe
from the install directory at %LOCALAPPDATA%\Programs\BetterRadio\
The installer/uninstaller asks a running BetterRadio to exit (also from the
tray). If it is still running after 5 seconds you are asked to exit it.
