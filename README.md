# Chromalamp

Matches your Philips WiZ lamp to your live screen colors. Tray app for Windows with auto-start, hotkeys, a live dashboard, manual color control while paused, and a settings page.

Settings are saved in `%AppData%\Chromalamp\settings.json` with the same keys as the Node.js script (LAMP_IP, SMOOTHING, SATURATION_BOOST and so on). The activity log is in `%AppData%\Chromalamp\latest.log`.

## Get the .exe (no Visual Studio needed)

1. Unzip the file. Open the unzipped folder until you see `Chromalamp.csproj`, `app.ico` and `Program.cs`. (If you see another folder with the same name inside, go into it.)
2. Go to github.com/new, type a name, click **Create repository**.
3. Click the **uploading an existing file** link. Select everything INSIDE the folder (not the folder itself), drag it into the page, wait until it finishes, then click **Commit changes**.
4. Click the **Actions** tab. Wait 2 to 5 minutes for a green check. (If nothing starts, click the workflow name, then **Run workflow**.)
5. When the check is green, open the repo's **Releases** page (right side of the repo page, or `github.com/<user>/<repo>/releases/latest`) and download `Chromalamp.exe`. Double-click it. If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**.

If the Actions build fails, open the failed step, type `error` in **Search logs**, and paste those lines to Claude.

## First run

1. In the WiZ app, turn on **Allow local communication** in the security settings.
2. Open the **Lamp** page and click **Scan network**, or type the IP (default 192.168.1.4).
3. Press **Start** on the Dashboard. Default hotkey: Ctrl+Alt+L pauses and resumes.
4. Turn on **Start with Windows** on the General page to launch quietly in the tray at sign-in.
