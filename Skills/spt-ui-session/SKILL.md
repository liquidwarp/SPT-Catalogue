---
name: spt-ui-session
description: Start and remotely operate a Windows SPT 4 player client for interactive mod tests. Seed disposable Standard PMCs, switch profiles between cases, shut down the session, and analyze its logs.
---

# SPT UI sessions

Take the case IDs, starting inventory and expected results from the project's interactive test plan. Use the Windows player desktop and an SPT test installation with the mod combination the cases require.

Keep automated sessions in the menus. Before sending game input, mark any requested case that requires a live PMC, Scav or shared Fika raid as **Skipped** with the reason **Human raid required**. This includes observing an existing raid and checking a transfer or payout screen that requires an extraction. Leave the raid and its follow-up checks to a human tester. If the client is already in a raid, leave it under human control.

## Delegate the UI suite

If your task identifies you as the **UI suite worker**, continue at [Report progress during the suite](#report-progress-during-the-suite).

When the user requests automated UI tests, the calling chat uses `collaboration.spawn_agent` once for the suite with `model="gpt-6.1-terra"`, `reasoning_effort="medium"` and `fork_turns="none"`. Pass these settings directly for smoke, focused checks and full regressions. If the host cannot start a worker with those settings, report the dispatch error and leave the suite unstarted.

In the task message, identify the agent as the **UI suite worker**. Include the paths to this skill, the project and its test plan, the requested cases, and the user's constraints. Pass the selected installation and any existing client, PMC, report or resume folder when known.

The UI suite worker owns the runner, desktop input, cleanup and report. The calling chat relays progress to the user as it arrives, forwards clarifications and stop requests to the worker, and returns the results and report path.

## Report progress during the suite

Start the user-facing updates with the selected installation, the planned automated case IDs and **0 of N cases complete**. Count each planned case once when its outcome is verified or it is marked failed or blocked. Keep cases awaiting logout or save verification pending. Describe installed-mod variants under their case ID and list human-only skips separately.

The worker sends the calling chat a short update when the main menu is ready, when each case finishes, and when a blocker or retry changes the run. Include **X of N cases complete**, the case ID, the observed result and what is running or pending next. During a longer launch, case or verification step, send an update about every two minutes with the current check and latest observation. The calling chat posts these updates in the user's chat while the suite runs.

Limit an unresponsive desktop action to **60 seconds** from invocation. Use a tool timeout when available. Tell the calling chat before a potentially blocking action so it can track the same deadline. If the action has produced no result or observable progress at the deadline and the worker is stuck, the calling chat interrupts the worker and resumes it on the same run. Reacquire the window and inspect the last action's effect before retrying. A responsive runner waiting for SPT or EFT startup follows the launch deadlines below.

## Start and identify the PMC

Use the installation identified by the user's request or the current test session. When resuming a run, its `test-profile.json` records the installation path in `instance`. If the target is still unclear, ask the user which SPT installation to test. Offer known matching paths when available and wait for their choice before preparing a profile or starting tests.

From the project root in PowerShell 7.6+, set `$skillDir` to the directory containing this `SKILL.md` and `$sptPath` to the selected SPT installation. The runner starts a suite under `reports/ui-<UTC timestamp>/` in the current checkout. It prints the suite’s `report.md` and a separate session folder for this invocation. [Session runner](scripts/Invoke-UiSession.ps1)

```powershell
& (Join-Path $skillDir 'scripts/Invoke-UiSession.ps1') -SPTPath $sptPath
```

At the start of each test session, the runner calls the checkout’s `./build.ps1 -InstallMod -SPTPath $sptPath` to install the mod’s client and server components before launching either process. This applies to fresh, resumed and prepare-only sessions. A build or installation failure stops the session before launch.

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

## Supply fixture gear

While the test server is running, request gear directly from a second PowerShell session on the game host. Pass the runner’s session folder and one or more item template IDs. Each ID produces a separate unclaimed system delivery. The optional `-Quantity` applies to each ID and defaults to one. [Gear helper](scripts/Send-UiTestGear.ps1)

```powershell
& (Join-Path $skillDir 'scripts/Send-UiTestGear.ps1') -RunDirectory $runDir -TemplateId '557ff21e4bdc2d89578b4586','591c4e1186f77410354b316e'
```

The helper checks the disposable account against the run record, sends the stock Commando request and reads back the new attachment and quantity. Keep EFT on the screen under test. Use Messenger to type a command only for a case that explicitly tests that interaction. Claiming mail, collecting a craft, purchasing gear or issuing it from a picker still uses the game window when the case measures that action. If a request is interrupted, check the confirmed deliveries and the PMC’s system mail before resending an item.

## Change or revisit a profile

A suite can request a fresh Standard PMC at any case boundary. Record the case and run folder, exit through the game menu and wait for the runner to finish. For another fresh PMC in the same suite, repeat the command with `-OutputRoot (Split-Path -Parent $runDir)`. To revisit a seeded PMC, pass `-ResumeRun $runDir`. The runner checks the installation and account identity, loads the current save from SPT and adds a new session to the same report. Use this for reload assertions and A → B → A comparisons. Resuming an older run folder without a suite report starts a new report by default.

To prepare a fixture ahead of play, add `-PrepareOnly`. The runner seeds and verifies the account, prints the run folder and stops the server before starting EFT. Use `-ResumeRun` with that folder when the suite calls for the fixture.

On a verified disposable test PMC, carry out the case's in-game confirmations, including bulk gear discard, catalogue reset and quest turn-in. Keep before-and-after counts. Restore client-wide F12 switches at the end of the case, since the next PMC shares them.

## Shut down and analyze logs

Return to the main menu, choose **Exit** and confirm. If the controller loses the game window, request shutdown from the second host shell with `New-Item -ItemType File -Path (Join-Path $runDir 'stop.requested')`. While waiting for the menu or running cases, the helper watches that run's folder. A stop request closes the client window and ends its process if it still has not exited after 30 seconds. Prefer the game menu for cases that check persistence.

Release desktop control as soon as the last UI action and screenshot are complete, including when a run fails, is stopped early, or is handed back to the user. Reset the same JavaScript session that controlled the desktop. For Windows Computer Use through `@oai/sky`, call `mcp__node_repl__js_reset`. If the controller was `cua_repl`, use its `js_reset` tool. Wait for the reset to finish and continue with logs and reporting from the shell. This releases the session that owns the desktop control indicator and overlay. Report a reset failure if cleanup cannot be confirmed.

Let the helper close its launcher, signal its own server with Ctrl+C and export the logs. Each session stores `test-profile.json` for resume, copies the verified account’s full save into `profile-before.json` before play, and copies the last persisted save into `profile-after.json` after the server stops. Check the reported exit statuses. On a startup or shutdown failure, record the last screen and reported PID, and inspect the run folder before another launch.

Use the following prompt after each run, including failed launches. Substitute the actual folder and case IDs. For a multi-profile suite, keep the folders associated with their respective cases.

> Analyze the logs in `<run folder>` for `<case IDs>`. Start with `log-index.txt`, then read the surrounding lines in BepInEx, EFT, Unity Player.log, SPT server, launcher and client console output where present. Correlate errors, repeated warnings, failed item operations and native diagnostics with the observed UI and timestamps. Identify the affected mod when the evidence supports it. Quote the relevant line and log path, check logout and server shutdown, and identify missing evidence.

The runner captures newly written log data, including the new portion of an existing daily server log. For `-PrepareOnly`, check the server's profile creation, readback and shutdown. A direct EFT launch can also emit `client-console.log` and usually produces no launcher log. Diagnostic counts are search hints. Check the underlying entries even after a zero exit code.

## Finish the suite report

Fill in `report.md` with the requested case IDs and outcomes, environment, PMC nicknames, timestamps, observed changes and log findings. Save screenshots and case-specific files beside that session’s logs and profiles. Use relative links from the report so the folder can be moved as a unit. For interrupted runs, record the failure and any missing evidence. When operating manually or remotely, gather the available evidence for each identified test account into the same layout in the project checkout. Give the user the path to the completed report.
