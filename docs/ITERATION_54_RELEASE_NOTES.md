# Riker Commander V54 — release notes

## Total Commander-style interaction

- Preserves the compact, resizable dual-panel layout and full-row extended selection.
- Completes the bottom command bar with **F3 View, F4 Edit, F5 Copy, F6 Move, F7 New Folder, and F8 Delete**.
- **Enter** and double-click open the selected item.
- **Tab** switches the active panel.
- **Backspace** now opens the parent folder; it no longer invokes deletion.
- **Alt+Left / Alt+Right** navigate backward and forward.
- **Delete / F8** use the trash workflow; **Shift+Delete / Shift+F8** request permanent deletion.
- Left and Right arrows are no longer captured for history navigation, so normal grid keyboard navigation remains available.
- Standard detail rows are reduced to 24 pixels and column reordering/grid lines are disabled for a denser commander-style list.

## Responsiveness

- Non-recursive directory enumeration, view-model creation, filtering, and sorting now run away from the UI thread.
- Each refresh/navigation has a generation number and cancellation token.
- A superseded request cannot replace the result of a newer request.
- A superseded navigation cannot restart a watcher for a stale folder.
- The panel exposes a non-blocking loading indicator and inline navigation error.
- Comments are loaded only when the comment column is visible.
- Copy, move, trash, and permanent-delete commands now await their asynchronous operations rather than launching nested, unobserved tasks.

## UI exception safety and diagnostics

- Adds a global Avalonia dispatcher exception boundary.
- Adds application-domain and unobserved-task exception capture.
- Fire-and-forget tasks now observe cancellation and exceptions through a process-wide observer.
- Main-window startup, configured button commands, file drop/context-menu handlers, and delayed drag handlers are guarded.
- Recoverable UI failures are logged, marked handled, and shown in a dismissible banner.
- Process-state exceptions such as out-of-memory, stack-overflow, and access-violation failures are logged but intentionally not suppressed.
- The emergency diagnostics writer has no dependency on dependency injection or Serilog, so it is available during startup and shutdown failures.

The rotating emergency debug file is:

```text
<LocalApplicationData>/RikerCommander/Logs/riker-commander-debug.txt
```

It records local timestamps, process/thread IDs, operation context, exception type/message, stack trace, and nested exceptions. At 5 MiB the current file is renamed with a timestamp and a new file is started. The configured application logs are stored in the same `Logs` directory.

## Dependency baseline

The existing package baseline is preserved: Avalonia core/Desktop/Fluent 12.2.1 with the separately published `Avalonia.Controls.DataGrid` 12.1.2 package.
