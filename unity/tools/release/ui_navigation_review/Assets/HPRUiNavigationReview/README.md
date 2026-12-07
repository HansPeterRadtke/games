# UI Navigation Review — private candidate 0.1.1

Open Tools > HPR > UI Navigation Review. Select one prefab or scene menu
root and optionally drag an exact uGUI Selectable component into the entry
field. The tool reads the actual current serialized explicit directional
fields and identifies unassigned or unresolved object references, links
outside the selected hierarchy, self-links, inactive/disabled/local
non-interactable targets, mode-None targets and CanvasGroup uncertainty.
Duplicate GameObject names are distinguished using sibling and component
indices; names alone are not used to resolve references.

The optional entry tab follows structurally eligible explicit edges, not
actual keyboard events. Automatic/horizontal/vertical navigation, outside
links and uncertain group context are marked as unknown frontiers. An
unassigned direction, cycle, self-link or no explicit path is not by itself
a bug. CanvasGroup presence is conservative, not an evaluation of its
effective inheritance. A None-mode target may still be explicitly linked.
No custom navigation callbacks, dynamic menus, selection recovery, input
modules, geometry, event dispatch, UI Toolkit, or Player behavior is
evaluated. This is not a replacement for actual controller and keyboard tests.

Read only: no settings, scenes, packages, prefab references or events are
changed. The optional JSON export creates a new file outside the project.
The report describes a snapshot of the current hierarchy (including
inactive objects); rerun after changes. Before creating a report file,
the tool rescans the current menu and entry, and refuses a changed or
incomplete observation, including direct script edits that do not trigger
Editor notifications. This compares represented report values, not every
object identity or unobserved state. It may contain private asset names.
Limits: 4096 transforms, 2048 Selectables, 16384 component observations,
256 ancestors, labels up to 1024 characters and at most 8192 explicit
directional fields. Missing scripts, unsupported schema, absent uGUI,
invalid entry or cancellation result in incomplete coverage. No uGUI
package is installed or loaded by the tool. No telemetry or network.

Private evaluation only. See LICENSE.md. QA fixtures are not buyer payload.
Native and commercial acceptance are separate.
