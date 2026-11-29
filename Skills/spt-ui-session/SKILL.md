---
name: spt-ui-session
description: Start and remotely operate a Windows SPT 4 player client for interactive mod tests. Seed disposable Standard PMCs, switch profiles between cases, shut down the session, and analyze its logs.
---

# SPT UI sessions

Take the case IDs, starting inventory and expected results from the project's interactive test plan. Use the Windows player desktop and an SPT test installation with the mod combination the cases require.

## Start and identify the PMC

Use the installation identified by the user's request or the current test session. When resuming a run, its `test-profile.json` records the installation path in `instance`. If the target is still unclear, ask the user which SPT installation to test. Offer known matching paths when available and wait for their choice before preparing a profile or starting tests.

From the project root in PowerShell 7.6+, set `$skillDir` to the directory containing this `SKILL.md` and `$sptPath` to the selected SPT installation. The runner starts a suite under `reports/ui-<UTC timestamp>/` in the current checkout. It prints the suite’s `report.md` and a separate session folder for this invocation. [Session runner](scripts/Invoke-UiSession.ps1)

```powershell
& (Join-Path $skillDir 'scripts/Invoke-UiSession.ps1') -SPTPath $sptPath
```

Keep the runner alive while operating EFT. It checks for existing SPT processes and a busy backend port, baselines the logs and starts the server. It checks the local HTTPS launcher ping immediately and every 15 seconds until SPT returns `Pong!`, the server exits or four minutes elapse. A fresh invocation registers a unique Standard account, sets its USEC faction, nickname, face and voice through SPT, and verifies the PMC and Scav through EFT's profile-list route before launching. Record the printed nickname, client PID and run folder.

The default launch uses EFT directly on a launcher-prepared installation. When game files, patches or bundles need preparation, add `-UseLauncher`. Operate the stock launcher, select the printed account and click **Start Game**. The runner checks the launched client's account.

## Control the player window

Use Windows Computer Use to select the EFT player window. For a remote Windows host, run the helper on the game host and operate its interactive player desktop through the available remote desktop session. Target the remote desktop window when it is the surface exposed to the controller. The readiness marker and log paths belong to the game host.

Capture the current view. If the workstation asks for a language, complete that local preference. A faction, nickname, face or voice prompt is a failed seed check. Record the screen and quit that run. When the **main menu is visible**, acknowledge it within three minutes of EFT process start. In a second PowerShell session on the game host, set `$runDir` to the printed folder and create the marker.

```powershell
New-Item -ItemType File -Path (Join-Path $runDir 'main-menu.ready')
```

Open **Character** and match the nickname to the run before changing inventory or progression. For an already-running player client, use the current screen and the test profile identified for that session. An unidentified PMC is suitable for browse-and-cancel checks.

Locate each click, drag or key target in the current window. Recapture after dialogs, screen changes and remote desktop resizing. If input seems lost, reselect the window and inspect the stash, balance or counter before repeating a transaction. Record the screenshot and exact input error for an unsupported gesture, and continue independent assertions.

## Change or revisit a profile

A suite can request a fresh Standard PMC at any case boundary. Record the case and run folder, exit through the game menu and wait for the runner to finish. For another fresh PMC in the same suite, repeat the command with `-OutputRoot (Split-Path -Parent $runDir)`. To revisit a seeded PMC, pass `-ResumeRun $runDir`. The runner checks the installation and account identity, loads the current save from SPT and adds a new session to the same report. Use this for reload assertions and A → B → A comparisons. Resuming an older run folder without a suite report starts a new report by default.

To prepare a fixture ahead of play, add `-PrepareOnly`. The runner seeds and verifies the account, prints the run folder and stops the server before starting EFT. Use `-ResumeRun` with that folder when the suite calls for the fixture.

On a verified disposable test PMC, carry out the case's in-game confirmations, including bulk gear discard, catalogue reset and quest turn-in. Keep before-and-after counts. Restore client-wide F12 switches at the end of the case, since the next PMC shares them.

## Shut down and analyze logs

Return to the main menu, choose **Exit** and confirm. If the controller loses the game window, request shutdown from the second host shell with `New-Item -ItemType File -Path (Join-Path $runDir 'stop.requested')`. While waiting for the menu or running cases, the helper watches that run's folder. A stop request closes the client window and ends its process if it still has not exited after 30 seconds. Prefer the game menu for cases that check persistence.

Let the helper close its launcher, signal its own server with Ctrl+C and export the logs. Each session stores `test-profile.json` for resume, copies the verified account’s full save into `profile-before.json` before play, and copies the last persisted save into `profile-after.json` after the server stops. Check the reported exit statuses. On a startup or shutdown failure, record the last screen and reported PID, and inspect the run folder before another launch.

Use the following prompt after each run, including failed launches. Substitute the actual folder and case IDs. For a multi-profile suite, keep the folders associated with their respective cases.

> Analyze the logs in `<run folder>` for `<case IDs>`. Start with `log-index.txt`, then read the surrounding lines in BepInEx, EFT, Unity Player.log, SPT server, launcher and client console output where present. Correlate errors, repeated warnings, failed item operations and native diagnostics with the observed UI and timestamps. Identify the affected mod when the evidence supports it. Quote the relevant line and log path, check logout and server shutdown, and identify missing evidence.

The runner captures newly written log data, including the new portion of an existing daily server log. For `-PrepareOnly`, check the server's profile creation, readback and shutdown. A direct EFT launch can also emit `client-console.log` and usually produces no launcher log. Diagnostic counts are search hints. Check the underlying entries even after a zero exit code.

## Finish the suite report

Fill in `report.md` with the requested case IDs and outcomes, environment, PMC nicknames, timestamps, observed changes and log findings. Save screenshots and case-specific files beside that session’s logs and profiles. Use relative links from the report so the folder can be moved as a unit. For interrupted runs, record the failure and any missing evidence. When operating manually or remotely, gather the available evidence for each identified test account into the same layout in the project checkout. Give the user the path to the completed report.
