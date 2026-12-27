# Windows verification

Run `Test-Launcher.ps1` on a clean Windows profile after publishing the resident
and building the native sender. It uses a temporary pipe, checks both executable
versions, and rejects a session with an existing resident. The CLI tests cover
invalid input, an unknown group, an error, a lost acknowledgement, and two senders
waiting for a resident that has acquired its mutex but is still starting.

For a machine with TaskbarFold in use, make a **separate** copy of the output
directory, build the native sender there with `build.ps1 -PublishDir <copy> -Lab`,
and pass the same directory and switch to the test. This changes the sender's
pipe and mutex namespace. Never package a lab sender.

## Interactive acceptance

Use a disposable user profile on Windows 10 and 11. Keep the test config and
display refresh rate fixed and disable update checks in the test profile.

1. With eight valid shortcuts, record the current pinned button before the update.
   Compare that sender and the native sender against the same new resident. Include
   a hotkey as a control. Start each observation with the menu closed.
2. Use a screen recording with mouse release marked. Record time to the first
   visible change, to recognizable, clickable icons, and to the final position.
   Test an early click separately with a harmless shortcut. Never count a blank
   grid or a pipe acknowledgement as a frame.
3. Alternate the senders in two runs of 50 warm openings each. Report median,
   p95, dropped clicks and frame resolution. Repeat with no resident, during
   logon, when the disk cache is empty, and more than five minutes after the
   previous icon load. Keep individual timings for small samples.
4. Check focus, Escape, a second click, rapidly switching groups, a missing
   shortcut, icon replacement, reorder and deletion during refresh. Check
   placement on a secondary display at a different DPI and negative coordinates.
5. Extract the portable ZIP, pin a group, run Setup over the portable install,
   then update once more. Verify icon, arguments, pin identity, group settings,
   login preference and launch on click. Check rollback using the README procedure.

For internal timings publish with `-p:OpeningTrace=true` and enable the
`TaskbarFold-Opening` ETW provider before starting the processes. Compare process
creation, pipe receipt, UI dispatch, tile preparation, positioning and WPF render
callbacks. The rendering callback precedes desktop composition. It is a diagnostic
proxy, not the user-visible frame timestamp. Ship the default build without tracing.
